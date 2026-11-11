using System;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// Outro usuario alterou o mesmo registro entre a nossa leitura e a nossa
    /// gravacao (concorrencia otimista detectada pela coluna RowVersion).
    ///
    /// POR QUE TRADUZIR A EXCECAO DO EF EM VEZ DE DEIXAR A ORIGINAL SUBIR?
    /// Porque a excecao original e DbUpdateConcurrencyException, do
    /// EntityFramework. Se a camada Application fizesse catch dela, passaria a
    /// depender do EF6 - e a arquitetura em camadas viraria enfeite.
    ///
    /// Entao a Infrastructure (unica que conhece o EF) captura a excecao dela e
    /// relanca ESTA, que e um conceito do nosso dominio. Esse padrao chama-se
    /// "traducao de excecao" e vale para qualquer fronteira: SqlException,
    /// SmtpException, HttpRequestException - nenhuma delas deveria vazar para
    /// fora da camada que conhece aquela tecnologia.
    ///
    /// Repare que ela NAO herda de ExcecaoDeDominio: nao e o usuario que errou,
    /// e uma condicao tecnica. Quem decide como apresentar isso e o caso de uso
    /// (veja PedidoAppServico.Finalizar).
    ///
    /// A InnerException original e SEMPRE preservada - sem ela, o log perderia a
    /// pista do que realmente aconteceu no banco.
    /// </summary>
    [Serializable]
    public class ExcecaoDeConcorrencia : Exception
    {
        public ExcecaoDeConcorrencia(string mensagem, Exception excecaoOriginal)
            : base(mensagem, excecaoOriginal)
        {
        }
    }
}
