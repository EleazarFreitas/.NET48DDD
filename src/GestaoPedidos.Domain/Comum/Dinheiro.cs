using System;
using System.Collections.Generic;
using System.Globalization;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// Value Object que representa um valor monetário em reais.
    ///
    /// Por que isso existe, se `decimal` já funcionaria?
    /// Porque existem DUAS regras reais de negócio aqui, e elas se repetiriam
    /// espalhadas pelo sistema se usássemos decimal solto:
    ///
    ///   1. dinheiro nunca é negativo neste sistema (preço, subtotal, total);
    ///   2. dinheiro tem sempre 2 casas decimais, e o arredondamento precisa ser
    ///      o mesmo em todo lugar (senão o total do pedido "não fecha" por centavos).
    ///
    /// Este é o exemplo de um VO que SE PAGA. Compare com `Cliente.Telefone`,
    /// que é só uma string — lá não haveria regra nenhuma para proteger.
    ///
    /// Cuidado clássico: NUNCA use `double`/`float` para dinheiro. Eles são binários
    /// e não representam 0,10 exatamente; somando muitas vezes o valor "escorre".
    /// `decimal` é decimal de verdade e é o tipo correto (mapeia para
    /// SQL Server decimal(18,2) — veja Infrastructure/Dados/Mapeamentos).
    /// </summary>
    public sealed class Dinheiro : ObjetoDeValor
    {
        public static readonly Dinheiro Zero = new Dinheiro(0m);

        public decimal Valor { get; private set; }

        // Exigido pelo EF6 (ComplexType). Veja o comentario em Clientes/Email.cs.
        private Dinheiro() { }

        private Dinheiro(decimal valor)
        {
            Valor = valor;
        }

        public static Dinheiro De(decimal valor)
        {
            ExcecaoDeDominio.Se(valor < 0, "Valor monetário não pode ser negativo.");

            // MidpointRounding.AwayFromZero: 2,345 -> 2,35.
            // O padrão do .NET é "banker's rounding" (2,345 -> 2,34), que surpreende
            // o usuário e não bate com o que o financeiro espera.
            return new Dinheiro(Math.Round(valor, 2, MidpointRounding.AwayFromZero));
        }

        public Dinheiro Somar(Dinheiro outro)
        {
            return De(Valor + outro.Valor);
        }

        public Dinheiro Subtrair(Dinheiro outro)
        {
            // Se o resultado for negativo, De() lança ExcecaoDeDominio.
            // Isso é proposital: um desconto maior que o total é um erro de regra,
            // não um total negativo que deveria seguir viagem silenciosamente.
            return De(Valor - outro.Valor);
        }

        public Dinheiro Multiplicar(int quantidade)
        {
            ExcecaoDeDominio.Se(quantidade < 0, "Quantidade não pode ser negativa.");
            return De(Valor * quantidade);
        }

        public Dinheiro AplicarPercentual(decimal percentual)
        {
            ExcecaoDeDominio.Se(percentual < 0 || percentual > 100,
                "Percentual deve estar entre 0 e 100.");

            return De(Valor * percentual / 100m);
        }

        public bool EhZero()
        {
            return Valor == 0m;
        }

        protected override IEnumerable<object> ObterComponentesDeIgualdade()
        {
            yield return Valor;
        }

        public override string ToString()
        {
            return Valor.ToString("C", CultureInfo.GetCultureInfo("pt-BR"));
        }
    }
}
