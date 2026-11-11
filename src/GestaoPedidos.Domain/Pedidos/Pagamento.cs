using System;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Pedidos
{
    public enum FormaDePagamento
    {
        Boleto = 1,
        CartaoDeCredito = 2,
        Pix = 3
    }

    /// <summary>
    /// Pagamento ficticio do pedido. Faz parte do agregado Pedido.
    ///
    /// === POR QUE ESTA CLASSE NAO HERDA DE Entidade? ===
    /// Porque ela nao tem identidade propria. A identidade dela E o pedido: nao
    /// existe "pagamento numero 42" solto no sistema, existe "o pagamento do
    /// pedido 42". Por isso o PedidoId e a propria chave primaria (no banco isso
    /// se chama 1-para-1 por chave compartilhada), e nao ha coluna Id extra.
    ///
    /// O ganho nao e economia de uma coluna: e o BANCO passar a garantir que nao
    /// existam dois pagamentos para o mesmo pedido. Com um Id proprio, essa regra
    /// dependeria de o codigo sempre lembrar de verificar.
    ///
    /// ATENCAO - ESCOPO DIDATICO:
    /// aqui NAO ha integracao real com adquirente/gateway. Confirmar o pagamento
    /// e apenas marcar um estado. Em um sistema real este ponto viraria uma
    /// integracao externa (com retry, idempotencia, webhook de confirmacao e
    /// conciliacao), e ai sim Pagamento provavelmente viraria um agregado
    /// proprio, porque passaria a ter ciclo de vida independente do pedido.
    /// Modele pelo que o sistema faz hoje, nao pelo que ele talvez faca um dia.
    ///
    /// Note que NAO existe numero de cartao nesta classe. Guardar dado de cartao
    /// exige conformidade PCI-DSS; sistemas serios nunca tocam nesse dado - o
    /// gateway devolve um token e e o token que se guarda.
    /// </summary>
    public class Pagamento
    {
        public int PedidoId { get; private set; }
        public FormaDePagamento Forma { get; private set; }
        public Dinheiro Valor { get; private set; }
        public DateTime DataDeConfirmacaoUtc { get; private set; }

        /// <summary>
        /// Identificador devolvido pelo "gateway". Serve para conciliacao e para
        /// tornar a confirmacao rastreavel. Aqui e apenas um valor simulado.
        /// </summary>
        public string IdentificadorDaTransacao { get; private set; }

        protected Pagamento() { }

        internal Pagamento(FormaDePagamento forma, Dinheiro valor, string identificadorDaTransacao, DateTime agoraUtc)
        {
            if (valor == null) throw new ExcecaoDeDominio("Valor do pagamento e obrigatorio.");
            ExcecaoDeDominio.Se(valor.EhZero(), "Valor do pagamento deve ser maior que zero.");
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(identificadorDaTransacao),
                "Identificador da transacao e obrigatorio.");

            Forma = forma;
            Valor = valor;
            IdentificadorDaTransacao = identificadorDaTransacao;
            DataDeConfirmacaoUtc = agoraUtc;
        }
    }
}
