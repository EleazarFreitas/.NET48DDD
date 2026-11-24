using Microsoft.Owin;
using Owin;

// Este atributo diz ao OWIN qual classe iniciar. Sem ele, nada de autenticacao
// funciona e o erro nao aponta para ca - ele simplesmente nao acontece.
[assembly: OwinStartup(typeof(GestaoPedidos.Web.Startup))]

namespace GestaoPedidos.Web
{
    /// <summary>
    /// Ponto de entrada do OWIN. O metodo Configuration roda uma vez, na
    /// inicializacao da aplicacao, antes da primeira requisicao.
    ///
    /// A classe é "partial": a parte de autenticacao esta em
    /// App_Start/Startup.Auth.cs. Separamos porque a configuracao de
    /// autenticacao é grande e merece um arquivo proprio - e é o arquivo que
    /// voce vai abrir quando precisar mexer em login, cookie ou JWT.
    /// </summary>
    public partial class Startup
    {
        public void Configuration(IAppBuilder app)
        {
            ConfigurarAutenticacao(app);
        }
    }
}
