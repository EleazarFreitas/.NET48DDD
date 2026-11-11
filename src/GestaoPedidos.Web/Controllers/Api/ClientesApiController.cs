using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Web.Http;
using GestaoPedidos.Application.Clientes;

namespace GestaoPedidos.Web.Controllers.Api
{
    /// <summary>
    /// ============================================================================
    /// API REST DE CLIENTES
    /// ============================================================================
    ///
    /// Autenticacao: JWT (header Authorization: Bearer SEU_TOKEN).
    /// Obtenha o token em POST /api/token.
    ///
    /// === O PONTO MAIS IMPORTANTE DESTE ARQUIVO ===
    ///
    /// Ele nao tem UMA LINHA de regra de negocio. Nao valida CPF, nao verifica
    /// duplicidade, nao decide se cliente inativo pode comprar. Tudo isso ja
    /// existe em IClienteAppServico - o MESMO servico que ClientesController
    /// (MVC) usa para desenhar as telas.
    ///
    /// Compare os dois arquivos lado a lado. O que muda entre eles:
    ///
    ///     ClientesController (MVC)        ClientesApiController (Web API)
    ///     ------------------------------  --------------------------------
    ///     ViewModel com [Display]         Modelo de entrada sem rotulos
    ///     ModelState -> View com erro     ModelState -> 400 + ModelState
    ///     RedirectToAction (padrao PRG)   201 Created + header Location
    ///     HttpNotFound()                  NotFound()
    ///     TempData com mensagem verde     nada (o status ja disse tudo)
    ///
    /// Ou seja: muda a APRESENTACAO, nada mais. Se a regra "nao existem dois
    /// clientes com o mesmo CPF" estivesse dentro do Controller MVC, ela teria
    /// que ser copiada para ca - e as duas copias divergiriam na primeira
    /// manutencao, com a API aceitando o que a tela recusa.
    ///
    /// === TRADUCAO DE ERRO PARA STATUS ===
    ///
    /// Repare que nao ha try/catch em action nenhuma. As excecoes de dominio sao
    /// traduzidas por Filtros/TratamentoDeErroApiFilter.cs, POR TIPO:
    ///
    ///     ExcecaoDeRegistroNaoEncontrado -> 404
    ///     ExcecaoDeRegistroDuplicado     -> 409
    ///     ExcecaoDeDominio (as demais)   -> 400
    ///
    /// Entao "CPF ja cadastrado" vira 409 sem que este arquivo saiba disso.
    /// </summary>
    [Authorize]
    [RoutePrefix("api/clientes")]
    public class ClientesApiController : ApiController
    {
        private readonly IClienteAppServico _clientes;

        public ClientesApiController(IClienteAppServico clientes)
        {
            _clientes = clientes;
        }

