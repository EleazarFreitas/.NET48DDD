using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Auditoria;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Application.Clientes
{
    /// <summary>
    /// APPLICATION SERVICE (servico de aplicacao) de Cliente.
    ///
    /// ================== O QUE ESTA CAMADA FAZ ==================
    /// Ela ORQUESTRA um caso de uso. O roteiro e sempre o mesmo:
    ///
    ///     1. buscar o que precisa (repositorio);
    ///     2. verificar regras que dependem do BANCO (ex.: CPF duplicado);
    ///     3. converter entrada em Value Objects (a validacao acontece ali);
    ///     4. chamar o metodo de negocio da ENTIDADE (a regra mora la);
    ///     5. registrar auditoria;
    ///     6. gravar tudo em UMA transacao;
    ///     7. devolver DTO.
    ///
    /// ================== O QUE ELA NAO FAZ ==================
    /// - Nao contem regra de negocio. Repare que nao existe nenhum "if" de negocio
    ///   aqui: quem diz que nome tem no minimo 3 letras e a entidade; quem diz que
    ///   CPF precisa de digito verificador valido e o Value Object.
    /// - Nao sabe o que e HTTP, View, ModelState ou redirecionamento.
    /// - Nao sabe o que e EntityFramework (so conhece as interfaces do dominio).
    ///
    /// ================== POR QUE VALIDAR DUPLICIDADE AQUI, E NAO NA ENTIDADE? ==================
    /// "Nao existem dois clientes com o mesmo CPF" e uma regra sobre a COLECAO
    /// inteira de clientes, nao sobre um cliente. Uma entidade so enxerga a si
    /// mesma - ela nao tem como saber o que existe no banco. Este e o lugar certo.
    ///
    /// E SIM, TAMBEM EXISTE UM INDICE UNIQUE NO BANCO (veja ClienteMap.cs). A
    /// verificacao aqui produz uma mensagem amigavel; o indice e a garantia real,
    /// porque entre o "verificar" e o "gravar" existe uma janela em que outra
    /// requisicao pode inserir o mesmo CPF. Verificacao em codigo da boa mensagem;
    /// constraint no banco da a garantia. Voce precisa das duas.
    /// </summary>
    public class ClienteAppServico : IClienteAppServico
    {
        private readonly IClienteRepositorio _clientes;
        private readonly IUnidadeDeTrabalho _unidadeDeTrabalho;
        private readonly IAuditoriaServico _auditoria;
        private readonly IRelogio _relogio;
        private readonly ILogAplicacao _log;

        /// <summary>
        /// INJECAO DE DEPENDENCIA POR CONSTRUTOR.
        ///
        /// Por que nao "new ClienteRepositorio()" aqui dentro?
        ///   - o teste de unidade ficaria impossivel sem um SQL Server de verdade;
        ///   - esta classe passaria a depender da Infrastructure (a seta de
        ///     dependencia apontaria para o lado errado);
        ///   - a decisao de QUAL implementacao usar ficaria espalhada por dezenas
        ///     de arquivos em vez de estar em um unico ponto de composicao.
        ///
        /// Outra vantagem menos obvia: a lista de parametros do construtor e um
        /// TERMOMETRO. Se um dia ela chegar a 8 dependencias, isso e o codigo
        /// gritando que a classe virou uma God Class e precisa ser dividida.
        /// Com "new" espalhado, esse sinal nunca aparece.
        ///
        /// Quem monta tudo isso: Web/App_Start/ConfiguracaoDeDependencias.cs.
        /// </summary>
        public ClienteAppServico(IClienteRepositorio clientes,
                                 IUnidadeDeTrabalho unidadeDeTrabalho,
                                 IAuditoriaServico auditoria,
                                 IRelogio relogio,
                                 ILogAplicacao log)
        {
            _clientes = clientes;
            _unidadeDeTrabalho = unidadeDeTrabalho;
            _auditoria = auditoria;
            _relogio = relogio;
            _log = log;
        }

        public ResultadoPaginado<ClienteDto> Listar(FiltroDeClientes filtro)
        {
            var paginacao = new Paginacao(filtro.Pagina, filtro.TamanhoDaPagina);

            var pagina = _clientes.Buscar(filtro.TermoDeBusca, filtro.Cidade,
                                          filtro.ApenasAtivos, paginacao);

            // Convertemos apenas os itens DESTA pagina (no maximo 100 objetos).
            // O total vem do COUNT feito no banco, nao de contar itens em memoria.
            return new ResultadoPaginado<ClienteDto>(
                pagina.Itens.Select(ClienteDto.De).ToList(),
                pagina.TotalDeItens,
                pagina.PaginaAtual,
                pagina.TamanhoDaPagina);
        }

        /// <summary>
        /// Cidades ja cadastradas, para o combo do filtro.
        ///
        /// Isto e uma CONSULTA, nao um caso de uso - nao altera nada, nao audita
        /// e nao tem regra. Ainda assim passa por aqui, e nao direto do
        /// Controller para o repositorio: se o Controller conhecesse
        /// IClienteRepositorio, a camada Web passaria a depender do Domain para
        /// leitura e a fronteira teria duas portas. Uma porta so, mesmo quando o
        /// metodo e trivial.
        /// </summary>
        public IReadOnlyList<string> ListarCidades()
        {
            return _clientes.ListarCidades();
        }

        public ClienteDto ObterPorId(int id)
        {
            var cliente = _clientes.ObterPorId(id);

            // Retornar null em vez de lancar excecao: "nao encontrado" e um
            // resultado normal de uma busca, nao um erro do sistema. Quem decide
            // o que fazer (404, mensagem na tela) e o Controller, porque essa
            // decisao e de apresentacao.
            return cliente == null ? null : ClienteDto.De(cliente);
        }

        public int Criar(DadosDoCliente dados)
        {
            // PASSO 1 - texto cru vira Value Object. Se o CPF for invalido ou o
            // e-mail nao tiver formato de e-mail, uma ExcecaoDeDominio e lancada
            // AQUI e vira mensagem amigavel na tela (veja o filtro de erro da Web).
            var email = Email.De(dados.Email);
            var documento = Documento.De(dados.Documento);
            var endereco = MontarEndereco(dados);

            // PASSO 2 - regras que exigem consultar o banco.
            GarantirQueDocumentoEhUnico(documento.Numero, null);
            GarantirQueEmailEhUnico(email.Valor, null);

            // PASSO 3 - a ENTIDADE se constroi e valida o que e regra dela.
            var cliente = Cliente.Criar(dados.Nome, email, documento, dados.Telefone,
                                        endereco, _relogio.AgoraUtc);

            _clientes.Adicionar(cliente);

            // PASSO 4 - auditoria e gravacao.
            //
            // ExecutarEmTransacao e necessario aqui por um motivo concreto: o
            // registro de auditoria precisa do Id do cliente, e o Id so existe
            // DEPOIS do INSERT. Sao dois SaveChanges, e eles tem que ser atomicos:
            // nao pode existir cliente gravado sem a trilha de auditoria.
            _unidadeDeTrabalho.ExecutarEmTransacao(() =>
            {
                _unidadeDeTrabalho.Salvar();

                _auditoria.Registrar(AcaoAuditada.Criacao, "Cliente", cliente.Id.ToString(),
                    string.Format("Cliente '{0}' criado.", cliente.Nome));

                _unidadeDeTrabalho.Salvar();
            });

            // Log TECNICO. Note que ele NAO substitui a auditoria acima: este aqui
            // some na rotacao de arquivos, serve para diagnostico.
            _log.Informacao("Cliente criado. Id={ClienteId}", cliente.Id);

            return cliente.Id;
        }

        public void Atualizar(int id, DadosDoCliente dados)
        {
            var cliente = ObterOuFalhar(id);

            var email = Email.De(dados.Email);

            // Passamos o id atual para IGNORAR o proprio registro na checagem de
            // duplicidade. Sem isso, salvar um cliente sem mudar o e-mail acusaria
            // "e-mail ja cadastrado" - o classico bug de tela de edicao.
            GarantirQueEmailEhUnico(email.Valor, id);

            var nomeAnterior = cliente.Nome;

            cliente.AlterarDadosCadastrais(dados.Nome, email, dados.Telefone);
            cliente.AlterarEndereco(MontarEndereco(dados));

            // NAO existe _clientes.Atualizar(cliente) aqui, e isso nao e esquecimento:
            // o EF6 esta RASTREANDO este objeto desde o ObterPorId. Ele compara o
            // estado atual com o original e gera o UPDATE sozinho no Salvar().
            _auditoria.Registrar(AcaoAuditada.Alteracao, "Cliente", cliente.Id.ToString(),
                string.Format("Cliente '{0}' alterado.", nomeAnterior));

            // Aqui basta UM Salvar(): o cliente ja tem Id, entao nao ha dependencia
            // entre as duas gravacoes. Um unico SaveChanges ja e atomico.
            _unidadeDeTrabalho.Salvar();

            _log.Informacao("Cliente atualizado. Id={ClienteId}", cliente.Id);
        }

        public void Inativar(int id)
        {
            var cliente = ObterOuFalhar(id);

            cliente.Inativar();

            _auditoria.Registrar(AcaoAuditada.Inativacao, "Cliente", cliente.Id.ToString(),
                string.Format("Cliente '{0}' inativado.", cliente.Nome));

            _unidadeDeTrabalho.Salvar();

            // POR QUE INATIVAR EM VEZ DE EXCLUIR?
            // Porque o cliente esta referenciado por pedidos historicos. Apagar a
            // linha quebraria a integridade referencial (e o SQL Server nem deixaria,
            // por causa da FK) e apagaria historico fiscal. "Excluir" em sistemas de
            // negocio quase sempre significa "desativar".
            _log.Informacao("Cliente inativado. Id={ClienteId}", cliente.Id);
        }

        public void Reativar(int id)
        {
            var cliente = ObterOuFalhar(id);

            cliente.Reativar();

            _auditoria.Registrar(AcaoAuditada.Reativacao, "Cliente", cliente.Id.ToString(),
                string.Format("Cliente '{0}' reativado.", cliente.Nome));

            _unidadeDeTrabalho.Salvar();
        }

        // -----------------------------------------------------------------
        // Metodos privados de apoio.
        //
        // Eles existem para manter cada caso de uso curto e legivel. Um metodo
        // publico aqui deve caber na tela sem rolagem: se nao couber, e sinal de
        // que ele esta fazendo coisas demais.
        // -----------------------------------------------------------------

        private Cliente ObterOuFalhar(int id)
        {
            var cliente = _clientes.ObterPorId(id);

            if (cliente == null)
                throw ExcecaoDeRegistroNaoEncontrado.De("Cliente");

            return cliente;
        }

        private void GarantirQueDocumentoEhUnico(string numeroDoDocumento, int? idParaIgnorar)
        {
            if (_clientes.ExisteComDocumento(numeroDoDocumento, idParaIgnorar))
                throw new ExcecaoDeRegistroDuplicado("Ja existe um cliente cadastrado com este CPF/CNPJ.");
        }

        private void GarantirQueEmailEhUnico(string email, int? idParaIgnorar)
        {
            if (_clientes.ExisteComEmail(email, idParaIgnorar))
                throw new ExcecaoDeRegistroDuplicado("Ja existe um cliente cadastrado com este e-mail.");
        }

        private static Endereco MontarEndereco(DadosDoCliente dados)
        {
            return Endereco.Criar(dados.Logradouro, dados.NumeroDoEndereco, dados.Complemento,
                                  dados.Bairro, dados.Cidade, dados.Uf, dados.Cep);
        }
    }
}
