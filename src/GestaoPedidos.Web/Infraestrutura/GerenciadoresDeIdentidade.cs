using System;
using System.Security.Claims;
using System.Threading.Tasks;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Identidade;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.AspNet.Identity.Owin;
using Microsoft.Owin;
using Microsoft.Owin.Security;

namespace GestaoPedidos.Web.Infraestrutura
{
    /// <summary>
    /// Configura o UserManager do ASP.NET Identity.
    ///
    /// O UserManager é a porta de entrada para tudo que envolve usuario: criar,
    /// validar senha, confirmar e-mail, bloquear por tentativas, gerenciar roles.
    /// Ele NAO é escrito por nos - é do framework. O que fazemos aqui é definir
    /// as POLITICAS que ele vai aplicar.
    ///
    /// Leia as politicas abaixo: cada uma é uma decisao de seguranca real.
    /// </summary>
    public class GerenciadorDeUsuarios : UserManager<Usuario>
    {
        public GerenciadorDeUsuarios(IUserStore<Usuario> armazenamento)
            : base(armazenamento)
        {
        }

        /// <summary>
        /// Fabrica chamada pelo OWIN uma vez por requisicao.
        /// A assinatura é exigida por app.CreatePerOwinContext (Startup.Auth.cs).
        /// </summary>
        public static GerenciadorDeUsuarios Criar(
            IdentityFactoryOptions<GerenciadorDeUsuarios> opcoes, IOwinContext contexto)
        {
            var gerenciador = new GerenciadorDeUsuarios(
                new UserStore<Usuario>(contexto.Get<BancoDeDados>()));

            // === VALIDACAO DO NOME DE USUARIO ===
            gerenciador.UserValidator = new UserValidator<Usuario>(gerenciador)
            {
                AllowOnlyAlphanumericUserNames = false, // o UserName aqui é o e-mail
                RequireUniqueEmail = true               // dois cadastros, dois e-mails
            };

            // === POLITICA DE SENHA ===
            //
            // Estes numeros seguem a recomendacao pratica atual: o que mais
            // importa é o COMPRIMENTO. Uma senha longa e simples ("cavalobateria
            // grampo correto") é muito mais forte que uma curta cheia de simbolos
            // ("P@ss1!"), porque a quantidade de tentativas cresce
            // exponencialmente com o tamanho.
            //
            // Exigir simbolo é comum em politicas corporativas, mas na pratica
            // empurra o usuario para padroes previsiveis (trocar a por @, pôr "!"
            // no fim). Mantemos aqui porque muitos ambientes exigem, mas o
            // RequiredLength é a defesa que realmente conta.
            gerenciador.PasswordValidator = new PasswordValidator
            {
                RequiredLength = 8,
                RequireNonLetterOrDigit = true,
                RequireDigit = true,
                RequireLowercase = true,
                RequireUppercase = true
            };

            // === BLOQUEIO POR TENTATIVAS (protecao contra forca bruta) ===
            //
            // Sem isso, um script testa milhoes de senhas contra a mesma conta.
            // Com isso, depois de 5 erros a conta fica travada por 15 minutos -
            // o ataque cai de "milhoes de tentativas por hora" para 20 por hora.
            //
            // Por que 15 minutos e nao bloqueio permanente? Porque bloqueio
            // permanente vira uma arma: qualquer um erraria a senha 5 vezes de
            // proposito para trancar a conta da vitima (negacao de servico).
            gerenciador.UserLockoutEnabledByDefault = true;
            gerenciador.DefaultAccountLockoutTimeSpan = TimeSpan.FromMinutes(15);
            gerenciador.MaxFailedAccessAttemptsBeforeLockout = 5;

            // === REGISTRA O SEGUNDO FATOR ===
            //
            // Sem esta linha, o SignInManager NUNCA devolve RequiresVerification:
            // ele consulta GetValidTwoFactorProvidersAsync e, sem provedor
            // registrado, conclui que nao ha segundo fator aplicavel - fazendo o
            // login direto mesmo com TwoFactorEnabled marcado no banco.
            //
            // É uma falha SILENCIOSA: a tela mostra o 2FA ativado, o banco
            // concorda, e mesmo assim a senha sozinha entra. Veja a explicacao
            // completa em Infraestrutura/ProvedorDeSegundoFator.cs.
            gerenciador.RegisterTwoFactorProvider("Codigo por e-mail", new ProvedorDeSegundoFator());

            // Provedor de tokens para o link de REDEFINICAO DE SENHA. Os tokens
            // sao assinados e tem validade propria (TokenLifespan, abaixo).
            //
            // NOTA: isto é diferente do nosso codigo numerico, usado no 2FA E na
            // confirmacao de e-mail. Aqui sao tokens longos, enviados em LINK;
            // la sao 6 digitos, digitados pelo usuario. Veja
            // Domain/Seguranca/CodigoDeVerificacao.cs.
            var provedorDeDados = opcoes.DataProtectionProvider;

            if (provedorDeDados != null)
            {
                gerenciador.UserTokenProvider =
                    new DataProtectorTokenProvider<Usuario>(provedorDeDados.Create("ASP.NET Identity"))
                    {
                        TokenLifespan = TimeSpan.FromHours(6)
                    };
            }

            return gerenciador;
        }
    }

    /// <summary>
    /// Cuida do processo de LOGIN: validar credenciais, aplicar lockout, decidir
    /// se o segundo fator é necessario e emitir o cookie.
    ///
    /// === AUTENTICACAO x AUTORIZACAO (a confusao mais comum) ===
    ///
    ///   AUTENTICACAO = "quem é voce?"     -> é o que esta classe faz.
    ///   AUTORIZACAO  = "o que voce pode?" -> é o [Authorize] nos Controllers.
    ///
    /// Estar autenticado NAO significa poder tudo. Um Vendedor autenticado nao
    /// acessa a area /Admin. Sao perguntas diferentes, respondidas em lugares
    /// diferentes do sistema.
    /// </summary>
    public class GerenciadorDeLogin : SignInManager<Usuario, string>
    {
        public GerenciadorDeLogin(GerenciadorDeUsuarios gerenciadorDeUsuarios,
                                  IAuthenticationManager gerenciadorDeAutenticacao)
            : base(gerenciadorDeUsuarios, gerenciadorDeAutenticacao)
        {
        }

        public static GerenciadorDeLogin Criar(
            IdentityFactoryOptions<GerenciadorDeLogin> opcoes, IOwinContext contexto)
        {
            return new GerenciadorDeLogin(
                contexto.GetUserManager<GerenciadorDeUsuarios>(),
                contexto.Authentication);
        }

        /// <summary>
        /// Monta as claims que vao para o cookie de autenticacao.
        /// Delega para Usuario.GerarIdentidadeAsync - veja os comentarios la
        /// sobre o que pode (e o que nunca deve) virar claim.
        /// </summary>
        public override Task<ClaimsIdentity> CreateUserIdentityAsync(Usuario usuario)
        {
            return usuario.GerarIdentidadeAsync((GerenciadorDeUsuarios)UserManager);
        }
    }
}
