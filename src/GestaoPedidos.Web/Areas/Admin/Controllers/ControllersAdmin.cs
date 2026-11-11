using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Auditoria;
using GestaoPedidos.Application.Relatorios;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Identidade;
using GestaoPedidos.Web.Infraestrutura;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.AspNet.Identity.Owin;

namespace GestaoPedidos.Web.Areas.Admin.Controllers
{
    /// <summary>
    /// ============================================================================
    /// BASE DE TODOS OS CONTROLLERS ADMINISTRATIVOS
    ///
    /// AQUI ESTA A DIFERENCA ENTRE AUTENTICACAO E AUTORIZACAO.
    /// ============================================================================
    ///
    ///   [Authorize]                          -> "esta logado?"        (AUTENTICACAO)
    ///   [Authorize(Roles = "Administrador")] -> "logado E e admin?"   (AUTORIZACAO)
    ///
    /// Um Vendedor autenticado tem um cookie perfeitamente valido e acessa
    /// clientes, produtos e pedidos normalmente. Ao tentar /Admin/Usuarios, ele
    /// recebe 403 - o sistema SABE quem ele e, e justamente por isso nega.
    ///
    /// === POR QUE UMA CLASSE BASE, EM VEZ DO ATRIBUTO EM CADA CONTROLLER? ===
    /// Porque repetir o atributo depende de alguem LEMBRAR. Um controller
    /// administrativo novo criado sem o atributo fica publico para qualquer
    /// usuario logado - e nada quebra, nada avisa, ninguem percebe.
    ///
    /// Herdando da base, o comportamento seguro e o PADRAO: a unica forma de um
    /// controller administrativo ficar desprotegido e alguem mudar esta classe
    /// de proposito, o que aparece na revisao de codigo.
    ///
    /// Regra geral de seguranca: prefira sempre o padrao seguro por construcao
    /// ao padrao seguro por disciplina.
    /// </summary>
    [Authorize(Roles = "Administrador")]
    public abstract class ControllerAdministrativoBase : Controller
    {
    }

    /// <summary>Painel administrativo com os numeros do negocio.</summary>
    public class DashboardController : ControllerAdministrativoBase
    {
        private readonly IConsultaDeRelatorios _relatorios;

        public DashboardController(IConsultaDeRelatorios relatorios)
        {
            _relatorios = relatorios;
        }

        public ActionResult Index()
        {
            var fim = DateTime.UtcNow;
            var inicio = fim.AddDays(-30);

            ViewBag.VendasPorDia = _relatorios.ObterVendasPorDia(inicio, fim);
            ViewBag.MaisVendidos = _relatorios.ObterProdutosMaisVendidos(inicio, fim, 5);

            return View(_relatorios.ObterResumoDoDashboard());
        }
    }

    /// <summary>
    /// Consulta da trilha de AUDITORIA.
    ///
    /// Repare que so existe LEITURA aqui: nao ha action para editar nem excluir
    /// registros de auditoria - e isso e proposital. Uma trilha que pode ser
    /// alterada nao serve como trilha. Se o proprio administrador pudesse apagar
    /// o registro do que fez, a auditoria nao provaria nada.
    /// </summary>
    public class AuditoriaController : ControllerAdministrativoBase
    {
        private readonly IAuditoriaServico _auditoria;

        public AuditoriaController(IAuditoriaServico auditoria)
        {
            _auditoria = auditoria;
        }

        public ActionResult Index(string termoDeBusca, string entidade,
                                  DateTime? dataInicial, DateTime? dataFinal, int pagina = 1)
        {
            var filtro = new FiltroDeAuditoria
            {
                TermoDeBusca = termoDeBusca,
                Entidade = entidade,
                DataInicial = dataInicial,
                DataFinal = dataFinal,
                Pagina = pagina
            };

            return View(AuditoriaListaViewModel.De(_auditoria.Listar(filtro), filtro));
        }
    }

    /// <summary>
    /// ViewModel da listagem de auditoria: resultados + estado dos filtros.
    /// Mesmo padrao de ClienteListaViewModel (ValoresDeRota alimenta os links
    /// de paginacao). Esta tela ja leu o filtro por ViewBag e montou o
    /// dicionario de rota a mao na View - era a excecao convivendo com a regra.
    /// </summary>
    public class AuditoriaListaViewModel
    {
        /// <summary>
        /// Entidades que a tela oferece no combo. A lista mora aqui, e nao no
        /// cabecalho do foreach da View: um inicializador de array dentro dos
        /// parenteses de um foreach do Razor confunde o analisador, e o erro
        /// aponta para uma linha muito depois da causa.
        /// </summary>
        public static readonly string[] EntidadesAuditaveis =
            { "Cliente", "Produto", "Categoria", "Pedido", "Usuario" };

