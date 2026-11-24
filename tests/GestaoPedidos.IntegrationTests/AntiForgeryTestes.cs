using System;
using System.Collections.Generic;
using System.IO;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;
using System.Web.Routing;
using GestaoPedidos.Web.Filtros;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// ============================================================================
    /// PROTECAO ANTI-FORGERY (CSRF) - TESTES DE PONTA A PONTA DO FILTRO
    /// ============================================================================
    ///
    /// Estes testes existem por causa de uma licao concreta: durante a auditoria
    /// deste projeto descobriu-se que o cliente mandava o token no CABECALHO e o
    /// servidor validava apenas o CAMPO do formulario. A protecao PARECIA estar
    /// completa - o codigo dos dois lados existia - e nao estava.
    ///
    /// "Esta configurado" nao é o mesmo que "esta funcionando". Estes testes sao
    /// a diferenca entre as duas frases.
    ///
    /// === POR QUE SAO TESTES DE INTEGRACAO? ===
    /// Porque o token anti-forgery é ASSINADO com a machine key do ASP.NET e
    /// carrega a identidade do usuario. Gerar e validar de verdade exige um
    /// HttpContext. Um teste de unidade com tudo falso provaria apenas que os
    /// nossos ifs funcionam - e o bug que motivou estes testes estava
    /// exatamente FORA dos nossos ifs.
    ///
    /// === O QUE É VERIFICADO ===
    ///   token valido no cabecalho        -> PERMITIDO
    ///   token valido no campo do form    -> PERMITIDO
    ///   token ausente                    -> REJEITADO
    ///   token invalido (adulterado)      -> REJEITADO
    ///   cookie sem o token de requisicao -> REJEITADO
    ///   token de requisicao sem o cookie -> REJEITADO
    ///   GET                              -> nao exige token
    ///   [DispensarAntiForgery]           -> nao exige token
    /// </summary>
    [TestClass]
    public class AntiForgeryTestes
    {
        private ValidarAntiForgeryEmPostAttribute _filtro;

        [TestInitialize]
        public void Preparar()
        {
            _filtro = new ValidarAntiForgeryEmPostAttribute();

            // O AntiForgery precisa de um HttpContext.Current para trabalhar:
            // é de la que ele tira a identidade que vai embutida no token.
            // Aqui o usuario é anonimo, o que basta - o mecanismo é o mesmo.
            HttpContext.Current = new HttpContext(
                new HttpRequest("", "http://localhost/teste", ""),
                new HttpResponse(new StringWriter()));

            // Sem isto, o AntiForgery tenta exigir SSL/identidade conforme a
            // configuracao da aplicacao hospedeira, que nao existe aqui.
            AntiForgeryConfig.RequireSsl = false;
            AntiForgeryConfig.SuppressIdentityHeuristicChecks = true;
        }

        [TestCleanup]
        public void Limpar()
        {
            HttpContext.Current = null;
        }

        // ====================================================================
        // PERMITIDO
        // ====================================================================

        [TestMethod]
        public void Token_valido_no_cabecalho_e_aceito()
        {
            string cookie, token;
            AntiForgery.GetTokens(null, out cookie, out token);

            // Este é O TESTE que o bug original teria reprovado.
            ExecutarFiltro(Post(cookieToken: cookie, cabecalho: token));
        }

        [TestMethod]
        public void Token_valido_no_campo_do_formulario_e_aceito()
        {
            string cookie, token;
            AntiForgery.GetTokens(null, out cookie, out token);

            ExecutarFiltro(Post(cookieToken: cookie, campoDeFormulario: token));
        }

        // ====================================================================
        // REJEITADO
        // ====================================================================

        [TestMethod]
        public void Post_sem_token_nenhum_e_rejeitado()
        {
            // É o cenario do ataque: o site malicioso consegue disparar o POST
            // com o cookie de sessao da vitima, mas nao tem como incluir o
            // token - porque nao consegue LER o nosso cookie.
            AssertRejeita(Post());
        }

        [TestMethod]
        public void Token_adulterado_no_cabecalho_e_rejeitado()
        {
            string cookie, token;
            AntiForgery.GetTokens(null, out cookie, out token);

            AssertRejeita(Post(cookieToken: cookie, cabecalho: Adulterar(token)));
        }

        [TestMethod]
        public void Token_adulterado_no_campo_do_formulario_e_rejeitado()
        {
            string cookie, token;
            AntiForgery.GetTokens(null, out cookie, out token);

            AssertRejeita(Post(cookieToken: cookie, campoDeFormulario: Adulterar(token)));
        }

        [TestMethod]
        public void Cabecalho_sem_o_cookie_correspondente_e_rejeitado()
        {
            string cookie, token;
            AntiForgery.GetTokens(null, out cookie, out token);

            // O token sozinho nao vale nada: ele so prova alguma coisa em par
            // com o cookie. Este teste trava a tentacao de "se nao tem cookie,
            // deixa passar".
            AssertRejeita(Post(cabecalho: token));
        }

        [TestMethod]
        public void Cookie_sem_o_token_de_requisicao_e_rejeitado()
        {
            string cookie, token;
            AntiForgery.GetTokens(null, out cookie, out token);

            // Só o cookie tambem nao basta - é justamente o cookie que o
            // navegador envia sozinho num ataque CSRF.
            AssertRejeita(Post(cookieToken: cookie));
        }

        [TestMethod]
        public void Token_de_outro_par_e_rejeitado()
        {
            string cookieA, tokenA;
            AntiForgery.GetTokens(null, out cookieA, out tokenA);

            string cookieB, tokenB;
            AntiForgery.GetTokens(null, out cookieB, out tokenB);

            // Misturar o cookie de um par com o token de outro nao pode passar.
            AssertRejeita(Post(cookieToken: cookieA, cabecalho: tokenB));
        }

        // ====================================================================
        // QUANDO O TOKEN NAO É EXIGIDO
        // ====================================================================

        [TestMethod]
        public void Get_nao_exige_token()
        {
            // GET deve ser seguro (apenas ler). Se um GET do sistema altera
            // dados, o problema nao é a falta de token - é o verbo errado.
            ExecutarFiltro(Requisicao("GET"));
        }

        [TestMethod]
        public void Put_e_delete_exigem_token()
        {
            AssertRejeita(Requisicao("PUT"));
            AssertRejeita(Requisicao("DELETE"));
        }

        [TestMethod]
        public void Action_marcada_com_DispensarAntiForgery_passa_sem_token()
        {
            ExecutarFiltro(Post(), dispensada: true);
        }

        // ====================================================================
        // APOIO
        // ====================================================================

        private static string Adulterar(string token)
        {
            // Troca o ultimo caractere: o token continua bem formado, mas a
            // assinatura deixa de conferir.
            var ultimo = token[token.Length - 1];
            var trocado = ultimo == 'A' ? 'B' : 'A';

            return token.Substring(0, token.Length - 1) + trocado;
        }

        private void ExecutarFiltro(AuthorizationContext contexto, bool dispensada = false)
        {
            contexto.ActionDescriptor = new DescritorDeActionFalso(dispensada);

            _filtro.OnAuthorization(contexto);
        }

        private void AssertRejeita(AuthorizationContext contexto)
        {
            try
            {
                ExecutarFiltro(contexto);
                Assert.Fail("A requisicao deveria ter sido REJEITADA, mas passou.");
            }
            catch (HttpAntiForgeryException)
            {
                // esperado
            }
        }

        private static AuthorizationContext Post(string cookieToken = null,
                                                 string cabecalho = null,
                                                 string campoDeFormulario = null)
        {
            return Requisicao("POST", cookieToken, cabecalho, campoDeFormulario);
        }

        private static AuthorizationContext Requisicao(string metodo,
                                                       string cookieToken = null,
                                                       string cabecalho = null,
                                                       string campoDeFormulario = null)
        {
            var requisicao = new RequisicaoFalsa(metodo);

            if (cookieToken != null)
                requisicao.Cookies.Add(new HttpCookie(AntiForgeryConfig.CookieName, cookieToken));

            if (cabecalho != null)
                requisicao.Headers[ValidarAntiForgeryEmPostAttribute.NomeDoCabecalho] = cabecalho;

            if (campoDeFormulario != null)
            {
                // A sobrecarga sem argumentos do AntiForgery le o campo do
                // HttpContext.Current, e nao do nosso duble - entao preenchemos
                // a requisicao de verdade.
                DefinirFormularioDoContextoAtual(campoDeFormulario);
                DefinirCookieDoContextoAtual(cookieToken);
            }

            var contexto = new ContextoFalso(requisicao);

            return new AuthorizationContext(
                new ControllerContext(contexto, new RouteData(), new ControllerFalso()),
                new DescritorDeActionFalso(false));
        }

        /// <summary>
        /// Preenche Request.Form do HttpContext.Current.
        ///
        /// A colecao é somente-leitura por padrao; o ASP.NET a torna gravavel
        /// atraves de um campo interno. É feio, e é o preco de testar um
        /// componente que foi escrito para viver dentro do IIS. A alternativa
        /// seria nao testar este caminho - o que é pior.
        /// </summary>
        private static void DefinirFormularioDoContextoAtual(string token)
        {
            var form = HttpContext.Current.Request.Form;

            var somenteLeitura = typeof(System.Collections.Specialized.NameValueCollection)
                .GetProperty("IsReadOnly", System.Reflection.BindingFlags.Instance |
                                           System.Reflection.BindingFlags.NonPublic |
                                           System.Reflection.BindingFlags.Public);

            somenteLeitura.SetValue(form, false, null);
            form[AntiForgeryConfig.CookieName] = token;
            somenteLeitura.SetValue(form, true, null);
        }

        private static void DefinirCookieDoContextoAtual(string cookieToken)
        {
            if (cookieToken == null) return;

            HttpContext.Current.Request.Cookies.Add(
                new HttpCookie(AntiForgeryConfig.CookieName, cookieToken));
        }

        // ---- dubles minimos do ASP.NET ------------------------------------

        private class RequisicaoFalsa : HttpRequestBase
        {
            private readonly string _metodo;
            private readonly System.Collections.Specialized.NameValueCollection _cabecalhos =
                new System.Collections.Specialized.NameValueCollection();
            private readonly HttpCookieCollection _cookies = new HttpCookieCollection();

            public RequisicaoFalsa(string metodo) { _metodo = metodo; }

            public override string HttpMethod { get { return _metodo; } }
            public override System.Collections.Specialized.NameValueCollection Headers { get { return _cabecalhos; } }
            public override HttpCookieCollection Cookies { get { return _cookies; } }
        }

        private class ContextoFalso : HttpContextBase
        {
            private readonly HttpRequestBase _requisicao;
            private readonly System.Collections.IDictionary _itens = new Dictionary<object, object>();

            public ContextoFalso(HttpRequestBase requisicao) { _requisicao = requisicao; }

            public override HttpRequestBase Request { get { return _requisicao; } }
            public override System.Collections.IDictionary Items { get { return _itens; } }
        }

        private class ControllerFalso : Controller { }

        private class DescritorDeActionFalso : ActionDescriptor
        {
            private readonly bool _dispensada;

            public DescritorDeActionFalso(bool dispensada) { _dispensada = dispensada; }

            public override bool IsDefined(Type attributeType, bool inherit)
            {
                return _dispensada && attributeType == typeof(DispensarAntiForgeryAttribute);
            }

            public override ControllerDescriptor ControllerDescriptor
            {
                get { return new DescritorDeControllerFalso(); }
            }

            public override string ActionName { get { return "Acao"; } }
            public override object Execute(ControllerContext c, IDictionary<string, object> p) { return null; }
            public override ParameterDescriptor[] GetParameters() { return new ParameterDescriptor[0]; }
            public override object[] GetCustomAttributes(bool inherit) { return new object[0]; }
            public override object[] GetCustomAttributes(Type attributeType, bool inherit) { return new object[0]; }
        }

        private class DescritorDeControllerFalso : ControllerDescriptor
        {
            public override string ControllerName { get { return "Controller"; } }
            public override Type ControllerType { get { return typeof(ControllerFalso); } }
            public override ActionDescriptor FindAction(ControllerContext c, string nome) { return null; }
            public override ActionDescriptor[] GetCanonicalActions() { return new ActionDescriptor[0]; }
            public override bool IsDefined(Type attributeType, bool inherit) { return false; }
            public override object[] GetCustomAttributes(bool inherit) { return new object[0]; }
            public override object[] GetCustomAttributes(Type attributeType, bool inherit) { return new object[0]; }
        }
    }
}
