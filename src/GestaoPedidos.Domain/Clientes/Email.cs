using System.Collections.Generic;
using System.Text.RegularExpressions;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Clientes
{
    /// <summary>
    /// Value Object de e-mail.
    ///
    /// Benefício concreto: se um método recebe `Email`, ele JÁ SABE que o valor é
    /// válido — a validação aconteceu na construção e não tem como escapar.
    /// Com `string email`, todo método que recebe precisa desconfiar e revalidar
    /// (e mais cedo ou mais tarde alguém esquece).
    ///
    /// Sobre a regex: ela é deliberadamente simples. Validar e-mail "100% conforme
    /// a RFC 5322" por regex é um problema clássico que gera regexes gigantes,
    /// lentas e ainda assim erradas. A única prova real de que um e-mail existe é
    /// enviar uma mensagem de confirmação — que é exatamente o que fazemos no
    /// cadastro (veja Web/Controllers/ContaController.cs).
    /// </summary>
    public sealed class Email : ObjetoDeValor
    {
        private static readonly Regex Formato = new Regex(
            @"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public const int TamanhoMaximo = 160;

        public string Valor { get; private set; }

        // Construtor sem parametros exigido pelo EF6 para materializar o Value
        // Object ao ler do banco (ele é mapeado como ComplexType). Fica privado
        // para que o resto do sistema continue obrigado a usar Email.De(...).
        private Email() { }

        private Email(string valor)
        {
            Valor = valor;
        }

        public static Email De(string valor)
        {
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(valor), "E-mail é obrigatório.");

            // Normalizar na entrada evita duplicidade boba do tipo
            // "Joao@Empresa.com" e "joao@empresa.com" virarem dois clientes.
            var normalizado = valor.Trim().ToLowerInvariant();

            ExcecaoDeDominio.Se(normalizado.Length > TamanhoMaximo,
                string.Format("E-mail não pode ter mais de {0} caracteres.", TamanhoMaximo));

            ExcecaoDeDominio.Se(!Formato.IsMatch(normalizado),
                string.Format("E-mail '{0}' não está em um formato válido.", valor));

            return new Email(normalizado);
        }

        protected override IEnumerable<object> ObterComponentesDeIgualdade()
        {
            yield return Valor;
        }

        public override string ToString() { return Valor; }
    }
}