        public IReadOnlyList<RegistroDeAuditoriaDto> Registros { get; set; }

        public string TermoDeBusca { get; set; }
        public string Entidade { get; set; }
        public DateTime? DataInicial { get; set; }
        public DateTime? DataFinal { get; set; }

        public int PaginaAtual { get; set; }
        public int TotalDePaginas { get; set; }
        public int TotalDeItens { get; set; }

        public static AuditoriaListaViewModel De(ResultadoPaginado<RegistroDeAuditoriaDto> resultado,
                                                 FiltroDeAuditoria filtro)
        {
            return new AuditoriaListaViewModel
            {
                Registros = resultado.Itens,
                TermoDeBusca = filtro.TermoDeBusca,
                Entidade = filtro.Entidade,
                DataInicial = filtro.DataInicial,
                DataFinal = filtro.DataFinal,
                PaginaAtual = resultado.PaginaAtual,
                TotalDePaginas = resultado.TotalDePaginas,
                TotalDeItens = resultado.TotalDeItens
            };
        }

        /// <summary>
        /// Os filtros atuais como dicionario de rota. Datas vao no formato ISO
        /// (yyyy-MM-dd), o mesmo que o input type="date" envia - assim o model
        /// binding le de volta sem depender da cultura do servidor.
        /// </summary>
        public Dictionary<string, object> ValoresDeRota()
        {
            var valores = new Dictionary<string, object>();

            if (!string.IsNullOrWhiteSpace(TermoDeBusca)) valores["termoDeBusca"] = TermoDeBusca;
            if (!string.IsNullOrWhiteSpace(Entidade)) valores["entidade"] = Entidade;
            if (DataInicial.HasValue) valores["dataInicial"] = DataInicial.Value.ToString("yyyy-MM-dd");
            if (DataFinal.HasValue) valores["dataFinal"] = DataFinal.Value.ToString("yyyy-MM-dd");

            return valores;
        }
    }

    /// <summary>
    /// Gestao de usuarios e permissoes.
    ///
    /// Este e o controller mais sensivel do sistema: quem tem acesso aqui pode
    /// se dar qualquer permissao. Por isso toda acao e AUDITADA.
    /// </summary>
    public class UsuariosController : ControllerAdministrativoBase
    {
        private readonly BancoDeDados _contexto;
        private readonly IAuditoriaServico _auditoria;
        private readonly ILogAplicacao _log;

        /// <summary>
        /// Este controller recebe o BancoDeDados diretamente, e e a UNICA excecao
        /// do sistema. Por que aceitamos aqui?
        ///
        /// Porque "usuario" nao e uma entidade do nosso dominio - e do ASP.NET
        /// Identity (veja Infrastructure/Identidade/Usuario.cs). Criar
        /// IUsuarioRepositorio + UsuarioAppServico + UsuarioDto para envolver o
        /// UserManager seria uma camada inteira sem regra de negocio nenhuma
        /// dentro: apenas repasse.
        ///
        /// A excecao esta documentada e limitada a UM controller. Isso e diferente
        /// de "o padrao e usar DbContext no Controller" - se voce copiar este
        /// modelo para Clientes ou Pedidos, esta cometendo o erro que a
        /// arquitetura inteira existe para evitar.
        /// </summary>
        public UsuariosController(BancoDeDados contexto,
                                  IAuditoriaServico auditoria,
                                  ILogAplicacao log)
        {
            _contexto = contexto;
            _auditoria = auditoria;
            _log = log;
        }

