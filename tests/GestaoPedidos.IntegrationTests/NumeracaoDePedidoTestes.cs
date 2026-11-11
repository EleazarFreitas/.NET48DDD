using System;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Dados.Repositorios;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// ============================================================================
    /// NUMERACAO DE PEDIDO - o teste que SO existe contra o banco
    /// ============================================================================
    ///
    /// A numeracao (PED-2026-000001) e gerada por um SELECT com os hints
    /// UPDLOCK e HOLDLOCK, dentro de uma transacao. Veja o comentario longo em
    /// PedidoRepositorio.GerarProximoNumero antes de ler estes testes.
    ///
    /// >>> POR QUE ISTO NAO PODE SER TESTADO COM DUBLE? <<<
    ///
    /// Porque nao ha nada em C# para testar. O bloqueio de faixa e um
    /// comportamento DO SQL SERVER: ele nao existe em um List&lt;Pedido&gt; em
    /// memoria, e um duble que "simulasse" o bloqueio estaria testando a minha
    /// imitacao do SQL Server, e nao o SQL Server.
    ///
    /// E o exemplo mais claro do projeto sobre o limite do teste de unidade: o
    /// duble prova que a sequencia avanca; so o banco prova que ela nao se
    /// repete quando duas requisicoes chegam juntas.
    ///
    /// === O QUE ESTES TESTES NAO COBREM, E POR QUE ===
    ///
    /// Nao ha aqui um teste que dispare duas criacoes SIMULTANEAS e verifique
    /// que nenhuma colide. Seria o teste mais direto do bloqueio - e ele nao
    /// cabe nesta suite:
    ///
    ///   A classe base envolve cada teste em um TransactionScope que faz
    ///   rollback no fim (e o que mantem os testes isolados). Duas conexoes
    ///   concorrentes dentro desse escopo travariam uma na outra para sempre: a
    ///   segunda esperaria um bloqueio que so e liberado no commit da primeira,
    ///   e esse commit nunca acontece. O teste nao falharia - ele PENDURARIA a
    ///   suite ate o timeout.
    ///
    /// Escrever esse teste exigiria abandonar o isolamento por transacao e
    /// limpar os dados na mao, trocando uma suite deterministica por uma
    /// possivelmente instavel. A escolha foi cobrir aqui o que da para cobrir
    /// com seguranca - formato, sequencia, reinicio anual e a recusa do indice
    /// unico - e deixar a concorrencia registrada como verificada por inspecao
    /// do SQL gerado.
    ///
    /// Isso esta escrito em vez de silenciado de proposito: nao afirmamos
    /// cobertura que nao existe. Ver docs/docs.md, secao 23.
    /// </summary>
    [TestClass]
    public class NumeracaoDePedidoTestes : TesteDeIntegracaoBase
    {
        private PedidoRepositorio _repositorio;
        private UnidadeDeTrabalho _unidadeDeTrabalho;

        [TestInitialize]
        public void PrepararRepositorio()
        {
            _repositorio = new PedidoRepositorio(Contexto);
            _unidadeDeTrabalho = new UnidadeDeTrabalho(Contexto);
        }

        /// <summary>
        /// O numero segue o formato acordado e avanca de um em um.
        ///
        /// O teste NAO fixa o valor inicial ("tem que ser 000001") de proposito:
        /// o banco de testes ja tem pedidos da carga inicial, e um teste que
        /// depende do estado previo do banco falha na segunda execucao. O que
        /// importa e a RELACAO entre um numero e o proximo.
        /// </summary>
        [TestMethod]
        public void Numero_segue_o_formato_e_avanca_de_um_em_um()
        {
            var ano = DateTime.UtcNow.Year;
            var prefixo = string.Format("PED-{0}-", ano);

            var primeiro = _repositorio.GerarProximoNumero(ano);

            StringAssert.StartsWith(primeiro, prefixo);
            Assert.AreEqual(prefixo.Length + 6, primeiro.Length,
                "O sequencial tem 6 digitos com zeros a esquerda.");

            // Grava o pedido com o numero gerado; o proximo tem que ser o seguinte.
            GravarPedidoCom(primeiro);

            var segundo = _repositorio.GerarProximoNumero(ano);

            Assert.AreEqual(SequencialDe(primeiro) + 1, SequencialDe(segundo));
        }

        /// <summary>
        /// A numeracao e POR ANO: virar o ano recomeca a contagem.
        ///
        /// Usamos um ano no futuro para o teste nao depender de quantos pedidos
        /// existem no ano corrente.
        /// </summary>
        [TestMethod]
        public void Numeracao_recomeca_a_cada_ano()
        {
            var anoFuturo = DateTime.UtcNow.Year + 50;

            var numero = _repositorio.GerarProximoNumero(anoFuturo);

            Assert.AreEqual(string.Format("PED-{0}-000001", anoFuturo), numero);
        }

        /// <summary>
        /// O INDICE UNICO E A ULTIMA BARREIRA.
        ///
        /// Mesmo que alguem chame GerarProximoNumero fora de uma transacao - e
        /// portanto sem a protecao do HOLDLOCK -, o banco recusa o numero
        /// repetido. Trava de aplicacao da a boa experiencia; constraint no
        /// banco da a garantia. Tenha as duas.
        ///
        /// Este teste falha se alguem remover o indice de PedidoMap.cs achando
        /// que "o codigo ja garante isso".
        /// </summary>
        [TestMethod]
        public void Banco_recusa_dois_pedidos_com_o_mesmo_numero()
        {
            var numero = _repositorio.GerarProximoNumero(DateTime.UtcNow.Year);

            GravarPedidoCom(numero);

            using (var outroContexto = NovoContexto())
            {
                var cliente = PrimeiroClienteDe(outroContexto);

                outroContexto.Set<Pedido>().Add(
                    Pedido.Criar(numero, cliente, cliente.Endereco, DateTime.UtcNow));

                try
                {
                    outroContexto.SaveChanges();
                    Assert.Fail("O indice UNIQUE de Pedidos.Numero deveria ter recusado o duplicado.");
                }
                catch (DbUpdateException)
                {
                    // Esperado: a violacao de constraint chega ao EF6 embrulhada
                    // em DbUpdateException. E o unico caso do projeto em que
                    // esperamos um erro TECNICO no teste - porque o que esta
                    // sendo verificado e uma garantia do banco, nao uma regra de
                    // negocio.
                }
            }
        }

        // =====================================================================
        // AUXILIARES
        // =====================================================================

        private void GravarPedidoCom(string numero)
        {
            var cliente = PrimeiroClienteDe(Contexto);

            _repositorio.Adicionar(Pedido.Criar(numero, cliente, cliente.Endereco, DateTime.UtcNow));

            _unidadeDeTrabalho.Salvar();
        }

        /// <summary>
        /// Reaproveita um cliente da carga inicial em vez de criar um novo.
        ///
        /// Criar cliente exigiria CPF e e-mail unicos e nao acrescentaria nada ao
        /// que este arquivo testa. Teste bom monta o MINIMO de cenario - cada
        /// linha de montagem a mais e uma linha que pode quebrar por um motivo
        /// que nao interessa ao teste.
        /// </summary>
        private static Cliente PrimeiroClienteDe(BancoDeDados contexto)
        {
            var cliente = contexto.Set<Cliente>().FirstOrDefault();

            Assert.IsNotNull(cliente,
                "O banco de testes precisa da carga inicial. Rode scripts/database.ps1.");

            return cliente;
        }

        private static int SequencialDe(string numero)
        {
            return int.Parse(numero.Substring(numero.LastIndexOf('-') + 1));
        }
    }
}
