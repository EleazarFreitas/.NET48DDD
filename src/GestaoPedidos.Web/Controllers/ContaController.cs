using System;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Seguranca;
using GestaoPedidos.Domain.Seguranca;
using GestaoPedidos.Infrastructure.Identidade;
using GestaoPedidos.Web.Infraestrutura;
using GestaoPedidos.Web.Models;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.Owin;
using Microsoft.Owin.Security;

namespace GestaoPedidos.Web.Controllers
{
    /// <summary>
    /// ============================================================================
    /// AUTENTICACAO: cadastro, login, 2FA, logout, recuperacao de senha.
    /// ============================================================================
    ///
    /// === O FLUXO DE LOGIN COMPLETO ===
    ///
    ///     [Login] usuario informa e-mail + senha
    ///        |
    ///        +-- senha errada? --> conta a tentativa (lockout) e volta com erro
    ///        |
    ///        +-- senha certa
    ///             |
    ///             +-- 2FA desligado? --> cria o cookie de sessao. FIM.
    ///             |
    ///             +-- 2FA ligado
    ///                  |
    ///                  +-- o Identity cria o COOKIE TEMPORARIO de 2FA
    ///                  |   (10 min, sem acesso) na RESPOSTA
    ///                  +-- redireciona para [EnviarCodigo]  (veja o porque
    ///                       |                                 no metodo Login)
    ///                       +-- gera codigo de 6 digitos (aleatorio criptografico)
    ///                       +-- grava o HASH do codigo no banco
    ///                       +-- envia o codigo por e-mail
    ///                       +-- redireciona para [VerificarCodigo]
    ///                            |
    ///                            +-- codigo correto --> cria o cookie de sessao. FIM.
    ///                            +-- codigo errado  --> conta a tentativa (max 5)
    ///
    /// === AVISO DE SEGURANCA QUE VALE PARA TODO ESTE ARQUIVO ===
    /// As mensagens de erro sao propositalmente VAGAS ("e-mail ou senha
    /// invalidos", nunca "este e-mail nao existe"). O motivo esta explicado no
    /// metodo Login.
    /// </summary>
    [Authorize]  // protege o controller inteiro; o que e publico recebe [AllowAnonymous]
    public class ContaController : Controller
    {
        private readonly IServicoDeCodigoDeVerificacao _codigos;
        private readonly IEnviadorDeEmail _email;
        private readonly ILogAplicacao _log;
        private readonly IConfiguracaoDaAplicacao _configuracao;

        public ContaController(IServicoDeCodigoDeVerificacao codigos,
                               IEnviadorDeEmail email,
                               ILogAplicacao log,
                               IConfiguracaoDaAplicacao configuracao)
        {
            _codigos = codigos;
            _email = email;
            _log = log;
            _configuracao = configuracao;
        }

        // O UserManager e o SignInManager sao criados pelo OWIN (um por
        // requisicao), e nao pelo Autofac. Por isso sao acessados pelo
        // HttpContext em vez de virem no construtor. E a forma padrao do
        // ASP.NET Identity e evita ter o mesmo objeto sendo criado por dois
        // containers diferentes - o que causaria dois DbContext por requisicao.
        private GerenciadorDeUsuarios Usuarios
        {
            get { return HttpContext.GetOwinContext().GetUserManager<GerenciadorDeUsuarios>(); }
        }

        private GerenciadorDeLogin Logins
        {
            get { return HttpContext.GetOwinContext().Get<GerenciadorDeLogin>(); }
        }

        private IAuthenticationManager Autenticacao
        {
            get { return HttpContext.GetOwinContext().Authentication; }
        }

        // ====================================================================
        // LOGIN
        // ====================================================================

        [AllowAnonymous]
        public ActionResult Login(string urlDeRetorno)
        {
            if (Request.IsAuthenticated) return RedirectToAction("Index", "Home");

            ViewBag.UrlDeRetorno = urlDeRetorno;

            // As credenciais de exemplo so aparecem em DESENVOLVIMENTO. A tela
            // ja as imprimiu incondicionalmente - o que, em producao, equivale
            // a pendurar a senha do administrador na porta de entrada para
            // quem ainda nao trocou a senha inicial.
            ViewBag.MostrarCredenciaisDeExemplo = _configuracao.AmbienteDeDesenvolvimento;

            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult> Login(LoginViewModel modelo, string urlDeRetorno)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.UrlDeRetorno = urlDeRetorno;
                return View(modelo);
            }

