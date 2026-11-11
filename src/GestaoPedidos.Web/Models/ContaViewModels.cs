using System.ComponentModel.DataAnnotations;

namespace GestaoPedidos.Web.Models
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Informe o e-mail.")]
        [EmailAddress(ErrorMessage = "Informe um e-mail valido.")]
        [Display(Name = "E-mail")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Informe a senha.")]
        [DataType(DataType.Password)]   // <- faz o Razor gerar <input type="password">
        [Display(Name = "Senha")]
        public string Senha { get; set; }

        [Display(Name = "Manter conectado")]
        public bool LembrarDeMim { get; set; }
    }

    public class RegistroViewModel
    {
        [Required(ErrorMessage = "Informe seu nome.")]
        [StringLength(150, MinimumLength = 3)]
        [Display(Name = "Nome completo")]
        public string NomeCompleto { get; set; }

        [Required(ErrorMessage = "Informe o e-mail.")]
        [EmailAddress(ErrorMessage = "Informe um e-mail valido.")]
        [Display(Name = "E-mail")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Informe a senha.")]
        // O tamanho minimo tambem e validado pelo Identity
        // (GerenciadoresDeIdentidade.cs). Repetimos aqui para o usuario ver o
        // erro ANTES de enviar o formulario - e conveniencia, nao a garantia.
        [StringLength(100, MinimumLength = 8, ErrorMessage = "A senha deve ter ao menos 8 caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Senha")]
        public string Senha { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Confirme a senha")]
        // [Compare] evita o classico "digitei errado e nao sei minha propria senha".
        [Compare("Senha", ErrorMessage = "As senhas nao conferem.")]
        public string ConfirmacaoDeSenha { get; set; }
    }

    /// <summary>
    /// Tela do segundo fator.
    ///
    /// Repare no que NAO existe aqui: nao ha campo com o Id do usuario nem com o
    /// e-mail. Quem o sistema esta autenticando vem do COOKIE TEMPORARIO de 2FA
    /// (veja Startup.Auth.cs). Se o Id viesse em um campo escondido, qualquer um
    /// poderia troca-lo e tentar validar o codigo de outra pessoa.
    /// </summary>
    public class VerificacaoDeCodigoViewModel
    {
        [Required(ErrorMessage = "Informe o codigo recebido por e-mail.")]
        [StringLength(6, MinimumLength = 6, ErrorMessage = "O codigo tem 6 digitos.")]
        [Display(Name = "Codigo de verificacao")]
        public string Codigo { get; set; }

        public bool LembrarDeMim { get; set; }

        /// <summary>
        /// Para onde voltar depois do login. Sempre validado com Url.IsLocalUrl
        /// antes de ser usado - veja o comentario em ContaController.
        /// </summary>
        public string UrlDeRetorno { get; set; }
    }

    public class EsqueciSenhaViewModel
    {
        [Required(ErrorMessage = "Informe o e-mail.")]
        [EmailAddress]
        [Display(Name = "E-mail")]
        public string Email { get; set; }
    }

    public class RedefinirSenhaViewModel
    {
        [Required]
        public string Token { get; set; }

        [Required]
        public string Email { get; set; }

        [Required(ErrorMessage = "Informe a nova senha.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "A senha deve ter ao menos 8 caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Nova senha")]
        public string NovaSenha { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Confirme a nova senha")]
        [Compare("NovaSenha", ErrorMessage = "As senhas nao conferem.")]
        public string ConfirmacaoDeSenha { get; set; }
    }

    public class AlterarSenhaViewModel
    {
        [Required(ErrorMessage = "Informe a senha atual.")]
        [DataType(DataType.Password)]
        [Display(Name = "Senha atual")]
        public string SenhaAtual { get; set; }

        [Required(ErrorMessage = "Informe a nova senha.")]
        [StringLength(100, MinimumLength = 8)]
        [DataType(DataType.Password)]
        [Display(Name = "Nova senha")]
        public string NovaSenha { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Confirme a nova senha")]
        [Compare("NovaSenha", ErrorMessage = "As senhas nao conferem.")]
        public string ConfirmacaoDeSenha { get; set; }
    }

    public class PerfilViewModel
    {
        [Display(Name = "E-mail")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Informe seu nome.")]
        [StringLength(150, MinimumLength = 3)]
        [Display(Name = "Nome completo")]
        public string NomeCompleto { get; set; }

        [Display(Name = "Autenticacao em dois fatores (codigo por e-mail)")]
        public bool AutenticacaoEmDoisFatores { get; set; }

        public string UrlDoAvatar { get; set; }

        [Display(Name = "Foto de perfil")]
        public System.Web.HttpPostedFileBase Avatar { get; set; }

        public bool EmailConfirmado { get; set; }
    }
}
