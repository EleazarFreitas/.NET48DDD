using System.Collections.Generic;

namespace GestaoPedidos.Domain.Seguranca
{
    public interface ICodigoDeVerificacaoRepositorio
    {
        void Adicionar(CodigoDeVerificacao codigo);

        /// <summary>
        /// Retorna os codigos ainda nao utilizados do usuario para um proposito.
        /// Usado para (a) validar o codigo informado e (b) invalidar os anteriores
        /// quando um novo é solicitado.
        /// </summary>
        IReadOnlyList<CodigoDeVerificacao> ObterNaoUtilizados(string usuarioId, PropositoDoCodigo proposito);

        /// <summary>
        /// Quantos codigos foram gerados para este usuario nos ultimos minutos.
        ///
        /// Isto é PROTECAO CONTRA ABUSO: sem ela, alguem poderia clicar em
        /// "reenviar codigo" mil vezes e usar o sistema como maquina de spam
        /// contra o e-mail da vitima (e queimar a reputacao do nosso servidor SMTP).
        /// </summary>
        int ContarGeradosRecentemente(string usuarioId, PropositoDoCodigo proposito, int minutos);
    }
}