            // shouldLockout: true -> cada senha errada incrementa o contador.
            // Deixar false (o padrao de muitos exemplos na internet) desliga na
            // pratica a protecao contra forca bruta, mesmo com o lockout
            // configurado no UserManager. E um detalhe que passa despercebido.
            var resultado = await Logins.PasswordSignInAsync(
                modelo.Email, modelo.Senha, modelo.LembrarDeMim, shouldLockout: true);

            switch (resultado)
            {
                case SignInStatus.Success:
                    await RegistrarAcessoBemSucedido(modelo.Email);
                    return RedirecionarComSeguranca(urlDeRetorno);

                case SignInStatus.RequiresVerification:
                    // Senha correta, mas o usuario tem 2FA ligado.
                    //
                    // >>> POR QUE REDIRECIONAR EM VEZ DE JA GERAR O CODIGO AQUI? <<<
                    //
                    // Porque neste ponto o cookie temporario de 2FA acabou de ser
                    // escrito na RESPOSTA - ele ainda nao existe na REQUISICAO.
                    // Chamar GetVerifiedUserIdAsync() agora devolveria null, e o
                    // fluxo cairia de volta na tela de login sem explicacao.
                    //
                    // O redirecionamento faz o navegador enviar o cookie de volta,
                    // e ai a proxima action consegue identificar o usuario.
                    //
                    // Esse detalhe de tempo (resposta x requisicao) e uma das
                    // causas mais comuns de "meu 2FA volta para o login sozinho".
                    return RedirectToAction("EnviarCodigo",
                        new { lembrarDeMim = modelo.LembrarDeMim, urlDeRetorno });

                case SignInStatus.LockedOut:
                    _log.Seguranca("Tentativa de login em conta bloqueada. Email={Email}", modelo.Email);

                    ModelState.AddModelError("",
                        "Conta temporariamente bloqueada por excesso de tentativas. Tente novamente em 15 minutos.");
                    break;

                default:
                    // ================================================================
                    // MENSAGEM PROPOSITALMENTE VAGA - ENUMERACAO DE USUARIOS
                    // ================================================================
                    // Se dissessemos "este e-mail nao esta cadastrado", um atacante
                    // testaria uma lista de e-mails e descobriria QUAIS existem no
                    // sistema. Isso ja e um vazamento (revela que a pessoa e cliente)
                    // e ainda direciona o ataque de forca bruta apenas para contas
                    // que existem.
                    //
                    // Dizendo sempre a mesma frase, o atacante nao distingue
                    // "usuario inexistente" de "senha errada".
                    //
                    // O MESMO CUIDADO vale na recuperacao de senha (veja EsqueciSenha).
                    ModelState.AddModelError("", "E-mail ou senha invalidos.");

                    // No log interno PODEMOS registrar o e-mail: e a nossa trilha de
                    // investigacao, nao a resposta ao usuario. Mas jamais a SENHA.
                    _log.Seguranca("Falha de login. Email={Email}", modelo.Email);
                    break;
            }

            ViewBag.UrlDeRetorno = urlDeRetorno;
            return View(modelo);
        }

        /// <summary>
        /// Gera o codigo, envia por e-mail e leva o usuario para a tela de
        /// verificacao. So chega aqui quem ja provou a senha - o que e garantido
        /// pelo cookie temporario de 2FA, nao por um parametro na URL.
        /// </summary>
        [AllowAnonymous]
        public async Task<ActionResult> EnviarCodigo(bool lembrarDeMim, string urlDeRetorno)
        {
            var usuarioId = await Logins.GetVerifiedUserIdAsync();

            if (string.IsNullOrEmpty(usuarioId)) return RedirectToAction("Login");

            var usuario = await Usuarios.FindByIdAsync(usuarioId);

            var enviou = _codigos.GerarEEnviar(usuario.Id, usuario.Email,
                                               PropositoDoCodigo.AutenticacaoEmDoisFatores);

            if (!enviou)
            {
                // Limite anti-abuso atingido. Nao damos detalhes de quantos
                // envios faltam - isso so ajudaria quem esta abusando.
                TempData["MensagemDeErro"] =
                    "Muitas solicitacoes de codigo. Aguarde alguns minutos e tente novamente.";

                return RedirectToAction("Login");
            }

            return RedirectToAction("VerificarCodigo", new { lembrarDeMim, urlDeRetorno });
        }

        // ====================================================================
        // SEGUNDO FATOR (2FA)
        // ====================================================================

