using System;
using System.Web.Mvc;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Web.Filtros
{
    /// <summary>
    /// ============================================================================
    /// TRATAMENTO CENTRALIZADO DE ERROS (MVC)
    /// ============================================================================
    ///
    /// Este filtro roda quando uma action lanca uma excecao que ninguem tratou.
    /// Ele existe para que os Controllers NAO precisem de try/catch em toda action.
    ///
    /// === A DECISAO CENTRAL: DOIS TIPOS DE ERRO ===
    ///
    ///   ExcecaoDeDominio -> "o usuario tentou algo que o negocio nao permite".
    ///        Ex.: "Estoque insuficiente", "CPF ja cadastrado".
    ///        Nao e bug. A mensagem FOI ESCRITA para o usuario ler.
    ///        Resposta: volta para a tela com a mensagem. Log em nivel Aviso.
    ///
    ///   Qualquer outra   -> "algo quebrou": bug, banco fora do ar, null reference.
    ///        A mensagem e tecnica e NAO pode ser mostrada (vaza nome de tabela,
    ///        caminho de arquivo, versao de biblioteca).
    ///        Resposta: pagina amigavel + log completo em nivel Erro.
    ///
    /// Essa separacao e o que permite dar mensagens uteis ao usuario sem nunca
    /// expor detalhes internos.
    ///
    /// ============================================================================
    /// O ANTI-EXEMPLO QUE VOCE VAI ENCONTRAR POR AI
    /// ============================================================================
    ///
    ///     try
    ///     {
    ///         _servico.Criar(dados);
    ///     }
    ///     catch (Exception)
    ///     {
    ///         // deixa passar
    ///     }
    ///
    /// POR QUE ISSO E TAO RUIM?
    ///   1. O usuario clica em "Salvar", nao ve erro nenhum, e acredita que
    ///      salvou. O dado simplesmente nao existe. Ele so descobre depois.
    ///   2. Nao ha log: nem voce fica sabendo.
    ///   3. Esconde bugs REAIS (NullReference, falha de conexao) como se fossem
    ///      situacoes normais.
    ///   4. Na hora de investigar, nao ha rastro nenhum do que aconteceu.
    ///
    /// Um erro que aparece na tela e barato. Um erro silencioso custa dias de
    /// investigacao e, as vezes, dados perdidos.
    ///
    /// REGRA: so use catch quando voce SABE o que fazer com aquela excecao
    /// especifica. Se a resposta for "nada", nao capture - deixe subir ate aqui.
    /// </summary>
    public class TratamentoDeErroFilter : IExceptionFilter
    {
        private readonly ILogAplicacao _log;
        private readonly IConfiguracaoDaAplicacao _configuracao;

        // As dependencias chegam pelo construtor, mas NAO e o Autofac quem as
        // injeta: um filtro GLOBAL e instanciado uma vez, na inicializacao, e
        // FilterConfig.cs resolve as duas dependencias a mao e faz o "new".
        // (O RegisterFilterProvider() do Autofac so injeta por PROPRIEDADE em
        // filtros declarados como atributo - nao cobre este caso.) O comentario
        // em FilterConfig explica por que esse atalho e seguro aqui.
        public TratamentoDeErroFilter(ILogAplicacao log, IConfiguracaoDaAplicacao configuracao)
        {
            _log = log;
            _configuracao = configuracao;
        }

        public void OnException(ExceptionContext contexto)
        {
            if (contexto.ExceptionHandled) return;

            var excecao = contexto.Exception;
            var rota = DescreverRota(contexto);

            var excecaoDeDominio = excecao as ExcecaoDeDominio;

            if (excecaoDeDominio != null)
            {
                TratarErroDeNegocio(contexto, excecaoDeDominio, rota);
                return;
            }

            TratarErroInesperado(contexto, excecao, rota);
        }

        private void TratarErroDeNegocio(ExceptionContext contexto, ExcecaoDeDominio excecao, string rota)
        {
            // Nivel Aviso, nao Erro: regra de negocio violada e comportamento
            // esperado do sistema. Se isso fosse registrado como Erro, o log de
            // erros ficaria cheio de "CPF ja cadastrado" e os erros de verdade
            // se perderiam no meio.
            _log.Aviso("Regra de negocio violada em {Rota}: {Mensagem}", rota, excecao.Message);

            if (EhRequisicaoAjax(contexto))
            {
                // Para AJAX devolvemos JSON com 400 (Bad Request), porque o
                // JavaScript espera dados, nao HTML de pagina inteira.
                contexto.Result = new JsonResult
                {
                    Data = new { sucesso = false, mensagem = excecao.Message },
                    JsonRequestBehavior = JsonRequestBehavior.AllowGet
                };
                contexto.HttpContext.Response.StatusCode = 400;
            }
            else
            {
                // Em requisicao normal, guardamos a mensagem no TempData e
                // voltamos para a pagina anterior. O _Layout exibe o alerta.
                //
                // TempData (e nao ViewBag) porque o valor precisa SOBREVIVER a um
                // redirecionamento - e essa e exatamente a diferenca entre os dois.
                contexto.Controller.TempData["MensagemDeErro"] = excecao.Message;

                var urlDeOrigem = contexto.HttpContext.Request.UrlReferrer;

                contexto.Result = urlDeOrigem != null
                    ? (ActionResult)new RedirectResult(urlDeOrigem.ToString())
                    : new RedirectResult("~/");
            }

            contexto.ExceptionHandled = true;
        }

        private void TratarErroInesperado(ExceptionContext contexto, Exception excecao, string rota)
        {
            // Log COMPLETO, com stack trace e InnerExceptions. Esta e a unica
            // copia do que aconteceu - o usuario so vera a pagina generica.
            _log.Erro(excecao, "Erro nao tratado em {Rota}", rota);

            if (EhRequisicaoAjax(contexto))
            {
                contexto.Result = new JsonResult
                {
                    Data = new
                    {
                        sucesso = false,
                        // Mensagem GENERICA. Nunca excecao.Message aqui: ela pode
                        // conter "Invalid column name 'Senha'" ou o caminho
                        // completo de um arquivo no servidor.
                        mensagem = "Ocorreu um erro inesperado. A equipe foi notificada."
                    },
                    JsonRequestBehavior = JsonRequestBehavior.AllowGet
                };
                contexto.HttpContext.Response.StatusCode = 500;
                contexto.ExceptionHandled = true;
                return;
            }

            var modelo = new ViewDataDictionary
            {
                // O detalhe tecnico so vai para a tela em DESENVOLVIMENTO.
                // Em producao esta propriedade fica nula e a View mostra apenas
                // a mensagem amigavel.
                ["DetalheTecnico"] = _configuracao.AmbienteDeDesenvolvimento
                    ? excecao.ToString()
                    : null
            };

            contexto.Result = new ViewResult
            {
                ViewName = "~/Views/Erro/Geral.cshtml",
                ViewData = modelo,
                TempData = contexto.Controller.TempData
            };

            contexto.HttpContext.Response.StatusCode = 500;

            // TrySkipIisCustomErrors: sem isto, o IIS substitui a nossa pagina
            // por uma tela de erro generica dele quando o status e 500, e o
            // usuario nunca ve o que escrevemos.
            contexto.HttpContext.Response.TrySkipIisCustomErrors = true;

            contexto.ExceptionHandled = true;
        }

        private static bool EhRequisicaoAjax(ExceptionContext contexto)
        {
            return contexto.HttpContext.Request.IsAjaxRequest();
        }

        private static string DescreverRota(ExceptionContext contexto)
        {
            var dados = contexto.RouteData.Values;

            return string.Format("{0}/{1}",
                dados.ContainsKey("controller") ? dados["controller"] : "?",
                dados.ContainsKey("action") ? dados["action"] : "?");
        }
    }
}
