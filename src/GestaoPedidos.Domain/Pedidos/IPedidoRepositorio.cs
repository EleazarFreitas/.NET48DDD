using System;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Pedidos
{
    public interface IPedidoRepositorio
    {
        /// <summary>
        /// Carrega o pedido SEM os itens. Use quando so precisar do cabecalho
        /// (ex.: mudar status), para nao trazer dados a toa.
        /// </summary>
        Pedido ObterPorId(int id);

        /// <summary>
        /// Carrega o pedido COM itens e pagamento (Include no EF6).
        ///
        /// Por que dois metodos em vez de um so que sempre traz tudo?
        /// Porque "sempre trazer tudo" é como nascem as telas lentas. E porque a
        /// alternativa comum - lazy loading - esconde SELECTs dentro de um foreach
        /// e produz o problema N+1 sem ninguem perceber. Aqui a escolha de carregar
        /// ou nao é EXPLICITA e visivel no nome do metodo.
        /// Neste projeto o lazy loading esta DESLIGADO (veja BancoDeDados.cs).
        /// </summary>
        Pedido ObterCompletoPorId(int id);

        ResultadoPaginado<Pedido> Buscar(string termoDeBusca, int? clienteId, StatusDoPedido? status,
                                         DateTime? dataInicial, DateTime? dataFinal, Paginacao paginacao);

        /// <summary>
        /// Gera o proximo numero sequencial do ano (PED-2026-000123).
        ///
        /// Isso esta no repositorio - e nao no dominio - porque depende do estado
        /// GLOBAL da tabela, e so o banco conhece esse estado. A entidade sozinha
        /// nunca teria como saber qual foi o ultimo numero emitido.
        ///
        /// O contrato promete UNICIDADE, nao sequencia sem buracos: numeros podem
        /// ser "pulados" se a criacao do pedido falhar depois de reservar um.
        /// O porque (e como a implementacao garante a unicidade mesmo com varias
        /// requisicoes simultaneas) esta em
        /// Infrastructure/Dados/Repositorios/PedidoRepositorio.cs.
        /// </summary>
        string GerarProximoNumero(int ano);

        /// <summary>
        /// Nao existe Remover(pedido) neste contrato, e isso é proposital: um
        /// pedido é um documento historico (e fiscal). Ele é CANCELADO - o que
        /// preserva numero, itens, valores e motivo - nunca apagado.
        /// Veja Pedido.Cancelar.
        /// </summary>
        void Adicionar(Pedido pedido);
    }
}
