using System;
using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.Domain.Produtos;

namespace GestaoPedidos.UnitTests.Dubles
{
    /// <summary>
    /// ============================================================================
    /// DUBLES DE TESTE (test doubles)
    /// ============================================================================
    ///
    /// Um "duble" é uma implementacao falsa de uma dependencia, usada no lugar da
    /// real durante o teste. É o que permite testar a regra de negocio sem banco,
    /// sem e-mail e sem relogio do sistema.
    ///
    /// === POR QUE ESCREVER OS DUBLES A MAO, SE TEMOS O Moq? ===
    /// Usamos os dois, cada um onde rende mais:
    ///
    ///   DUBLE A MAO (aqui)  -> quando ele guarda ESTADO e é reutilizado em muitos
    ///                          testes. Um repositorio em memoria fica muito mais
    ///                          legivel que 5 linhas de configuracao de mock por teste.
    ///
    ///   Moq                 -> quando voce precisa VERIFICAR uma interacao
    ///                          ("o servico chamou Salvar() uma vez?") ou simular
    ///                          uma unica chamada pontual.
    ///
    /// A diferenca importa: teste cheio de configuracao de mock vira um teste que
    /// verifica a SUA implementacao, e nao o COMPORTAMENTO. Ele quebra a cada
    /// refatoracao, mesmo quando o sistema continua correto.
    /// </summary>
    public class RelogioFalso : IRelogio
    {
        public DateTime AgoraUtc { get; private set; }

        public RelogioFalso(DateTime inicial)
        {
            AgoraUtc = inicial;
        }

        /// <summary>
        /// Avanca o tempo INSTANTANEAMENTE.
        ///
        /// É isto que torna possivel testar "o codigo 2FA expira em 5 minutos"
        /// sem que o teste demore 5 minutos. Sem IRelogio, essa regra
        /// simplesmente nao seria testada - e regra nao testada é regra que um
        /// dia para de funcionar sem ninguem perceber.
        /// </summary>
        public void Avancar(TimeSpan intervalo)
        {
            AgoraUtc = AgoraUtc.Add(intervalo);
        }
    }

    /// <summary>
    /// Log que nao faz nada. Existe para os testes nao escreverem em arquivo.
    ///
    /// Se o ILogAplicacao nao fosse uma interface, cada teste geraria linhas no
    /// log real - deixando os testes lentos e poluindo o diagnostico de producao
    /// com dados de teste.
    /// </summary>
    public class LogFalso : ILogAplicacao
    {
        public List<string> Mensagens { get; private set; }

        public LogFalso()
        {
            Mensagens = new List<string>();
        }

        public void Informacao(string mensagem, params object[] parametros) { Mensagens.Add(mensagem); }
        public void Aviso(string mensagem, params object[] parametros) { Mensagens.Add(mensagem); }
        public void Erro(Exception excecao, string mensagem, params object[] parametros) { Mensagens.Add(mensagem); }
        public void Seguranca(string mensagem, params object[] parametros) { Mensagens.Add(mensagem); }
    }

    /// <summary>
    /// Unidade de trabalho em memoria: apenas conta quantas vezes Salvar() foi
    /// chamado, permitindo verificar que o caso de uso confirmou as alteracoes.
    /// </summary>
    public class UnidadeDeTrabalhoFalsa : IUnidadeDeTrabalho
    {
        public int QuantidadeDeSalvamentos { get; private set; }
        public int QuantidadeDeTransacoes { get; private set; }

        public int Salvar()
        {
            QuantidadeDeSalvamentos++;
            return 1;
        }

        public void ExecutarEmTransacao(Action acao)
        {
            QuantidadeDeTransacoes++;
            acao();
        }
    }

    public class AuditoriaFalsa : GestaoPedidos.Application.Auditoria.IAuditoriaServico
    {
        public List<string> Registros { get; private set; }

        public AuditoriaFalsa()
        {
            Registros = new List<string>();
            RegistrosGravadosNaHora = new List<string>();
        }

