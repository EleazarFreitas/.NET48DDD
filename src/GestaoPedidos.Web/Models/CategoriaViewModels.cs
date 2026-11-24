using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using GestaoPedidos.Application.Categorias;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Web.Models
{
    /// <summary>
    /// ViewModel da LISTAGEM de categorias.
    ///
    /// Categoria é o CRUD mais simples do sistema, e o formulario usa o proprio
    /// DTO da Application como model (veja Views/Categorias/Formulario.cshtml).
    /// A listagem, porem, ganha um ViewModel - e vale entender por que a
    /// excecao do formulario nao se estende a ela:
    ///
    ///   - o formulario tem UM campo e nenhum estado alem dele;
    ///   - a listagem tem resultados + filtro + paginacao, e os links de
    ///     paginacao precisam repetir o filtro. Esse "repetir" é o ValoresDeRota,
    ///     que precisa de um lugar para morar. Antes morava na View, lendo o
    ///     termo por ViewBag - e era a unica listagem do sistema fora do padrao.
    ///
    /// Consistencia esta no desenho: as quatro listagens (Clientes, Produtos,
    /// Categorias, Auditoria) alimentam _Paginacao.cshtml do mesmo jeito.
    /// </summary>
    public class CategoriaListaViewModel
    {
        public IReadOnlyList<CategoriaDto> Categorias { get; set; }

        [Display(Name = "Buscar")]
        public string TermoDeBusca { get; set; }

        public int PaginaAtual { get; set; }
        public int TotalDePaginas { get; set; }
        public int TotalDeItens { get; set; }

        public static CategoriaListaViewModel De(ResultadoPaginado<CategoriaDto> resultado, string termoDeBusca)
        {
            return new CategoriaListaViewModel
            {
                Categorias = resultado.Itens,
                TermoDeBusca = termoDeBusca,
                PaginaAtual = resultado.PaginaAtual,
                TotalDePaginas = resultado.TotalDePaginas,
                TotalDeItens = resultado.TotalDeItens
            };
        }

        /// <summary>
        /// Os filtros atuais como dicionario de rota, para os links de paginacao.
        /// Veja o comentario em ClienteListaViewModel.ValoresDeRota.
        /// </summary>
        public Dictionary<string, object> ValoresDeRota()
        {
            var valores = new Dictionary<string, object>();

            if (!string.IsNullOrWhiteSpace(TermoDeBusca)) valores["termoDeBusca"] = TermoDeBusca;

            return valores;
        }
    }
}
