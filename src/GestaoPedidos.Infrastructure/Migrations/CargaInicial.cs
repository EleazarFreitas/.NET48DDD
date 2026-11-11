using System;
using System.Linq;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Produtos;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Identidade;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;

namespace GestaoPedidos.Infrastructure.Migrations
{
    /// <summary>
    /// Cria os dados minimos para a aplicacao ser utilizavel logo apos a instalacao:
    /// as roles, o usuario administrador e alguns registros de exemplo.
    ///
    /// === IDEMPOTENCIA: A REGRA NUMERO 1 DE UM SEED ===
    /// Este metodo roda a cada Update-Database. Se ele fizesse "Add" direto,
    /// cada execucao criaria mais um administrador e mais dez produtos.
    /// Por isso TUDO aqui verifica antes de inserir.
    ///
    /// === SOBRE A SENHA DO ADMINISTRADOR ===
    /// A senha inicial e fixa e esta no codigo. Isso e ACEITAVEL apenas porque:
    ///   a) e um projeto de estudo;
    ///   b) esta documentada no README como "troque no primeiro acesso".
    ///
    /// Em um sistema real voce NUNCA faria isso. As alternativas corretas:
    ///   - gerar uma senha aleatoria e exibi-la uma unica vez no console do setup;
    ///   - criar o usuario sem senha e obrigar a definir por link de e-mail;
    ///   - ler de variavel de ambiente no momento da instalacao.
    /// Senha fixa em codigo publicado e como deixar a chave debaixo do tapete:
    /// todo mundo que le o repositorio sabe onde ela esta.
    /// </summary>
    public static class CargaInicial
    {
        public const string EmailDoAdministrador = "admin@gestaopedidos.local";
        public const string SenhaInicialDoAdministrador = "Admin@123456";

        public const string RoleAdministrador = "Administrador";
        public const string RoleVendedor = "Vendedor";

        public static void Executar(BancoDeDados contexto)
        {
            CriarRoles(contexto);
            CriarAdministrador(contexto);
            CriarCategoriasEProdutos(contexto);
            CriarClientesDeExemplo(contexto);

            contexto.SaveChanges();
        }

        /// <summary>
        /// === ROLES (PAPEIS) ===
        /// Uma role e um grupo de permissoes. Aqui temos dois papeis:
        ///
        ///   Administrador : acesso total, incluindo a area /Admin.
        ///   Vendedor      : opera clientes, produtos e pedidos, mas NAO administra
        ///                   usuarios, nao ve auditoria e nao muda configuracoes.
        ///
        /// Por que so dois? Porque so existem dois perfis reais neste sistema.
        /// Criar "Gerente", "Supervisor" e "Auditor" sem que ninguem os use seria
        /// complexidade decorativa. Papel se cria quando alguem precisa dele.
        /// </summary>
        private static void CriarRoles(BancoDeDados contexto)
        {
            var armazenamento = new RoleStore<IdentityRole>(contexto);
            var gerenciador = new RoleManager<IdentityRole>(armazenamento);

            foreach (var nome in new[] { RoleAdministrador, RoleVendedor })
            {
                if (!gerenciador.RoleExists(nome))
                    gerenciador.Create(new IdentityRole(nome));
            }
        }

