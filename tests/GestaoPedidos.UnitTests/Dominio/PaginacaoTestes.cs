using System.Linq;
using GestaoPedidos.Domain.Comum;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Dominio
{
    /// <summary>
    /// Paginacao e a classe que transforma numeros VINDOS DA URL em numeros
    /// confiaveis. Ou seja: ela existe para tratar entrada hostil, e e por isso
    /// que uma classe de 20 linhas merece testes.
    ///
    /// A tela de listagem deixa o usuario escolher quantos itens ver por pagina
    /// (10, 25 ou 50). O risco de abrir esse parametro e obvio - "?tamanho=999999"
    /// vira um SELECT de um milhao de linhas - e a defesa tem duas camadas, que
    /// estes testes cobrem separadamente:
    ///
    ///   NormalizarTamanhoEscolhido -> protege o CONTRATO da tela (lista fechada)
    ///   o construtor               -> protege o SISTEMA (limite absoluto)
    ///
    /// A segunda existe porque um dia alguem cria um caminho novo e esquece da
    /// primeira. Testar as duas e testar que a redundancia continua redundante.
    /// </summary>
    [TestClass]
    public class PaginacaoTestes
    {
        // =====================================================================
        // A LISTA FECHADA DE TAMANHOS
        // =====================================================================

        [TestMethod]
        public void Tamanho_escolhido_pela_tela_e_aceito()
        {
            foreach (var permitido in Paginacao.TamanhosPermitidos)
                Assert.AreEqual(permitido, Paginacao.NormalizarTamanhoEscolhido(permitido));
        }

        /// <summary>
        /// ESTE E O TESTE QUE IMPORTA.
        ///
        /// Valor absurdo na URL nao vira erro nem consulta gigante: vira o
        /// padrao. Recusar com 400 seria hostil com quem so digitou a URL
        /// errado, e nao protegeria nada que o fallback ja nao proteja.
        /// </summary>
        [TestMethod]
        public void Tamanho_fora_da_lista_vira_o_padrao()
        {
            Assert.AreEqual(Paginacao.TamanhoPadrao, Paginacao.NormalizarTamanhoEscolhido(999999));
            Assert.AreEqual(Paginacao.TamanhoPadrao, Paginacao.NormalizarTamanhoEscolhido(7));
            Assert.AreEqual(Paginacao.TamanhoPadrao, Paginacao.NormalizarTamanhoEscolhido(0));
            Assert.AreEqual(Paginacao.TamanhoPadrao, Paginacao.NormalizarTamanhoEscolhido(-10));
        }

        /// <summary>
        /// Parametro AUSENTE (o primeiro acesso, sem query string) tambem cai no
        /// padrao. E o caso mais comum de todos, e o que quebraria com um
        /// InvalidOperationException se alguem trocasse o int? por int.
        /// </summary>
        [TestMethod]
        public void Tamanho_nao_informado_vira_o_padrao()
        {
            Assert.AreEqual(Paginacao.TamanhoPadrao, Paginacao.NormalizarTamanhoEscolhido(null));
        }

        /// <summary>
        /// O padrao PRECISA estar na lista de opcoes oferecidas.
        ///
        /// Se nao estivesse, a tela mostraria "10 | 25 | 50" com NENHUM deles
        /// destacado no primeiro acesso, e clicar em 25 pareceria nao fazer
        /// nada. E um bug de coerencia que passa despercebido em revisao de
        /// codigo e salta aos olhos na tela - o tipo de coisa que um teste
        /// barato trava de vez.
        /// </summary>
        [TestMethod]
        public void O_tamanho_padrao_e_uma_das_opcoes_oferecidas()
        {
            CollectionAssert.Contains(Paginacao.TamanhosPermitidos.ToList(), Paginacao.TamanhoPadrao);
        }

        /// <summary>
        /// Nenhuma opcao da tela pode passar do limite absoluto. Se alguem
        /// acrescentar 500 a lista, este teste falha - e essa e a conversa que
        /// precisa acontecer antes, nao depois.
        /// </summary>
        [TestMethod]
        public void Nenhuma_opcao_oferecida_ultrapassa_o_limite_absoluto()
        {
            foreach (var permitido in Paginacao.TamanhosPermitidos)
                Assert.IsTrue(permitido <= Paginacao.TamanhoMaximo,
                    string.Format("A opcao {0} passa do TamanhoMaximo ({1}).",
                                  permitido, Paginacao.TamanhoMaximo));
        }

        // =====================================================================
        // A DEFESA DE BAIXO: O CONSTRUTOR
        // =====================================================================

        /// <summary>
        /// Mesmo que alguem chame o construtor direto, sem passar pela lista
        /// fechada, o sistema continua protegido. Esta e a defesa que vale para
        /// TODO caminho - inclusive os que ainda nao existem.
        /// </summary>
        [TestMethod]
        public void O_construtor_limita_qualquer_tamanho_absurdo()
        {
            Assert.AreEqual(Paginacao.TamanhoMaximo, new Paginacao(1, 999999).Tamanho);
        }

        [TestMethod]
        public void O_construtor_corrige_pagina_e_tamanho_invalidos()
        {
            Assert.AreEqual(1, new Paginacao(0, 10).Pagina);
            Assert.AreEqual(1, new Paginacao(-5, 10).Pagina);
            Assert.AreEqual(Paginacao.TamanhoPadrao, new Paginacao(1, 0).Tamanho);
        }

        [TestMethod]
        public void Quantidade_a_pular_vira_o_OFFSET_da_consulta()
        {
            Assert.AreEqual(0, new Paginacao(1, 25).QuantidadeAPular);
            Assert.AreEqual(25, new Paginacao(2, 25).QuantidadeAPular);
            Assert.AreEqual(50, new Paginacao(3, 25).QuantidadeAPular);
        }
    }
}
