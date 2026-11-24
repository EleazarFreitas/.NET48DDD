using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Produtos;

namespace GestaoPedidos.Infrastructure.Dados.Repositorios
{
    public class CategoriaRepositorio : ICategoriaRepositorio
    {
        private readonly BancoDeDados _contexto;

        public CategoriaRepositorio(BancoDeDados contexto)
        {
            _contexto = contexto;
        }

        public Categoria ObterPorId(int id)
        {
            return _contexto.Categorias.Find(id);
        }

        public bool ExisteComNome(string nome, int? idParaIgnorar = null)
        {
            var normalizado = (nome ?? string.Empty).Trim();

            // A comparacao de texto no SQL Server usa o COLLATION do banco, que
            // por padrao NAO diferencia maiusculas de minusculas. Ou seja, isto
            // encontra "Bebidas" mesmo recebendo "bebidas" - que é o comportamento
            // que queremos para impedir categorias quase-duplicadas.
            //
            // Nao use ToLower() dos dois lados para "garantir": alem de
            // desnecessario aqui, aplicar uma funcao na coluna impede o SQL Server
            // de usar o indice (o termo tecnico é consulta "non-sargable").
            return _contexto.Categorias.Any(c =>
                c.Nome == normalizado &&
                (idParaIgnorar == null || c.Id != idParaIgnorar.Value));
        }

        public ResultadoPaginado<Categoria> Buscar(string termoDeBusca, Paginacao paginacao)
        {
            IQueryable<Categoria> consulta = _contexto.Categorias.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(termoDeBusca))
            {
                var termo = termoDeBusca.Trim();
                consulta = consulta.Where(c => c.Nome.Contains(termo));
            }

            var total = consulta.Count();

            var itens = consulta
                .OrderBy(c => c.Nome)
                .Skip(paginacao.QuantidadeAPular)
                .Take(paginacao.Tamanho)
                .ToList();

            return new ResultadoPaginado<Categoria>(itens, total, paginacao.Pagina, paginacao.Tamanho);
        }

        public IReadOnlyList<Categoria> ListarAtivas()
        {
            return _contexto.Categorias
                .AsNoTracking()
                .Where(c => c.Ativa)
                .OrderBy(c => c.Nome)
                .ToList();
        }

        public void Adicionar(Categoria categoria)
        {
            _contexto.Categorias.Add(categoria);
        }

        public void Remover(Categoria categoria)
        {
            _contexto.Categorias.Remove(categoria);
        }
    }

    public class ProdutoRepositorio : IProdutoRepositorio
    {
        private readonly BancoDeDados _contexto;

        public ProdutoRepositorio(BancoDeDados contexto)
        {
            _contexto = contexto;
        }

        public Produto ObterPorId(int id)
        {
            return _contexto.Produtos.Find(id);
        }

        /// <summary>
        /// Carrega varios produtos em UMA consulta - a solucao para o problema N+1.
        ///
        /// O "ids.Contains(p.Id)" vira "WHERE Id IN (1, 2, 3, ...)" no SQL Server.
        ///
        /// LIMITE IMPORTANTE: o SQL Server aceita no maximo 2.100 parametros por
        /// comando. Como aqui os ids vem dos itens de UM pedido, nunca chegamos
        /// perto disso. Mas se um dia voce usar esse padrao com uma lista que pode
        /// crescer sem limite, saiba que ele quebra - a saida seria processar em
        /// blocos ou usar uma table-valued parameter.
        ///
        /// Sem AsNoTracking aqui: estes produtos VAO ser alterados (baixa de
        /// estoque), entao precisamos do rastreamento para o EF gerar os UPDATEs.
        /// </summary>
        public IReadOnlyList<Produto> ObterPorIds(IEnumerable<int> ids)
        {
            var lista = ids.Distinct().ToList();

            if (!lista.Any()) return new List<Produto>();

            return _contexto.Produtos.Where(p => lista.Contains(p.Id)).ToList();
        }

        public bool ExisteComSku(string sku, int? idParaIgnorar = null)
        {
            var normalizado = (sku ?? string.Empty).Trim().ToUpperInvariant();

            return _contexto.Produtos.Any(p =>
                p.Sku == normalizado &&
                (idParaIgnorar == null || p.Id != idParaIgnorar.Value));
        }

        public ResultadoPaginado<Produto> Buscar(string termoDeBusca, int? categoriaId,
                                                 bool? apenasAtivos, Paginacao paginacao)
        {
            IQueryable<Produto> consulta = _contexto.Produtos.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(termoDeBusca))
            {
                var termo = termoDeBusca.Trim();
                consulta = consulta.Where(p => p.Nome.Contains(termo) || p.Sku.Contains(termo));
            }

            if (categoriaId.HasValue)
                consulta = consulta.Where(p => p.CategoriaId == categoriaId.Value);

            if (apenasAtivos.HasValue)
                consulta = consulta.Where(p => p.Ativo == apenasAtivos.Value);

            var total = consulta.Count();

            var itens = consulta
                .OrderBy(p => p.Nome)
                .Skip(paginacao.QuantidadeAPular)
                .Take(paginacao.Tamanho)
                .ToList();

            return new ResultadoPaginado<Produto>(itens, total, paginacao.Pagina, paginacao.Tamanho);
        }

        /// <summary>
        /// Produtos que podem ser oferecidos em um pedido novo.
        ///
        /// O criterio - ativo E com estoque - é o mesmo de
        /// Produto.DisponivelParaVenda(). Aqui ele aparece de novo como
        /// expressao LINQ porque o EF6 nao sabe traduzir um metodo C# da
        /// entidade para SQL: escrever
        ///
        ///     .Where(p => p.DisponivelParaVenda())
        ///
        /// compila, mas estoura em tempo de execucao ("LINQ to Entities nao
        /// reconhece o metodo"). A alternativa seria trazer a tabela inteira e
        /// filtrar em memoria - trocar um bug por um problema de performance.
        ///
        /// Entao a duplicacao é consciente, e o modo de conviver com ela é:
        /// o metodo do dominio continua sendo a REGRA (é o que os testes
        /// exercitam), e este WHERE é a traducao dela para o banco. Se a regra
        /// mudar, os dois pontos precisam mudar juntos - e NAO ha teste
        /// automatizado que avise se apenas um for atualizado (este metodo nao
        /// tem teste de integracao; veja a lista de buracos em docs/docs.md,
        /// secao 23). A unica protecao hoje é este comentario e o de
        /// Produto.DisponivelParaVenda apontando um para o outro.
        /// </summary>
        public IReadOnlyList<Produto> ListarDisponiveisParaVenda()
        {
            return _contexto.Produtos
                .AsNoTracking()
                .Where(p => p.Ativo && p.QuantidadeEmEstoque > 0)
                .OrderBy(p => p.Nome)
                .ToList();
        }

        public bool ExisteProdutoNaCategoria(int categoriaId)
        {
            return _contexto.Produtos.Any(p => p.CategoriaId == categoriaId);
        }

        public void Adicionar(Produto produto)
        {
            _contexto.Produtos.Add(produto);
        }
    }
}
