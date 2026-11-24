using System;
using System.Data.Entity;
using System.Linq;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;

namespace GestaoPedidos.Infrastructure.Dados.Repositorios
{
    public class PedidoRepositorio : IPedidoRepositorio
    {
        private readonly BancoDeDados _contexto;

        public PedidoRepositorio(BancoDeDados contexto)
        {
            _contexto = contexto;
        }

        public Pedido ObterPorId(int id)
        {
            return _contexto.Pedidos.Find(id);
        }

        /// <summary>
        /// Carrega o pedido com itens e pagamento em UMA consulta.
        ///
        /// === O QUE O Include() FAZ ===
        /// Ele gera um LEFT JOIN, trazendo pedido + itens + pagamento de uma vez.
        /// Isso é "eager loading" (carregamento antecipado).
        ///
        /// Sem Include, com o lazy loading DESLIGADO (como neste projeto),
        /// pedido.Itens viria VAZIO - e esse é um dos bugs mais confusos para
        /// quem esta comecando: o pedido existe, tem itens no banco, mas a tela
        /// mostra a lista vazia e nao ha erro nenhum.
        ///
        /// >>> Se um dia uma lista relacionada aparecer vazia sem motivo,
        /// >>> a primeira coisa a verificar é se falta um Include. <<<
        ///
        /// Com lazy loading LIGADO funcionaria "magicamente", mas dispararia um
        /// SELECT escondido a cada acesso - o problema N+1. Preferimos explicito.
        ///
        /// CUIDADO COM EXCESSO DE Include: cada um multiplica as linhas do JOIN.
        /// Tres colecoes no mesmo Include geram um produto cartesiano que pode
        /// trazer milhares de linhas repetidas. Aqui sao apenas duas e uma delas
        /// é 1-para-1, entao esta seguro.
        /// </summary>
        public Pedido ObterCompletoPorId(int id)
        {
            return _contexto.Pedidos
                .Include(p => p.ItensParaPersistencia)
                .Include(p => p.Pagamento)
                .FirstOrDefault(p => p.Id == id);
        }

        public ResultadoPaginado<Pedido> Buscar(string termoDeBusca, int? clienteId, StatusDoPedido? status,
                                                DateTime? dataInicial, DateTime? dataFinal, Paginacao paginacao)
        {
            // Include aqui tambem, porque a listagem mostra a quantidade de itens
            // e o total do pedido - e ambos sao calculados a partir dos itens.
            //
            // ALTERNATIVA MAIS RAPIDA (e mais complexa): projetar direto para um
            // DTO com Select, deixando o SQL Server somar os itens com um
            // subselect. Isso evitaria trazer os itens para a memoria. Nao fizemos
            // porque, no volume deste projeto, o ganho nao compensa a perda de
            // legibilidade - e porque otimizar antes de medir é desperdicio.
            // O caminho de projecao esta demonstrado em ConsultaDeRelatorios.cs.
            var consulta = _contexto.Pedidos
                .AsNoTracking()
                .Include(p => p.ItensParaPersistencia)
                .Include(p => p.Pagamento)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(termoDeBusca))
            {
                var termo = termoDeBusca.Trim();
                consulta = consulta.Where(p => p.Numero.Contains(termo));
            }

            if (clienteId.HasValue)
                consulta = consulta.Where(p => p.ClienteId == clienteId.Value);

            if (status.HasValue)
                consulta = consulta.Where(p => p.Status == status.Value);

            if (dataInicial.HasValue)
                consulta = consulta.Where(p => p.DataDeCriacaoUtc >= dataInicial.Value);

            if (dataFinal.HasValue)
            {
                // ARMADILHA CLASSICA DE FILTRO POR DATA:
                // o usuario escolhe "ate 31/03", que chega como 31/03 00:00:00.
                // Filtrar por "<= 31/03 00:00" esconderia TODOS os pedidos feitos
                // durante o dia 31. Por isso somamos um dia e usamos "<".
                var limite = dataFinal.Value.Date.AddDays(1);
                consulta = consulta.Where(p => p.DataDeCriacaoUtc < limite);
            }

            var total = consulta.Count();

            var itens = consulta
                // Mais recentes primeiro: é o que o usuario espera em uma lista de
                // pedidos. O segundo criterio (Id) desempata pedidos criados no
                // mesmo instante, garantindo ordem estavel entre paginas.
                .OrderByDescending(p => p.DataDeCriacaoUtc)
                .ThenByDescending(p => p.Id)
                .Skip(paginacao.QuantidadeAPular)
                .Take(paginacao.Tamanho)
                .ToList();

            return new ResultadoPaginado<Pedido>(itens, total, paginacao.Pagina, paginacao.Tamanho);
        }

