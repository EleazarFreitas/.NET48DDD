using System.Web.Mvc;
using GestaoPedidos.Application.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Web.Models;

namespace GestaoPedidos.Web.Controllers
{
    /// <summary>
    /// ============================================================================
    /// CONTROLLER DE REFERENCIA DO PROJETO
    ///
    /// Se voce for criar um Controller novo, COPIE O PADRAO DESTE ARQUIVO.
    /// Ele demonstra praticamente tudo que um CRUD em MVC 5 precisa.
    /// ============================================================================
    ///
    /// === A RESPONSABILIDADE DE UM CONTROLLER (e so ela) ===
    ///   1. receber a requisicao e os parametros;
    ///   2. verificar se o formulario esta preenchido (ModelState);
    ///   3. traduzir ViewModel -> DTO;
    ///   4. CHAMAR o caso de uso;
    ///   5. escolher o que devolver: View, Redirect ou 404.
    ///
    /// === O QUE UM CONTROLLER NUNCA FAZ ===
    ///   - acessar o DbContext ou escrever consulta;
    ///   - conter regra de negocio ("if (cliente.Ativo)...");
    ///   - calcular valores de negocio;
    ///   - enviar e-mail, gravar arquivo, chamar servico externo.
    ///
    /// Se voce precisar de qualquer um desses, o lugar e o Application Service.
    ///
    /// === COMO SABER SE O CONTROLLER ESTA "GORDO"? ===
    /// Se uma action passa de ~15 linhas, ou se voce precisou de um "if" que fala
    /// de negocio, ele engordou. Note que nenhuma action abaixo tem try/catch:
    /// os erros sao tratados por Filtros/TratamentoDeErroFilter.cs.
    ///
    /// === FLUXO COMPLETO DE UMA REQUISICAO ===
    ///     Browser -> Route -> ESTE CONTROLLER -> IClienteAppServico
    ///             -> Cliente (Domain) -> IClienteRepositorio -> EF6 -> SQL Server
    ///             -> ClienteDto -> ViewModel -> Razor -> HTML -> Browser
    /// </summary>
    [Authorize] // <- AUTENTICACAO: so entra quem estiver logado. Sem role especifica:
                //    qualquer usuario autenticado (Vendedor ou Administrador) usa clientes.
    public class ClientesController : Controller
    {
        private readonly IClienteAppServico _clientes;

        /// <summary>
        /// O Controller depende da INTERFACE, nunca da classe concreta.
        ///
        /// Por que nao "new ClienteAppServico(...)" aqui?
        ///   - teriamos que construir a mao repositorio, DbContext, auditoria,
        ///     relogio e log - o Controller viraria uma fabrica;
        ///   - o Controller passaria a depender da Infrastructure;
        ///   - testar seria impossivel sem um banco de verdade.
        ///
        /// Quem entrega a implementacao e o Autofac
        /// (App_Start/ConfiguracaoDeDependencias.cs).
        /// </summary>
        public ClientesController(IClienteAppServico clientes)
        {
            _clientes = clientes;
        }

