using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Infrastructure.Dados.Repositorios
{
    /// <summary>
    /// Implementacao EF6 do IClienteRepositorio.
    ///
    /// ===================================================================
    /// ESTE ARQUIVO É O MELHOR LUGAR DO PROJETO PARA ENTENDER O EF6.
    /// Leia os comentarios do metodo Buscar() com atencao: quase todo problema
    /// de performance que voce vai encontrar na vida real esta explicado la.
    /// ===================================================================
    /// </summary>
    public class ClienteRepositorio : IClienteRepositorio
    {
        private readonly BancoDeDados _contexto;

        /// <summary>
        /// O DbContext é INJETADO, nunca criado aqui com "new".
        ///
        /// Se cada repositorio criasse o seu, o caso de uso de Pedido teria um
        /// contexto para Pedido, outro para Produto e outro para Auditoria - ou
        /// seja, TRES transacoes separadas. O "tudo ou nada" deixaria de existir e
        /// um erro no meio deixaria o banco inconsistente.
        ///
        /// O container entrega o MESMO contexto para todos os repositorios da
        /// mesma requisicao (InstancePerRequest).
        /// </summary>
        public ClienteRepositorio(BancoDeDados contexto)
        {
            _contexto = contexto;
        }

        public Cliente ObterPorId(int id)
        {
            // Find() antes de Where(): ele primeiro olha o CACHE do contexto e so
            // vai ao banco se o objeto ainda nao tiver sido carregado nesta
            // requisicao. Em um caso de uso que toca o mesmo cliente duas vezes,
            // isso economiza uma ida ao banco.
            //
            // E note que NAO usamos AsNoTracking aqui: este metodo alimenta
            // operacoes de ESCRITA, e sem o rastreamento o EF nao teria como
            // descobrir o que mudou e nao geraria UPDATE nenhum.
            return _contexto.Clientes.Find(id);
        }

        /// <summary>
        /// Carrega varios clientes em UMA consulta - a solucao para o N+1.
        ///
        /// O "lista.Contains(c.Id)" vira "WHERE Id IN (1, 2, 3, ...)" no SQL Server.
        ///
        /// COMPARE COM ObterPorId LOGO ACIMA E REPARE NAS DUAS DIFERENCAS:
        ///
        /// 1. Aqui HA AsNoTracking, la NAO ha. Nao é inconsistencia: ObterPorId
        ///    alimenta ESCRITA (o EF precisa rastrear para gerar o UPDATE), e este
        ///    metodo alimenta apenas a TELA de listagem. Rastrear 100 clientes que
        ///    ninguem vai alterar so gasta memoria.
        ///    Note que o gemeo IProdutoRepositorio.ObterPorIds faz o OPOSTO - la
        ///    os produtos SAO alterados (baixa de estoque), entao ele nao usa
        ///    AsNoTracking. Mesmo nome de metodo, decisao contraria, porque o uso
        ///    é outro. É o uso que manda, nao o nome.
        ///
        /// 2. Este metodo NAO usa o cache do contexto como o Find() faz. Uma
        ///    consulta com Where sempre vai ao banco.
        ///
        /// LIMITE IMPORTANTE: o SQL Server aceita no maximo 2.100 parametros por
        /// comando. Aqui os ids vem de UMA pagina de pedidos (no maximo 100),
        /// entao nunca chegamos perto. Se um dia usar esse padrao com uma lista
        /// sem limite de tamanho, saiba que ele quebra.
        ///
        /// O "if (!lista.Any())" nao é frescura: sem ele, uma lista vazia geraria
        /// "WHERE Id IN ()", que é SQL invalido em algumas versoes e uma ida
        /// inutil ao banco em todas.
        /// </summary>
        public IReadOnlyList<Cliente> ObterPorIds(IEnumerable<int> ids)
        {
            var lista = ids.Distinct().ToList();

            if (!lista.Any()) return new List<Cliente>();

            return _contexto.Clientes.AsNoTracking()
                            .Where(c => lista.Contains(c.Id))
                            .ToList();
        }

        public bool ExisteComDocumento(string numeroDoDocumento, int? idParaIgnorar = null)
        {
            // Any() vira "SELECT CASE WHEN EXISTS(SELECT 1 ...) THEN 1 ELSE 0 END"
            // no SQL gerado pelo EF6: o banco para na primeira linha encontrada
            // e devolve um unico bit. (Ligue Database.Log para ver - veja
            // docs/docs.md, secao 24.)
            //
            // O ERRO COMUM aqui seria escrever:
            //     _contexto.Clientes.ToList().Any(c => ...)
            // O ToList() traz a TABELA INTEIRA para a memoria e so entao filtra.
            // Funciona com 50 clientes e derruba a aplicacao com 500 mil.
            //
            // REGRA PRATICA: enquanto voce encadeia Where/Any/Count sobre um
            // IQueryable, tudo vira SQL. No momento em que voce chama ToList(),
            // First() ou foreach, a consulta é EXECUTADA e o que vier depois roda
            // em memoria, no servidor de aplicacao.
            return _contexto.Clientes.Any(c =>
                c.Documento.Numero == numeroDoDocumento &&
                (idParaIgnorar == null || c.Id != idParaIgnorar.Value));
        }

        public bool ExisteComEmail(string email, int? idParaIgnorar = null)
        {
            var normalizado = (email ?? string.Empty).Trim().ToLowerInvariant();

            return _contexto.Clientes.Any(c =>
                c.Email.Valor == normalizado &&
                (idParaIgnorar == null || c.Id != idParaIgnorar.Value));
        }

        public ResultadoPaginado<Cliente> Buscar(string termoDeBusca, string cidade,
                                                 bool? apenasAtivos, Paginacao paginacao)
        {
            // PASSO 1 - montar a consulta SEM executar.
            //
            // AsNoTracking(): estes clientes vao apenas para a TELA, ninguem vai
            // altera-los. Sem o rastreamento, o EF nao precisa guardar uma copia
            // dos valores originais de cada objeto - em listagens grandes isso
            // reduz bastante memoria e tempo. Use AsNoTracking em TODA consulta
            // de leitura; nunca use quando for alterar e salvar.
            //
            // REPARE QUE O TIPO ESTA DECLARADO, sem "var". Nao é estilo, é
            // necessidade: AsNoTracking() devolve DbQuery<Cliente>, entao com
            // "var" a variavel ficaria DbQuery e as reatribuicoes de Where()
            // abaixo (que devolvem IQueryable) nao compilariam. O erro que
            // aparece e "nao é possivel converter IQueryable em DbQuery", e ele
            // confunde muita gente. Declarar IQueryable resolve.
            IQueryable<Cliente> consulta = _contexto.Clientes.AsNoTracking();

            // PASSO 2 - filtros condicionais.
            //
            // Cada "if" acrescenta um WHERE. Como nada foi executado ainda, o
            // EF junta tudo em UMA consulta so no fim.
            if (!string.IsNullOrWhiteSpace(termoDeBusca))
            {
                var termo = termoDeBusca.Trim();

                // Contains() vira LIKE '%termo%'. Repare que o parametro NAO é
                // concatenado na string SQL: o EF sempre gera SQL parametrizado,
                // o que elimina SQL Injection por construcao. É por isso que voce
                // nunca deve montar SQL com string em lugar nenhum do sistema.
                //
                // ATENCAO A PERFORMANCE: LIKE '%x%' (com % no inicio) NAO usa
                // indice - o banco le a tabela inteira. Aceitavel no volume deste
                // projeto. Em producao com milhoes de linhas, a solucao seria
                // Full-Text Search do SQL Server, nao um indice comum.
                consulta = consulta.Where(c =>
                    c.Nome.Contains(termo) ||
                    c.Email.Valor.Contains(termo) ||
                    c.Documento.Numero.Contains(termo));
            }

            // FILTRO POR CIDADE - comparacao EXATA, nao Contains.
            //
            // A diferenca importa por dois motivos. O primeiro é correcao: com
            // Contains, filtrar por "Sao Paulo" tambem traria "Sao Paulo do Sul".
            // O segundo e performance: "=" usa o indice IX_Clientes_Cidade (veja
            // ClienteMap.cs e a migration AdicionaIndiceDeCidade), enquanto
            // LIKE '%...%' obriga a varrer a tabela mesmo com indice.
            //
            // Este comentario ja afirmou "usa o indice" numa epoca em que o
            // indice NAO existia - o filtro continuava correto e ninguem notava
            // a varredura. Por isso FiltroPorCidadeTestes confere no sys.indexes
            // que ele esta la: o que so o banco sabe, so o banco prova.
            //
            // A cidade vem de um combo montado por ListarCidades(), entao o
            // usuario escolhe um valor que existe - digitacao livre nao entra
            // aqui. Ainda assim o parametro é tratado como texto qualquer: se
            // vier algo inexistente, o resultado é uma lista vazia, nao um erro.
            if (!string.IsNullOrWhiteSpace(cidade))
            {
                var cidadeFiltrada = cidade.Trim();
                consulta = consulta.Where(c => c.Endereco.Cidade == cidadeFiltrada);
            }

            if (apenasAtivos.HasValue)
                consulta = consulta.Where(c => c.Ativo == apenasAtivos.Value);

            // PASSO 3 - contar o total (para montar a paginacao).
            //
            // Esta é a PRIMEIRA ida ao banco: "SELECT COUNT(*) ... WHERE ...".
            // Precisamos dela para saber quantas paginas existem. Sao duas
            // consultas no total (COUNT + pagina), e isso é o correto: a
            // alternativa - trazer tudo e contar em memoria - é justamente o que
            // estamos evitando.
            var total = consulta.Count();

            // PASSO 4 - ordenar e paginar NO BANCO.
            //
            // O OrderBy é OBRIGATORIO antes de Skip/Take: sem ordenacao definida,
            // o SQL Server nao garante a ordem das linhas, e o mesmo registro pode
            // aparecer na pagina 1 e na pagina 2. O EF6 ate lanca erro se voce
            // tentar Skip sem OrderBy.
            //
            // Skip/Take viram OFFSET/FETCH NEXT: o banco devolve apenas as linhas
            // da pagina (25 por padrao - veja Paginacao.TamanhoPadrao), nao a
            // tabela inteira.
            var itens = consulta
                .OrderBy(c => c.Nome)
                .Skip(paginacao.QuantidadeAPular)
                .Take(paginacao.Tamanho)
                .ToList();   // <- SEGUNDA (e ultima) ida ao banco

            return new ResultadoPaginado<Cliente>(itens, total, paginacao.Pagina, paginacao.Tamanho);
        }

        /// <summary>
        /// Cidades distintas, direto do banco.
        ///
        /// Repare no que a consulta NAO faz: nao traz Cliente nenhum. O Select
        /// antes do Distinct faz o SQL Server devolver apenas a coluna Cidade, ja
        /// sem repeticoes e ja ordenada - o servidor de aplicacao recebe uma
        /// lista de strings curta, em vez de milhares de objetos para filtrar.
        ///
        /// Esta consulta ignora ativo/inativo de proposito: o combo serve para
        /// FILTRAR, e esconder uma cidade que so tem clientes inativos faria o
        /// filtro "inativos de Curitiba" ficar inalcancavel pela tela.
        /// </summary>
        public IReadOnlyList<string> ListarCidades()
        {
            return _contexto.Clientes.AsNoTracking()
                            .Select(c => c.Endereco.Cidade)
                            .Distinct()
                            .OrderBy(cidade => cidade)
                            .ToList();
        }

        public void Adicionar(Cliente cliente)
        {
            // Add() apenas MARCA a entidade como "a inserir" no contexto.
            // Nada vai para o banco aqui - o INSERT so acontece no
            // IUnidadeDeTrabalho.Salvar(). Isso é o que permite ao caso de uso
            // agrupar varias operacoes na mesma transacao.
            _contexto.Clientes.Add(cliente);
        }
    }
}
