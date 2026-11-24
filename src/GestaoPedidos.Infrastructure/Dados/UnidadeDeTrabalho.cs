using System;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Linq;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Infrastructure.Dados
{
    /// <summary>
    /// Implementacao de IUnidadeDeTrabalho sobre o DbContext do EF6.
    ///
    /// Repare como ela é FINA: o DbContext ja é um Unit Of Work, entao aqui nao
    /// reinventamos nada. O valor desta classe esta em duas coisas:
    ///
    ///   1. permitir que a camada Application confirme as alteracoes sem
    ///      referenciar o EntityFramework;
    ///   2. TRADUZIR as excecoes do EF em excecoes do nosso dominio.
    ///
    /// O item 2 é o que realmente justifica o arquivo. Sem ele, um
    /// DbUpdateConcurrencyException subiria ate o Controller e, para trata-lo, a
    /// camada Web precisaria referenciar o EF6 - e as camadas virariam enfeite.
    /// </summary>
    public class UnidadeDeTrabalho : IUnidadeDeTrabalho
    {
        private readonly BancoDeDados _contexto;

        public UnidadeDeTrabalho(BancoDeDados contexto)
        {
            _contexto = contexto;
        }

        public int Salvar()
        {
            try
            {
                return _contexto.SaveChanges();
            }
            catch (DbUpdateConcurrencyException excecao)
            {
                // Outra pessoa alterou a mesma linha entre a nossa leitura e a
                // nossa gravacao (detectado pela coluna RowVersion).
                throw new ExcecaoDeConcorrencia(
                    "O registro foi alterado por outro usuario.", excecao);
            }
            catch (DbEntityValidationException excecao)
            {
                // Esta excecao é MUITO comum e a mensagem padrao dela é inutil:
                // "Validation failed for one or more entities", sem dizer QUAL
                // campo de QUAL entidade falhou. Muita gente perde horas por causa
                // disso. Aqui abrimos os detalhes e montamos uma mensagem util.
                //
                // Na pratica, cair aqui quase sempre significa que uma regra do
                // MAPEAMENTO foi violada (texto maior que o HasMaxLength, campo
                // IsRequired nulo). É um erro de programacao, nao do usuario -
                // por isso NAO viramos ExcecaoDeDominio: queremos 500 e log.
                var detalhes = excecao.EntityValidationErrors
                    .SelectMany(e => e.ValidationErrors)
                    .Select(e => string.Format("{0}: {1}", e.PropertyName, e.ErrorMessage));

                throw new InvalidOperationException(
                    "Falha de validacao ao gravar no banco: " + string.Join(" | ", detalhes), excecao);
            }
        }

        /// <summary>
        /// Executa varias operacoes (inclusive varios SaveChanges) em UMA transacao.
        ///
        /// Como funciona: BeginTransaction abre a transacao no banco. Se a acao
        /// terminar sem excecao, Commit confirma tudo. Se qualquer coisa der erro,
        /// o "using" chama Dispose, que faz ROLLBACK automatico de tudo - inclusive
        /// dos SaveChanges que ja tinham rodado.
        ///
        /// Por isso NAO ha um catch aqui: deixamos a excecao subir de proposito.
        /// Um "catch (Exception) { }" engoliria o erro e o commit nunca aconteceria,
        /// deixando quem chamou achando que gravou. Esse é o exemplo classico de
        /// como esconder uma excecao transforma um erro visivel em um bug invisivel.
        /// </summary>
        public void ExecutarEmTransacao(Action acao)
        {
            if (acao == null) throw new ArgumentNullException("acao");

            // Se ja existe uma transacao em andamento (chamadas aninhadas), apenas
            // executamos: abrir uma transacao dentro da outra confundiria o escopo
            // do commit e o EF6 nao suporta transacoes aninhadas de verdade.
            if (_contexto.Database.CurrentTransaction != null)
            {
                acao();
                return;
            }

            using (var transacao = _contexto.Database.BeginTransaction())
            {
                acao();
                transacao.Commit();
            }
        }
    }
}
