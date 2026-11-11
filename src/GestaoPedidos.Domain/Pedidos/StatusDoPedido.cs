namespace GestaoPedidos.Domain.Pedidos
{
    /// <summary>
    /// Ciclo de vida do pedido.
    ///
    /// Fluxo normal:
    ///     Rascunho -> AguardandoPagamento -> Pago -> Enviado -> Entregue
    /// Fluxo alternativo:
    ///     qualquer um (exceto Entregue) -> Cancelado
    ///
    /// POR QUE OS VALORES SAO EXPLICITOS (= 1, = 2 ...)?
    /// Porque o enum e gravado como int no banco. Se deixassemos o C# numerar
    /// sozinho, inserir um valor novo no MEIO do enum renumeraria todos os
    /// seguintes - e os pedidos ja gravados no banco mudariam de status sozinhos.
    /// Esse e um bug silencioso, catastrofico e classico. Numere sempre a mao,
    /// e ao adicionar um status novo, use um numero NOVO no fim.
    /// </summary>
    public enum StatusDoPedido
    {
        /// <summary>Carrinho em montagem. E o unico status em que os itens podem mudar.</summary>
        Rascunho = 1,

        AguardandoPagamento = 2,
        Pago = 3,
        Enviado = 4,
        Entregue = 5,
        Cancelado = 6
    }
}
