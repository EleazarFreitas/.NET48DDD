using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;

namespace GestaoPedidos.Infrastructure.Identidade
{
    /// <summary>
    /// Usuario do sistema (login). Estende o IdentityUser do ASP.NET Identity.
    ///
    /// === POR QUE O USUARIO NAO ESTA NO DOMAIN? ===
    /// Porque ele NAO é uma entidade do nosso negocio - ele é um detalhe do
    /// mecanismo de autenticacao. IdentityUser ja vem com PasswordHash,
    /// SecurityStamp, LockoutEndDate, Roles, Claims... tudo infraestrutura.
    ///
    /// Se colocassemos esta classe no Domain, o Domain teria que referenciar
    /// Microsoft.AspNet.Identity.EntityFramework - e a camada que deveria ser a
    /// mais independente do sistema passaria a depender de um framework de
    /// autenticacao e de um ORM.
    ///
    /// E COMO O DOMINIO SE REFERE A UM USUARIO?
    /// Por Id (string), como em RegistroDeAuditoria.UsuarioId. O dominio nao
    /// precisa saber mais que isso.
    ///
    /// === O QUE O IdentityUser JA RESOLVE (e que voce nao deve reimplementar) ===
    ///   - PasswordHash        : senha com PBKDF2 + salt. NUNCA em texto puro.
    ///   - SecurityStamp       : muda quando a senha muda, invalidando as sessoes
    ///                           antigas. É o que faz "trocar a senha desconecta
    ///                           os outros dispositivos" funcionar.
    ///   - AccessFailedCount   : tentativas erradas, base do bloqueio por
    ///                           forca bruta (lockout).
    ///   - TwoFactorEnabled    : liga/desliga o 2FA por usuario.
    ///   - EmailConfirmed      : e-mail verificado.
    ///
    /// Escrever isso a mao é um dos erros mais caros que um time pode cometer.
    /// </summary>
    public class Usuario : IdentityUser
    {
        /// <summary>Nome exibido no menu e usado nos e-mails.</summary>
        public string NomeCompleto { get; set; }

        /// <summary>
        /// Nome do arquivo da foto de perfil (nunca o caminho completo).
        /// Mesmo cuidado explicado em Domain/Produtos/Produto.cs.
        /// </summary>
        public string NomeDoArquivoDeAvatar { get; set; }

        public DateTime DataDeCadastroUtc { get; set; }

        public DateTime? UltimoAcessoUtc { get; set; }

        /// <summary>
        /// Gera a identidade (o conjunto de claims) que vai dentro do cookie.
        ///
        /// CLAIM é uma afirmacao sobre o usuario: "o e-mail dele é X",
        /// "ele pertence a role Administrador". Depois do login, a aplicacao le
        /// as claims do cookie em vez de ir ao banco a cada requisicao - por isso
        /// as telas sao rapidas.
        ///
        /// CUIDADO IMPORTANTE: como as claims ficam no cookie, elas sao um retrato
        /// do momento do login. Se um administrador remover a role de alguem que
        /// esta logado, o cookie antigo continua dizendo que ele é Admin ate
        /// expirar. Por isso o OWIN esta configurado para revalidar a identidade
        /// periodicamente (validateInterval) - veja Web/App_Start/Startup.Auth.cs.
        ///
        /// E NUNCA coloque dado sensivel em claim: o cookie é assinado (nao pode
        /// ser adulterado), mas o conteudo é legivel por quem tiver o cookie.
        /// </summary>
        public async Task<ClaimsIdentity> GerarIdentidadeAsync(UserManager<Usuario> gerenciadorDeUsuarios)
        {
            var identidade = await gerenciadorDeUsuarios.CreateIdentityAsync(
                this, DefaultAuthenticationTypes.ApplicationCookie);

            // Claim propria: evita ir ao banco so para escrever "Ola, Fulano" no menu.
            identidade.AddClaim(new Claim("NomeCompleto", NomeCompleto ?? Email ?? string.Empty));

            return identidade;
        }
    }
}
