using System;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.UnitTests.Dubles;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Dominio
{
    /// <summary>
    /// ============================================================================
    /// TESTES DO AGREGADO PEDIDO
    /// ============================================================================
    ///
    /// === O QUE VALE A PENA TESTAR? ===
    /// Estes testes cobrem REGRAS DE NEGOCIO, que é onde o teste automatizado se
    /// paga. Nao testamos getters, construtores triviais nem mapeamentos:
    ///
    ///   [X] "pedido pago nao pode ter itens alterados"       -> regra. TESTE.
    ///   [X] "desconto de 10% a partir de R$ 1.000"           -> regra. TESTE.
    ///   [X] "nao finalizar pedido sem itens"                 -> regra. TESTE.
    ///   [ ] "a propriedade Nome devolve o nome"              -> nao teste isso.
    ///
    /// Teste escrito so para subir a cobertura nao protege nada e ainda aumenta o
    /// custo de toda refatoracao. Cobertura é consequencia, nao objetivo.
    ///
    /// === POR QUE ESTES TESTES SAO RAPIDOS? ===
    /// Nenhum deles toca em banco, arquivo ou rede - sao objetos puros em memoria.
    /// A suite inteira roda em milissegundos, o que permite executa-la a cada
    /// alteracao. Um teste lento acaba nao sendo executado; e um teste que
    /// ninguem executa nao protege nada.
    ///
    /// === PADRAO AAA (Arrange / Act / Assert) ===
    ///   Arrange (Preparar) - monta o cenario
    ///   Act     (Agir)     - executa a acao testada
    ///   Assert  (Verificar)- confere o resultado
    /// </summary>
    [TestClass]
    public class PedidoTestes
    {
        private static Pedido CriarPedidoEmRascunho()
        {
            var cliente = Construtor.Cliente().ComId(1);

            return Pedido.Criar("PED-2026-000001", cliente, Construtor.Endereco(), Construtor.DataPadrao);
        }

        [TestMethod]
        public void Pedido_novo_nasce_em_rascunho_e_sem_itens()
        {
            var pedido = CriarPedidoEmRascunho();

            Assert.AreEqual(StatusDoPedido.Rascunho, pedido.Status);
            Assert.AreEqual(0, pedido.Itens.Count);
            Assert.IsTrue(pedido.PodeSerEditado());
        }

        [TestMethod]
        public void Cliente_inativo_nao_pode_realizar_pedido()
        {
            var cliente = Construtor.Cliente().ComId(1);
            cliente.Inativar();

            // A regra é verificada ja na CRIACAO, e nao so ao finalizar: nao
            // adianta deixar o usuario montar o carrinho inteiro para avisar no fim.
            var excecao = Assert.ThrowsException<ExcecaoDeDominio>(() =>
                Pedido.Criar("PED-1", cliente, Construtor.Endereco(), Construtor.DataPadrao));

            StringAssert.Contains(excecao.Message, "inativo");
        }

        [TestMethod]
        public void Adicionar_o_mesmo_produto_duas_vezes_soma_a_quantidade()
        {
            var pedido = CriarPedidoEmRascunho();
            var produto = Construtor.Produto(preco: 50m).ComId(10);

            pedido.AdicionarItem(produto, 2);
            pedido.AdicionarItem(produto, 3);

            // Uma linha so, com quantidade somada. Se virassem duas linhas, a
            // tela mostraria o produto repetido e o usuario acharia que é bug.
            Assert.AreEqual(1, pedido.Itens.Count);
            Assert.AreEqual(5, pedido.Itens[0].Quantidade);
            Assert.AreEqual(250m, pedido.Subtotal.Valor);
        }

        [TestMethod]
        public void Produto_inativo_nao_pode_ser_vendido()
        {
            var pedido = CriarPedidoEmRascunho();
            var produto = Construtor.Produto().ComId(10);
            produto.Inativar();

            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.AdicionarItem(produto, 1));
        }

        [TestMethod]
        public void Quantidade_zero_ou_negativa_e_recusada()
        {
            var pedido = CriarPedidoEmRascunho();
            var produto = Construtor.Produto().ComId(10);

            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.AdicionarItem(produto, 0));
            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.AdicionarItem(produto, -1));
        }

        [TestMethod]
        public void Nao_e_possivel_finalizar_pedido_sem_itens()
        {
            var pedido = CriarPedidoEmRascunho();

            var excecao = Assert.ThrowsException<ExcecaoDeDominio>(
                () => pedido.Finalizar(Construtor.DataPadrao));

            StringAssert.Contains(excecao.Message, "sem itens");
        }

        /// <summary>
        /// ESTE É O TESTE MAIS IMPORTANTE DA CLASSE.
        ///
        /// Ele protege a invariante central do agregado: depois de finalizado, o
        /// pedido congela. Sem essa garantia, alguem poderia alterar os itens de
        /// um pedido ja pago e o valor cobrado deixaria de bater com o pedido -
        /// um problema grave e dificil de detectar depois que acontece.
        /// </summary>
        [TestMethod]
        public void Pedido_finalizado_nao_permite_alterar_itens()
        {
            var pedido = CriarPedidoEmRascunho();
            var produto = Construtor.Produto().ComId(10);

            pedido.AdicionarItem(produto, 1);
            pedido.Finalizar(Construtor.DataPadrao);

            Assert.AreEqual(StatusDoPedido.AguardandoPagamento, pedido.Status);
            Assert.IsFalse(pedido.PodeSerEditado());

            // As TRES formas de mexer nos itens devem ser recusadas.
            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.AdicionarItem(produto, 1));
            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.RemoverItem(produto.Id));
            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.AlterarQuantidadeDoItem(produto.Id, 5));
        }

        // ====================================================================
        // DESCONTO POR VOLUME: 5% A PARTIR DE R$ 500, 10% A PARTIR DE R$ 1.000.
        // ("a partir de", e nao "acima de": a comparacao em Pedido.Desconto é
        // >=, e exatamente R$ 500,00 ja ganha os 5%.)
        //
        // Repare nos valores escolhidos: testamos EXATAMENTE NA FRONTEIRA
        // (499,96 / 500,00 / 999,99 / 1.000,00) - logo abaixo e em cima de
        // cada faixa. É ali que moram os erros de "maior" vs "maior ou igual",
        // o classico erro de um a mais/um a menos. Testar so com 300 e 2.000
        // passaria mesmo com a comparacao errada.
        // ====================================================================

        [TestMethod]
        public void Sem_desconto_abaixo_de_quinhentos_reais()
        {
            var pedido = CriarPedidoEmRascunho();

            // 4 x 124,99 = 499,96
            pedido.AdicionarItem(Construtor.Produto(preco: 124.99m).ComId(10), 4);

            Assert.AreEqual(0m, pedido.Desconto.Valor);
            Assert.AreEqual(499.96m, pedido.Total.Valor);
        }

        [TestMethod]
        public void Desconto_de_cinco_por_cento_a_partir_de_quinhentos_reais()
        {
            var pedido = CriarPedidoEmRascunho();

            // 5 x 100 = 500 (exatamente na fronteira)
            pedido.AdicionarItem(Construtor.Produto(preco: 100m).ComId(10), 5);

            Assert.AreEqual(500m, pedido.Subtotal.Valor);
            Assert.AreEqual(25m, pedido.Desconto.Valor);
            Assert.AreEqual(475m, pedido.Total.Valor);
        }

        [TestMethod]
        public void Logo_abaixo_de_mil_reais_o_desconto_ainda_e_de_cinco_por_cento()
        {
            var pedido = CriarPedidoEmRascunho();

            // 3 x 333,33 = 999,99: a um centavo da faixa de 10%.
            pedido.AdicionarItem(Construtor.Produto(preco: 333.33m).ComId(10), 3);

            Assert.AreEqual(999.99m, pedido.Subtotal.Valor);
            Assert.AreEqual(50m, pedido.Desconto.Valor);       // 5%, arredondado
            Assert.AreEqual(949.99m, pedido.Total.Valor);
        }

        [TestMethod]
        public void Desconto_de_dez_por_cento_a_partir_de_mil_reais()
        {
            var pedido = CriarPedidoEmRascunho();

            pedido.AdicionarItem(Construtor.Produto(preco: 100m).ComId(10), 10);

            Assert.AreEqual(1000m, pedido.Subtotal.Valor);
            Assert.AreEqual(100m, pedido.Desconto.Valor);
            Assert.AreEqual(900m, pedido.Total.Valor);
        }

        // ====================================================================
        // CICLO DE VIDA
        // ====================================================================

        [TestMethod]
        public void Fluxo_completo_do_pedido_ate_a_entrega()
        {
            var pedido = CriarPedidoEmRascunho();
            pedido.AdicionarItem(Construtor.Produto(preco: 200m).ComId(10), 1);

            pedido.Finalizar(Construtor.DataPadrao);
            Assert.AreEqual(StatusDoPedido.AguardandoPagamento, pedido.Status);

            pedido.ConfirmarPagamento(FormaDePagamento.Pix, "TRX-123", Construtor.DataPadrao);
            Assert.AreEqual(StatusDoPedido.Pago, pedido.Status);
            Assert.IsNotNull(pedido.Pagamento);
            Assert.AreEqual(200m, pedido.Pagamento.Valor.Valor);

            pedido.MarcarComoEnviado();
            Assert.AreEqual(StatusDoPedido.Enviado, pedido.Status);

            pedido.MarcarComoEntregue();
            Assert.AreEqual(StatusDoPedido.Entregue, pedido.Status);
        }

        [TestMethod]
        public void Nao_e_possivel_pular_etapas_do_ciclo_de_vida()
        {
            var pedido = CriarPedidoEmRascunho();
            pedido.AdicionarItem(Construtor.Produto().ComId(10), 1);

            // Rascunho nao pode ir direto para "enviado".
            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.MarcarComoEnviado());

            pedido.Finalizar(Construtor.DataPadrao);

            // Aguardando pagamento tambem nao pode.
            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.MarcarComoEnviado());
            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.MarcarComoEntregue());
        }

        [TestMethod]
        public void Pedido_entregue_nao_pode_ser_cancelado()
        {
            var pedido = CriarPedidoEmRascunho();
            pedido.AdicionarItem(Construtor.Produto().ComId(10), 1);
            pedido.Finalizar(Construtor.DataPadrao);
            pedido.ConfirmarPagamento(FormaDePagamento.Boleto, "TRX-1", Construtor.DataPadrao);
            pedido.MarcarComoEnviado();
            pedido.MarcarComoEntregue();

            Assert.ThrowsException<ExcecaoDeDominio>(
                () => pedido.Cancelar("desisti", Construtor.DataPadrao));
        }

        [TestMethod]
        public void Cancelamento_exige_motivo()
        {
            var pedido = CriarPedidoEmRascunho();

            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.Cancelar("", Construtor.DataPadrao));
            Assert.ThrowsException<ExcecaoDeDominio>(() => pedido.Cancelar("   ", Construtor.DataPadrao));
        }

        /// <summary>
        /// Cancelar um RASCUNHO nao devolve estoque, porque o estoque nunca foi
        /// baixado. Ja um pedido finalizado precisa devolver.
        ///
        /// Esta regra evita um bug caro: se o cancelamento de rascunho repusesse
        /// estoque, cada carrinho abandonado INVENTARIA mercadoria no sistema.
        /// </summary>
        [TestMethod]
        public void Cancelamento_so_repoe_estoque_se_o_pedido_ja_havia_sido_finalizado()
        {
            var rascunho = CriarPedidoEmRascunho();
            Assert.IsFalse(rascunho.CancelamentoDeveReporEstoque());

            var finalizado = CriarPedidoEmRascunho();
            finalizado.AdicionarItem(Construtor.Produto().ComId(10), 1);
            finalizado.Finalizar(Construtor.DataPadrao);

            Assert.IsTrue(finalizado.CancelamentoDeveReporEstoque());
        }

        [TestMethod]
        public void Lista_de_itens_e_somente_leitura_para_o_mundo_externo()
        {
            var pedido = CriarPedidoEmRascunho();
            pedido.AdicionarItem(Construtor.Produto().ComId(10), 1);

            // Itens é IReadOnlyList: nao existe .Add() disponivel em tempo de
            // compilacao. Este teste documenta a intencao do encapsulamento -
            // a garantia real é o proprio compilador.
            Assert.IsInstanceOfType(pedido.Itens, typeof(System.Collections.Generic.IReadOnlyList<ItemDoPedido>));
            Assert.AreEqual(1, pedido.Itens.Count);
        }
    }
}
