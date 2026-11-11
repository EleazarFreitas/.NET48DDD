using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Produtos;
using GestaoPedidos.UnitTests.Dubles;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Dominio
{
    /// <summary>
    /// Regras do agregado Produto que dizem respeito a ESTOQUE e a
    /// DISPONIBILIDADE PARA VENDA.
    ///
    /// As duas nasceram de defeitos reais do sistema, e por isso os testes daqui
    /// sao, antes de tudo, testes de REGRESSAO:
    ///
    ///   - AjustarEstoque existe porque a tela de edicao mostrava um campo
    ///     "quantidade em estoque" que era silenciosamente descartado;
    ///   - DisponivelParaVenda existe porque o combo "adicionar item" oferecia
    ///     produtos zerados, levando o usuario a um beco sem saida.
    ///
    /// Repare que nenhum teste aqui precisa de banco, de mock ou de qualquer
    /// preparacao: sao regras de uma entidade, e entidade bem modelada e
    /// testavel com tres linhas.
    /// </summary>
    [TestClass]
    public class ProdutoTestes
    {
        // =====================================================================
        // AJUSTE DE ESTOQUE
        // =====================================================================

        [TestMethod]
        public void Ajustar_estoque_define_a_quantidade_informada()
        {
            var produto = Construtor.Produto(estoque: 10);

            produto.AjustarEstoque(42);

            Assert.AreEqual(42, produto.QuantidadeEmEstoque);
        }

        /// <summary>
        /// Ajustar para ZERO precisa funcionar.
        ///
        /// Parece obvio, mas e exatamente o caso que uma validacao apressada
        /// quebraria: "quantidade tem que ser maior que zero" e a regra de
        /// BaixarEstoque e de ReporEstoque (porque la o numero e um movimento),
        /// e nao desta, onde o numero e um SALDO. Zerar o estoque de um produto
        /// descontinuado e uma operacao legitima e comum.
        /// </summary>
        [TestMethod]
        public void Ajustar_estoque_para_zero_e_permitido()
        {
            var produto = Construtor.Produto(estoque: 10);

            produto.AjustarEstoque(0);

            Assert.AreEqual(0, produto.QuantidadeEmEstoque);
        }

        [TestMethod]
        public void Ajustar_estoque_para_valor_negativo_e_recusado()
        {
            var produto = Construtor.Produto(estoque: 10);

            Assert.ThrowsException<ExcecaoDeDominio>(() => produto.AjustarEstoque(-1));

            // O estado NAO pode ter sido alterado pela tentativa recusada. Uma
            // entidade que valida depois de atribuir deixa objetos invalidos em
            // memoria - e alguem grava esse objeto mais adiante.
            Assert.AreEqual(10, produto.QuantidadeEmEstoque);
        }

        // =====================================================================
        // DISPONIBILIDADE PARA VENDA
        // =====================================================================

        [TestMethod]
        public void Produto_ativo_com_estoque_esta_disponivel_para_venda()
        {
            var produto = Construtor.Produto(estoque: 1);

            Assert.IsTrue(produto.DisponivelParaVenda());
        }

        /// <summary>
        /// ESTE E O TESTE DE REGRESSAO DO BUG DO COMBO.
        ///
        /// Antes da correcao, a tela de detalhe do pedido listava produtos
        /// ATIVOS - e um produto ativo com estoque 0 e ativo. O usuario
        /// adicionava, montava o pedido e so descobria o problema ao finalizar.
        ///
        /// Se alguem trocar DisponivelParaVenda por um simples "return Ativo",
        /// este teste falha aqui, em milissegundos, em vez de o defeito voltar
        /// para a tela.
        /// </summary>
        [TestMethod]
        public void Produto_ativo_sem_estoque_NAO_esta_disponivel_para_venda()
        {
            var produto = Construtor.Produto(estoque: 0);

            Assert.IsTrue(produto.Ativo, "O cenario exige um produto ATIVO e zerado.");
            Assert.IsFalse(produto.DisponivelParaVenda());
        }

        [TestMethod]
        public void Produto_inativo_com_estoque_NAO_esta_disponivel_para_venda()
        {
            var produto = Construtor.Produto(estoque: 50);
            produto.Inativar();

            Assert.IsFalse(produto.DisponivelParaVenda());
        }

        /// <summary>
        /// DisponivelParaVenda e TemEstoqueDisponivel respondem a perguntas
        /// PARECIDAS e diferentes - e confundi-las seria facil.
        ///
        ///   DisponivelParaVenda()        -> "posso OFERECER este produto?"
        ///                                   (nao sabe de quantidade nenhuma)
        ///   TemEstoqueDisponivel(qtd)    -> "cabem N unidades no que tenho?"
        ///
        /// Este teste fixa a diferenca: com 3 em estoque o produto E oferecivel,
        /// mas NAO atende a um pedido de 10.
        /// </summary>
        [TestMethod]
        public void Disponivel_para_venda_nao_e_a_mesma_pergunta_que_tem_estoque_suficiente()
        {
            var produto = Construtor.Produto(estoque: 3);

            Assert.IsTrue(produto.DisponivelParaVenda());
            Assert.IsTrue(produto.TemEstoqueDisponivel(3));
            Assert.IsFalse(produto.TemEstoqueDisponivel(10));
        }
    }
}
