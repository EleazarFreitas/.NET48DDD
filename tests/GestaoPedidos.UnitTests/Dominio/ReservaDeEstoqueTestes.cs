using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.Domain.Produtos;
using GestaoPedidos.UnitTests.Dubles;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Dominio
{
    /// <summary>
    /// Testes do servico de dominio ReservaDeEstoque.
    ///
    /// >>> REPARE: NAO HA UM UNICO MOCK NESTA CLASSE. <<<
    ///
    /// É possivel porque ReservaDeEstoque nao depende de repositorio nenhum -
    /// ela recebe os produtos JA CARREGADOS. Quem busca no banco é a camada de
    /// aplicacao; quem decide é o dominio.
    ///
    /// Essa separacao é o que torna a regra mais critica do sistema (baixa de
    /// estoque) testavel em milissegundos, sem banco e sem configuracao.
    /// Se o servico recebesse IProdutoRepositorio, cada teste aqui comecaria com
    /// 5 linhas de mock - e o teste passaria a depender de COMO buscamos, e nao
    /// do QUE a regra faz.
    /// </summary>
    [TestClass]
    public class ReservaDeEstoqueTestes
    {
        private readonly ReservaDeEstoque _reserva = new ReservaDeEstoque();

        private static Pedido CriarPedidoCom(params Produto[] produtos)
        {
            var cliente = Construtor.Cliente().ComId(1);
            var pedido = Pedido.Criar("PED-1", cliente, Construtor.Endereco(), Construtor.DataPadrao);

            foreach (var produto in produtos)
                pedido.AdicionarItem(produto, 1);

            return pedido;
        }

        [TestMethod]
        public void Baixa_o_estoque_de_todos_os_itens()
        {
            var produto = Construtor.Produto(estoque: 10).ComId(1);
            var pedido = CriarPedidoCom();
            pedido.AdicionarItem(produto, 3);

            _reserva.Baixar(pedido, new List<Produto> { produto });

            Assert.AreEqual(7, produto.QuantidadeEmEstoque);
        }

        [TestMethod]
        public void Recusa_quando_falta_estoque_e_informa_o_produto()
        {
            var produto = Construtor.Produto(nome: "Notebook", estoque: 2).ComId(1);
            var pedido = CriarPedidoCom();
            pedido.AdicionarItem(produto, 5);

            var excecao = Assert.ThrowsException<ExcecaoDeDominio>(
                () => _reserva.Baixar(pedido, new List<Produto> { produto }));

            // A mensagem precisa dizer QUAL produto faltou e QUANTO ha disponivel.
            // Um "estoque insuficiente" generico obriga o usuario a descobrir
            // sozinho qual dos 20 itens do pedido é o problema.
            StringAssert.Contains(excecao.Message, "Notebook");
            StringAssert.Contains(excecao.Message, "2");
        }

        /// <summary>
        /// ============================================================
        /// O TESTE MAIS IMPORTANTE DESTA CLASSE: "TUDO OU NADA".
        /// ============================================================
        ///
        /// Cenario: pedido com 3 produtos, e o TERCEIRO nao tem estoque.
        /// Esperado: NENHUM dos tres tem o estoque alterado.
        ///
        /// Este teste protege a implementacao em DUAS FASES (verificar tudo,
        /// depois alterar tudo). Se alguem "simplificar" o metodo juntando
        /// verificacao e baixa no mesmo laco, este teste falha na hora.
        ///
        /// Sem ele, a corretude dependeria de o SaveChanges nunca ser chamado
        /// apos a excecao - ou seja, o codigo estaria certo por acidente.
        /// </summary>
        [TestMethod]
        public void Se_um_item_nao_tem_estoque_nenhum_produto_e_baixado()
        {
            var disponivel1 = Construtor.Produto(nome: "A", sku: "A-1", estoque: 10).ComId(1);
            var disponivel2 = Construtor.Produto(nome: "B", sku: "B-1", estoque: 10).ComId(2);
            var indisponivel = Construtor.Produto(nome: "C", sku: "C-1", estoque: 0).ComId(3);

            var pedido = CriarPedidoCom();
            pedido.AdicionarItem(disponivel1, 1);
            pedido.AdicionarItem(disponivel2, 1);
            pedido.AdicionarItem(indisponivel, 1);

            Assert.ThrowsException<ExcecaoDeDominio>(() =>
                _reserva.Baixar(pedido, new List<Produto> { disponivel1, disponivel2, indisponivel }));

            // Os dois primeiros continuam intactos.
            Assert.AreEqual(10, disponivel1.QuantidadeEmEstoque);
            Assert.AreEqual(10, disponivel2.QuantidadeEmEstoque);
        }

        [TestMethod]
        public void Lista_todos_os_produtos_indisponiveis_de_uma_vez()
        {
            var faltando1 = Construtor.Produto(nome: "Teclado", sku: "T-1", estoque: 0).ComId(1);
            var faltando2 = Construtor.Produto(nome: "Mouse", sku: "M-1", estoque: 1).ComId(2);

            var pedido = CriarPedidoCom();
            pedido.AdicionarItem(faltando1, 1);
            pedido.AdicionarItem(faltando2, 5);

            var excecao = Assert.ThrowsException<ExcecaoDeDominio>(
                () => _reserva.Baixar(pedido, new List<Produto> { faltando1, faltando2 }));

            // Informar TODOS os problemas de uma vez evita o usuario corrigir um
            // item, tentar de novo e descobrir o proximo - repetidamente.
            StringAssert.Contains(excecao.Message, "Teclado");
            StringAssert.Contains(excecao.Message, "Mouse");
        }

        [TestMethod]
        public void Produto_inativo_nao_conta_como_disponivel()
        {
            var produto = Construtor.Produto(estoque: 100).ComId(1);

            var pedido = CriarPedidoCom();
            pedido.AdicionarItem(produto, 1);

            // O produto é inativado DEPOIS de entrar no pedido (situacao real:
            // o item foi adicionado ao carrinho e o catalogo mudou em seguida).
            produto.Inativar();

            Assert.ThrowsException<ExcecaoDeDominio>(
                () => _reserva.Baixar(pedido, new List<Produto> { produto }));
        }

        [TestMethod]
        public void Repor_devolve_a_quantidade_ao_estoque()
        {
            var produto = Construtor.Produto(estoque: 10).ComId(1);
            var pedido = CriarPedidoCom();
            pedido.AdicionarItem(produto, 4);

            _reserva.Baixar(pedido, new List<Produto> { produto });
            Assert.AreEqual(6, produto.QuantidadeEmEstoque);

            _reserva.Repor(pedido, new List<Produto> { produto });
            Assert.AreEqual(10, produto.QuantidadeEmEstoque);
        }

        [TestMethod]
        public void Repor_ignora_produto_que_nao_existe_mais_no_catalogo()
        {
            var produto = Construtor.Produto(estoque: 10).ComId(1);
            var pedido = CriarPedidoCom();
            pedido.AdicionarItem(produto, 2);

            // Simula o produto tendo sido removido do catalogo: a lista vem vazia.
            // Nao pode lancar excecao - impedir o CANCELAMENTO de um pedido por
            // causa de um cadastro antigo puniria o usuario por um dado nosso.
            _reserva.Repor(pedido, new List<Produto>());

            Assert.AreEqual(10, produto.QuantidadeEmEstoque);
        }
    }
}
