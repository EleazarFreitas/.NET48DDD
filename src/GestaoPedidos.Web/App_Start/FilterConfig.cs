using System.Web.Mvc;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Web.Filtros;

namespace GestaoPedidos.Web
{
    /// <summary>
    /// FILTROS GLOBAIS: comportamento aplicado a TODAS as actions do sistema.
    ///
    /// Filtro é o mecanismo do MVC para resolver preocupacoes transversais - as
    /// que aparecem em todo lugar mas nao sao regra de negocio (erro, seguranca,
    /// log, cache). A alternativa seria repetir o mesmo codigo em 60 actions.
    /// </summary>
    public static class FilterConfig
    {
        public static void RegistrarFiltrosGlobais(GlobalFilterCollection filtros)
        {
            RegistrarTratamentoDeErro(filtros);
            RegistrarAntiForgery(filtros);
        }

        /// <summary>
        /// Registra o nosso tratamento de erro no lugar do HandleErrorAttribute padrao.
        ///
        /// === POR QUE NAO USAR O HandleErrorAttribute DO ASP.NET? ===
        /// Porque ele so mostra uma pagina generica e:
        ///   - nao registra NADA em log;
        ///   - nao distingue erro de negocio ("CPF ja cadastrado") de bug;
        ///   - so funciona com customErrors ligado, entao em desenvolvimento ele
        ///     simplesmente nao age;
        ///   - nao sabe responder JSON para chamadas AJAX.
        ///
        /// Nosso filtro cobre os quatro pontos. Veja Filtros/TratamentoDeErroFilter.cs.
        ///
        /// === POR QUE RESOLVER AS DEPENDENCIAS AQUI, NA MAO? ===
        /// Um filtro GLOBAL é uma instancia unica, criada na inicializacao - ele
        /// nao passa pela criacao de Controllers, entao a injecao por construtor
        /// nao acontece sozinha.
        ///
        /// Como ILogAplicacao e IConfiguracaoDaAplicacao sao SingleInstance e nao
        /// tem estado por requisicao, resolve-los uma vez aqui é seguro.
        ///
        /// ATENCAO: esse atalho SO vale porque as dependencias sao singletons.
        /// Se o filtro precisasse de algo por requisicao (o DbContext, por
        /// exemplo), resolver aqui capturaria o objeto da PRIMEIRA requisicao e
        /// ele seria reutilizado por todas as outras - um dos bugs mais dificeis
        /// de diagnosticar que existem. Nesse caso, o correto seria registrar o
        /// filtro no Autofac com AsActionFilterFor.
        /// </summary>
        private static void RegistrarTratamentoDeErro(GlobalFilterCollection filtros)
        {
            var log = (ILogAplicacao)DependencyResolver.Current.GetService(typeof(ILogAplicacao));

            var configuracao = (IConfiguracaoDaAplicacao)
                DependencyResolver.Current.GetService(typeof(IConfiguracaoDaAplicacao));

            filtros.Add(new TratamentoDeErroFilter(log, configuracao));
        }

        private static void RegistrarAntiForgery(GlobalFilterCollection filtros)
        {
            // ================================================================
            // ANTI-FORGERY GLOBAL - UMA DAS CONFIGURACOES MAIS IMPORTANTES
            // ================================================================
            //
            // === O QUE É CSRF? ===
            // Voce esta logado no nosso sistema. Em outra aba, abre um site
            // qualquer que contem escondido:
            //
            //     <form action="https://nosso-sistema/Clientes/Excluir" method="post">
            //         <input name="id" value="42">
            //     </form>
            //     <script>document.forms[0].submit()</script>
            //
            // O navegador envia o SEU cookie de sessao junto - afinal, é uma
            // requisicao para o nosso dominio. Sem protecao, o cliente 42 é
            // excluido e voce nem viu.
            //
            // === COMO O TOKEN RESOLVE ===
            // Cada formulario nosso carrega um token secreto, que tambem vai em
            // um cookie. O site atacante NAO consegue ler nosso cookie (a regra
            // de "same-origin" do navegador impede), entao nao tem como montar o
            // campo escondido com o valor certo. A requisicao é recusada.
            //
            // === POR QUE GLOBAL E NAO ACTION POR ACTION? ===
            // Porque [ValidateAntiForgeryToken] em cada POST depende de alguem
            // LEMBRAR de colocar. Um esquecimento = uma porta aberta, e ninguem
            // percebe, porque a tela continua funcionando normalmente.
            //
            // Este filtro inverte o padrao: TODO POST é protegido por default.
            // Quem precisar de excecao tem que dizer isso explicitamente com
            // [DispensarAntiForgery] - e ai a excecao aparece na revisao de
            // codigo, que é onde ela deve ser discutida.
            //
            // Nas Views, o token é emitido por @Html.AntiForgeryToken() dentro
            // do formulario. Em chamadas AJAX, veja Scripts/app/comum.js.
            //
            // ATENCAO: isto vale para o MVC. A Web API (/api) usa JWT e NAO
            // precisa de anti-forgery - o motivo esta em TokenController.cs.
            filtros.Add(new ValidarAntiForgeryEmPostAttribute());
        }
    }
}