        /// <summary>
        /// GET /api/clientes?termoDeBusca=padaria&amp;cidade=Curitiba&amp;pagina=1
        /// 200 OK sempre - lista vazia ainda e uma resposta valida.
        ///
        /// Nao existe endpoint "traga todos os clientes" sem paginacao, e isso e
        /// proposital: um GET que devolve a tabela inteira e uma bomba-relogio
        /// que explode quando a base cresce.
        ///
        /// O envelope (itens + pagina + totais) e o mesmo de /api/produtos. Um
        /// cliente de API que aprendeu a ler uma listagem sabe ler todas -
        /// consistencia de contrato vale mais que criatividade por endpoint.
        /// </summary>
        [HttpGet]
        [Route("")]
        public IHttpActionResult Listar(string termoDeBusca = null, string cidade = null,
                                        bool? apenasAtivos = null, int pagina = 1)
        {
            var resultado = _clientes.Listar(new FiltroDeClientes
            {
                TermoDeBusca = termoDeBusca,
                Cidade = cidade,
                ApenasAtivos = apenasAtivos,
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
        /// GET /api/clientes/5
        /// 200 OK | 404 Not Found
        /// </summary>
        [HttpGet]
        [Route("{id:int}", Name = "ObterCliente")]
        public IHttpActionResult Obter(int id)
        {
            var cliente = _clientes.ObterPorId(id);

            // 404, e nao 200 com corpo nulo: o cliente da API teria que
            // inspecionar o corpo para descobrir que nao achou nada, quando o
            // proprio protocolo ja tem um jeito de dizer isso.
            if (cliente == null) return NotFound();

            return Ok(cliente);
        }

        /// <summary>
        /// POST /api/clientes
        /// 201 Created | 400 Bad Request | 401 | 409 Conflict
        ///
        /// === POR QUE ESTE NAO EXIGE Administrador, E O DE PRODUTOS EXIGE? ===
        ///
        /// Porque as telas tambem nao exigem: qualquer usuario autenticado
        /// cadastra cliente, mas so o Administrador mexe no catalogo de produtos
        /// (que define preco e, portanto, receita).
        ///
        /// >>> A AUTORIZACAO DA API TEM QUE ESPELHAR A DAS TELAS. <<<
        /// Quando as duas divergem, a API vira o caminho mais facil para fazer o
        /// que a tela nao deixa - e ninguem percebe, porque quem revisa a tela
        /// nao abre este arquivo.
        /// </summary>
        [HttpPost]
        [Route("")]
        public IHttpActionResult Criar(ClienteApiModel modelo)
        {
            // Sem este if, um corpo JSON vazio chegaria ao caso de uso como
            // campos nulos e o erro viria do dominio, com mensagem escrita para
            // o usuario final. 400 + ModelState diz QUAL campo falta.
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var id = _clientes.Criar(modelo.ParaDados());

            // 201 Created + header Location com a URL do recurso recem-criado.
            // E o que diferencia uma API bem feita de uma que devolve 200 para
            // tudo: o cliente recebe o endereco do que acabou de criar, sem
            // precisar adivinhar como montar a URL.
            return Created(Url.Link("ObterCliente", new { id }), _clientes.ObterPorId(id));
        }

        /// <summary>
        /// PUT /api/clientes/5
        /// 200 OK | 400 | 404 | 409
        ///
        /// PUT substitui o recurso por completo - entao o corpo traz TODOS os
        /// campos, mesmo os que nao mudaram. Quem quer alterar so um campo
        /// precisaria de PATCH, que este projeto nao implementa: PATCH exige
        /// distinguir "campo ausente" de "campo enviado como null", e em JSON
        /// isso da trabalho de verdade (JSON Patch, JSON Merge Patch).
        ///
        /// Nao implementar e uma decisao legitima. Implementar pela metade - um
        /// PATCH que ignora nulos e nao deixa limpar campo nenhum - nao e.
        /// </summary>
        [HttpPut]
        [Route("{id:int}")]
        public IHttpActionResult Atualizar(int id, ClienteApiModel modelo)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            // O 404 e conferido AQUI, antes de chamar Atualizar, para a resposta
            // ser 404 e nao 400. O caso de uso lanca
            // ExcecaoDeRegistroNaoEncontrado, que o filtro tambem traduziria em
            // 404 - entao esta linha e redundante? E, e fica de proposito:
            // depender do tipo da excecao para distinguir "nao existe" de
            // "dados invalidos" funciona, mas a leitura do codigo fica mais
            // clara com a verificacao explicita no lugar onde o leitor procura.
            if (_clientes.ObterPorId(id) == null) return NotFound();

            _clientes.Atualizar(id, modelo.ParaDados());

            return Ok(_clientes.ObterPorId(id));
        }

        /// <summary>
        /// DELETE /api/clientes/5
        /// 204 No Content | 404
        ///
        /// Aqui DELETE faz INATIVACAO, e nao exclusao fisica - o cliente aparece
        /// em pedidos historicos e nao pode sumir do banco (a FK nem deixaria).
        ///
        /// Isso e aceitavel e comum: para quem consome a API, o recurso deixou
        /// de estar disponivel, que e a semantica esperada. O que nao pode
        /// faltar e o comportamento estar DOCUMENTADO, como esta aqui.
        ///
        /// Para desfazer, use PUT /api/clientes/5/reativacao - DELETE e
        /// idempotente, mas nao tem um "anti-DELETE" no vocabulario do HTTP.
        /// </summary>
        [HttpDelete]
        [Route("{id:int}")]
        public IHttpActionResult Inativar(int id)
        {
            if (_clientes.ObterPorId(id) == null) return NotFound();

            _clientes.Inativar(id);

            // 204: sucesso, sem corpo. Um JSON {"sucesso": true} aqui seria
            // redundante - o proprio status ja disse isso.
            return StatusCode(HttpStatusCode.NoContent);
        }

        /// <summary>
        /// PUT /api/clientes/5/reativacao
        /// 204 No Content | 404
        ///
        /// === POR QUE UM SUB-RECURSO, E NAO POST /api/clientes/5/reativar? ===
        ///
        /// Porque "reativar" e um VERBO, e URL de REST nomeia COISAS. Modelando
        /// a reativacao como um sub-recurso ("a reativacao deste cliente"), o
        /// verbo volta para onde ele mora: o metodo HTTP.
        ///
        /// PUT e o verbo certo aqui por ser IDEMPOTENTE - reativar duas vezes
        /// deixa igualmente reativado. Com POST, um cliente que reenvia por
        /// timeout nao sabe se a segunda chamada teve efeito.
        ///
        /// E vale dizer: "/clientes/5/reativar" com POST nao e um erro grave, e
        /// muitas APIs boas fazem assim. O que importa e escolher um padrao e
        /// segui-lo no sistema inteiro.
        /// </summary>
        [HttpPut]
        [Route("{id:int}/reativacao")]
        public IHttpActionResult Reativar(int id)
        {
            if (_clientes.ObterPorId(id) == null) return NotFound();

            _clientes.Reativar(id);

            return StatusCode(HttpStatusCode.NoContent);
        }
    }

    /// <summary>
    /// Modelo de ENTRADA da API de clientes.
    ///
    /// === POR QUE NAO REAPROVEITAR O ClienteFormViewModel DO MVC? ===
    ///
    /// Porque eles respondem a perguntas diferentes. O ViewModel carrega
    /// [Display(Name = "CPF / CNPJ")] e mensagens em portugues escritas para
    /// aparecer embaixo de um campo. Um consumidor de API nao tem campo, nao
    /// tem tela e pode nem falar portugues.
    ///
    /// Pior: compartilhando a classe, mudar um rotulo de tela alteraria o
    /// contrato publico da API - e clientes externos nao se atualizam junto com
    /// voce.
    ///
    /// === E POR QUE NAO RECEBER O DadosDoCliente DIRETO? ===
    ///
    /// Porque DadosDoCliente e um DTO interno: ele existe para atravessar a
    /// fronteira Web -> Application. Expo-lo como contrato publico amarraria uma
    /// decisao de arquitetura interna ao que clientes externos consomem, e uma
    /// refatoracao interna viraria mudanca quebrante para eles.
    ///
    /// Uma classe a mais, uma conversao explicita, e as duas coisas podem
    /// evoluir separadamente. E o mesmo motivo pelo qual existe ViewModel.
    /// </summary>
    public class ClienteApiModel
    {
        [Required]
        [StringLength(150, MinimumLength = 3)]
        public string Nome { get; set; }

        [Required]
        [EmailAddress]
        [StringLength(160)]
        public string Email { get; set; }

        /// <summary>
        /// CPF ou CNPJ, com ou sem mascara.
        ///
        /// A unica validacao aqui e [Required]. O digito verificador NAO e
        /// conferido nesta classe de proposito: essa regra vive no Value Object
        /// Documento, no dominio, e vale para TODA porta de entrada - tela, API,
        /// importacao, seed. Repetir a validacao aqui criaria uma segunda
        /// verdade, que um dia discordaria da primeira.
        /// </summary>
        [Required]
        public string Documento { get; set; }

        [StringLength(20)]
        public string Telefone { get; set; }

        [Required]
        [StringLength(200)]
        public string Logradouro { get; set; }

        [Required]
        [StringLength(20)]
        public string NumeroDoEndereco { get; set; }

        [StringLength(100)]
        public string Complemento { get; set; }

        [Required]
        [StringLength(100)]
        public string Bairro { get; set; }

        [Required]
        [StringLength(100)]
        public string Cidade { get; set; }

        [Required]
        [StringLength(2, MinimumLength = 2)]
        public string Uf { get; set; }

        [Required]
        public string Cep { get; set; }

        public DadosDoCliente ParaDados()
        {
            return new DadosDoCliente
            {
                Nome = Nome,
                Email = Email,
                Documento = Documento,
                Telefone = Telefone,
                Logradouro = Logradouro,
                NumeroDoEndereco = NumeroDoEndereco,
                Complemento = Complemento,
                Bairro = Bairro,
                Cidade = Cidade,
                Uf = Uf,
                Cep = Cep
            };
        }
    }
}