        /// ====================================================================
        /// POR QUE ESTE CONTROLLER USA RegistrarEGravar, E OS OUTROS NAO
        /// ====================================================================
        ///
        /// IAuditoriaServico.Registrar apenas ADICIONA o registro ao contexto;
        /// quem grava e a Unidade de Trabalho. Nos casos de uso do dominio isso
        /// e natural: o proprio caso de uso ja chama Salvar() no fim para
        /// persistir a mudanca de negocio, e a auditoria vai junto, na MESMA
        /// transacao. E essa transacao compartilhada que impede existir "cliente
        /// inativado sem registro de quem inativou".
        ///
        /// >>> AQUI NAO HA CASO DE USO. <<<
        ///
        /// Quem grava a permissao e o UserManager do Identity, por um caminho
        /// proprio. Nao existe um Salvar() no fim deste metodo para a auditoria
        /// pegar carona - e foi exatamente assim que este controller passou um
        /// tempo com a trilha VAZIA: Registrar era chamado, ninguem gravava, e
        /// a tela continuava dizendo "Permissoes atualizadas".
        ///
        /// RegistrarEGravar existe para este caso. A alternativa - um metodo
        /// privado GravarAuditoria() chamado a mao em cada action - resolveria
        /// as actions de hoje e deixaria a mesma armadilha armada para a
        /// proxima que alguem criasse aqui.
        ///
        /// === LIMITACAO QUE VOCE PRECISA CONHECER ===
        ///
        /// Esta requisicao tem DOIS DbContext: o do Autofac (injetado acima,
        /// usado pela auditoria) e o do OWIN (criado em Startup.Auth.cs por
        /// CreatePerOwinContext e usado pelo UserManager).
        ///
        /// Ou seja: a mudanca de permissao e o registro de auditoria sao
        /// gravados em transacoes DIFERENTES. Se a segunda falhar, a primeira
        /// permanece. Isso NAO vale para as entidades do dominio (Cliente,
        /// Pedido...), onde tudo passa por um unico contexto e um unico
        /// SaveChanges.
        ///
        /// E o preco de "usuario" ser entidade do ASP.NET Identity, e nao do
        /// nosso dominio. Unificar exigiria fazer o OWIN resolver o contexto do
        /// Autofac - mudanca maior do que o problema justifica neste projeto.
        /// O que NAO se pode e fingir que a garantia existe: por isso esta
        /// escrito aqui.
        /// ====================================================================

        private GerenciadorDeUsuarios Usuarios
        {
            get { return HttpContext.GetOwinContext().GetUserManager<GerenciadorDeUsuarios>(); }
        }

        public ActionResult Index(string termoDeBusca)
        {
            var consulta = _contexto.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(termoDeBusca))
            {
                var termo = termoDeBusca.Trim();
                consulta = consulta.Where(u => u.Email.Contains(termo) || u.NomeCompleto.Contains(termo));
            }

            // Esta tela nao pagina: limita a exibicao e avisa quando o limite
            // corta a lista (veja UsuariosListaViewModel.LimiteAtingido). Com
            // mais usuarios do que isso, o caminho certo e paginar como as
            // outras listagens - e a tela diz isso em vez de esconder gente.
            var usuariosDoBanco = consulta
                .OrderBy(u => u.Email)
                .Take(UsuariosListaViewModel.LimiteDeExibicao)
                .ToList();

            // ================================================================
            // N+1 TAMBEM ACONTECE FORA DO "SEU" CODIGO
            // ================================================================
            //
            // A versao anterior desta tela montava as roles assim:
            //
            //     Roles = string.Join(", ", Usuarios.GetRoles(u.Id))
            //
            // dentro do Select sobre os 200 usuarios. Cada GetRoles e uma ida ao
            // banco: 1 consulta para a lista + 200 para as permissoes.
            //
            // O detalhe que torna esse caso instrutivo: nao havia LINQ suspeito,
            // nao havia lazy loading, nao havia nada com cara de consulta. Havia
            // uma chamada a um metodo do UserManager - que por dentro vai ao
            // banco. N+1 nao e um problema "do Entity Framework": e o padrao de
            // consultar dentro de um laco, com qualquer ferramenta.
            //
            // A correcao e a de sempre: UMA consulta para todos os ids, e um
            // dicionario em memoria.
            var ids = usuariosDoBanco.Select(u => u.Id).ToList();
            var rolesPorUsuario = ObterRolesPorUsuario(ids);

            // Projecao para um ViewModel: a tela so precisa destes campos.
            // Nunca envie o objeto Usuario inteiro para a View - ele carrega
            // PasswordHash e SecurityStamp, que nao tem por que chegar ao HTML.
            var usuarios = usuariosDoBanco
                .Select(u => new UsuarioAdminViewModel
                {
                    Id = u.Id,
                    Email = u.Email,
                    NomeCompleto = u.NomeCompleto,
                    EmailConfirmado = u.EmailConfirmed,
                    DoisFatoresAtivo = u.TwoFactorEnabled,
                    Bloqueado = u.LockoutEndDateUtc.HasValue && u.LockoutEndDateUtc > DateTimeOffset.UtcNow,
                    UltimoAcessoUtc = u.UltimoAcessoUtc,
                    Roles = rolesPorUsuario.ContainsKey(u.Id)
                        ? string.Join(", ", rolesPorUsuario[u.Id])
                        : string.Empty
                })
                .ToList();

