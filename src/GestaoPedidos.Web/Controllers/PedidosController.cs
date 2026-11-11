using System;
using System.Linq;
using System.Web.Mvc;
using GestaoPedidos.Application.Pedidos;
using GestaoPedidos.Application.Produtos;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.Web.Models;

namespace GestaoPedidos.Web.Controllers
{
    /// <summary>
    /// Pedidos - o fluxo mais rico do sistema.
    ///
    ///     Criar (rascunho) -> Adicionar itens -> Finalizar (baixa estoque)
    ///                      -> Confirmar pagamento -> Enviar -> Entregar
    ///                      -> (ou Cancelar, repondo o estoque)
    ///
    /// Mesmo sendo o fluxo mais complexo, o Controller continua FINO: cada action
    /// tem poucas linhas e apenas delega. Toda a regra (o que pode em cada
    /// status, estoque, transacao, concorrencia) esta no dominio e no
    /// PedidoAppServico. Compare este arquivo com PedidoAppServico.cs e veja a
    /// diferenca de densidade - e proposital.
    /// </summary>
    [Authorize]
    public class PedidosController : Controller
    {
        private readonly IPedidoAppServico _pedidos;
        private readonly IProdutoAppServico _produtos;

        /// <summary>
        /// Repare que este Controller NAO depende mais de IClienteAppServico.
        ///
        /// Ele dependia por um unico motivo: montar um combo com ate 100
        /// clientes na tela de novo pedido. Trocado o combo pelo autocomplete
        /// (que chama /Clientes/Buscar por AJAX), a dependencia sumiu junto.
        ///
        /// Vale reparar no sinal: uma dependencia que existe so para preencher
        /// um controle de tela costuma indicar que a tela esta resolvendo do
        /// jeito errado. A lista de parametros do construtor e um termometro
        /// barato de acoplamento - use-o.
        /// </summary>
        public PedidosController(IPedidoAppServico pedidos, IProdutoAppServico produtos)
        {
            _pedidos = pedidos;
            _produtos = produtos;
        }

        /// <summary>
        /// GET /Pedidos - listagem com busca, filtros e paginacao.
        ///
        /// === POR QUE O "tamanho" PODE VIR DA URL AQUI? ===
        /// Porque ele passa por Paginacao.NormalizarTamanhoEscolhido, que so
        /// aceita 10, 25 ou 50 e devolve o padrao para qualquer outra coisa.
        /// Um "?tamanho=999999" nao vira um SELECT de um milhao de linhas: vira
        /// uma pagina de 25.
        ///
        /// Sao DUAS defesas em camadas - a lista fechada ali e o limite de 100
        /// dentro do construtor de Paginacao. A segunda existe porque um dia
        /// alguem cria um caminho novo e esquece da primeira.
        /// </summary>
        public ActionResult Index(string termoDeBusca, int? clienteId, int? status,
                                  DateTime? dataInicial, DateTime? dataFinal,
                                  int pagina = 1, int? tamanho = null)
        {
            var filtro = new FiltroDePedidos
            {
                TermoDeBusca = termoDeBusca,
                ClienteId = clienteId,

                // O status vem como int da query string. O cast para o enum e
                // seguro: um valor invalido simplesmente nao encontra pedidos.
                Status = status.HasValue ? (StatusDoPedido?)status.Value : null,
                DataInicial = dataInicial,
                DataFinal = dataFinal,
                Pagina = pagina,
                TamanhoDaPagina = Paginacao.NormalizarTamanhoEscolhido(tamanho)
            };

            return View(PedidoListaViewModel.De(_pedidos.Listar(filtro), filtro));
        }

        public ActionResult Detalhes(int id)
        {
            var pedido = _pedidos.ObterPorId(id);

            if (pedido == null) return HttpNotFound();

            // Lista de produtos para o combo "adicionar item". So carregamos
            // quando o pedido ainda pode ser editado - nao faz sentido gastar
            // uma consulta para montar um combo que a tela nao vai mostrar.
            //
            // >>> LISTAR *DISPONIVEIS PARA VENDA*, E NAO *ATIVOS*. <<<
            //
            // Antes este combo usava ListarAtivos(), e o efeito era um caminho
            // sem saida: produtos zerados apareciam, o usuario montava o pedido
            // inteiro e so descobria o problema ao clicar em "Finalizar", quando
            // ReservaDeEstoque recusava a operacao. O sistema estava CORRETO (o
            // estoque nunca ficou negativo) e, ainda assim, inutilizavel.
            //
            // A regra "o que pode ser oferecido" mora em
            // Produto.DisponivelParaVenda() - nao neste Controller e nao na
            // View. Leia o comentario de la para entender por que.
            //
            // O texto de cada opcao mostra o estoque restante, para o usuario
            // conhecer o limite ANTES de digitar a quantidade. Informacao que
            // evita um erro vale mais que a mensagem de erro mais bem escrita.
            if (pedido.PodeSerEditado)
            {
                var disponiveis = _produtos.ListarDisponiveisParaVenda()
                    .Select(p => new
                    {
                        p.Id,
                        Descricao = string.Format("{0} - {1} ({2} em estoque)",
                                                  p.Nome, p.PrecoFormatado, p.QuantidadeEmEstoque)
                    })
                    .ToList();

                ViewBag.Produtos = new SelectList(disponiveis, "Id", "Descricao");
            }

            return View(pedido);
        }

        public ActionResult Novo()
        {
            return View(new NovoPedidoViewModel());
        }

