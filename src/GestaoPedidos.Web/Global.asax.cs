using System;
using System.Data.Entity;
using System.Web;
using System.Web.Http;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Migrations;

namespace GestaoPedidos.Web
{
    /// <summary>
    /// ============================================================================
    /// PONTO DE PARTIDA DA APLICACAO
    ///
    /// Application_Start roda UMA vez, quando o IIS carrega a aplicacao.
    /// Se voce quer entender como o sistema se monta, comece a leitura por aqui.
    /// ============================================================================
    ///
    /// A ORDEM DAS CHAMADAS IMPORTA:
    ///   1. DI primeiro - tudo depois pode precisar resolver dependencias.
    ///   2. Web API antes do MVC (o WebApiConfig usa o resolvedor ja registrado).
    ///   3. Banco por ultimo, so depois de a configuracao estar disponivel.
    /// </summary>
    public class MvcApplication : HttpApplication
    {
        protected void Application_Start()
        {
            // 1. Composicao das dependencias (Autofac). Precisa vir primeiro.
            //
            // O container criado aqui se registra como DependencyResolver do MVC
            // e da Web API (veja ConfiguracaoDeDependencias.Registrar), entao nao
            // precisamos guardar a referencia: quem vier depois resolve pelo
            // DependencyResolver.
            ConfiguracaoDeDependencias.Registrar();

            // 2. Areas (Admin). Deve vir antes das rotas padrao, senao a rota
            //    generica "{controller}/{action}" engole as URLs de /Admin.
            AreaRegistration.RegisterAllAreas();

            // 3. Web API.
            GlobalConfiguration.Configure(WebApiConfig.Registrar);

            // 4. MVC.
            FilterConfig.RegistrarFiltrosGlobais(GlobalFilters.Filters);
            RouteConfig.RegistrarRotas(RouteTable.Routes);
            BundleConfig.RegistrarBundles(BundleTable.Bundles);

            // 5. Remove o cabecalho "X-AspNetMvc-Version" das respostas.
            //    Anunciar a versao exata do framework so ajuda quem procura
            //    vulnerabilidades conhecidas dela.
            MvcHandler.DisableMvcResponseHeader = true;

            ConfigurarBancoDeDados();
        }

        private static void ConfigurarBancoDeDados()
        {
            var configuracao = (IConfiguracaoDaAplicacao)
                DependencyResolver.Current.GetService(typeof(IConfiguracaoDaAplicacao));

            if (configuracao.AmbienteDeDesenvolvimento)
            {
                // ================================================================
                // MIGRATIONS AUTOMATICAS **SO** EM DESENVOLVIMENTO
                // ================================================================
                //
                // MigrateDatabaseToLatestVersion aplica as migrations pendentes na
                // primeira vez que o banco é acessado. Em desenvolvimento isso é
                // otimo: voce clona o repositorio, aperta F5 e o banco se monta
                // sozinho, ja com os dados de exemplo.
                //
                // EM PRODUCAO ISSO SERIA IRRESPONSAVEL:
                //   - a aplicacao alteraria o schema sem ninguem revisar;
                //   - uma migration demorada travaria o primeiro acesso do dia;
                //   - se duas instancias subirem juntas, ambas tentam migrar ao
                //     mesmo tempo e o banco pode ficar em estado inconsistente;
                //   - nao ha como voltar atras se algo der errado.
                //
                // EM PRODUCAO, O CAMINHO CORRETO É:
                //     Update-Database -Script
                // gerar o SQL, revisar (procurando DropColumn/DropTable) e aplicar
                // em janela controlada, com backup feito antes.
                //
                // Veja o checklist da secao 31 em docs/docs.md.
                Database.SetInitializer(
                    new MigrateDatabaseToLatestVersion<BancoDeDados, Configuration>());
            }
            else
            {
                // Em producao o EF NAO mexe no banco. Se o schema estiver
                // desatualizado, a aplicacao falha ao consultar - e falhar é
                // melhor que alterar o banco de producao sem autorizacao.
                Database.SetInitializer<BancoDeDados>(null);
            }
        }

        /// <summary>
        /// Ultima rede de seguranca: erros que escaparam dos filtros do MVC e da
        /// Web API (por exemplo, um erro durante o proprio roteamento, antes de
        /// qualquer Controller existir).
        ///
        /// Sem isto, esses erros apareceriam como a "tela amarela" do ASP.NET e
        /// NAO seriam registrados em lugar nenhum.
        /// </summary>
        protected void Application_Error()
        {
            var excecao = Server.GetLastError();

            if (excecao == null) return;

            try
            {
                var log = (ILogAplicacao)DependencyResolver.Current.GetService(typeof(ILogAplicacao));

                if (log != null)
                    log.Erro(excecao, "Erro nao tratado no nivel da aplicacao. Url={Url}",
                        Request == null ? "?" : Request.RawUrl);
            }
            catch (Exception)
            {
                // Se o proprio log falhar, nao ha o que fazer - e engolir aqui é
                // a escolha certa. Deixar essa excecao subir substituiria o erro
                // ORIGINAL (que é o que interessa) por um erro de logging,
                // escondendo a causa real do problema.
                //
                // Este é o UNICO catch vazio aceitavel do projeto, e ele so é
                // aceitavel porque estamos dentro do proprio tratador de erros.
            }
        }
    }
}
