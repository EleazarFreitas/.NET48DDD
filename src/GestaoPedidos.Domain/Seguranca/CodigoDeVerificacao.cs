using System;
using System.Security.Cryptography;
using System.Text;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Seguranca
{
    public enum PropositoDoCodigo
    {
        /// <summary>Segundo fator do login.</summary>
        AutenticacaoEmDoisFatores = 1,

        /// <summary>Confirmacao de endereco de e-mail no cadastro.</summary>
        ConfirmacaoDeEmail = 2
    }

    public enum ResultadoDaValidacao
    {
        Valido = 0,
        CodigoIncorreto = 1,
        Expirado = 2,
        JaUtilizado = 3,
        LimiteDeTentativasExcedido = 4
    }

    /// <summary>
    /// Codigo de verificacao de uso unico (2FA por e-mail e confirmacao de e-mail).
    ///
    /// TODAS as regras de seguranca do 2FA estao NESTA classe, de proposito: assim
    /// nao ha como um caminho novo (uma API, uma tela futura) esquecer de aplicar
    /// uma delas. As regras sao:
    ///
    ///   1. O codigo em texto puro NUNCA e gravado. Guardamos apenas um hash.
    ///   2. O hash e HMAC-SHA256 com uma chave secreta do servidor ("pepper").
    ///   3. O codigo EXPIRA (5 minutos por padrao).
    ///   4. Ha limite de tentativas (5). Estourou, o codigo morre.
    ///   5. Uso unico: depois de validado, nao serve mais.
    ///   6. A comparacao e feita em TEMPO CONSTANTE.
    ///
    /// POR QUE HMAC E NAO SHA256 PURO?
    /// O codigo tem so 6 digitos, ou seja, 1 milhao de possibilidades. Um SHA256
    /// simples seria quebrado por forca bruta em segundos se o banco vazasse -
    /// basta gerar o hash dos 1.000.000 de codigos e comparar. Com HMAC, o atacante
    /// tambem precisa da chave secreta, que nao esta no banco (fica na configuracao
    /// do servidor). Isso se chama "pepper".
    ///
    /// E POR QUE NAO BCRYPT/PBKDF2, COMO EM SENHA?
    /// Porque as ameacas sao diferentes. Senha vive por anos e e reutilizada pelo
    /// usuario em outros sites, entao precisa de hash lento. Este codigo vive 5
    /// minutos, permite 5 tentativas e e descartado. HMAC-SHA256 + expiracao +
    /// limite de tentativas cobre o risco real. Usar PBKDF2 aqui so deixaria cada
    /// login lento sem ganho pratico.
    ///
    /// O CODIGO EM TEXTO PURO existe em apenas dois lugares: na memoria por alguns
    /// milissegundos e no corpo do e-mail. Nunca em log, nunca na URL, nunca no banco.
    /// </summary>
    public class CodigoDeVerificacao : Entidade
    {
        public const int LimiteDeTentativas = 5;
        public static readonly TimeSpan DuracaoPadrao = TimeSpan.FromMinutes(5);

        public string UsuarioId { get; private set; }
        public PropositoDoCodigo Proposito { get; private set; }

        /// <summary>HMAC-SHA256 do codigo, em Base64. O codigo em si nao existe aqui.</summary>
        public string CodigoHash { get; private set; }

        public DateTime CriadoEmUtc { get; private set; }
        public DateTime ExpiraEmUtc { get; private set; }
        public int Tentativas { get; private set; }
        public DateTime? UtilizadoEmUtc { get; private set; }

        protected CodigoDeVerificacao() { }

        /// <summary>
        /// Cria o registro a partir do codigo em texto puro.
        ///
        /// Repare que o codigo entra, vira hash e sai do escopo: a entidade nao
        /// guarda o texto puro nem em um campo privado. Quem precisa envia-lo por
        /// e-mail e o chamador, que ainda tem a variavel local.
        /// </summary>
        public static CodigoDeVerificacao Criar(string usuarioId, PropositoDoCodigo proposito,
                                                string codigoEmTextoPuro, byte[] chaveSecreta,
                                                DateTime agoraUtc, TimeSpan duracao)
        {
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(usuarioId), "Usuario e obrigatorio.");
            ExcecaoDeDominio.Se(string.IsNullOrWhiteSpace(codigoEmTextoPuro), "Codigo e obrigatorio.");

            return new CodigoDeVerificacao
            {
                UsuarioId = usuarioId,
                Proposito = proposito,
                CodigoHash = CalcularHash(codigoEmTextoPuro, chaveSecreta),
                CriadoEmUtc = agoraUtc,
                ExpiraEmUtc = agoraUtc.Add(duracao),
                Tentativas = 0
            };
        }

        /// <summary>
        /// Valida o codigo informado pelo usuario.
        ///
        /// A ORDEM DAS VERIFICACOES IMPORTA: checamos "ja usado", "expirado" e
        /// "limite de tentativas" ANTES de comparar o hash. Nao e por tempo de
        /// resposta (a comparacao e em tempo constante, entao ela nao vaza se
        /// o codigo bateu): e por SEMANTICA. Um codigo morto nao deve consumir
        /// tentativa, nem ser marcado como usado, nem devolver "correto" por
        /// engano para um fluxo que depois ignore o estado. Primeiro se decide
        /// se o codigo ainda esta em jogo; so entao vale a pena olhar o valor.
        ///
        /// E note: a tentativa e contabilizada SEMPRE que o codigo esta ativo,
        /// mesmo quando o usuario erra. E justamente isso que impede forca bruta -
        /// sem o contador, um script testaria os 1.000.000 de codigos.
        /// </summary>
        public ResultadoDaValidacao Validar(string codigoInformado, byte[] chaveSecreta, DateTime agoraUtc)
        {
            if (UtilizadoEmUtc.HasValue) return ResultadoDaValidacao.JaUtilizado;
            if (agoraUtc > ExpiraEmUtc) return ResultadoDaValidacao.Expirado;
            if (Tentativas >= LimiteDeTentativas) return ResultadoDaValidacao.LimiteDeTentativasExcedido;

            Tentativas++;

            if (string.IsNullOrWhiteSpace(codigoInformado))
                return ResultadoDaValidacao.CodigoIncorreto;

            var hashInformado = CalcularHash(codigoInformado.Trim(), chaveSecreta);

            if (!ComparacaoEmTempoConstante(hashInformado, CodigoHash))
                return ResultadoDaValidacao.CodigoIncorreto;

            UtilizadoEmUtc = agoraUtc;
            return ResultadoDaValidacao.Valido;
        }

        /// <summary>
        /// Invalida o codigo sem consumi-lo em uma tentativa.
        /// Usado quando o usuario pede um codigo novo: o anterior precisa morrer,
        /// senao ficariam varios codigos validos ao mesmo tempo - o que multiplica
        /// as chances de um atacante acertar por forca bruta.
        /// </summary>
        public void Invalidar(DateTime agoraUtc)
        {
            if (!UtilizadoEmUtc.HasValue) UtilizadoEmUtc = agoraUtc;
        }

        public bool EstaAtivo(DateTime agoraUtc)
        {
            return !UtilizadoEmUtc.HasValue
                && agoraUtc <= ExpiraEmUtc
                && Tentativas < LimiteDeTentativas;
        }

        private static string CalcularHash(string codigo, byte[] chaveSecreta)
        {
            if (chaveSecreta == null || chaveSecreta.Length == 0)
                throw new ExcecaoDeDominio("Chave secreta de verificacao nao configurada.");

            using (var hmac = new HMACSHA256(chaveSecreta))
            {
                return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(codigo)));
            }
        }

        /// <summary>
        /// Comparacao que gasta o MESMO tempo independentemente de onde os valores
        /// divergem.
        ///
        /// O "==" de string para assim que encontra a primeira diferenca. Medindo
        /// o tempo de resposta com muitas requisicoes, da para descobrir o valor
        /// caractere por caractere (timing attack). E um ataque dificil pela rede,
        /// mas a defesa custa tres linhas - entao nao ha motivo para nao faze-la.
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