        /// <summary>
        /// POST /Pedidos/Novo
        ///
        /// Repare que nao existe mais nenhum CarregarClientes() aqui. O cliente
        /// e escolhido por um campo de autocomplete que busca sob demanda
        /// (Scripts/app/pedidos.js -> GET /Clientes/Buscar), entao nao ha lista
        /// para reconstruir quando a validacao falha - que era, ate aqui, um dos
        /// esquecimentos mais faceis de cometer em formulario MVC.
        ///
        /// Menos estado para reconstruir, menos chance de esquecer.
        /// </summary>
        [HttpPost]
        public ActionResult Novo(NovoPedidoViewModel modelo)
        {
            if (!ModelState.IsValid)
                return View(modelo);

            var id = _pedidos.Criar(modelo.ParaNovoPedido());

            TempData["MensagemDeSucesso"] = "Pedido criado. Adicione os itens.";

            return RedirectToAction("Detalhes", new { id });
        }

        [HttpPost]
        public ActionResult AdicionarItem(int id, int produtoId, int quantidade)
        {
            _pedidos.AdicionarItem(id, produtoId, quantidade);

            return RedirectToAction("Detalhes", new { id });
        }

        [HttpPost]
        public ActionResult AlterarQuantidade(int id, int produtoId, int quantidade)
        {
            _pedidos.AlterarQuantidadeDoItem(id, produtoId, quantidade);

            return RedirectToAction("Detalhes", new { id });
        }

        [HttpPost]
        public ActionResult RemoverItem(int id, int produtoId)
        {
            _pedidos.RemoverItem(id, produtoId);

            return RedirectToAction("Detalhes", new { id });
        }

        /// <summary>
        /// Finalizar baixa o estoque de todos os itens, em uma transacao.
        ///
        /// Se faltar estoque, o PedidoAppServico lanca ExcecaoDeDominio e o
        /// TratamentoDeErroFilter transforma isso na mensagem vermelha da tela.
        /// Por isso NAO ha try/catch aqui: seria ruido repetido em toda action.
        /// </summary>
        [HttpPost]
        public ActionResult Finalizar(int id)
        {
            _pedidos.Finalizar(id);

            TempData["MensagemDeSucesso"] = "Pedido finalizado. Aguardando pagamento.";

            return RedirectToAction("Detalhes", new { id });
        }

        [HttpPost]
        public ActionResult ConfirmarPagamento(int id, FormaDePagamento forma)
        {
            _pedidos.ConfirmarPagamento(id, forma);

            TempData["MensagemDeSucesso"] = "Pagamento confirmado.";

            return RedirectToAction("Detalhes", new { id });
        }

        [HttpPost]
        public ActionResult MarcarComoEnviado(int id)
        {
            _pedidos.MarcarComoEnviado(id);

            TempData["MensagemDeSucesso"] = "Pedido marcado como enviado.";

            return RedirectToAction("Detalhes", new { id });
        }

        [HttpPost]
        public ActionResult MarcarComoEntregue(int id)
        {
            _pedidos.MarcarComoEntregue(id);

            TempData["MensagemDeSucesso"] = "Pedido marcado como entregue.";

            return RedirectToAction("Detalhes", new { id });
        }

        [HttpPost]
        public ActionResult Cancelar(int id, string motivo)
        {
            _pedidos.Cancelar(id, motivo);

            TempData["MensagemDeSucesso"] = "Pedido cancelado.";

            return RedirectToAction("Detalhes", new { id });
        }

        /// <summary>
        /// GET /Pedidos/AlterarEntrega/5 - formulario do endereco de entrega.
        ///
        /// === POR QUE UMA TELA PROPRIA, E NAO UM MODAL COMO O CANCELAMENTO? ===
        /// Porque sao sete campos com validacao, e nao um campo de texto livre.
        /// Modal e otimo para uma pergunta; formulario com validacao dentro de
        /// modal vira um lugar onde as mensagens de erro se perdem atras do
        /// overlay. A regra pratica: se o erro precisa ser lido com calma, ele
        /// merece uma pagina.
        /// </summary>
        public ActionResult AlterarEntrega(int id)
        {
            var pedido = _pedidos.ObterPorId(id);

            if (pedido == null) return HttpNotFound();

            // O formulario nasce VAZIO de proposito, e nao preenchido com o
            // endereco atual. Quem chega aqui quer trocar o endereco - e um
            // endereco novo digitado por cima de outro e a receita para o
            // "editei a rua e esqueci de trocar a cidade".
            //
            // O endereco atual aparece na tela como texto, para conferencia.
            return View(new AlterarEntregaViewModel
            {
                PedidoId = pedido.Id,
                NumeroDoPedido = pedido.Numero
            });
        }

        [HttpPost]
        public ActionResult AlterarEntrega(int id, AlterarEntregaViewModel modelo)
        {
            if (!ModelState.IsValid)
            {
                // Id e numero vem da ROTA, nunca do formulario - campo escondido
                // e controlado por quem envia a requisicao. O mesmo cuidado de
                // ClientesController.Editar.
                modelo.PedidoId = id;

                var pedido = _pedidos.ObterPorId(id);
                modelo.NumeroDoPedido = pedido == null ? null : pedido.Numero;

                return View(modelo);
            }

            _pedidos.AlterarEnderecoDeEntrega(id, modelo.ParaDadosInformados());

            TempData["MensagemDeSucesso"] = "Endereco de entrega atualizado.";

            return RedirectToAction("Detalhes", new { id });
        }
    }
}
