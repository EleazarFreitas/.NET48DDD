using System;
using System.Text;
using GestaoPedidos.Domain.Seguranca;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Dominio
{
    /// <summary>
    /// ============================================================================
    /// TESTES DO LINK ASSINADO E TEMPORARIO
    /// ============================================================================
    ///
    /// Este é um mecanismo de SEGURANCA, e teste de seguranca tem uma diferenca
    /// importante em relacao a teste de funcionalidade:
    ///
    ///   Em uma funcionalidade, o caso feliz é o principal e os erros sao
    ///   variacoes. Em uma protecao, é o contrario: o caso feliz é uma linha, e
    ///   o que realmente precisa de cobertura sao as TENTATIVAS DE BURLAR.
    ///
    /// Por isso ha um teste de "link valido funciona" e sete de ataque. Cada um
    /// corresponde a algo que alguem tentaria de verdade.
    ///
    /// Repare tambem que nao ha banco, arquivo, HTTP nem mock: entram strings,
    /// sai um booleano. É o que torna possivel testar uma protecao de forma
    /// exaustiva e instantanea - é uma boa razao para manter logica de seguranca
    /// em funcoes puras sempre que der.
    /// </summary>
    [TestClass]
    public class AssinaturaDeLinkTemporarioTestes
    {
        private static readonly byte[] Chave = Encoding.UTF8.GetBytes("chave-de-teste-com-32-caracteres");
        private static readonly byte[] OutraChave = Encoding.UTF8.GetBytes("OUTRA-chave-de-teste-32-caracter");

        private static readonly DateTime Agora = new DateTime(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc);

        private const string Pasta = "produtos";
        private const string Arquivo = "abc123.jpg";

        /// <summary>Atalho: gera um link valido por 1 hora a partir de "Agora".</summary>
        private static string AssinarValido(string pasta = Pasta, string arquivo = Arquivo)
        {
            return AssinaturaDeLinkTemporario.Gerar(pasta, arquivo, Agora.AddHours(1), Chave);
        }

        private static string ExpiraEmUmaHora()
        {
            return AssinaturaDeLinkTemporario.ParaUnix(Agora.AddHours(1)).ToString();
        }

        // =====================================================================
        // O CAMINHO FELIZ
        // =====================================================================

        [TestMethod]
        public void Link_gerado_agora_e_aceito_dentro_da_validade()
        {
            var assinatura = AssinarValido();

            Assert.IsTrue(AssinaturaDeLinkTemporario.Conferir(
                Pasta, Arquivo, ExpiraEmUmaHora(), assinatura, Chave, Agora));
        }

        // =====================================================================
        // AS TENTATIVAS DE BURLAR
        // =====================================================================

        /// <summary>
        /// ATAQUE 1 - "peguei um link de imagem valido; vou trocar o nome do
        /// arquivo e ver o que mais tem nessa pasta".
        ///
        /// É a razao de ser do mecanismo. Se este teste falhar, a assinatura
        /// autoriza a PASTA e nao o ARQUIVO - o que equivale a nao ter protecao.
        /// </summary>
        [TestMethod]
        public void Trocar_o_nome_do_arquivo_invalida_a_assinatura()
        {
            var assinatura = AssinarValido();

            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                Pasta, "outro-arquivo.jpg", ExpiraEmUmaHora(), assinatura, Chave, Agora));
        }

        /// <summary>
        /// ATAQUE 2 - trocar a PASTA, mantendo o nome. Um link de "avatares"
        /// nao pode servir para ler de "produtos", e vice-versa.
        /// </summary>
        [TestMethod]
        public void Trocar_a_pasta_invalida_a_assinatura()
        {
            var assinatura = AssinarValido();

            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                "avatares", Arquivo, ExpiraEmUmaHora(), assinatura, Chave, Agora));
        }

        /// <summary>
        /// ATAQUE 3 - "meu link vence hoje; vou editar a data na URL para 2030".
        ///
        /// So funciona se a data NAO fizer parte do que foi assinado. Como ela
        /// faz, mudar "expira" muda a carga util e a assinatura deixa de bater.
        /// </summary>
        [TestMethod]
        public void Estender_a_data_de_expiracao_na_URL_invalida_a_assinatura()
        {
            var assinatura = AssinarValido();

            var dataEsticada = AssinaturaDeLinkTemporario
                .ParaUnix(Agora.AddYears(4)).ToString();

            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                Pasta, Arquivo, dataEsticada, assinatura, Chave, Agora));
        }

        /// <summary>
        /// ATAQUE 4 - o link é autentico, mas venceu. Guardar um link antigo
        /// nao pode dar acesso permanente: a validade é a UNICA coisa que limita
        /// o estrago de um link que vazou, porque assinatura nao é revogavel.
        /// </summary>
        [TestMethod]
        public void Link_autentico_porem_expirado_e_recusado()
        {
            var assinatura = AssinarValido();

            // Duas horas depois: o link valia por uma.
            var depoisDeVencer = Agora.AddHours(2);

            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                Pasta, Arquivo, ExpiraEmUmaHora(), assinatura, Chave, depoisDeVencer));
        }

        /// <summary>
        /// ATAQUE 5 - assinatura inventada. O caso mais ingenuo, e o que prova
        /// que nao ha caminho "se nao entendi o formato, deixa passar".
        /// </summary>
        [TestMethod]
        public void Assinatura_inventada_e_recusada()
        {
            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                Pasta, Arquivo, ExpiraEmUmaHora(), "assinatura-falsa", Chave, Agora));
        }

        /// <summary>
        /// ATAQUE 6 - simplesmente OMITIR os parametros, na esperanca de que
        /// "nulo" seja tratado como "nao precisa conferir".
        ///
        /// Esse tipo de falha é real e recorrente: a famosa vulnerabilidade de
        /// JWT com "alg: none" é exatamente isso - um verificador que aceita a
        /// ausencia de prova como prova.
        /// </summary>
        [TestMethod]
        public void Parametros_ausentes_ou_vazios_sao_recusados()
        {
            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                Pasta, Arquivo, null, null, Chave, Agora));

            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                Pasta, Arquivo, "", "", Chave, Agora));

            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                Pasta, Arquivo, "nao-e-um-numero", AssinarValido(), Chave, Agora));
        }

        /// <summary>
        /// ATAQUE 7 - quem tem OUTRA chave (por exemplo, alguem que capturou a
        /// chave de JWT mas nao a de links) nao consegue forjar nada aqui.
        ///
        /// É este teste que justifica, na pratica, a decisao de manter tres
        /// chaves separadas no Web.config em vez de uma so.
        /// </summary>
        [TestMethod]
        public void Assinatura_feita_com_outra_chave_e_recusada()
        {
            var assinaturaDeOutroSistema = AssinaturaDeLinkTemporario.Gerar(
                Pasta, Arquivo, Agora.AddHours(1), OutraChave);

            Assert.IsFalse(AssinaturaDeLinkTemporario.Conferir(
                Pasta, Arquivo, ExpiraEmUmaHora(), assinaturaDeOutroSistema, Chave, Agora));
        }

        // =====================================================================
        // DETALHES DE IMPLEMENTACAO QUE PRECISAM SER TRAVADOS
        // =====================================================================

        /// <summary>
        /// AMBIGUIDADE DE CONCATENACAO.
        ///
        /// Sem separador entre pasta e nome, estes dois casos produziriam a
        /// mesma carga util ("produtosa.jpg") e, portanto, assinaturas iguais -
        /// o que permitiria usar um link de uma pasta em outra.
        ///
        /// É um erro sutil, facil de introduzir numa "simplificacao" futura, e
        /// invisivel em qualquer outro teste. Por isso ele tem um teste so dele.
        /// </summary>
        [TestMethod]
        public void Pasta_e_nome_nao_podem_se_confundir_por_concatenacao()
        {
            var primeira = AssinaturaDeLinkTemporario.Gerar("produtos", "a.jpg", Agora.AddHours(1), Chave);
            var segunda = AssinaturaDeLinkTemporario.Gerar("produto", "sa.jpg", Agora.AddHours(1), Chave);

            Assert.AreNotEqual(primeira, segunda);
        }

        /// <summary>
        /// A assinatura vai dentro de uma URL. Base64 comum usa "+", "/" e "=",
        /// que precisam de escape e costumam ser corrompidos por quem copia e
        /// cola o link de um e-mail. Usamos a variante base64url - a mesma do
        /// JWT.
        /// </summary>
        [TestMethod]
        public void Assinatura_usa_alfabeto_seguro_para_URL()
        {
            var assinatura = AssinarValido();

            Assert.IsFalse(assinatura.Contains("+"), "Base64url nao usa '+'.");
            Assert.IsFalse(assinatura.Contains("/"), "Base64url nao usa '/'.");
            Assert.IsFalse(assinatura.Contains("="), "O padding '=' e removido.");
        }

        /// <summary>
        /// A mesma entrada sempre produz a mesma assinatura.
        ///
        /// Parece trivial, mas é o que permite ao servidor NAO GUARDAR NADA: ele
        /// recalcula a resposta em vez de consultar uma tabela de links
        /// emitidos. Se alguem introduzir um valor aleatorio (um "sal" por
        /// chamada, por exemplo), nada mais valida - e o sintoma seria "os links
        /// funcionam as vezes", que é horrivel de diagnosticar.
        /// </summary>
        [TestMethod]
        public void Assinatura_e_deterministica()
        {
            Assert.AreEqual(AssinarValido(), AssinarValido());
        }
    }
}
