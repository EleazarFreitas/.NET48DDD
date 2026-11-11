using System;
using System.Linq;
using GestaoPedidos.Application.Pedidos;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.UnitTests.Dubles;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace GestaoPedidos.UnitTests.Aplicacao
{
    /// <summary>
    /// ============================================================================
    /// TESTES DO CASO DE USO MAIS COMPLEXO DO SISTEMA
    /// ============================================================================
    ///
    /// Compare com ClienteAppServicoTestes: la o caso de uso mexe em UM agregado.
    /// Aqui ele coordena TRES (Pedido, Produto, Cliente), abre transacao, trata
    /// concorrencia e grava auditoria. O teste acompanha essa diferenca.
    ///
    /// === O QUE NAO ESTA TESTADO AQUI, DE PROPOSITO ===
    /// Nao ha nenhum teste de "pedido sem itens nao finaliza", "nao pode pular
    /// etapa do ciclo de vida" ou "desconto de 10% a partir de mil reais". Essas sao
    /// REGRAS DE DOMINIO e ja estao em Dominio/PedidoTestes.cs, onde rodam sem um
    /// unico duble.
    ///
    /// Repetir regra de dominio no teste de Application e o vicio mais comum
    /// nesta camada: dobra o custo de mudar a regra e nao aumenta a protecao em
    /// nada. Se voce se pegar montando 4 dubles para testar um calculo, pare -
    /// aquele teste pertence ao dominio.
    ///
    /// === ENTAO O QUE SE TESTA AQUI? ===
    /// Apenas o que SO a Application decide:
    ///   - ela obedeceu a decisao do dominio (repor estoque ou nao)?
    ///   - ela agrupou tudo em UMA transacao?
    ///   - ela traduziu a falha tecnica do EF em mensagem de negocio?
    ///   - ela registrou auditoria?
    ///   - ela buscou dados sem cair em N+1?
    /// </summary>
    [TestClass]
    public class PedidoAppServicoTestes
    {
        private PedidoRepositorioEmMemoria _pedidos;
        private ClienteRepositorioEmMemoria _clientes;
        private ProdutoRepositorioEmMemoria _produtos;
        private UnidadeDeTrabalhoFalsa _unidadeDeTrabalho;
        private AuditoriaFalsa _auditoria;
        private RelogioFalso _relogio;
        private LogFalso _log;
        private PedidoAppServico _servico;

        private int _clienteId;
        private int _produtoId;

        private const int EstoqueInicial = 10;

        [TestInitialize]
        public void Preparar()
        {
            _pedidos = new PedidoRepositorioEmMemoria();
            _clientes = new ClienteRepositorioEmMemoria();
            _produtos = new ProdutoRepositorioEmMemoria();
            _unidadeDeTrabalho = new UnidadeDeTrabalhoFalsa();
            _auditoria = new AuditoriaFalsa();
            _relogio = new RelogioFalso(Construtor.DataPadrao);
            _log = new LogFalso();

            var cliente = Construtor.Cliente();
            _clientes.Adicionar(cliente);
            _clienteId = cliente.Id;

            var produto = Construtor.Produto(estoque: EstoqueInicial);
            _produtos.Adicionar(produto);
            _produtoId = produto.Id;

            _servico = new PedidoAppServico(_pedidos, _clientes, _produtos,
                                            _unidadeDeTrabalho, _auditoria, _relogio, _log);
        }

        // =====================================================================
        // REPOSICAO DE ESTOQUE NO CANCELAMENTO
        //
        // A DECISAO e do dominio (Pedido.CancelamentoDeveReporEstoque). O que
        // estes dois testes verificam e se a Application OBEDECE essa decisao,
        // em vez de tomar a propria.
        // =====================================================================

        /// <summary>
        /// Um rascunho nunca chegou a baixar estoque - a baixa so acontece na
        /// finalizacao. Devolver unidades aqui CRIARIA estoque do nada, e o
        /// sistema passaria a vender o que nao tem.
        /// </summary>
        [TestMethod]
        public void Cancelar_rascunho_nao_devolve_unidades_ao_estoque()
        {
            var pedidoId = CriarPedidoComUmItem(quantidade: 3);

            _servico.Cancelar(pedidoId, "cliente desistiu");

            Assert.AreEqual(EstoqueInicial, EstoqueAtual(),
                "Cancelar um rascunho nao pode mexer no estoque: ele nunca foi baixado.");
        }

        [TestMethod]
        public void Cancelar_pedido_finalizado_devolve_as_unidades_ao_estoque()
        {
            var pedidoId = CriarPedidoComUmItem(quantidade: 3);
            _servico.Finalizar(pedidoId);

            Assert.AreEqual(EstoqueInicial - 3, EstoqueAtual(),
                "A finalizacao deveria ter baixado 3 unidades.");

            _servico.Cancelar(pedidoId, "endereco incorreto");

            Assert.AreEqual(EstoqueInicial, EstoqueAtual(),
                "O cancelamento de um pedido ja finalizado precisa devolver as unidades.");
        }

        // =====================================================================
        // TRANSACAO
        // =====================================================================

        /// <summary>
        /// Finalizar altera DOIS agregados: o pedido (status) e os produtos
        /// (estoque). Se isso acontecesse em transacoes separadas, uma falha no
        /// meio deixaria "pedido finalizado com estoque nao baixado" - e ninguem
        /// descobriria ate o estoque nao fechar no fim do mes.
        ///
        /// Repare que o teste verifica UMA transacao, e nao quantas vezes
        /// Salvar() foi chamado. Contar Salvar() amarraria o teste ao numero
        /// atual de chamadas, e ele quebraria em qualquer refatoracao legitima.
        /// </summary>
        [TestMethod]
        public void Finalizar_agrupa_pedido_estoque_e_auditoria_em_uma_unica_transacao()
        {
            var pedidoId = CriarPedidoComUmItem(quantidade: 2);
            var transacoesAntes = _unidadeDeTrabalho.QuantidadeDeTransacoes;

            _servico.Finalizar(pedidoId);

            Assert.AreEqual(transacoesAntes + 1, _unidadeDeTrabalho.QuantidadeDeTransacoes);
        }

        // =====================================================================
        // CONCORRENCIA
        // =====================================================================

        /// <summary>
        /// DbUpdateConcurrencyException e detalhe do EF6. Se ela vazasse ate a
        /// tela, o usuario veria lixo tecnico e nao saberia o que fazer.
        /// Traduzir isso e responsabilidade da Application - e por isso da para
        /// testar sem banco nenhum.
        ///
        /// AQUI USAMOS Moq, E NAO UM DUBLE A MAO. E o criterio descrito em
        /// Dubles/Dubles.cs: duble a mao para dependencia com estado reusada em
        /// muitos testes; Moq para simular UMA falha pontual como esta. Escrever
        /// uma UnidadeDeTrabalhoQueFalha so para um teste seria pior.
        /// </summary>
        [TestMethod]
        public void Conflito_de_concorrencia_vira_mensagem_de_dominio_em_vez_de_erro_tecnico()
        {
            var pedidoId = CriarPedidoComUmItem(quantidade: 1);

            var unidadeComConflito = new Mock<IUnidadeDeTrabalho>();
            unidadeComConflito
                .Setup(u => u.ExecutarEmTransacao(It.IsAny<Action>()))
                .Throws(new ExcecaoDeConcorrencia("RowVersion divergente", null));

            var servicoComConflito = new PedidoAppServico(_pedidos, _clientes, _produtos,
                                                          unidadeComConflito.Object, _auditoria,
                                                          _relogio, _log);

            try
            {
                servicoComConflito.Finalizar(pedidoId);
                Assert.Fail("Deveria ter lancado ExcecaoDeDominio.");
            }
            catch (ExcecaoDeDominio excecao)
            {
                StringAssert.Contains(excecao.Message, "Recarregue",
                    "A mensagem precisa dizer ao usuario o que fazer, nao citar RowVersion.");
            }
        }

        // =====================================================================
        // AUDITORIA
        // =====================================================================

        /// <summary>
        /// Auditoria e decisao da Application, nao do dominio - a entidade Pedido
        /// nao sabe que existe trilha de auditoria. Perder o rastro de um
        /// pagamento e problema de compliance, entao isso e testado.
        /// </summary>
        [TestMethod]
        public void Confirmar_pagamento_registra_auditoria_do_tipo_Pagamento()
        {
            var pedidoId = CriarPedidoComUmItem(quantidade: 1);
            _servico.Finalizar(pedidoId);

            _servico.ConfirmarPagamento(pedidoId, FormaDePagamento.Pix);

            Assert.IsTrue(_auditoria.Registros.Any(r => r.StartsWith("Pagamento|Pedido|")),
                "O pagamento precisa deixar rastro na auditoria.");
        }

        // =====================================================================
        // CONSULTA (leitura)
        // =====================================================================

        /// <summary>
        /// TESTE DE REGRESSAO DE PERFORMANCE.
        ///
        /// A listagem mostra o nome do cliente em cada linha. A versao ingenua
        /// chama ObterPorId dentro do laco: 100 pedidos = 100 SELECTs.
        ///
        /// Este teste falha se alguem reintroduzir esse padrao. E raro testar
        /// numero de consultas, mas aqui vale: o resultado na TELA e identico nos
        /// dois casos, entao nenhum outro teste pegaria a regressao - so o
        /// cronometro em producao pegaria.
        /// </summary>
        [TestMethod]
        public void Listar_busca_os_nomes_dos_clientes_sem_cair_em_N_mais_1()
        {
            CriarClienteExtraComPedido("Segundo Cliente", "segundo@teste.com", "11144477735");
            CriarClienteExtraComPedido("Terceiro Cliente", "terceiro@teste.com", "12345678909");
            CriarPedidoComUmItem(quantidade: 1);

            var chamadasIndividuaisAntes = _clientes.ChamadasDeObterPorId;
            var chamadasEmLoteAntes = _clientes.ChamadasDeObterPorIds;

            var resultado = _servico.Listar(new FiltroDePedidos());

            Assert.AreEqual(3, resultado.Itens.Count);

            Assert.AreEqual(chamadasIndividuaisAntes, _clientes.ChamadasDeObterPorId,
                "A listagem nao pode buscar cliente por cliente - isso e N+1.");

            Assert.AreEqual(chamadasEmLoteAntes + 1, _clientes.ChamadasDeObterPorIds,
                "Os nomes devem vir em UMA consulta com WHERE Id IN (...).");
        }

        /// <summary>
        /// O pedido guarda apenas ClienteId, nao o objeto Cliente. Entao um
        /// cliente excluido deixa pedidos historicos apontando para o vazio.
        ///
        /// Isso importa porque ObterPorIds so devolve quem EXISTE: o dicionario
        /// de nomes simplesmente nao tem a chave. Sem o tratamento, a listagem
        /// quebraria com KeyNotFoundException numa tela de consulta.
        /// </summary>
        [TestMethod]
        public void Pedido_de_cliente_excluido_aparece_na_listagem_como_removido()
        {
            CriarPedidoComUmItem(quantidade: 1);

            _clientes.SimularExclusaoExterna(_clientes.ObterPorId(_clienteId));

            var resultado = _servico.Listar(new FiltroDePedidos());

            Assert.AreEqual(1, resultado.Itens.Count);
            Assert.AreEqual("(removido)", resultado.Itens[0].NomeDoCliente);
        }

        // =====================================================================
        // CAMINHO DE ERRO
        // =====================================================================

        [TestMethod]
        public void Operar_sobre_pedido_inexistente_lanca_erro_de_dominio()
        {
            try
            {
                _servico.Finalizar(9999);
                Assert.Fail("Deveria ter lancado ExcecaoDeDominio.");
            }
            catch (ExcecaoDeDominio excecao)
            {
                StringAssert.Contains(excecao.Message, "nao encontrado");
            }
        }

        // =====================================================================
        // ENDERECO DE ENTREGA
        //
        // O endereco do pedido e uma COPIA do endereco do cliente, tirada no
        // momento da venda. Estes testes cobrem as duas metades dessa decisao:
        // a copia acontece, e ela pode ser corrigida ate o pedido sair.
        // =====================================================================

        [TestMethod]
        public void Pedido_copia_o_endereco_do_cliente_quando_pedido()
        {
            var id = _servico.Criar(new NovoPedido
            {
                ClienteId = _clienteId,
                UsarEnderecoDoCliente = true
            });

            var pedido = _servico.ObterPorId(id);
            var cliente = _clientes.ObterPorId(_clienteId);

            Assert.AreEqual(cliente.Endereco.EmLinhaUnica, pedido.EnderecoDeEntrega);
        }

        [TestMethod]
        public void Pedido_usa_o_endereco_alternativo_quando_informado()
        {
            var id = _servico.Criar(new NovoPedido
            {
                ClienteId = _clienteId,
                UsarEnderecoDoCliente = false,
                Endereco = EnderecoAlternativo()
            });

            StringAssert.Contains(_servico.ObterPorId(id).EnderecoDeEntrega, "Avenida Nova");
        }

        /// <summary>
        /// A COPIA DO ENDERECO NAO PODE SER UMA PRISAO.
        ///
        /// Congelar o endereco resolve o problema certo (um pedido de 2024 nao
        /// muda de destino porque o cliente se mudou em 2026) e, sozinho, cria
        /// outro: um CEP digitado errado ficaria congelado tambem, e a unica
        /// saida seria cancelar o pedido e refaze-lo.
        /// </summary>
        [TestMethod]
        public void Endereco_de_entrega_pode_ser_corrigido_antes_do_envio()
        {
            var id = CriarPedidoComUmItem(quantidade: 1);

            _servico.AlterarEnderecoDeEntrega(id, EnderecoAlternativo());

            StringAssert.Contains(_servico.ObterPorId(id).EnderecoDeEntrega, "Avenida Nova");
        }

        /// <summary>
        /// Depois de ENVIADO, nao adianta mais: a mercadoria ja saiu. A decisao
        /// e do agregado (Pedido.AlterarEnderecoDeEntrega) - este teste so
        /// confirma que o caso de uso nao arruma um jeito de contorna-la.
        /// </summary>
        [TestMethod]
        public void Endereco_de_entrega_nao_pode_ser_alterado_depois_do_envio()
        {
            var id = CriarPedidoComUmItem(quantidade: 1);
            _servico.Finalizar(id);
            _servico.ConfirmarPagamento(id, FormaDePagamento.Pix);
            _servico.MarcarComoEnviado(id);

            Assert.ThrowsException<ExcecaoDeDominio>(
                () => _servico.AlterarEnderecoDeEntrega(id, EnderecoAlternativo()));
        }

        /// <summary>
        /// Mudar para onde a mercadoria vai e exatamente o tipo de alteracao que
        /// se investiga depois ("o pedido foi entregue no endereco errado - quem
        /// mudou?"). Por isso a trilha precisa guardar os DOIS enderecos, e nao
        /// so a data.
        /// </summary>
        [TestMethod]
        public void Alteracao_de_endereco_registra_o_anterior_e_o_novo_na_auditoria()
        {
            var id = CriarPedidoComUmItem(quantidade: 1);
            var enderecoOriginal = _servico.ObterPorId(id).EnderecoDeEntrega;

            _auditoria.Registros.Clear();

            _servico.AlterarEnderecoDeEntrega(id, EnderecoAlternativo());

            Assert.AreEqual(1, _auditoria.Registros.Count);
            StringAssert.Contains(_auditoria.Registros[0], enderecoOriginal);
            StringAssert.Contains(_auditoria.Registros[0], "Avenida Nova");
        }

        // =====================================================================
        // NUMERACAO
        // =====================================================================

        /// <summary>
        /// A numeracao NAO pode se repetir, e ela e sequencial dentro do ano.
        ///
        /// Este teste roda contra o duble em memoria, entao ele prova a
        /// SEQUENCIA - nao a protecao contra concorrencia. A protecao de
        /// verdade (UPDLOCK/HOLDLOCK dentro de uma transacao) so existe no
        /// banco. A sequencia no banco real e a recusa de numero duplicado
        /// estao em NumeracaoDePedidoTestes, na suite de integracao; duas
        /// criacoes SIMULTANEAS nao tem teste automatizado, e o motivo esta
        /// explicado em docs/docs.md, secao 23.
        ///
        /// Saber o que o seu teste NAO prova vale tanto quanto o que ele prova.
        /// </summary>
        [TestMethod]
        public void Numeros_de_pedido_nao_se_repetem()
        {
            var primeiro = _servico.ObterPorId(_servico.Criar(new NovoPedido { ClienteId = _clienteId })).Numero;
            var segundo = _servico.ObterPorId(_servico.Criar(new NovoPedido { ClienteId = _clienteId })).Numero;
            var terceiro = _servico.ObterPorId(_servico.Criar(new NovoPedido { ClienteId = _clienteId })).Numero;

            Assert.AreNotEqual(primeiro, segundo);
            Assert.AreNotEqual(segundo, terceiro);

            StringAssert.StartsWith(primeiro, "PED-" + Construtor.DataPadrao.Year + "-");
        }

        // =====================================================================
        // AUXILIARES
        //
        // Existem para que cada teste mostre APENAS o que importa nele. Sem
        // isso, as linhas de montagem se repetiriam em todo teste e esconderiam
        // a linha que realmente esta sendo verificada.
        // =====================================================================

        private int CriarPedidoComUmItem(int quantidade)
        {
            var id = _servico.Criar(new NovoPedido { ClienteId = _clienteId });

            _servico.AdicionarItem(id, _produtoId, quantidade);

            return id;
        }

        private void CriarClienteExtraComPedido(string nome, string email, string documento)
        {
            var cliente = Construtor.Cliente(nome, email, documento);
            _clientes.Adicionar(cliente);

            var id = _servico.Criar(new NovoPedido { ClienteId = cliente.Id });

            _servico.AdicionarItem(id, _produtoId, 1);
        }

        private int EstoqueAtual()
        {
            return _produtos.ObterPorId(_produtoId).QuantidadeEmEstoque;
        }

        private static EnderecoDeEntregaInformado EnderecoAlternativo()
        {
            return new EnderecoDeEntregaInformado
            {
                Logradouro = "Avenida Nova",
                NumeroDoEndereco = "500",
                Bairro = "Jardins",
                Cidade = "Curitiba",
                Uf = "PR",
                Cep = "80010000"
            };
        }
    }
}
