using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Produtos;

namespace GestaoPedidos.Domain.Pedidos
{
    /// <summary>
    /// SERVICO DE DOMINIO - e este o unico do sistema.
    ///
    /// QUANDO CRIAR UM DOMAIN SERVICE?
    /// Somente quando a regra e claramente de negocio, mas NAO cabe dentro de uma
    /// unica entidade porque envolve varios agregados. E o caso aqui:
    ///
    ///     "ao fechar um pedido, todo item precisa ter estoque; se um unico
    ///      item faltar, NADA e baixado."
    ///
    /// Essa regra fala de Pedido E de varios Produtos ao mesmo tempo.
    ///   - Colocar no Pedido?  O pedido passaria a mexer no estoque de outro
    ///                         agregado - acoplamento errado.
    ///   - Colocar no Produto? O produto nao conhece o pedido inteiro, so a si mesmo.
    ///   - Colocar no Application Service? Ai seria regra de NEGOCIO morando na
    ///                         camada de orquestracao. Amanha a API precisaria da
    ///                         mesma regra e alguem copiaria o codigo.
    ///
    /// Entao ele fica aqui: no dominio, sem depender de nada de infraestrutura.
    ///
    /// REPARE: esta classe NAO recebe repositorio nenhum. Ela recebe os produtos
    /// JA CARREGADOS. Quem busca no banco e a camada de aplicacao - buscar e
    /// infraestrutura, decidir e dominio. Como consequencia, esta classe e
    /// testavel sem banco algum e sem nenhum mock.
    /// Veja tests/GestaoPedidos.UnitTests/Dominio/ReservaDeEstoqueTestes.cs.
    ///
    /// E TAMBEM NAO TEM INTERFACE (IReservaDeEstoque). Por que?
    /// Porque nao ha segunda implementacao possivel nem nada para substituir em
    /// teste: e logica pura e deterministica. Criar a interface so adicionaria um
    /// arquivo e um salto a mais para o leitor seguir. Interface serve para
    /// inverter dependencia ou permitir troca - nenhum dos dois se aplica aqui.
    /// </summary>
    public class ReservaDeEstoque
    {
        /// <summary>
        /// Baixa o estoque de todos os itens do pedido.
        ///
        /// A operacao e "tudo ou nada": primeiro VERIFICAMOS todos os itens e so
        /// depois alteramos. Se verificassemos e baixassemos no mesmo laco, um
        /// pedido com 5 itens onde o 4o falta deixaria 3 produtos ja baixados na
        /// memoria. O EF nao salvaria (a excecao aborta o SaveChanges), mas o
        /// codigo estaria certo por acidente - e alguem, ao reorganizar o metodo,
        /// transformaria isso em bug de estoque. Corretude nao deve depender de sorte.
        /// </summary>
        public void Baixar(Pedido pedido, IReadOnlyList<Produto> produtos)
        {
            if (pedido == null) throw new ExcecaoDeDominio("Pedido e obrigatorio.");
            if (produtos == null) throw new ExcecaoDeDominio("Lista de produtos e obrigatoria.");

            var porId = produtos.ToDictionary(p => p.Id);

            // FASE 1 - verificar tudo.
            var indisponiveis = new List<string>();

            foreach (var item in pedido.Itens)
            {
                Produto produto;
                if (!porId.TryGetValue(item.ProdutoId, out produto))
                    throw new ExcecaoDeDominio(
                        string.Format("O produto {0} nao foi encontrado no catalogo.", item.NomeDoProduto));

                if (!produto.TemEstoqueDisponivel(item.Quantidade))
                    indisponiveis.Add(string.Format("{0} (disponivel: {1}, pedido: {2})",
                        produto.Nome, produto.QuantidadeEmEstoque, item.Quantidade));
            }

            if (indisponiveis.Any())
                throw new ExcecaoDeDominio(
                    "Nao ha estoque suficiente para: " + string.Join("; ", indisponiveis) + ".");

            // FASE 2 - so agora alterar.
            foreach (var item in pedido.Itens)
                porId[item.ProdutoId].BaixarEstoque(item.Quantidade);
        }

        /// <summary>
        /// Devolve os itens ao estoque quando um pedido ja finalizado e cancelado.
        /// Nao ha "fase de verificacao" aqui: repor estoque nunca falha por regra
        /// de negocio (o estoque so cresce).
        /// </summary>
        public void Repor(Pedido pedido, IReadOnlyList<Produto> produtos)
        {
            if (pedido == null) throw new ExcecaoDeDominio("Pedido e obrigatorio.");
            if (produtos == null) throw new ExcecaoDeDominio("Lista de produtos e obrigatoria.");

            var porId = produtos.ToDictionary(p => p.Id);

            foreach (var item in pedido.Itens)
            {
                Produto produto;
                if (porId.TryGetValue(item.ProdutoId, out produto))
                    produto.ReporEstoque(item.Quantidade);

                // Produto que nao existe mais (foi excluido do catalogo) e ignorado
                // de proposito: nao ha onde repor, e impedir o CANCELAMENTO de um
                // pedido por causa disso puniria o usuario por um dado antigo.
            }
        }
    }
}
