using System.Web.Mvc;
using GestaoPedidos.Application.Relatorios;

namespace GestaoPedidos.Web.Controllers
{
    /// <summary>
    /// Pagina inicial: um painel com os numeros do negocio.
    ///
    /// Repare que ele usa IConsultaDeRelatorios, e nao os repositorios. O motivo
    /// esta explicado em Application/Relatorios/IConsultaDeRelatorios.cs: para
    /// mostrar CONTAGENS, carregar agregados inteiros seria desperdicio enorme.
    /// </summary>
    [Authorize]
    public class HomeController : Controller
    {
        private readonly IConsultaDeRelatorios _relatorios;

        public HomeController(IConsultaDeRelatorios relatorios)
        {
            _relatorios = relatorios;
        }

        public ActionResult Index()
        {
            return View(_relatorios.ObterResumoDoDashboard());
        }

        [AllowAnonymous]
        public ActionResult Sobre()
        {
            return View();
        }
    }

    /// <summary>
    /// Paginas de erro. Sao publicas ([AllowAnonymous]), como as de login,
    /// cadastro, recuperacao de senha, confirmacao de e-mail, codigo de 2FA e
    /// a pagina "Sobre" - afinal, um erro pode acontecer antes de o usuario
    /// se autenticar.
    ///
    /// Elas sao apontadas pelo customErrors do Web.config e pelo
    /// TratamentoDeErroFilter.
    /// </summary>
    [AllowAnonymous]
    public class ErroController : Controller
    {
        public ActionResult Geral()
        {
            Response.StatusCode = 500;
            Response.TrySkipIisCustomErrors = true;
            return View();
        }

        public ActionResult NaoEncontrado()
        {
            // O status HTTP precisa ser 404 de verdade, e nao 200 com um texto
            // dizendo "nao encontrado". Ferramentas de monitoramento, buscadores
            // e clientes de API leem o STATUS, nao o texto da pagina.
            Response.StatusCode = 404;
            Response.TrySkipIisCustomErrors = true;
            return View();
        }

        public ActionResult AcessoNegado()
        {
            // 403 = "eu sei quem voce e, mas voce nao pode".
            // Diferente de 401 = "nao sei quem voce e, faca login".
            Response.StatusCode = 403;
            Response.TrySkipIisCustomErrors = true;
            return View();
        }
    }
}
