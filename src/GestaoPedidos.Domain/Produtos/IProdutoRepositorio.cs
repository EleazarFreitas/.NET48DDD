using System.Collections.Generic;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Produtos
{
    public interface IProdutoRepositorio
    {
        Produto ObterPorId(int id);

        /// <summary>
        /// Carrega varios produtos de uma vez.
        ///
        /// Este metodo existe para EVITAR O PROBLEMA N+1. Ao finalizar um pedido
        /// com 20 itens, a versao ingenua seria:
        ///
        ///     foreach (var item in pedido.Itens)
        ///         var p = _produtos.ObterPorId(item.ProdutoId);   // 20 SELECTs
        ///
        /// Com este metodo, é 1 SELECT com WHERE Id IN (...).
        /// Veja Application/Pedidos/PedidoAppServico.cs (Finalizar).
        /// </summary>
        IReadOnlyList<Produto> ObterPorIds(IEnumerable<int> ids);

        bool ExisteComSku(string sku, int? idParaIgnorar = null);

        ResultadoPaginado<Produto> Buscar(string termoDeBusca, int? categoriaId, bool? apenasAtivos, Paginacao paginacao);

        /// <summary>
        /// Produtos que podem ser OFERECIDOS em um pedido: ativos E com estoque.
        ///
        /// O criterio esta em Produto.DisponivelParaVenda() - aqui ele apenas
        /// vira um WHERE, para que o filtro aconteca no banco e nao em memoria.
        /// Duplicar a condicao ("Ativo && Estoque > 0") nos dois lugares é o
        /// preco de o EF6 nao conseguir traduzir um metodo da entidade para SQL;
        /// por isso o metodo do dominio continua sendo a fonte da verdade e é
        /// ele que os testes exercitam.
        /// </summary>
        IReadOnlyList<Produto> ListarDisponiveisParaVenda();

        bool ExisteProdutoNaCategoria(int categoriaId);

        /// <summary>
        /// Nao existe Remover(produto) aqui, e isso é proposital: um produto
        /// aparece em pedidos historicos, entao ele é INATIVADO, nunca apagado.
        /// Um metodo de exclusao no contrato seria um convite a quebrar o
        /// historico - e a propria FK do banco recusaria o DELETE.
        /// </summary>
        void Adicionar(Produto produto);
    }
}