        [AllowAnonymous]
        public async Task<ActionResult> VerificarCodigo(bool lembrarDeMim, string urlDeRetorno)
        {
            // Confirma que existe o cookie temporario de 2FA. Sem ele, o usuario
            // chegou aqui digitando a URL direto - nao ha nada para verificar.
            var usuarioId = await Logins.GetVerifiedUserIdAsync();

            if (string.IsNullOrEmpty(usuarioId)) return RedirectToAction("Login");

            return View(new VerificacaoDeCodigoViewModel
            {
                LembrarDeMim = lembrarDeMim,
                UrlDeRetorno = urlDeRetorno
            });
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult> VerificarCodigo(VerificacaoDeCodigoViewModel modelo)
        {
            if (!ModelState.IsValid) return View(modelo);

            var usuarioId = await Logins.GetVerifiedUserIdAsync();

            if (string.IsNullOrEmpty(usuarioId)) return RedirectToAction("Login");

            // Toda a seguranca (hash, expiracao, tentativas, uso unico) esta na
            // entidade CodigoDeVerificacao. Aqui so traduzimos o resultado em
            // mensagem de tela.
            var resultado = _codigos.Validar(usuarioId,
                                             PropositoDoCodigo.AutenticacaoEmDoisFatores,
                                             modelo.Codigo);

            if (resultado != ResultadoDaValidacao.Valido)
            {
                ModelState.AddModelError("", DescreverFalhaDeCodigo(resultado));
                return View(modelo);
            }

            var usuario = await Usuarios.FindByIdAsync(usuarioId);

            // SO AGORA o usuario e realmente autenticado: o cookie de sessao e
            // criado aqui. Ate esta linha, ele tinha apenas o cookie temporario,
            // que nao da acesso a nada.
            await Logins.SignInAsync(usuario, modelo.LembrarDeMim, rememberBrowser: false);

            await RegistrarAcessoBemSucedido(usuario.Email);

            return RedirecionarComSeguranca(modelo.UrlDeRetorno);
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult> ReenviarCodigo(bool lembrarDeMim, string urlDeRetorno)
        {
            var usuarioId = await Logins.GetVerifiedUserIdAsync();

            if (string.IsNullOrEmpty(usuarioId)) return RedirectToAction("Login");

            var usuario = await Usuarios.FindByIdAsync(usuarioId);

            // Gerar um codigo novo INVALIDA o anterior (veja
            // ServicoDeCodigoDeVerificacao). Sem isso, cada reenvio deixaria mais
            // um codigo valido no ar, multiplicando as chances de acerto por sorte.
            var enviou = _codigos.GerarEEnviar(usuario.Id, usuario.Email,
                                               PropositoDoCodigo.AutenticacaoEmDoisFatores);

            TempData[enviou ? "MensagemDeSucesso" : "MensagemDeErro"] = enviou
                ? "Enviamos um novo codigo para o seu e-mail."
                : "Muitas solicitacoes de codigo. Aguarde alguns minutos.";

            return RedirectToAction("VerificarCodigo", new { lembrarDeMim, urlDeRetorno });
        }

        private static string DescreverFalhaDeCodigo(ResultadoDaValidacao resultado)
        {
            switch (resultado)
            {
                case ResultadoDaValidacao.Expirado:
                    return "O codigo expirou. Solicite um novo codigo.";
                case ResultadoDaValidacao.JaUtilizado:
                    return "Este codigo ja foi utilizado. Solicite um novo codigo.";
                case ResultadoDaValidacao.LimiteDeTentativasExcedido:
                    return "Numero maximo de tentativas excedido. Solicite um novo codigo.";
                default:
                    return "Codigo invalido.";
            }
        }

        // ====================================================================
        // CADASTRO
        // ====================================================================

        [AllowAnonymous]
        public ActionResult Registrar()
        {
            if (Request.IsAuthenticated) return RedirectToAction("Index", "Home");

            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult> Registrar(RegistroViewModel modelo)
        {
            if (!ModelState.IsValid) return View(modelo);

            var usuario = new Usuario
            {
                UserName = modelo.Email,
                Email = modelo.Email,
                NomeCompleto = modelo.NomeCompleto,
                DataDeCadastroUtc = DateTime.UtcNow,
                EmailConfirmed = false
            };

            // CreateAsync aplica a politica de senha e grava o HASH (PBKDF2 com
            // salt). A senha em texto puro nunca chega ao banco e nao pode ser
            // recuperada nem por nos - por isso "recuperar senha" e, na verdade,
            // "definir uma nova".
            var resultado = await Usuarios.CreateAsync(usuario, modelo.Senha);

            if (!resultado.Succeeded)
            {
                // Os erros do Identity (senha fraca, e-mail duplicado) viram
                // mensagens no ModelState e aparecem no formulario.
                foreach (var erro in resultado.Errors)
                    ModelState.AddModelError("", erro);

                return View(modelo);
            }

            // Todo cadastro novo entra como Vendedor. Ninguem vira Administrador
            // sozinho: essa promocao e feita por outro Administrador, na area
            // /Admin. Se o cadastro publico pudesse escolher a role, qualquer um
            // se tornaria administrador do sistema.
            await Usuarios.AddToRoleAsync(usuario.Id, "Vendedor");

            _codigos.GerarEEnviar(usuario.Id, usuario.Email, PropositoDoCodigo.ConfirmacaoDeEmail);

            _log.Seguranca("Novo usuario cadastrado. UsuarioId={UsuarioId}", usuario.Id);

            TempData["MensagemDeSucesso"] =
                "Cadastro realizado. Enviamos um codigo para confirmar o seu e-mail.";

            return RedirectToAction("ConfirmarEmail", new { email = usuario.Email });
        }

        [AllowAnonymous]
        public ActionResult ConfirmarEmail(string email)
        {
            ViewBag.Email = email;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult> ConfirmarEmail(string email, string codigo)
        {
            var usuario = await Usuarios.FindByNameAsync(email);

            if (usuario == null)
            {
                // Mesma resposta de "codigo invalido", para nao revelar se o
                // e-mail existe (veja o comentario sobre enumeracao no Login).
                ModelState.AddModelError("", "Codigo invalido.");
                ViewBag.Email = email;
                return View();
            }

            var resultado = _codigos.Validar(usuario.Id, PropositoDoCodigo.ConfirmacaoDeEmail, codigo);

            if (resultado != ResultadoDaValidacao.Valido)
            {
                ModelState.AddModelError("", DescreverFalhaDeCodigo(resultado));
                ViewBag.Email = email;
                return View();
            }

            usuario.EmailConfirmed = true;
            await Usuarios.UpdateAsync(usuario);

            TempData["MensagemDeSucesso"] = "E-mail confirmado. Voce ja pode entrar.";

            return RedirectToAction("Login");
        }

        // ====================================================================
        // RECUPERACAO DE SENHA
        // ====================================================================

        [AllowAnonymous]
        public ActionResult EsqueciSenha()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult> EsqueciSenha(EsqueciSenhaViewModel modelo)
        {
            if (!ModelState.IsValid) return View(modelo);

            var usuario = await Usuarios.FindByNameAsync(modelo.Email);

            // ================================================================
            // REPARE: a resposta e A MESMA existindo ou nao o usuario.
            //
            // Se mostrassemos "e-mail nao encontrado", esta tela viraria um
            // verificador publico de quem tem conta no sistema - e ela nem exige
            // login para ser usada. Respondendo sempre igual, quem tenta
            // descobrir nao aprende nada.
            // ================================================================
            if (usuario != null && usuario.EmailConfirmed)
            {
                var token = await Usuarios.GeneratePasswordResetTokenAsync(usuario.Id);

                var link = Url.Action("RedefinirSenha", "Conta",
                    new { token, email = usuario.Email }, protocol: Request.Url.Scheme);

                // O token vai em um LINK, e nao um codigo de 6 digitos: ele e
                // longo e assinado, entao nao precisa de limite de tentativas.
                // (O 2FA usa codigo curto porque a pessoa precisa DIGITAR.)
                _log.Seguranca("Solicitacao de redefinicao de senha. UsuarioId={UsuarioId}", usuario.Id);

                EnviarEmailDeRedefinicao(usuario.Email, link);
            }

            TempData["MensagemDeSucesso"] =
                "Se este e-mail estiver cadastrado, voce recebera as instrucoes em instantes.";

            return RedirectToAction("Login");
        }

        [AllowAnonymous]
        public ActionResult RedefinirSenha(string token, string email)
        {
            if (string.IsNullOrEmpty(token)) return RedirectToAction("Login");

            return View(new RedefinirSenhaViewModel { Token = token, Email = email });
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<ActionResult> RedefinirSenha(RedefinirSenhaViewModel modelo)
        {
            if (!ModelState.IsValid) return View(modelo);

            var usuario = await Usuarios.FindByNameAsync(modelo.Email);

            if (usuario == null)
            {
                // Nao revela que o e-mail nao existe.
                TempData["MensagemDeSucesso"] = "Senha redefinida. Faca login com a nova senha.";
                return RedirectToAction("Login");
            }

            var resultado = await Usuarios.ResetPasswordAsync(usuario.Id, modelo.Token, modelo.NovaSenha);

            if (!resultado.Succeeded)
            {
                foreach (var erro in resultado.Errors)
                    ModelState.AddModelError("", erro);

                return View(modelo);
            }

            // Trocar a senha muda o SecurityStamp, o que INVALIDA todas as
            // sessoes abertas em outros dispositivos. E o comportamento correto:
            // se a conta foi comprometida, trocar a senha expulsa o invasor.
            _log.Seguranca("Senha redefinida. UsuarioId={UsuarioId}", usuario.Id);

            TempData["MensagemDeSucesso"] = "Senha redefinida com sucesso.";

            return RedirectToAction("Login");
        }

        // ====================================================================
        // LOGOUT
        // ====================================================================

        /// <summary>
        /// Logout e POST, nao GET.
        ///
        /// Por que? Porque com GET qualquer site poderia colocar
        /// <img src="https://nosso-sistema/Conta/Sair"> e deslogar o usuario
        /// sem ele pedir. E um incomodo, nao um roubo - mas e evitavel de graca.
        /// </summary>
        [HttpPost]
        public ActionResult Sair()
        {
            _log.Seguranca("Logout. Email={Email}", User.Identity.Name);

            // Remove o cookie de sessao E o cookie temporario de 2FA, caso exista.
            Autenticacao.SignOut(DefaultAuthenticationTypes.ApplicationCookie,
                                 DefaultAuthenticationTypes.TwoFactorCookie);

            return RedirectToAction("Login");
        }

        // ====================================================================
        // APOIO
        // ====================================================================

        private async Task RegistrarAcessoBemSucedido(string email)
        {
            var usuario = await Usuarios.FindByNameAsync(email);

            if (usuario == null) return;

            usuario.UltimoAcessoUtc = DateTime.UtcNow;
            await Usuarios.UpdateAsync(usuario);

            _log.Seguranca("Login efetuado. UsuarioId={UsuarioId}", usuario.Id);
        }

        /// <summary>
        /// ============================================================
        /// PROTECAO CONTRA OPEN REDIRECT - NAO REMOVA ESTA VALIDACAO
        /// ============================================================
        ///
        /// A urlDeRetorno vem da query string, ou seja, do usuario. Um atacante
        /// monta um link assim:
        ///
        ///     https://nosso-sistema/Conta/Login?urlDeRetorno=https://site-falso.com
        ///
        /// O link parece legitimo (o dominio E o nosso), a vitima faz login de
        /// verdade e, logo depois, e jogada em uma copia identica da nossa tela,
        /// que pede a senha "de novo". Como ela acabou de vir do site verdadeiro,
        /// nao desconfia.
        ///
        /// Url.IsLocalUrl aceita apenas caminhos do proprio site ("/Clientes"),
        /// recusando qualquer endereco externo.
        /// </summary>
        private ActionResult RedirecionarComSeguranca(string urlDeRetorno)
        {
            if (!string.IsNullOrEmpty(urlDeRetorno) && Url.IsLocalUrl(urlDeRetorno))
                return Redirect(urlDeRetorno);

            return RedirectToAction("Index", "Home");
        }

        private void EnviarEmailDeRedefinicao(string destinatario, string link)
        {
            var corpo = string.Format(
                "<div style=\"font-family:Segoe UI,Arial,sans-serif\">" +
                "<h2>Redefinicao de senha</h2>" +
                "<p>Clique no botao abaixo para definir uma nova senha. O link expira em 6 horas.</p>" +
                "<p><a href=\"{0}\" style=\"background:#0d6efd;color:#fff;padding:10px 18px;" +
                "text-decoration:none;border-radius:4px\">Redefinir senha</a></p>" +
                "<p style=\"font-size:12px;color:#6c757d\">Se voce nao solicitou, ignore este e-mail.</p></div>",
                HttpUtility.HtmlAttributeEncode(link));

            _email.Enviar(new MensagemDeEmail(destinatario,
                _configuracao.NomeDaAplicacao + " - Redefinicao de senha", corpo));
        }
    }
}
