using System;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Auditoria
{
    public enum AcaoAuditada
    {
        Criacao = 1,
        Alteracao = 2,
        Exclusao = 3,
        Inativacao = 4,
        Reativacao = 5,
        Login = 6,
        Logout = 7,
        AlteracaoDePermissao = 8,
        Cancelamento = 9,
        Pagamento = 10
    }

    /// <summary>
    /// Trilha de AUDITORIA DE NEGOCIO: "quem fez o que, com qual registro, quando".
    ///
    /// LOG TECNICO NAO É AUDITORIA - essa distincao confunde muita gente:
    ///
    ///   LOG TECNICO (Serilog, arquivo .txt)     AUDITORIA (esta tabela)
    ///   ------------------------------------    -------------------------------
    ///   Publico: desenvolvedor / suporte        Publico: gestor, cliente, juridico
    ///   Pergunta: "por que quebrou?"            Pergunta: "quem alterou este preco?"
    ///   Some na rotacao (ex.: 30 dias)          Precisa durar anos
    ///   Sem garantia transacional               Grava na MESMA transacao do fato
    ///   Texto livre                             Estruturado e consultavel
    ///
    /// O ponto do "mesma transacao" é o que mais importa: se a alteracao do cliente
    /// for desfeita por um erro, o registro de auditoria tem que ser desfeito junto.
    /// Um log em arquivo nao daria essa garantia e a trilha mentiria.
    ///
    /// Por isso a auditoria é uma ENTIDADE, gravada pelo mesmo SaveChanges.
    /// Veja Application/Auditoria/AuditoriaServico.cs.
    /// </summary>
    public class RegistroDeAuditoria : Entidade
    {
        public DateTime DataUtc { get; private set; }

        /// <summary>Id do usuario no ASP.NET Identity. String porque o Identity usa string.</summary>
        public string UsuarioId { get; private set; }

        /// <summary>
        /// Guardamos tambem o e-mail, duplicando o dado de proposito: se o usuario
        /// for excluido amanha, a trilha ainda precisa dizer QUEM fez a acao.
        /// Auditoria é historica - ela nao pode depender de um JOIN que pode sumir.
        /// </summary>
        public string UsuarioEmail { get; private set; }

        public AcaoAuditada Acao { get; private set; }

        /// <summary>Nome do agregado afetado: "Cliente", "Produto", "Pedido".</summary>
        public string Entidade { get; private set; }

        public string EntidadeId { get; private set; }

        /// <summary>
        /// Descricao legivel do que mudou.
        ///
        /// CUIDADO: nunca coloque aqui senha, token, codigo 2FA ou dado sensivel.
        /// Auditoria é lida por mais gente que o log tecnico, e fica guardada por
        /// muito mais tempo.
        /// </summary>
        public string Detalhes { get; private set; }

        public string EnderecoIp { get; private set; }

        protected RegistroDeAuditoria() { }

        public static RegistroDeAuditoria Criar(string usuarioId, string usuarioEmail, AcaoAuditada acao,
                                                string entidade, string entidadeId, string detalhes,
                                                string enderecoIp, DateTime agoraUtc)
        {
            return new RegistroDeAuditoria
            {
                UsuarioId = usuarioId,
                UsuarioEmail = usuarioEmail,
                Acao = acao,
                Entidade = entidade,
                EntidadeId = entidadeId,
                Detalhes = Truncar(detalhes, 1000),
                EnderecoIp = enderecoIp,
                DataUtc = agoraUtc
            };
        }

        // Truncar aqui, e nao no banco: uma coluna nvarchar(1000) recebendo 1200
        // caracteres faz o SQL Server abortar o INSERT inteiro. Ou seja, um detalhe
        // longo demais derrubaria a operacao de negocio que estamos auditando.
        private static string Truncar(string texto, int tamanhoMaximo)
        {
            if (string.IsNullOrEmpty(texto)) return texto;
            return texto.Length <= tamanhoMaximo ? texto : texto.Substring(0, tamanhoMaximo);
        }
    }
}
