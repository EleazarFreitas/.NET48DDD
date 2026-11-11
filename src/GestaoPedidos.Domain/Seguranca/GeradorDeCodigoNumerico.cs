using System;
using System.Security.Cryptography;

namespace GestaoPedidos.Domain.Seguranca
{
    /// <summary>
    /// Gera o codigo numerico enviado por e-mail no 2FA.
    ///
    /// POR QUE NAO USAR new Random()?
    /// Porque System.Random e um gerador PSEUDO-aleatorio, criado para simulacoes
    /// e jogos, nao para seguranca. Ele e semeado pelo relogio e sua sequencia e
    /// previsivel: quem descobre o estado interno consegue prever os proximos
    /// valores. Para qualquer coisa que protege uma conta (codigo 2FA, token de
    /// recuperacao de senha, id de sessao) o correto e um gerador
    /// CRIPTOGRAFICAMENTE SEGURO - no .NET Framework, RandomNumberGenerator.
    ///
    /// Esta e uma daquelas trocas que nao custam nada e evitam uma falha seria.
    ///
    /// Detalhe adicional: o descarte do modulo enviesado (rejection sampling)
    /// abaixo garante que todos os codigos sejam igualmente provaveis. Fazer
    /// simplesmente "valor % 1000000" tornaria os codigos baixos um pouco mais
    /// frequentes. O impacto e pequeno, mas o custo de fazer certo tambem e.
    /// </summary>
    public static class GeradorDeCodigoNumerico
    {
        public const int QuantidadeDeDigitos = 6;

        public static string Gerar()
        {
            const uint intervalo = 1000000; // 000000 a 999999
            const uint limite = uint.MaxValue - (uint.MaxValue % intervalo);

            using (var rng = RandomNumberGenerator.Create())
            {
                var bytes = new byte[4];

                while (true)
                {
                    rng.GetBytes(bytes);
                    var valor = BitConverter.ToUInt32(bytes, 0);

                    if (valor >= limite) continue; // descarta a faixa que causaria vies

                    return (valor % intervalo).ToString("D" + QuantidadeDeDigitos);
                }
            }
        }
    }
}
