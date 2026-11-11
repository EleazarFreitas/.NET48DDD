using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Auditoria;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Produtos;

namespace GestaoPedidos.Application.Categorias
{
    public class DadosDaCategoria
    {
        public string Nome { get; set; }
        public string Descricao { get; set; }
    }

    public class CategoriaDto
    {
        public int Id { get; set; }
        public string Nome { get; set; }
        public string Descricao { get; set; }
        public bool Ativa { get; set; }

        public static CategoriaDto De(Categoria categoria)
        {
            return new CategoriaDto
            {
                Id = categoria.Id,
                Nome = categoria.Nome,
                Descricao = categoria.Descricao,
                Ativa = categoria.Ativa
            };
        }
    }

    public interface ICategoriaAppServico
    {
        ResultadoPaginado<CategoriaDto> Listar(string termoDeBusca, int pagina, int tamanhoDaPagina);
        IReadOnlyList<CategoriaDto> ListarAtivas();
        CategoriaDto ObterPorId(int id);
        int Criar(DadosDaCategoria dados);
        void Atualizar(int id, DadosDaCategoria dados);
        void Inativar(int id);
        void Reativar(int id);
        void Excluir(int id);
    }

    /// <summary>
    /// Caso de uso de Categoria.
    ///
    /// ESTA CLASSE E PROPOSITALMENTE MAIS MAGRA QUE A DE CLIENTE. Compare as duas:
    /// aqui nao ha Value Objects, nao ha transacao explicita, os metodos tem 5
    /// linhas. E nao e porque ficou "mal feita" - e porque o problema e menor.
    ///
    /// A licao: o padrao arquitetural e o MESMO (Controller -> Servico -> Dominio
    /// -> Repositorio), mas a QUANTIDADE de codigo acompanha a complexidade do
    /// negocio. Aplicar a cerimonia completa de Cliente em Categoria seria copiar
    /// a forma sem a necessidade. Consistencia e no desenho; volume e no problema.
    ///
    /// Esta e a classe de referencia do CRUD mais simples do sistema - comece por
    /// ela ao criar um caso de uso novo (docs/docs.md, secoes 10 e 25).
    /// </summary>
    public class CategoriaAppServico : ICategoriaAppServico
    {
        private readonly ICategoriaRepositorio _categorias;
        private readonly IProdutoRepositorio _produtos;
        private readonly IUnidadeDeTrabalho _unidadeDeTrabalho;
        private readonly IAuditoriaServico _auditoria;

        public CategoriaAppServico(ICategoriaRepositorio categorias,
                                   IProdutoRepositorio produtos,
                                   IUnidadeDeTrabalho unidadeDeTrabalho,
                                   IAuditoriaServico auditoria)
        {
            _categorias = categorias;
            _produtos = produtos;
            _unidadeDeTrabalho = unidadeDeTrabalho;
            _auditoria = auditoria;
        }

        public ResultadoPaginado<CategoriaDto> Listar(string termoDeBusca, int pagina, int tamanhoDaPagina)
        {
            var resultado = _categorias.Buscar(termoDeBusca, new Paginacao(pagina, tamanhoDaPagina));

            return new ResultadoPaginado<CategoriaDto>(
                resultado.Itens.Select(CategoriaDto.De).ToList(),
                resultado.TotalDeItens, resultado.PaginaAtual, resultado.TamanhoDaPagina);
        }

        public IReadOnlyList<CategoriaDto> ListarAtivas()
        {
            return _categorias.ListarAtivas().Select(CategoriaDto.De).ToList();
        }

        public CategoriaDto ObterPorId(int id)
        {
            var categoria = _categorias.ObterPorId(id);
            return categoria == null ? null : CategoriaDto.De(categoria);
        }

        public int Criar(DadosDaCategoria dados)
        {
            GarantirNomeUnico(dados.Nome, null);

            var categoria = Categoria.Criar(dados.Nome, dados.Descricao);

            _categorias.Adicionar(categoria);
            _unidadeDeTrabalho.Salvar();

            // A auditoria vem DEPOIS do primeiro Salvar porque precisa do Id.
            // Aqui nao usamos transacao explicita: perder a linha de auditoria de
            // uma categoria e um risco aceitavel, enquanto no Cliente (dado
            // cadastral sensivel) nao e. Decisao consciente, nao descuido -
            // e o tipo de trade-off que voce deve saber justificar em revisao.
            _auditoria.Registrar(AcaoAuditada.Criacao, "Categoria", categoria.Id.ToString(),
                string.Format("Categoria '{0}' criada.", categoria.Nome));
            _unidadeDeTrabalho.Salvar();

            return categoria.Id;
        }

        public void Atualizar(int id, DadosDaCategoria dados)
        {
            var categoria = ObterOuFalhar(id);

            GarantirNomeUnico(dados.Nome, id);

            categoria.Alterar(dados.Nome, dados.Descricao);

            _auditoria.Registrar(AcaoAuditada.Alteracao, "Categoria", categoria.Id.ToString(),
                string.Format("Categoria '{0}' alterada.", categoria.Nome));

            _unidadeDeTrabalho.Salvar();
        }

        public void Inativar(int id)
        {
            var categoria = ObterOuFalhar(id);
            categoria.Inativar();

            _auditoria.Registrar(AcaoAuditada.Inativacao, "Categoria", categoria.Id.ToString(),
                string.Format("Categoria '{0}' inativada.", categoria.Nome));

            _unidadeDeTrabalho.Salvar();
        }

        public void Reativar(int id)
        {
            var categoria = ObterOuFalhar(id);
            categoria.Reativar();

            // Mesma razao do produto: se a inativacao entra na trilha, a
            // reativacao tambem tem que entrar. Uma trilha que registra so
            // metade das mudancas engana quem a le.
            _auditoria.Registrar(AcaoAuditada.Reativacao, "Categoria", categoria.Id.ToString(),
                string.Format("Categoria '{0}' reativada.", categoria.Nome));

            _unidadeDeTrabalho.Salvar();
        }

        /// <summary>
        /// Exclusao FISICA - e o unico lugar do sistema onde ela existe.
        ///
        /// Por que aqui pode e em Cliente nao?
        /// Porque categoria sem produto nao deixa historico para tras: nao aparece
        /// em nenhum pedido antigo. Ja o cliente aparece.
        ///
        /// A verificacao abaixo produz a mensagem amigavel. A garantia de verdade
        /// e a FOREIGN KEY de Produto -> Categoria: mesmo que este if falhasse, o
        /// SQL Server recusaria o DELETE. Sempre tenha as duas camadas.
        /// </summary>
        public void Excluir(int id)
        {
            var categoria = ObterOuFalhar(id);

            if (_produtos.ExisteProdutoNaCategoria(id))
                throw new ExcecaoDeDominio(
                    "Esta categoria possui produtos vinculados e nao pode ser excluida. Inative-a.");

            _auditoria.Registrar(AcaoAuditada.Exclusao, "Categoria", categoria.Id.ToString(),
                string.Format("Categoria '{0}' excluida.", categoria.Nome));

            _categorias.Remover(categoria);
            _unidadeDeTrabalho.Salvar();
        }

        private Categoria ObterOuFalhar(int id)
        {
            var categoria = _categorias.ObterPorId(id);
            if (categoria == null) throw ExcecaoDeRegistroNaoEncontrado.De("Categoria");
            return categoria;
        }

        private void GarantirNomeUnico(string nome, int? idParaIgnorar)
        {
            if (_categorias.ExisteComNome(nome, idParaIgnorar))
                throw new ExcecaoDeRegistroDuplicado("Ja existe uma categoria com este nome.");
        }
    }
}
