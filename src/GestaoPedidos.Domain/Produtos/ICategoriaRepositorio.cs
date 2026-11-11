using System.Collections.Generic;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Produtos
{
    public interface ICategoriaRepositorio
    {
        Categoria ObterPorId(int id);

        bool ExisteComNome(string nome, int? idParaIgnorar = null);

        ResultadoPaginado<Categoria> Buscar(string termoDeBusca, Paginacao paginacao);

        /// <summary>
        /// Lista usada para preencher o &lt;select&gt; do cadastro de produto.
        ///
        /// Nao ha paginacao aqui de proposito: a quantidade de categorias e
        /// pequena e limitada por natureza. Paginar um combo de 15 itens seria
        /// complexidade sem beneficio. Se um dia houver 5.000 categorias, a tela
        /// vira um autocomplete - e ai este metodo muda junto.
        /// </summary>
        IReadOnlyList<Categoria> ListarAtivas();

        void Adicionar(Categoria categoria);
        void Remover(Categoria categoria);
    }
}
