using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Seguranca;
using GestaoPedidos.Domain.Seguranca;
using GestaoPedidos.Infrastructure.Identidade;
using GestaoPedidos.Web.Infraestrutura;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.Owin;

namespace GestaoPedidos.Web.Controllers.Api
{
    public class PedidoDeTokenModel
    {
        [Required]
        public string Email { get; set; }

        [Required]
        public string Senha { get; set; }

        /// <summary>
        /// Codigo de 6 digitos do segundo fator.
        ///
        /// OPCIONAL de proposito: quem nao tem 2FA ligado nunca precisa mandar.
        /// Quem tem recebe 401 na primeira chamada (junto com o codigo por
        /// e-mail) e repete a chamada preenchendo este campo.
        /// </summary>
        public string Codigo { get; set; }
    }

    /// <summary>
    /// ============================================================================
    /// EMISSAO DE TOKEN JWT - E A DISCUSSAO "COOKIE OU JWT?"
    /// ============================================================================
    ///
    /// Este projeto usa OS DOIS mecanismos, cada um onde faz sentido. Entender
    /// POR QUE é mais importante do que decorar como implementar.
    ///
    /// ┌──────────────────┬─────────────────────────┬──────────────────────────┐
    /// │                  │ COOKIE (nossas telas)   │ JWT (nossa API)          │
    /// ├──────────────────┼─────────────────────────┼──────────────────────────┤
    /// │ Quem consome     │ navegador               │ app mobile, outro servico│
    /// │ Enviado como     │ automatico pelo browser │ header Authorization     │
    /// │ Sofre CSRF?      │ SIM (por ser automatico)│ NAO (precisa ser posto   │
    /// │                  │ -> exige anti-forgery   │ manualmente no header)   │
    /// │ Da para revogar? │ SIM (em ate 30 min, na  │ NAO ate expirar          │
    /// │                  │ revalidacao do cookie)  │                          │
    /// │ Guarda estado?   │ servidor valida sessao  │ autocontido              │
    /// │ Some no logout?  │ sim                     │ nao - continua valido    │
    /// └──────────────────┴─────────────────────────┴──────────────────────────┘
    ///
    /// === O ERRO MAIS COMUM DE QUEM ESTA COMECANDO ===
    /// Trocar o cookie por JWT em uma aplicacao MVC tradicional "porque JWT é
    /// moderno". Isso PIORA o sistema:
    ///
    ///   - o token precisa ser guardado no navegador. Em localStorage? Qualquer
    ///     falha de XSS rouba o token (o cookie HttpOnly o JavaScript nem le).
    ///   - voce perde a revogacao imediata.
    ///   - voce reimplementa a mao o que o Identity + OWIN ja fazem prontos.
    ///   - nao ganha nada: o navegador ja manda cookie sozinho.
    ///
    /// >>> REGRA PRATICA: navegador conversando com o proprio site -> COOKIE.
    /// >>> Cliente sem navegador (app, integracao, outro backend) -> JWT.
    ///
    /// === POR QUE ESTE ENDPOINT DISPENSA ANTI-FORGERY? ===
    /// Porque CSRF explora credenciais enviadas AUTOMATICAMENTE pelo navegador.
    /// Um JWT no header Authorization nunca é automatico: o atacante teria que
    /// conhecer o token, e se ele ja tem o token, nao precisa de CSRF.
    ///
    /// ============================================================================
    /// === COMO O 2FA FUNCIONA AQUI - E POR QUE NAO É IGUAL AO DAS TELAS ===
    /// ============================================================================
    ///
    /// A REGRA DO SISTEMA É UMA SO: se o usuario ligou o segundo fator, a senha
    /// sozinha NAO da acesso - por nenhuma porta. O que muda entre a web e a API
    /// é apenas como o estado intermediario é carregado.
    ///
    ///   NAS TELAS (cookie):  senha certa -> cookie TEMPORARIO de 2FA (10 min)
    ///                        -> tela do codigo -> cookie de sessao definitivo.
    ///                        O servidor "lembra" quem esta no meio do login.
    ///
    ///   NA API (JWT):        nao ha cookie e nao ha sessao. O cliente repete a
    ///                        chamada mandando email + senha + codigo.
    ///
    ///     POST /api/token  { email, senha }
    ///        -> 401 { segundoFatorNecessario: true }   e o codigo vai por e-mail
    ///     POST /api/token  { email, senha, codigo }
    ///        -> 200 { access_token }
    ///
    /// === POR QUE A SEGUNDA CHAMADA REPETE E-MAIL E SENHA? ===
    /// Porque a API é SEM ESTADO. Se ela aceitasse "codigo" sozinho, quem
    /// interceptasse um codigo de 6 digitos entraria sem saber a senha - o
    /// segundo fator viraria o UNICO fator. Repetir a senha garante que os dois
    /// fatores sao apresentados juntos.
    ///
    /// Esse é o mesmo motivo pelo qual as telas usam um cookie temporario
    /// ASSINADO em vez de passar o id do usuario na URL.
    ///
    /// === POR QUE REAPROVEITAMOS O CODIGO DAS TELAS? ===
    /// Porque a regra de negocio é a mesma, e ela mora no dominio
    /// (Domain/Seguranca/CodigoDeVerificacao.cs): hash HMAC, expiracao de 5
    /// minutos, 5 tentativas, uso unico, invalidacao do anterior e limite de
    /// envios. Escrever um segundo mecanismo "para a API" significaria duplicar
    /// seis regras de seguranca - e a copia divergiria na primeira manutencao.
    ///
    /// >>> ESTE É O PONTO DA ARQUITETURA EM CAMADAS. <<<
    /// O dominio nao sabe o que é cookie nem o que é JWT, entao serve aos dois.
    /// </summary>
    [RoutePrefix("api/token")]
    public class TokenController : ApiController
    {
        private readonly GeradorDeTokenJwt _gerador;
        private readonly IServicoDeCodigoDeVerificacao _codigos;
        private readonly ILogAplicacao _log;

