using System;
using System.Linq;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.Domain.Produtos;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Dados.Repositorios;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// Fluxo de pedido ponta a ponta, com banco real.
    ///
    /// Estes testes verificam o que so aparece com o EF no meio:
    ///   - o agregado inteiro (pedido + itens + pagamento) grava junto;
    ///   - o Include realmente traz os itens;
    ///   - a numeracao sequencial funciona;
    ///   - a baixa de estoque persiste.
    /// </summary>
    [TestClass]
    public class PedidoFluxoTestes : TesteDeIntegracaoBase
    {
        private PedidoRepositorio _pedidos;
        private ProdutoRepositorio _produtos;
        private CategoriaRepositorio _categorias;
        private ClienteRepositorio _clientes;
        private UnidadeDeTrabalho _unidadeDeTrabalho;

        [TestInitialize]
        public void PrepararRepositorios()
        {
            _pedidos = new PedidoRepositorio(Contexto);
            _produtos = new ProdutoRepositorio(Contexto);
            _categorias = new CategoriaRepositorio(Contexto);
            _clientes = new ClienteRepositorio(Contexto);
            _unidadeDeTrabalho = new UnidadeDeTrabalho(Contexto);
        }

        private Cliente CriarClientePersistido()
        {
            var cliente = Cliente.Criar("Cliente do Pedido",
                Email.De(GeradorDeDadosDeTeste.Email("pedido")),
                Documento.De(GeradorDeDadosDeTeste.Cpf()), "(11) 90000-0000",
                Endereco.Criar("Rua A", "1", null, "Centro", "Sao Paulo", "SP", "01010000"),
                DateTime.UtcNow);

            _clientes.Adicionar(cliente);
            _unidadeDeTrabalho.Salvar();

            return cliente;
        }

        private Produto CriarProdutoPersistido(int estoque = 50, decimal preco = 100m)
        {
            var categoria = Categoria.Criar(GeradorDeDadosDeTeste.NomeDeCategoria(), null);
            _categorias.Adicionar(categoria);
            _unidadeDeTrabalho.Salvar();

            var produto = Produto.Criar("Produto Teste", GeradorDeDadosDeTeste.Sku(),
                "Descricao", Dinheiro.De(preco), categoria.Id, estoque);

            _produtos.Adicionar(produto);
            _unidadeDeTrabalho.Salvar();

            return produto;
        }

        /// <summary>
        /// O AGREGADO INTEIRO GRAVA EM UMA UNICA OPERACAO.
        ///
        /// Note que so chamamos Adicionar(pedido) - nunca Adicionar(item). O EF
        /// descobre os itens pela navegacao e os grava junto, porque eles fazem
        /// parte do mesmo agregado (mapeado com cascade em PedidoMap.cs).
        /// </summary>
        [TestMethod]
        public void Pedido_com_itens_e_gravado_como_um_agregado()
        {
            var cliente = CriarClientePersistido();
            var produtoA = CriarProdutoPersistido(preco: 150m);
            var produtoB = CriarProdutoPersistido(preco: 75m);

            var numero = _pedidos.GerarProximoNumero(DateTime.UtcNow.Year);
            var pedido = Pedido.Criar(numero, cliente,
                Endereco.Criar("Rua B", "2", null, "Centro", "Sao Paulo", "SP", "01010000"),
                DateTime.UtcNow);

            pedido.AdicionarItem(produtoA, 2);
            pedido.AdicionarItem(produtoB, 1);

            _pedidos.Adicionar(pedido);
            _unidadeDeTrabalho.Salvar();

            var id = pedido.Id;

            using (var outroContexto = NovoContexto())
            {
                // ObterCompletoPorId usa Include. Sem ele, a lista viria VAZIA -
                // porque o lazy loading esta desligado neste projeto.
                var lido = new PedidoRepositorio(outroContexto).ObterCompletoPorId(id);

                Assert.IsNotNull(lido);
                Assert.AreEqual(2, lido.Itens.Count);
                Assert.AreEqual(3, lido.QuantidadeTotalDeItens);

                // 2 x 150 + 1 x 75 = 375
                Assert.AreEqual(375m, lido.Subtotal.Valor);

                // Acima de R$ 500 nao chegou, entao sem desconto.
                Assert.AreEqual(0m, lido.Desconto.Valor);
                Assert.AreEqual(375m, lido.Total.Valor);
            }
        }

        /// <summary>
        /// Demonstra o problema de FALTAR o Include.
        ///
        /// Este teste existe para o aluno ver com os proprios olhos o
        /// comportamento que gera o bug "a lista aparece vazia sem erro nenhum".
        /// </summary>
        [TestMethod]
        public void Sem_include_os_itens_nao_sao_carregados()
        {
            var cliente = CriarClientePersistido();
            var produto = CriarProdutoPersistido();

            var pedido = Pedido.Criar(_pedidos.GerarProximoNumero(DateTime.UtcNow.Year), cliente,
                Endereco.Criar("Rua B", "2", null, "Centro", "Sao Paulo", "SP", "01010000"), DateTime.UtcNow);

            pedido.AdicionarItem(produto, 3);

            _pedidos.Adicionar(pedido);
            _unidadeDeTrabalho.Salvar();

            var id = pedido.Id;

            using (var outroContexto = NovoContexto())
            {
                var repositorio = new PedidoRepositorio(outroContexto);

                // ObterPorId NAO usa Include.
                var semInclude = repositorio.ObterPorId(id);
                Assert.AreEqual(0, semInclude.Itens.Count,
                    "Sem Include e sem lazy loading, os itens vem vazios - e sem erro algum.");
            }

            using (var outroContexto = NovoContexto())
            {
                var comInclude = new PedidoRepositorio(outroContexto).ObterCompletoPorId(id);
                Assert.AreEqual(1, comInclude.Itens.Count);
            }
        }

        [TestMethod]
        public void Baixa_de_estoque_e_persistida_junto_com_a_finalizacao()
        {
            var cliente = CriarClientePersistido();
            var produto = CriarProdutoPersistido(estoque: 20);
            var produtoId = produto.Id;

            var pedido = Pedido.Criar(_pedidos.GerarProximoNumero(DateTime.UtcNow.Year), cliente,
                Endereco.Criar("Rua B", "2", null, "Centro", "Sao Paulo", "SP", "01010000"), DateTime.UtcNow);

            pedido.AdicionarItem(produto, 5);
            _pedidos.Adicionar(pedido);
            _unidadeDeTrabalho.Salvar();

            // O servico de dominio opera sobre os objetos carregados.
            new ReservaDeEstoque().Baixar(pedido, _produtos.ObterPorIds(new[] { produtoId }));
            pedido.Finalizar(DateTime.UtcNow);

            _unidadeDeTrabalho.Salvar();

            using (var outroContexto = NovoContexto())
            {
                var produtoLido = new ProdutoRepositorio(outroContexto).ObterPorId(produtoId);
                var pedidoLido = new PedidoRepositorio(outroContexto).ObterPorId(pedido.Id);

                Assert.AreEqual(15, produtoLido.QuantidadeEmEstoque);
                Assert.AreEqual(StatusDoPedido.AguardandoPagamento, pedidoLido.Status);
            }
        }

        [TestMethod]
        public void Pagamento_e_gravado_no_relacionamento_um_para_um()
        {
            var cliente = CriarClientePersistido();
            var produto = CriarProdutoPersistido(preco: 200m);

            var pedido = Pedido.Criar(_pedidos.GerarProximoNumero(DateTime.UtcNow.Year), cliente,
                Endereco.Criar("Rua B", "2", null, "Centro", "Sao Paulo", "SP", "01010000"), DateTime.UtcNow);

            pedido.AdicionarItem(produto, 1);
            _pedidos.Adicionar(pedido);
            _unidadeDeTrabalho.Salvar();

            pedido.Finalizar(DateTime.UtcNow);
            pedido.ConfirmarPagamento(FormaDePagamento.Pix, "TRX-INTEGRACAO-1", DateTime.UtcNow);
            _unidadeDeTrabalho.Salvar();

            using (var outroContexto = NovoContexto())
            {
                var lido = new PedidoRepositorio(outroContexto).ObterCompletoPorId(pedido.Id);

                Assert.IsNotNull(lido.Pagamento);
                Assert.AreEqual(200m, lido.Pagamento.Valor.Valor);
                Assert.AreEqual(FormaDePagamento.Pix, lido.Pagamento.Forma);

                // A PK de Pagamentos É o PedidoId (1-para-1 por chave compartilhada).
                Assert.AreEqual(lido.Id, lido.Pagamento.PedidoId);
            }
        }

        // A numeracao do pedido (formato, sequencia, virada de ano e recusa de
        // duplicata pelo banco) tem arquivo proprio: NumeracaoDePedidoTestes.cs.
        // Este arquivo ja teve uma copia do teste de sequencia; teste repetido
        // em dois lugares nao protege mais - so dobra o custo de mudar a regra.
    }
}
