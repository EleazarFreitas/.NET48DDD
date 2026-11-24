using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Web;
using GestaoPedidos.Application.Produtos;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Web.Models
{
    /// <summary>
    /// ViewModel da LISTAGEM de produtos: resultados + estado dos filtros.
    ///
    /// Segue o mesmo padrao de ClienteListaViewModel, e pelo mesmo motivo: os
    /// parametros de paginacao saem de ValoresDeRota(), em um lugar so. Esta
    /// tela ja montou o dicionario de filtros a mao dentro da View (e lia o
    /// filtro por ViewBag) - funcionava, mas era a excecao convivendo com a
    /// regra "Model por padrao" da secao 04 de docs/docs.md, e cada filtro novo
    /// precisaria ser lembrado em dois lugares.
    /// </summary>
    public class ProdutoListaViewModel
    {
        public IReadOnlyList<ProdutoDto> Produtos { get; set; }

        [Display(Name = "Buscar")]
        public string TermoDeBusca { get; set; }

        [Display(Name = "Categoria")]
        public int? CategoriaId { get; set; }

        [Display(Name = "Situacao")]
        public bool? ApenasAtivos { get; set; }

        public int PaginaAtual { get; set; }
        public int TotalDePaginas { get; set; }
        public int TotalDeItens { get; set; }

        public static ProdutoListaViewModel De(ResultadoPaginado<ProdutoDto> resultado, FiltroDeProdutos filtro)
        {
            return new ProdutoListaViewModel
            {
                Produtos = resultado.Itens,
                TermoDeBusca = filtro.TermoDeBusca,
                CategoriaId = filtro.CategoriaId,
                ApenasAtivos = filtro.ApenasAtivos,
                PaginaAtual = resultado.PaginaAtual,
                TotalDePaginas = resultado.TotalDePaginas,
                TotalDeItens = resultado.TotalDeItens
            };
        }

        /// <summary>
        /// Os filtros atuais como dicionario de rota, para os links de paginacao.
        /// Filtro vazio fica de fora (URL limpa). Veja o comentario equivalente
        /// em ClienteListaViewModel.
        /// </summary>
        public Dictionary<string, object> ValoresDeRota()
        {
            var valores = new Dictionary<string, object>();

            if (!string.IsNullOrWhiteSpace(TermoDeBusca)) valores["termoDeBusca"] = TermoDeBusca;
            if (CategoriaId.HasValue) valores["categoriaId"] = CategoriaId.Value;
            if (ApenasAtivos.HasValue) valores["apenasAtivos"] = ApenasAtivos.Value;

            return valores;
        }
    }

    public class ProdutoFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Informe o nome do produto.")]
        [StringLength(150)]
        [Display(Name = "Nome")]
        public string Nome { get; set; }

        [Required(ErrorMessage = "Informe o SKU.")]
        [StringLength(30)]
        [Display(Name = "SKU (codigo interno)")]
        public string Sku { get; set; }

        [StringLength(1000)]
        [Display(Name = "Descricao")]
        [DataType(DataType.MultilineText)]
        public string Descricao { get; set; }

        [Required(ErrorMessage = "Informe o preco.")]
        // Range com valor minimo acima de zero: a regra "preco > 0" tambem existe
        // no dominio (Produto.ValidarPreco). Aqui é para o usuario ver o erro no
        // campo, sem ida ao servidor. Validacao em duas camadas nao é duplicacao
        // ruim: uma é experiencia, a outra é garantia.
        [Range(0.01, 9999999, ErrorMessage = "O preco deve ser maior que zero.")]
        [Display(Name = "Preco")]
        public decimal Preco { get; set; }

        [Required(ErrorMessage = "Selecione a categoria.")]
        [Range(1, int.MaxValue, ErrorMessage = "Selecione a categoria.")]
        [Display(Name = "Categoria")]
        public int CategoriaId { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "O estoque nao pode ser negativo.")]
        [Display(Name = "Quantidade em estoque")]
        public int QuantidadeEmEstoque { get; set; }

        /// <summary>
        /// A imagem so existe no ViewModel da Web. O Controller a converte para
        /// ArquivoParaUpload antes de entregar a Application - veja
        /// ProdutosController.ConverterArquivo.
        /// </summary>
        [Display(Name = "Imagem do produto (JPG, PNG ou GIF - ate 2 MB)")]
        public HttpPostedFileBase Imagem { get; set; }

        public string UrlDaImagemAtual { get; set; }

        public bool EhEdicao { get { return Id > 0; } }

        public static ProdutoFormViewModel De(ProdutoDto dto)
        {
            return new ProdutoFormViewModel
            {
                Id = dto.Id,
                Nome = dto.Nome,
                Sku = dto.Sku,
                Descricao = dto.Descricao,
                Preco = dto.Preco,
                CategoriaId = dto.CategoriaId,
                QuantidadeEmEstoque = dto.QuantidadeEmEstoque,
                UrlDaImagemAtual = dto.UrlDaImagem
            };
        }
    }
}
