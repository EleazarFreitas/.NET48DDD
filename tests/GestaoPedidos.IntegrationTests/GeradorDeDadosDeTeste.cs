using System;
using System.Linq;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// Gera dados VALIDOS e UNICOS para os testes de integracao.
    ///
    /// === POR QUE ISTO É NECESSARIO? ===
    /// Duas restricoes se somam nos testes com banco real:
    ///
    ///   1. O dominio recusa CPF/CNPJ invalido (o Value Object Documento valida
    ///      os digitos verificadores). Nao da para usar "11111111111".
    ///
    ///   2. Existem INDICES UNIQUE em Clientes.Documento e Clientes.Email. Usar
    ///      um valor fixo colide com a CARGA INICIAL (que ja cadastra clientes de
    ///      exemplo) e tambem com outros testes.
    ///
    /// A colisao com o seed é uma armadilha real: o teste passa na maquina de
    /// quem escreveu, e falha na primeira vez que roda em um banco que ja tem os
    /// dados de exemplo. Gerando valores unicos, o teste fica independente do que
    /// ja existe no banco.
    ///
    /// Repare que isto é uma classe de APOIO AOS TESTES - ela nao existe no
    /// codigo de producao e nao deve ser usada por ele.
    /// </summary>
    public static class GeradorDeDadosDeTeste
    {
        private static readonly Random Aleatorio = new Random();
        private static readonly object Trava = new object();

        /// <summary>E-mail unico, para nao violar o indice UNIQUE de Clientes.Email.</summary>
        public static string Email(string prefixo = "teste")
        {
            return string.Format("{0}-{1}@exemplo.test",
                prefixo, Guid.NewGuid().ToString("N").Substring(0, 12));
        }

        public static string Sku()
        {
            return "SKU-" + Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();
        }

        public static string NomeDeCategoria()
        {
            return "Categoria " + Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        /// <summary>
        /// CPF aleatorio com digitos verificadores CORRETOS.
        ///
        /// Precisa ser valido de verdade porque o Value Object Documento recusa
        /// qualquer numero que nao feche a conta - nao adianta gerar 11 digitos
        /// quaisquer.
        /// </summary>
        public static string Cpf()
        {
            // lock: o MSTest pode executar classes de teste em paralelo, e
            // System.Random nao é thread-safe. Sem isto, duas threads chamando ao
            // mesmo tempo podem receber sequencias identicas - o que geraria
            // exatamente a colisao de chave que estamos tentando evitar.
            lock (Trava)
            {
                var digitos = new int[11];

                for (var i = 0; i < 9; i++) digitos[i] = Aleatorio.Next(0, 10);

                // O dominio tambem recusa "todos os digitos iguais".
                if (digitos.Take(9).Distinct().Count() == 1)
                    digitos[0] = (digitos[0] + 1) % 10;

                digitos[9] = CalcularDigito(digitos, 9, 10);
                digitos[10] = CalcularDigito(digitos, 10, 11);

                return string.Join("", digitos);
            }
        }

        private static int CalcularDigito(int[] digitos, int quantidade, int pesoInicial)
        {
            var soma = 0;
            for (var i = 0; i < quantidade; i++)
                soma += digitos[i] * (pesoInicial - i);

            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }
    }
}
