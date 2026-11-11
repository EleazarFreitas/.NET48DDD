using System.Reflection;
using System.Web;
using System.Web.Configuration;
using System.Web.Hosting;
using System.Web.Http;
using System.Web.Mvc;
using Autofac;
using Autofac.Integration.Mvc;
using Autofac.Integration.WebApi;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Auditoria;
using GestaoPedidos.Application.Categorias;
using GestaoPedidos.Application.Clientes;
using GestaoPedidos.Application.Pedidos;
using GestaoPedidos.Application.Produtos;
using GestaoPedidos.Application.Relatorios;
using GestaoPedidos.Application.Seguranca;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.Domain.Produtos;
using GestaoPedidos.Domain.Seguranca;
using GestaoPedidos.Infrastructure.Arquivos;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Dados.Repositorios;
using GestaoPedidos.Infrastructure.Emails;
using GestaoPedidos.Infrastructure.Logging;
using GestaoPedidos.Infrastructure.Servicos;
using GestaoPedidos.Web.Infraestrutura;
using Serilog;

namespace GestaoPedidos.Web
{
    /// <summary>
    /// ============================================================================
    /// COMPOSITION ROOT - O PONTO DE COMPOSICAO DA APLICACAO
    /// ============================================================================
    ///
    /// Este e o UNICO lugar do sistema que sabe qual classe concreta atende cada
    /// interface. Nenhum Controller, nenhum servico e nenhum repositorio precisa
    /// saber disso - eles apenas pedem a interface no construtor.
    ///
    /// === POR QUE ISSO E IMPORTANTE? ===
    /// Quando alguem pergunta "quem implementa IEnviadorDeEmail?", a resposta esta
    /// em UM arquivo. Sem container, essa decisao estaria espalhada em dezenas de
    /// "new EnviadorDeEmailSmtp()" e trocar de implementacao exigiria caçar todos.
    ///
    /// === COMO A CADEIA E MONTADA ===
    /// Quando o MVC precisa criar um ClientesController, o Autofac:
    ///   1. ve que ele pede IClienteAppServico   -> cria ClienteAppServico
    ///   2. ClienteAppServico pede IClienteRepositorio -> cria ClienteRepositorio
    ///   3. ClienteRepositorio pede BancoDeDados -> cria (ou reusa) o DbContext
    ///   4. entrega tudo montado.
    ///
    /// Voce nunca escreve esse encadeamento. Ele e deduzido dos construtores.
    ///
    /// === TEMPO DE VIDA (LIFETIME) - A PARTE QUE MAIS GERA BUG ===
    ///
    ///   InstancePerRequest  : um objeto por requisicao HTTP. E o que usamos para
    ///                         o DbContext e tudo que depende dele.
    ///   SingleInstance      : um so para a aplicacao inteira. So para coisas SEM
    ///                         ESTADO e THREAD-SAFE (config, log, relogio).
    ///   InstancePerDependency: um novo a cada pedido (padrao do Autofac).
    ///
    /// ERRO CLASSICO: registrar o DbContext como SingleInstance. A aplicacao
    /// funciona nos testes com um usuario e, em producao, duas requisicoes
    /// simultaneas corrompem o change tracker, geram erros aleatorios e a memoria
    /// cresce sem parar (o cache do contexto nunca e liberado).
    ///
    /// ERRO INVERSO: registrar o DbContext como InstancePerDependency. Ai cada
    /// repositorio ganha o SEU contexto, e o "tudo ou nada" do caso de uso
    /// desaparece - as gravacoes acontecem em transacoes diferentes.
    /// </summary>
    public static class ConfiguracaoDeDependencias
    {
        public static IContainer Registrar()
        {
            var construtor = new ContainerBuilder();

            RegistrarControllers(construtor);
            RegistrarConfiguracaoELog(construtor);
            RegistrarBancoDeDados(construtor);
            RegistrarRepositorios(construtor);
            RegistrarServicosDeAplicacao(construtor);
            RegistrarServicosDeInfraestrutura(construtor);

            var container = construtor.Build();

            // O MVC e a Web API tem resolvedores SEPARADOS - eles sao dois
            // frameworks diferentes que por acaso rodam no mesmo processo.
            // Esquecer uma das duas linhas gera o erro classico
            // "Nenhum construtor sem parametros foi definido para este objeto",
            // que nao diz nada sobre injecao de dependencia.
            DependencyResolver.SetResolver(new AutofacDependencyResolver(container));
            GlobalConfiguration.Configuration.DependencyResolver = new AutofacWebApiDependencyResolver(container);

            return container;
        }

