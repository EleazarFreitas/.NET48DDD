using System.Data.Entity.ModelConfiguration;
using GestaoPedidos.Domain.Produtos;

namespace GestaoPedidos.Infrastructure.Dados.Mapeamentos
{
    public class CategoriaMap : EntityTypeConfiguration<Categoria>
    {
        public CategoriaMap()
        {
            ToTable("Categorias");
            HasKey(c => c.Id);

            Property(c => c.Nome)
                .IsRequired()
                .HasMaxLength(80)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("UX_Categorias_Nome", unico: true));

            Property(c => c.Descricao).HasMaxLength(300);
        }
    }

    public class ProdutoMap : EntityTypeConfiguration<Produto>
    {
        public ProdutoMap()
        {
            ToTable("Produtos");
            HasKey(p => p.Id);

            Property(p => p.Nome)
                .IsRequired()
                .HasMaxLength(150)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Produtos_Nome"));

            Property(p => p.Sku)
                .IsRequired()
                .HasMaxLength(30)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("UX_Produtos_Sku", unico: true));

            Property(p => p.Descricao).HasMaxLength(1000);

            // === DECIMAL PRECISA DE PRECISAO EXPLICITA ===
            // O padrao do EF6 e decimal(18,2), que por acaso e o que queremos.
            // Ainda assim declaramos: em dinheiro, "por acaso" nao e aceitavel, e
            // quem ler o mapeamento nao deveria precisar decorar o padrao.
            //
            // O (18,2) significa: ate 18 digitos no total, 2 deles depois da
            // virgula. Se alguem mudar para decimal(18,0), todo centavo do sistema
            // seria arredondado silenciosamente no banco.
            Property(p => p.Preco.Valor)
                .HasColumnName("Preco")
                .HasPrecision(18, 2)
                .IsRequired();

            Property(p => p.QuantidadeEmEstoque).IsRequired();
            Property(p => p.NomeDoArquivoDeImagem).HasMaxLength(120);

            Property(p => p.Ativo)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Produtos_Ativo"));

            // === CHAVE ESTRANGEIRA SEM PROPRIEDADE DE NAVEGACAO ===
            //
            // O Produto so tem "CategoriaId" (int), sem uma propriedade
            // "Categoria". Isso e intencional: agregados diferentes se referenciam
            // por Id (veja o comentario em Domain/Produtos/Produto.cs).
            //
            // LIMITACAO REAL DO EF6: a Fluent API dele so consegue configurar um
            // relacionamento se existir uma propriedade de NAVEGACAO em pelo menos
            // uma das pontas. Como nao queremos navegacao (ela abriria caminho para
            // produto.Categoria.Nome = "x", furando as regras da Categoria), o EF6
            // simplesmente nao tem como declarar esta FK.
            //
            // Temos entao duas saidas:
            //   a) criar a navegacao so para agradar o ORM, desmontando a regra;
            //   b) declarar a FK diretamente na MIGRATION.
            //
            // Escolhemos (b): a restricao existe de verdade no SQL Server e o
            // modelo continua correto. Procure por "AddForeignKey" no arquivo
            // Migrations/..._Inicial.cs para ver a declaracao.
            //
            // A FK e criada SEM cascade: apagar uma categoria nao pode levar junto
            // o catalogo de produtos. O banco RECUSA o delete e o sistema mostra
            // "existem produtos vinculados" (veja CategoriaAppServico.Excluir).

            Property(p => p.CategoriaId)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Produtos_CategoriaId"));

            // === CONTROLE DE CONCORRENCIA ===
            // IsRowVersion() cria uma coluna "rowversion" que o SQL Server
            // atualiza sozinho a cada UPDATE. O EF passa a gerar:
            //     UPDATE Produtos SET ... WHERE Id = @id AND RowVersion = @original
            // Se outra pessoa alterou a linha no meio do caminho, 0 linhas sao
            // afetadas e o EF lanca DbUpdateConcurrencyException - em vez de
            // sobrescrever silenciosamente o trabalho do outro usuario.
            //
            // Colocamos isto em Produto porque estoque e o dado mais disputado do
            // sistema: dois pedidos simultaneos podem brigar pelo ultimo item.
            Property(p => p.RowVersion).IsRowVersion();
        }
    }
}
