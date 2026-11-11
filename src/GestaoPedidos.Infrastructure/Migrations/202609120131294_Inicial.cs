namespace GestaoPedidos.Infrastructure.Migrations
{
    using System;
    using System.Data.Entity.Migrations;

    /// <summary>
    /// MIGRATION INICIAL - cria todo o banco do zero.
    ///
    /// Este arquivo foi GERADO pelo Entity Framework (Add-Migration) a partir do
    /// modelo e dos mapeamentos em Dados/Mapeamentos. Depois, DUAS chaves
    /// estrangeiras foram acrescentadas a mao no fim do Up() - veja o comentario
    /// "FKs ACRESCENTADAS MANUALMENTE" la embaixo para entender por que.
    ///
    /// === COMO LER UMA MIGRATION ===
    ///   Up()   = aplicar a mudanca (o que roda no Update-Database).
    ///   Down() = desfazer a mudanca (roda ao voltar para uma versao anterior).
    ///
    /// === O QUE PROCURAR AO REVISAR UMA MIGRATION ===
    /// Sempre leia a migration gerada ANTES de aplicar, especialmente procurando:
    ///   - DropColumn / DropTable  -> PERDA DE DADOS. Renomear uma propriedade faz
    ///                                o EF gerar Drop + Add, e os dados da coluna
    ///                                somem. O correto nesse caso e trocar por
    ///                                RenameColumn a mao.
    ///   - AlterColumn reduzindo tamanho -> pode truncar ou falhar em producao.
    ///   - indices faltando em tabela grande -> a migration pode demorar horas.
    ///
    /// Em producao, nunca rode Update-Database direto no banco. Gere o script
    /// (Update-Database -Script), revise o SQL e aplique em janela controlada.
    /// </summary>
    public partial class Inicial : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "dbo.Categorias",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Nome = c.String(nullable: false, maxLength: 80),
                        Descricao = c.String(maxLength: 300),
                        Ativa = c.Boolean(nullable: false),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Nome, unique: true, name: "UX_Categorias_Nome");
            
            CreateTable(
                "dbo.Clientes",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Nome = c.String(nullable: false, maxLength: 150),
                        Email = c.String(nullable: false, maxLength: 160),
                        Documento = c.String(nullable: false, maxLength: 14),
                        TipoDeDocumento = c.Int(nullable: false),
                        Telefone = c.String(maxLength: 20),
                        Logradouro = c.String(nullable: false, maxLength: 200),
                        NumeroDoEndereco = c.String(nullable: false, maxLength: 20),
                        Complemento = c.String(maxLength: 100),
                        Bairro = c.String(nullable: false, maxLength: 100),
                        Cidade = c.String(nullable: false, maxLength: 100),
                        Uf = c.String(nullable: false, maxLength: 2, fixedLength: true),
                        Cep = c.String(nullable: false, maxLength: 8, fixedLength: true),
                        Ativo = c.Boolean(nullable: false),
                        DataDeCadastroUtc = c.DateTime(nullable: false),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Nome, name: "IX_Clientes_Nome")
                .Index(t => t.Email, unique: true, name: "UX_Clientes_Email")
                .Index(t => t.Documento, unique: true, name: "UX_Clientes_Documento")
                .Index(t => t.Ativo, name: "IX_Clientes_Ativo");
            
            CreateTable(
                "dbo.CodigosDeVerificacao",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        UsuarioId = c.String(nullable: false, maxLength: 128),
                        Proposito = c.Int(nullable: false),
                        CodigoHash = c.String(nullable: false, maxLength: 128),
                        CriadoEmUtc = c.DateTime(nullable: false),
                        ExpiraEmUtc = c.DateTime(nullable: false),
                        Tentativas = c.Int(nullable: false),
                        UtilizadoEmUtc = c.DateTime(),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.UsuarioId, name: "IX_Codigos_Usuario");
            
            CreateTable(
                "dbo.ItensDePedido",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        PedidoId = c.Int(nullable: false),
                        ProdutoId = c.Int(nullable: false),
                        NomeDoProduto = c.String(nullable: false, maxLength: 150),
                        PrecoUnitario = c.Decimal(nullable: false, precision: 18, scale: 2),
                        Quantidade = c.Int(nullable: false),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.Pedidos", t => t.PedidoId, cascadeDelete: true)
                .Index(t => t.PedidoId)
                .Index(t => t.ProdutoId, name: "IX_ItensDePedido_ProdutoId");
            
            CreateTable(
                "dbo.Pagamentos",
                c => new
                    {
                        PedidoId = c.Int(nullable: false),
                        Forma = c.Int(nullable: false),
                        Valor = c.Decimal(nullable: false, precision: 18, scale: 2),
                        DataDeConfirmacaoUtc = c.DateTime(nullable: false),
                        IdentificadorDaTransacao = c.String(nullable: false, maxLength: 50),
                    })
                .PrimaryKey(t => t.PedidoId)
                .ForeignKey("dbo.Pedidos", t => t.PedidoId, cascadeDelete: true)
                .Index(t => t.PedidoId);
            
            CreateTable(
                "dbo.Pedidos",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Numero = c.String(nullable: false, maxLength: 20),
                        ClienteId = c.Int(nullable: false),
                        Status = c.Int(nullable: false),
                        DataDeCriacaoUtc = c.DateTime(nullable: false),
                        DataDeFinalizacaoUtc = c.DateTime(),
                        DataDeCancelamentoUtc = c.DateTime(),
                        MotivoDoCancelamento = c.String(maxLength: 500),
                        EntregaLogradouro = c.String(nullable: false, maxLength: 200),
                        EntregaNumero = c.String(nullable: false, maxLength: 20),
                        EntregaComplemento = c.String(maxLength: 100),
                        EntregaBairro = c.String(nullable: false, maxLength: 100),
                        EntregaCidade = c.String(nullable: false, maxLength: 100),
                        EntregaUf = c.String(nullable: false, maxLength: 2, fixedLength: true),
                        EntregaCep = c.String(nullable: false, maxLength: 8, fixedLength: true),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Numero, unique: true, name: "UX_Pedidos_Numero")
                .Index(t => t.ClienteId, name: "IX_Pedidos_ClienteId")
                .Index(t => t.Status, name: "IX_Pedidos_Status")
                .Index(t => t.DataDeCriacaoUtc, name: "IX_Pedidos_DataDeCriacao");
            
            CreateTable(
                "dbo.Produtos",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Nome = c.String(nullable: false, maxLength: 150),
                        Sku = c.String(nullable: false, maxLength: 30),
                        Descricao = c.String(maxLength: 1000),
                        Preco = c.Decimal(nullable: false, precision: 18, scale: 2),
                        CategoriaId = c.Int(nullable: false),
                        QuantidadeEmEstoque = c.Int(nullable: false),
                        Ativo = c.Boolean(nullable: false),
                        NomeDoArquivoDeImagem = c.String(maxLength: 120),
                        RowVersion = c.Binary(nullable: false, fixedLength: true, timestamp: true, storeType: "rowversion"),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Nome, name: "IX_Produtos_Nome")
                .Index(t => t.Sku, unique: true, name: "UX_Produtos_Sku")
                .Index(t => t.CategoriaId, name: "IX_Produtos_CategoriaId")
                .Index(t => t.Ativo, name: "IX_Produtos_Ativo");
            
            CreateTable(
                "dbo.RegistrosDeAuditoria",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        DataUtc = c.DateTime(nullable: false),
                        UsuarioId = c.String(maxLength: 128),
                        UsuarioEmail = c.String(maxLength: 160),
                        Acao = c.Int(nullable: false),
                        Entidade = c.String(nullable: false, maxLength: 60),
                        EntidadeId = c.String(maxLength: 60),
                        Detalhes = c.String(maxLength: 1000),
                        EnderecoIp = c.String(maxLength: 45),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.DataUtc, name: "IX_Auditoria_Data")
                .Index(t => t.Entidade, name: "IX_Auditoria_Entidade");
            
            CreateTable(
                "dbo.AspNetRoles",
                c => new
                    {
                        Id = c.String(nullable: false, maxLength: 128),
                        Name = c.String(nullable: false, maxLength: 256),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Name, unique: true, name: "RoleNameIndex");
            
            CreateTable(
                "dbo.AspNetUserRoles",
                c => new
                    {
                        UserId = c.String(nullable: false, maxLength: 128),
                        RoleId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => new { t.UserId, t.RoleId })
                .ForeignKey("dbo.AspNetRoles", t => t.RoleId, cascadeDelete: true)
                .ForeignKey("dbo.AspNetUsers", t => t.UserId, cascadeDelete: true)
                .Index(t => t.UserId)
                .Index(t => t.RoleId);
            
            CreateTable(
                "dbo.AspNetUsers",
                c => new
                    {
                        Id = c.String(nullable: false, maxLength: 128),
                        NomeCompleto = c.String(),
                        NomeDoArquivoDeAvatar = c.String(),
                        DataDeCadastroUtc = c.DateTime(nullable: false),
                        UltimoAcessoUtc = c.DateTime(),
                        Email = c.String(maxLength: 256),
                        EmailConfirmed = c.Boolean(nullable: false),
                        PasswordHash = c.String(),
                        SecurityStamp = c.String(),
                        PhoneNumber = c.String(),
                        PhoneNumberConfirmed = c.Boolean(nullable: false),
                        TwoFactorEnabled = c.Boolean(nullable: false),
                        LockoutEndDateUtc = c.DateTime(),
                        LockoutEnabled = c.Boolean(nullable: false),
                        AccessFailedCount = c.Int(nullable: false),
                        UserName = c.String(nullable: false, maxLength: 256),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.UserName, unique: true, name: "UserNameIndex");
            
            CreateTable(
                "dbo.AspNetUserClaims",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        UserId = c.String(nullable: false, maxLength: 128),
                        ClaimType = c.String(),
                        ClaimValue = c.String(),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.AspNetUsers", t => t.UserId, cascadeDelete: true)
                .Index(t => t.UserId);
            
            CreateTable(
                "dbo.AspNetUserLogins",
                c => new
                    {
                        LoginProvider = c.String(nullable: false, maxLength: 128),
                        ProviderKey = c.String(nullable: false, maxLength: 128),
                        UserId = c.String(nullable: false, maxLength: 128),
                    })
                .PrimaryKey(t => new { t.LoginProvider, t.ProviderKey, t.UserId })
                .ForeignKey("dbo.AspNetUsers", t => t.UserId, cascadeDelete: true)
                .Index(t => t.UserId);
            

            // ================= FKs ACRESCENTADAS MANUALMENTE =================
            //
            // As duas restricoes abaixo NAO foram geradas pelo EF, e isso e
            // esperado: Produto referencia Categoria e Pedido referencia Cliente
            // apenas por Id, sem propriedade de navegacao - e a Fluent API do EF6
            // so consegue configurar relacionamento quando existe navegacao em
            // alguma das pontas.
            //
            // Manter a navegacao fora do modelo e uma decisao de DOMINIO (veja
            // Domain/Produtos/Produto.cs); declarar a FK aqui e a forma de nao
            // abrir mao da integridade no banco por causa de uma limitacao do ORM.
            //
            // cascadeDelete: false -> apagar uma categoria NAO apaga seus produtos;
            // o SQL Server recusa o DELETE e a aplicacao mostra uma mensagem clara.
            //
            // IMPORTANTE: se voce gerar novas migrations no futuro, o EF nao
            // conhece estas FKs e nao vai recria-las nem remove-las. Elas so
            // existem por causa deste arquivo.
            AddForeignKey("dbo.Produtos", "CategoriaId", "dbo.Categorias", "Id", cascadeDelete: false);
            AddForeignKey("dbo.Pedidos", "ClienteId", "dbo.Clientes", "Id", cascadeDelete: false);

        }
        
        public override void Down()
        {
            // As FKs manuais precisam ser removidas ANTES das tabelas.
            DropForeignKey("dbo.Pedidos", "ClienteId", "dbo.Clientes");
            DropForeignKey("dbo.Produtos", "CategoriaId", "dbo.Categorias");
            DropForeignKey("dbo.AspNetUserRoles", "UserId", "dbo.AspNetUsers");
            DropForeignKey("dbo.AspNetUserLogins", "UserId", "dbo.AspNetUsers");
            DropForeignKey("dbo.AspNetUserClaims", "UserId", "dbo.AspNetUsers");
            DropForeignKey("dbo.AspNetUserRoles", "RoleId", "dbo.AspNetRoles");
            DropForeignKey("dbo.Pagamentos", "PedidoId", "dbo.Pedidos");
            DropForeignKey("dbo.ItensDePedido", "PedidoId", "dbo.Pedidos");
            DropIndex("dbo.AspNetUserLogins", new[] { "UserId" });
            DropIndex("dbo.AspNetUserClaims", new[] { "UserId" });
            DropIndex("dbo.AspNetUsers", "UserNameIndex");
            DropIndex("dbo.AspNetUserRoles", new[] { "RoleId" });
            DropIndex("dbo.AspNetUserRoles", new[] { "UserId" });
            DropIndex("dbo.AspNetRoles", "RoleNameIndex");
            DropIndex("dbo.RegistrosDeAuditoria", "IX_Auditoria_Entidade");
            DropIndex("dbo.RegistrosDeAuditoria", "IX_Auditoria_Data");
            DropIndex("dbo.Produtos", "IX_Produtos_Ativo");
            DropIndex("dbo.Produtos", "IX_Produtos_CategoriaId");
            DropIndex("dbo.Produtos", "UX_Produtos_Sku");
            DropIndex("dbo.Produtos", "IX_Produtos_Nome");
            DropIndex("dbo.Pedidos", "IX_Pedidos_DataDeCriacao");
            DropIndex("dbo.Pedidos", "IX_Pedidos_Status");
            DropIndex("dbo.Pedidos", "IX_Pedidos_ClienteId");
            DropIndex("dbo.Pedidos", "UX_Pedidos_Numero");
            DropIndex("dbo.Pagamentos", new[] { "PedidoId" });
            DropIndex("dbo.ItensDePedido", "IX_ItensDePedido_ProdutoId");
            DropIndex("dbo.ItensDePedido", new[] { "PedidoId" });
            DropIndex("dbo.CodigosDeVerificacao", "IX_Codigos_Usuario");
            DropIndex("dbo.Clientes", "IX_Clientes_Ativo");
            DropIndex("dbo.Clientes", "UX_Clientes_Documento");
            DropIndex("dbo.Clientes", "UX_Clientes_Email");
            DropIndex("dbo.Clientes", "IX_Clientes_Nome");
            DropIndex("dbo.Categorias", "UX_Categorias_Nome");
            DropTable("dbo.AspNetUserLogins");
            DropTable("dbo.AspNetUserClaims");
            DropTable("dbo.AspNetUsers");
            DropTable("dbo.AspNetUserRoles");
            DropTable("dbo.AspNetRoles");
            DropTable("dbo.RegistrosDeAuditoria");
            DropTable("dbo.Produtos");
            DropTable("dbo.Pedidos");
            DropTable("dbo.Pagamentos");
            DropTable("dbo.ItensDePedido");
            DropTable("dbo.CodigosDeVerificacao");
            DropTable("dbo.Clientes");
            DropTable("dbo.Categorias");
        }
    }
}