        private static void RegistrarControllers(ContainerBuilder construtor)
        {
            var assembly = Assembly.GetExecutingAssembly();

            // ================================================================
            // REGISTRA OS TIPOS DO ASP.NET (HttpContextBase, HttpRequestBase,
            // HttpResponseBase, HttpServerUtilityBase, HttpSessionStateBase...)
            //
            // Sem esta linha, qualquer classe que peca HttpContextBase no
            // construtor falha na resolucao com:
            //
            //   "Cannot resolve parameter 'System.Web.HttpContextBase contexto'"
            //
            // No nosso caso quem precisa e UsuarioAtualDaRequisicao, usado pela
            // auditoria - por isso o sintoma seria peculiar: o painel e o perfil
            // abrem normalmente, mas TODA tela que audita alguma coisa quebra.
            //
            // O modulo entrega esses tipos SEMPRE ligados a requisicao em
            // andamento (HttpContext.Current), e nao um objeto fixo. E o que
            // permite injetar o contexto pelo construtor - e, com isso, testar a
            // classe passando um dublê.
            // ================================================================
            construtor.RegisterModule<AutofacWebTypesModule>();

            // Registra todos os Controllers de MVC e de Web API automaticamente.
            // Este e um dos poucos usos de "magia" (varredura por reflexao) que
            // aceitamos: a alternativa seria listar 15 controllers a mao e
            // esquecer de registrar o proximo que alguem criar.
            construtor.RegisterControllers(assembly);
            construtor.RegisterApiControllers(assembly);

            // Permite injetar dependencias tambem nos FILTROS de acao.
            construtor.RegisterFilterProvider();
        }

        private static void RegistrarConfiguracaoELog(ContainerBuilder construtor)
        {
            // SingleInstance: a configuracao e lida uma vez, e imutavel e
            // thread-safe. Reler o Web.config a cada requisicao seria desperdicio.
            var configuracao = new ConfiguracaoDoWebConfig();
            construtor.RegisterInstance(configuracao).As<IConfiguracaoDaAplicacao>().SingleInstance();

            var logger = ConfiguracaoDeLog.Criar(
                HostingEnvironment.MapPath("~/App_Data/Logs"),
                configuracao.AmbienteDeDesenvolvimento);

            construtor.RegisterInstance(logger).As<ILogger>().SingleInstance();
            construtor.RegisterType<LogSerilog>().As<ILogAplicacao>().SingleInstance();

            // O relogio nao tem estado, entao um so basta para a aplicacao toda.
            construtor.RegisterType<RelogioDoSistema>().As<IRelogio>().SingleInstance();
        }

        private static void RegistrarBancoDeDados(ContainerBuilder construtor)
        {
            // InstancePerRequest: UM DbContext por requisicao HTTP.
            // Todos os repositorios daquela requisicao recebem o MESMO objeto,
            // o que permite gravar tudo em uma unica transacao.
            // O Autofac tambem chama Dispose() no fim da requisicao, liberando a
            // conexao com o banco - vazar conexao esgota o pool e derruba o site.
            construtor.RegisterType<BancoDeDados>().AsSelf().InstancePerRequest();

            construtor.RegisterType<UnidadeDeTrabalho>().As<IUnidadeDeTrabalho>().InstancePerRequest();
        }

