using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Seguranca;

namespace GestaoPedidos.Application.Seguranca
{
    public interface IServicoDeCodigoDeVerificacao
    {
        /// <summary>
        /// Gera um codigo novo, invalida os anteriores e envia por e-mail.
        /// Devolve false quando o limite anti-abuso foi atingido.
        /// </summary>
        bool GerarEEnviar(string usuarioId, string emailDoUsuario, PropositoDoCodigo proposito);

        ResultadoDaValidacao Validar(string usuarioId, PropositoDoCodigo proposito, string codigoInformado);
    }

    /// <summary>
    /// Orquestra o ciclo de vida dos codigos de verificacao (2FA e confirmacao
    /// de e-mail).
    ///
    /// A SEGURANCA EM SI ESTA NA ENTIDADE CodigoDeVerificacao (hash, expiracao,
    /// tentativas, uso unico, comparacao em tempo constante). Aqui tratamos do
    /// que a entidade nao tem como saber sozinha:
    ///
    ///   - quantos codigos este usuario ja pediu ultimamente (anti-abuso);
    ///   - invalidar os codigos anteriores;
    ///   - enviar o e-mail;
    ///   - gravar.
    ///
    /// === REGRAS QUE VOCE PRECISA CONHECER AO MEXER AQUI ===
    ///
    /// 1. O CODIGO EM TEXTO PURO SO EXISTE NA VARIAVEL LOCAL codigoEmTextoPuro
    ///    DESTE METODO (gerada, entregue ao hash e entregue ao e-mail) e no corpo
    ///    do e-mail. Nunca em log, nunca na URL, nunca em TempData, nunca no banco.
    ///
    /// 2. Procure por "codigo" nos logs deste arquivo: voce vai ver que registramos
    ///    QUE um codigo foi enviado, e nunca QUAL foi. Se o codigo aparecesse no
    ///    log, qualquer pessoa com acesso ao arquivo passaria pelo segundo fator -
    ///    ou seja, o 2FA viraria decoracao.
    ///
    /// 3. O limite de envios por janela existe para o sistema nao virar arma de
    ///    spam contra o e-mail de um usuario (e para nao queimarmos a reputacao
    ///    do nosso servidor SMTP).
    /// </summary>
    public class ServicoDeCodigoDeVerificacao : IServicoDeCodigoDeVerificacao
    {
        private const int JanelaAntiAbusoEmMinutos = 15;

        private readonly ICodigoDeVerificacaoRepositorio _codigos;
        private readonly IEnviadorDeEmail _email;
        private readonly IConfiguracaoDaAplicacao _configuracao;
        private readonly IUnidadeDeTrabalho _unidadeDeTrabalho;
        private readonly IRelogio _relogio;
        private readonly ILogAplicacao _log;

        public ServicoDeCodigoDeVerificacao(ICodigoDeVerificacaoRepositorio codigos,
                                            IEnviadorDeEmail email,
                                            IConfiguracaoDaAplicacao configuracao,
                                            IUnidadeDeTrabalho unidadeDeTrabalho,
                                            IRelogio relogio,
                                            ILogAplicacao log)
        {
            _codigos = codigos;
            _email = email;
            _configuracao = configuracao;
            _unidadeDeTrabalho = unidadeDeTrabalho;
            _relogio = relogio;
            _log = log;
        }

        public bool GerarEEnviar(string usuarioId, string emailDoUsuario, PropositoDoCodigo proposito)
        {
            var gerados = _codigos.ContarGeradosRecentemente(usuarioId, proposito, JanelaAntiAbusoEmMinutos);

            if (gerados >= _configuracao.LimiteDeCodigosPorJanela)
            {
                _log.Seguranca("Limite de envio de codigos atingido. UsuarioId={UsuarioId} Proposito={Proposito}",
                    usuarioId, proposito);
                return false;
            }

            var agora = _relogio.AgoraUtc;

            // Codigos anteriores morrem. Se varios ficassem validos ao mesmo tempo,
            // um atacante teria varias chances simultaneas de acertar por sorte -
            // e pedir "reenviar" cinco vezes multiplicaria essas chances.
            foreach (var anterior in _codigos.ObterNaoUtilizados(usuarioId, proposito))
                anterior.Invalidar(agora);

            // A partir daqui o texto puro existe. Ele morre no fim do metodo.
            var codigoEmTextoPuro = GeradorDeCodigoNumerico.Gerar();

            var codigo = CodigoDeVerificacao.Criar(usuarioId, proposito, codigoEmTextoPuro,
                                                   _configuracao.ChaveSecretaDeCodigos,
                                                   agora, CodigoDeVerificacao.DuracaoPadrao);

            _codigos.Adicionar(codigo);
            _unidadeDeTrabalho.Salvar();

            // O envio acontece DEPOIS de gravar, e de proposito.
            // Se enviassemos antes e a gravacao falhasse, o usuario receberia um
            // codigo que o sistema nao reconhece - o pior dos dois mundos.
            _email.Enviar(MontarMensagem(emailDoUsuario, proposito, codigoEmTextoPuro));

            // Note: o log registra o ENVIO, nunca o CODIGO.
            _log.Seguranca("Codigo de verificacao enviado. UsuarioId={UsuarioId} Proposito={Proposito}",
                usuarioId, proposito);

            return true;
        }

