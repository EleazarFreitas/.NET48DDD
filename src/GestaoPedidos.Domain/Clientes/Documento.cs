using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Clientes
{
    public enum TipoDeDocumento
    {
        Cpf = 1,
        Cnpj = 2
    }

    /// <summary>
    /// Value Object de CPF/CNPJ, com validação real dos dígitos verificadores.
    ///
    /// Este é o melhor exemplo do sistema de "por que Value Object vale a pena":
    /// o algoritmo de validação existe UMA vez, aqui. Sem ele, esse cálculo
    /// acabaria copiado no Controller, de novo no JavaScript, de novo numa
    /// classe `Utils` — e as três cópias divergiriam com o tempo.
    ///
    /// Decisão: guardamos apenas os dígitos (sem pontos e traços).
    /// Formatação é problema de APRESENTAÇÃO, não do domínio. Quem quiser exibir
    /// "123.456.789-09" chama <see cref="Formatado"/> na View.
    /// Guardar formatado quebraria a busca ("o usuário digitou com ou sem ponto?").
    /// </summary>
    public sealed class Documento : ObjetoDeValor
    {
        public string Numero { get; private set; }
        public TipoDeDocumento Tipo { get; private set; }

        // Exigido pelo EF6 (ComplexType). Veja o comentario em Email.cs.
        private Documento() { }

        private Documento(string numero, TipoDeDocumento tipo)
        {
            Numero = numero;
            Tipo = tipo;
        }

        public static Documento De(string valor)
        {
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(valor), "CPF/CNPJ é obrigatório.");

            var digitos = new string(valor.Where(char.IsDigit).ToArray());

            if (digitos.Length == 11)
            {
                ExcecaoDeDominio.Se(!CpfEhValido(digitos), "CPF informado é inválido.");
                return new Documento(digitos, TipoDeDocumento.Cpf);
            }

            if (digitos.Length == 14)
            {
                ExcecaoDeDominio.Se(!CnpjEhValido(digitos), "CNPJ informado é inválido.");
                return new Documento(digitos, TipoDeDocumento.Cnpj);
            }

            throw new ExcecaoDeDominio("Documento deve ter 11 dígitos (CPF) ou 14 dígitos (CNPJ).");
        }

        /// <summary>Versão com máscara, para exibição na tela.</summary>
        public string Formatado
        {
            get
            {
                if (Tipo == TipoDeDocumento.Cpf)
                    return string.Format("{0}.{1}.{2}-{3}",
                        Numero.Substring(0, 3), Numero.Substring(3, 3),
                        Numero.Substring(6, 3), Numero.Substring(9, 2));

                return string.Format("{0}.{1}.{2}/{3}-{4}",
                    Numero.Substring(0, 2), Numero.Substring(2, 3), Numero.Substring(5, 3),
                    Numero.Substring(8, 4), Numero.Substring(12, 2));
            }
        }

        private static bool CpfEhValido(string cpf)
        {
            // "111.111.111-11" passa na conta dos dígitos verificadores,
            // mas não é um CPF real. Por isso o bloqueio explícito.
            if (cpf.Distinct().Count() == 1) return false;

            var multiplicadores1 = new[] { 10, 9, 8, 7, 6, 5, 4, 3, 2 };
            var multiplicadores2 = new[] { 11, 10, 9, 8, 7, 6, 5, 4, 3, 2 };

            var primeiro = CalcularDigito(cpf.Substring(0, 9), multiplicadores1);
            var segundo = CalcularDigito(cpf.Substring(0, 9) + primeiro, multiplicadores2);

            return cpf.EndsWith(string.Concat(primeiro, segundo));
        }

        private static bool CnpjEhValido(string cnpj)
        {
            if (cnpj.Distinct().Count() == 1) return false;

            var multiplicadores1 = new[] { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
            var multiplicadores2 = new[] { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };

            var primeiro = CalcularDigito(cnpj.Substring(0, 12), multiplicadores1);
            var segundo = CalcularDigito(cnpj.Substring(0, 12) + primeiro, multiplicadores2);

            return cnpj.EndsWith(string.Concat(primeiro, segundo));
        }

        private static int CalcularDigito(string baseNumerica, int[] multiplicadores)
        {
            var soma = 0;
            for (var i = 0; i < baseNumerica.Length; i++)
                soma += (baseNumerica[i] - '0') * multiplicadores[i];

            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }

        protected override IEnumerable<object> ObterComponentesDeIgualdade()
        {
            yield return Numero;
            yield return Tipo;
        }

        public override string ToString() { return Formatado; }
    }
}
