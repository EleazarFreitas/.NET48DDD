using System;
using System.Configuration;
using System.Text;
using GestaoPedidos.Application.Abstracoes;

namespace GestaoPedidos.Infrastructure.Servicos
{
    /// <summary>
    /// Le as configuracoes do Web.config e as entrega tipadas.
    ///
    /// === FAIL FAST: FALHAR CEDO E DE PROPOSITO ===
    /// Este objeto e criado UMA vez, na inicializacao da aplicacao. Se faltar uma
    /// configuracao obrigatoria, a aplicacao NAO SOBE e a mensagem diz exatamente
    /// qual chave falta.
    ///
    /// Isso e muito melhor que a alternativa: subir normalmente e quebrar so
    /// quando o primeiro usuario tentar fazer login as 15h, com um
    /// NullReferenceException que nao diz nada sobre configuracao. Errar cedo,
    /// alto e claro poupa horas de investigacao.
    /// </summary>
    public class ConfiguracaoDoWebConfig : IConfiguracaoDaAplicacao
    {
        private const int TamanhoMinimoDeChaveSecreta = 32; // 256 bits

        public bool AmbienteDeDesenvolvimento { get; private set; }
        public string NomeDaAplicacao { get; private set; }
        public string UrlBase { get; private set; }
        public string RemetenteDeEmail { get; private set; }
        public string NomeDoRemetenteDeEmail { get; private set; }
        public byte[] ChaveSecretaDeCodigos { get; private set; }
        public byte[] ChaveSecretaDeJwt { get; private set; }
        public byte[] ChaveSecretaDeLinks { get; private set; }
        public string EmissorDeJwt { get; private set; }
        public string AudienciaDeJwt { get; private set; }
        public TimeSpan DuracaoDoTokenJwt { get; private set; }
        public int LimiteDeCodigosPorJanela { get; private set; }
        public int TamanhoMaximoDeUploadEmBytes { get; private set; }
        public TimeSpan ValidadeDeLinkDeArquivo { get; private set; }

        public ConfiguracaoDoWebConfig()
        {
            AmbienteDeDesenvolvimento = LerBooleano("Ambiente:Desenvolvimento", false);
            NomeDaAplicacao = LerTexto("Aplicacao:Nome", "Gestao de Pedidos");
            UrlBase = LerTexto("Aplicacao:UrlBase", "https://localhost:44380").TrimEnd('/');

            RemetenteDeEmail = LerTextoObrigatorio("Email:Remetente");
            NomeDoRemetenteDeEmail = LerTexto("Email:NomeDoRemetente", NomeDaAplicacao);

            ChaveSecretaDeCodigos = LerChaveSecreta("Seguranca:ChaveDeCodigos");
            ChaveSecretaDeJwt = LerChaveSecreta("Jwt:Chave");

            // === POR QUE TRES CHAVES, E NAO UMA SO? ===
            //
            // Porque cada uma protege uma coisa diferente, com um raio de dano
            // diferente se vazar:
            //
            //   ChaveDeCodigos -> hash dos codigos 2FA
            //   Jwt:Chave      -> assinatura dos tokens da API
            //   ChaveDeLinks   -> assinatura dos links temporarios de arquivo
            //
            // Com uma chave unica, vazar o valor usado para assinar um link de
            // imagem (o de menor valor dos tres) permitiria forjar tokens JWT -
            // ou seja, entrar como qualquer usuario. Chaves separadas mantem o
            // estrago proporcional ao que vazou, e permitem trocar uma delas sem
            // invalidar as outras.
            //
            // Esse principio tem nome: separacao de segredos por proposito.
            ChaveSecretaDeLinks = LerChaveSecreta("Seguranca:ChaveDeLinks");

            EmissorDeJwt = LerTexto("Jwt:Emissor", "GestaoPedidos");
            AudienciaDeJwt = LerTexto("Jwt:Audiencia", "GestaoPedidos.Api");
            DuracaoDoTokenJwt = TimeSpan.FromMinutes(LerInteiro("Jwt:DuracaoEmMinutos", 30));

            LimiteDeCodigosPorJanela = LerInteiro("Seguranca:LimiteDeCodigosPorJanela", 5);
            TamanhoMaximoDeUploadEmBytes = LerInteiro("Upload:TamanhoMaximoEmMb", 2) * 1024 * 1024;
            ValidadeDeLinkDeArquivo = TimeSpan.FromMinutes(LerInteiro("Arquivos:ValidadeDoLinkEmMinutos", 60));
        }

