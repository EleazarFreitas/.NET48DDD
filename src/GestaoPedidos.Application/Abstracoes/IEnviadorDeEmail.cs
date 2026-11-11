using System;

namespace GestaoPedidos.Application.Abstracoes
{
    /// <summary>
    /// Mensagem de e-mail a ser enviada. E um DTO simples: sem regra, so dados.
    /// </summary>
    public class MensagemDeEmail
    {
        public string Para { get; set; }
        public string Assunto { get; set; }

        /// <summary>Corpo em HTML. Veja o aviso sobre XSS no comentario de IEnviadorDeEmail.</summary>
        public string CorpoHtml { get; set; }

        public MensagemDeEmail(string para, string assunto, string corpoHtml)
        {
            if (string.IsNullOrWhiteSpace(para)) throw new ArgumentException("Destinatario e obrigatorio.", "para");

            Para = para;
            Assunto = assunto;
            CorpoHtml = corpoHtml;
        }
    }

    /// <summary>
    /// Contrato de envio de e-mail.
    ///
    /// ESTE E O EXEMPLO MAIS DIDATICO DE DEPENDENCY INJECTION DO PROJETO, porque
    /// existem DUAS implementacoes reais e a troca e so configuracao:
    ///
    ///   Infrastructure/Emails/EnviadorDeEmailEmArquivo.cs  -> DESENVOLVIMENTO
    ///        Salva um .eml em App_Data\Emails. Voce abre o arquivo e le o
    ///        codigo 2FA sem precisar de servidor SMTP, sem internet e sem
    ///        mandar e-mail de teste para ninguem por engano.
    ///
    ///   Infrastructure/Emails/EnviadorDeEmailSmtp.cs       -> PRODUCAO
    ///        Envia de verdade via SMTP.
    ///
    /// Quem decide qual usar e o container de DI, lendo o Web.config:
    ///   Web/App_Start/ConfiguracaoDeDependencias.cs  (chave "Email:Provedor")
    ///
    /// REPARE NO QUE NAO ESTA AQUI: nao ha "host", "porta", "usuario", "senha".
    /// Quem chama quer apenas "enviar este e-mail" - como isso acontece e detalhe
    /// da implementacao. Se este contrato expusesse porta SMTP, a implementacao em
    /// arquivo seria obrigada a fingir que tem uma, e a abstracao estaria vazando.
    ///
    /// AVISO DE SEGURANCA (XSS em e-mail): o CorpoHtml e HTML de verdade. Nunca
    /// concatene dado do usuario direto nele.
    ///
    /// NAO existe uma camada central de "modelos de e-mail" que escape o conteudo
    /// para voce. Hoje sao dois os lugares que montam corpo de e-mail, e os dois
    /// so interpolam valores gerados pelo SISTEMA - e e exatamente por isso que
    /// sao seguros:
    ///
    ///   Application/Seguranca/ServicoDeCodigoDeVerificacao.cs -> MontarMensagem
    ///        interpola apenas o codigo numerico de 6 digitos.
    ///
    ///   Web/Controllers/ContaController.cs -> EnviarEmailDeRedefinicao
    ///        interpola apenas o link, ja passado por HtmlAttributeEncode.
    ///
    /// Se voce acrescentar um e-mail que inclua nome, endereco ou qualquer texto
    /// digitado por alguem, a responsabilidade de escapar passa a ser sua.
    /// </summary>
    public interface IEnviadorDeEmail
    {
        void Enviar(MensagemDeEmail mensagem);
    }
}
