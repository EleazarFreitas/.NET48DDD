using System;
using System.Linq;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Auditoria;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.Domain.Produtos;

namespace GestaoPedidos.Application.Pedidos
{
    public interface IPedidoAppServico
    {
        ResultadoPaginado<PedidoDto> Listar(FiltroDePedidos filtro);
        PedidoDto ObterPorId(int id);
        int Criar(NovoPedido dados);
        void AdicionarItem(int pedidoId, int produtoId, int quantidade);
        void AlterarQuantidadeDoItem(int pedidoId, int produtoId, int quantidade);
        void RemoverItem(int pedidoId, int produtoId);

        /// <summary>
        /// Troca o endereco de entrega de um pedido que ainda nao foi enviado.
        /// A regra de "ate quando pode trocar" esta em
        /// Pedido.AlterarEnderecoDeEntrega - nao neste servico.
        /// </summary>
        void AlterarEnderecoDeEntrega(int pedidoId, EnderecoDeEntregaInformado dados);

        void Finalizar(int pedidoId);
        void ConfirmarPagamento(int pedidoId, FormaDePagamento forma);
        void MarcarComoEnviado(int pedidoId);
        void MarcarComoEntregue(int pedidoId);
        void Cancelar(int pedidoId, string motivo);
    }

    /// <summary>
    /// Casos de uso de Pedido. É o servico mais interessante do projeto, porque
    /// é aqui que aparecem os problemas de verdade:
    ///
    ///   - coordenacao entre VARIOS agregados (Pedido + Produtos + Cliente);
    ///   - transacao envolvendo mais de um SaveChanges;
    ///   - concorrencia (dois pedidos disputando o ultimo item do estoque);
    ///   - a regra de negocio continuando no DOMINIO, nao migrando para ca.
    ///
    /// Leia Finalizar() com atencao: é o metodo que melhor mostra a divisao
    /// de responsabilidades entre Application e Domain em todo o sistema.
    /// </summary>
    public class PedidoAppServico : IPedidoAppServico
    {
        private readonly IPedidoRepositorio _pedidos;
        private readonly IClienteRepositorio _clientes;
        private readonly IProdutoRepositorio _produtos;
        private readonly IUnidadeDeTrabalho _unidadeDeTrabalho;
        private readonly IAuditoriaServico _auditoria;
        private readonly IRelogio _relogio;
        private readonly ILogAplicacao _log;

        /// <summary>
        /// O servico de dominio é criado com "new" aqui, e isso é proposital.
        ///
        /// Por que ele nao é injetado como os outros?
        /// Porque ReservaDeEstoque nao tem dependencia nenhuma: é logica pura,
        /// deterministica, sem estado e sem I/O. Nao ha nada para substituir em
        /// teste (queremos justamente testar a regra de verdade) e nao ha segunda
        /// implementacao possivel.
        ///
        /// Ou seja: "nunca use new" nao é a regra. A regra é "nao use new para
        /// criar dependencias que acessam o mundo externo (banco, arquivo, rede,
        /// relogio) ou que voce precisa trocar". Para logica pura, new é o certo -
        /// injetar aqui so adicionaria uma interface e uma linha no container sem
        /// nenhum ganho.
        /// </summary>
        private readonly ReservaDeEstoque _reservaDeEstoque = new ReservaDeEstoque();

        public PedidoAppServico(IPedidoRepositorio pedidos,
                                IClienteRepositorio clientes,
                                IProdutoRepositorio produtos,
                                IUnidadeDeTrabalho unidadeDeTrabalho,
                                IAuditoriaServico auditoria,
                                IRelogio relogio,
                                ILogAplicacao log)
        {
            _pedidos = pedidos;
            _clientes = clientes;
            _produtos = produtos;
            _unidadeDeTrabalho = unidadeDeTrabalho;
            _auditoria = auditoria;
            _relogio = relogio;
            _log = log;
        }

        public ResultadoPaginado<PedidoDto> Listar(FiltroDePedidos filtro)
        {
            var paginacao = new Paginacao(filtro.Pagina, filtro.TamanhoDaPagina);

            var pagina = _pedidos.Buscar(filtro.TermoDeBusca, filtro.ClienteId, filtro.Status,
                                         filtro.DataInicial, filtro.DataFinal, paginacao);

            // Evitando N+1 de novo: em vez de buscar o cliente de cada pedido
            // dentro do laco, coletamos os ids distintos da pagina e fazemos UMA
            // consulta. Sao no maximo 100 pedidos por pagina, entao o IN() e seguro.
            var idsDeClientes = pagina.Itens.Select(p => p.ClienteId).Distinct().ToList();

            // UMA consulta para todos eles. O .Where(c => c != null) que existia
            // aqui sumiu junto com o laco: ObterPorIds so devolve quem existe.
            // Cliente removido continua tratado logo abaixo, com "(removido)".
            var nomes = _clientes.ObterPorIds(idsDeClientes)
                                 .ToDictionary(c => c.Id, c => c.Nome);

            var itens = pagina.Itens
                .Select(p => PedidoDto.De(p, nomes.ContainsKey(p.ClienteId) ? nomes[p.ClienteId] : "(removido)"))
                .ToList();

            return new ResultadoPaginado<PedidoDto>(itens, pagina.TotalDeItens,
                                                    pagina.PaginaAtual, pagina.TamanhoDaPagina);
        }

