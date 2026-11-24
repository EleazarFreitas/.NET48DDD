using System.Data.Entity;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;
using GestaoPedidos.Domain.Produtos;
using GestaoPedidos.Domain.Seguranca;
using GestaoPedidos.Infrastructure.Dados.Mapeamentos;
using GestaoPedidos.Infrastructure.Identidade;
using Microsoft.AspNet.Identity.EntityFramework;

namespace GestaoPedidos.Infrastructure.Dados
{
    /// <summary>
    /// O DbContext da aplicacao - a ponte entre os objetos C# e o SQL Server.
    ///
    /// === O QUE UM DbContext FAZ (leia isto antes de mexer em qualquer repositorio) ===
    ///
    /// 1. MAPEIA classes para tabelas (as configuracoes na pasta Mapeamentos).
    /// 2. TRADUZ LINQ para SQL. "db.Clientes.Where(c => c.Ativo)" vira
    ///    "SELECT ... FROM Clientes WHERE Ativo = 1".
    /// 3. RASTREIA ALTERACOES (change tracking). Ao carregar um cliente, ele
    ///    guarda uma copia dos valores originais. No SaveChanges, compara e gera
    ///    UPDATE apenas das colunas que mudaram. É por isso que nao existe um
    ///    metodo "Atualizar" nos nossos repositorios.
    /// 4. É UMA UNIDADE DE TRABALHO. Um SaveChanges = uma transacao. Se qualquer
    ///    comando falhar, o banco faz rollback de todos.
    /// 5. É UM CACHE DE IDENTIDADE. Pedir o cliente 5 duas vezes no mesmo contexto
    ///    devolve o MESMO objeto, e o segundo pedido nem vai ao banco.
    ///
    /// === TEMPO DE VIDA: UM POR REQUISICAO ===
    /// Isto é configurado no container de DI (InstancePerRequest). Motivos:
    ///   - um DbContext NAO é thread-safe;
    ///   - se fosse singleton, o cache cresceria sem parar ate estourar a memoria
    ///     e voce veria dados velhos (um usuario alterando registro e outro vendo
    ///     a versao antiga);
    ///   - se fosse um por repositorio, cada um teria a sua propria transacao e o
    ///     "tudo ou nada" do caso de uso deixaria de existir.
    ///
    /// === POR QUE UM SO CONTEXTO, INCLUINDO O IDENTITY? ===
    /// Herdamos de IdentityDbContext para que as tabelas do Identity (AspNetUsers,
    /// AspNetRoles...) e as do negocio fiquem no MESMO banco e no MESMO contexto.
    /// Vantagens praticas: uma unica connection string, um unico conjunto de
    /// migrations e a possibilidade de gravar usuario e dado de negocio na mesma
    /// transacao sem nenhum esforco. Dois contextos separados tambem conseguem
    /// isso no EF6 - compartilhando a mesma DbConnection e chamando
    /// Database.UseTransaction nos dois -, mas ai cada caso de uso precisaria
    /// lembrar de montar esse compartilhamento. Com um contexto so, a garantia
    /// vem de graca. (Transacao DISTRIBUIDA, via MSDTC, so seria necessaria
    /// com duas CONEXOES abertas ao mesmo tempo - que é exatamente o que
    /// acontece no UsuariosController da area Admin; veja o comentario la.)
    /// </summary>
    public class BancoDeDados : IdentityDbContext<Usuario>
    {
        /// <summary>
        /// "GestaoPedidos" é o NOME da connection string no Web.config, nao a
        /// string em si. Nunca deixe servidor/usuario/senha dentro do codigo:
        /// alem de ser risco de seguranca (vai para o controle de versao), impede
        /// ter um banco por ambiente.
        /// </summary>
        public BancoDeDados() : base("GestaoPedidos")
        {
            // === LAZY LOADING DESLIGADO - DECISAO IMPORTANTE ===
            //
            // Com lazy loading ligado (o padrao do EF6), acessar pedido.Itens
            // dispara um SELECT escondido. Dentro de um foreach sobre 100 pedidos,
            // isso vira 100 consultas sem ninguem escrever uma linha de consulta:
            // é o problema N+1, e a causa mais comum de tela lenta com EF.
            //
            // Pior: funciona perfeitamente com os 10 registros de teste e so
            // aparece em producao.
            //
            // Desligando, quem precisa de dados relacionados PRECISA pedir com
            // Include(). Fica explicito, visivel na revisao de codigo e sob
            // controle. O custo é digitar Include - barato pelo que evita.
            Configuration.LazyLoadingEnabled = false;
            Configuration.ProxyCreationEnabled = false;
        }

