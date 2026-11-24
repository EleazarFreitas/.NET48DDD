using GestaoPedidos.Domain.Pedidos;

namespace GestaoPedidos.Web.Models
{
    /// <summary>
    /// Traduz o status do pedido em uma classe de cor do Bootstrap.
    ///
    /// === POR QUE ISSO NAO ESTA NA VIEW NEM NO DOMINIO? ===
    ///
    /// Na View seria um switch de 6 casos repetido na listagem E na tela de
    /// detalhe - e um dia as duas telas mostrariam cores diferentes para o mesmo
    /// status.
    ///
    /// No dominio seria pior: a entidade Pedido passaria a conhecer nomes de
    /// classes CSS do Bootstrap. Trocar de framework de front-end obrigaria a
    /// mexer na camada de negocio, o que nao faz o menor sentido.
    ///
    /// Entao fica aqui, na camada Web: é uma decisao de APRESENTACAO, escrita uma
    /// unica vez, no lugar onde as decisoes de apresentacao moram.
    ///
    /// Note tambem que é uma classe estatica simples, sem interface e sem
    /// injecao: é uma funcao pura, determinada apenas pela entrada. Abstrair
    /// isso nao traria beneficio nenhum.
    /// </summary>
    public static class AuxiliarDeStatus
    {
        public static string CorDoBadge(int statusCodigo)
        {
            switch ((StatusDoPedido)statusCodigo)
            {
                case StatusDoPedido.Rascunho: return "secondary";
                case StatusDoPedido.AguardandoPagamento: return "warning";
                case StatusDoPedido.Pago: return "info";
                case StatusDoPedido.Enviado: return "primary";
                case StatusDoPedido.Entregue: return "success";
                case StatusDoPedido.Cancelado: return "danger";
                default: return "light";
            }
        }
    }
}