        /// <summary>
        /// Gera o proximo numero do ano: PED-2026-000001, PED-2026-000002...
        ///
        /// ====================================================================
        /// ESTE METODO É O UNICO SQL ESCRITO A MAO DO PROJETO INTEIRO.
        /// Vale entender por que ele precisa existir.
        /// ====================================================================
        ///
        /// === O PROBLEMA: DUAS REQUISICOES AO MESMO TEMPO ===
        ///
        /// "Ler o maior numero e somar 1" parece trivial, e é exatamente o tipo
        /// de codigo que funciona em toda a fase de testes e quebra no primeiro
        /// dia movimentado:
        ///
        ///     Requisicao A          Requisicao B
        ///     -----------------------------------------
        ///     le o maior: 41
        ///                           le o maior: 41
        ///     grava PED-...-000042
        ///                           grava PED-...-000042   <- colisao
        ///
        /// As duas leram ANTES de qualquer uma gravar. Isso se chama condicao de
        /// corrida, e nao da para resolver em C#: as duas requisicoes estao em
        /// threads diferentes, e num servidor com duas instancias, em maquinas
        /// diferentes. Um "lock" do C# nao alcanca a outra maquina. Quem tem a
        /// visao global do estado é o BANCO - entao a solucao mora nele.
        ///
        /// === A SOLUCAO: UPDLOCK, HOLDLOCK ===
        ///
        /// Os dois "hints" abaixo fazem o SQL Server travar a FAIXA de chaves do
        /// indice UX_Pedidos_Numero que comeca com o prefixo do ano:
        ///
        ///   UPDLOCK  - pega um bloqueio de atualizacao ja na LEITURA, em vez do
        ///              bloqueio compartilhado normal. Dois leitores simultaneos
        ///              nao passam juntos.
        ///   HOLDLOCK - segura esse bloqueio ate o fim da TRANSACAO (e nao ate o
        ///              fim do comando), e trava tambem a faixa VAZIA entre as
        ///              chaves - é o que impede a requisicao B de inserir um
        ///              numero novo enquanto A ainda esta decidindo.
        ///
        /// Resultado: a requisicao B espera A terminar, le o numero ja gravado e
        /// gera o seguinte. Sem colisao e sem buraco na sequencia.
        ///
        /// === O QUE ISSO EXIGE DE QUEM CHAMA ===
        ///
        /// HOLDLOCK so vale ate o fim da transacao - se nao houver transacao, o
        /// bloqueio morre no fim deste comando e a protecao evapora. Por isso
        /// PedidoAppServico.Criar envolve geracao + INSERT em
        /// ExecutarEmTransacao. Nao é um detalhe opcional: sem a transacao, este
        /// metodo volta a ter a condicao de corrida.
        ///
        /// === E O PRECO? ===
        ///
        /// Criacoes simultaneas de pedido passam a ser SERIALIZADAS enquanto a
        /// transacao durar (milissegundos). Para um numero de documento que
        /// precisa ser unico e sequencial, esse é o preco normal - e a
        /// alternativa (SEQUENCE do SQL Server) é mais rapida, porem deixa
        /// buracos na numeracao quando uma transacao falha, o que costuma ser
        /// inaceitavel em documento fiscal.
        ///
        /// Continua existindo, como ultima barreira, o indice UNICO em
        /// Pedidos.Numero: mesmo que alguem chame este metodo fora de uma
        /// transacao, o banco recusa o duplicado. Trava de aplicacao da a boa
        /// experiencia; constraint no banco da a garantia. Tenha as duas.
        /// </summary>
        public string GerarProximoNumero(int ano)
        {
            var prefixo = string.Format("PED-{0}-", ano);

            // O parametro vai como @p0 (SqlQuery parametriza), nunca concatenado
            // na string - a mesma regra que vale para o LINQ vale aqui, e aqui
            // ela é responsabilidade SUA, porque nao ha ORM traduzindo nada.
            //
            // MAX() sobre o indice é uma operacao barata: o SQL Server pega a
            // ultima chave da faixa, sem varrer a tabela.
            var ultimoNumero = _contexto.Database
                .SqlQuery<string>(
                    "SELECT MAX(Numero) FROM dbo.Pedidos WITH (UPDLOCK, HOLDLOCK) WHERE Numero LIKE @p0",
                    prefixo + "%")
                .FirstOrDefault();

            var proximoSequencial = 1;

            if (!string.IsNullOrEmpty(ultimoNumero))
            {
                int ultimoSequencial;

                // TryParse e nao Parse: se alguem gravar um numero fora do padrao
                // direto no banco, preferimos recomecar do 1 (e deixar o indice
                // unico recusar, se for o caso) a derrubar a criacao de pedidos
                // com FormatException. Entrada estranha nao deve virar erro 500.
                if (int.TryParse(ultimoNumero.Substring(prefixo.Length), out ultimoSequencial))
                    proximoSequencial = ultimoSequencial + 1;
            }

            return prefixo + proximoSequencial.ToString("D6");
        }

        public void Adicionar(Pedido pedido)
        {
            _contexto.Pedidos.Add(pedido);
        }
    }
}
