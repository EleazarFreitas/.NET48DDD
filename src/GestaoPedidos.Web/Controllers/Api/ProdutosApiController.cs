using System.Net;
using System.Web.Http;
using GestaoPedidos.Application.Produtos;

namespace GestaoPedidos.Web.Controllers.Api
{
    /// <summary>
    /// ============================================================================
    /// API REST DE PRODUTOS - demonstra os codigos HTTP e o uso correto dos verbos
    /// ============================================================================
    ///
    /// Autenticacao: JWT (header Authorization: Bearer SEU_TOKEN).
    /// Obtenha o token em POST /api/token.
    ///
    /// === VERBOS E O QUE CADA UM SIGNIFICA ===
    ///   GET    - le. Nao altera nada. Pode ser repetido a vontade.
    ///   POST   - cria. Repetir cria DE NOVO (nao e idempotente).
    ///   PUT    - substitui por completo. Repetir com o mesmo corpo da o mesmo
    ///            resultado (e idempotente).
    ///   DELETE - remove. Idempotente: apagar duas vezes deixa igualmente apagado.
    ///
    /// === OS CODIGOS DE STATUS QUE VOCE PRECISA CONHECER ===
    ///
    ///   200 OK        - deu certo e estou devolvendo dados (GET, PUT).
    ///   201 Created   - criei o recurso. Vem com o header Location apontando
    ///                   para ele. Use em POST de criacao.
    ///   204 No Content- deu certo e nao ha nada para devolver (DELETE).
    ///
    ///   400 Bad Request - VOCE errou a requisicao (campo faltando, tipo errado).
    ///   401 Unauthorized- nao sei quem voce e. Faca login / mande o token.
    ///   403 Forbidden   - sei quem voce e, mas voce nao tem permissao.
    ///                     >>> 401 e 403 sao trocados o tempo todo. Decore:
    ///                     >>> 401 = quem e voce?   403 = voce nao pode.
    ///   404 Not Found   - o recurso nao existe.
    ///   409 Conflict    - conflito com o estado atual (SKU ja cadastrado).
    ///   422             - existe, mas nao vamos usar; 400 cobre bem o caso.
    ///
    ///   500 Internal Server Error - NOS erramos. Sempre acompanhado de log.
    ///                     Nunca devolva 500 por erro do cliente: isso polui o
    ///                     monitoramento e esconde os problemas de verdade.
    ///
    /// REGRA DE OURO: erro do cliente = familia 4xx. Erro nosso = familia 5xx.
    /// </summary>
    [Authorize]  // exige JWT valido em TODAS as actions deste controller
    [RoutePrefix("api/produtos")]
    public class ProdutosApiController : ApiController
    {
        private readonly IProdutoAppServico _produtos;

        // Mesmo Application Service usado pelo ProdutosController do MVC.
        //
        // >>> Este e um dos pontos mais importantes da arquitetura em camadas. <<<
        // A regra de negocio foi escrita UMA vez e serve as duas interfaces. Se a
        // logica estivesse dentro do Controller MVC, seria preciso copiar tudo
        // para ca - e as duas copias divergiriam na primeira manutencao.
        public ProdutosApiController(IProdutoAppServico produtos)
        {
            _produtos = produtos;
        }

        /// <summary>
        /// GET /api/produtos?termoDeBusca=note&pagina=1
        /// 200 OK sempre - lista vazia ainda e uma resposta valida.
        ///
        /// ATENCAO: nao existe endpoint "traga todos os produtos" sem paginacao.
        /// Isso e proposital: um GET que devolve a tabela inteira e uma bomba-
        /// relogio que explode quando a base cresce.
        /// </summary>
        [HttpGet]
        [Route("")]
        public IHttpActionResult Listar(string termoDeBusca = null, int? categoriaId = null, int pagina = 1)
        {
            var resultado = _produtos.Listar(new FiltroDeProdutos
            {
                TermoDeBusca = termoDeBusca,
                CategoriaId = categoriaId,
                ApenasAtivos = true,
                Pagina = pagina
            });

            return Ok(new
            {
                itens = resultado.Itens,
                pagina = resultado.PaginaAtual,
                totalDePaginas = resultado.TotalDePaginas,
                totalDeItens = resultado.TotalDeItens
            });
        }

        /// <summary>
        /// GET /api/produtos/5
        /// 200 OK | 404 Not Found
        /// </summary>
        [HttpGet]
        [Route("{id:int}", Name = "ObterProduto")]
        public IHttpActionResult Obter(int id)
        {
            var produto = _produtos.ObterPorId(id);

            // NotFound() = 404. Nao devolva 200 com corpo nulo: o cliente teria
            // que inspecionar o corpo para descobrir que nao achou nada, quando o
            // proprio protocolo HTTP ja tem um jeito de dizer isso.
            if (produto == null) return NotFound();

            return Ok(produto);
        }

