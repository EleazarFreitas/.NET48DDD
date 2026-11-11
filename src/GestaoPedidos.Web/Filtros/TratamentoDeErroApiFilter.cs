using System.Net;
using System.Net.Http;
using System.Web.Http.Filters;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Web.Filtros
{
    /// <summary>
    /// Tratamento de erros da WEB API.
    ///
    /// === POR QUE UM FILTRO SEPARADO DO MVC? ===
    /// Porque MVC e Web API sao pilhas diferentes: tipos diferentes
    /// (ExceptionFilterAttribute x IExceptionFilter), contextos diferentes e,
    /// principalmente, RESPOSTAS diferentes.
    ///
    /// O MVC devolve HTML e redireciona. A API devolve JSON e status HTTP -
    /// redirecionar um cliente de API para uma pagina de erro seria inutil (ele
    /// receberia HTML onde espera JSON).
    ///
    /// === A TRADUCAO EXCECAO -> STATUS HTTP ===
    ///   ExcecaoDeRegistroNaoEncontrado -> 404 Not Found
    ///   ExcecaoDeRegistroDuplicado     -> 409 Conflict
    ///   ExcecaoDeConcorrencia          -> 409 Conflict
    ///   ExcecaoDeDominio (as demais)   -> 400 Bad Request
    ///   qualquer outra                 -> 500 + log completo
    ///
    /// === A DECISAO E POR TIPO, NUNCA POR TEXTO ===
    /// Uma versao anterior deste filtro lia a MENSAGEM para deduzir o status
    /// (`if (mensagem.Contains("nao encontrad")) return 404`). Funcionava, e era
    /// uma armadilha: bastava alguem melhorar a redacao de uma mensagem - coisa
    /// que ninguem considera arriscada - para um 404 virar 400 sem nenhum aviso,
    /// sem erro de compilacao e sem teste quebrando.
    ///
    /// Status HTTP e ESTRUTURA. Estrutura se expressa com tipo, e ai o
    /// compilador participa da conversa. Mensagem e texto para humano ler, e
    /// texto para humano tem que poder mudar livremente.
    ///
    /// Os tipos estao em Domain/Comum/ExcecoesEspecificas.cs.
    /// </summary>
    public class TratamentoDeErroApiFilter : ExceptionFilterAttribute
    {
        private readonly ILogAplicacao _log;
        private readonly IConfiguracaoDaAplicacao _configuracao;

        public TratamentoDeErroApiFilter(ILogAplicacao log, IConfiguracaoDaAplicacao configuracao)
        {
            _log = log;
            _configuracao = configuracao;
        }

        public override void OnException(HttpActionExecutedContext contexto)
        {
            var excecao = contexto.Exception;
            var rota = contexto.Request.RequestUri.AbsolutePath;

            var excecaoDeDominio = excecao as ExcecaoDeDominio;

            if (excecaoDeDominio != null)
            {
                var status = TraduzirParaStatus(excecaoDeDominio);

                _log.Aviso("Regra de negocio violada na API {Rota}: {Mensagem}", rota, excecaoDeDominio.Message);

                // A mensagem de ExcecaoDeDominio PODE ir para o cliente: ela foi
                // escrita para ser lida por quem usa o sistema.
                contexto.Response = contexto.Request.CreateResponse(status,
                    new { erro = excecaoDeDominio.Message });

                return;
            }

            if (excecao is ExcecaoDeConcorrencia)
            {
                _log.Aviso("Conflito de concorrencia na API {Rota}", rota);

                contexto.Response = contexto.Request.CreateResponse(HttpStatusCode.Conflict,
                    new { erro = "O registro foi alterado por outro usuario. Recarregue os dados e tente novamente." });

                return;
            }

            // Erro inesperado: log completo, resposta generica.
            _log.Erro(excecao, "Erro nao tratado na API {Rota}", rota);

            contexto.Response = contexto.Request.CreateResponse(HttpStatusCode.InternalServerError,
                new
                {
                    erro = "Erro interno do servidor.",

                    // O detalhe tecnico SO em desenvolvimento. Em producao, devolver
                    // a excecao entrega ao atacante a estrutura do banco, os nomes
                    // das classes e as versoes das bibliotecas - um mapa do sistema.
                    detalhe = _configuracao.AmbienteDeDesenvolvimento ? excecao.ToString() : null
                });
        }

        /// <summary>
        /// Traduz o TIPO da excecao de dominio no status HTTP correspondente.
        ///
        /// A ordem dos testes importa: os dois tipos especificos herdam de
        /// ExcecaoDeDominio, entao verificar o tipo base primeiro engoliria os
        /// dois e devolveria 400 para tudo. Do mais especifico para o mais
        /// generico - a mesma regra de uma cadeia de catch.
        ///
        /// Precisa de um status novo (por exemplo 403 para uma regra de
        /// permissao de negocio)? Crie o tipo em Domain/Comum, lance-o no caso
        /// de uso e acrescente uma linha aqui. Nao volte a olhar a mensagem.
        /// </summary>
        private static HttpStatusCode TraduzirParaStatus(ExcecaoDeDominio excecao)
        {
            if (excecao is ExcecaoDeRegistroNaoEncontrado) return HttpStatusCode.NotFound;
            if (excecao is ExcecaoDeRegistroDuplicado) return HttpStatusCode.Conflict;

            // Qualquer outra violacao de regra de negocio: o cliente mandou algo
            // que o negocio nao aceita. 400 e a resposta honesta.
            return HttpStatusCode.BadRequest;
        }
    }
}
