using System.ComponentModel.DataAnnotations.Schema;
using System.Data.Entity.ModelConfiguration;
using GestaoPedidos.Domain.Clientes;

namespace GestaoPedidos.Infrastructure.Dados.Mapeamentos
{
    /// <summary>
    /// Mapeamento do agregado Cliente para a tabela Clientes.
    ///
    /// Este arquivo é o melhor lugar do projeto para entender a ponte entre
    /// OBJETO e TABELA. Leia os comentarios linha a linha: cada decisao aqui
    /// aparece depois na migration e no banco.
    ///
    /// Por que Fluent API e nao Data Annotations ([Required], [MaxLength])?
    /// Porque annotations vivem NA ENTIDADE, o que obrigaria o projeto Domain a
    /// referenciar o EntityFramework. Com Fluent API, a entidade fica limpa e
    /// toda a configuracao de banco mora aqui, na Infrastructure.
    /// </summary>
    public class ClienteMap : EntityTypeConfiguration<Cliente>
    {
        public ClienteMap()
        {
            ToTable("Clientes");

            HasKey(c => c.Id);

            // IDENTITY: o SQL Server gera o Id. É o padrao do EF para int, mas
            // deixamos explicito para quem le saber que o Id so existe DEPOIS do
            // INSERT - é por isso que a auditoria precisa de um segundo SaveChanges.
            Property(c => c.Id).HasDatabaseGeneratedOption(DatabaseGeneratedOption.Identity);

            Property(c => c.Nome)
                .IsRequired()
                .HasMaxLength(150)      // vira nvarchar(150), nao nvarchar(max)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Clientes_Nome"));

            // === VALUE OBJECTS ===
            // Email é ComplexType: a propriedade "Valor" dele vira a coluna Email.
            // Sem o HasColumnName, o EF criaria a coluna como "Email_Valor".
            Property(c => c.Email.Valor)
                .HasColumnName("Email")
                .IsRequired()
                .HasMaxLength(Email.TamanhoMaximo)
                // INDICE UNICO: esta é a GARANTIA REAL de que nao havera e-mail
                // duplicado. A verificacao em ClienteAppServico produz a mensagem
                // amigavel, mas existe uma janela entre "verificar" e "gravar" na
                // qual outra requisicao pode inserir o mesmo e-mail. So o banco
                // consegue fechar essa janela.
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("UX_Clientes_Email", unico: true));

            Property(c => c.Documento.Numero)
                .HasColumnName("Documento")
                .IsRequired()
                .HasMaxLength(14)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("UX_Clientes_Documento", unico: true));

            Property(c => c.Documento.Tipo).HasColumnName("TipoDeDocumento");

            Property(c => c.Telefone).HasMaxLength(20);

            // O Endereco (ComplexType) vira colunas nesta mesma tabela.
            Property(c => c.Endereco.Logradouro).HasColumnName("Logradouro").IsRequired().HasMaxLength(200);
            Property(c => c.Endereco.Numero).HasColumnName("NumeroDoEndereco").IsRequired().HasMaxLength(20);
            Property(c => c.Endereco.Complemento).HasColumnName("Complemento").HasMaxLength(100);
            Property(c => c.Endereco.Bairro).HasColumnName("Bairro").IsRequired().HasMaxLength(100);
            // Cidade tem indice porque a listagem FILTRA por ela com igualdade
            // (ClienteRepositorio.Buscar). Este indice nasceu em uma migration
            // separada (AdicionaIndiceDeCidade), depois da Inicial - é o
            // exemplo vivo do roteiro "campo novo = map + migration" da secao 25
            // de docs/docs.md. Um ComplexType pode ser indexado como qualquer
            // coluna: para o banco, Endereco.Cidade é so a coluna "Cidade".
            Property(c => c.Endereco.Cidade).HasColumnName("Cidade").IsRequired().HasMaxLength(100)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Clientes_Cidade"));
            Property(c => c.Endereco.Uf).HasColumnName("Uf").IsRequired().HasMaxLength(2).IsFixedLength();
            Property(c => c.Endereco.Cep).HasColumnName("Cep").IsRequired().HasMaxLength(8).IsFixedLength();

            // Indice na coluna usada para filtrar a listagem. Sem ele, o SQL
            // Server faz varredura completa da tabela a cada filtro - imperceptivel
            // com 50 clientes, fatal com 500 mil.
            Property(c => c.Ativo)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Clientes_Ativo"));

            Property(c => c.DataDeCadastroUtc).IsRequired();
        }
    }
}