        public ResultadoDaValidacao Validar(string usuarioId, PropositoDoCodigo proposito, string codigoInformado)
        {
            var agora = _relogio.AgoraUtc;

            var candidatos = _codigos.ObterNaoUtilizados(usuarioId, proposito);

            if (candidatos.Count == 0)
            {
                _log.Seguranca("Tentativa de validacao sem codigo ativo. UsuarioId={UsuarioId}", usuarioId);
                return ResultadoDaValidacao.Expirado;
            }

            // Como sempre invalidamos os anteriores, na pratica ha no maximo um
            // ativo. O laco cobre o caso de corrida (dois envios simultaneos).
            var resultado = ResultadoDaValidacao.CodigoIncorreto;

            foreach (var candidato in candidatos)
            {
                var resultadoAtual = candidato.Validar(codigoInformado, _configuracao.ChaveSecretaDeCodigos, agora);

                if (resultadoAtual == ResultadoDaValidacao.Valido)
                {
                    resultado = ResultadoDaValidacao.Valido;
                    break;
                }

                // Guardamos a razao mais informativa para devolver ao usuario.
                if (resultadoAtual != ResultadoDaValidacao.CodigoIncorreto)
                    resultado = resultadoAtual;
            }

            // IMPORTANTE: gravamos mesmo quando o codigo esta ERRADO, porque a
            // entidade incrementou o contador de tentativas. Sem este Salvar(), o
            // contador nunca persistiria e o limite de tentativas nao existiria -
            // a protecao contra forca bruta seria puramente decorativa.
            _unidadeDeTrabalho.Salvar();

            if (resultado != ResultadoDaValidacao.Valido)
                _log.Seguranca("Falha na validacao de codigo. UsuarioId={UsuarioId} Motivo={Motivo}",
                    usuarioId, resultado);

            return resultado;
        }

        private MensagemDeEmail MontarMensagem(string destinatario, PropositoDoCodigo proposito, string codigo)
        {
            var titulo = proposito == PropositoDoCodigo.AutenticacaoEmDoisFatores
                ? "Seu codigo de acesso"
                : "Confirme seu e-mail";

            var explicacao = proposito == PropositoDoCodigo.AutenticacaoEmDoisFatores
                ? "Use o codigo abaixo para concluir seu login."
                : "Use o codigo abaixo para confirmar seu endereco de e-mail.";

            // O corpo e montado com valores controlados por nos (o codigo e
            // numerico, gerado pelo sistema). Nao ha dado livre do usuario aqui -
            // e por isso que nao ha risco de injecao de HTML neste ponto.
            var corpo = string.Format(
                "<div style=\"font-family:Segoe UI,Arial,sans-serif;font-size:15px;color:#212529\">" +
                "<h2 style=\"margin:0 0 12px\">{0}</h2>" +
                "<p>{1}</p>" +
                "<p style=\"font-size:32px;letter-spacing:8px;font-weight:bold;margin:24px 0\">{2}</p>" +
                "<p>O codigo expira em {3} minutos e pode ser usado uma unica vez.</p>" +
                "<hr><p style=\"font-size:12px;color:#6c757d\">Se voce nao solicitou este codigo, " +
                "ignore este e-mail e considere trocar sua senha.</p></div>",
                titulo, explicacao, codigo, (int)CodigoDeVerificacao.DuracaoPadrao.TotalMinutes);

            return new MensagemDeEmail(destinatario, _configuracao.NomeDaAplicacao + " - " + titulo, corpo);
        }
    }
}
