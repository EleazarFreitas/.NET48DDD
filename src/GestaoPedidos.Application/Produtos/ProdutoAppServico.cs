using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Auditoria;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Produtos;

namespace GestaoPedidos.Application.Produtos
{
    public class DadosDoProduto
    {
        public string Nome { get; set; }
        public string Sku { get; set; }
        public string Descricao { get; set; }
        public decimal Preco { get; set; }
        public int CategoriaId { get; set; }
        public int QuantidadeEmEstoque { get; set; }

        /// <summary>
        /// Nulo quando o usuario nao enviou imagem nova. Nesse caso a imagem
        /// existente e mantida - um erro comum de CRUD e apagar a imagem antiga
        /// so porque o campo de upload veio vazio no POST de edicao.
        /// </summary>
        public ArquivoParaUpload Imagem { get; set; }
    }

    public class ProdutoDto
    {
        public int Id { get; set; }
        public string Nome { get; set; }
        public string Sku { get; set; }
        public string Descricao { get; set; }
        public decimal Preco { get; set; }
        public string PrecoFormatado { get; set; }
        public int CategoriaId { get; set; }
        public string NomeDaCategoria { get; set; }
        public int QuantidadeEmEstoque { get; set; }
        public bool Ativo { get; set; }
        public string NomeDoArquivoDeImagem { get; set; }
        public string UrlDaImagem { get; set; }

        /// <summary>
        /// Regra de EXIBICAO (nao de negocio): destacar estoque baixo na tela.
        /// Ela esta no DTO, e nao na entidade, porque e uma decisao visual. Se um
        /// dia "estoque baixo" disparar reposicao automatica, ai vira regra de
        /// negocio e MUDA DE LUGAR para dentro do Produto.
        /// </summary>
        public bool EstoqueBaixo { get { return Ativo && QuantidadeEmEstoque <= 5; } }
    }

    public class FiltroDeProdutos
    {
        public string TermoDeBusca { get; set; }
        public int? CategoriaId { get; set; }
        public bool? ApenasAtivos { get; set; }
        public int Pagina { get; set; }
        public int TamanhoDaPagina { get; set; }

        public FiltroDeProdutos()
        {
            Pagina = 1;
            TamanhoDaPagina = Paginacao.TamanhoPadrao;
        }
    }

    public interface IProdutoAppServico
    {
        ResultadoPaginado<ProdutoDto> Listar(FiltroDeProdutos filtro);

        /// <summary>
        /// Produtos que podem ser adicionados a um pedido: ativos E com estoque.
        /// Alimenta o combo "adicionar item" da tela de detalhe do pedido.
        /// A regra esta em Produto.DisponivelParaVenda().
        /// </summary>
        IReadOnlyList<ProdutoDto> ListarDisponiveisParaVenda();
        ProdutoDto ObterPorId(int id);
        int Criar(DadosDoProduto dados);
        void Atualizar(int id, DadosDoProduto dados);
        void Inativar(int id);
        void Reativar(int id);
    }

    public class ProdutoAppServico : IProdutoAppServico
    {
        /// <summary>Subpasta usada no armazenamento de arquivos.</summary>
        public const string PastaDeImagens = "produtos";

        private readonly IProdutoRepositorio _produtos;
        private readonly ICategoriaRepositorio _categorias;
        private readonly IUnidadeDeTrabalho _unidadeDeTrabalho;
        private readonly IAuditoriaServico _auditoria;
        private readonly IArmazenamentoDeArquivos _arquivos;
        private readonly ILogAplicacao _log;

        public ProdutoAppServico(IProdutoRepositorio produtos,
                                 ICategoriaRepositorio categorias,
                                 IUnidadeDeTrabalho unidadeDeTrabalho,
                                 IAuditoriaServico auditoria,
                                 IArmazenamentoDeArquivos arquivos,
                                 ILogAplicacao log)
        {
            _produtos = produtos;
            _categorias = categorias;
            _unidadeDeTrabalho = unidadeDeTrabalho;
            _auditoria = auditoria;
            _arquivos = arquivos;
            _log = log;
        }