        private static string LerTexto(string chave, string padrao)
        {
            var valor = ConfigurationManager.AppSettings[chave];
            return string.IsNullOrWhiteSpace(valor) ? padrao : valor.Trim();
        }

        private static string LerTextoObrigatorio(string chave)
        {
            var valor = ConfigurationManager.AppSettings[chave];

            if (string.IsNullOrWhiteSpace(valor))
                throw new ConfigurationErrorsException(string.Format(
                    "A configuracao obrigatoria '{0}' nao foi encontrada no Web.config (secao appSettings).", chave));

            return valor.Trim();
        }

        private static bool LerBooleano(string chave, bool padrao)
        {
            var valor = ConfigurationManager.AppSettings[chave];

            bool resultado;
            return bool.TryParse(valor, out resultado) ? resultado : padrao;
        }

        private static int LerInteiro(string chave, int padrao)
        {
            var valor = ConfigurationManager.AppSettings[chave];

            int resultado;
            return int.TryParse(valor, out resultado) ? resultado : padrao;
        }

        /// <summary>
        /// Le uma chave secreta e valida o tamanho minimo.
        ///
        /// === POR QUE EXIGIR 32 CARACTERES? ===
        /// Porque essas chaves protegem o 2FA e assinam os tokens da API. Uma
        /// chave curta como "segredo123" e quebravel por forca bruta em pouco
        /// tempo, e a partir dai um atacante consegue forjar tokens JWT validos -
        /// ou seja, entrar como qualquer usuario.
        ///
        /// A validacao esta aqui, e nao em um comentario dizendo "use uma chave
        /// forte", porque comentario ninguem obedece. Aqui a aplicacao se recusa
        /// a subir - e isso e intencional.
        ///
        /// === COMO GERAR UMA CHAVE BOA ===
        /// Use o script scripts/gerar-chaves.ps1 deste projeto. Ele usa
        /// RandomNumberGenerator, que e criptograficamente seguro. NAO use
        /// Get-Random (System.Random) para isto: e um gerador pseudo-aleatorio
        /// semeado pelo relogio, e a sequencia e previsivel - o proprio script
        /// explica a diferenca.
        ///
        /// === ONDE GUARDAR EM PRODUCAO ===
        /// NAO no Web.config versionado. Aponte a secao para um arquivo externo:
        ///     &lt;appSettings file="segredos.config"&gt;
        /// e mantenha segredos.config fora do controle de versao (e no .gitignore).
        /// </summary>
        private static byte[] LerChaveSecreta(string chave)
        {
            var valor = LerTextoObrigatorio(chave);

            // Esta checagem conta CARACTERES, nao entropia: "aaaa...a" com 32
            // letras passa, e a chave de desenvolvimento do Web.config (que e
            // publica) tambem. Ela existe para barrar o esquecimento grosseiro
            // - chave vazia ou "123" -, nao para atestar que a chave e boa.
            // Quem garante aleatoriedade e o scripts/gerar-chaves.ps1.
            if (valor.Length < TamanhoMinimoDeChaveSecreta)
                throw new ConfigurationErrorsException(string.Format(
                    "A chave '{0}' precisa ter ao menos {1} caracteres. " +
                    "Gere uma nova com o script scripts/gerar-chaves.ps1.",
                    chave, TamanhoMinimoDeChaveSecreta));

            return Encoding.UTF8.GetBytes(valor);
        }
    }

    /// <summary>
    /// Implementacao real de IRelogio.
    ///
    /// Uma classe de tres linhas que existe para que TODO o resto do sistema
    /// possa ser testado com o tempo sob controle. E o exemplo mais barato de
    /// "isolar o que voce nao controla".
    /// </summary>
    public class RelogioDoSistema : IRelogio
    {
        public DateTime AgoraUtc
        {
            get { return DateTime.UtcNow; }
        }
    }
}