        public TokenController(GeradorDeTokenJwt gerador,
                               IServicoDeCodigoDeVerificacao codigos,
                               ILogAplicacao log)
        {
            _gerador = gerador;
            _codigos = codigos;
            _log = log;
        }

        private GerenciadorDeUsuarios Usuarios
        {
            get { return HttpContext.Current.GetOwinContext().GetUserManager<GerenciadorDeUsuarios>(); }
        }

        /// <summary>
        /// POST /api/token
        ///
        /// Sem 2FA:
        ///   { "email": "...", "senha": "..." }              -> 200 + access_token
        ///
        /// Com 2FA ligado:
        ///   { "email": "...", "senha": "..." }              -> 401 + segundoFatorNecessario
        ///                                                      (codigo enviado por e-mail)
        ///   { "email": "...", "senha": "...", "codigo": "123456" } -> 200 + access_token
        ///
        /// Respostas:
        ///   200 OK                - token emitido
        ///   400 Bad Request       - corpo invalido (faltou e-mail ou senha)
        ///   401 Unauthorized      - credenciais invalidas, conta bloqueada,
        ///                           e-mail nao confirmado, ou segundo fator
        ///                           necessario/incorreto
        ///   429 Too Many Requests - limite de envio de codigos atingido
        /// </summary>
        [HttpPost]
        [Route("")]
        [AllowAnonymous]
        public async Task<IHttpActionResult> Emitir(PedidoDeTokenModel pedido)
        {
            // ModelState tambem existe na Web API. Sem esta verificacao, um corpo
            // vazio produziria NullReferenceException e um 500 - quando o certo
            // é um 400 dizendo que a requisicao do cliente estava errada.
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var usuario = await Usuarios.FindByNameAsync(pedido.Email);

            // ================================================================
            // 1. BLOQUEIO POR TENTATIVAS - A MESMA POLITICA DAS TELAS
            // ================================================================
            //
            // >>> ATENCAO AO QUE **NAO** ESTA SENDO USADO AQUI. <<<
            //
            // O caminho obvio seria UserManager.FindAsync(email, senha), que
            // devolve o usuario quando a senha confere. O problema: ele NAO
            // incrementa AccessFailedCount e NAO consulta o bloqueio.
            //
            // Usando FindAsync, este endpoint seria um desvio da protecao contra
            // forca bruta: a tela trava a conta em 5 tentativas e a API aceitaria
            // tentativas ilimitadas na MESMA conta. Um atacante simplesmente
            // ignoraria a tela.
            //
            // Uma protecao vale pela porta MAIS FRACA, nao pela mais forte.
            // Por isso conferimos o bloqueio e contamos a falha na mao, aplicando
            // a politica configurada em Infraestrutura/GerenciadoresDeIdentidade.cs
            // (5 tentativas, 15 minutos).
            if (usuario != null && await Usuarios.IsLockedOutAsync(usuario.Id))
            {
                _log.Seguranca("Tentativa de token de API em conta bloqueada. UsuarioId={UsuarioId}", usuario.Id);

                return RecusarPorCredenciais(pedido.Email);
            }

            if (usuario == null || !await Usuarios.CheckPasswordAsync(usuario, pedido.Senha))
            {
                if (usuario != null) await Usuarios.AccessFailedAsync(usuario.Id);

                return RecusarPorCredenciais(pedido.Email);
            }

            // Senha correta: o contador de falhas volta a zero AGORA, antes do
            // segundo fator.
            //
            // O momento importa, e a referencia é o fluxo das telas: o
            // PasswordSignInAsync do Identity zera o contador assim que a senha
            // confere, ANTES de decidir sobre o 2FA. Se aqui zerassemos so
            // depois do codigo, quem errasse a senha 4 vezes e depois acertasse
            // ficaria com o contador em 4 ate concluir o 2FA - e seria bloqueado
            // no proximo erro de digitacao. Duas portas, uma politica.
            //
            // O contador existe para tentativas de SENHA. O segundo fator tem o
            // proprio limite, de 5 tentativas, dentro da entidade
            // CodigoDeVerificacao.
            await Usuarios.ResetAccessFailedCountAsync(usuario.Id);

            if (!usuario.EmailConfirmed)
                return Content(HttpStatusCode.Unauthorized,
                    new { erro = "E-mail ainda nao confirmado." });

            // ================================================================
            // 2. SEGUNDO FATOR
            // ================================================================
            //
            // So chegamos aqui com a senha JA confirmada - entao mandar o codigo
            // neste ponto nao revela nada a quem nao tem a credencial.
            //
            // Repare que a condicao repete a do provedor das telas
            // (TwoFactorEnabled && EmailConfirmed): conta sem e-mail confirmado
            // nao teria como receber o codigo, e ficaria trancada para fora.
            // Como o EmailConfirmed ja foi exigido acima, basta o primeiro.
            if (usuario.TwoFactorEnabled)
            {
                var respostaDoSegundoFator = await ValidarSegundoFator(usuario, pedido.Codigo);

                if (respostaDoSegundoFator != null) return respostaDoSegundoFator;
            }

            var roles = await Usuarios.GetRolesAsync(usuario.Id);

            var token = _gerador.Gerar(usuario.Id, usuario.Email, roles);

            // O log registra QUE um token foi emitido e para quem - jamais o
            // token em si. Um log com tokens é um log que da acesso ao sistema.
            _log.Seguranca("Token de API emitido. UsuarioId={UsuarioId}", usuario.Id);

            return Ok(new
            {
                // Nomes em snake_case seguindo a convencao OAuth 2.0, que é o que
                // bibliotecas cliente esperam encontrar.
                access_token = token.Token,
                token_type = "Bearer",
                expires_in = token.SegundosParaExpirar,
                expira_em_utc = token.ExpiraEmUtc
            });
        }

