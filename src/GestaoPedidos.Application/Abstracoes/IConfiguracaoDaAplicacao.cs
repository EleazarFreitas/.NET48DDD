using System;

namespace GestaoPedidos.Application.Abstracoes
{
    /// <summary>
    /// Configuracoes da aplicacao, tipadas.
    ///
    /// POR QUE NAO CHAMAR ConfigurationManager.AppSettings["..."] DIRETO?
    /// Tres problemas praticos com a leitura espalhada:
    ///
    ///   1. ERRO DE DIGITACAO SILENCIOSO. AppSettings["Email:Rementente"] devolve
    ///      null sem reclamar, e o bug so aparece em producao. Aqui a chave e
    ///      lida em UM lugar, e a implementacao FALHA NA INICIALIZACAO se uma
    ///      configuracao obrigatoria estiver faltando (fail fast).
    ///   2. TIPAGEM. AppSettings devolve string. Todo lugar que precisa de um
    ///      numero repete int.Parse e o tratamento de erro.
    ///   3. TESTABILIDADE. ConfigurationManager depende de um arquivo .config.
    ///      Com a interface, o teste passa os valores que quiser.
    ///
    /// Implementacao: Infrastructure/Servicos/ConfiguracaoDoWebConfig.cs.
    ///
    /// === SOBRE SEGREDOS ===
    /// As chaves secretas (JWT, codigos 2FA, senha de SMTP) NAO devem ficar no
    /// Web.config versionado. Em desenvolvimento usamos valores de exemplo; em
    /// producao, a secao appSettings e apontada para um arquivo externo, fora do
    /// controle de versao. Veja o Web.config e a secao 29 de docs/docs.md.
    /// </summary>
    public interface IConfiguracaoDaAplicacao
    {
        /// <summary>true em desenvolvimento. Controla o detalhamento de erros na tela.</summary>
        bool AmbienteDeDesenvolvimento { get; }

        string NomeDaAplicacao { get; }

        /// <summary>
        /// URL base usada para montar links nos e-mails (reset de senha) e os
        /// links assinados de arquivo. A confirmacao de e-mail usa codigo de
        /// 6 digitos, nao link.
        /// </summary>
        string UrlBase { get; }

        string RemetenteDeEmail { get; }
        string NomeDoRemetenteDeEmail { get; }

        /// <summary>
        /// "pepper" usado no HMAC dos codigos de verificacao (2FA).
        /// Nunca e gravada no banco - e o que impede que um vazamento do banco
        /// exponha os codigos. Veja Domain/Seguranca/CodigoDeVerificacao.cs.
        /// </summary>
        byte[] ChaveSecretaDeCodigos { get; }

        /// <summary>Chave de assinatura dos tokens JWT da API.</summary>
        byte[] ChaveSecretaDeJwt { get; }

        /// <summary>
        /// Chave de assinatura dos links temporarios de arquivo.
        ///
        /// E uma TERCEIRA chave, separada das duas acima de proposito: se ela
        /// vazar, um atacante consegue forjar link de imagem - e nada alem
        /// disso. Com uma chave unica para tudo, o mesmo vazamento permitiria
        /// forjar token JWT e entrar como qualquer usuario.
        /// Veja Domain/Seguranca/AssinaturaDeLinkTemporario.cs.
        /// </summary>
        byte[] ChaveSecretaDeLinks { get; }

        string EmissorDeJwt { get; }
        string AudienciaDeJwt { get; }
        TimeSpan DuracaoDoTokenJwt { get; }

        /// <summary>Quantos codigos 2FA um usuario pode pedir em 15 minutos (anti-abuso).</summary>
        int LimiteDeCodigosPorJanela { get; }

        /// <summary>Tamanho maximo (em bytes) aceito em upload de imagem.</summary>
        int TamanhoMaximoDeUploadEmBytes { get; }

        /// <summary>
        /// Por quanto tempo um link assinado de arquivo continua valido.
        ///
        /// Curto de proposito (1 hora por padrao): assinatura NAO e revogavel,
        /// entao a validade e a unica forma de limitar o estrago de um link que
        /// vaze. Uma validade de 30 dias equivaleria a publicar o arquivo.
        /// </summary>
        TimeSpan ValidadeDeLinkDeArquivo { get; }
    }
}
