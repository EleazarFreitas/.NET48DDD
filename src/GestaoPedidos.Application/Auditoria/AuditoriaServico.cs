using System;
using System.Linq;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Application.Auditoria
{
    public interface IAuditoriaServico
    {
        /// <summary>
        /// Registra a acao na trilha. NAO chama Salvar() de proposito: o registro
        /// precisa ser gravado na MESMA transacao do fato auditado. Quem decide a
        /// hora de gravar e o caso de uso.
        ///
        /// >>> SE VOCE NAO TEM UM Salvar() LOGO ADIANTE, USE RegistrarEGravar. <<<
        /// </summary>
        void Registrar(AcaoAuditada acao, string entidade, string entidadeId, string detalhes);

        /// <summary>
        /// Registra E grava, em uma unica chamada.
        ///
        /// ====================================================================
        /// ESTE METODO EXISTE POR CAUSA DE UM DEFEITO REAL - VALE LER A HISTORIA
        /// ====================================================================
        ///
        /// UsuariosController (a tela de permissoes, o ponto mais sensivel do
        /// sistema) chamava Registrar(...) e nunca chamava Salvar(). O motivo e
        /// instrutivo: em um caso de uso normal, o Salvar() ja existe no fim do
        /// metodo para persistir a mudanca de negocio, e a auditoria pega carona
        /// nele. Aquele controller NAO tem caso de uso - quem grava a permissao
        /// e o UserManager do Identity, por outro caminho. Entao nao havia
        /// ninguem chamando Salvar, e o registro era descartado no fim da
        /// requisicao.
        ///
        /// O efeito: a tela dizia "Permissoes atualizadas", a permissao mudava
        /// de verdade, e a trilha ficava VAZIA. Nada falhava. Nada aparecia no
        /// log. A documentacao afirmava que toda acao ali era auditada.
        ///
        /// === A CORRECAO NAO FOI "LEMBRAR DE CHAMAR SALVAR" ===
        ///
        /// Foi este metodo. A primeira versao da correcao acrescentou um
        /// GravarAuditoria() privado no controller - resolvia o caso e deixava a
        /// mesma armadilha armada para a proxima action que alguem criasse ali.
        ///
        /// Com RegistrarEGravar, nao ha o que lembrar: quem nao tem transacao
        /// propria usa esta versao, e a gravacao vem junto. Prefira sempre
        /// tornar o erro IMPOSSIVEL a confiar que alguem vai lembrar.
        ///
        /// === QUANDO *NAO* USAR ===
        ///
        /// Dentro de um caso de uso que ja grava a mudanca de negocio. La, o
        /// Salvar() proprio garante que o fato e a trilha entram na MESMA
        /// transacao - e e isso que impede existir "cliente inativado sem
        /// registro de quem inativou". Este metodo abre a propria gravacao, e
        /// portanto nao da essa garantia.
        /// </summary>
        void RegistrarEGravar(AcaoAuditada acao, string entidade, string entidadeId, string detalhes);

        ResultadoPaginado<RegistroDeAuditoriaDto> Listar(FiltroDeAuditoria filtro);
    }

    public class FiltroDeAuditoria
    {
        public string TermoDeBusca { get; set; }
        public string Entidade { get; set; }
        public DateTime? DataInicial { get; set; }
        public DateTime? DataFinal { get; set; }
        public int Pagina { get; set; }
        public int TamanhoDaPagina { get; set; }

        public FiltroDeAuditoria()
        {
            Pagina = 1;
            TamanhoDaPagina = Paginacao.TamanhoPadrao;
        }
    }

    public class RegistroDeAuditoriaDto
    {
        public int Id { get; set; }
        public DateTime DataUtc { get; set; }
        public string UsuarioEmail { get; set; }
        public string Acao { get; set; }
        public string Entidade { get; set; }
        public string EntidadeId { get; set; }
        public string Detalhes { get; set; }
        public string EnderecoIp { get; set; }

        public static RegistroDeAuditoriaDto De(RegistroDeAuditoria registro)
        {
            return new RegistroDeAuditoriaDto
            {
                Id = registro.Id,
                DataUtc = registro.DataUtc,
                UsuarioEmail = registro.UsuarioEmail,
                Acao = registro.Acao.ToString(),
                Entidade = registro.Entidade,
                EntidadeId = registro.EntidadeId,
                Detalhes = registro.Detalhes,
                EnderecoIp = registro.EnderecoIp
            };
        }
    }

    /// <summary>
    /// Servico de AUDITORIA DE NEGOCIO.
    ///
    /// Ele existe para que cada caso de uso escreva uma linha so
    /// (_auditoria.Registrar(...)) em vez de repetir "descobrir quem esta logado,
    /// pegar o IP, pegar a hora, montar a entidade" em quinze lugares diferentes.
    ///
    /// POR QUE NAO AUDITAR AUTOMATICAMENTE NO SaveChanges DO DbContext?
    /// E tentador: bastaria um override e tudo ficaria auditado "de graca". Mas
    /// isso e exatamente o tipo de magia que este projeto evita, e por motivos
    /// praticos, nao esteticos:
    ///
    ///   - o interceptador ve "UPDATE na tabela Clientes, coluna Ativo de 1 para
    ///     0". Isso nao e informacao de negocio. A trilha util diz "Fulano
    ///     INATIVOU o cliente Padaria do Joao" - e esse significado so quem chama
    ///     conhece;
    ///   - auditaria tudo, inclusive o que nao interessa, enchendo a tabela;
    ///   - um junior abriria o caso de uso, nao veria auditoria nenhuma e concluiria
    ///     que ela nao existe.
    ///
    /// A chamada explicita custa uma linha e deixa visivel o que esta sendo gravado.
    /// </summary>
    public class AuditoriaServico : IAuditoriaServico
    {
        private readonly IAuditoriaRepositorio _repositorio;
        private readonly IUsuarioAtual _usuarioAtual;
        private readonly IRelogio _relogio;
        private readonly IUnidadeDeTrabalho _unidadeDeTrabalho;

        public AuditoriaServico(IAuditoriaRepositorio repositorio,
                                IUsuarioAtual usuarioAtual,
                                IRelogio relogio,
                                IUnidadeDeTrabalho unidadeDeTrabalho)
        {
            _repositorio = repositorio;
            _usuarioAtual = usuarioAtual;
            _relogio = relogio;
            _unidadeDeTrabalho = unidadeDeTrabalho;
        }

        public void Registrar(AcaoAuditada acao, string entidade, string entidadeId, string detalhes)
        {
            var registro = RegistroDeAuditoria.Criar(
                _usuarioAtual.Id,
                // "sistema" cobre acoes fora de uma requisicao autenticada, como a
                // carga inicial de dados. Deixar nulo obrigaria toda tela de
                // consulta a tratar o caso - melhor ter um valor explicito.
                _usuarioAtual.Email ?? "sistema",
                acao,
                entidade,
                entidadeId,
                detalhes,
                _usuarioAtual.EnderecoIp,
                _relogio.AgoraUtc);

            _repositorio.Adicionar(registro);
        }

        public void RegistrarEGravar(AcaoAuditada acao, string entidade, string entidadeId, string detalhes)
        {
            Registrar(acao, entidade, entidadeId, detalhes);

            _unidadeDeTrabalho.Salvar();
        }

        public ResultadoPaginado<RegistroDeAuditoriaDto> Listar(FiltroDeAuditoria filtro)
        {
            var paginacao = new Paginacao(filtro.Pagina, filtro.TamanhoDaPagina);

            var pagina = _repositorio.Buscar(filtro.TermoDeBusca, filtro.Entidade,
                                             filtro.DataInicial, filtro.DataFinal, paginacao);

            return new ResultadoPaginado<RegistroDeAuditoriaDto>(
                pagina.Itens.Select(RegistroDeAuditoriaDto.De).ToList(),
                pagina.TotalDeItens,
                pagina.PaginaAtual,
                pagina.TamanhoDaPagina);
        }
    }
}