        private static void RegistrarRepositorios(ContainerBuilder construtor)
        {
            // Repositorios acompanham o DbContext: um por requisicao.
            construtor.RegisterType<ClienteRepositorio>().As<IClienteRepositorio>().InstancePerRequest();
            construtor.RegisterType<CategoriaRepositorio>().As<ICategoriaRepositorio>().InstancePerRequest();
            construtor.RegisterType<ProdutoRepositorio>().As<IProdutoRepositorio>().InstancePerRequest();
            construtor.RegisterType<PedidoRepositorio>().As<IPedidoRepositorio>().InstancePerRequest();
            construtor.RegisterType<AuditoriaRepositorio>().As<IAuditoriaRepositorio>().InstancePerRequest();
            construtor.RegisterType<CodigoDeVerificacaoRepositorio>().As<ICodigoDeVerificacaoRepositorio>().InstancePerRequest();
            construtor.RegisterType<ConsultaDeRelatorios>().As<IConsultaDeRelatorios>().InstancePerRequest();
        }

        private static void RegistrarServicosDeAplicacao(ContainerBuilder construtor)
        {
            construtor.RegisterType<ClienteAppServico>().As<IClienteAppServico>().InstancePerRequest();
            construtor.RegisterType<CategoriaAppServico>().As<ICategoriaAppServico>().InstancePerRequest();
            construtor.RegisterType<ProdutoAppServico>().As<IProdutoAppServico>().InstancePerRequest();
            construtor.RegisterType<PedidoAppServico>().As<IPedidoAppServico>().InstancePerRequest();
            construtor.RegisterType<AuditoriaServico>().As<IAuditoriaServico>().InstancePerRequest();
            construtor.RegisterType<ServicoDeCodigoDeVerificacao>().As<IServicoDeCodigoDeVerificacao>().InstancePerRequest();

            // Depende do HttpContext da requisicao atual, entao NUNCA pode ser
            // SingleInstance: um usuario veria os dados de outro.
            construtor.RegisterType<UsuarioAtualDaRequisicao>().As<IUsuarioAtual>().InstancePerRequest();
        }

        private static void RegistrarServicosDeInfraestrutura(ContainerBuilder construtor)
        {
            // ================================================================
            // AQUI ESTA A DEMONSTRACAO MAIS CLARA DO VALOR DA INJECAO DE
            // DEPENDENCIA NESTE PROJETO.
            //
            // Uma unica chave do Web.config decide se os e-mails vao para um
            // arquivo local ou para um servidor SMTP de verdade. Nenhuma linha
            // de ServicoDeCodigoDeVerificacao muda - ele so conhece a interface.
            // ================================================================
            var provedorDeEmail = WebConfigurationManager.AppSettings["Email:Provedor"];

            if (string.Equals(provedorDeEmail, "Smtp", System.StringComparison.OrdinalIgnoreCase))
            {
                construtor.RegisterType<EnviadorDeEmailSmtp>().As<IEnviadorDeEmail>().InstancePerRequest();
            }
            else
            {
                // A pasta e resolvida AQUI, e nao dentro da classe: assim a
                // Infrastructure nao precisa conhecer HostingEnvironment (ou seja,
                // nao depende de estar rodando dentro do IIS) e continua testavel.
                var pastaDeEmails = HostingEnvironment.MapPath("~/App_Data/Emails");

                construtor.Register(contexto => new EnviadorDeEmailEmArquivo(
                        pastaDeEmails,
                        contexto.Resolve<IConfiguracaoDaAplicacao>(),
                        contexto.Resolve<ILogAplicacao>()))
                    .As<IEnviadorDeEmail>()
                    .InstancePerRequest();
            }

            var pastaDeUploads = HostingEnvironment.MapPath("~/App_Data/Uploads");

            construtor.Register(contexto => new ArmazenamentoLocalDeArquivos(
                    pastaDeUploads,
                    "/arquivos",
                    contexto.Resolve<IConfiguracaoDaAplicacao>(),
                    contexto.Resolve<ILogAplicacao>()))
                .As<IArmazenamentoDeArquivos>()
                .InstancePerRequest();

            construtor.RegisterType<GeradorDeTokenJwt>().AsSelf().InstancePerRequest();
        }
    }
}
