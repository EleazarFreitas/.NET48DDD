using System;
using System.IO;
using System.Text;
using GestaoPedidos.Application.Abstracoes;

namespace GestaoPedidos.Infrastructure.Emails
{
    /// <summary>
    /// Implementacao de DESENVOLVIMENTO: em vez de enviar, grava um arquivo .eml.
    ///
    /// === POR QUE ISSO EXISTE ===
    /// Para o projeto rodar sem SMTP. Um novo desenvolvedor clona o repositorio,
    /// aperta F5 e ja consegue testar o 2FA inteiro - sem conta de e-mail, sem
    /// senha de aplicativo, sem internet.
    ///
    /// E evita dois problemas reais:
    ///   - mandar e-mail de teste para um endereco de verdade por engano
    ///     (acontece toda hora com base de producao copiada para homologacao);
    ///   - depender de um servico externo para um teste local funcionar.
    ///
    /// === COMO LER O E-MAIL ===
    ///   1. abra a pasta App_Data\Emails dentro do projeto Web;
    ///   2. o arquivo mais recente e o ultimo e-mail enviado;
    ///   3. abra com Outlook/Thunderbird, ou simplesmente com o Bloco de Notas
    ///      (o cabecalho fica legivel e o corpo esta em HTML).
    ///
    /// O formato .eml e o formato padrao de mensagem (RFC 5322), o mesmo que o
    /// SMTP transporta. Usamos ele em vez de inventar um .txt proprio justamente
    /// para o arquivo abrir em qualquer cliente de e-mail.
    ///
    /// === COMO TROCAR PARA SMTP DE VERDADE ===
    /// Nao se muda codigo: muda-se UMA linha no Web.config.
    ///     &lt;add key="Email:Provedor" value="Smtp" /&gt;
    /// O container passa a injetar EnviadorDeEmailSmtp no lugar desta classe.
    /// Veja Web/App_Start/ConfiguracaoDeDependencias.cs.
    ///
    /// ISSO E DEPENDENCY INJECTION RESOLVENDO UM PROBLEMA REAL: duas
    /// implementacoes do mesmo contrato, escolhidas por configuracao, sem que
    /// nenhuma linha de ServicoDeCodigoDeVerificacao precise saber disso.
    /// </summary>
    public class EnviadorDeEmailEmArquivo : IEnviadorDeEmail
    {
        private readonly string _pastaDeDestino;
        private readonly IConfiguracaoDaAplicacao _configuracao;
        private readonly ILogAplicacao _log;

        public EnviadorDeEmailEmArquivo(string pastaDeDestino,
                                        IConfiguracaoDaAplicacao configuracao,
                                        ILogAplicacao log)
        {
            _pastaDeDestino = pastaDeDestino;
            _configuracao = configuracao;
            _log = log;
        }

        public void Enviar(MensagemDeEmail mensagem)
        {
            if (!Directory.Exists(_pastaDeDestino))
                Directory.CreateDirectory(_pastaDeDestino);

            var agora = DateTime.Now;

            // O nome comeca com a data em formato ordenavel para que a ordem
            // alfabetica da pasta seja tambem a ordem cronologica - assim o e-mail
            // mais recente fica sempre no fim da lista.
            //
            // LimparNomeDeArquivo e essencial: o destinatario vem de dado do
            // usuario e poderia conter ".." ou "/", o que gravaria o arquivo fora
            // da pasta prevista (path traversal). Nunca use texto vindo do usuario
            // em nome de arquivo sem limpar.
            var nomeDoArquivo = string.Format("{0:yyyy-MM-dd_HH-mm-ss-fff}_{1}.eml",
                agora, LimparNomeDeArquivo(mensagem.Para));

            var caminho = Path.Combine(_pastaDeDestino, nomeDoArquivo);

            File.WriteAllText(caminho, MontarConteudoEml(mensagem, agora), Encoding.UTF8);

            // Registramos o ENVIO e o caminho do arquivo (util no desenvolvimento),
            // mas jamais o CORPO da mensagem: ele contem o codigo 2FA.
            _log.Informacao("E-mail gravado em arquivo (modo desenvolvimento). Arquivo={Arquivo}", nomeDoArquivo);
        }

        private string MontarConteudoEml(MensagemDeEmail mensagem, DateTime agora)
        {
            var conteudo = new StringBuilder();

            conteudo.AppendLine("From: " + _configuracao.NomeDoRemetenteDeEmail +
                                " <" + _configuracao.RemetenteDeEmail + ">");
            conteudo.AppendLine("To: " + mensagem.Para);
            conteudo.AppendLine("Subject: " + mensagem.Assunto);
            // O formato "r" (RFC 1123) escreve sempre o sufixo "GMT", sem
            // converter nada: aplicado a um DateTime local, ele mentiria o fuso.
            // Por isso convertemos para UTC antes - ai o "GMT" e verdadeiro.
            conteudo.AppendLine("Date: " + agora.ToUniversalTime().ToString("r"));
            conteudo.AppendLine("MIME-Version: 1.0");
            conteudo.AppendLine("Content-Type: text/html; charset=utf-8");

            // A linha em branco separa cabecalho de corpo - e isso que faz o
            // arquivo ser um .eml valido e abrir corretamente no cliente de e-mail.
            conteudo.AppendLine();
            conteudo.AppendLine(mensagem.CorpoHtml);

            return conteudo.ToString();
        }

        private static string LimparNomeDeArquivo(string valor)
        {
            var limpo = new StringBuilder();

            foreach (var caractere in valor)
                limpo.Append(char.IsLetterOrDigit(caractere) ? caractere : '_');

            var resultado = limpo.ToString();

            return resultado.Length > 60 ? resultado.Substring(0, 60) : resultado;
        }
    }
}
