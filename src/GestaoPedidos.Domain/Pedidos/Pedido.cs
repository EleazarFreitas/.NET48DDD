using System;
using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Produtos;

namespace GestaoPedidos.Domain.Pedidos
{
    /// <summary>
    /// AGGREGATE ROOT de Pedido - o agregado mais rico do sistema.
    ///
    /// Um AGREGADO é um grupo de objetos que precisam ser salvos e validados JUNTOS,
    /// com uma unica porta de entrada (a raiz). Aqui:
    ///
    ///     Pedido (raiz)
    ///       +-- ItemDoPedido  (lista)
    ///       +-- Pagamento
    ///
    /// A regra "o total do pedido é a soma dos itens menos o desconto" so faz
    /// sentido se itens e pedido forem tratados como uma unidade. Por isso:
    ///
    ///   - a lista de itens é exposta como IReadOnlyList (ninguem faz .Add por fora);
    ///   - os metodos de ItemDoPedido sao internal;
    ///   - toda mudanca passa por um metodo daqui, que verifica o STATUS antes.
    ///
    /// A INVARIANTE MAIS IMPORTANTE desta classe é:
    ///     "itens so podem mudar enquanto o pedido estiver em Rascunho".
    /// Sem isso, alguem alteraria um pedido ja pago e o valor cobrado nao bateria
    /// mais com o valor do pedido.
    ///
    /// O pedido tambem NAO contem o objeto Cliente, apenas ClienteId: cliente é
    /// outro agregado (veja o comentario em Clientes/Cliente.cs).
    /// </summary>
    public class Pedido : Entidade
    {
        private readonly List<ItemDoPedido> _itens = new List<ItemDoPedido>();

        /// <summary>Numero visivel ao usuario (ex.: PED-2026-000123). Nao é a PK.</summary>
        public string Numero { get; private set; }

        public int ClienteId { get; private set; }
        public StatusDoPedido Status { get; private set; }
        public DateTime DataDeCriacaoUtc { get; private set; }
        public DateTime? DataDeFinalizacaoUtc { get; private set; }
        public DateTime? DataDeCancelamentoUtc { get; private set; }
        public string MotivoDoCancelamento { get; private set; }

        /// <summary>Copia do endereco no momento da venda. Ver comentario em ItemDoPedido.</summary>
        public Endereco EnderecoDeEntrega { get; private set; }

        public Pagamento Pagamento { get; private set; }

        /// <summary>
        /// Controle de concorrencia otimista (coluna rowversion no SQL Server).
        ///
        /// Cenario real: dois operadores abrem o mesmo pedido, um cancela e o outro
        /// marca como enviado. Sem isso, o ultimo a salvar sobrescreve o primeiro
        /// silenciosamente. Com isso, o EF6 gera
        ///     UPDATE ... WHERE Id = @id AND RowVersion = @rowVersionOriginal
        /// e, se nada for atualizado, lanca DbUpdateConcurrencyException.
        /// Veja o tratamento em Application/Pedidos/PedidoAppServico.cs.
        /// </summary>
        public byte[] RowVersion { get; private set; }

        /// <summary>
        /// So leitura para o mundo externo. Se fosse List publica, qualquer
        /// Controller poderia dar .Add()/.Clear() e escapar de TODAS as regras
        /// desta classe. É o erro numero 1 ao modelar agregados.
        /// </summary>
        public IReadOnlyList<ItemDoPedido> Itens
        {
            get { return _itens.AsReadOnly(); }
        }

        /// <summary>
        /// NAO USE ESTA PROPRIEDADE. Ela existe apenas para o Entity Framework.
        ///
        /// Por que ela é necessaria? Porque o EF6 nao sabe preencher um campo
        /// privado (_itens) nem uma propriedade IReadOnlyList - ele exige uma
        /// ICollection publica para materializar a lista vinda do banco.
        /// (Essa limitacao so foi resolvida no EF Core, com mapeamento de campo,
        /// e este projeto é propositalmente .NET Framework 4.8 + EF6.)
        ///
        /// Entao o mapeamento aponta para ca e a leitura publica continua sendo
        /// Itens, que é somente-leitura. O nome feio é de proposito: é para
        /// doer ao ver isso em um Controller e nao passar em revisao de codigo.
        ///
        /// Este é um exemplo honesto de que a teoria as vezes esbarra na
        /// ferramenta. O importante é onde voce coloca o remendo: aqui ele fica
        /// isolado em uma propriedade documentada, em vez de abrir a lista
        /// inteira para escrita e desmontar o agregado.
        ///
        /// Sobre o "virtual": ele so teria efeito com proxies de lazy loading,
        /// que este projeto DESLIGA em BancoDeDados.cs. Fica aqui por ser a
        /// convencao de navegacao do EF6 e por nao custar nada - mas nao é ele
        /// que faz a colecao funcionar.
        /// </summary>
        public virtual ICollection<ItemDoPedido> ItensParaPersistencia
        {
            get { return _itens; }
        }