        public List<string> RegistrosGravadosNaHora { get; private set; }

        public void Registrar(AcaoAuditada acao, string entidade, string entidadeId, string detalhes)
        {
            Registros.Add(string.Format("{0}|{1}|{2}", acao, entidade, detalhes));
        }

        /// <summary>
        /// O duble guarda os dois tipos de chamada SEPARADAMENTE.
        ///
        /// Nao é preciosismo: a diferenca entre Registrar e RegistrarEGravar é
        /// exatamente a garantia transacional. Um duble que tratasse as duas
        /// como a mesma coisa deixaria passar um caso de uso que trocasse uma
        /// pela outra - e a troca é invisivel no resultado final, so aparece se
        /// algo falhar no meio da operacao.
        /// </summary>
        public void RegistrarEGravar(AcaoAuditada acao, string entidade, string entidadeId, string detalhes)
        {
            Registrar(acao, entidade, entidadeId, detalhes);
            RegistrosGravadosNaHora.Add(string.Format("{0}|{1}|{2}", acao, entidade, detalhes));
        }

        public ResultadoPaginado<GestaoPedidos.Application.Auditoria.RegistroDeAuditoriaDto> Listar(
            GestaoPedidos.Application.Auditoria.FiltroDeAuditoria filtro)
        {
            return new ResultadoPaginado<GestaoPedidos.Application.Auditoria.RegistroDeAuditoriaDto>(
                new List<GestaoPedidos.Application.Auditoria.RegistroDeAuditoriaDto>(), 0, 1, 20);
        }
    }

    /// <summary>
    /// Repositorio de clientes EM MEMORIA.
    ///
    /// Substitui o SQL Server nos testes de unidade. Repare que ele implementa a
    /// MESMA interface que o repositorio real - é exatamente por isso que a
    /// inversao de dependencia (interface no Domain, implementacao na
    /// Infrastructure) vale a pena: sem ela, este arquivo nao existiria e todo
    /// teste precisaria de um banco de verdade.
    ///
    /// Simula ate o comportamento do IDENTITY do banco, atribuindo Ids
    /// sequenciais - porque a entidade real so ganha Id depois do INSERT.
    /// </summary>
    public class ClienteRepositorioEmMemoria : IClienteRepositorio
    {
        private readonly List<Cliente> _clientes = new List<Cliente>();
        private int _proximoId = 1;

        public IReadOnlyList<Cliente> Todos { get { return _clientes; } }

        /// <summary>
        /// Contadores de acesso. Um duble pode fazer mais do que devolver dados:
        /// ele pode registrar COMO foi chamado.
        ///
        /// É isso que permite escrever um teste que falha se alguem reintroduzir
        /// um N+1 - veja PedidoAppServicoTestes.Listar_busca_os_nomes_dos_
        /// clientes_sem_cair_em_N_mais_1. Sem estes contadores, o N+1 voltaria
        /// silenciosamente: o resultado na tela seria identico, so o numero de
        /// consultas mudaria.
        /// </summary>
        public int ChamadasDeObterPorId { get; private set; }
        public int ChamadasDeObterPorIds { get; private set; }

        public Cliente ObterPorId(int id)
        {
            ChamadasDeObterPorId++;
            return _clientes.FirstOrDefault(c => c.Id == id);
        }

        public IReadOnlyList<Cliente> ObterPorIds(IEnumerable<int> ids)
        {
            ChamadasDeObterPorIds++;

            var lista = ids.ToList();
            return _clientes.Where(c => lista.Contains(c.Id)).ToList();
        }

        public bool ExisteComDocumento(string numeroDoDocumento, int? idParaIgnorar = null)
        {
            return _clientes.Any(c => c.Documento.Numero == numeroDoDocumento
                                   && (!idParaIgnorar.HasValue || c.Id != idParaIgnorar.Value));
        }

        public bool ExisteComEmail(string email, int? idParaIgnorar = null)
        {
            return _clientes.Any(c => c.Email.Valor == email
                                   && (!idParaIgnorar.HasValue || c.Id != idParaIgnorar.Value));
        }

