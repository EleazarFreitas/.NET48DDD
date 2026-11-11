using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Web.Infraestrutura;
using GestaoPedidos.Web.Models;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.Owin;

namespace GestaoPedidos.Web.Controllers
{
    /// <summary>
    /// Perfil do proprio usuario: dados, avatar, senha e 2FA.
    ///
    /// === A REGRA DE SEGURANCA DESTE CONTROLLER ===
    /// Toda action opera SEMPRE sobre User.Identity.GetUserId() - o usuario da
    /// sessao atual. NENHUMA action recebe um "usuarioId" por parametro.
    ///
    /// Isso elimina por construcao uma falha classica (IDOR, referencia direta
    /// insegura a objeto): se existisse /Perfil/Editar?usuarioId=7, alguem
    /// trocaria o numero e editaria o perfil de outra pessoa. Como o Id vem do
    /// cookie assinado, nao ha o que adulterar.
    ///
    /// Administracao de OUTROS usuarios fica em /Admin/Usuarios, protegida por
    /// role - que e um problema diferente e mora em outro lugar.
    /// </summary>
    [Authorize]
    public class PerfilController : Controller
    {
        public const string PastaDeAvatares = "avatares";

        private readonly IArmazenamentoDeArquivos _arquivos;
        private readonly ILogAplicacao _log;

        public PerfilController(IArmazenamentoDeArquivos arquivos, ILogAplicacao log)
        {
            _arquivos = arquivos;
            _log = log;
        }

        private GerenciadorDeUsuarios Usuarios
        {
            get { return HttpContext.GetOwinContext().GetUserManager<GerenciadorDeUsuarios>(); }
        }

        public async Task<ActionResult> Index()
        {
            var usuario = await Usuarios.FindByIdAsync(User.Identity.GetUserId());

            if (usuario == null) return HttpNotFound();

            return View(new PerfilViewModel
            {
                Email = usuario.Email,
                NomeCompleto = usuario.NomeCompleto,
                AutenticacaoEmDoisFatores = usuario.TwoFactorEnabled,
                EmailConfirmado = usuario.EmailConfirmed,
                UrlDoAvatar = string.IsNullOrEmpty(usuario.NomeDoArquivoDeAvatar)
                    ? null
                    : _arquivos.ObterUrlPublica(usuario.NomeDoArquivoDeAvatar, PastaDeAvatares)
            });
        }

        [HttpPost]
        public async Task<ActionResult> Index(PerfilViewModel modelo)
        {
            var usuario = await Usuarios.FindByIdAsync(User.Identity.GetUserId());

            if (usuario == null) return HttpNotFound();

            if (!ModelState.IsValid)
            {
                modelo.Email = usuario.Email;
                return View(modelo);
            }

            usuario.NomeCompleto = modelo.NomeCompleto;

            // === LIGAR/DESLIGAR O 2FA ===
            // Basta alternar esta propriedade. No proximo login, o SignInManager
            // devolve RequiresVerification e o fluxo do codigo por e-mail entra
            // automaticamente - nao ha nenhum "if 2FA" espalhado pelo sistema.
            if (usuario.TwoFactorEnabled != modelo.AutenticacaoEmDoisFatores)
            {
                usuario.TwoFactorEnabled = modelo.AutenticacaoEmDoisFatores;

                _log.Seguranca("2FA {Estado}. UsuarioId={UsuarioId}",
                    modelo.AutenticacaoEmDoisFatores ? "ativado" : "desativado", usuario.Id);
            }

            if (modelo.Avatar != null && modelo.Avatar.ContentLength > 0)
            {
                var avatarAnterior = usuario.NomeDoArquivoDeAvatar;

                // As validacoes de upload seguro (extensao, magic bytes, tamanho,
                // nome gerado) estao em ArmazenamentoLocalDeArquivos.
                usuario.NomeDoArquivoDeAvatar = _arquivos.Salvar(new ArquivoParaUpload
                {
                    NomeOriginal = modelo.Avatar.FileName,
                    TipoDeConteudo = modelo.Avatar.ContentType,
                    TamanhoEmBytes = modelo.Avatar.ContentLength,
                    Conteudo = modelo.Avatar.InputStream
                }, PastaDeAvatares);

                if (!string.IsNullOrEmpty(avatarAnterior))
                    _arquivos.Remover(avatarAnterior, PastaDeAvatares);
            }

            await Usuarios.UpdateAsync(usuario);

            TempData["MensagemDeSucesso"] = "Perfil atualizado.";

            return RedirectToAction("Index");
        }

        public ActionResult AlterarSenha()
        {
            return View(new AlterarSenhaViewModel());
        }

        [HttpPost]
        public async Task<ActionResult> AlterarSenha(AlterarSenhaViewModel modelo)
        {
            if (!ModelState.IsValid) return View(modelo);

            // ChangePasswordAsync EXIGE a senha atual - e isso e essencial.
            //
            // Sem essa exigencia, alguem que encontrasse um computador com a
            // sessao aberta trocaria a senha e tomaria a conta definitivamente.
            // Pedir a senha atual prova que quem esta ali e o dono, e nao apenas
            // alguem que pegou a maquina destravada.
            var resultado = await Usuarios.ChangePasswordAsync(
                User.Identity.GetUserId(), modelo.SenhaAtual, modelo.NovaSenha);

            if (!resultado.Succeeded)
            {
                foreach (var erro in resultado.Errors)
                    ModelState.AddModelError("", erro);

                _log.Seguranca("Falha ao alterar senha. UsuarioId={UsuarioId}", User.Identity.GetUserId());

                return View(modelo);
            }

            _log.Seguranca("Senha alterada. UsuarioId={UsuarioId}", User.Identity.GetUserId());

            // A troca de senha muda o SecurityStamp, e e isso que derruba as
            // outras sessoes. Mas o efeito NAO e instantaneo: a verificacao
            // acontece no OnValidateIdentity, configurado com
            // validateInterval de 30 minutos em App_Start/Startup.Auth.cs.
            // Por isso a mensagem fala no futuro - prometer "ja foram
            // encerradas" seria mentir para o usuario em um assunto de seguranca.
            TempData["MensagemDeSucesso"] =
                "Senha alterada com sucesso. Suas sessoes em outros dispositivos serao " +
                "encerradas em ate 30 minutos.";

            return RedirectToAction("Index");
        }
    }
}