        // Cada DbSet é uma tabela consultavel. Sao "internal" de proposito: so a
        // Infrastructure acessa. Se fossem public, um Controller poderia receber o
        // BancoDeDados e sair fazendo consulta direto da camada de apresentacao -
        // exatamente o que a arquitetura em camadas existe para impedir.
        //
        // === POR QUE "get { return Set<T>(); }" E NAO "{ get; set; }"? ===
        //
        // Esta é uma pegadinha real do EF6 que custa tempo de quem nao conhece.
        //
        // Na inicializacao, o DbContext procura as propriedades DbSet da classe e
        // as preenche sozinho - mas ele SO ENXERGA AS PUBLICAS. Com
        // "internal DbSet<Cliente> Clientes { get; set; }", a propriedade fica
        // NULA e o primeiro acesso estoura um NullReferenceException vindo de
        // dentro do EF, sem nenhuma pista de que a causa foi o modificador de
        // acesso.
        //
        // Set<T>() resolve: ele busca o DbSet no modelo na hora da chamada, entao
        // nao depende da descoberta automatica e funciona com qualquer
        // visibilidade. Assim mantemos o encapsulamento sem brigar com o ORM.
        // (O EF guarda o DbSet em cache interno, entao nao ha custo por chamada.)
        internal DbSet<Cliente> Clientes { get { return Set<Cliente>(); } }
        internal DbSet<Categoria> Categorias { get { return Set<Categoria>(); } }
        internal DbSet<Produto> Produtos { get { return Set<Produto>(); } }
        internal DbSet<Pedido> Pedidos { get { return Set<Pedido>(); } }
        internal DbSet<ItemDoPedido> ItensDePedido { get { return Set<ItemDoPedido>(); } }
        internal DbSet<Pagamento> Pagamentos { get { return Set<Pagamento>(); } }
        internal DbSet<RegistroDeAuditoria> RegistrosDeAuditoria { get { return Set<RegistroDeAuditoria>(); } }
        internal DbSet<CodigoDeVerificacao> CodigosDeVerificacao { get { return Set<CodigoDeVerificacao>(); } }

        public static BancoDeDados Criar()
        {
            return new BancoDeDados();
        }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            // Obrigatorio: cria o mapeamento das tabelas do ASP.NET Identity.
            // Esquecer esta linha gera um erro confuso sobre "AspNetUsers".
            base.OnModelCreating(modelBuilder);

            // === VALUE OBJECTS COMO COMPLEX TYPES ===
            //
            // Um ComplexType nao vira tabela: ele vira COLUNAS na tabela do dono.
            // O Endereco do cliente, por exemplo, nao cria "EnderecosClientes" -
            // ele adiciona Logradouro, Cidade, Uf... direto em Clientes.
            //
            // É exatamente o que queremos: o endereco nao tem vida propria, nao
            // tem Id e nao é consultado sozinho. Transformar todo Value Object em
            // tabela geraria dezenas de JOINs para montar uma tela simples.
            modelBuilder.ComplexType<Email>();
            modelBuilder.ComplexType<Documento>();
            modelBuilder.ComplexType<Endereco>();
            modelBuilder.ComplexType<Dinheiro>();

            // Cada agregado tem o seu arquivo de mapeamento. Poderiamos usar
            // atributos ([Table], [Column]) nas entidades, mas isso obrigaria o
            // Domain a referenciar o EntityFramework - justamente o que a
            // arquitetura evita. Com Fluent API, TODA a configuracao de
            // persistencia fica na Infrastructure, e o Domain permanece limpo.
            modelBuilder.Configurations.Add(new ClienteMap());
            modelBuilder.Configurations.Add(new CategoriaMap());
            modelBuilder.Configurations.Add(new ProdutoMap());
            modelBuilder.Configurations.Add(new PedidoMap());
            modelBuilder.Configurations.Add(new ItemDoPedidoMap());
            modelBuilder.Configurations.Add(new PagamentoMap());
            modelBuilder.Configurations.Add(new RegistroDeAuditoriaMap());
            modelBuilder.Configurations.Add(new CodigoDeVerificacaoMap());
        }
    }
}