            return View(new UsuariosListaViewModel
            {
                Usuarios = usuarios,
                TermoDeBusca = termoDeBusca,
                RolesDisponiveis = _contexto.Roles.OrderBy(r => r.Name).Select(r => r.Name).ToList()
            });
        }

        /// <summary>
        /// Roles de varios usuarios em UMA consulta.
        ///
        /// As tabelas do Identity sao tabelas comuns - AspNetUserRoles e
        /// AspNetRoles - e nada impede consulta-las diretamente quando o
        /// UserManager so oferece a versao "um de cada vez".
        ///
        /// Aqui o join e feito em memoria (duas consultas pequenas e um
        /// dicionario) em vez de um join no banco. E de proposito: a tabela de
        /// roles tem poucas linhas, e a alternativa - um join sobre a colecao de
        /// navegacao u.Roles - obrigaria a carregar o Usuario inteiro, com
        /// PasswordHash e tudo, so para descobrir nomes de permissao.
        /// </summary>
        private Dictionary<string, List<string>> ObterRolesPorUsuario(List<string> idsDeUsuarios)
        {
            var vazio = new Dictionary<string, List<string>>();

            // WHERE Id IN () e SQL invalido, alem de uma ida inutil ao banco.
            if (!idsDeUsuarios.Any()) return vazio;

            var nomesDeRole = _contexto.Roles.ToDictionary(r => r.Id, r => r.Name);

            var vinculos = _contexto.Users
                .Where(u => idsDeUsuarios.Contains(u.Id))
                .SelectMany(u => u.Roles.Select(r => new { u.Id, r.RoleId }))
                .ToList();

            foreach (var vinculo in vinculos)
            {
                if (!nomesDeRole.ContainsKey(vinculo.RoleId)) continue;

                if (!vazio.ContainsKey(vinculo.Id)) vazio[vinculo.Id] = new List<string>();

                vazio[vinculo.Id].Add(nomesDeRole[vinculo.RoleId]);
            }

            return vazio;
        }

        [HttpPost]
        public async Task<ActionResult> AlterarPermissao(string usuarioId, string role, bool conceder)
        {
            var usuario = await Usuarios.FindByIdAsync(usuarioId);

            if (usuario == null) return HttpNotFound();

            // ================================================================
            // PROTECAO CONTRA "TRANCAR A PORTA COM A CHAVE DENTRO"
            //
            // Sem esta verificacao, o ultimo administrador poderia remover a
            // propria permissao e NINGUEM mais conseguiria administrar o
            // sistema - a recuperacao exigiria mexer direto no banco.
            //
            // Este tipo de regra ("nao permita chegar a zero administradores")
            // e facil de esquecer e caro de descobrir.
            // ================================================================
            if (!conceder && role == "Administrador")
            {
                var administradores = await Usuarios.GetUsersInRoleCount("Administrador", _contexto);

                if (administradores <= 1)
                {
                    TempData["MensagemDeErro"] =
                        "Nao e possivel remover o ultimo administrador do sistema.";

                    return RedirectToAction("Index");
                }
            }

            if (conceder)
                await Usuarios.AddToRoleAsync(usuarioId, role);
            else
                await Usuarios.RemoveFromRoleAsync(usuarioId, role);

            // Alteracao de permissao SEMPRE vira auditoria. E das primeiras coisas
            // que se investiga quando algo suspeito acontece.
            _auditoria.RegistrarEGravar(AcaoAuditada.AlteracaoDePermissao, "Usuario", usuarioId,
                string.Format("Permissao '{0}' {1} para o usuario {2}.",
                    role, conceder ? "concedida" : "removida", usuario.Email));

            _log.Seguranca("Permissao alterada. UsuarioId={UsuarioId} Role={Role} Concedida={Concedida}",
                usuarioId, role, conceder);

            TempData["MensagemDeSucesso"] = "Permissoes atualizadas.";

            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<ActionResult> Desbloquear(string usuarioId)
        {
            var usuario = await Usuarios.FindByIdAsync(usuarioId);

            if (usuario == null) return HttpNotFound();

            // Zera o contador de falhas E remove o bloqueio. Fazer so um dos dois
            // e um erro comum: o usuario entra e e bloqueado de novo no proximo
            // erro de digitacao, porque o contador continuava em 5.
            await Usuarios.ResetAccessFailedCountAsync(usuarioId);

            var resultado = await Usuarios.SetLockoutEndDateAsync(usuarioId, DateTimeOffset.UtcNow.AddDays(-1));

            // ================================================================
            // CONFERIR O IdentityResult NAO E FORMALIDADE
            // ================================================================
            //
            // SetLockoutEndDateAsync NAO lanca excecao quando falha: ele devolve
            // um IdentityResult com Succeeded = false. O caso real que nos
            // mordeu: se o usuario tiver LockoutEnabled = false, o Identity
            // recusa a operacao com "Lockout is not enabled for this user".
            //
            // Ignorando o retorno, a tela dizia "Usuario desbloqueado" e nada
            // acontecia - o administrador acreditava ter resolvido, e o problema
            // continuava. Erro silencioso e sempre mais caro que erro visivel.
            if (!resultado.Succeeded)
            {
                _log.Erro(null, "Falha ao desbloquear usuario. UsuarioId={UsuarioId} Erros={Erros}",
                    usuarioId, string.Join(" | ", resultado.Errors));

                TempData["MensagemDeErro"] =
                    "Nao foi possivel desbloquear este usuario: " + string.Join(" ", resultado.Errors);

                return RedirectToAction("Index");
            }

            _auditoria.RegistrarEGravar(AcaoAuditada.Alteracao, "Usuario", usuarioId,
                string.Format("Usuario {0} desbloqueado.", usuario.Email));

            TempData["MensagemDeSucesso"] = "Usuario desbloqueado.";

            return RedirectToAction("Index");
        }
    }