        public ResultadoPaginado<Cliente> Buscar(string termoDeBusca, string cidade,
                                                 bool? apenasAtivos, Paginacao paginacao)
        {
            var consulta = _clientes.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(termoDeBusca))
                consulta = consulta.Where(c => c.Nome.IndexOf(termoDeBusca, StringComparison.OrdinalIgnoreCase) >= 0);

            // Comparacao EXATA e sem diferenciar maiusculas, imitando o
            // collation padrao do SQL Server / LocalDB
            // (SQL_Latin1_General_CP1_CI_AS).
            //
            // Leia o sufixo com cuidado, porque ele é fonte classica de
            // confusao: CI = Case Insensitive (ignora maiusculas);
            // AS = Accent SENSITIVE (DIFERENCIA acentos). "sao paulo" acha
            // "SAO PAULO", mas "Sao Paulo" NAO acha "São Paulo". Para ignorar
            // acento o collation teria de terminar em _AI.
            //
            // >>> SAIBA ONDE O SEU DUBLE MENTE. <<<
            // OrdinalIgnoreCase ignora caixa pela tabela Unicode inteira e
            // tambem diferencia acento, entao neste ponto o duble é proximo do
            // banco - mas nao identico: o banco compara pelas regras da
            // collation (equivalencias de caracteres, espacos finais ignorados
            // em comparacao de char/varchar), e o duble compara code points.
            // Um filtro que passa aqui ainda pode se comportar diferente la -
            // por isso o filtro de cidade tem, alem do teste de unidade, um
            // teste de INTEGRACAO contra o banco de verdade
            // (FiltroPorCidadeTestes). Duble testa a orquestracao; banco testa
            // o que so o banco sabe.
            if (!string.IsNullOrWhiteSpace(cidade))
                consulta = consulta.Where(c => string.Equals(c.Endereco.Cidade, cidade.Trim(),
                                                             StringComparison.OrdinalIgnoreCase));

            if (apenasAtivos.HasValue)
                consulta = consulta.Where(c => c.Ativo == apenasAtivos.Value);

            var lista = consulta.OrderBy(c => c.Nome).ToList();

            var pagina = lista.Skip(paginacao.QuantidadeAPular).Take(paginacao.Tamanho).ToList();

            return new ResultadoPaginado<Cliente>(pagina, lista.Count, paginacao.Pagina, paginacao.Tamanho);
        }

        public IReadOnlyList<string> ListarCidades()
        {
            return _clientes.Select(c => c.Endereco.Cidade)
                            .Distinct()
                            .OrderBy(cidade => cidade)
                            .ToList();
        }

        public void Adicionar(Cliente cliente)
        {
            // Reproduz o IDENTITY do SQL Server. Sem isso, todos os clientes
            // ficariam com Id = 0 e os testes de "buscar por id" nao fariam sentido.
            typeof(Entidade)
                .GetProperty("Id")
                .SetValue(cliente, _proximoId++, null);

            _clientes.Add(cliente);
        }

