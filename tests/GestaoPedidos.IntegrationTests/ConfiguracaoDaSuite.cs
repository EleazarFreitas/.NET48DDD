using System.Data.Entity;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Migrations;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// Preparacao executada UMA vez, antes de todos os testes da suite.
    ///
    /// === POR QUE ESTA EM UMA CLASSE PROPRIA? ===
    /// Porque o MSTest so reconhece [AssemblyInitialize] dentro de uma classe
    /// marcada com [TestClass]. A classe base dos testes e abstrata e nao leva
    /// esse atributo, entao o metodo la seria IGNORADO SILENCIOSAMENTE.
    ///
    /// O sintoma dessa armadilha e confuso: todos os testes falham com erros de
    /// banco inexistente, e nada indica que a preparacao nao rodou. Vale
    /// conhecer - e o tipo de detalhe que consome uma tarde.
    ///
    /// === POR QUE CRIAR O BANCO AQUI E NAO EM CADA TESTE? ===
    /// Porque CREATE DATABASE nao pode acontecer dentro de uma transacao, e cada
    /// teste roda dentro de um TransactionScope (veja TesteDeIntegracaoBase).
    /// A criacao precisa acontecer ANTES de qualquer transacao abrir.
    /// </summary>
    [TestClass]
    public class ConfiguracaoDaSuite
    {
        [AssemblyInitialize]
        public static void PrepararBancoDeTestes(TestContext contexto)
        {
            // Aplica as migrations pendentes no banco de TESTES
            // (GestaoPedidos_Testes, definido em App.config).
            //
            // Na primeira execucao isso cria o banco inteiro e roda o seed, o que
            // leva alguns segundos. Nas execucoes seguintes nao ha nada a fazer e
            // a chamada e praticamente instantanea.
            Database.SetInitializer(new MigrateDatabaseToLatestVersion<BancoDeDados, Configuration>());

            using (var banco = new BancoDeDados())
            {
                banco.Database.Initialize(force: false);
            }
        }
    }
}
