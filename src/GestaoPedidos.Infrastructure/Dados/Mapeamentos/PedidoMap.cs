using System.Data.Entity.ModelConfiguration;
using GestaoPedidos.Domain.Pedidos;

namespace GestaoPedidos.Infrastructure.Dados.Mapeamentos
{
    public class PedidoMap : EntityTypeConfiguration<Pedido>
    {
        public PedidoMap()
        {
            ToTable("Pedidos");
            HasKey(p => p.Id);

            Property(p => p.Numero)
                .IsRequired()
                .HasMaxLength(20)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("UX_Pedidos_Numero", unico: true));

            // Enum gravado como int. Veja em Domain/Pedidos/StatusDoPedido.cs por
            // que os valores do enum sao numerados explicitamente - renumerar sem
            // querer mudaria o status de pedidos ja gravados.
            Property(p => p.Status)
                .IsRequired()
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Pedidos_Status"));

            Property(p => p.ClienteId)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Pedidos_ClienteId"));

            Property(p => p.DataDeCriacaoUtc)
                .IsRequired()
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Pedidos_DataDeCriacao"));

            Property(p => p.MotivoDoCancelamento).HasMaxLength(500);

            // Copia do endereco no momento da venda (ComplexType -> colunas aqui).
            Property(p => p.EnderecoDeEntrega.Logradouro).HasColumnName("EntregaLogradouro").IsRequired().HasMaxLength(200);
            Property(p => p.EnderecoDeEntrega.Numero).HasColumnName("EntregaNumero").IsRequired().HasMaxLength(20);
            Property(p => p.EnderecoDeEntrega.Complemento).HasColumnName("EntregaComplemento").HasMaxLength(100);
            Property(p => p.EnderecoDeEntrega.Bairro).HasColumnName("EntregaBairro").IsRequired().HasMaxLength(100);
            Property(p => p.EnderecoDeEntrega.Cidade).HasColumnName("EntregaCidade").IsRequired().HasMaxLength(100);
            Property(p => p.EnderecoDeEntrega.Uf).HasColumnName("EntregaUf").IsRequired().HasMaxLength(2).IsFixedLength();
            Property(p => p.EnderecoDeEntrega.Cep).HasColumnName("EntregaCep").IsRequired().HasMaxLength(8).IsFixedLength();

            Property(p => p.RowVersion).IsRowVersion();

            // FK para Cliente declarada na MIGRATION, nao aqui: o Pedido
            // referencia o cliente por Id, sem propriedade de navegacao, e o EF6
            // nao consegue configurar relacionamento sem navegacao. A explicacao
            // completa esta em ProdutoMap.cs.
            //
            // Sem cascade: apagar um cliente nao pode apagar o historico de
            // pedidos dele. Na pratica o sistema nem exclui clientes - inativa
            // (veja ClienteAppServico.Inativar).

            // === O RELACIONAMENTO MAIS IMPORTANTE DO MODELO ===
            //
            // O Pedido expoe DUAS visoes da mesma lista, e aqui esta o porque:
            //
            //   Itens                  -> IReadOnlyList, para o resto do sistema.
            //   ItensParaPersistencia  -> ICollection, exclusivamente para o EF6.
            //
            // O EF6 nao consegue preencher um campo privado (_itens) nem uma
            // IReadOnlyList: ele exige uma ICollection publica para materializar a
            // lista vinda do banco. (Mapeamento por campo so existe no EF Core, e
            // este projeto e propositalmente EF6.)
            //
            // A alternativa seria expor "public List<ItemDoPedido> Itens { get; set; }"
            // e deixar qualquer Controller dar .Add() por fora, furando as regras do
            // agregado. Preferimos concentrar o remendo em UMA propriedade bem
            // documentada a desmontar a encapsulacao do agregado inteiro.
            //
            // Ignore: "Itens" e uma projecao somente-leitura, nao uma coluna nem
            // uma navegacao real. Sem esta linha o EF6 tentaria mapea-la e falharia.
            Ignore(p => p.Itens);

            HasMany(p => p.ItensParaPersistencia)
                .WithRequired()
                .HasForeignKey(i => i.PedidoId)
                // AQUI o cascade e o comportamento CORRETO: um item nao existe sem
                // o seu pedido. Apagou o pedido, os itens vao junto. Essa e a marca
                // de um agregado - as partes internas compartilham o ciclo de vida
                // da raiz.
                .WillCascadeOnDelete(true);

            // 1-para-1 por chave compartilhada: a PK de Pagamentos E o PedidoId.
            // Assim o BANCO garante que nao existam dois pagamentos para o mesmo
            // pedido. Veja o comentario em Domain/Pedidos/Pagamento.cs.
            HasOptional(p => p.Pagamento)
                .WithRequired()
                .WillCascadeOnDelete(true);
        }
    }

    public class ItemDoPedidoMap : EntityTypeConfiguration<ItemDoPedido>
    {
        public ItemDoPedidoMap()
        {
            ToTable("ItensDePedido");
            HasKey(i => i.Id);

            Property(i => i.NomeDoProduto).IsRequired().HasMaxLength(150);

            Property(i => i.PrecoUnitario.Valor)
                .HasColumnName("PrecoUnitario")
                .HasPrecision(18, 2)
                .IsRequired();

            Property(i => i.Quantidade).IsRequired();

            Property(i => i.ProdutoId)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_ItensDePedido_ProdutoId"));

            // Nao existe FK de ItemDoPedido para Produto, e isso e proposital.
            // O item guarda uma COPIA de nome e preco justamente para nao depender
            // do cadastro atual do produto. Uma FK impediria excluir do catalogo um
            // produto que ja foi vendido, e o item guarda o ProdutoId apenas como
            // referencia informativa (usada na reposicao de estoque).
            //
            // Repare que NAO existe coluna "Subtotal": ele e calculado
            // (preco x quantidade). Valor derivado que vira coluna e valor que um
            // dia fica dessincronizado.
        }
    }

    public class PagamentoMap : EntityTypeConfiguration<Pagamento>
    {
        public PagamentoMap()
        {
            ToTable("Pagamentos");
            HasKey(p => p.PedidoId);

            // A PK e a FK ao mesmo tempo. DatabaseGeneratedOption.None porque o
            // valor vem do pedido - nao e um identity gerado pelo SQL Server.
            Property(p => p.PedidoId).HasDatabaseGeneratedOption(
                System.ComponentModel.DataAnnotations.Schema.DatabaseGeneratedOption.None);

            Property(p => p.Valor.Valor)
                .HasColumnName("Valor")
                .HasPrecision(18, 2)
                .IsRequired();

            Property(p => p.IdentificadorDaTransacao).IsRequired().HasMaxLength(50);
            Property(p => p.DataDeConfirmacaoUtc).IsRequired();
        }
    }
}