        protected Pedido() { }

        public static Pedido Criar(string numero, Cliente cliente, Endereco enderecoDeEntrega, DateTime agoraUtc)
        {
            if (cliente == null) throw new ExcecaoDeDominio("Cliente e obrigatorio para criar um pedido.");
            if (enderecoDeEntrega == null) throw new ExcecaoDeDominio("Endereco de entrega e obrigatorio.");
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(numero), "Numero do pedido e obrigatorio.");

            // Regra de negocio verificada ja na criacao: nao adianta deixar montar
            // o carrinho inteiro para so no fim dizer que o cliente esta inativo.
            ExcecaoDeDominio.Se(!cliente.PodeComprar(),
                string.Format("O cliente {0} esta inativo e nao pode realizar pedidos.", cliente.Nome));

            return new Pedido
            {
                Numero = numero,
                ClienteId = cliente.Id,
                EnderecoDeEntrega = enderecoDeEntrega,
                Status = StatusDoPedido.Rascunho,
                DataDeCriacaoUtc = agoraUtc
            };
        }

        // ---------------------------------------------------------------------
        // VALORES CALCULADOS
        // ---------------------------------------------------------------------

        public Dinheiro Subtotal
        {
            get
            {
                return _itens.Aggregate(Dinheiro.Zero, (total, item) => total.Somar(item.Subtotal));
            }
        }

        /// <summary>
        /// Politica de desconto por volume.
        ///
        /// POR QUE ISSO NAO É UM "DOMAIN SERVICE"?
        /// Porque a regra usa exclusivamente dados do proprio pedido. Um Domain
        /// Service so se justifica quando a regra NAO cabe em uma unica entidade
        /// (ex.: precisa cruzar Pedido com varios Produtos - veja
        /// ReservaDeEstoque.cs, que é o caso onde criamos um de verdade).
        ///
        /// Criar "CalculadoraDeDescontoService" aqui deixaria o Pedido anemico e
        /// espalharia a regra para longe do dado que ela usa. Regra que cabe na
        /// entidade fica na entidade.
        /// </summary>
        public Dinheiro Desconto
        {
            get
            {
                var subtotal = Subtotal;

                if (subtotal.Valor >= 1000m) return subtotal.AplicarPercentual(10m);
                if (subtotal.Valor >= 500m) return subtotal.AplicarPercentual(5m);

                return Dinheiro.Zero;
            }
        }

        public Dinheiro Total
        {
            get { return Subtotal.Subtrair(Desconto); }
        }

        public int QuantidadeTotalDeItens
        {
            get { return _itens.Sum(i => i.Quantidade); }
        }

        // ---------------------------------------------------------------------
        // COMPORTAMENTO
        // ---------------------------------------------------------------------

        /// <summary>
        /// Adiciona um produto ao pedido.
        ///
        /// Recebe o PRODUTO (outro agregado) apenas para LER nome e preco. O pedido
        /// nao guarda a referencia nem altera o produto - a baixa de estoque
        /// acontece so na finalizacao. Ler outro agregado e legitimo; alterar nao.
        /// </summary>
        public void AdicionarItem(Produto produto, int quantidade)
        {
            GarantirQuePodeAlterarItens();

            if (produto == null) throw new ExcecaoDeDominio("Produto e obrigatorio.");
            ExcecaoDeDominio.Se(!produto.Ativo,
                string.Format("O produto {0} esta inativo e nao pode ser vendido.", produto.Nome));

            // Produto repetido soma a quantidade em vez de criar uma segunda linha.
            // Sem isso, a tela mostraria o mesmo produto duas vezes e o usuario
            // acharia que é bug (e as duas linhas divergiriam ao editar).
            var itemExistente = _itens.FirstOrDefault(i => i.ProdutoId == produto.Id);
            if (itemExistente != null)
            {
                itemExistente.AcrescentarQuantidade(quantidade);
                return;
            }

            _itens.Add(new ItemDoPedido(produto.Id, produto.Nome, produto.Preco, quantidade));
        }

        public void AlterarQuantidadeDoItem(int produtoId, int novaQuantidade)
        {
            GarantirQuePodeAlterarItens();

            var item = _itens.FirstOrDefault(i => i.ProdutoId == produtoId);
            if (item == null) throw new ExcecaoDeDominio("Item nao encontrado neste pedido.");

            item.AlterarQuantidade(novaQuantidade);
        }

        public void RemoverItem(int produtoId)
        {
            GarantirQuePodeAlterarItens();

            var item = _itens.FirstOrDefault(i => i.ProdutoId == produtoId);
            if (item == null) throw new ExcecaoDeDominio("Item nao encontrado neste pedido.");

            _itens.Remove(item);
        }