    /// <summary>
    /// ViewModel da tela de usuarios: a lista, o termo de busca e as roles que
    /// a tela oferece como botoes. Antes o termo e as roles viajavam por
    /// ViewBag, e a View recebia uma List pura como model - era a ultima tela
    /// do sistema fora da regra "Model por padrao" da secao 04 de docs/docs.md.
    ///
    /// Nao tem ValoresDeRota porque nao pagina (veja LimiteDeExibicao).
    /// </summary>
    public class UsuariosListaViewModel
    {
        /// <summary>
        /// Quantos usuarios a tela mostra no maximo. Acima disso ela AVISA que
        /// cortou, em vez de esconder gente em silencio - o mesmo defeito do
        /// combo de clientes com 100 itens contado na secao 13 de docs/docs.md.
        /// </summary>
        public const int LimiteDeExibicao = 200;

        public IReadOnlyList<UsuarioAdminViewModel> Usuarios { get; set; }
        public string TermoDeBusca { get; set; }
        public IReadOnlyList<string> RolesDisponiveis { get; set; }

        public bool LimiteAtingido { get { return Usuarios != null && Usuarios.Count >= LimiteDeExibicao; } }
    }

    public class UsuarioAdminViewModel
    {
        public string Id { get; set; }
        public string Email { get; set; }
        public string NomeCompleto { get; set; }
        public bool EmailConfirmado { get; set; }
        public bool DoisFatoresAtivo { get; set; }
        public bool Bloqueado { get; set; }
        public DateTime? UltimoAcessoUtc { get; set; }
        public string Roles { get; set; }
    }

    internal static class ExtensoesDeUsuario
    {
        /// <summary>
        /// Conta quantos usuarios estao em uma role, direto no banco.
        ///
        /// Poderiamos usar UserManager.Users e filtrar em memoria, mas isso
        /// traria TODOS os usuarios para o servidor de aplicacao so para contar.
        /// Esta consulta devolve um numero.
        /// </summary>
        public static Task<int> GetUsersInRoleCount(this UserManager<Usuario> gerenciador,
                                                    string role, BancoDeDados contexto)
        {
            var roleId = contexto.Roles
                .Where(r => r.Name == role)
                .Select(r => r.Id)
                .FirstOrDefault();

            if (roleId == null) return Task.FromResult(0);

            var total = contexto.Users.Count(u => u.Roles.Any(r => r.RoleId == roleId));

            return Task.FromResult(total);
        }
    }
}
