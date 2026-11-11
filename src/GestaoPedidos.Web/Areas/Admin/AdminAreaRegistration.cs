using System.Web.Mvc;

namespace GestaoPedidos.Web.Areas.Admin
{
    /// <summary>
    /// Registro da AREA administrativa.
    ///
    /// === O QUE E UMA AREA? ===
    /// E um "sub-site" dentro da aplicacao, com Controllers e Views proprios.
    /// Serve para separar modulos que tem publico e proposito diferentes.
    ///
    /// Aqui a separacao e por NIVEL DE ACESSO: tudo que esta em /Admin exige a
    /// role Administrador. Ter a area separada torna essa fronteira VISIVEL na
    /// estrutura de pastas - voce enxerga o que e administrativo so de olhar o
    /// Solution Explorer.
    ///
    /// A URL fica /Admin/Usuarios/Index em vez de /Usuarios/Index, o que tambem
    /// evita colisao de nomes: e perfeitamente possivel existir um
    /// ClientesController normal e um administrativo.
    ///
    /// ATENCAO: a area NAO protege nada sozinha. A protecao vem do
    /// [Authorize(Roles = "Administrador")] em ControllerAdministrativoBase.
    /// Pasta separada e organizacao; autorizacao e codigo.
    /// </summary>
    public class AdminAreaRegistration : AreaRegistration
    {
        public override string AreaName
        {
            get { return "Admin"; }
        }

        public override void RegisterArea(AreaRegistrationContext contexto)
        {
            contexto.MapRoute(
                "Admin_default",
                "Admin/{controller}/{action}/{id}",
                new { action = "Index", id = UrlParameter.Optional },

                // namespaces evita ambiguidade quando existe um Controller com o
                // mesmo nome fora da area. Sem isso, o MVC lanca um erro dizendo
                // que encontrou dois controllers chamados "ClientesController" e
                // nao sabe qual usar.
                new[] { "GestaoPedidos.Web.Areas.Admin.Controllers" });
        }
    }
}
