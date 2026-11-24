using System.Data.Entity.Migrations;
using GestaoPedidos.Infrastructure.Dados;

namespace GestaoPedidos.Infrastructure.Migrations
{
    /// <summary>
    /// Configuracao das MIGRATIONS do Entity Framework.
    ///
    /// === O QUE É UMA MIGRATION? ===
    /// É um arquivo C# que descreve uma MUDANCA no banco (criar tabela, adicionar
    /// coluna, criar indice). O EF guarda na tabela __MigrationHistory quais ja
    /// foram aplicadas, entao ele sabe exatamente o que falta rodar em cada banco.
    ///
    /// === POR QUE ISSO IMPORTA? ===
    /// Sem migrations, a evolucao do banco vira "o Joao mandou um script por
    /// e-mail". Alguem esquece de rodar em homologacao, producao fica diferente de
    /// desenvolvimento e o bug aparece so no cliente.
    ///
    /// Com migrations:
    ///   - a estrutura do banco fica versionada JUNTO com o codigo que a usa;
    ///   - qualquer pessoa roda um comando e tem o banco correto;
    ///   - da para voltar atras (Update-Database -TargetMigration:NomeAnterior).
    ///
    /// === COMANDOS (Package Manager Console do Visual Studio) ===
    ///   Add-Migration NomeDaMudanca -ProjectName GestaoPedidos.Infrastructure
    ///   Update-Database              -ProjectName GestaoPedidos.Infrastructure
    ///   Update-Database -Script      (gera o SQL sem executar - use em producao!)
    ///
    /// Pela linha de comando, use scripts/database.ps1 (ele chama o ef6.exe, que
    /// vem na pasta tools do pacote EntityFramework).
    /// </summary>
    public sealed class Configuration : DbMigrationsConfiguration<BancoDeDados>
    {
        public Configuration()
        {
            // === MIGRATIONS AUTOMATICAS: DESLIGADAS, DE PROPOSITO ===
            //
            // Com AutomaticMigrationsEnabled = true, o EF altera o banco sozinho
            // comparando o modelo com o schema atual. Parece comodo e é uma das
            // piores ideias em um projeto serio:
            //
            //   - voce nao ve o que vai ser executado antes de acontecer;
            //   - nao existe arquivo para revisar em code review;
            //   - renomear uma propriedade vira DROP COLUMN + ADD COLUMN, ou seja,
            //     PERDA DE DADOS silenciosa em producao;
            //   - nao da para voltar atras.
            //
            // Com migrations explicitas, cada mudanca é um arquivo revisavel,
            // versionado e reversivel. Sempre LEIA a migration gerada antes de
            // aplicar - especialmente procurando por DropColumn e DropTable.
            AutomaticMigrationsEnabled = false;

            // Impede que uma migration automatica apague dados sem avisar.
            // Redundante com a linha acima, mas é uma rede de seguranca barata.
            AutomaticMigrationDataLossAllowed = false;

            MigrationsDirectory = "Migrations";

            ContextKey = "GestaoPedidos";
        }

        /// <summary>
        /// Dados iniciais (seed).
        ///
        /// Roda a cada Update-Database, entao PRECISA ser idempotente: rodar duas
        /// vezes nao pode duplicar nada. É por isso que usamos AddOrUpdate e
        /// verificacoes de existencia em vez de Add direto.
        ///
        /// A carga real esta em CargaInicial.cs, separada por um motivo pratico:
        /// este arquivo é "encanamento" do EF (configuracao de migrations), e a
        /// carga é logica de negocio da instalacao (roles, administrador,
        /// categorias de exemplo). Misturar os dois faria quem procura "o que o
        /// seed grava" ler configuracao de migration no caminho. O script de
        /// setup e os testes de integracao chegam a CargaInicial por este Seed.
        /// </summary>
        protected override void Seed(BancoDeDados contexto)
        {
            CargaInicial.Executar(contexto);
        }
    }
}