        /// <summary>
        /// POST /api/produtos
        /// 201 Created | 400 Bad Request | 401 | 403 | 409 Conflict
        ///
        /// Restrito a Administrador: alterar o catalogo e operacao sensivel.
        /// Um Vendedor com token valido recebe 403 aqui - autenticado, porem
        /// nao autorizado.
        /// </summary>
        [HttpPost]
        [Route("")]
        [Authorize(Roles = "Administrador")]
        public IHttpActionResult Criar(ProdutoApiModel modelo)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var id = _produtos.Criar(modelo.ParaDados());

            var produto = _produtos.ObterPorId(id);

            // 201 Created + header Location com a URL do recurso recem-criado.
            // E o que diferencia uma API bem feita de uma que so devolve 200 para
            // tudo: o cliente recebe o endereco do que acabou de criar, sem
            // precisar adivinhar como montar a URL.
            //
            // Se o SKU ja existir, o servico lanca ExcecaoDeDominio e o
            // TratamentoDeErroApiFilter converte em 409 Conflict.
            return Created(Url.Link("ObterProduto", new { id }), produto);
        }

        /// <summary>
        /// PUT /api/produtos/5
        /// 200 OK | 400 | 404 | 409
        /// </summary>
        [HttpPut]
        [Route("{id:int}")]
        [Authorize(Roles = "Administrador")]
        public IHttpActionResult Atualizar(int id, ProdutoApiModel modelo)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            if (_produtos.ObterPorId(id) == null) return NotFound();

            _produtos.Atualizar(id, modelo.ParaDados());

            return Ok(_produtos.ObterPorId(id));
        }

        /// <summary>
        /// DELETE /api/produtos/5
        /// 204 No Content | 404
        ///
        /// Aqui DELETE faz INATIVACAO, e nao exclusao fisica - produto vendido
        /// aparece em pedidos historicos e nao pode sumir do banco.
        ///
        /// Isso e aceitavel e comum: para o cliente da API, o recurso deixou de
        /// estar disponivel, que e a semantica esperada. O importante e que o
        /// comportamento esteja DOCUMENTADO, como esta aqui.
        /// </summary>
        [HttpDelete]
        [Route("{id:int}")]
        [Authorize(Roles = "Administrador")]
        public IHttpActionResult Inativar(int id)
        {
            if (_produtos.ObterPorId(id) == null) return NotFound();

            _produtos.Inativar(id);

            // 204: sucesso, sem corpo. Devolver um JSON {"sucesso": true} aqui
            // seria redundante - o proprio status ja disse isso.
            return StatusCode(HttpStatusCode.NoContent);
        }
    }

    /// <summary>
    /// Modelo de ENTRADA da API.
    ///
    /// Separado do ViewModel do MVC de proposito: o formulario da tela tem campo
    /// de upload (HttpPostedFileBase), que nao faz sentido em JSON. Se
    /// compartilhassem a mesma classe, uma mudanca na tela quebraria o contrato
    /// publico da API - e clientes externos nao se atualizam junto com voce.
    /// </summary>
    public class ProdutoApiModel
    {
        [System.ComponentModel.DataAnnotations.Required]
        [System.ComponentModel.DataAnnotations.StringLength(150)]
        public string Nome { get; set; }

        [System.ComponentModel.DataAnnotations.Required]
        [System.ComponentModel.DataAnnotations.StringLength(30)]
        public string Sku { get; set; }

        [System.ComponentModel.DataAnnotations.StringLength(1000)]
        public string Descricao { get; set; }

        [System.ComponentModel.DataAnnotations.Range(0.01, 9999999)]
        public decimal Preco { get; set; }

        [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)]
        public int CategoriaId { get; set; }

        [System.ComponentModel.DataAnnotations.Range(0, int.MaxValue)]
        public int QuantidadeEmEstoque { get; set; }

        public DadosDoProduto ParaDados()
        {
            return new DadosDoProduto
            {
                Nome = Nome,
                Sku = Sku,
                Descricao = Descricao,
                Preco = Preco,
                CategoriaId = CategoriaId,
                QuantidadeEmEstoque = QuantidadeEmEstoque
                // Imagem fica null: upload por JSON exigiria base64 (que inflaria
                // o corpo em 33%) ou multipart. Fora do escopo desta demonstracao.
            };
        }
    }
}
