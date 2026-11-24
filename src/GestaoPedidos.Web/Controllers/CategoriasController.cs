using System.Web.Mvc;
using GestaoPedidos.Application.Categorias;
using GestaoPedidos.Web.Models;

namespace GestaoPedidos.Web.Controllers
{
    /// <summary>
    /// CRUD de Categorias - o Controller mais simples do sistema.
    ///
    /// Use este arquivo como MODELO ao criar um Controller novo (docs/docs.md,
    /// secao 25): ele mostra o esqueleto minimo de um CRUD completo em MVC 5,
    /// sem nada superfluo.
    ///
    /// Compare com ClientesController: o padrao é identico, mas aqui ha menos
    /// codigo simplesmente porque o problema é menor. Consistencia esta no
    /// desenho; volume acompanha a complexidade real.
    /// </summary>
    [Authorize]
    public class CategoriasController : Controller
    {
        private readonly ICategoriaAppServico _categorias;

        public CategoriasController(ICategoriaAppServico categorias)
        {
            _categorias = categorias;
        }

        public ActionResult Index(string termoDeBusca, int pagina = 1)
        {
            var resultado = _categorias.Listar(termoDeBusca, pagina, 20);

            return View(CategoriaListaViewModel.De(resultado, termoDeBusca));
        }

        public ActionResult Novo()
        {
            return View("Formulario", new DadosDaCategoria());
        }

        [HttpPost]
        public ActionResult Novo(DadosDaCategoria modelo)
        {
            if (!ModelState.IsValid) return View("Formulario", modelo);

            _categorias.Criar(modelo);

            TempData["MensagemDeSucesso"] = "Categoria criada com sucesso.";

            return RedirectToAction("Index");
        }

        public ActionResult Editar(int id)
        {
            var categoria = _categorias.ObterPorId(id);

            if (categoria == null) return HttpNotFound();

            ViewBag.Id = id;

            return View("Formulario", new DadosDaCategoria
            {
                Nome = categoria.Nome,
                Descricao = categoria.Descricao
            });
        }

        [HttpPost]
        public ActionResult Editar(int id, DadosDaCategoria modelo)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Id = id;
                return View("Formulario", modelo);
            }

            _categorias.Atualizar(id, modelo);

            TempData["MensagemDeSucesso"] = "Categoria atualizada com sucesso.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        public ActionResult Inativar(int id)
        {
            _categorias.Inativar(id);

            TempData["MensagemDeSucesso"] = "Categoria inativada.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        public ActionResult Reativar(int id)
        {
            _categorias.Reativar(id);

            // Toda action de escrita da um retorno visivel (checklist da secao 25
            // de docs/docs.md). Esta ja ficou sem - e a ausencia de mensagem
            // deixa de significar "deu errado" quando ha acoes que nao avisam.
            TempData["MensagemDeSucesso"] = "Categoria reativada.";

            return RedirectToAction("Index");
        }

        /// <summary>
        /// Exclusao FISICA - restrita a Administrador.
        ///
        /// Note a diferenca em relacao as actions acima: [Authorize(Roles = ...)]
        /// exige AUTORIZACAO alem da autenticacao. Um Vendedor logado consegue
        /// criar e editar categorias, mas recebe 403 ao tentar excluir.
        ///
        /// A regra que impede excluir categoria com produtos esta no
        /// CategoriaAppServico (com a FK do banco como garantia final) - nao aqui.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "Administrador")]
        public ActionResult Excluir(int id)
        {
            _categorias.Excluir(id);

            TempData["MensagemDeSucesso"] = "Categoria excluida.";

            return RedirectToAction("Index");
        }
    }
}