        private static void CriarAdministrador(BancoDeDados contexto)
        {
            var armazenamento = new UserStore<Usuario>(contexto);
            var gerenciador = new UserManager<Usuario>(armazenamento);

            // O UserManager aplica a politica de senha padrao do Identity. Aqui
            // reforcamos o minimo para que a senha inicial nao seja recusada e
            // para deixar a politica visivel a quem le o seed.
            gerenciador.PasswordValidator = new PasswordValidator
            {
                RequiredLength = 8,
                RequireNonLetterOrDigit = true,
                RequireDigit = true,
                RequireLowercase = true,
                RequireUppercase = true
            };

            // ================================================================
            // BLOQUEIO POR TENTATIVAS PRECISA ESTAR HABILITADO **NO USUARIO**
            // ================================================================
            //
            // Este UserManager e criado aqui, na mao, e NAO e o
            // GerenciadorDeUsuarios da aplicacao (que nao existe nesta camada).
            // Por isso ele nao herda as politicas de
            // Web/Infraestrutura/GerenciadoresDeIdentidade.cs - inclusive
            // UserLockoutEnabledByDefault.
            //
            // >>> O EFEITO DE ESQUECER ESTA LINHA E SILENCIOSO E GRAVE. <<<
            //
            // A coluna AspNetUsers.LockoutEnabled fica 0 para o administrador.
            // Com ela em 0, IsLockedOutAsync SEMPRE devolve false: a conta mais
            // visada do sistema aceita tentativas de senha ILIMITADAS, tanto na
            // tela quanto na API. A tela de /Admin/Usuarios continua mostrando
            // "nao bloqueado", o log nao acusa nada, e a protecao documentada
            // ("5 tentativas, 15 minutos") simplesmente nao se aplica a ele.
            //
            // Repare que usuarios criados pelo cadastro publico NAO tem esse
            // problema: eles passam pelo GerenciadorDeUsuarios, que liga a
            // opcao. O furo era exclusivo do usuario do seed - ou seja, so
            // aparecia em quem instalasse o sistema e usasse a conta padrao.
            gerenciador.UserLockoutEnabledByDefault = true;

            var administradorExistente = gerenciador.FindByName(EmailDoAdministrador);

            if (administradorExistente != null)
            {
                // === AUTOCORRECAO PARA BANCOS JA INSTALADOS ===
                //
                // O seed roda a cada Update-Database. Bancos criados antes da
                // correcao acima ficaram com LockoutEnabled = 0, e recriar o
                // banco so por isso seria perda de dados desnecessaria.
                if (!administradorExistente.LockoutEnabled)
                {
                    administradorExistente.LockoutEnabled = true;

                    // Limpamos tambem qualquer data de bloqueio herdada. Ela foi
                    // gravada enquanto o recurso estava desligado (ou seja, nunca
                    // teve efeito); mantendo-a, ligar o LockoutEnabled agora
                    // trancaria o administrador para fora sem motivo.
                    administradorExistente.LockoutEndDateUtc = null;
                    administradorExistente.AccessFailedCount = 0;

                    gerenciador.Update(administradorExistente);
                }

                return;
            }

            var administrador = new Usuario
            {
                UserName = EmailDoAdministrador,
                Email = EmailDoAdministrador,
                // E-mail ja confirmado.
                //
                // ATENCAO - O LOGIN DAS TELAS NAO EXIGE CONFIRMACAO DE E-MAIL.
                // ContaController.Login chama PasswordSignInAsync, que nao olha
                // EmailConfirmed. A confirmacao e exigida em apenas tres pontos:
                //   - POST /api/token (Controllers/Api/TokenController.cs);
                //   - ContaController.EsqueciSenha;
                //   - ProvedorDeSegundoFator, ou seja: sem e-mail confirmado o
                //     2FA fica marcado no banco mas NAO e aplicado.
                //
                // Marcamos true aqui para que o administrador ja possa usar a API
                // e ligar o 2FA logo apos a instalacao, sem depender de um
                // servidor de e-mail configurado.
                EmailConfirmed = true,
                NomeCompleto = "Administrador do Sistema",
                DataDeCadastroUtc = DateTime.UtcNow,

                // 2FA DESLIGADO no usuario inicial, de proposito: se viesse ligado,
                // o primeiro login exigiria um codigo por e-mail, e quem acabou de
                // instalar ainda nao configurou e-mail nenhum. O usuario liga o 2FA
                // depois, no proprio perfil.
                TwoFactorEnabled = false
            };

            // CreateAsync/Create aplica o hash PBKDF2 com salt na senha.
            // A senha em texto puro nunca chega ao banco.
            var resultado = gerenciador.Create(administrador, SenhaInicialDoAdministrador);

            if (!resultado.Succeeded)
                throw new InvalidOperationException(
                    "Falha ao criar o usuario administrador: " + string.Join(" | ", resultado.Errors));

            gerenciador.AddToRole(administrador.Id, RoleAdministrador);
        }

