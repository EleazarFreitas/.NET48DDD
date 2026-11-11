using System;
using System.Net.Mail;
using GestaoPedidos.Application.Abstracoes;

namespace GestaoPedidos.Infrastructure.Emails
{
    /// <summary>
    /// Implementacao de PRODUCAO: envia por SMTP.
    ///
    /// A configuracao (host, porta, credenciais, SSL) vem da secao
    /// &lt;system.net&gt;&lt;mailSettings&gt; do Web.config - o SmtpClient sem
    /// parametros le essa secao sozinho. Fazemos assim por dois motivos:
    ///   - e o mecanismo padrao do .NET Framework, entao qualquer pessoa que
    ///     conheca ASP.NET sabe onde mexer;
    ///   - a SENHA DO SMTP nao passa pelo nosso codigo em momento nenhum, o que
    ///     reduz a chance de ela acabar em um log ou em uma mensagem de erro.
    ///
    /// === AVISO PARA PRODUCAO DE VERDADE ===
    /// Este envio e SINCRONO: a requisicao HTTP do usuario fica esperando o
    /// servidor SMTP responder. Se o SMTP estiver lento, a tela de login trava
    /// junto. Em um sistema com volume real, o certo e enfileirar a mensagem
    /// (tabela de fila, MSMQ, Service Bus) e ter um processo separado enviando,
    /// com politica de retry.
    ///
    /// Nao fizemos isso aqui porque uma fila exigiria mais um processo, mais uma
    /// tabela e um worker - complexidade que atrapalharia o aprendizado sem
    /// ensinar nada sobre camadas. Mas voce precisa SABER que a versao simples
    /// tem esse custo. Saber o limite do que voce escreveu faz parte do trabalho.
    /// </summary>
    public class EnviadorDeEmailSmtp : IEnviadorDeEmail
    {
        private readonly IConfiguracaoDaAplicacao _configuracao;
        private readonly ILogAplicacao _log;

        public EnviadorDeEmailSmtp(IConfiguracaoDaAplicacao configuracao, ILogAplicacao log)
        {
            _configuracao = configuracao;
            _log = log;
        }

        public void Enviar(MensagemDeEmail mensagem)
        {
            // "using" em ambos: MailMessage e SmtpClient seguram conexao e handles
            // nao gerenciados. Sem Dispose, a aplicacao vaza conexoes ate o
            // servidor SMTP recusar novas - um bug que so aparece depois de horas
            // no ar e e dificil de diagnosticar.
            using (var email = new MailMessage())
            using (var cliente = new SmtpClient())
            {
                email.From = new MailAddress(_configuracao.RemetenteDeEmail,
                                             _configuracao.NomeDoRemetenteDeEmail);
                email.To.Add(mensagem.Para);
                email.Subject = mensagem.Assunto;
                email.Body = mensagem.CorpoHtml;
                email.IsBodyHtml = true;

                try
                {
                    cliente.Send(email);

                    _log.Informacao("E-mail enviado por SMTP. Destinatario={Destinatario}", mensagem.Para);
                }
                catch (SmtpException excecao)
                {
                    // Capturamos apenas SmtpException - a falha que sabemos tratar.
                    // Um "catch (Exception)" aqui engoliria tambem bugs nossos
                    // (NullReference, por exemplo) e os esconderia como se fossem
                    // problema de rede.
                    _log.Erro(excecao, "Falha ao enviar e-mail por SMTP. Destinatario={Destinatario}", mensagem.Para);

                    // RELANCAMOS. Nunca engula esta excecao: se o e-mail com o
                    // codigo 2FA nao saiu, o usuario ficaria numa tela pedindo um
                    // codigo que jamais vai chegar, sem entender o motivo.
                    // Falhar de forma visivel e melhor que falhar em silencio.
                    //
                    // Note o "excecao" como InnerException: sem isso, perdemos a
                    // causa original e o log nao ajuda a diagnosticar nada.
                    throw new InvalidOperationException(
                        "Nao foi possivel enviar o e-mail. Tente novamente em instantes.", excecao);
                }
            }
        }
    }
}
