using System.Web.Optimization;

namespace GestaoPedidos.Web
{
    /// <summary>
    /// BUNDLING e MINIFICACAO de CSS e JavaScript.
    ///
    /// === O QUE FAZ ===
    /// Junta varios arquivos em um so (menos requisicoes HTTP) e, quando aplicavel,
    /// remove espacos e comentarios (arquivo menor, pagina mais rapida).
    ///
    /// === COMPORTAMENTO POR AMBIENTE - IMPORTANTE PARA DEPURAR ===
    /// Com debug="true" no Web.config, o bundling fica DESLIGADO: o navegador
    /// recebe os arquivos separados e legiveis, e da para depurar o JavaScript
    /// normalmente. Com debug="false" (producao), os arquivos sao combinados.
    ///
    /// >>> Se um erro de JavaScript so acontece em producao, a primeira suspeita
    /// >>> e o bundling. Para reproduzir localmente, coloque temporariamente
    /// >>> BundleTable.EnableOptimizations = true no fim deste metodo.
    ///
    /// ============================================================================
    /// POR QUE "Bundle" E NAO "ScriptBundle" NAS BIBLIOTECAS DE TERCEIROS?
    /// ============================================================================
    /// Esta e uma limitacao real que vale conhecer.
    ///
    /// ScriptBundle MINIFICA o conteudo usando o WebGrease/Microsoft Ajax Minifier,
    /// que e de 2013 e so entende JavaScript ES5. O Bootstrap 5 e escrito com
    /// sintaxe moderna (ES2015+), e o minificador simplesmente NAO CONSEGUE
    /// interpreta-la: o resultado e um erro na renderizacao da pagina, com uma
    /// pilha cheia de "Microsoft.Ajax.Utilities.JSParser" - que nao diz nada
    /// obvio sobre a causa.
    ///
    /// A solucao correta nao e desistir da minificacao, e sim usar os arquivos
    /// que os PROPRIOS AUTORES ja distribuem minificados (.min.js). Eles sao
    /// melhores que qualquer coisa que o WebGrease produziria. Usamos entao
    /// "Bundle", que apenas CONCATENA, sem tentar reprocessar.
    ///
    /// Para o nosso proprio codigo (Scripts/app/), mantemos ScriptBundle: ele e
    /// escrito em ES5 e o minificador da conta.
    ///
    /// ============================================================================
    /// A ARMADILHA DO "Bundle" PURO: ELE NAO DEFINE O Content-Type
    /// ============================================================================
    /// Quem define o Content-Type da resposta nao e a classe do bundle, e o
    /// TRANSFORM. ScriptBundle carrega o JsMinify, que marca "text/javascript";
    /// StyleBundle carrega o CssMinify, que marca "text/css". Um "Bundle" puro
    /// nao tem transform nenhum: ninguem marca nada, e o ASP.NET responde com o
    /// padrao do HttpResponse, que e "text/html".
    ///
    /// Como o Web.config envia "X-Content-Type-Options: nosniff", o navegador se
    /// recusa a executar um script servido como text/html. O jQuery simplesmente
    /// nao carrega, e a primeira linha do nosso codigo que usa jQuery estoura
    /// "$ is not defined" - apontando para comum.js, que nao tem culpa nenhuma.
    ///
    /// >>> E um erro que SO APARECE EM PRODUCAO: com debug="true" o bundling
    /// >>> esta desligado, os arquivos vao separados como .js e quem responde e
    /// >>> o handler de arquivo estatico do IIS, com o Content-Type correto.
    ///
    /// Por isso os bundles de terceiros sao montados por ConcatenarJs/ConcatenarCss
    /// abaixo: continuam apenas concatenando, mas com o Content-Type declarado.
    ///
    /// Em um projeto novo hoje, o normal seria usar Webpack/Vite/esbuild no lugar
    /// do System.Web.Optimization. Mantemos o mecanismo nativo porque o objetivo
    /// aqui e ensinar o ecossistema .NET Framework 4.8 como ele e.
    /// ============================================================================
    /// </summary>
    public static class BundleConfig
    {
        public static void RegistrarBundles(BundleCollection bundles)
        {
            // jQuery vem primeiro: a validacao unobtrusive depende dele.
            // Ordem errada gera "$ is not defined" - um erro comum que nao aponta
            // para este arquivo.
            bundles.Add(ConcatenarJs("~/bundles/jquery",
                "~/Scripts/jquery-{version}.min.js"));

            bundles.Add(ConcatenarJs("~/bundles/jqueryval",
                "~/Scripts/jquery.validate.min.js",
                "~/Scripts/jquery.validate.unobtrusive.min.js"));

            bundles.Add(ConcatenarJs("~/bundles/bootstrap",
                "~/Scripts/bootstrap.bundle.min.js"));

            // Nosso JavaScript, organizado por assunto (veja Scripts/app/).
            // Aqui usamos ScriptBundle porque queremos a minificacao - e o codigo
            // e ES5, entao o WebGrease consegue processar.
            //
            // Este bundle vai em TODAS as paginas (_Layout.cshtml), entao ele so
            // pode conter o que TODAS as paginas usam: confirmacao de acoes,
            // token anti-forgery em AJAX, mascaras de campo.
            bundles.Add(new ScriptBundle("~/bundles/app").Include(
                "~/Scripts/app/comum.js",
                "~/Scripts/app/mascaras.js"));

            // === POR QUE pedidos.js TEM UM BUNDLE SO DELE? ===
            //
            // Porque ele serve a UMA tela (o autocomplete de clientes em
            // /Pedidos/Novo). Estando no bundle comum, ele era baixado, lido e
            // executado em toda pagina do sistema - inclusive na tela de login -
            // para procurar um elemento [data-autocomplete-cliente] que so
            // existe em um lugar.
            //
            // Nao e questao de bytes: e a regra de so executar codigo onde ele
            // faz sentido. Script de tela carrega na tela, com
            // @Scripts.Render("~/bundles/pedidos") dentro do @section Scripts.
            bundles.Add(new ScriptBundle("~/bundles/pedidos").Include(
                "~/Scripts/app/pedidos.js"));

            // CSS: mesmo raciocinio. O bootstrap.min.css ja vem minificado.
            bundles.Add(ConcatenarCss("~/Content/css",
                "~/Content/bootstrap.min.css",
                "~/Content/site.css"));
        }

