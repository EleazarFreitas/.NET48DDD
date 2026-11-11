using System.Web;
using System.Web.Mvc;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Categorias;
using GestaoPedidos.Application.Produtos;
using GestaoPedidos.Web.Models;

namespace GestaoPedidos.Web.Controllers
{
    /// <summary>
    /// CRUD de Produtos. Alem do basico, este Controller demonstra UPLOAD DE
    /// ARQUIVO - veja o metodo ConverterArquivo e o comentario sobre ele.
    ///
    /// AUTORIZACAO: leitura para qualquer usuario logado; ESCRITA so para o
    /// Administrador. O catalogo define preco e, portanto, receita - por isso
    /// as actions Novo, Editar, Inativar e Reativar carregam
    /// [Authorize(Roles = "Administrador")], exatamente como as actions de
    /// escrita de ProdutosApiController. As duas portas precisam espelhar uma
    /// a outra: se a tela deixasse e a API nao (ou o contrario), a porta mais
    /// permissiva viraria o caminho facil para fazer o que a outra proibe.
    ///
    /// Este Controller JA FOI diferente: tinha so [Authorize] na classe, e
    /// qualquer Vendedor alterava preco pela tela enquanto a API recusava.
    /// A documentacao afirmava o oposto - e ninguem percebeu porque quem revisa
    /// a tela nao abre o controller da API. Veja docs/docs.md, secao 21.
    /// </summary>
    [Authorize]
    public class ProdutosController : Controller
    {
        private readonly IProdutoAppServico _produtos;
        private readonly ICategoriaAppServico _categorias;
        private readonly IArmazenamentoDeArquivos _arquivos;
        private readonly IConfiguracaoDaAplicacao _configuracao;

        public ProdutosController(IProdutoAppServico produtos,
                                  ICategoriaAppServico categorias,
                                  IArmazenamentoDeArquivos arquivos,
                                  IConfiguracaoDaAplicacao configuracao)
        {
            _produtos = produtos;
            _categorias = categorias;
            _arquivos = arquivos;
            _configuracao = configuracao;
        }

        public ActionResult Index(string termoDeBusca, int? categoriaId, bool? apenasAtivos, int pagina = 1)
        {
            var filtro = new FiltroDeProdutos
            {
                TermoDeBusca = termoDeBusca,
                CategoriaId = categoriaId,
                ApenasAtivos = apenasAtivos,
                Pagina = pagina
            };

            CarregarCategorias(categoriaId);

            return View(ProdutoListaViewModel.De(_produtos.Listar(filtro), filtro));
        }

        public ActionResult Detalhes(int id)
        {
            var produto = _produtos.ObterPorId(id);

            if (produto == null) return HttpNotFound();

            // LINK TEMPORARIO DA IMAGEM.
            //
            // A tela mostra a imagem pela URL normal (que exige sessao) e
            // oferece, ao lado, um link assinado que funciona SEM sessao - para
            // mandar a foto a um cliente por e-mail ou mensagem.
            //
            // Gerado a cada carregamento de pagina, de proposito: assinatura nao
            // e revogavel, entao quanto mais curto o prazo, menor o estrago de
            // um link que vaze. Guardar o link no banco para "reaproveitar" so
            // aumentaria a janela.
            //
            // Note que o Controller nao sabe fazer HMAC nenhum: ele PEDE a URL a
            // IArmazenamentoDeArquivos. Criptografia na camada de apresentacao
            // seria exatamente o tipo de regra fora de lugar que este projeto
            // evita - e o mecanismo esta em
            // Domain/Seguranca/AssinaturaDeLinkTemporario.cs.
            if (!string.IsNullOrEmpty(produto.NomeDoArquivoDeImagem))
            {
                ViewBag.LinkTemporarioDaImagem = _arquivos.ObterUrlAssinada(
                    produto.NomeDoArquivoDeImagem,
                    ProdutoAppServico.PastaDeImagens,
                    _configuracao.ValidadeDeLinkDeArquivo);

                ViewBag.ValidadeDoLinkEmMinutos = (int)_configuracao.ValidadeDeLinkDeArquivo.TotalMinutes;
            }

            return View(produto);
        }

        [Authorize(Roles = "Administrador")]
        public ActionResult Novo()
        {
            CarregarCategorias(null);

            return View("Formulario", new ProdutoFormViewModel());
        }

