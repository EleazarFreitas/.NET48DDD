using System.Web.Mvc;
using System.Web.Routing;

namespace GestaoPedidos.Web
{
    /// <summary>
    /// ROTEAMENTO: como uma URL vira uma chamada de metodo em um Controller.
    ///
    /// Este e o PRIMEIRO passo do fluxo de uma requisicao:
    ///
    ///     /Clientes/Detalhes/5
    ///        |        |       |
    ///     controller  action  id
    ///        v        v       v
    ///     ClientesController.Detalhes(5)
    ///
    /// A convencao "{controller}/{action}/{id}" cobre praticamente tudo neste
    /// projeto. Nao criamos rotas customizadas porque nao ha necessidade - e
    /// rota customizada e uma fonte classica de confusao ("por que essa URL cai
    /// no controller errado?").
    ///
    /// A ORDEM IMPORTA: o ASP.NET testa as rotas de cima para baixo e usa a
    /// PRIMEIRA que casar. Uma rota generica demais no topo engole todas as
    /// outras. Por isso a rota padrao fica sempre por ultimo.
    ///
    /// As rotas da Web API sao configuradas separadamente, em WebApiConfig.cs.
    /// </summary>
    public static class RouteConfig
    {
        public static void RegistrarRotas(RouteCollection rotas)
        {
            // Tira do roteamento MVC as URLs de handlers .axd (WebResource.axd,
            // ScriptResource.axd, Trace.axd): elas pertencem a handlers do
            // ASP.NET, nao a um Controller. Sem esta linha, a rota padrao
            // tentaria achar um "WebResourceController" e devolveria 404.
            //
            // O que esta linha NAO faz: proteger /Web.config ou /Global.asax.
            // Quem recusa servir esses arquivos e o HttpForbiddenHandler que o
            // ASP.NET ja registra para .config, .asax, .cs, .csproj etc. - e
            // para App_Data, que e o motivo de os uploads morarem la (veja
            // ArquivosController).
            rotas.IgnoreRoute("{resource}.axd/{*pathInfo}");

            // ================================================================
            // ARQUIVOS ENVIADOS PELOS USUARIOS
            // ================================================================
            //
            // /arquivos/produtos/3f2b1a....jpg -> ArquivosController.Obter
            //
            // === POR QUE UMA ROTA CUSTOMIZADA AQUI, SE DISSEMOS QUE NAO
            //     CRIAMOS ROTAS CUSTOMIZADAS? ===
            //
            // Porque esta URL nao cabe na convencao. Com a rota padrao,
            // "/arquivos/produtos/foto.jpg" seria lida como
            // controller=arquivos, action=produtos, id=foto.jpg - ou seja, o
            // nome da pasta viraria nome de action. A convencao existe para
            // servir ao projeto, nao o contrario.
            //
            // === A ORDEM IMPORTA ===
            // Esta rota PRECISA vir antes da rota padrao. O ASP.NET usa a
            // primeira que casar, e a padrao casa com praticamente tudo.
            //
            // === A RESTRICAO DE PASTA ===
            // A constraint barra "/arquivos/qualquer-outra-coisa/x.jpg" antes
            // mesmo de chegar ao Controller. Ela NAO substitui a validacao do
            // ArquivosController: e a primeira de duas barreiras, e a que
            // realmente vale e a de la, porque continua existindo se alguem
            // mexer nesta rota no futuro.
            //
            // === "MAS A URL TERMINA EM .jpg - O IIS NAO VAI INTERCEPTAR?" ===
            //
            // VAI SIM - e essa rota sozinha NAO funciona.
            //
            // O IIS examina a URL antes do ASP.NET. Vendo ".jpg", ele entrega a
            // requisicao ao handler de arquivos estaticos, que procura o arquivo
            // fisico, nao acha e responde 404. O roteamento nem chega a ser
            // consultado.
            //
            // Por isso existe um bloco <location path="arquivos"> no Web.config
            // mandando esse ramo de URLs para o pipeline gerenciado. Leia o
            // comentario de la: a rota e o Web.config so funcionam JUNTOS.
            //
            // (Este comentario ja afirmou o contrario - que o roteamento venceria
            // sozinho. Estava errado, e so foi descoberto ao executar a
            // aplicacao e receber 404 com o cabecalho X-SourceFiles apontando
            // para um caminho de disco. Ler o codigo nao substitui rodar.)
            rotas.MapRoute(
                name: "ArquivosEnviados",
                url: "arquivos/{pasta}/{nome}",
                defaults: new { controller = "Arquivos", action = "Obter" },
                constraints: new { pasta = "produtos|avatares" });

            rotas.MapRoute(
                name: "Padrao",
                url: "{controller}/{action}/{id}",
                defaults: new { controller = "Home", action = "Index", id = UrlParameter.Optional });
        }
    }
}
