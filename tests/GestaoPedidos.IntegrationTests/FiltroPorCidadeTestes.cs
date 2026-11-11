using System;
using System.Linq;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Dados.Repositorios;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// ============================================================================
    /// FILTRO POR CIDADE - e por que ele PRECISA de teste de integracao
    /// ============================================================================
    ///
    /// O duble em memoria (ClienteRepositorioEmMemoria) implementa este mesmo
    /// filtro, e os testes de unidade passam contra ele. Entao por que repetir
    /// aqui, contra o banco de verdade?
    ///
    /// Porque o duble MENTE em dois pontos, e os dois importam:
    ///
    ///   1. COLLATION. O LocalDB cria o banco com SQL_Latin1_General_CP1_CI_AS.
    ///      Leia o sufixo: CI = ignora maiusculas; AS = Accent SENSITIVE, ou
    ///      seja, DIFERENCIA acentos ("Sao Paulo" nao acha "São Paulo"; para
    ///      ignorar acento seria _AI). O duble usa OrdinalIgnoreCase, que
    ///      tambem ignora caixa e diferencia acento - mas compara code points,
    ///      enquanto o banco compara pelas regras da collation. Sao parecidos
    ///      no caso comum e diferentes nas bordas; e um servidor instalado com
    ///      outra collation muda o comportamento sem tocar em uma linha de C#.
    ///      So o banco de verdade responde como o banco de verdade compara.
    ///
    ///   2. TRADUCAO PARA SQL. O filtro navega por um ComplexType
    ///      (c.Endereco.Cidade). Em memoria isso e so uma propriedade; no EF6 e
    ///      uma coluna de outro nome, e um erro de mapeamento so aparece quando
    ///      o LINQ vira SQL de verdade.
    ///
    /// >>> SAIBA ONDE O SEU DUBLE MENTE. <<<
    /// E a razao pela qual as duas suites existem: a de unidade prova a
    /// orquestracao, a de integracao prova o que so o banco sabe.
    /// </summary>
    [TestClass]
    public class FiltroPorCidadeTestes : TesteDeIntegracaoBase
    {
        private ClienteRepositorio _repositorio;
        private UnidadeDeTrabalho _unidadeDeTrabalho;

        /// <summary>
        /// Cidades com nome improvavel de propriedade.
        ///
        /// O banco de testes ja tem os clientes da CARGA INICIAL, entao filtrar
        /// por "Sao Paulo" traria registros do seed junto e o teste passaria (ou
        /// falharia) por motivos que nao controlo. Um nome unico por execucao
        /// isola o cenario sem precisar limpar o banco.
        /// </summary>
        private readonly string _cidadeA = "ZZCidade" + Guid.NewGuid().ToString("N").Substring(0, 8);
        private readonly string _cidadeB = "ZZCidade" + Guid.NewGuid().ToString("N").Substring(0, 8);

        [TestInitialize]
        public void PrepararRepositorio()
        {
            _repositorio = new ClienteRepositorio(Contexto);
            _unidadeDeTrabalho = new UnidadeDeTrabalho(Contexto);
        }

        [TestMethod]
        public void Filtrar_por_cidade_traz_apenas_os_clientes_daquela_cidade()
        {
            Adicionar("Cliente A1", _cidadeA);
            Adicionar("Cliente A2", _cidadeA);
            Adicionar("Cliente B1", _cidadeB);
            _unidadeDeTrabalho.Salvar();

            var resultado = _repositorio.Buscar(null, _cidadeA, null, new Paginacao(1, 50));

            Assert.AreEqual(2, resultado.TotalDeItens);
            Assert.IsTrue(resultado.Itens.All(c => c.Endereco.Cidade == _cidadeA));
        }

        /// <summary>
        /// Sem cidade informada, o filtro simplesmente nao se aplica - ele nao
        /// pode virar "WHERE Cidade = NULL", que no SQL nao casa com nada e
        /// devolveria uma lista vazia.
        ///
        /// Esse e o erro classico de filtro opcional, e o sintoma e sempre o
        /// mesmo: "a listagem some quando eu limpo o filtro".
        /// </summary>
        [TestMethod]
        public void Sem_cidade_informada_o_filtro_nao_se_aplica()
        {
            Adicionar("Cliente A1", _cidadeA);
            Adicionar("Cliente B1", _cidadeB);
            _unidadeDeTrabalho.Salvar();

            var comNull = _repositorio.Buscar(null, null, null, new Paginacao(1, 50));
            var comVazio = _repositorio.Buscar(null, "   ", null, new Paginacao(1, 50));

            Assert.IsTrue(comNull.TotalDeItens >= 2);
            Assert.AreEqual(comNull.TotalDeItens, comVazio.TotalDeItens,
                "String em branco tem que se comportar igual a ausencia de filtro.");
        }

        /// <summary>
        /// O filtro combina com os OUTROS filtros, e nao os substitui.
        ///
        /// Cada "if" do repositorio acrescenta um WHERE a mesma consulta. Se
        /// alguem trocar um deles por uma reatribuicao errada, dois filtros
        /// ativos passariam a devolver o resultado de um so - e a tela mostraria
        /// clientes inativos num filtro de "somente ativos".
        /// </summary>
        [TestMethod]
        public void Filtro_de_cidade_combina_com_o_filtro_de_situacao()
        {
            Adicionar("Cliente Ativo", _cidadeA);

            var inativo = NovoCliente("Cliente Inativo", _cidadeA);
            inativo.Inativar();
            Contexto.Set<Cliente>().Add(inativo);

            _unidadeDeTrabalho.Salvar();

            var ativos = _repositorio.Buscar(null, _cidadeA, apenasAtivos: true,
                                             paginacao: new Paginacao(1, 50));

            Assert.AreEqual(1, ativos.TotalDeItens);
            Assert.AreEqual("Cliente Ativo", ativos.Itens[0].Nome);
        }

        /// <summary>
        /// Comparacao EXATA, e nao "contem".
        ///
        /// Com Contains, filtrar por uma cidade traria tambem as cidades cujo
        /// nome a contem. E, pior para quem mantem o sistema: LIKE '%x%' nao usa
        /// indice, e o filtro que parecia barato vira varredura de tabela.
        /// </summary>
        [TestMethod]
        public void Filtro_de_cidade_e_exato_e_nao_por_trecho()
        {
            Adicionar("Cliente da cidade curta", _cidadeA);
            Adicionar("Cliente da cidade longa", _cidadeA + "Extensao");
            _unidadeDeTrabalho.Salvar();

            var resultado = _repositorio.Buscar(null, _cidadeA, null, new Paginacao(1, 50));

            Assert.AreEqual(1, resultado.TotalDeItens);
            Assert.AreEqual("Cliente da cidade curta", resultado.Itens[0].Nome);
        }

        /// <summary>
        /// A comparacao ignora MAIUSCULAS - e quem decide isso e o COLLATION do
        /// banco (SQL_Latin1_General_CP1_CI_AS: o CI), nao o codigo C#.
        ///
        /// Vale registrar isso em um teste justamente por NAO estar no codigo:
        /// nenhuma linha do repositorio menciona "ignorar caixa". Se alguem
        /// criar o banco com um collation case-sensitive, este teste falha e
        /// aponta a causa - em vez de o comportamento mudar em silencio.
        /// </summary>
        [TestMethod]
        public void Comparacao_de_cidade_ignora_maiusculas_por_causa_do_collation()
        {
            Adicionar("Cliente A1", _cidadeA);
            _unidadeDeTrabalho.Salvar();

            var resultado = _repositorio.Buscar(null, _cidadeA.ToUpperInvariant(), null,
                                                new Paginacao(1, 50));

            Assert.AreEqual(1, resultado.TotalDeItens);
        }

        /// <summary>
        /// O indice que o repositorio assume existir EXISTE no banco.
        ///
        /// ClienteRepositorio.Buscar escolhe "==" em vez de Contains em parte
        /// porque a igualdade pode usar o indice de Cidade. Esse indice nao
        /// esta em nenhuma linha de C# que o repositorio enxergue: esta no
        /// ClienteMap e na migration AdicionaIndiceDeCidade. Se alguem apagar
        /// um dos dois, o filtro continua CORRETO e passa a varrer a tabela -
        /// nada quebra, nada avisa. Este teste e o aviso.
        ///
        /// E a mesma ideia do teste de indice UNIQUE em ClienteRepositorioTestes:
        /// o que so o banco sabe, so o banco prova.
        /// </summary>
        [TestMethod]
        public void Indice_de_cidade_existe_no_banco()
        {
            var quantidade = Contexto.Database
                .SqlQuery<int>("SELECT COUNT(*) FROM sys.indexes WHERE name = @p0", "IX_Clientes_Cidade")
                .Single();

            Assert.AreEqual(1, quantidade, "O indice IX_Clientes_Cidade nao existe - veja ClienteMap.cs e a migration AdicionaIndiceDeCidade.");
        }

        /// <summary>
        /// A lista de cidades para o combo vem SEM repeticoes e ordenada.
        ///
        /// Ela tambem inclui cidades que so tem clientes inativos - de proposito.
        /// Escondendo essas cidades, o filtro "inativos de tal cidade" ficaria
        /// inalcancavel pela tela.
        /// </summary>
        [TestMethod]
        public void Listar_cidades_devolve_valores_distintos_e_ordenados()
        {
            Adicionar("Cliente A1", _cidadeA);
            Adicionar("Cliente A2", _cidadeA);

            var inativo = NovoCliente("Cliente B1", _cidadeB);
            inativo.Inativar();
            Contexto.Set<Cliente>().Add(inativo);

            _unidadeDeTrabalho.Salvar();

            var cidades = _repositorio.ListarCidades();

            Assert.AreEqual(1, cidades.Count(c => c == _cidadeA), "Cidade repetida no combo.");
            Assert.IsTrue(cidades.Contains(_cidadeB), "Cidade so com inativos precisa aparecer.");

            var apenasAsDoTeste = cidades.Where(c => c == _cidadeA || c == _cidadeB).ToList();
            CollectionAssert.AreEqual(apenasAsDoTeste.OrderBy(c => c, StringComparer.Ordinal).ToList(),
                                      apenasAsDoTeste,
                                      "A lista precisa vir ordenada do banco.");
        }

        // =====================================================================

        private void Adicionar(string nome, string cidade)
        {
            Contexto.Set<Cliente>().Add(NovoCliente(nome, cidade));
        }

        private static Cliente NovoCliente(string nome, string cidade)
        {
            return Cliente.Criar(
                nome,
                Email.De(GeradorDeDadosDeTeste.Email("cidade")),
                Documento.De(GeradorDeDadosDeTeste.Cpf()),
                "(11) 90000-0000",
                Endereco.Criar("Rua das Flores", "100", null, "Centro", cidade, "SP", "01010000"),
                DateTime.UtcNow);
        }
    }
}
