using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Pedidos
{
    /// <summary>
    /// Item do pedido. E uma ENTIDADE (tem Id proprio), mas NAO e um Aggregate Root:
    /// ele so existe dentro de um Pedido e so pode ser manipulado atraves dele.
    ///
    /// Por isso todos os metodos aqui sao "internal": apenas o proprio assembly
    /// do dominio (na pratica, a classe Pedido) consegue chamar. O Controller ou
    /// o Application Service nao conseguem fazer item.AlterarQuantidade(999) por
    /// fora e furar as regras do pedido. O compilador vira o guardiao da regra.
    ///
    /// DECISAO IMPORTANTE - COPIA DE DADOS:
    /// guardamos NomeDoProduto e PrecoUnitario aqui, duplicando o que esta no
    /// cadastro de Produto. Isso NAO e erro de normalizacao, e requisito:
    /// se o preco do produto subir amanha, um pedido fechado ontem tem que
    /// continuar valendo o preco de ontem. Um pedido e um documento historico.
    /// Se lessemos o preco de Produto na hora de exibir, o valor de pedidos
    /// antigos mudaria sozinho - um bug gravissimo em qualquer sistema de vendas.
    /// </summary>
    public class ItemDoPedido : Entidade
    {
        public int PedidoId { get; private set; }
        public int ProdutoId { get; private set; }
        public string NomeDoProduto { get; private set; }
        public Dinheiro PrecoUnitario { get; private set; }
        public int Quantidade { get; private set; }

        protected ItemDoPedido() { }

        internal ItemDoPedido(int produtoId, string nomeDoProduto, Dinheiro precoUnitario, int quantidade)
        {
            ExcecaoDeDominio.Se(produtoId <= 0, "Produto invalido no item do pedido.");
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(nomeDoProduto), "Nome do produto e obrigatorio no item.");
            if (precoUnitario == null) throw new ExcecaoDeDominio("Preco unitario e obrigatorio no item.");
            ValidarQuantidade(quantidade);

            ProdutoId = produtoId;
            NomeDoProduto = nomeDoProduto;
            PrecoUnitario = precoUnitario;
            Quantidade = quantidade;
        }

        /// <summary>
        /// Subtotal e CALCULADO, nunca armazenado.
        ///
        /// Guardar o subtotal em coluna abre espaco para ele ficar dessincronizado
        /// do preco x quantidade (basta um caminho de codigo esquecer de recalcular).
        /// Valor derivado deve ser derivado. Se um dia houver problema de
        /// performance em relatorio, a solucao e a consulta calcular no SQL - nao
        /// desnormalizar o modelo de escrita.
        /// </summary>
        public Dinheiro Subtotal
        {
            get { return PrecoUnitario.Multiplicar(Quantidade); }
        }

        internal void AlterarQuantidade(int novaQuantidade)
        {
            ValidarQuantidade(novaQuantidade);
            Quantidade = novaQuantidade;
        }

        internal void AcrescentarQuantidade(int quantidadeAdicional)
        {
            ValidarQuantidade(quantidadeAdicional);
            AlterarQuantidade(Quantidade + quantidadeAdicional);
        }

        private static void ValidarQuantidade(int quantidade)
        {
            ExcecaoDeDominio.Se(quantidade <= 0, "Quantidade do item deve ser maior que zero.");
            ExcecaoDeDominio.Se(quantidade > 1000, "Quantidade do item nao pode ultrapassar 1000 unidades.");
        }
    }
}