        /// <summary>
        /// Bundle que apenas CONCATENA arquivos .js ja minificados na origem,
        /// declarando o Content-Type correto (veja a armadilha explicada acima).
        /// </summary>
        private static Bundle ConcatenarJs(string caminhoVirtual, params string[] arquivos)
        {
            var bundle = new Bundle(caminhoVirtual);
            bundle.Transforms.Add(new DefinirContentType("text/javascript"));
            return bundle.Include(arquivos);
        }

        /// <summary>
        /// Mesma ideia do ConcatenarJs, para folhas de estilo. Sem isto o CSS sai
        /// como text/html e o navegador ignora a folha inteira: a tela abre "crua".
        /// </summary>
        private static Bundle ConcatenarCss(string caminhoVirtual, params string[] arquivos)
        {
            var bundle = new Bundle(caminhoVirtual);
            bundle.Transforms.Add(new DefinirContentType("text/css"));
            return bundle.Include(arquivos);
        }

        /// <summary>
        /// Transform que nao transforma nada: so carimba o Content-Type da
        /// resposta. E o menor substituto possivel para o JsMinify/CssMinify
        /// quando queremos o cabecalho certo mas NAO queremos a minificacao.
        /// </summary>
        private sealed class DefinirContentType : IBundleTransform
        {
            private readonly string _contentType;

            public DefinirContentType(string contentType)
            {
                _contentType = contentType;
            }

            public void Process(BundleContext context, BundleResponse response)
            {
                response.ContentType = _contentType;
            }
        }
    }
}