        public PedidoDto ObterPorId(int id)
        {
            // Aqui usamos a versao COMPLETA porque a tela de detalhe mostra os itens.
            var pedido = _pedidos.ObterCompletoPorId(id);
            if (pedido == null) return null;

            var cliente = _clientes.ObterPorId(pedido.ClienteId);

            return PedidoDto.De(pedido, cliente == null ? "(removido)" : cliente.Nome);
        }

        public int Criar(NovoPedido dados)
        {
            var cliente = _clientes.ObterPorId(dados.ClienteId);
            if (cliente == null) throw ExcecaoDeRegistroNaoEncontrado.De("Cliente");

            // Copia do endereco no momento da venda. Veja o comentario sobre
            // "documento historico" em Domain/Pedidos/ItemDoPedido.cs.
            var endereco = dados.UsarEnderecoDoCliente
                ? cliente.Endereco
                : Endereco.Criar(dados.Endereco.Logradouro, dados.Endereco.NumeroDoEndereco,
                                 dados.Endereco.Complemento, dados.Endereco.Bairro,
                                 dados.Endereco.Cidade, dados.Endereco.Uf, dados.Endereco.Cep);

            Pedido pedido = null;

            // ================================================================
            // A TRANSACAO AQUI NAO É OPCIONAL - ELA FAZ PARTE DA NUMERACAO
            // ================================================================
            //
            // GerarProximoNumero trava a faixa de numeros do ano no banco com
            // UPDLOCK/HOLDLOCK, e HOLDLOCK so segura o bloqueio ATE O FIM DA
            // TRANSACAO. Sem esta transacao envolvendo geracao + INSERT, o
            // bloqueio seria liberado no fim daquele SELECT e duas requisicoes
            // simultaneas voltariam a gerar o mesmo numero.
            //
            // Ou seja: a garantia esta repartida entre dois arquivos, e o outro
            // é Infrastructure/Dados/Repositorios/PedidoRepositorio.cs. Leia o
            // comentario de la antes de mexer em qualquer um dos dois.
            //
            // A transacao tambem resolve o de sempre: a auditoria precisa do Id,
            // que so existe depois do INSERT, entao sao dois SaveChanges - e nao
            // pode existir pedido gravado sem a linha de auditoria.
            _unidadeDeTrabalho.ExecutarEmTransacao(() =>
            {
                var numero = _pedidos.GerarProximoNumero(_relogio.AgoraUtc.Year);

                // A regra "cliente inativo nao compra" é verificada DENTRO de
                // Pedido.Criar. Nao repetimos o if aqui: duplicar a regra em duas
                // camadas garante que um dia elas vao divergir.
                pedido = Pedido.Criar(numero, cliente, endereco, _relogio.AgoraUtc);

                _pedidos.Adicionar(pedido);
                _unidadeDeTrabalho.Salvar();

                _auditoria.Registrar(AcaoAuditada.Criacao, "Pedido", pedido.Id.ToString(),
                    string.Format("Pedido {0} criado para o cliente '{1}'.", pedido.Numero, cliente.Nome));
                _unidadeDeTrabalho.Salvar();
            });

            _log.Informacao("Pedido criado. Numero={Numero} ClienteId={ClienteId}", pedido.Numero, cliente.Id);

            return pedido.Id;
        }

        public void AdicionarItem(int pedidoId, int produtoId, int quantidade)
        {
            var pedido = ObterCompletoOuFalhar(pedidoId);

            var produto = _produtos.ObterPorId(produtoId);
            if (produto == null) throw ExcecaoDeRegistroNaoEncontrado.De("Produto");

            // Toda a regra (status permite alterar? produto ativo? ja existe o
            // item? quantidade valida?) esta dentro do agregado. Aqui so buscamos
            // os dados e delegamos - é exatamente isso que "Controller fino" e
            // "Application fino" significam.
            pedido.AdicionarItem(produto, quantidade);

            _unidadeDeTrabalho.Salvar();
        }

        public void AlterarQuantidadeDoItem(int pedidoId, int produtoId, int quantidade)
        {
            var pedido = ObterCompletoOuFalhar(pedidoId);

            pedido.AlterarQuantidadeDoItem(produtoId, quantidade);

            _unidadeDeTrabalho.Salvar();
        }