        /// <summary>
        /// GET /Clientes - listagem com busca, filtros e paginacao.
        ///
        /// Os parametros vem da URL por MODEL BINDING: em
        /// "/Clientes?termoDeBusca=padaria&pagina=2", o ASP.NET casa os nomes da
        /// query string com os nomes dos parametros do metodo, automaticamente.
        ///
        /// O valor padrao "pagina = 1" cobre o primeiro acesso, sem query string.
        ///
        /// === "tamanho" VEM DA URL. ISSO E SEGURO? ===
        ///
        /// E, por causa de Paginacao.NormalizarTamanhoEscolhido: ele so aceita
        /// 10, 25 ou 50 e devolve o padrao para qualquer outro valor. Um
        /// "?tamanho=999999" nao vira SELECT de um milhao de linhas - vira uma
        /// pagina de 25, sem erro e sem drama.
        ///
        /// O raciocinio que importa aqui: o problema nunca foi "o usuario
        /// escolher quantos itens ver" - isso e uma funcionalidade legitima. O
        /// problema e aceitar um NUMERO ARBITRARIO vindo de fora. Lista fechada
        /// resolve os dois: o usuario escolhe, e o que ele escolhe e sempre um
        /// dos valores que voce testou.
        /// </summary>
        public ActionResult Index(string termoDeBusca, string cidade, bool? apenasAtivos,
                                  int pagina = 1, int? tamanho = null)
        {
            var filtro = new FiltroDeClientes
            {
                TermoDeBusca = termoDeBusca,
                Cidade = cidade,
                ApenasAtivos = apenasAtivos,
                Pagina = pagina,
                TamanhoDaPagina = Paginacao.NormalizarTamanhoEscolhido(tamanho)
            };

            var resultado = _clientes.Listar(filtro);

            // A lista de cidades vem de UMA consulta "SELECT DISTINCT Cidade".
            // Ela alimenta o combo do filtro - veja ClienteRepositorio.ListarCidades.
            ViewBag.Cidades = _clientes.ListarCidades();

            return View(ClienteListaViewModel.De(resultado, filtro));
        }

        /// <summary>
        /// GET /Clientes/Detalhes/5
        ///
        /// O "int id" vem do SEGMENTO da rota ({controller}/{action}/{id}), nao
        /// da query string. Quem define isso e RouteConfig.cs.
        /// </summary>
        public ActionResult Detalhes(int id)
        {
            var cliente = _clientes.ObterPorId(id);

            // 404 quando nao existe. Nao redirecionamos para a listagem: o
            // navegador (e o Google, e o monitoramento) precisa saber que aquela
            // URL nao corresponde a nada. Redirecionar com status 200 mentiria
            // sobre o resultado.
            if (cliente == null) return HttpNotFound();

            return View(cliente);
        }

        /// <summary>GET /Clientes/Novo - apenas exibe o formulario vazio.</summary>
        public ActionResult Novo()
        {
            return View("Formulario", new ClienteFormViewModel());
        }

        /// <summary>
        /// POST /Clientes/Novo
        ///
        /// === PADRAO PRG (POST / REDIRECT / GET) ===
        /// Repare que, no sucesso, NAO devolvemos uma View: fazemos
        /// RedirectToAction. Isso e o padrao PRG e resolve um problema real:
        ///
        /// Sem ele, depois de salvar o usuario fica em uma URL de POST. Se ele
        /// apertar F5, o navegador pergunta "deseja reenviar o formulario?" e,
        /// se confirmar, O CLIENTE E CADASTRADO DE NOVO. O mesmo acontece ao
        /// clicar em "voltar".
        ///
        /// Com o redirect, a pagina final e um GET comum: F5 apenas recarrega a
        /// listagem, sem duplicar nada.
        ///
        /// REGRA: toda action de POST que altera dados termina em RedirectToAction
        /// no caminho de sucesso.
        /// </summary>
        [HttpPost]
        // O token anti-forgery e exigido GLOBALMENTE (veja App_Start/FilterConfig.cs),
        // entao nao e preciso repetir [ValidateAntiForgeryToken] em cada POST -
        // e nao ha risco de alguem esquecer.
        public ActionResult Novo(ClienteFormViewModel modelo)
        {
            // === ModelState: a validacao das DataAnnotations do ViewModel ===
            //
            // Ele diz se os campos obrigatorios vieram, se o tamanho bate, se o
            // e-mail tem formato de e-mail. NAO valida regra de negocio - isso e
            // do dominio.
            //
            // >>> ESQUECER ESTE "if" E UM DOS BUGS MAIS COMUNS DO MVC. <<<
            // Sem ele, a action segue com dados invalidos, o dominio lanca
            // excecao e o usuario recebe uma tela de erro em vez de um campo
            // marcado em vermelho.
            if (!ModelState.IsValid)
                // Devolvemos a MESMA View com o modelo preenchido, para o usuario
                // nao perder o que digitou. Devolver uma View vazia aqui e uma
                // crueldade comum em formularios grandes.
                return View("Formulario", modelo);

            var id = _clientes.Criar(modelo.ParaDadosDoCliente());

            // TempData sobrevive ao redirecionamento (ViewBag nao sobreviveria).
            // O _Layout exibe esta mensagem como um alerta verde.
            TempData["MensagemDeSucesso"] = "Cliente cadastrado com sucesso.";

            return RedirectToAction("Detalhes", new { id });
        }

