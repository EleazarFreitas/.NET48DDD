using System.Linq;
using System.Security.Claims;
using System.Web;
using GestaoPedidos.Application.Abstracoes;

namespace GestaoPedidos.Web.Infraestrutura
{
    /// <summary>
    /// Implementacao web de IUsuarioAtual: le quem esta logado a partir do
    /// HttpContext da requisicao.
    ///
    /// Esta classe e a FRONTEIRA entre o ASP.NET e a camada Application. Ela e o
    /// unico lugar do sistema (fora dos Controllers) que toca em HttpContext.
    /// Graças a ela, os casos de uso podem perguntar "quem e o usuario?" sem
    /// depender de web - e continuam testaveis.
    ///
    /// Repare que o HttpContextBase e recebido pelo CONSTRUTOR, e nao lido de
    /// HttpContext.Current dentro dos metodos. A diferenca importa: com
    /// HttpContext.Current, escrever um teste para esta classe seria praticamente
    /// impossivel; recebendo por parametro, basta passar um dublê.
    /// </summary>
    public class UsuarioAtualDaRequisicao : IUsuarioAtual
    {
        private readonly HttpContextBase _contexto;

        public UsuarioAtualDaRequisicao(HttpContextBase contexto)
        {
            _contexto = contexto;
        }

        public bool EstaAutenticado
        {
            get
            {
                return _contexto != null
                    && _contexto.User != null
                    && _contexto.User.Identity != null
                    && _contexto.User.Identity.IsAuthenticated;
            }
        }

        /// <summary>
        /// O Id vem da claim NameIdentifier, gravada no cookie no momento do login.
        /// Nao vamos ao banco para descobrir isso - seria uma consulta a mais em
        /// TODA requisicao, so para saber algo que ja esta no cookie assinado.
        /// </summary>
        public string Id
        {
            get { return EstaAutenticado ? LerClaim(ClaimTypes.NameIdentifier) : null; }
        }

        public string Email
        {
            get
            {
                if (!EstaAutenticado) return null;

                // Name e o UserName do Identity, que neste sistema E o e-mail.
                return LerClaim(ClaimTypes.Name) ?? _contexto.User.Identity.Name;
            }
        }

        /// <summary>
        /// IP de origem, gravado na trilha de auditoria.
        ///
        /// ATENCAO EM PRODUCAO: se a aplicacao estiver atras de um proxy reverso
        /// ou balanceador (nginx, Cloudflare, Azure Front Door), UserHostAddress
        /// mostra o IP do PROXY, nao o do usuario - e toda a auditoria ficaria com
        /// o mesmo IP. Nesse cenario, le-se o cabecalho X-Forwarded-For.
        ///
        /// Nao lemos X-Forwarded-For aqui de proposito: esse cabecalho e enviado
        /// pelo CLIENTE e pode ser forjado. So e confiavel quando um proxy que
        /// VOCE controla o reescreve. Confiar nele sem proxy proprio significa
        /// deixar qualquer um escolher o IP que aparece na sua auditoria.
        /// </summary>
        public string EnderecoIp
        {
            get
            {
                if (_contexto == null || _contexto.Request == null) return null;

                return _contexto.Request.UserHostAddress;
            }
        }

        private string LerClaim(string tipo)
        {
            var principal = _contexto.User as ClaimsPrincipal;
            if (principal == null) return null;

            var claim = principal.Claims.FirstOrDefault(c => c.Type == tipo);

            return claim == null ? null : claim.Value;
        }
    }
}
