using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GestaoPedidos.Domain.Seguranca
{
    /// <summary>
    /// ============================================================================
    /// LINK ASSINADO E TEMPORÁRIO para um arquivo específico.
    /// ============================================================================
    ///
    /// === O PROBLEMA QUE ISTO RESOLVE ===
    ///
    /// `ArquivosController` exige sessão (a verificação é feita dentro da action,
    /// e não com `[Authorize]` na classe — justamente para poder aceitar também
    /// este link): para ver uma imagem é preciso estar logado. Isso está certo —
    /// um avatar é dado pessoal, e proteger por "o nome
    /// do arquivo é um GUID difícil de adivinhar" é segurança por obscuridade, que
    /// não é segurança: a URL vaza pelo histórico, pelo cabeçalho `Referer`, por
    /// um print de tela.
    ///
    /// A consequência prática: essas imagens **não funcionam em e-mail**. O
    /// cliente de e-mail não tem o cookie de sessão, então a imagem aparece
    /// quebrada.
    ///
    /// A saída errada seria remover a exigência de sessão, abrindo a pasta inteira
    /// para a internet. A saída certa é esta: um link que carrega **a própria prova**
    /// de que o servidor o autorizou, para **um arquivo só** e por **pouco tempo**.
    ///
    /// === COMO FUNCIONA ===
    ///
    ///     /arquivos/produtos/abc.jpg?expira=1789012345&amp;assinatura=9f8a...
    ///
    /// O servidor calcula `HMAC-SHA256(pasta + nome + expira, chaveSecreta)` e põe
    /// o resultado na URL. Ao receber a requisição, recalcula e compara.
    ///
    /// Três propriedades saem disso:
    ///
    ///   1. **Não dá para forjar.** Quem não tem a chave não consegue produzir a
    ///      assinatura de um arquivo diferente. Trocar `abc.jpg` por
    ///      `segredo.jpg` invalida a assinatura.
    ///   2. **Não dá para estender.** `expira` faz parte do que é assinado, então
    ///      mudar a data invalida tudo.
    ///   3. **Não guarda estado.** Nada é gravado no banco. O servidor não precisa
    ///      "lembrar" dos links emitidos — a matemática recalcula a resposta.
    ///
    /// É exatamente o mecanismo das *pre-signed URLs* do Amazon S3 e do Azure
    /// Blob Storage.
    ///
    /// === POR QUE ISTO MORA NO DOMAIN? ===
    ///
    /// Porque é lógica pura: entram texto e uma chave, sai texto. Sem banco, sem
    /// HTTP, sem arquivo. Testável sem nenhuma infraestrutura, e reaproveitável
    /// por qualquer camada. Compare com `CodigoDeVerificacao`, ao lado: mesma
    /// ideia de HMAC + comparação em tempo constante, para um problema diferente.
    ///
    /// === O QUE ESTE MECANISMO NÃO FAZ ===
    ///
    /// Ele **não é revogável**: enquanto não expirar, quem tiver o link entra.
    /// É a mesma limitação do JWT, e pelo mesmo motivo — a validação não consulta
    /// nada. É por isso que a validade é curta (minutos/horas, não dias), e é por
    /// isso que ele só deve assinar conteúdo cuja exposição temporária seja
    /// aceitável. Para um documento sigiloso, a resposta certa continua sendo
    /// exigir sessão.
    /// </summary>
    public static class AssinaturaDeLinkTemporario
    {
        /// <summary>
        /// Gera a assinatura de um arquivo, válida até <paramref name="expiraEmUtc"/>.
        /// </summary>
        public static string Gerar(string pasta, string nomeDoArquivo, DateTime expiraEmUtc, byte[] chaveSecreta)
        {
            return Calcular(MontarCargaUtil(pasta, nomeDoArquivo, ParaUnix(expiraEmUtc)), chaveSecreta);
        }

        /// <summary>
        /// Confere uma assinatura recebida na query string.
        ///
        /// Devolve `false` para tudo que estiver errado — assinatura inválida,
        /// link expirado, parâmetro ausente ou mal formado. Quem chama responde
        /// **um único 404** para todos esses casos: distinguir "expirou" de
        /// "assinatura inválida" contaria a quem sonda o servidor o que existe e
        /// como o mecanismo funciona.
        /// </summary>
        public static bool Conferir(string pasta, string nomeDoArquivo, string expiraEmUnix,
                                    string assinaturaRecebida, byte[] chaveSecreta, DateTime agoraUtc)
        {
            if (string.IsNullOrWhiteSpace(expiraEmUnix) || string.IsNullOrWhiteSpace(assinaturaRecebida))
                return false;

            long expira;
            if (!long.TryParse(expiraEmUnix, NumberStyles.Integer, CultureInfo.InvariantCulture, out expira))
                return false;

            // A EXPIRACAO É CONFERIDA ANTES DA ASSINATURA, de proposito: um link
            // vencido nem chega a gastar um HMAC. Nao ha risco de vazamento por
            // tempo aqui, porque a data é publica - ela viaja na propria URL.
            if (ParaUnix(agoraUtc) > expira) return false;

            var esperada = Calcular(MontarCargaUtil(pasta, nomeDoArquivo, expira), chaveSecreta);

            return ComparacaoEmTempoConstante(esperada, assinaturaRecebida);
        }

        /// <summary>Momento de expiração em segundos desde 1970 (o formato que vai na URL).</summary>
        public static long ParaUnix(DateTime momentoUtc)
        {
            return (long)(momentoUtc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        /// <summary>
        /// Monta o texto que será assinado.
        ///
        /// === O SEPARADOR NÃO É DETALHE ===
        /// Concatenar sem separador criaria uma ambiguidade explorável: a pasta
        /// "produtos" com o arquivo "a.jpg" e a pasta "produto" com o arquivo
        /// "sa.jpg" produziriam a MESMA carga ("produtosa.jpg") e, portanto, a
        /// mesma assinatura válida. Com "|" entre os campos — caractere que não
        /// aparece em nome de arquivo nem em nome de pasta aqui — cada
        /// combinação tem uma carga única.
        ///
        /// A família desse erro tem nome: *ambiguidade de concatenação*. Ela
        /// aparece sempre que campos de tamanho variável viram uma string só.
        /// </summary>
        private static string MontarCargaUtil(string pasta, string nomeDoArquivo, long expiraEmUnix)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}",
                                 pasta, nomeDoArquivo, expiraEmUnix);
        }

        private static string Calcular(string cargaUtil, byte[] chaveSecreta)
        {
            if (chaveSecreta == null || chaveSecreta.Length == 0)
                throw new Comum.ExcecaoDeDominio("Chave secreta de assinatura nao configurada.");

            using (var hmac = new HMACSHA256(chaveSecreta))
            {
                var bytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(cargaUtil));

                // Base64 comum usa "+", "/" e "=", que precisam de escape em URL e
                // costumam ser corrompidos por quem copia e cola o link. Esta é a
                // variante "base64url", a mesma que o JWT usa nos seus segmentos.
                return Convert.ToBase64String(bytes)
                              .Replace('+', '-')
                              .Replace('/', '_')
                              .TrimEnd('=');
            }
        }

        /// <summary>
        /// Comparação que gasta o MESMO tempo independentemente de onde os
        /// valores divergem.
        ///
        /// O "==" de string para na primeira diferença. Medindo o tempo de
        /// resposta com muitas requisições, dá para descobrir a assinatura
        /// caractere por caractere (timing attack). É difícil pela rede, e a
        /// defesa custa três linhas — então não há motivo para não fazê-la.
        ///
        /// A mesma função existe em <see cref="CodigoDeVerificacao"/>. Duplicação
        /// consciente: unificar exigiria um utilitário de criptografia
        /// compartilhado, e duas cópias de seis linhas sem estado custam menos
        /// que uma indireção a mais no caminho de leitura de quem estuda.
        /// </summary>
        private static bool ComparacaoEmTempoConstante(string a, string b)
        {
            if (a == null || b == null) return false;
            if (a.Length != b.Length) return false;

            var diferenca = 0;
            for (var i = 0; i < a.Length; i++)
                diferenca |= a[i] ^ b[i];

            return diferenca == 0;
        }
    }
}