        public ResultadoPaginado<ProdutoDto> Listar(FiltroDeProdutos filtro)
        {
            var paginacao = new Paginacao(filtro.Pagina, filtro.TamanhoDaPagina);

            var pagina = _produtos.Buscar(filtro.TermoDeBusca, filtro.CategoriaId,
                                          filtro.ApenasAtivos, paginacao);

            // ATENCAO AO PROBLEMA N+1.
            // Cada produto precisa exibir o NOME da categoria. A versao ingenua
            // seria chamar _categorias.ObterPorId(p.CategoriaId) dentro do Select:
            // com 20 produtos, isso dispararia 20 SELECTs extras (o "N+1").
            //
            // Como as categorias sao poucas, carregamos TODAS de uma vez e
            // montamos um dicionario em memoria: 2 consultas no total,
            // independentemente da quantidade de produtos da pagina.
            var nomesDeCategoria = _categorias.ListarAtivas().ToDictionary(c => c.Id, c => c.Nome);

            var itens = pagina.Itens.Select(p => Converter(p, nomesDeCategoria)).ToList();

            return new ResultadoPaginado<ProdutoDto>(itens, pagina.TotalDeItens,
                                                     pagina.PaginaAtual, pagina.TamanhoDaPagina);
        }

        public IReadOnlyList<ProdutoDto> ListarDisponiveisParaVenda()
        {
            var nomesDeCategoria = _categorias.ListarAtivas().ToDictionary(c => c.Id, c => c.Nome);

            return _produtos.ListarDisponiveisParaVenda()
                            .Select(p => Converter(p, nomesDeCategoria))
                            .ToList();
        }

        public ProdutoDto ObterPorId(int id)
        {
            var produto = _produtos.ObterPorId(id);
            if (produto == null) return null;

            var categoria = _categorias.ObterPorId(produto.CategoriaId);
            var nomes = new Dictionary<int, string>();
            if (categoria != null) nomes[categoria.Id] = categoria.Nome;

            return Converter(produto, nomes);
        }

        public int Criar(DadosDoProduto dados)
        {
            GarantirQueCategoriaExiste(dados.CategoriaId);
            GarantirSkuUnico(dados.Sku, null);

            var produto = Produto.Criar(dados.Nome, dados.Sku, dados.Descricao,
                                        Dinheiro.De(dados.Preco), dados.CategoriaId,
                                        dados.QuantidadeEmEstoque);

            // O upload acontece ANTES do Salvar. Se o arquivo for recusado (tipo
            // invalido, tamanho excedido), a excecao interrompe tudo e nada e
            // gravado - nao fica produto sem imagem por engano.
            if (dados.Imagem != null)
                produto.DefinirImagem(_arquivos.Salvar(dados.Imagem, PastaDeImagens));

            _produtos.Adicionar(produto);

            // Dois SaveChanges em UMA transacao, pelo mesmo motivo do Cliente: a
            // auditoria precisa do Id, que so existe depois do INSERT. Produto
            // define preco e estoque - "quem criou este produto, e quando" e
            // uma pergunta que a trilha precisa responder sempre, entao o
            // "cadastro gravado sem auditoria" nao e um risco aceitavel aqui
            // (compare com CategoriaAppServico.Criar, que abre mao disso de
            // forma deliberada e explica por que).
            _unidadeDeTrabalho.ExecutarEmTransacao(() =>
            {
                _unidadeDeTrabalho.Salvar();

                _auditoria.Registrar(AcaoAuditada.Criacao, "Produto", produto.Id.ToString(),
                    string.Format("Produto '{0}' (SKU {1}) criado.", produto.Nome, produto.Sku));

                _unidadeDeTrabalho.Salvar();
            });

            _log.Informacao("Produto criado. Id={ProdutoId} Sku={Sku}", produto.Id, produto.Sku);
            return produto.Id;
        }