        public void AlterarEnderecoDeEntrega(Endereco novoEndereco)
        {
            if (novoEndereco == null) throw new ExcecaoDeDominio("Endereco de entrega e obrigatorio.");

            ExcecaoDeDominio.Se(Status == StatusDoPedido.Enviado || Status == StatusDoPedido.Entregue,
                "Nao e possivel alterar o endereco de um pedido ja enviado.");

            ExcecaoDeDominio.Se(Status == StatusDoPedido.Cancelado,
                "Nao e possivel alterar um pedido cancelado.");

            EnderecoDeEntrega = novoEndereco;
        }

        /// <summary>
        /// Fecha o carrinho: o pedido passa a aguardar pagamento e os itens
        /// ficam congelados.
        ///
        /// A BAIXA DE ESTOQUE NAO ACONTECE AQUI. Ela envolve OUTROS agregados
        /// (Produto), e um agregado nao deve alterar outro diretamente - isso
        /// criaria uma transacao gigante e acoplaria os dois. Quem coordena a
        /// baixa é o servico de dominio ReservaDeEstoque, chamado pelo caso de
        /// uso. Veja ReservaDeEstoque.cs e Application/Pedidos/PedidoAppServico.cs.
        /// </summary>
        public void Finalizar(DateTime agoraUtc)
        {
            ExcecaoDeDominio.Se(Status != StatusDoPedido.Rascunho,
                string.Format("Apenas pedidos em rascunho podem ser finalizados. Status atual: {0}.", Status));

            ExcecaoDeDominio.Se(!_itens.Any(),
                "Nao e possivel finalizar um pedido sem itens.");

            Status = StatusDoPedido.AguardandoPagamento;
            DataDeFinalizacaoUtc = agoraUtc;
        }

        public void ConfirmarPagamento(FormaDePagamento forma, string identificadorDaTransacao, DateTime agoraUtc)
        {
            ExcecaoDeDominio.Se(Status != StatusDoPedido.AguardandoPagamento,
                string.Format("Somente pedidos aguardando pagamento podem ser pagos. Status atual: {0}.", Status));

            Pagamento = new Pagamento(forma, Total, identificadorDaTransacao, agoraUtc);
            Status = StatusDoPedido.Pago;
        }

        public void MarcarComoEnviado()
        {
            ExcecaoDeDominio.Se(Status != StatusDoPedido.Pago,
                "Somente pedidos pagos podem ser enviados.");

            Status = StatusDoPedido.Enviado;
        }

        public void MarcarComoEntregue()
        {
            ExcecaoDeDominio.Se(Status != StatusDoPedido.Enviado,
                "Somente pedidos enviados podem ser marcados como entregues.");

            Status = StatusDoPedido.Entregue;
        }

        public void Cancelar(string motivo, DateTime agoraUtc)
        {
            ExcecaoDeDominio.Se(Status == StatusDoPedido.Entregue,
                "Um pedido ja entregue nao pode ser cancelado.");

            ExcecaoDeDominio.Se(Status == StatusDoPedido.Cancelado,
                "Este pedido ja esta cancelado.");

            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(motivo),
                "Informe o motivo do cancelamento.");

            Status = StatusDoPedido.Cancelado;
            MotivoDoCancelamento = motivo.Trim();
            DataDeCancelamentoUtc = agoraUtc;
        }

        /// <summary>
        /// Responde se o cancelamento deve devolver itens ao estoque.
        ///
        /// So ha o que devolver se o estoque chegou a ser baixado, o que acontece
        /// na finalizacao. Cancelar um rascunho nao mexe em estoque nenhum.
        /// Quem sabe responder isso é o pedido - por isso o metodo esta aqui, e
        /// nao um "if (status == ...)" solto dentro do Application Service.
        ///
        /// Repare que "Enviado" tambem repoe: a regra deste sistema é "o que foi
        /// baixado volta", e assume que a mercadoria retorna ao deposito. Em um
        /// negocio real, cancelar um pedido ja despachado envolve logistica
        /// reversa (a devolucao pode nao acontecer, ou chegar avariada) e o
        /// estoque so deveria voltar quando a mercadoria voltasse. É uma
        /// simplificacao deliberada - é exatamente o tipo de regra que, por
        /// morar aqui, muda em UM lugar quando o negocio pedir.
        /// </summary>
        public bool CancelamentoDeveReporEstoque()
        {
            return Status == StatusDoPedido.AguardandoPagamento
                || Status == StatusDoPedido.Pago
                || Status == StatusDoPedido.Enviado;
        }

        public bool PodeSerEditado()
        {
            return Status == StatusDoPedido.Rascunho;
        }

        private void GarantirQuePodeAlterarItens()
        {
            ExcecaoDeDominio.Se(Status != StatusDoPedido.Rascunho,
                string.Format(
                    "Os itens so podem ser alterados enquanto o pedido esta em rascunho. Status atual: {0}.",
                    Status));
        }
    }
}
