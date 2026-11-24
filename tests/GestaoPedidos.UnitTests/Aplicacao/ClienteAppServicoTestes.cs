using GestaoPedidos.Application.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.UnitTests.Dubles;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.UnitTests.Aplicacao
{
    /// <summary>
    /// ============================================================================
    /// TESTES DE CASO DE USO (camada Application)
    /// ============================================================================
    ///
    /// === O QUE MUDA EM RELACAO AOS TESTES DE DOMINIO? ===
    /// Aqui testamos a ORQUESTRACAO, nao a regra em si:
    ///   - o caso de uso verificou duplicidade antes de gravar?
    ///   - ele chamou Salvar()?
    ///   - ele registrou auditoria?
    ///
    /// A regra "nome tem no minimo 3 caracteres" ja é testada no dominio e NAO é
    /// repetida aqui. Testar a mesma coisa em duas camadas nao aumenta a
    /// protecao - so aumenta o custo de mudar qualquer coisa.
    ///
    /// === REPARE QUE NAO HA BANCO DE DADOS ===
    /// Usamos ClienteRepositorioEmMemoria. Isso so é possivel porque o servico
    /// depende de IClienteRepositorio (interface no Domain) e nao da
    /// implementacao EF6. É o retorno pratico da inversao de dependencia:
    /// estes testes rodam em milissegundos e nao precisam de SQL Server instalado.
    /// </summary>
    [TestClass]
    public class ClienteAppServicoTestes
    {
        private ClienteRepositorioEmMemoria _repositorio;
        private UnidadeDeTrabalhoFalsa _unidadeDeTrabalho;
        private AuditoriaFalsa _auditoria;
        private LogFalso _log;
        private ClienteAppServico _servico;

        /// <summary>
        /// Roda antes de CADA teste, garantindo que um teste nao enxergue os
        /// dados criados por outro. Testes que compartilham estado falham em
        /// ordem aleatoria e geram horas de investigacao inutil.
        /// </summary>
        [TestInitialize]
        public void Preparar()
        {
            _repositorio = new ClienteRepositorioEmMemoria();
            _unidadeDeTrabalho = new UnidadeDeTrabalhoFalsa();
            _auditoria = new AuditoriaFalsa();
            _log = new LogFalso();

            _servico = new ClienteAppServico(
                _repositorio,
                _unidadeDeTrabalho,
                _auditoria,
                new RelogioFalso(Construtor.DataPadrao),
                _log);
        }

        private static DadosDoCliente DadosValidos(string email = "novo@cliente.com",
                                                   string documento = "52998224725")
        {
            return new DadosDoCliente
            {
                Nome = "Padaria do Joao",
                Email = email,
                Documento = documento,
                Telefone = "(11) 90000-0000",
                Logradouro = "Rua das Flores",
                NumeroDoEndereco = "100",
                Bairro = "Centro",
                Cidade = "Sao Paulo",
                Uf = "SP",
                Cep = "01010000"
            };
        }

        [TestMethod]
        public void Criar_cliente_grava_e_devolve_o_id()
        {
            var id = _servico.Criar(DadosValidos());

            Assert.AreEqual(1, id);
            Assert.AreEqual(1, _repositorio.Todos.Count);

            // Dois Salvar(): o primeiro gera o Id, o segundo grava a auditoria
            // (que precisa do Id). Ambos dentro de UMA transacao.
            Assert.AreEqual(2, _unidadeDeTrabalho.QuantidadeDeSalvamentos);
            Assert.AreEqual(1, _unidadeDeTrabalho.QuantidadeDeTransacoes);
        }

        [TestMethod]
        public void Criar_cliente_registra_auditoria()
        {
            _servico.Criar(DadosValidos());

            Assert.AreEqual(1, _auditoria.Registros.Count);
            StringAssert.Contains(_auditoria.Registros[0], "Criacao");
            StringAssert.Contains(_auditoria.Registros[0], "Cliente");
        }

        [TestMethod]
        public void Nao_permite_dois_clientes_com_o_mesmo_documento()
        {
            _servico.Criar(DadosValidos(email: "primeiro@x.com", documento: "52998224725"));

            // === POR QUE O TIPO EXATO, E NAO ExcecaoDeDominio? ===
            //
            // ExcecaoDeRegistroDuplicado herda de ExcecaoDeDominio, entao o
            // teste passaria com o tipo base. Mas ele deixaria de provar a coisa
            // que importa: é o TIPO que faz a API responder 409 Conflict, e nao
            // 400 (veja Web/Filtros/TratamentoDeErroApiFilter.cs).
            //
            // Testando o tipo base, alguem poderia trocar por um
            // "throw new ExcecaoDeDominio(...)" generico, o teste continuaria
            // verde, e o contrato HTTP mudaria em silencio. Teste que aceita
            // demais nao protege nada.
            var excecao = Assert.ThrowsException<ExcecaoDeRegistroDuplicado>(
                () => _servico.Criar(DadosValidos(email: "segundo@x.com", documento: "529.982.247-25")));

            StringAssert.Contains(excecao.Message, "CPF/CNPJ");

            // Repare que o segundo foi enviado COM MASCARA e mesmo assim foi
            // detectado como duplicado - porque o Value Object normaliza para
            // digitos antes de comparar. Sem essa normalizacao, o mesmo cliente
            // entraria duas vezes: uma com mascara, outra sem.
            Assert.AreEqual(1, _repositorio.Todos.Count);
        }

        [TestMethod]
        public void Nao_permite_dois_clientes_com_o_mesmo_email()
        {
            _servico.Criar(DadosValidos(email: "igual@x.com", documento: "52998224725"));

            Assert.ThrowsException<ExcecaoDeRegistroDuplicado>(
                () => _servico.Criar(DadosValidos(email: "IGUAL@X.COM", documento: "11444777000161")));
        }

        /// <summary>
        /// ESTE TESTE PROTEGE CONTRA UM BUG CLASSICO DE TELA DE EDICAO.
        ///
        /// Sem passar o Id na verificacao de duplicidade, salvar um cliente SEM
        /// mudar o e-mail acusaria "e-mail ja cadastrado" - porque ele encontraria
        /// o proprio registro. O usuario nao conseguiria mais editar nada.
        /// </summary>
        [TestMethod]
        public void Editar_cliente_sem_alterar_o_email_nao_acusa_duplicidade()
        {
            var id = _servico.Criar(DadosValidos(email: "cliente@x.com"));

            var dados = DadosValidos(email: "cliente@x.com");
            dados.Nome = "Padaria do Joao - Matriz";

            // Nao deve lancar excecao.
            _servico.Atualizar(id, dados);

            Assert.AreEqual("Padaria do Joao - Matriz", _servico.ObterPorId(id).Nome);
        }

        [TestMethod]
        public void Editar_para_um_email_ja_usado_por_outro_cliente_e_recusado()
        {
            _servico.Criar(DadosValidos(email: "primeiro@x.com", documento: "52998224725"));
            var segundoId = _servico.Criar(DadosValidos(email: "segundo@x.com", documento: "11444777000161"));

            var dados = DadosValidos(email: "primeiro@x.com", documento: "11444777000161");

            Assert.ThrowsException<ExcecaoDeRegistroDuplicado>(() => _servico.Atualizar(segundoId, dados));
        }

        [TestMethod]
        public void Documento_invalido_e_recusado_antes_de_qualquer_gravacao()
        {
            var dados = DadosValidos(documento: "11111111111");

            Assert.ThrowsException<ExcecaoDeDominio>(() => _servico.Criar(dados));

            // Nada foi gravado e nenhum Salvar() aconteceu. Isso confirma que a
            // validacao roda ANTES de tocar no banco - e nao depois, gerando
            // registro pela metade.
            Assert.AreEqual(0, _repositorio.Todos.Count);
            Assert.AreEqual(0, _unidadeDeTrabalho.QuantidadeDeSalvamentos);
        }

        [TestMethod]
        public void Obter_por_id_inexistente_devolve_nulo()
        {
            // Null, e nao excecao: "nao encontrado" é um resultado normal de
            // busca. Quem transforma isso em 404 é o Controller, porque essa é
            // uma decisao de apresentacao.
            Assert.IsNull(_servico.ObterPorId(999));
        }

        [TestMethod]
        public void Inativar_mantem_o_registro_no_banco()
        {
            var id = _servico.Criar(DadosValidos());

            _servico.Inativar(id);

            // O cliente CONTINUA existindo - apenas inativo. Excluir a linha
            // quebraria os pedidos historicos que a referenciam.
            Assert.AreEqual(1, _repositorio.Todos.Count);
            Assert.IsFalse(_servico.ObterPorId(id).Ativo);
        }

        [TestMethod]
        public void Inativar_e_reativar_cliente_inexistente_lanca_erro_de_dominio()
        {
            // ExcecaoDeRegistroNaoEncontrado, e nao a generica: é este tipo que
            // vira 404 na API. "Cliente 999 nao existe" nao é erro de quem
            // preencheu o formulario - é um recurso que nao existe, e o HTTP
            // tem um status proprio para dizer isso.
            Assert.ThrowsException<ExcecaoDeRegistroNaoEncontrado>(() => _servico.Inativar(999));
            Assert.ThrowsException<ExcecaoDeRegistroNaoEncontrado>(() => _servico.Reativar(999));
        }

        [TestMethod]
        public void Listagem_aplica_filtro_e_paginacao()
        {
            _servico.Criar(DadosValidos(email: "a@x.com", documento: "52998224725"));
            _servico.Criar(DadosValidos(email: "b@x.com", documento: "11444777000161"));

            var resultado = _servico.Listar(new FiltroDeClientes { Pagina = 1, TamanhoDaPagina = 1 });

            Assert.AreEqual(1, resultado.Itens.Count);   // pagina com 1 item
            Assert.AreEqual(2, resultado.TotalDeItens);  // mas 2 no total
            Assert.AreEqual(2, resultado.TotalDePaginas);
            Assert.IsTrue(resultado.TemProximaPagina);
        }

        /// <summary>
        /// Protecao contra abuso: mesmo que alguem peca 999999 registros por
        /// pagina na URL, a classe Paginacao limita a 100.
        /// </summary>
        [TestMethod]
        public void Tamanho_de_pagina_absurdo_e_limitado()
        {
            var resultado = _servico.Listar(new FiltroDeClientes { Pagina = 1, TamanhoDaPagina = 999999 });

            Assert.AreEqual(Paginacao.TamanhoMaximo, resultado.TamanhoDaPagina);
        }
    }
}