        public void Atualizar(int id, DadosDoProduto dados)
        {
            var produto = ObterOuFalhar(id);

            GarantirQueCategoriaExiste(dados.CategoriaId);
            GarantirSkuUnico(dados.Sku, id);

            produto.AlterarDados(dados.Nome, dados.Sku, dados.Descricao,
                                 Dinheiro.De(dados.Preco), dados.CategoriaId);

            // === AJUSTE DE ESTOQUE ===
            //
            // O formulario de edicao sempre envia a quantidade, mesmo quando o
            // usuario nao mexeu nela. Por isso comparamos antes de agir: sem
            // esta comparacao, toda edicao de preco geraria uma linha de
            // auditoria dizendo que o estoque mudou de 10 para 10 - e uma trilha
            // cheia de ruido e uma trilha que ninguem le.
            var estoqueAnterior = produto.QuantidadeEmEstoque;

            if (dados.QuantidadeEmEstoque != estoqueAnterior)
            {
                produto.AjustarEstoque(dados.QuantidadeEmEstoque);

                // Auditoria PROPRIA, separada do "produto alterado". Mexer em
                // estoque e a operacao que mais se investiga depois - ela
                // precisa ter os dois numeros, e nao so a data.
                _auditoria.Registrar(AcaoAuditada.Alteracao, "Produto", produto.Id.ToString(),
                    string.Format("Estoque do produto '{0}' ajustado de {1} para {2}.",
                        produto.Nome, estoqueAnterior, dados.QuantidadeEmEstoque));
            }

            if (dados.Imagem != null)
            {
                var imagemAnterior = produto.NomeDoArquivoDeImagem;

                produto.DefinirImagem(_arquivos.Salvar(dados.Imagem, PastaDeImagens));

                // A imagem antiga so e apagada DEPOIS que a nova foi gravada com
                // sucesso. Na ordem inversa, uma falha no upload deixaria o produto
                // sem imagem nenhuma - um dado perdido para sempre.
                if (!string.IsNullOrEmpty(imagemAnterior))
                    _arquivos.Remover(imagemAnterior, PastaDeImagens);
            }

            _auditoria.Registrar(AcaoAuditada.Alteracao, "Produto", produto.Id.ToString(),
                string.Format("Produto '{0}' alterado.", produto.Nome));

            _unidadeDeTrabalho.Salvar();
        }

        public void Inativar(int id)
        {
            var produto = ObterOuFalhar(id);
            produto.Inativar();

            _auditoria.Registrar(AcaoAuditada.Inativacao, "Produto", produto.Id.ToString(),
                string.Format("Produto '{0}' inativado.", produto.Nome));

            _unidadeDeTrabalho.Salvar();
        }

        public void Reativar(int id)
        {
            var produto = ObterOuFalhar(id);
            produto.Reativar();

            // Reativar e tao auditavel quanto inativar: voltar um produto ao
            // catalogo muda o que o sistema oferece para venda. A versao
            // anterior deste metodo nao registrava nada - a trilha mostrava
            // produtos sendo inativados e nunca voltando, o que e pior do que
            // nao ter trilha, porque parece completa.
            _auditoria.Registrar(AcaoAuditada.Reativacao, "Produto", produto.Id.ToString(),
                string.Format("Produto '{0}' reativado.", produto.Nome));

            _unidadeDeTrabalho.Salvar();

            _log.Informacao("Produto reativado. Id={ProdutoId}", produto.Id);
        }

        private ProdutoDto Converter(Produto produto, IDictionary<int, string> nomesDeCategoria)
        {
            string nomeDaCategoria;
            if (!nomesDeCategoria.TryGetValue(produto.CategoriaId, out nomeDaCategoria))
                nomeDaCategoria = "(categoria inativa)";

            return new ProdutoDto
            {
                Id = produto.Id,
                Nome = produto.Nome,
                Sku = produto.Sku,
                Descricao = produto.Descricao,
                Preco = produto.Preco.Valor,
                PrecoFormatado = produto.Preco.ToString(),
                CategoriaId = produto.CategoriaId,
                NomeDaCategoria = nomeDaCategoria,
                QuantidadeEmEstoque = produto.QuantidadeEmEstoque,
                Ativo = produto.Ativo,
                NomeDoArquivoDeImagem = produto.NomeDoArquivoDeImagem,
                UrlDaImagem = string.IsNullOrEmpty(produto.NomeDoArquivoDeImagem)
                    ? null
                    : _arquivos.ObterUrlPublica(produto.NomeDoArquivoDeImagem, PastaDeImagens)
            };
        }

        private Produto ObterOuFalhar(int id)
        {
            var produto = _produtos.ObterPorId(id);
            if (produto == null) throw ExcecaoDeRegistroNaoEncontrado.De("Produto");
            return produto;
        }

        private void GarantirQueCategoriaExiste(int categoriaId)
        {
            if (_categorias.ObterPorId(categoriaId) == null)
                throw new ExcecaoDeRegistroNaoEncontrado("Categoria informada nao existe.");
        }

        private void GarantirSkuUnico(string sku, int? idParaIgnorar)
        {
            if (_produtos.ExisteComSku(sku, idParaIgnorar))
                throw new ExcecaoDeRegistroDuplicado("Ja existe um produto com este SKU.");
        }
    }
}
