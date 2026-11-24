using System.Linq;
using GestaoPedidos.Application.Produtos;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Produtos;
using GestaoPedidos.UnitTests.Dubles;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Aplicacao
{
    /// <summary>
    /// ============================================================================
    /// TESTES DO CASO DE USO DE PRODUTO
    /// ============================================================================
    ///
    /// Boa parte deste arquivo existe por causa de UM BUG, e vale contar qual:
    ///
    ///   A tela de edicao de produto mostrava o campo "Quantidade em estoque".
    ///   O usuario digitava 50, clicava em Salvar, a tela dizia "Produto
    ///   atualizado com sucesso" e o estoque continuava 10.
    ///
    /// O caminho do dado parava no meio: o ViewModel tinha o campo, o DTO tinha
    /// o campo, e `Produto.AlterarDados` - que é quem finalmente altera a
    /// entidade - simplesmente nao recebia esse parametro. Nada falhava, nada
    /// ia para o log. O unico sintoma era um numero que nao mudava.
    ///
    /// === POR QUE NENHUM TESTE PEGAVA ISSO? ===
    ///
    /// Porque nao havia teste NENHUM de ProdutoAppServico. Os testes existentes
    /// cobriam bem o dominio (Produto.BaixarEstoque, Pedido, ReservaDeEstoque) e
    /// o caso de uso de Cliente - e um bug de "campo que nao chega ao destino"
    /// mora exatamente na camada que ninguem estava testando.
    ///
    /// Fica a licao mais util deste arquivo: teste de dominio nao substitui
    /// teste de caso de uso. O dominio estava perfeito; o dado é que nao
    /// chegava nele.
    /// </summary>
    [TestClass]
    public class ProdutoAppServicoTestes
    {
        private ProdutoRepositorioEmMemoria _produtos;
        private CategoriaRepositorioEmMemoria _categorias;
        private UnidadeDeTrabalhoFalsa _unidadeDeTrabalho;
        private AuditoriaFalsa _auditoria;
        private ArmazenamentoDeArquivosFalso _arquivos;
        private LogFalso _log;
        private ProdutoAppServico _servico;

        private int _categoriaId;

        [TestInitialize]
        public void Preparar()
        {
            _produtos = new ProdutoRepositorioEmMemoria();
            _categorias = new CategoriaRepositorioEmMemoria();
            _unidadeDeTrabalho = new UnidadeDeTrabalhoFalsa();
            _auditoria = new AuditoriaFalsa();
            _arquivos = new ArmazenamentoDeArquivosFalso();
            _log = new LogFalso();

            var categoria = Categoria.Criar("Informatica", "Equipamentos");
            _categorias.Adicionar(categoria);
            _categoriaId = categoria.Id;

            _servico = new ProdutoAppServico(_produtos, _categorias, _unidadeDeTrabalho,
                                             _auditoria, _arquivos, _log);
        }

        // =====================================================================
        // AJUSTE DE ESTOQUE - O TESTE DE REGRESSAO DO BUG
        // =====================================================================

        /// <summary>
        /// >>> ESTE É O TESTE QUE FALHARIA ANTES DA CORRECAO. <<<
        ///
        /// Se alguem remover a chamada a AjustarEstoque de
        /// ProdutoAppServico.Atualizar, ele volta a vermelho imediatamente.
        ///
        /// Repare no criterio de um bom teste de regressao: ele precisa
        /// FALHAR com o codigo antigo. Um teste que passaria nos dois casos nao
        /// esta testando o bug, esta testando outra coisa.
        /// </summary>
        [TestMethod]
        public void Atualizar_aplica_a_nova_quantidade_em_estoque()
        {
            var id = _servico.Criar(DadosValidos(estoque: 10));

            _servico.Atualizar(id, DadosValidos(estoque: 50));

            Assert.AreEqual(50, _servico.ObterPorId(id).QuantidadeEmEstoque,
                "O campo de estoque da tela de edicao precisa chegar ate a entidade.");
        }

        /// <summary>
        /// Mexer em estoque é a operacao que mais se investiga depois ("o
        /// inventario nao fecha - quem mudou o saldo?"). A trilha precisa trazer
        /// os DOIS numeros, senao ela responde "alguem mexeu" e nada mais.
        /// </summary>
        [TestMethod]
        public void Ajuste_de_estoque_gera_auditoria_com_o_valor_anterior_e_o_novo()
        {
            var id = _servico.Criar(DadosValidos(estoque: 10));
            _auditoria.Registros.Clear();

            _servico.Atualizar(id, DadosValidos(estoque: 3));

            var registroDoEstoque = _auditoria.Registros
                .FirstOrDefault(r => r.Contains("Estoque"));

            Assert.IsNotNull(registroDoEstoque, "O ajuste de estoque precisa gerar auditoria propria.");
            StringAssert.Contains(registroDoEstoque, "10");
            StringAssert.Contains(registroDoEstoque, "3");
        }

        /// <summary>
        /// O formulario SEMPRE envia a quantidade, mesmo quando o usuario so
        /// mexeu no preco. Sem a comparacao antes de agir, toda edicao geraria
        /// uma linha dizendo que o estoque mudou de 10 para 10.
        ///
        /// Trilha cheia de ruido é trilha que ninguem le - e uma trilha que
        /// ninguem le nao serve como trilha.
        /// </summary>
        [TestMethod]
        public void Editar_sem_mexer_no_estoque_nao_polui_a_auditoria()
        {
            var id = _servico.Criar(DadosValidos(estoque: 10));
            _auditoria.Registros.Clear();

            var dados = DadosValidos(estoque: 10);
            dados.Preco = 199m;

            _servico.Atualizar(id, dados);

            Assert.IsFalse(_auditoria.Registros.Any(r => r.Contains("Estoque")),
                "Estoque que nao mudou nao pode virar registro de ajuste.");
        }

        [TestMethod]
        public void Atualizar_para_estoque_negativo_e_recusado()
        {
            var id = _servico.Criar(DadosValidos(estoque: 10));

            Assert.ThrowsException<ExcecaoDeDominio>(
                () => _servico.Atualizar(id, DadosValidos(estoque: -5)));

            Assert.AreEqual(10, _servico.ObterPorId(id).QuantidadeEmEstoque);
        }

        // =====================================================================
        // LISTAGEM PARA VENDA - O OUTRO BUG CORRIGIDO
        // =====================================================================

        /// <summary>
        /// >>> TESTE DE REGRESSAO DO COMBO "ADICIONAR ITEM". <<<
        ///
        /// O combo listava produtos ATIVOS. Produto ativo com estoque zero é
        /// ativo - entao ele aparecia, o usuario o adicionava, montava o pedido
        /// e so descobria o problema ao clicar em Finalizar.
        ///
        /// Se alguem trocar ListarDisponiveisParaVenda de volta por "todos os
        /// ativos", este teste falha.
        /// </summary>
        [TestMethod]
        public void Listar_para_venda_exclui_produtos_zerados_e_inativos()
        {
            var comEstoque = _servico.Criar(DadosValidos(sku: "COM-ESTOQUE", estoque: 5));
            _servico.Criar(DadosValidos(sku: "ZERADO", estoque: 0));

            var inativo = _servico.Criar(DadosValidos(sku: "INATIVO", estoque: 99));
            _servico.Inativar(inativo);

            var disponiveis = _servico.ListarDisponiveisParaVenda();

            Assert.AreEqual(1, disponiveis.Count);
            Assert.AreEqual(comEstoque, disponiveis[0].Id);
        }

        // =====================================================================
        // AUDITORIA DE INATIVACAO E REATIVACAO
        // =====================================================================

        /// <summary>
        /// A reativacao NAO gerava auditoria, e a inativacao gerava.
        ///
        /// O efeito é pior do que "faltar um registro": a trilha mostrava
        /// produtos sendo inativados e nunca voltando ao catalogo, o que é uma
        /// historia FALSA contada com aparencia de completa. Trilha incompleta
        /// engana mais do que trilha ausente.
        /// </summary>
        [TestMethod]
        public void Inativar_e_reativar_geram_auditoria()
        {
            var id = _servico.Criar(DadosValidos());
            _auditoria.Registros.Clear();

            _servico.Inativar(id);
            _servico.Reativar(id);

            Assert.AreEqual(2, _auditoria.Registros.Count,
                "As duas operacoes precisam aparecer na trilha - nao so a inativacao.");

            Assert.IsTrue(_auditoria.Registros.Any(r => r.Contains("Inativacao")));
            Assert.IsTrue(_auditoria.Registros.Any(r => r.Contains("Reativacao")));
        }

        // =====================================================================
        // REGRAS DE COLECAO (as que so a Application pode verificar)
        // =====================================================================

        [TestMethod]
        public void Sku_duplicado_e_recusado_com_o_tipo_que_vira_409()
        {
            _servico.Criar(DadosValidos(sku: "ABC-123"));

            // O TIPO importa: é ele que faz a API responder 409 Conflict em vez
            // de 400. Ver Web/Filtros/TratamentoDeErroApiFilter.cs.
            Assert.ThrowsException<ExcecaoDeRegistroDuplicado>(
                () => _servico.Criar(DadosValidos(sku: "abc-123")));
        }

        [TestMethod]
        public void Produto_inexistente_e_recusado_com_o_tipo_que_vira_404()
        {
            Assert.ThrowsException<ExcecaoDeRegistroNaoEncontrado>(
                () => _servico.Atualizar(9999, DadosValidos()));
        }

        [TestMethod]
        public void Categoria_inexistente_e_recusada()
        {
            var dados = DadosValidos();
            dados.CategoriaId = 4242;

            Assert.ThrowsException<ExcecaoDeRegistroNaoEncontrado>(() => _servico.Criar(dados));
        }

        // =====================================================================
        // IMAGEM
        // =====================================================================

        /// <summary>
        /// Na EDICAO, campo de upload vazio significa "manter a imagem atual", e
        /// nao "apagar a imagem".
        ///
        /// Confundir os dois é um bug classico de CRUD, e cruel: o usuario edita
        /// o preco e perde a foto do produto, sem nenhum aviso.
        /// </summary>
        [TestMethod]
        public void Editar_sem_enviar_imagem_mantem_a_imagem_atual()
        {
            var dados = DadosValidos();
            dados.Imagem = new GestaoPedidos.Application.Abstracoes.ArquivoParaUpload();

            var id = _servico.Criar(dados);
            var imagemOriginal = _servico.ObterPorId(id).NomeDoArquivoDeImagem;

            Assert.IsNotNull(imagemOriginal);

            // Imagem = null -> nenhum upload novo foi enviado.
            _servico.Atualizar(id, DadosValidos());

            Assert.AreEqual(imagemOriginal, _servico.ObterPorId(id).NomeDoArquivoDeImagem);
            Assert.AreEqual(0, _arquivos.Removidos.Count, "Nada podia ter sido apagado.");
        }

        /// <summary>
        /// Ao trocar a imagem, a antiga so é apagada DEPOIS que a nova foi
        /// gravada com sucesso. Na ordem inversa, uma falha no upload deixaria o
        /// produto sem imagem nenhuma - um dado perdido para sempre.
        /// </summary>
        [TestMethod]
        public void Trocar_a_imagem_apaga_a_anterior_apenas_depois_de_gravar_a_nova()
        {
            var dados = DadosValidos();
            dados.Imagem = new GestaoPedidos.Application.Abstracoes.ArquivoParaUpload();

            var id = _servico.Criar(dados);
            var imagemOriginal = _servico.ObterPorId(id).NomeDoArquivoDeImagem;

            var novosDados = DadosValidos();
            novosDados.Imagem = new GestaoPedidos.Application.Abstracoes.ArquivoParaUpload();

            _servico.Atualizar(id, novosDados);

            Assert.AreEqual(2, _arquivos.Salvos.Count);
            CollectionAssert.Contains(_arquivos.Removidos, imagemOriginal);
            Assert.AreNotEqual(imagemOriginal, _servico.ObterPorId(id).NomeDoArquivoDeImagem);
        }

        // =====================================================================
        // AUXILIAR
        // =====================================================================

        private DadosDoProduto DadosValidos(string sku = "SKU-001", int estoque = 10)
        {
            return new DadosDoProduto
            {
                Nome = "Notebook",
                Sku = sku,
                Descricao = "Descricao do produto",
                Preco = 2500m,
                CategoriaId = _categoriaId,
                QuantidadeEmEstoque = estoque
            };
        }
    }
}