        public void RemoverItem(int pedidoId, int produtoId)
        {
            var pedido = ObterCompletoOuFalhar(pedidoId);

            pedido.RemoverItem(produtoId);

            _unidadeDeTrabalho.Salvar();
        }

        /// <summary>
        /// ALTERAR O ENDERECO DE ENTREGA.
        ///
        /// === POR QUE ESTE CASO DE USO EXISTE? ===
        /// Porque o endereco do pedido é uma COPIA feita no momento da venda
        /// (veja o comentario sobre "documento historico" em ItemDoPedido.cs).
        /// Isso resolve o problema de o pedido antigo nao mudar quando o cliente
        /// se muda - mas cria outro: um erro de digitacao, ou um "entregue no
        /// meu trabalho", ficariam congelados para sempre.
        ///
        /// Repare que NAO ha nenhum "if" de negocio aqui. Ate que ponto do ciclo
        /// de vida a troca é permitida (nao vale para pedido ja enviado, nem
        /// cancelado) é decisao do agregado, e esta dentro de
        /// Pedido.AlterarEnderecoDeEntrega. Este metodo so busca, converte e
        /// grava - inclusive a auditoria, que aqui importa: mudar para onde a
        /// mercadoria vai é exatamente o tipo de alteracao que se investiga
        /// depois.
        /// </summary>
        public void AlterarEnderecoDeEntrega(int pedidoId, EnderecoDeEntregaInformado dados)
        {
            var pedido = ObterOuFalhar(pedidoId);

            // Endereco.Criar valida formato de CEP, UF e campos obrigatorios.
            // Texto cru vira Value Object na fronteira - o mesmo padrao do
            // cadastro de cliente.
            var novoEndereco = Endereco.Criar(dados.Logradouro, dados.NumeroDoEndereco,
                                              dados.Complemento, dados.Bairro,
                                              dados.Cidade, dados.Uf, dados.Cep);

            var enderecoAnterior = pedido.EnderecoDeEntrega.EmLinhaUnica;

            pedido.AlterarEnderecoDeEntrega(novoEndereco);

            _auditoria.Registrar(AcaoAuditada.Alteracao, "Pedido", pedido.Id.ToString(),
                string.Format("Endereco de entrega do pedido {0} alterado de '{1}' para '{2}'.",
                    pedido.Numero, enderecoAnterior, novoEndereco.EmLinhaUnica));

            _unidadeDeTrabalho.Salvar();

            _log.Informacao("Endereco de entrega alterado. Numero={Numero}", pedido.Numero);
        }

        /// <summary>
        /// ===== O CASO DE USO MAIS IMPORTANTE DO SISTEMA =====
        ///
        /// Finalizar um pedido significa: fechar o carrinho E baixar o estoque de
        /// todos os produtos, tudo ou nada.
        ///
        /// Repare na DIVISAO DE TRABALHO:
        ///
        ///   Application (aqui)          | Domain
        ///   ----------------------------|--------------------------------------
        ///   busca o pedido              | decide se o pedido pode ser finalizado
        ///   busca os produtos (1 query) | decide se ha estoque suficiente
        ///   abre a transacao            | faz a baixa respeitando as invariantes
        ///   trata concorrencia          |
        ///   grava a auditoria           |
        ///
        /// Nenhum "if" de negocio mora aqui. Se voce se pegar escrevendo
        /// "if (pedido.Status == ...)" dentro de um Application Service, pare:
        /// essa decisao pertence a entidade.
        /// </summary>
        public void Finalizar(int pedidoId)
        {
            var pedido = ObterCompletoOuFalhar(pedidoId);

            // UMA consulta para todos os produtos do pedido, em vez de uma por
            // item. Com 20 itens, a diferenca é 1 SELECT contra 20.
            var idsDosProdutos = pedido.Itens.Select(i => i.ProdutoId).ToList();
            var produtos = _produtos.ObterPorIds(idsDosProdutos);

            try
            {
                _unidadeDeTrabalho.ExecutarEmTransacao(() =>
                {
                    // 1. O dominio verifica tudo e baixa o estoque (tudo ou nada).
                    _reservaDeEstoque.Baixar(pedido, produtos);

                    // 2. O pedido muda de estado (valida "tem itens?", "esta em rascunho?").
                    pedido.Finalizar(_relogio.AgoraUtc);

                    _auditoria.Registrar(AcaoAuditada.Alteracao, "Pedido", pedido.Id.ToString(),
                        string.Format("Pedido {0} finalizado. Total: {1}.", pedido.Numero, pedido.Total));

                    // 3. Pedido, itens, estoque dos produtos e auditoria: TUDO em
                    //    um unico SaveChanges, dentro de uma unica transacao.
                    //    Se qualquer parte falhar, nada é gravado - nao existe
                    //    "pedido finalizado com estoque nao baixado".
                    _unidadeDeTrabalho.Salvar();
                });
            }
            catch (ExcecaoDeConcorrencia)
            {
                // CONCORRENCIA: outra pessoa alterou o mesmo produto/pedido entre
                // a nossa leitura e a nossa gravacao. O RowVersion pegou isso.
                //
                // Nao tentamos "resolver" automaticamente: reaplicar a baixa as
                // cegas poderia deixar o estoque negativo, que é exatamente o que
                // estamos evitando. Transformamos em mensagem clara para o usuario
                // tentar de novo com os dados atualizados.
                _log.Aviso("Conflito de concorrencia ao finalizar o pedido {PedidoId}.", pedidoId);

                throw new ExcecaoDeDominio(
                    "Este pedido ou o estoque de um dos produtos foi alterado por outro usuario. " +
                    "Recarregue a pagina e tente novamente.");
            }

            _log.Informacao("Pedido finalizado. Numero={Numero}", pedido.Numero);
        }