        /// <summary>
        /// Trata o segundo fator. Devolve null quando o acesso esta liberado, ou
        /// a resposta 401 que deve ser enviada ao cliente.
        ///
        /// Toda a seguranca do codigo (hash, expiracao, tentativas, uso unico,
        /// limite de envios) esta no dominio e na Application. Aqui apenas
        /// traduzimos o resultado para HTTP - exatamente como o ContaController
        /// traduz para mensagem de tela.
        /// </summary>
        private async Task<IHttpActionResult> ValidarSegundoFator(Usuario usuario, string codigoInformado)
        {
            // PRIMEIRA CHAMADA: sem codigo. Geramos, enviamos e respondemos 401
            // avisando que falta o segundo fator.
            if (string.IsNullOrWhiteSpace(codigoInformado))
            {
                var enviou = _codigos.GerarEEnviar(usuario.Id, usuario.Email,
                                                   PropositoDoCodigo.AutenticacaoEmDoisFatores);

                // Limite anti-abuso atingido. Nao contamos quantos envios faltam:
                // isso so ajudaria quem esta abusando.
                //
                // 429 Too Many Requests. O enum HttpStatusCode do .NET Framework
                // 4.8 nao tem esse valor (ele é mais antigo que a RFC 6585), por
                // isso o cast explicito - e nao porque "429 nao existe".
                if (!enviou)
                    return Content((HttpStatusCode)429,
                        new { erro = "Muitas solicitacoes de codigo. Aguarde alguns minutos." });

                // 401, e nao 200: nenhum acesso foi concedido. Um cliente que
                // trate "2xx = deu certo" nao pode achar que se autenticou.
                return Content(HttpStatusCode.Unauthorized, new
                {
                    erro = "Segundo fator necessario. Enviamos um codigo para o seu e-mail.",
                    segundoFatorNecessario = true
                });
            }

            // SEGUNDA CHAMADA: com codigo. A senha ja foi conferida acima, entao
            // aqui os DOIS fatores foram apresentados na mesma requisicao.
            var resultado = _codigos.Validar(usuario.Id,
                                             PropositoDoCodigo.AutenticacaoEmDoisFatores,
                                             codigoInformado);

            if (resultado != ResultadoDaValidacao.Valido)
            {
                // O log registra o MOTIVO, nunca o codigo informado. Um log com
                // codigos daria acesso a quem conseguisse le-lo.
                _log.Seguranca("Falha no segundo fator da API. UsuarioId={UsuarioId} Motivo={Motivo}",
                    usuario.Id, resultado);

                return Content(HttpStatusCode.Unauthorized, new
                {
                    erro = "Codigo invalido ou expirado.",
                    segundoFatorNecessario = true
                });
            }

            return null;   // liberado
        }

        /// <summary>
        /// Recusa generica de credenciais.
        ///
        /// A mensagem é sempre a mesma para "e-mail nao existe", "senha errada" e
        /// "conta bloqueada". Diferenciar permitiria a um atacante descobrir
        /// quais e-mails tem conta (enumeracao de usuarios) e quais contas ele ja
        /// conseguiu bloquear. É o mesmo cuidado da tela de login.
        ///
        /// No LOG interno registramos o e-mail - ele é a nossa trilha de
        /// investigacao, nao a resposta ao cliente. Mas jamais a senha.
        /// </summary>
        private IHttpActionResult RecusarPorCredenciais(string email)
        {
            _log.Seguranca("Falha ao emitir token de API. Email={Email}", email);

            // 401 é a resposta certa: "nao sei quem voce é".
            // (403 seria "sei quem voce é, mas voce nao pode".)
            return Content(HttpStatusCode.Unauthorized, new { erro = "Credenciais invalidas." });
        }
    }
}
