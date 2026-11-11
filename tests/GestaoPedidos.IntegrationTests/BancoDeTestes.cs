using System;
using System.Data.Entity;
using System.Transactions;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// ============================================================================
    /// INFRAESTRUTURA DOS TESTES DE INTEGRACAO
    /// ============================================================================
    ///
    /// === TESTE DE UNIDADE x TESTE DE INTEGRACAO x TESTE MANUAL ===
    ///
    /// ┌───────────────┬──────────────────┬───────────────────┬─────────────────┐
    /// │               │ UNIDADE          │ INTEGRACAO        │ MANUAL          │
    /// ├───────────────┼──────────────────┼───────────────────┼─────────────────┤
    /// │ O que testa   │ uma regra isolada│ as pecas JUNTAS   │ a experiencia   │
    /// │ Dependencias  │ nenhuma (memoria)│ banco real        │ tudo            │
    /// │ Velocidade    │ milissegundos    │ segundos          │ minutos         │
    /// │ Quantidade    │ muitos           │ alguns            │ poucos          │
    /// │ Pega o que?   │ erro de logica   │ erro de mapeamento│ erro visual e   │
    /// │               │                  │ SQL, constraint   │ de usabilidade  │
    /// └───────────────┴──────────────────┴───────────────────┴─────────────────┘
    ///
    /// === O QUE SO O TESTE DE INTEGRACAO PEGA ===
    /// Um teste de unidade com repositorio em memoria NUNCA descobre que:
    ///   - o mapeamento do Value Object esta errado;
    ///   - o indice UNIQUE nao foi criado;
    ///   - a consulta LINQ nao pode ser traduzida para SQL;
    ///   - o campo nvarchar(20) nao cabe o valor que o codigo gera;
    ///   - a transacao nao faz rollback como voce imaginava.
    ///
    /// Sao justamente esses erros que aparecem so em producao. Por isso alguns
    /// testes de integracao valem muito - e por isso eles nao substituem os de
    /// unidade (seriam lentos demais para cobrir toda regra de negocio).
    ///
    /// === ISOLAMENTO ENTRE TESTES: TransactionScope ===
    /// Cada teste roda dentro de uma transacao que NUNCA recebe Commit. No fim, o
    /// Dispose faz rollback e o banco volta exatamente ao estado anterior.
    ///
    /// Isso resolve o maior problema de teste com banco: um teste sujar os dados
    /// e quebrar o seguinte. A alternativa (recriar o banco a cada teste) levaria
    /// dezenas de segundos por teste.
    /// </summary>
    public abstract class TesteDeIntegracaoBase
    {
        private TransactionScope _transacao;

        protected BancoDeDados Contexto { get; private set; }

        [TestInitialize]
        public void IniciarTransacao()
        {
            // TransactionScopeAsyncFlowOption.Enabled permite que a transacao
            // atravesse metodos async. Sem isso, um await dentro do teste sai do
            // escopo da transacao e o rollback nao alcanca o que foi gravado.
            _transacao = new TransactionScope(TransactionScopeOption.Required,
                                              TransactionScopeAsyncFlowOption.Enabled);

            Contexto = new BancoDeDados();
        }

        [TestCleanup]
        public void DesfazerTransacao()
        {
            if (Contexto != null) Contexto.Dispose();

            // Dispose SEM Commit = rollback. O banco volta ao estado anterior,
            // e o proximo teste comeca limpo.
            if (_transacao != null) _transacao.Dispose();
        }

        /// <summary>
        /// Abre um SEGUNDO contexto na mesma transacao.
        ///
        /// Util para provar que algo foi realmente GRAVADO, e nao apenas ficou no
        /// cache do primeiro contexto. Um teste que grava e le no mesmo DbContext
        /// pode passar mesmo com o mapeamento errado, porque o EF devolve o objeto
        /// que ja estava em memoria sem ir ao banco.
        /// </summary>
        protected BancoDeDados NovoContexto()
        {
            return new BancoDeDados();
        }
    }
}