        public void ConfirmarPagamento(int pedidoId, FormaDePagamento forma)
        {
            var pedido = ObterCompletoOuFalhar(pedidoId);

            // Simulacao do retorno de um gateway de pagamento. Em producao, este
            // identificador viria da resposta da adquirente e o fluxo envolveria
            // confirmacao assincrona (webhook). Veja Domain/Pedidos/Pagamento.cs.
            var identificadorDaTransacao = "SIM-" + Guid.NewGuid().ToString("N").Substring(0, 16).ToUpperInvariant();

            pedido.ConfirmarPagamento(forma, identificadorDaTransacao, _relogio.AgoraUtc);

            _auditoria.Registrar(AcaoAuditada.Pagamento, "Pedido", pedido.Id.ToString(),
                string.Format("Pagamento do pedido {0} confirmado via {1}. Valor: {2}.",
                    pedido.Numero, forma, pedido.Total));

            _unidadeDeTrabalho.Salvar();

            _log.Informacao("Pagamento confirmado. Numero={Numero} Forma={Forma}", pedido.Numero, forma);
        }

        public void MarcarComoEnviado(int pedidoId)
        {
            var pedido = ObterOuFalhar(pedidoId);
            pedido.MarcarComoEnviado();

            _auditoria.Registrar(AcaoAuditada.Alteracao, "Pedido", pedido.Id.ToString(),
                string.Format("Pedido {0} marcado como enviado.", pedido.Numero));

            _unidadeDeTrabalho.Salvar();
        }

        public void MarcarComoEntregue(int pedidoId)
        {
            var pedido = ObterOuFalhar(pedidoId);
            pedido.MarcarComoEntregue();

            _auditoria.Registrar(AcaoAuditada.Alteracao, "Pedido", pedido.Id.ToString(),
                string.Format("Pedido {0} marcado como entregue.", pedido.Numero));

            _unidadeDeTrabalho.Salvar();
        }

        /// <summary>
        /// Cancelar um pedido ja finalizado precisa DEVOLVER os itens ao estoque.
        /// Quem sabe se ha o que devolver é o proprio pedido
        /// (CancelamentoDeveReporEstoque) - por isso nao ha um "if (status == ...)"
        /// aqui. Perguntamos ao dominio em vez de decidir por ele.
        /// </summary>
        public void Cancelar(int pedidoId, string motivo)
        {
            var pedido = ObterCompletoOuFalhar(pedidoId);

            var deveReporEstoque = pedido.CancelamentoDeveReporEstoque();

            _unidadeDeTrabalho.ExecutarEmTransacao(() =>
            {
                if (deveReporEstoque)
                {
                    var produtos = _produtos.ObterPorIds(pedido.Itens.Select(i => i.ProdutoId).ToList());
                    _reservaDeEstoque.Repor(pedido, produtos);
                }

                pedido.Cancelar(motivo, _relogio.AgoraUtc);

                _auditoria.Registrar(AcaoAuditada.Cancelamento, "Pedido", pedido.Id.ToString(),
                    string.Format("Pedido {0} cancelado. Motivo: {1}.", pedido.Numero, motivo));

                _unidadeDeTrabalho.Salvar();
            });

            _log.Informacao("Pedido cancelado. Numero={Numero} ReposEstoque={Repos}",
                pedido.Numero, deveReporEstoque);
        }

        private Pedido ObterOuFalhar(int id)
        {
            var pedido = _pedidos.ObterPorId(id);
            if (pedido == null) throw ExcecaoDeRegistroNaoEncontrado.De("Pedido");
            return pedido;
        }

        private Pedido ObterCompletoOuFalhar(int id)
        {
            var pedido = _pedidos.ObterCompletoPorId(id);
            if (pedido == null) throw ExcecaoDeRegistroNaoEncontrado.De("Pedido");
            return pedido;
        }
    }
}