        /// <summary>
        /// EXISTE SO NO DUBLE, de proposito - IClienteRepositorio nao tem
        /// Remover, porque a aplicacao nunca apaga um cliente (ela inativa).
        ///
        /// Entao por que este metodo existe? Para simular uma inconsistencia que
        /// SO pode vir de fora da aplicacao: um DELETE manual de um DBA, uma
        /// migracao de dados mal feita, uma restauracao parcial de backup.
        /// A listagem de pedidos precisa sobreviver a isso mostrando
        /// "(removido)" em vez de estourar KeyNotFoundException numa tela de
        /// consulta.
        ///
        /// Repare no padrao: o duble pode oferecer capacidades que o contrato de
        /// producao nao oferece, desde que sejam para CRIAR CENARIOS, nunca para
        /// dar ao codigo testado um caminho que ele nao teria de verdade.
        /// </summary>
        public void SimularExclusaoExterna(Cliente cliente)
        {
            _clientes.Remove(cliente);
        }
    }

    public class ProdutoRepositorioEmMemoria : IProdutoRepositorio
    {
        private readonly List<Produto> _produtos = new List<Produto>();
        private int _proximoId = 1;

        public Produto ObterPorId(int id)
        {
            return _produtos.FirstOrDefault(p => p.Id == id);
        }

        public IReadOnlyList<Produto> ObterPorIds(IEnumerable<int> ids)
        {
            var lista = ids.ToList();
            return _produtos.Where(p => lista.Contains(p.Id)).ToList();
        }

        public bool ExisteComSku(string sku, int? idParaIgnorar = null)
        {
            return _produtos.Any(p => p.Sku == (sku ?? string.Empty).ToUpperInvariant()
                                   && (!idParaIgnorar.HasValue || p.Id != idParaIgnorar.Value));
        }

        public ResultadoPaginado<Produto> Buscar(string termoDeBusca, int? categoriaId, bool? apenasAtivos, Paginacao paginacao)
        {
            var lista = _produtos.ToList();
            return new ResultadoPaginado<Produto>(lista, lista.Count, paginacao.Pagina, paginacao.Tamanho);
        }

        public IReadOnlyList<Produto> ListarDisponiveisParaVenda()
        {
            // Aqui o duble usa o METODO DO DOMINIO, em vez de repetir a condicao
            // "Ativo && Estoque > 0". Nao é preciosismo: o repositorio real
            // precisa duplicar a regra como expressao LINQ (o EF6 nao traduz
            // metodo C# para SQL), e o duble nao tem essa limitacao. Usando o
            // metodo, o teste exercita a REGRA, e nao a copia dela.
            return _produtos.Where(p => p.DisponivelParaVenda()).ToList();
        }

        public bool ExisteProdutoNaCategoria(int categoriaId)
        {
            return _produtos.Any(p => p.CategoriaId == categoriaId);
        }

        public void Adicionar(Produto produto)
        {
            typeof(Entidade).GetProperty("Id").SetValue(produto, _proximoId++, null);
            _produtos.Add(produto);
        }

    }

    /// <summary>
    /// Repositorio de pedidos EM MEMORIA.
    ///
    /// === O QUE ESTE DUBLE NAO CONSEGUE SIMULAR (e isso importa) ===
    /// ObterPorId e ObterCompletoPorId devolvem AQUI o mesmo objeto, porque em
    /// memoria os itens sempre estao carregados. No EF6 a diferenca é real: sem
    /// Include(), pedido.Itens vem vazio.
    ///
    /// Ou seja: um teste de unidade NUNCA pegaria o bug de "esqueci o Include".
    /// É por isso que esse caso especifico vive em
    /// IntegrationTests/PedidoFluxoTestes.Sem_include_os_itens_nao_sao_carregados,
    /// onde ha banco de verdade.
    ///
    /// Saber o que o seu duble mente é tao importante quanto saber o que ele faz.
    /// </summary>
    public class PedidoRepositorioEmMemoria : IPedidoRepositorio
    {
        private readonly List<Pedido> _pedidos = new List<Pedido>();
        private int _proximoId = 1;
        private int _proximoNumero = 1;

        public IReadOnlyList<Pedido> Todos { get { return _pedidos; } }

        public Pedido ObterPorId(int id)
        {
            return _pedidos.FirstOrDefault(p => p.Id == id);
        }

        public Pedido ObterCompletoPorId(int id)
        {
            return _pedidos.FirstOrDefault(p => p.Id == id);
        }

        public ResultadoPaginado<Pedido> Buscar(string termoDeBusca, int? clienteId, StatusDoPedido? status,
                                                DateTime? dataInicial, DateTime? dataFinal, Paginacao paginacao)
        {
            var consulta = _pedidos.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(termoDeBusca))
                consulta = consulta.Where(p => p.Numero.IndexOf(termoDeBusca, StringComparison.OrdinalIgnoreCase) >= 0);

            if (clienteId.HasValue)
                consulta = consulta.Where(p => p.ClienteId == clienteId.Value);

            if (status.HasValue)
                consulta = consulta.Where(p => p.Status == status.Value);

            if (dataInicial.HasValue)
                consulta = consulta.Where(p => p.DataDeCriacaoUtc >= dataInicial.Value);

            if (dataFinal.HasValue)
                consulta = consulta.Where(p => p.DataDeCriacaoUtc <= dataFinal.Value);

            var lista = consulta.OrderByDescending(p => p.DataDeCriacaoUtc).ToList();

            var pagina = lista.Skip(paginacao.QuantidadeAPular).Take(paginacao.Tamanho).ToList();

            return new ResultadoPaginado<Pedido>(pagina, lista.Count, paginacao.Pagina, paginacao.Tamanho);
        }

        public string GerarProximoNumero(int ano)
        {
            return string.Format("PED-{0}-{1:D6}", ano, _proximoNumero++);
        }

        public void Adicionar(Pedido pedido)
        {
            // Reproduz o IDENTITY do SQL Server, igual aos outros dubles.
            typeof(Entidade).GetProperty("Id").SetValue(pedido, _proximoId++, null);

            _pedidos.Add(pedido);
        }
    }

    /// <summary>
    /// Repositorio de categorias EM MEMORIA.
    ///
    /// Mais simples que os outros porque Categoria é um agregado simples - e a
    /// simplicidade do duble é um bom termometro: duble complicado costuma
    /// denunciar um contrato complicado demais.
    /// </summary>
    public class CategoriaRepositorioEmMemoria : ICategoriaRepositorio
    {
        private readonly List<Categoria> _categorias = new List<Categoria>();
        private int _proximoId = 1;

        public Categoria ObterPorId(int id)
        {
            return _categorias.FirstOrDefault(c => c.Id == id);
        }

        public bool ExisteComNome(string nome, int? idParaIgnorar = null)
        {
            return _categorias.Any(c => string.Equals(c.Nome, nome, StringComparison.OrdinalIgnoreCase)
                                     && (!idParaIgnorar.HasValue || c.Id != idParaIgnorar.Value));
        }

        public ResultadoPaginado<Categoria> Buscar(string termoDeBusca, Paginacao paginacao)
        {
            var lista = _categorias.ToList();
            return new ResultadoPaginado<Categoria>(lista, lista.Count, paginacao.Pagina, paginacao.Tamanho);
        }

        public IReadOnlyList<Categoria> ListarAtivas()
        {
            return _categorias.Where(c => c.Ativa).ToList();
        }

        public void Adicionar(Categoria categoria)
        {
            typeof(Entidade).GetProperty("Id").SetValue(categoria, _proximoId++, null);
            _categorias.Add(categoria);
        }

        public void Remover(Categoria categoria)
        {
            _categorias.Remove(categoria);
        }
    }

    /// <summary>
    /// Armazenamento de arquivos EM MEMORIA.
    ///
    /// === POR QUE UM DUBLE, SE EXISTE UM ARMAZENAMENTO DE VERDADE? ===
    ///
    /// Porque o de verdade escreve em DISCO, e teste de unidade que toca disco
    /// deixa de ser de unidade: fica lento, depende de permissao de pasta e
    /// falha quando dois testes rodam ao mesmo tempo.
    ///
    /// >>> E ONDE, ENTAO, AS DEFESAS DE UPLOAD SAO TESTADAS? <<<
    /// Em tests/GestaoPedidos.IntegrationTests/ArmazenamentoDeArquivosTestes.cs,
    /// contra o disco de verdade - porque path traversal, magic bytes e caminho
    /// resolvido so fazem sentido com um sistema de arquivos real. Um duble que
    /// "simulasse" essas defesas testaria a minha imitacao delas.
    ///
    /// Aqui o duble existe para os testes de ProdutoAppServico, que querem saber
    /// se o caso de uso GRAVOU e APAGOU na hora certa - e nao se o arquivo era
    /// mesmo um PNG.
    /// </summary>
    public class ArmazenamentoDeArquivosFalso : IArmazenamentoDeArquivos
    {
        public List<string> Salvos { get; private set; }
        public List<string> Removidos { get; private set; }

        public ArmazenamentoDeArquivosFalso()
        {
            Salvos = new List<string>();
            Removidos = new List<string>();
        }

        public string Salvar(ArquivoParaUpload arquivo, string pasta)
        {
            var nome = string.Format("arquivo-{0}.jpg", Salvos.Count + 1);
            Salvos.Add(nome);
            return nome;
        }

        public void Remover(string nomeDoArquivo, string pasta)
        {
            Removidos.Add(nomeDoArquivo);
        }

        public string ObterUrlPublica(string nomeDoArquivo, string pasta)
        {
            return "/arquivos/" + pasta + "/" + nomeDoArquivo;
        }

        public string ObterUrlAssinada(string nomeDoArquivo, string pasta, TimeSpan validade)
        {
            return ObterUrlPublica(nomeDoArquivo, pasta) + "?expira=0&assinatura=falsa";
        }

        public bool AssinaturaEhValida(string nomeDoArquivo, string pasta,
                                       string expiraEmUnix, string assinatura)
        {
            // O duble responde sempre "sim". Isso NAO significa que a
            // verificacao nao seja testada: ela é, exaustivamente, em
            // Dominio/AssinaturaDeLinkTemporarioTestes.cs, onde a funcao pura
            // pode ser exercitada sem nenhuma montagem.
            return true;
        }

        public ArquivoArmazenado Abrir(string nomeDoArquivo, string pasta)
        {
            return null;
        }
    }

    /// <summary>
    /// Fabricas de objetos de teste.
    ///
    /// Elas existem para que cada teste destaque APENAS o que importa nele.
    /// Compare:
    ///
    ///   SEM fabrica: 8 linhas montando cliente, e o leitor precisa descobrir
    ///                qual daqueles valores é relevante para o teste.
    ///   COM fabrica: Construtor.Cliente(nome: "X") - fica obvio que so o nome importa.
    ///
    /// Isso deixa o teste legivel, que é metade do valor de um teste.
    /// </summary>
    public static class Construtor
    {
        public static readonly DateTime DataPadrao = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

        public static Endereco Endereco()
        {
            return GestaoPedidos.Domain.Clientes.Endereco.Criar(
                "Rua das Flores", "100", null, "Centro", "Sao Paulo", "SP", "01010000");
        }

        public static Cliente Cliente(string nome = "Cliente de Teste",
                                      string email = "cliente@teste.com",
                                      string documento = "52998224725")
        {
            return GestaoPedidos.Domain.Clientes.Cliente.Criar(
                nome,
                Email.De(email),
                Documento.De(documento),
                "(11) 90000-0000",
                Endereco(),
                DataPadrao);
        }

        public static Produto Produto(string nome = "Produto de Teste",
                                      string sku = "SKU-001",
                                      decimal preco = 100m,
                                      int estoque = 10)
        {
            return GestaoPedidos.Domain.Produtos.Produto.Criar(
                nome, sku, "Descricao", Dinheiro.De(preco), categoriaId: 1, quantidadeInicial: estoque);
        }

        /// <summary>
        /// Define o Id de uma entidade via reflexao.
        ///
        /// Necessario porque o Id é atribuido pelo banco (identity) e a entidade
        /// nao expoe um setter publico - o que esta certo: se expusesse,
        /// qualquer codigo poderia trocar a identidade de um registro.
        ///
        /// Usar reflexao APENAS EM TESTES, para montar cenarios, é aceitavel.
        /// Se voce precisar disso no codigo de producao, ha algo errado no modelo.
        /// </summary>
        public static T ComId<T>(this T entidade, int id) where T : Entidade
        {
            typeof(Entidade).GetProperty("Id").SetValue(entidade, id, null);
            return entidade;
        }
    }
}
