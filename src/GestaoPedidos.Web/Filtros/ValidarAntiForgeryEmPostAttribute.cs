using System;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;

namespace GestaoPedidos.Web.Filtros
{
    /// <summary>
    /// Marca uma action que deve ser DISPENSADA da validacao anti-forgery.
    ///
    /// Use com muita parcimonia e sempre com um comentario explicando o motivo.
    /// Cada uso deste atributo é uma porta que voce esta abrindo de proposito.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public sealed class DispensarAntiForgeryAttribute : Attribute
    {
    }

    /// <summary>
    /// Exige o token anti-forgery em TODA requisicao POST/PUT/DELETE do MVC.
    ///
    /// Registrado globalmente em App_Start/FilterConfig.cs - leia os comentarios
    /// de la para entender o ataque CSRF e por que a protecao é global.
    ///
    /// === POR QUE SO POST/PUT/DELETE E NAO GET? ===
    /// Porque GET deve ser SEGURO: apenas ler, nunca alterar estado. Se um GET
    /// do seu sistema altera dados, o problema nao é a falta de token - é a
    /// action estar no verbo errado. Uma simples tag
    /// <img src="/Clientes/Excluir/42"> ja dispararia a exclusao, e nenhum token
    /// protegeria disso de forma confiavel.
    /// </summary>
    public class ValidarAntiForgeryEmPostAttribute : FilterAttribute, IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationContext contexto)
        {
            if (contexto == null) throw new ArgumentNullException("contexto");

            var metodo = contexto.HttpContext.Request.HttpMethod;

            var alteraEstado = metodo.Equals("POST", StringComparison.OrdinalIgnoreCase)
                            || metodo.Equals("PUT", StringComparison.OrdinalIgnoreCase)
                            || metodo.Equals("DELETE", StringComparison.OrdinalIgnoreCase);

            if (!alteraEstado) return;

            // Actions marcadas com [DispensarAntiForgery] passam direto.
            if (contexto.ActionDescriptor.IsDefined(typeof(DispensarAntiForgeryAttribute), true) ||
                contexto.ActionDescriptor.ControllerDescriptor.IsDefined(typeof(DispensarAntiForgeryAttribute), true))
                return;

            ValidarToken(contexto.HttpContext.Request);
        }

        /// <summary>
        /// ====================================================================
        /// UM TOKEN, DOIS TRANSPORTES
        /// ====================================================================
        ///
        /// O token anti-forgery é sempre o MESMO par (cookie + token de
        /// requisicao). O que muda é apenas COMO o token de requisicao chega:
        ///
        ///   FORMULARIO -> campo oculto __RequestVerificationToken no corpo,
        ///                 gerado por @Html.AntiForgeryToken() na View.
        ///
        ///   AJAX       -> cabecalho RequestVerificationToken, adicionado pelo
        ///                 $.ajaxSetup em Scripts/app/comum.js.
        ///
        /// === POR QUE O AJAX NAO USA O CAMPO, COMO O FORMULARIO? ===
        /// Porque uma chamada AJAX costuma enviar JSON, e nao um formulario
        /// codificado - e nao existe "campo oculto" dentro de um corpo JSON. O
        /// cabecalho é o caminho padrao para esse caso (o ASP.NET Core ja traz
        /// esse suporte pronto).
        ///
        /// Nao sao dois mecanismos de seguranca concorrentes: é o MESMO
        /// mecanismo com dois meios de transporte, e a validacao é identica.
        ///
        /// === POR QUE NAO BASTA AntiForgery.Validate() SEM ARGUMENTOS? ===
        /// Porque essa sobrecarga le o cookie e o CAMPO DE FORMULARIO, e ignora
        /// cabecalhos. Com ela, um POST via AJAX seria sempre recusado mesmo
        /// enviando o token correto - erro especialmente confuso, porque os
        /// formularios normais continuam funcionando.
        ///
        /// === O CABECALHO ENFRAQUECE A PROTECAO? ===
        /// Nao. O que impede o CSRF é o atacante NAO CONSEGUIR LER o nosso
        /// cookie (regra de same-origin do navegador) e, portanto, nao conseguir
        /// produzir o token de requisicao correspondente. Isso vale igualmente
        /// para campo e para cabecalho. Um site de terceiros ainda esbarra em
        /// outra barreira: nem consegue ADICIONAR cabecalho customizado numa
        /// requisicao cross-origin sem passar pelo preflight do CORS - que este
        /// projeto nao habilita.
        /// </summary>
        private static void ValidarToken(HttpRequestBase requisicao)
        {
            var tokenDoCabecalho = requisicao.Headers[NomeDoCabecalho];

            // Sem cabecalho: POST de formulario tradicional.
            //
            // AntiForgery.Validate lanca HttpAntiForgeryException quando o token
            // esta ausente ou nao confere. NAO capturamos de proposito: a
            // excecao sobe, é registrada no log e vira erro 500.
            //
            // Poderia parecer melhor devolver uma mensagem amigavel, mas nao é:
            // token invalido significa ou tentativa de ataque, ou sessao
            // expirada. Nos dois casos queremos o registro no log e nenhuma
            // pista extra para quem estiver testando o sistema.
            if (string.IsNullOrEmpty(tokenDoCabecalho))
            {
                AntiForgery.Validate();
                return;
            }

            // Com cabecalho: montamos o par explicitamente.
            //
            // Usamos AntiForgeryConfig.CookieName em vez da string
            // "__RequestVerificationToken" escrita a mao, porque o nome do
            // cookie é configuravel - uma string fixa aqui deixaria de bater no
            // dia em que alguem o configurasse.
            var cookie = requisicao.Cookies[AntiForgeryConfig.CookieName];

            // Cookie ausente entra como null e a validacao REJEITA, que é o
            // comportamento correto. Repare que NAO existe atalho do tipo "se
            // nao tem cookie, deixa passar": seria exatamente a porta que este
            // filtro existe para fechar.
            AntiForgery.Validate(cookie == null ? null : cookie.Value, tokenDoCabecalho);
        }

        /// <summary>
        /// Nome do cabecalho combinado com o cliente (Scripts/app/comum.js).
        ///
        /// Mudar aqui exige mudar la - por isso os dois lados citam um ao outro
        /// nos comentarios. É um acoplamento que nao da para eliminar, entao o
        /// minimo é deixa-lo visivel.
        /// </summary>
        public const string NomeDoCabecalho = "RequestVerificationToken";
    }
}
