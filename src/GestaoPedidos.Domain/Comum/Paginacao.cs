using System;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// Normaliza os parâmetros de paginação vindos da tela ou da API.
    ///
    /// Por que uma classe para algo tão bobo?
    /// Porque esses números vêm da URL (`?pagina=0&tamanho=999999`), ou seja,
    /// vêm do usuário — e input de usuário nunca é confiável. Sem este ponto
    /// central, um `?tamanho=1000000` viraria um SELECT TOP 1000000 e derrubaria
    /// a aplicação. É proteção contra abuso, não frescura.
    ///
    /// Esta classe NÃO é uma abstração/interface: é lógica pura e determinística,
    /// então é usada diretamente. Criar `IPaginacao` aqui não traria benefício.
    /// </summary>
    public sealed class Paginacao
    {
        public const int TamanhoPadrao = 25;
        public const int TamanhoMaximo = 100;

        /// <summary>
        /// Tamanhos que a TELA pode oferecer ao usuário.
        ///
        /// === POR QUE UMA LISTA FECHADA, SE O CONSTRUTOR JÁ LIMITA A 100? ===
        ///
        /// Porque são duas defesas com propósitos diferentes, e vale distinguir:
        ///
        ///   O construtor protege o SISTEMA. Ele é a última barreira — qualquer
        ///   caminho que chegue até aqui (tela, API, um serviço futuro) tem o
        ///   valor limitado, mesmo que quem chamou não tenha validado nada.
        ///
        ///   Esta lista protege o CONTRATO da tela. `?tamanho=97` não derruba
        ///   nada, mas também não é uma opção que o produto oferece: aceitar
        ///   qualquer número transforma a URL numa superfície maior do que o
        ///   necessário, e superfície que ninguém testa é onde bug mora.
        ///
        /// Valor fora da lista não vira erro — vira o padrão. Recusar com uma
        /// mensagem seria hostil para quem só digitou a URL errado, e um 400
        /// aqui não protege nada que o fallback já não proteja.
        /// </summary>
        public static readonly int[] TamanhosPermitidos = { 10, 25, 50 };

        /// <summary>
        /// Converte o "itens por página" escolhido na tela em um valor confiável.
        /// Null, ausente ou fora da lista devolvem <see cref="TamanhoPadrao"/>.
        /// </summary>
        public static int NormalizarTamanhoEscolhido(int? tamanhoEscolhido)
        {
            if (!tamanhoEscolhido.HasValue) return TamanhoPadrao;

            return Array.IndexOf(TamanhosPermitidos, tamanhoEscolhido.Value) >= 0
                ? tamanhoEscolhido.Value
                : TamanhoPadrao;
        }

        public int Pagina { get; private set; }
        public int Tamanho { get; private set; }

        public Paginacao(int pagina, int tamanho)
        {
            Pagina = pagina < 1 ? 1 : pagina;

            if (tamanho <= 0) tamanho = TamanhoPadrao;
            if (tamanho > TamanhoMaximo) tamanho = TamanhoMaximo;

            Tamanho = tamanho;
        }

        /// <summary>Quantos registros pular — vira o `OFFSET` no SQL Server.</summary>
        public int QuantidadeAPular
        {
            get { return (Pagina - 1) * Tamanho; }
        }
    }
}
