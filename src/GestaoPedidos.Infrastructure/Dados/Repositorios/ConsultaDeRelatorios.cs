using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using GestaoPedidos.Application.Relatorios;
using GestaoPedidos.Domain.Pedidos;

namespace GestaoPedidos.Infrastructure.Dados.Repositorios
{
    /// <summary>
    /// Consultas de leitura para dashboard e relatorios.
    ///
    /// ===================================================================
    /// ESTE ARQUIVO MOSTRA A DIFERENCA ENTRE "CARREGAR OBJETOS" E "CONSULTAR".
    ///
    /// Os repositorios carregam AGREGADOS para aplicar regras e alterar dados.
    /// Aqui nao queremos objetos: queremos NUMEROS. Entao projetamos direto para
    /// DTO com Select, e o SQL Server faz o trabalho pesado (GROUP BY, SUM).
    ///
    /// Compare mentalmente as duas formas de fazer "produtos mais vendidos":
    ///
    ///   ERRADO (via repositorio):
    ///       carregar todos os pedidos do periodo + todos os itens,
    ///       agrupar em memoria com LINQ to Objects.
    ///       -> centenas de MB de RAM, dezenas de segundos.
    ///
    ///   CERTO (aqui):
    ///       um GROUP BY no banco devolvendo 10 linhas.
    ///       -> alguns milissegundos, alguns KB.
    ///
    /// A diferenca nao e "estilo": e a diferenca entre a tela abrir e a
    /// aplicacao cair.
    /// ===================================================================
    /// </summary>
    public class ConsultaDeRelatorios : IConsultaDeRelatorios
    {
        private readonly BancoDeDados _contexto;

        public ConsultaDeRelatorios(BancoDeDados contexto)
        {
            _contexto = contexto;
        }

        public ResumoDoDashboard ObterResumoDoDashboard()
        {
            var agora = DateTime.UtcNow;
            var inicioDoMes = new DateTime(agora.Year, agora.Month, 1);

            // Status que representam venda efetivada. Cancelados e rascunhos nao
            // entram no faturamento - contar rascunho como venda e um erro de
            // relatorio que so aparece quando alguem questiona o numero.
            var statusFaturados = new[]
            {
                StatusDoPedido.Pago,
                StatusDoPedido.Enviado,
                StatusDoPedido.Entregue
            };

            var pedidosDoMes = _contexto.Pedidos
                .AsNoTracking()
                .Where(p => p.DataDeCriacaoUtc >= inicioDoMes && statusFaturados.Contains(p.Status));

            // Cada Count()/Sum() abaixo e uma consulta enxuta que NAO traz linha
            // nenhuma para a memoria - so o numero agregado.
            return new ResumoDoDashboard
            {
                TotalDeClientesAtivos = _contexto.Clientes.AsNoTracking().Count(c => c.Ativo),
                TotalDeProdutosAtivos = _contexto.Produtos.AsNoTracking().Count(p => p.Ativo),

                PedidosAguardandoPagamento = _contexto.Pedidos.AsNoTracking()
                    .Count(p => p.Status == StatusDoPedido.AguardandoPagamento),

                ProdutosComEstoqueBaixo = _contexto.Produtos.AsNoTracking()
                    .Count(p => p.Ativo && p.QuantidadeEmEstoque <= 5),

                PedidosNoMes = pedidosDoMes.Count(),

                // O total do pedido e calculado (soma dos itens menos desconto) e,
                // por isso, NAO existe como coluna. Somamos os itens no banco.
                //
                // Nota honesta: esta soma ignora o desconto por volume, que e uma
                // regra de dominio em C# e o SQL nao conhece. Para um indicador de
                // dashboard, a aproximacao e aceitavel e esta documentada. Se o
                // numero precisasse bater com o financeiro ao centavo, a saida
                // correta seria gravar o total no fechamento do pedido (snapshot)
                // - e nao tentar reimplementar a regra de desconto em SQL, que
                // duplicaria a regra em dois lugares.
                FaturamentoNoMes = pedidosDoMes
                    .SelectMany(p => p.ItensParaPersistencia)
                    .Select(i => i.PrecoUnitario.Valor * i.Quantidade)
                    .DefaultIfEmpty(0m)   // evita erro quando nao ha nenhum pedido
                    .Sum()
            };
        }

