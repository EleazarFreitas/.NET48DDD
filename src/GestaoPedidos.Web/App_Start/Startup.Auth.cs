using System;
using System.Text;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Identidade;
using GestaoPedidos.Infrastructure.Servicos;
using GestaoPedidos.Web.Infraestrutura;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.Owin;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Owin;
using Microsoft.Owin.Security.Cookies;
using Microsoft.Owin.Security.Jwt;
using Owin;

namespace GestaoPedidos.Web
{
    /// <summary>
    /// Configuracao de AUTENTICACAO via OWIN.
    ///
    /// === O QUE E OWIN? ===
    /// E uma camada de "middlewares" que processam a requisicao ANTES do MVC.
    /// Cada app.UseXxx() abaixo e um middleware na fila:
    ///
    ///     Requisicao HTTP
    ///        v
    ///     [le o cookie e monta o usuario]
    ///        v
    ///     [le o token JWT nas rotas /api]
    ///        v
    ///     MVC / Web API -> Controller
    ///
    /// Quando o [Authorize] do Controller e avaliado, o usuario JA foi
    /// identificado por um destes middlewares. E por isso que ASP.NET Identity
    /// funciona sem que voce escreva codigo de leitura de cookie.
    ///
    /// === DOIS MECANISMOS DE AUTENTICACAO CONVIVENDO ===
    /// Este projeto usa COOKIE para as telas e JWT para a API, de proposito.
    /// A comparacao completa esta em Controllers/Api/TokenController.cs.
    /// </summary>
    public partial class Startup
    {
        public void ConfigurarAutenticacao(IAppBuilder app)
        {
            // Um DbContext e um UserManager por requisicao OWIN. E o equivalente
            // ao InstancePerRequest do Autofac, para o mundo do Identity.
            app.CreatePerOwinContext(BancoDeDados.Criar);
            app.CreatePerOwinContext<GerenciadorDeUsuarios>(GerenciadorDeUsuarios.Criar);
            app.CreatePerOwinContext<GerenciadorDeLogin>(GerenciadorDeLogin.Criar);

            // A configuracao e lida UMA vez e passada para os dois middlewares.
            // Ler o Web.config duas vezes funcionaria, mas abriria espaco para
            // os dois discordarem no dia em que alguem mudasse so um lado.
            var configuracao = new ConfiguracaoDoWebConfig();

            ConfigurarCookie(app, configuracao);
            ConfigurarJwtParaApi(app, configuracao);
        }

        private static void ConfigurarCookie(IAppBuilder app, IConfiguracaoDaAplicacao configuracao)
        {
            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {
                AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie,

                // Para onde mandar quem nao esta logado.
                LoginPath = new PathString("/Conta/Login"),

                // Sessao de 8 horas (um dia de trabalho).
                ExpireTimeSpan = TimeSpan.FromHours(8),

                // SlidingExpiration: o prazo reinicia a cada requisicao, entao
                // quem esta usando o sistema nao e deslogado no meio do trabalho.
                SlidingExpiration = true,

                CookieHttpOnly = true,   // JavaScript NAO le o cookie -> mitiga XSS
                CookieSameSite = SameSiteMode.Lax, // mitiga CSRF

                // === A FLAG Secure DO COOKIE DE AUTENTICACAO ===
                //
                // Secure faz o navegador enviar o cookie APENAS por HTTPS. Sem
                // ela, basta uma unica requisicao em HTTP (um link antigo, um
                // redirecionamento mal feito) para o cookie de sessao trafegar
                // em texto puro e poder ser capturado na rede.
                //
                // >>> POR QUE ISTO DEPENDE DO AMBIENTE, E NAO E SEMPRE Always? <<<
                //
                // Em desenvolvimento muita gente roda em http://localhost. Com
                // Always, o navegador simplesmente nao devolveria o cookie e o
                // login "nao funcionaria" - sem nenhuma mensagem de erro, que e
                // o pior tipo de problema para diagnosticar.
                //
                // Entao: desenvolvimento usa SameAsRequest, producao usa Always.
                //
                // >>> E POR QUE ISTO **NAO** ESTA NO Web.Release.config? <<<
                //
                // Porque a chave <httpCookies requireSSL="true"> de la governa os
                // cookies emitidos pelo System.Web (sessao) e NAO tem efeito
                // algum sobre este cookie, que e emitido pelo middleware do OWIN
                // e obedece somente a propriedade abaixo.
                //
                // Confiar no Web.Release.config para isto era um erro real deste
                // projeto: a documentacao prometia "Secure em producao" e o
                // codigo nao entregava (veja docs/docs.md, secao 29).
                CookieSecure = configuracao.AmbienteDeDesenvolvimento
                    ? CookieSecureOption.SameAsRequest
                    : CookieSecureOption.Always,

                Provider = new CookieAuthenticationProvider
                {
                    // ================================================================
                    // API DEVE RESPONDER 401 - NUNCA REDIRECIONAR PARA O LOGIN
                    // ================================================================
                    //
                    // Por padrao, quando algo devolve 401, o middleware de cookie
                    // "ajuda" transformando a resposta em um 302 para a tela de
                    // login. Isso e o certo para o NAVEGADOR e o errado para a API.
                    //
                    // O cliente de API (app, integracao, script) pede JSON e recebe
                    // 302 + o HTML da tela de login. O resultado sao bugs bizarros:
                    //   - a biblioteca cliente tenta desserializar HTML como JSON;
                    //   - o codigo "if (status == 401)" nunca e acionado;
                    //   - o log mostra 200 no fim, porque o redirect foi seguido.
                    //
                    // A correcao: em /api, nao redirecione - apenas devolva 401 e
                    // deixe o cliente decidir o que fazer (renovar o token, avisar
                    // o usuario, tentar de novo).
                    //
                    // Este e um dos ajustes mais esquecidos ao adicionar uma API a
                    // um projeto MVC que ja existe.
                    OnApplyRedirect = contexto =>
                    {
                        if (contexto.Request.Path.StartsWithSegments(new PathString("/api")))
                        {
                            contexto.Response.StatusCode = 401;
                            return;
                        }

                        contexto.Response.Redirect(contexto.RedirectUri);
                    },

                    // === REVALIDACAO PERIODICA DA IDENTIDADE ===
                    //
                    // O cookie e um retrato do momento do login. Se um
                    // administrador remover a role de alguem que esta logado, o
                    // cookie antigo continuaria dizendo "sou Admin" ate expirar.
                    //
                    // Esta configuracao faz o Identity reconferir o usuario no
                    // banco a cada 30 minutos e reemitir as claims. Ela tambem e
                    // o que faz "trocar a senha derruba as outras sessoes"
                    // funcionar, atraves do SecurityStamp.
                    //
                    // Por que 30 minutos e nao a cada requisicao? Porque a cada
                    // requisicao seria uma consulta a mais em TODA pagina. E um
                    // equilibrio entre seguranca e custo - e voce deve saber que
                    // existe essa janela.
                    OnValidateIdentity = SecurityStampValidator
                        .OnValidateIdentity<GerenciadorDeUsuarios, Usuario, string>(
                            validateInterval: TimeSpan.FromMinutes(30),
                            regenerateIdentityCallback: (gerenciador, usuario) =>
                                usuario.GerarIdentidadeAsync(gerenciador),
                            getUserIdCallback: identidade => identidade.GetUserId())
                }
            });