        public ActionResult Editar(int id)
        {
            var cliente = _clientes.ObterPorId(id);

            if (cliente == null) return HttpNotFound();

            return View("Formulario", ClienteFormViewModel.De(cliente));
        }

        [HttpPost]
        public ActionResult Editar(int id, ClienteFormViewModel modelo)
        {
            if (!ModelState.IsValid)
            {
                // Garantimos o Id vindo da ROTA, e nao do formulario.
                //
                // Por que isso importa? Porque o Id do formulario e um campo
                // escondido e campo escondido e controlado pelo usuario. Sem esta
                // linha, alguem poderia abrir a edicao do cliente 5 e enviar
                // Id=9 no corpo, alterando outro registro.
                modelo.Id = id;
                return View("Formulario", modelo);
            }

            _clientes.Atualizar(id, modelo.ParaDadosDoCliente());

            TempData["MensagemDeSucesso"] = "Cliente atualizado com sucesso.";

            return RedirectToAction("Detalhes", new { id });
        }

        /// <summary>
        /// POST /Clientes/Inativar/5
        ///
        /// === POR QUE POST E NAO GET? ===
        /// Porque esta action ALTERA DADOS. Se fosse GET, bastaria um
        /// <img src="/Clientes/Inativar/5"> em qualquer pagina (ou um rastreador
        /// de links) para inativar clientes sem ninguem clicar em nada.
        ///
        /// REGRA UNIVERSAL: GET le, POST/PUT/DELETE alteram. Sempre.
        ///
        /// Na View, isso vira um formulario com um botao (veja Index.cshtml),
        /// e nao um link.
        /// </summary>
        [HttpPost]
        public ActionResult Inativar(int id)
        {
            _clientes.Inativar(id);

            TempData["MensagemDeSucesso"] = "Cliente inativado.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        public ActionResult Reativar(int id)
        {
            _clientes.Reativar(id);

            TempData["MensagemDeSucesso"] = "Cliente reativado.";

            return RedirectToAction("Index");
        }

        /// <summary>
        /// GET /Clientes/Buscar?termo=xxx - usada pelo autocomplete da tela de
        /// pedidos (chamada por AJAX, veja Scripts/app/pedidos.js).
        ///
        /// === JsonRequestBehavior.AllowGet - ENTENDA ANTES DE USAR ===
        /// Por padrao o MVC RECUSA devolver JSON em um GET. O motivo historico e
        /// um ataque chamado JSON hijacking, em que outro site incluia a URL com
        /// <script src="..."> e lia os dados.
        ///
        /// Navegadores modernos ja nao permitem isso, e aqui os dados sao apenas
        /// id e nome de clientes para um usuario JA AUTENTICADO. Por isso e
        /// aceitavel.
        ///
        /// NUNCA use AllowGet para devolver dado sensivel (documento, dados
        /// bancarios, lista completa de usuarios). Nesse caso, use POST.
        /// </summary>
        public JsonResult Buscar(string termo)
        {
            var filtro = new FiltroDeClientes
            {
                TermoDeBusca = termo,
                ApenasAtivos = true,   // nao faz sentido vender para inativo
                TamanhoDaPagina = 10   // autocomplete nao precisa de mais que isso
            };

            var resultado = _clientes.Listar(filtro);

            // Projetamos apenas o necessario. Devolver o ClienteDto inteiro
            // exporia documento, telefone e endereco em um endpoint que so
            // precisa preencher um campo de busca. Envie o minimo, sempre.
            var itens = System.Linq.Enumerable.Select(resultado.Itens,
                c => new { id = c.Id, texto = c.Nome, documento = c.DocumentoFormatado });

            return Json(itens, JsonRequestBehavior.AllowGet);
        }

    }
}