        public IReadOnlyList<VendaPorPeriodo> ObterVendasPorDia(DateTime inicioUtc, DateTime fimUtc)
        {
            var limite = fimUtc.Date.AddDays(1);

            var statusFaturados = new[]
            {
                StatusDoPedido.Pago,
                StatusDoPedido.Enviado,
                StatusDoPedido.Entregue
            };

            // DbFunctions.TruncateTime remove a hora. O EF6 traduz para algo
            // como "convert(datetime2, convert(varchar(255), coluna, 102), 102)"
            // - nao e o CAST(... AS date) que voce escreveria a mao, mas o
            // efeito e o mesmo. Sem isso, cada pedido cairia em um grupo
            // diferente (porque o horario e distinto) e o "por dia" nao
            // agruparia nada.
            //
            // Nao da para usar ".Date" aqui: o EF6 nao sabe traduzir a propriedade
            // Date do C# para SQL e lanca NotSupportedException em tempo de
            // execucao. Esse e um erro comum e a mensagem nao ajuda muito.
            var agrupado = _contexto.Pedidos
                .AsNoTracking()
                .Where(p => p.DataDeCriacaoUtc >= inicioUtc
                         && p.DataDeCriacaoUtc < limite
                         && statusFaturados.Contains(p.Status))
                .GroupBy(p => DbFunctions.TruncateTime(p.DataDeCriacaoUtc))
                .Select(g => new
                {
                    Dia = g.Key,
                    QuantidadeDePedidos = g.Count(),
                    Total = g.SelectMany(p => p.ItensParaPersistencia)
                             .Select(i => i.PrecoUnitario.Valor * i.Quantidade)
                             .DefaultIfEmpty(0m)
                             .Sum()
                })
                .OrderBy(x => x.Dia)
                .ToList();   // <- so aqui a consulta vai ao banco

            // A conversao final para o DTO acontece em MEMORIA, depois do ToList().
            // Nao da para fazer isso dentro do Select da consulta porque o EF
            // precisaria traduzir o construtor do DTO para SQL.
            return agrupado
                .Select(x => new VendaPorPeriodo
                {
                    Dia = x.Dia ?? DateTime.MinValue,
                    QuantidadeDePedidos = x.QuantidadeDePedidos,
                    Total = x.Total
                })
                .ToList();
        }

        public IReadOnlyList<ProdutoMaisVendido> ObterProdutosMaisVendidos(DateTime inicioUtc, DateTime fimUtc, int quantidade)
        {
            var limite = fimUtc.Date.AddDays(1);

            var statusFaturados = new[]
            {
                StatusDoPedido.Pago,
                StatusDoPedido.Enviado,
                StatusDoPedido.Entregue
            };

            // Esta consulta vira UM comando SQL com JOIN + GROUP BY + ORDER BY +
            // TOP(n). Todo o trabalho acontece no SQL Server; o que volta pela rede
            // sao apenas 10 linhas.
            var maisVendidos = _contexto.Pedidos
                .AsNoTracking()
                .Where(p => p.DataDeCriacaoUtc >= inicioUtc
                         && p.DataDeCriacaoUtc < limite
                         && statusFaturados.Contains(p.Status))
                .SelectMany(p => p.ItensParaPersistencia)
                .GroupBy(i => new { i.ProdutoId, i.NomeDoProduto })
                .Select(g => new
                {
                    g.Key.ProdutoId,
                    g.Key.NomeDoProduto,
                    QuantidadeVendida = g.Sum(i => i.Quantidade),
                    TotalVendido = g.Sum(i => i.PrecoUnitario.Valor * i.Quantidade)
                })
                .OrderByDescending(x => x.QuantidadeVendida)
                .Take(quantidade)
                .ToList();

            // O SKU nao esta no item do pedido (o item guarda uma copia de nome e
            // preco, nao o cadastro inteiro). Buscamos os SKUs em UMA consulta
            // extra, em vez de uma por produto - N+1 novamente evitado.
            var ids = maisVendidos.Select(x => x.ProdutoId).ToList();

            var skus = _contexto.Produtos
                .AsNoTracking()
                .Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.Sku })
                .ToDictionary(p => p.Id, p => p.Sku);

            return maisVendidos
                .Select(x => new ProdutoMaisVendido
                {
                    ProdutoId = x.ProdutoId,
                    Nome = x.NomeDoProduto,
                    Sku = skus.ContainsKey(x.ProdutoId) ? skus[x.ProdutoId] : "-",
                    QuantidadeVendida = x.QuantidadeVendida,
                    TotalVendido = x.TotalVendido
                })
                .ToList();
        }
    }
}
