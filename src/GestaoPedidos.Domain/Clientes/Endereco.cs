using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Clientes
{
    /// <summary>
    /// Value Object de endereco.
    ///
    /// Por que VO e nao Entidade?
    /// Porque nao faz sentido perguntar "qual é o Id deste endereco?". Um endereco
    /// nao tem vida propria: ele pertence ao cliente (ou ao pedido). Se o cliente
    /// muda de endereco, nos SUBSTITUIMOS o objeto inteiro - nao editamos campo a
    /// campo. Isso tambem facilita o historico: o pedido guarda uma COPIA do
    /// endereco de entrega, entao mudar o cadastro do cliente amanha nao reescreve
    /// para onde um pedido antigo foi enviado. (Veja Pedidos/Pedido.cs.)
    ///
    /// No banco isso vira colunas na propria tabela do dono, atraves de
    /// ComplexType do EF6 - nao vira tabela nova. Por padrao o EF6 as chamaria
    /// Endereco_Logradouro, Endereco_Cidade...; o mapeamento renomeia para
    /// Logradouro, NumeroDoEndereco, Cidade etc. Veja
    /// Infrastructure/Dados/Mapeamentos/ClienteMap.cs.
    /// </summary>
    public sealed class Endereco : ObjetoDeValor
    {
        public string Logradouro { get; private set; }
        public string Numero { get; private set; }
        public string Complemento { get; private set; }
        public string Bairro { get; private set; }
        public string Cidade { get; private set; }
        public string Uf { get; private set; }
        public string Cep { get; private set; }

        // O EF6 precisa de um construtor sem parametros para materializar o objeto
        // ao ler do banco. Ele é private para que o resto do sistema continue
        // obrigado a passar pelo Criar() e suas validacoes.
        private Endereco() { }

        private Endereco(string logradouro, string numero, string complemento,
                         string bairro, string cidade, string uf, string cep)
        {
            Logradouro = logradouro;
            Numero = numero;
            Complemento = complemento;
            Bairro = bairro;
            Cidade = cidade;
            Uf = uf;
            Cep = cep;
        }

        public static Endereco Criar(string logradouro, string numero, string complemento,
                                     string bairro, string cidade, string uf, string cep)
        {
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(logradouro), "Logradouro e obrigatorio.");
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(numero), "Numero do endereco e obrigatorio.");
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(bairro), "Bairro e obrigatorio.");
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(cidade), "Cidade e obrigatoria.");

            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(uf) || uf.Trim().Length != 2,
                "UF deve ter exatamente 2 letras.");

            var cepDigitos = string.IsNullOrWhiteSpace(cep)
                ? string.Empty
                : new string(cep.Where(char.IsDigit).ToArray());

            ExcecaoDeDominio.Se(cepDigitos.Length != 8, "CEP deve ter 8 digitos.");

            return new Endereco(
                logradouro.Trim(),
                numero.Trim(),
                string.IsNullOrWhiteSpace(complemento) ? null : complemento.Trim(),
                bairro.Trim(),
                cidade.Trim(),
                uf.Trim().ToUpperInvariant(),
                cepDigitos);
        }

        public string CepFormatado
        {
            get { return Cep.Substring(0, 5) + "-" + Cep.Substring(5, 3); }
        }

        public string EmLinhaUnica
        {
            get
            {
                var complemento = string.IsNullOrWhiteSpace(Complemento) ? "" : " - " + Complemento;
                return string.Format("{0}, {1}{2} - {3}, {4}/{5} - CEP {6}",
                    Logradouro, Numero, complemento, Bairro, Cidade, Uf, CepFormatado);
            }
        }

        protected override IEnumerable<object> ObterComponentesDeIgualdade()
        {
            yield return Logradouro;
            yield return Numero;
            yield return Complemento;
            yield return Bairro;
            yield return Cidade;
            yield return Uf;
            yield return Cep;
        }
    }
}