        [HttpPost]
        [Authorize(Roles = "Administrador")]
        public ActionResult Novo(ProdutoFormViewModel modelo)
        {
            if (!ModelState.IsValid)
            {
                CarregarCategorias(modelo.CategoriaId);
                return View("Formulario", modelo);
            }

            var id = _produtos.Criar(ConverterParaDados(modelo));

            TempData["MensagemDeSucesso"] = "Produto cadastrado com sucesso.";

            return RedirectToAction("Detalhes", new { id });
        }

        [Authorize(Roles = "Administrador")]
        public ActionResult Editar(int id)
        {
            var produto = _produtos.ObterPorId(id);

            if (produto == null) return HttpNotFound();

            CarregarCategorias(produto.CategoriaId);

            return View("Formulario", ProdutoFormViewModel.De(produto));
        }

        [HttpPost]
        [Authorize(Roles = "Administrador")]
        public ActionResult Editar(int id, ProdutoFormViewModel modelo)
        {
            if (!ModelState.IsValid)
            {
                modelo.Id = id;
                CarregarCategorias(modelo.CategoriaId);
                return View("Formulario", modelo);
            }

            _produtos.Atualizar(id, ConverterParaDados(modelo));

            TempData["MensagemDeSucesso"] = "Produto atualizado com sucesso.";

            return RedirectToAction("Detalhes", new { id });
        }

        [HttpPost]
        [Authorize(Roles = "Administrador")]
        public ActionResult Inativar(int id)
        {
            _produtos.Inativar(id);

            TempData["MensagemDeSucesso"] = "Produto inativado.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        [Authorize(Roles = "Administrador")]
        public ActionResult Reativar(int id)
        {
            _produtos.Reativar(id);

            // A mensagem de confirmacao ja faltou aqui (e em
            // CategoriasController.Reativar). O usuario clicava em "Reativar",
            // a pagina recarregava e nada dizia que deu certo - ele so
            // descobria procurando o produto na lista.
            //
            // Consistencia de feedback nao e enfeite: e o que permite confiar na
            // ausencia de mensagem como sinal de que algo deu errado.
            TempData["MensagemDeSucesso"] = "Produto reativado.";

            return RedirectToAction("Index");
        }

        private DadosDoProduto ConverterParaDados(ProdutoFormViewModel modelo)
        {
            return new DadosDoProduto
            {
                Nome = modelo.Nome,
                Sku = modelo.Sku,
                Descricao = modelo.Descricao,
                Preco = modelo.Preco,
                CategoriaId = modelo.CategoriaId,
                QuantidadeEmEstoque = modelo.QuantidadeEmEstoque,
                Imagem = ConverterArquivo(modelo.Imagem)
            };
        }

        /// <summary>
        /// Converte o tipo do ASP.NET (HttpPostedFileBase) no tipo NEUTRO que a
        /// camada Application entende (ArquivoParaUpload).
        ///
        /// === POR QUE ESSA TRADUCAO EXISTE? ===
        /// Porque HttpPostedFileBase vem de System.Web. Se o ProdutoAppServico o
        /// recebesse direto, a camada de casos de uso passaria a depender do
        /// ASP.NET - e so seria testavel dentro de uma requisicao HTTP de verdade.
        ///
        /// Esta e a funcao de uma FRONTEIRA: tipos de framework param aqui.
        /// A conversao custa 12 linhas e mantem tres camadas limpas.
        ///
        /// Retorna null quando nenhum arquivo foi enviado. Isso e importante na
        /// EDICAO: null significa "manter a imagem atual", e nao "apagar a imagem".
        /// Confundir os dois e um bug classico - o usuario edita o preco e perde
        /// a foto do produto.
        /// </summary>
        private static ArquivoParaUpload ConverterArquivo(HttpPostedFileBase arquivo)
        {
            if (arquivo == null || arquivo.ContentLength == 0) return null;

            return new ArquivoParaUpload
            {
                NomeOriginal = arquivo.FileName,
                TipoDeConteudo = arquivo.ContentType,
                TamanhoEmBytes = arquivo.ContentLength,
                Conteudo = arquivo.InputStream
            };
        }

        /// <summary>
        /// Preenche o combo de categorias.
        ///
        /// Precisa ser chamado tambem quando a validacao FALHA: ao devolver a
        /// View com erro, o ViewBag foi reiniciado e o combo apareceria vazio.
        /// Esquecer isso e um dos erros mais comuns em formularios MVC - o
        /// usuario erra um campo e o combo some.
        /// </summary>
        private void CarregarCategorias(int? selecionada)
        {
            ViewBag.Categorias = new SelectList(_categorias.ListarAtivas(), "Id", "Nome", selecionada);
        }
    }
}