        private static void CriarCategoriasEProdutos(BancoDeDados contexto)
        {
            if (contexto.Categorias.Any()) return;

            var informatica = Categoria.Criar("Informatica", "Computadores, perifericos e acessorios");
            var papelaria = Categoria.Criar("Papelaria", "Material de escritorio");
            var mobiliario = Categoria.Criar("Mobiliario", "Moveis para escritorio");

            contexto.Categorias.Add(informatica);
            contexto.Categorias.Add(papelaria);
            contexto.Categorias.Add(mobiliario);

            // SaveChanges aqui e necessario: os produtos precisam do Id das
            // categorias, e o Id so existe depois do INSERT.
            contexto.SaveChanges();

            var produtos = new[]
            {
                Produto.Criar("Notebook 14 polegadas", "NB-14-001", "Notebook corporativo, 16GB RAM, SSD 512GB",
                              Dinheiro.De(4299.90m), informatica.Id, 12),
                Produto.Criar("Monitor 24 polegadas", "MON-24-001", "Monitor IPS Full HD",
                              Dinheiro.De(899.00m), informatica.Id, 30),
                Produto.Criar("Teclado mecanico", "TEC-MEC-001", "Teclado mecanico ABNT2",
                              Dinheiro.De(349.90m), informatica.Id, 45),
                Produto.Criar("Mouse sem fio", "MOU-SF-001", "Mouse optico sem fio 1600dpi",
                              Dinheiro.De(129.90m), informatica.Id, 3),
                Produto.Criar("Caneta esferografica azul", "CAN-AZ-001", "Caixa com 50 unidades",
                              Dinheiro.De(74.90m), papelaria.Id, 200),
                Produto.Criar("Papel A4 75g", "PAP-A4-001", "Resma com 500 folhas",
                              Dinheiro.De(28.50m), papelaria.Id, 150),
                Produto.Criar("Cadeira ergonomica", "CAD-ERG-001", "Cadeira giratoria com apoio lombar",
                              Dinheiro.De(1249.00m), mobiliario.Id, 8),
                Produto.Criar("Mesa em L", "MES-L-001", "Mesa de escritorio em L 150x150",
                              Dinheiro.De(1890.00m), mobiliario.Id, 4)
            };

            foreach (var produto in produtos)
                contexto.Produtos.Add(produto);
        }

        private static void CriarClientesDeExemplo(BancoDeDados contexto)
        {
            if (contexto.Clientes.Any()) return;

            var agora = DateTime.UtcNow;

            // Os CPFs/CNPJs abaixo sao numeros VALIDOS pelo digito verificador
            // (o Value Object Documento recusaria qualquer outro), mas nao
            // pertencem a nenhuma pessoa ou empresa real.
            contexto.Clientes.Add(Cliente.Criar(
                "Padaria Pao Quente LTDA",
                Email.De("contato@paoquente.example.com"),
                Documento.De("11444777000161"),
                "(11) 3456-7890",
                Endereco.Criar("Rua das Flores", "125", "Loja 2", "Centro", "Sao Paulo", "SP", "01010000"),
                agora));

            contexto.Clientes.Add(Cliente.Criar(
                "Maria Aparecida Souza",
                Email.De("maria.souza@example.com"),
                Documento.De("52998224725"),
                "(21) 98765-4321",
                Endereco.Criar("Avenida Atlantica", "2000", "Apto 501", "Copacabana", "Rio de Janeiro", "RJ", "22021001"),
                agora));

            contexto.Clientes.Add(Cliente.Criar(
                "Mercado Bom Preco ME",
                Email.De("compras@bompreco.example.com"),
                Documento.De("34028316000103"),
                "(31) 3222-1100",
                Endereco.Criar("Rua Sao Paulo", "890", null, "Savassi", "Belo Horizonte", "MG", "30170135"),
                agora));
        }
    }
}