            // === COOKIE TEMPORARIO DO 2FA ===
            //
            // Entre "senha correta" e "codigo confirmado", o usuario esta em um
            // limbo: ele provou a senha, mas ainda NAO esta autenticado.
            //
            // Este cookie separado guarda esse estado intermediario. Ele:
            //   - dura apenas 10 minutos;
            //   - NAO da acesso a nada do sistema;
            //   - serve so para a tela de 2FA saber de quem e o codigo.
            //
            // Sem isso, a alternativa seria passar o Id do usuario pela URL ou
            // por um campo escondido - e ai qualquer um trocaria o valor e
            // passaria a validar o codigo de outra pessoa.
            app.UseTwoFactorSignInCookie(
                DefaultAuthenticationTypes.TwoFactorCookie,
                TimeSpan.FromMinutes(10));
        }

        /// <summary>
        /// Middleware que valida tokens JWT - aplicado apenas as rotas /api.
        ///
        /// === POR QUE SO EM /api? ===
        /// Porque as telas usam cookie. Aceitar JWT nas telas nao traria beneficio
        /// e aumentaria a superficie de ataque. Cada mecanismo no seu lugar.
        ///
        /// O app.Map abaixo e o que limita o middleware a esse ramo de URLs.
        /// </summary>
        private static void ConfigurarJwtParaApi(IAppBuilder app, IConfiguracaoDaAplicacao configuracao)
        {
            app.Map("/api", api =>
            {
                api.UseJwtBearerAuthentication(new JwtBearerAuthenticationOptions
                {
                    AllowedAudiences = new[] { configuracao.AudienciaDeJwt },

                    IssuerSecurityKeyProviders = new[]
                    {
                        new SymmetricKeyIssuerSecurityKeyProvider(
                            configuracao.EmissorDeJwt,
                            configuracao.ChaveSecretaDeJwt)
                    },

                    TokenValidationParameters = new TokenValidationParameters
                    {
                        // Todas as validacoes LIGADAS. Desligar qualquer uma
                        // destas e um erro de seguranca grave:
                        ValidateIssuer = true,           // quem emitiu fomos nos?
                        ValidIssuer = configuracao.EmissorDeJwt,

                        ValidateAudience = true,         // o token e para esta API?
                        ValidAudience = configuracao.AudienciaDeJwt,

                        ValidateIssuerSigningKey = true, // a assinatura confere?
                        IssuerSigningKey = new SymmetricSecurityKey(configuracao.ChaveSecretaDeJwt),

                        ValidateLifetime = true,         // ainda esta no prazo?

                        // Tolerancia para diferenca de relogio entre servidores.
                        // O padrao do .NET e 5 MINUTOS, o que na pratica faz um
                        // token de 30 minutos valer 35. Reduzimos para 30 segundos.
                        ClockSkew = TimeSpan.FromSeconds(30),

                        NameClaimType = ClaimsIdentityNomeDoUsuario,
                        RoleClaimType = ClaimsIdentityRole
                    }
                });
            });
        }

        // Constantes das claims padrao, repetidas aqui apenas para deixar a
        // configuracao acima legivel sem strings magicas espalhadas.
        private const string ClaimsIdentityNomeDoUsuario = "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name";
        private const string ClaimsIdentityRole = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";
    }
}
