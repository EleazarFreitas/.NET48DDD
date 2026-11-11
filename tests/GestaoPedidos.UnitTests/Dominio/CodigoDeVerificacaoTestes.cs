using System;
using System.Linq;
using System.Text;
using GestaoPedidos.Domain.Seguranca;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Dominio
{
    /// <summary>
    /// ============================================================================
    /// TESTES DO 2FA - as regras de seguranca do codigo de verificacao
    /// ============================================================================
    ///
    /// Estes sao os testes mais importantes do projeto do ponto de vista de
    /// SEGURANCA. Cada um protege uma defesa especifica:
    ///
    ///   expiracao         -> limita a janela de ataque
    ///   limite tentativas -> impede forca bruta (sao so 1.000.000 de codigos)
    ///   uso unico         -> impede reaproveitar um codigo interceptado
    ///   hash              -> um vazamento do banco nao revela os codigos
    ///
    /// Se alguem "simplificar" qualquer uma dessas regras, um teste daqui quebra.
    /// E esse e exatamente o objetivo: proteger uma decisao de seguranca de uma
    /// refatoracao bem-intencionada.
    ///
    /// Repare que o TEMPO e controlado (passamos a data por parametro). E por isso
    /// que testar expiracao aqui leva milissegundos, e nao 5 minutos.
    /// </summary>
    [TestClass]
    public class CodigoDeVerificacaoTestes
    {
        private static readonly byte[] Chave = Encoding.UTF8.GetBytes("chave-secreta-de-teste-com-tamanho-suficiente");
        private static readonly DateTime Agora = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

        private static CodigoDeVerificacao Criar(string codigo = "123456", DateTime? agora = null)
        {
            return CodigoDeVerificacao.Criar(
                "usuario-1",
                PropositoDoCodigo.AutenticacaoEmDoisFatores,
                codigo,
                Chave,
                agora ?? Agora,
                CodigoDeVerificacao.DuracaoPadrao);
        }

        [TestMethod]
        public void O_codigo_em_texto_puro_nunca_e_armazenado()
        {
            var codigo = Criar("987654");

            // A propriedade guarda um HASH, nao o codigo. Se o banco vazar, o
            // atacante nao consegue ler codigo nenhum - e ainda precisaria da
            // chave secreta do servidor, que nao esta no banco.
            Assert.AreNotEqual("987654", codigo.CodigoHash);
            Assert.IsFalse(codigo.CodigoHash.Contains("987654"));
            Assert.IsTrue(codigo.CodigoHash.Length > 20);
        }

        [TestMethod]
        public void Codigo_correto_e_aceito()
        {
            var codigo = Criar("123456");

            Assert.AreEqual(ResultadoDaValidacao.Valido, codigo.Validar("123456", Chave, Agora));
        }

        [TestMethod]
        public void Codigo_incorreto_e_recusado()
        {
            var codigo = Criar("123456");

            Assert.AreEqual(ResultadoDaValidacao.CodigoIncorreto, codigo.Validar("000000", Chave, Agora));
        }

        [TestMethod]
        public void Codigo_expira_apos_cinco_minutos()
        {
            var codigo = Criar("123456");

            // 4 min 59 s: ainda vale.
            Assert.IsTrue(codigo.EstaAtivo(Agora.AddMinutes(4).AddSeconds(59)));

            // 5 min 01 s: expirou.
            Assert.AreEqual(ResultadoDaValidacao.Expirado,
                codigo.Validar("123456", Chave, Agora.AddMinutes(5).AddSeconds(1)));
        }

        [TestMethod]
        public void Codigo_nao_pode_ser_usado_duas_vezes()
        {
            var codigo = Criar("123456");

            Assert.AreEqual(ResultadoDaValidacao.Valido, codigo.Validar("123456", Chave, Agora));

            // Segunda tentativa com o MESMO codigo correto: recusada.
            // Sem isso, um codigo interceptado (e-mail comprometido, historico de
            // navegacao) continuaria valendo enquanto nao expirasse.
            Assert.AreEqual(ResultadoDaValidacao.JaUtilizado, codigo.Validar("123456", Chave, Agora));
        }

        /// <summary>
        /// SEM ESTA REGRA, O 2FA NAO PROTEGE NADA.
        ///
        /// Sao apenas 1.000.000 de codigos possiveis. Um script tentaria todos em
        /// poucos minutos. O limite de 5 tentativas reduz a chance de acerto para
        /// 5 em 1.000.000 - e ainda dentro de uma janela de 5 minutos.
        /// </summary>
        [TestMethod]
        public void Codigo_morre_apos_cinco_tentativas_erradas()
        {
            var codigo = Criar("123456");

            for (var tentativa = 1; tentativa <= CodigoDeVerificacao.LimiteDeTentativas; tentativa++)
            {
                Assert.AreEqual(ResultadoDaValidacao.CodigoIncorreto,
                    codigo.Validar("000000", Chave, Agora),
                    "Tentativa " + tentativa);
            }

            // A partir daqui, NEM MESMO o codigo correto e aceito.
            // Esse detalhe e essencial: se o codigo certo ainda funcionasse, o
            // atacante so precisaria continuar tentando.
            Assert.AreEqual(ResultadoDaValidacao.LimiteDeTentativasExcedido,
                codigo.Validar("123456", Chave, Agora));
        }

        [TestMethod]
        public void Chave_secreta_diferente_invalida_o_codigo()
        {
            var codigo = Criar("123456");

            var outraChave = Encoding.UTF8.GetBytes("outra-chave-completamente-diferente-e-longa");

            // Isto demonstra o papel do "pepper": mesmo conhecendo o codigo, sem a
            // chave do servidor a validacao falha. Por isso um vazamento apenas do
            // BANCO nao e suficiente para burlar o segundo fator.
            Assert.AreEqual(ResultadoDaValidacao.CodigoIncorreto,
                codigo.Validar("123456", outraChave, Agora));
        }

        [TestMethod]
        public void Invalidar_mata_o_codigo_sem_gastar_tentativa()
        {
            var codigo = Criar("123456");

            // Acontece quando o usuario pede um codigo novo: o anterior morre.
            codigo.Invalidar(Agora);

            Assert.AreEqual(ResultadoDaValidacao.JaUtilizado, codigo.Validar("123456", Chave, Agora));
            Assert.IsFalse(codigo.EstaAtivo(Agora));
        }

        [TestMethod]
        public void Codigo_vazio_ou_nulo_e_recusado()
        {
            var codigo = Criar("123456");

            Assert.AreEqual(ResultadoDaValidacao.CodigoIncorreto, codigo.Validar(null, Chave, Agora));
            Assert.AreEqual(ResultadoDaValidacao.CodigoIncorreto, codigo.Validar("", Chave, Agora));
        }
    }

    [TestClass]
    public class GeradorDeCodigoNumericoTestes
    {
        [TestMethod]
        public void Gera_sempre_seis_digitos()
        {
            for (var i = 0; i < 200; i++)
            {
                var codigo = GeradorDeCodigoNumerico.Gerar();

                Assert.AreEqual(6, codigo.Length);
                Assert.IsTrue(codigo.All(char.IsDigit), "Codigo gerado: " + codigo);
            }
        }

        [TestMethod]
        public void Gera_valores_diferentes()
        {
            // Teste simples de sanidade: se o gerador estivesse quebrado (sempre
            // o mesmo valor, ou semeado igual), isto pegaria.
            //
            // Nao e um teste de qualidade criptografica - isso nao se testa com
            // unit test. A garantia vem de USAR RandomNumberGenerator em vez de
            // System.Random. Veja o comentario em GeradorDeCodigoNumerico.
            var codigos = Enumerable.Range(0, 100)
                .Select(_ => GeradorDeCodigoNumerico.Gerar())
                .Distinct()
                .Count();

            Assert.IsTrue(codigos > 90, "Esperado alta variedade, obtido " + codigos + " valores distintos.");
        }
    }
}
