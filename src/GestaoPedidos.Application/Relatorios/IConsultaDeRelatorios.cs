using System;
using System.Collections.Generic;

namespace GestaoPedidos.Application.Relatorios
{
    public class ResumoDoDashboard
    {
        public int TotalDeClientesAtivos { get; set; }
        public int TotalDeProdutosAtivos { get; set; }
        public int PedidosAguardandoPagamento { get; set; }
        public int PedidosNoMes { get; set; }
        public decimal FaturamentoNoMes { get; set; }
        public int ProdutosComEstoqueBaixo { get; set; }
    }

    public class VendaPorPeriodo
    {
        public DateTime Dia { get; set; }
        public int QuantidadeDePedidos { get; set; }
        public decimal Total { get; set; }
    }

    public class ProdutoMaisVendido
    {
        public int ProdutoId { get; set; }
        public string Nome { get; set; }
        public string Sku { get; set; }
        public int QuantidadeVendida { get; set; }
        public decimal TotalVendido { get; set; }
    }

    /// <summary>
    /// CONSULTAS DE LEITURA (relatorios e dashboard).
    ///
    /// === POR QUE ISTO NAO PASSA PELOS REPOSITORIOS? ===
    ///
    /// Os repositorios existem para carregar AGREGADOS inteiros, com o objetivo de
    /// aplicar regras e alterar dados. Um relatorio nao quer nada disso: ele quer
    /// numeros agregados, vindos de varias tabelas, o mais rapido possivel.
    ///
    /// Fazer "produtos mais vendidos" via repositorio significaria carregar todos
    /// os pedidos do periodo, com todos os itens, para somar em memoria. Com
    /// 50.000 pedidos isso consome centenas de megabytes e leva minutos - quando
    /// um GROUP BY no SQL Server resolve em milissegundos sem trazer nada disso.
    ///
    /// Entao separamos os dois caminhos:
    ///
    ///     ESCRITA  ->  Repositorio -> Agregado -> regras -> SaveChanges
    ///     LEITURA  ->  Consulta    -> projecao direta para DTO (GROUP BY, SUM)
    ///
    /// Essa separacao tem nome (CQRS), mas NAO estamos "fazendo CQRS" aqui: nao ha
    /// banco de leitura separado, nem mensageria, nem event sourcing, nem MediatR.
    /// Nada disso se pagaria neste projeto. Pegamos so a ideia util - consulta e
    /// escrita tem necessidades diferentes - e paramos ai.
    ///
    /// A implementacao usa LINQ com projecao e AsNoTracking; veja o SQL gerado em
    /// Infrastructure/Dados/Repositorios/ConsultaDeRelatorios.cs.
    /// </summary>
    public interface IConsultaDeRelatorios
    {
        ResumoDoDashboard ObterResumoDoDashboard();

        IReadOnlyList<VendaPorPeriodo> ObterVendasPorDia(DateTime inicioUtc, DateTime fimUtc);

        IReadOnlyList<ProdutoMaisVendido> ObterProdutosMaisVendidos(DateTime inicioUtc, DateTime fimUtc, int quantidade);
    }
}
