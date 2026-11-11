using System.Data.Entity.ModelConfiguration;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Seguranca;

namespace GestaoPedidos.Infrastructure.Dados.Mapeamentos
{
    public class RegistroDeAuditoriaMap : EntityTypeConfiguration<RegistroDeAuditoria>
    {
        public RegistroDeAuditoriaMap()
        {
            ToTable("RegistrosDeAuditoria");
            HasKey(r => r.Id);

            // Indice na data porque toda consulta de auditoria filtra por periodo
            // ("o que aconteceu na semana passada?"). Esta tabela so cresce, entao
            // sem indice a consulta fica mais lenta a cada mes que passa.
            Property(r => r.DataUtc)
                .IsRequired()
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Auditoria_Data"));

            Property(r => r.UsuarioId).HasMaxLength(128);
            Property(r => r.UsuarioEmail).HasMaxLength(160);

            Property(r => r.Entidade)
                .IsRequired()
                .HasMaxLength(60)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Auditoria_Entidade"));

            Property(r => r.EntidadeId).HasMaxLength(60);
            Property(r => r.Detalhes).HasMaxLength(1000);

            // 45 caracteres cobre IPv6 (o formato longo tem ate 45).
            // Um nvarchar(15) pensando so em IPv4 quebraria em qualquer servidor
            // moderno - e o erro so apareceria em producao.
            Property(r => r.EnderecoIp).HasMaxLength(45);

            // Nao ha FK para AspNetUsers de proposito: a auditoria precisa
            // sobreviver a exclusao do usuario. Por isso tambem guardamos o e-mail.
        }
    }

    public class CodigoDeVerificacaoMap : EntityTypeConfiguration<CodigoDeVerificacao>
    {
        public CodigoDeVerificacaoMap()
        {
            ToTable("CodigosDeVerificacao");
            HasKey(c => c.Id);

            Property(c => c.UsuarioId)
                .IsRequired()
                .HasMaxLength(128)
                .HasColumnAnnotation("Index", IndiceDeBanco.Criar("IX_Codigos_Usuario"));

            // Base64 de um SHA-256 sao 44 caracteres. Deixamos 128 de folga para o
            // caso de trocarmos o algoritmo no futuro (SHA-512 daria 88).
            //
            // IMPORTANTE: esta coluna guarda o HASH, nunca o codigo. Se voce abrir
            // esta tabela no SQL Server, nao consegue descobrir o codigo de
            // ninguem - nem sendo administrador do banco. E esse o objetivo.
            Property(c => c.CodigoHash).IsRequired().HasMaxLength(128);

            Property(c => c.CriadoEmUtc).IsRequired();
            Property(c => c.ExpiraEmUtc).IsRequired();
            Property(c => c.Tentativas).IsRequired();
        }
    }
}
