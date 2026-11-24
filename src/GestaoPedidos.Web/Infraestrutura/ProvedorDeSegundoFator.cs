using System;
using System.Threading.Tasks;
using GestaoPedidos.Infrastructure.Identidade;
using Microsoft.AspNet.Identity;

namespace GestaoPedidos.Web.Infraestrutura
{
    /// <summary>
    /// ============================================================================
    /// DECLARA AO ASP.NET IDENTITY QUE O USUARIO POSSUI UM SEGUNDO FATOR
    /// ============================================================================
    ///
    /// === POR QUE ESTA CLASSE PRECISA EXISTIR? ===
    /// O SignInManager so devolve SignInStatus.RequiresVerification quando DUAS
    /// condicoes sao verdadeiras:
    ///
    ///     1. usuario.TwoFactorEnabled == true
    ///     2. UserManager.GetValidTwoFactorProvidersAsync(id) devolve ao menos um
    ///
    /// Sem a condicao 2, o Identity conclui que nao ha como aplicar o segundo
    /// fator e faz o login DIRETO - mesmo com a coluna TwoFactorEnabled marcada
    /// no banco.
    ///
    /// >>> Esse é um comportamento silencioso e perigoso: voce ativa o 2FA na
    /// >>> tela, o banco registra, e o login continua passando so com a senha.
    /// >>> Nada falha, nada avisa. Se voce nao testar o fluxo completo, vai
    /// >>> acreditar que o sistema esta protegido quando nao esta.
    ///
    /// === POR QUE NAO USAMOS O EmailTokenProvider DO PROPRIO IDENTITY? ===
    /// Porque queremos que as regras do codigo (hash com HMAC, expiracao em 5
    /// minutos, limite de 5 tentativas, uso unico, anti-abuso de reenvio) fiquem
    /// VISIVEIS e TESTAVEIS no dominio, em
    /// Domain/Seguranca/CodigoDeVerificacao.cs - e nao escondidas dentro do
    /// framework.
    ///
    /// Por isso a divisao:
    ///   - ESTA CLASSE responde apenas "sim, este usuario tem segundo fator";
    ///   - a GERACAO e a VALIDACAO acontecem explicitamente em
    ///     ContaController.EnviarCodigo / ContaController.VerificarCodigo ->
    ///     ServicoDeCodigoDeVerificacao -> CodigoDeVerificacao.
    ///
    /// Os metodos de geracao/validacao abaixo NAO sao usados pelo nosso fluxo, e
    /// estao implementados de forma conservadora (nunca validam nada), para que
    /// ninguem consiga autenticar por um caminho alternativo sem passar pelas
    /// regras do dominio.
    /// </summary>
    public class ProvedorDeSegundoFator : IUserTokenProvider<Usuario, string>
    {
        /// <summary>
        /// A UNICA pergunta que este provedor realmente responde.
        ///
        /// Exigir EmailConfirmed é essencial: o codigo é enviado por e-mail, entao
        /// permitir 2FA para um endereco nao confirmado poderia trancar o usuario
        /// para fora da propria conta (ou mandar o codigo para o e-mail errado).
        ///
        /// >>> CONSEQUENCIA QUE VOCE PRECISA CONHECER <<<
        /// Se o usuario marcar "2FA" no perfil mas NAO tiver confirmado o e-mail,
        /// este metodo devolve false, o Identity conclui que nao ha segundo fator
        /// aplicavel e o login passa so com a senha. A tela continua mostrando o
        /// 2FA ligado. É o mesmo tipo de falha silenciosa descrita acima, so que
        /// por outro caminho - e é o motivo de a tela de perfil exibir o estado da
        /// confirmacao de e-mail ao lado da opcao de 2FA.
        /// </summary>
        public Task<bool> IsValidProviderForUserAsync(UserManager<Usuario, string> gerenciador, Usuario usuario)
        {
            return Task.FromResult(usuario.TwoFactorEnabled && usuario.EmailConfirmed);
        }

        /// <summary>
        /// Nao utilizado: quem gera e envia o codigo é o ServicoDeCodigoDeVerificacao,
        /// chamado explicitamente por ContaController.EnviarCodigo.
        /// </summary>
        public Task<string> GenerateAsync(string proposito, UserManager<Usuario, string> gerenciador, Usuario usuario)
        {
            return Task.FromResult(string.Empty);
        }

        /// <summary>
        /// Devolve SEMPRE false, de proposito.
        ///
        /// A validacao verdadeira acontece em ContaController.VerificarCodigo, que
        /// chama o dominio. Se este metodo aceitasse algum valor, existiria um
        /// segundo caminho de validacao - sem expiracao, sem limite de tentativas
        /// e sem uso unico. Em seguranca, um caminho alternativo nao vigiado é
        /// exatamente por onde o problema entra.
        /// </summary>
        public Task<bool> ValidateAsync(string proposito, string token,
                                        UserManager<Usuario, string> gerenciador, Usuario usuario)
        {
            return Task.FromResult(false);
        }

        /// <summary>Nao utilizado: o e-mail é enviado junto com a geracao do codigo.</summary>
        public Task NotifyAsync(string token, UserManager<Usuario, string> gerenciador, Usuario usuario)
        {
            return Task.FromResult(0);
        }
    }
}
