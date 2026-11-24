using System.Linq;
using GestaoPedidos.Application.Auditoria;
using GestaoPedidos.Domain.Auditoria;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Dados.Repositorios;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// ============================================================================
    /// O CONTRATO DE IAuditoriaServico.Registrar - E A ARMADILHA QUE ELE ESCONDE
    /// ============================================================================
    ///
    /// Registrar() NAO grava: ele apenas ADICIONA o registro ao contexto. Quem
    /// grava é a Unidade de Trabalho.
    ///
    /// Isso é proposital e certo - é o que permite a auditoria entrar na MESMA
    /// transacao do fato auditado. Mas é uma armadilha para quem chama:
    ///
    ///   nos casos de uso do dominio  -> o proprio caso de uso chama Salvar()
    ///                                   no fim, e a auditoria vai junto.
    ///   fora de um caso de uso       -> se ninguem chamar Salvar(), o registro
    ///                                   é DESCARTADO em silencio.
    ///
    /// Foi exatamente isso que aconteceu no UsuariosController da area Admin: as
    /// permissoes mudavam, a tela dizia "atualizadas" e a trilha de auditoria do
    /// controller mais sensivel do sistema ficava VAZIA.
    ///
    /// Estes testes fixam o contrato nos dois sentidos, para que ninguem
    /// "simplifique" Registrar() fazendo-o salvar sozinho (o que quebraria a
    /// transacao unica) nem volte a assumir que ele grava.
    /// </summary>
    [TestClass]
    public class AuditoriaPersistenciaTestes : TesteDeIntegracaoBase
    {
        private const string EntidadeDeTeste = "TesteDeAuditoria";

        [TestMethod]
        public void Registrar_sozinho_NAO_grava_no_banco()
        {
            var detalhes = "Registro que nao deve ser gravado " + System.Guid.NewGuid();

            using (var contexto = new BancoDeDados())
            {
                CriarServico(contexto).Registrar(
                    AcaoAuditada.Alteracao, EntidadeDeTeste, "1", detalhes);

                // NENHUM Salvar() aqui - de proposito.
            }

            Assert.AreEqual(0, ContarPorDetalhes(detalhes),
                "Registrar() nao pode gravar sozinho: a gravacao pertence a Unidade de Trabalho.");
        }

        [TestMethod]
        public void Registrar_seguido_de_Salvar_grava_no_banco()
        {
            var detalhes = "Registro que deve ser gravado " + System.Guid.NewGuid();

            using (var contexto = new BancoDeDados())
            {
                CriarServico(contexto).Registrar(
                    AcaoAuditada.Alteracao, EntidadeDeTeste, "1", detalhes);

                new UnidadeDeTrabalho(contexto).Salvar();
            }

            Assert.AreEqual(1, ContarPorDetalhes(detalhes),
                "Com Salvar(), o registro precisa estar no banco.");
        }

        /// <summary>
        /// >>> ESTE É O TESTE QUE FALTAVA QUANDO A TRILHA FICOU VAZIA. <<<
        ///
        /// RegistrarEGravar existe para quem NAO tem um Salvar() logo adiante -
        /// o caso do UsuariosController da area Admin, onde quem persiste a
        /// mudanca de permissao é o UserManager do Identity, por outro caminho.
        ///
        /// Repare no que este teste verifica: NAO ha Salvar() nenhum no corpo
        /// dele. Se alguem "simplificar" RegistrarEGravar transformando-o em um
        /// alias de Registrar, este teste fica vermelho - e o defeito para no
        /// build, em vez de reaparecer como uma trilha silenciosamente vazia
        /// meses depois.
        ///
        /// Vale reparar tambem na diferenca entre corrigir e PREVENIR: a
        /// primeira correcao daquele bug foi chamar Salvar() no controller, o
        /// que resolvia o caso e deixava a armadilha armada para a proxima
        /// action. Este metodo tira a armadilha do caminho.
        /// </summary>
        [TestMethod]
        public void RegistrarEGravar_persiste_sem_precisar_de_Salvar()
        {
            var detalhes = "Registro gravado na hora " + System.Guid.NewGuid();

            using (var contexto = new BancoDeDados())
            {
                CriarServico(contexto).RegistrarEGravar(
                    AcaoAuditada.AlteracaoDePermissao, EntidadeDeTeste, "7", detalhes);

                // Nenhum Salvar() aqui - o metodo grava sozinho, e é esse o ponto.
            }

            Assert.AreEqual(1, ContarPorDetalhes(detalhes),
                "RegistrarEGravar precisa persistir sem depender de quem chamou.");
        }

        [TestMethod]
        public void O_registro_guarda_quem_fez_a_acao()
        {
            var detalhes = "Registro com autor " + System.Guid.NewGuid();

            using (var contexto = new BancoDeDados())
            {
                CriarServico(contexto).Registrar(
                    AcaoAuditada.AlteracaoDePermissao, EntidadeDeTeste, "42", detalhes);

                new UnidadeDeTrabalho(contexto).Salvar();
            }

            using (var contexto = new BancoDeDados())
            {
                var registro = contexto.Set<RegistroDeAuditoria>()
                    .First(r => r.Detalhes == detalhes);

                // Uma trilha que nao diz QUEM fez nao serve como trilha.
                Assert.AreEqual("fulano@exemplo.com", registro.UsuarioEmail);
                Assert.AreEqual(AcaoAuditada.AlteracaoDePermissao, registro.Acao);
                Assert.AreEqual("42", registro.EntidadeId);
            }
        }

        private static AuditoriaServico CriarServico(BancoDeDados contexto)
        {
            return new AuditoriaServico(
                new AuditoriaRepositorio(contexto),
                new UsuarioAtualFalso(),
                new RelogioDeTeste(),
                new UnidadeDeTrabalho(contexto));
        }

        private static int ContarPorDetalhes(string detalhes)
        {
            using (var contexto = new BancoDeDados())
            {
                return contexto.Set<RegistroDeAuditoria>().Count(r => r.Detalhes == detalhes);
            }
        }

        private class UsuarioAtualFalso : Application.Abstracoes.IUsuarioAtual
        {
            public string Id { get { return "id-de-teste"; } }
            public string Email { get { return "fulano@exemplo.com"; } }
            public string EnderecoIp { get { return "127.0.0.1"; } }
            public bool EstaAutenticado { get { return true; } }
        }

        private class RelogioDeTeste : Application.Abstracoes.IRelogio
        {
            public System.DateTime AgoraUtc { get { return System.DateTime.UtcNow; } }
        }
    }
}
