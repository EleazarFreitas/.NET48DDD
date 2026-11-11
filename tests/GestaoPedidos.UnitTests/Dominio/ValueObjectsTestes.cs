using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Dominio
{
    /// <summary>
    /// Testes dos Value Objects.
    ///
    /// Sao os testes de melhor custo-beneficio do projeto: a validacao de CPF e a
    /// aritmetica de dinheiro sao usadas em TODO o sistema, entao um erro aqui
    /// se espalha por tudo - e um teste aqui protege tudo.
    /// </summary>
    [TestClass]
    public class DocumentoTestes
    {
        [TestMethod]
        public void Aceita_cpf_valido_com_ou_sem_mascara()
        {
            var comMascara = Documento.De("529.982.247-25");
            var semMascara = Documento.De("52998224725");

            // Value Objects sao comparados pelo CONTEUDO, entao os dois sao iguais.
            // Isso tambem prova que guardamos apenas os digitos: a mascara e
            // problema de apresentacao, nao de dominio.
            Assert.AreEqual(comMascara, semMascara);
            Assert.AreEqual("52998224725", comMascara.Numero);
            Assert.AreEqual(TipoDeDocumento.Cpf, comMascara.Tipo);
        }

        [TestMethod]
        public void Aceita_cnpj_valido()
        {
            var documento = Documento.De("11.444.777/0001-61");

            Assert.AreEqual(TipoDeDocumento.Cnpj, documento.Tipo);
            Assert.AreEqual("11444777000161", documento.Numero);
        }

        [TestMethod]
        public void Recusa_cpf_com_digito_verificador_errado()
        {
            // Tem 11 digitos, mas o verificador nao fecha.
            Assert.ThrowsException<ExcecaoDeDominio>(() => Documento.De("52998224726"));
        }

        [TestMethod]
        public void Recusa_cpf_com_todos_os_digitos_iguais()
        {
            // "111.111.111-11" PASSA no calculo dos digitos verificadores, mas
            // nao e um CPF real. Se este teste falhar, alguem removeu a
            // verificacao de digitos repetidos - e o sistema passaria a aceitar
            // documentos obviamente falsos.
            Assert.ThrowsException<ExcecaoDeDominio>(() => Documento.De("11111111111"));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Documento.De("00000000000"));
        }

        [TestMethod]
        public void Recusa_documento_com_quantidade_de_digitos_invalida()
        {
            Assert.ThrowsException<ExcecaoDeDominio>(() => Documento.De("123"));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Documento.De("123456789012"));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Documento.De(""));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Documento.De(null));
        }

        [TestMethod]
        public void Formata_para_exibicao()
        {
            Assert.AreEqual("529.982.247-25", Documento.De("52998224725").Formatado);
            Assert.AreEqual("11.444.777/0001-61", Documento.De("11444777000161").Formatado);
        }
    }

    [TestClass]
    public class EmailTestes
    {
        [TestMethod]
        public void Normaliza_para_minusculo_e_remove_espacos()
        {
            var email = Email.De("  Joao.Silva@Empresa.COM  ");

            // A normalizacao evita duplicidade boba: "Joao@x.com" e "joao@x.com"
            // criariam dois clientes para a mesma pessoa.
            Assert.AreEqual("joao.silva@empresa.com", email.Valor);
        }

        [TestMethod]
        public void Emails_com_caixa_diferente_sao_iguais()
        {
            Assert.AreEqual(Email.De("A@B.com"), Email.De("a@b.com"));
        }

        [TestMethod]
        public void Recusa_formato_invalido()
        {
            Assert.ThrowsException<ExcecaoDeDominio>(() => Email.De("semarroba.com"));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Email.De("@semnome.com"));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Email.De("sem@dominio"));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Email.De("com espaco@dominio.com"));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Email.De(""));
        }
    }

    [TestClass]
    public class DinheiroTestes
    {
        [TestMethod]
        public void Recusa_valor_negativo()
        {
            Assert.ThrowsException<ExcecaoDeDominio>(() => Dinheiro.De(-0.01m));
        }

        [TestMethod]
        public void Arredonda_para_duas_casas_afastando_do_zero()
        {
            // 2,345 -> 2,35 (e nao 2,34).
            //
            // O padrao do .NET e "banker's rounding", que arredondaria para 2,34
            // e surpreenderia o usuario. Este teste existe para garantir que
            // ninguem troque MidpointRounding.AwayFromZero por descuido - o tipo
            // de mudanca que passa despercebida e gera divergencia de centavos.
            Assert.AreEqual(2.35m, Dinheiro.De(2.345m).Valor);
            Assert.AreEqual(2.36m, Dinheiro.De(2.355m).Valor);
        }

        [TestMethod]
        public void Operacoes_aritmeticas_basicas()
        {
            var dez = Dinheiro.De(10m);
            var tres = Dinheiro.De(3m);

            Assert.AreEqual(13m, dez.Somar(tres).Valor);
            Assert.AreEqual(7m, dez.Subtrair(tres).Valor);
            Assert.AreEqual(30m, dez.Multiplicar(3).Valor);
        }

        [TestMethod]
        public void Subtracao_que_resultaria_em_negativo_e_recusada()
        {
            // Proposital: um desconto maior que o total e erro de regra, e nao um
            // total negativo que deveria seguir viagem silenciosamente.
            Assert.ThrowsException<ExcecaoDeDominio>(
                () => Dinheiro.De(10m).Subtrair(Dinheiro.De(20m)));
        }

        [TestMethod]
        public void Percentual_precisa_estar_entre_zero_e_cem()
        {
            Assert.AreEqual(10m, Dinheiro.De(100m).AplicarPercentual(10m).Valor);

            Assert.ThrowsException<ExcecaoDeDominio>(() => Dinheiro.De(100m).AplicarPercentual(-1m));
            Assert.ThrowsException<ExcecaoDeDominio>(() => Dinheiro.De(100m).AplicarPercentual(101m));
        }

        [TestMethod]
        public void Valores_iguais_sao_considerados_iguais()
        {
            Assert.AreEqual(Dinheiro.De(10.00m), Dinheiro.De(10m));
            Assert.IsTrue(Dinheiro.De(10m) == Dinheiro.De(10m));
            Assert.IsTrue(Dinheiro.De(10m) != Dinheiro.De(11m));
        }
    }

    [TestClass]
    public class EnderecoTestes
    {
        [TestMethod]
        public void Normaliza_uf_e_cep()
        {
            var endereco = Endereco.Criar("Rua A", "10", null, "Centro", "Sao Paulo", "sp", "01010-000");

            Assert.AreEqual("SP", endereco.Uf);
            Assert.AreEqual("01010000", endereco.Cep);      // guardado sem mascara
            Assert.AreEqual("01010-000", endereco.CepFormatado);  // formatado so na exibicao
        }

        [TestMethod]
        public void Recusa_cep_incompleto_e_uf_invalida()
        {
            Assert.ThrowsException<ExcecaoDeDominio>(
                () => Endereco.Criar("Rua A", "10", null, "Centro", "Sao Paulo", "SP", "123"));

            Assert.ThrowsException<ExcecaoDeDominio>(
                () => Endereco.Criar("Rua A", "10", null, "Centro", "Sao Paulo", "SAO", "01010000"));
        }

        [TestMethod]
        public void Campos_obrigatorios_sao_exigidos()
        {
            Assert.ThrowsException<ExcecaoDeDominio>(
                () => Endereco.Criar("", "10", null, "Centro", "Sao Paulo", "SP", "01010000"));

            Assert.ThrowsException<ExcecaoDeDominio>(
                () => Endereco.Criar("Rua A", "", null, "Centro", "Sao Paulo", "SP", "01010000"));
        }
    }
}
