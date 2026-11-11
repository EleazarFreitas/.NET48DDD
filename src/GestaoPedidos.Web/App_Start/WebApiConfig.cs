using System.Net.Http.Formatting;
using System.Web.Http;
using GestaoPedidos.Web.Filtros;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace GestaoPedidos.Web
{
    /// <summary>
    /// Configuracao da WEB API (as rotas /api).
    ///
    /// MVC e Web API sao dois frameworks distintos rodando no mesmo processo.
    /// Eles tem rotas, filtros e resolvedores de dependencia SEPARADOS - por isso
    /// esta configuracao nao se mistura com RouteConfig.cs nem com FilterConfig.cs.
    ///
    /// Confundir os dois e uma fonte classica de tempo perdido: registrar um
    /// filtro no MVC e nao entender por que ele nao roda na API.
    /// </summary>
    public static class WebApiConfig
    {
        public static void Registrar(HttpConfiguration configuracao)
        {
            // Roteamento por ATRIBUTO: cada action declara a propria rota com
            // [Route("...")]. Preferimos a convencao aqui porque APIs REST tem
            // URLs que nao encaixam bem no padrao {controller}/{action}
            // (ex.: /api/pedidos/5/itens).
            //
            // Note que e o oposto do que fizemos no MVC, onde a rota por convencao
            // resolve tudo. Cada framework com a abordagem que lhe cai melhor.
            configuracao.MapHttpAttributeRoutes();

            // Tratamento de erro global da API.
            configuracao.Filters.Add(new TratamentoDeErroApiFilter(
                (Application.Abstracoes.ILogAplicacao)configuracao.DependencyResolver
                    .GetService(typeof(Application.Abstracoes.ILogAplicacao)),
                (Application.Abstracoes.IConfiguracaoDaAplicacao)configuracao.DependencyResolver
                    .GetService(typeof(Application.Abstracoes.IConfiguracaoDaAplicacao))));

            ConfigurarJson(configuracao);

            // Remove o formatador XML.
            //
            // Sem isso, um cliente que mande "Accept: application/xml" (ou um
            // navegador, que pede text/html) recebe XML - e a maioria das APIs
            // modernas nao quer manter dois formatos. Deixamos so JSON, de
            // proposito e de forma explicita.
            configuracao.Formatters.Remove(configuracao.Formatters.XmlFormatter);
        }

        private static void ConfigurarJson(HttpConfiguration configuracao)
        {
            var json = configuracao.Formatters.JsonFormatter;

            // camelCase: a convencao do mundo JavaScript/JSON. O C# usa PascalCase
            // (NomeDoProduto), e sem esta configuracao o JSON sairia com
            // "NomeDoProduto" em vez de "nomeDoProduto" - funciona, mas destoa do
            // que qualquer cliente espera.
            json.SerializerSettings.ContractResolver = new CamelCasePropertyNamesContractResolver();

            // Datas em ISO 8601 e UTC ("2026-03-15T14:30:00Z").
            //
            // ISSO E IMPORTANTE: sem definir, a serializacao pode usar o fuso do
            // SERVIDOR, e o cliente nao tem como saber qual e. O resultado sao
            // horarios com 3 horas de diferenca que ninguem entende. Data que
            // atravessa fronteira vai sempre em UTC e em formato sem ambiguidade.
            json.SerializerSettings.DateFormatHandling = DateFormatHandling.IsoDateFormat;
            json.SerializerSettings.DateTimeZoneHandling = DateTimeZoneHandling.Utc;

            // Omite as propriedades nulas, deixando a resposta menor e mais limpa.
            json.SerializerSettings.NullValueHandling = NullValueHandling.Ignore;

            // Protege contra referencia circular virar recursao infinita.
            // Nao deveria acontecer (devolvemos DTOs, nao entidades), mas se
            // alguem devolver uma entidade por engano, o resultado seria um
            // StackOverflow que derruba o processo inteiro do IIS - e nao apenas
            // aquela requisicao.
            json.SerializerSettings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;

            // Navegador pedindo text/html recebe JSON legivel em vez de baixar
            // um arquivo. Facilita muito testar a API pela barra de enderecos.
            json.SupportedMediaTypes.Add(new System.Net.Http.Headers.MediaTypeHeaderValue("text/html"));
        }
    }
}
