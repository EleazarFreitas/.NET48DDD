using System;
using System.Data.Entity.Infrastructure;
using System.Linq;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Infrastructure.Dados;
using GestaoPedidos.Infrastructure.Dados.Repositorios;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// Testes do ClienteRepositorio contra o SQL Server DE VERDADE.
    ///
    /// Cada teste aqui verifica algo que um teste de unidade NAO conseguiria.
    /// </summary>
    [TestClass]
    public class ClienteRepositorioTestes : TesteDeIntegracaoBase
    {
        private ClienteRepositorio _repositorio;
        private UnidadeDeTrabalho _unidadeDeTrabalho;

        [TestInitialize]
        public void PrepararRepositorio()
        {
            _repositorio = new ClienteRepositorio(Contexto);
            _unidadeDeTrabalho = new UnidadeDeTrabalho(Contexto);
        }

        private static Cliente NovoCliente(string nome = "Cliente Integracao",
                                           string email = null,
                                           string documento = null)
        {
            // E-mail e documento UNICOS por chamada.
            //
            // Existem indices UNIQUE nessas duas colunas, e o banco de testes ja
            // contem os clientes da CARGA INICIAL. Valores fixos colidiriam com o
            // seed - e o teste so falharia em quem rodasse com o banco populado.
            email = email ?? GeradorDeDadosDeTeste.Email("cliente");
            documento = documento ?? GeradorDeDadosDeTeste.Cpf();

            return Cliente.Criar(nome, Email.De(email), Documento.De(documento), "(11) 90000-0000",
                Endereco.Criar("Rua das Flores", "100", "Sala 2", "Centro", "Sao Paulo", "SP", "01010000"),
                DateTime.UtcNow);
        }

        /// <summary>
        /// ============================================================
        /// TESTE MAIS VALIOSO DESTA CLASSE: o Value Object sobrevive ao
        /// caminho de ida e volta do banco.
        /// ============================================================
        ///
        /// Grava um cliente, le em OUTRO contexto (sem cache) e confere se
        /// Email, Documento e Endereco voltaram corretamente.
        ///
        /// Se alguem errar o mapeamento de ComplexType em ClienteMap.cs, este
        /// teste falha. Nenhum teste de unidade pegaria isso: em memoria, o
        /// objeto nunca passa pelo EF.
        /// </summary>
        [TestMethod]
        public void Value_objects_sao_gravados_e_lidos_corretamente()
        {
            var emailEsperado = GeradorDeDadosDeTeste.Email("vo-teste");
            var documentoEsperado = GeradorDeDadosDeTeste.Cpf();

            var cliente = NovoCliente(email: emailEsperado, documento: documentoEsperado);

            _repositorio.Adicionar(cliente);
            _unidadeDeTrabalho.Salvar();

            var id = cliente.Id;
            Assert.IsTrue(id > 0, "O banco deveria ter atribuido um Id (IDENTITY).");

            // Contexto NOVO: forca a leitura ir ao banco, e nao ao cache.
            using (var outroContexto = NovoContexto())
            {
                var lido = new ClienteRepositorio(outroContexto).ObterPorId(id);

                Assert.IsNotNull(lido);
                Assert.AreEqual(emailEsperado, lido.Email.Valor);
                Assert.AreEqual(documentoEsperado, lido.Documento.Numero);
                Assert.AreEqual(TipoDeDocumento.Cpf, lido.Documento.Tipo);

                // O Endereco (ComplexType) virou colunas na tabela Clientes.
                Assert.AreEqual("Rua das Flores", lido.Endereco.Logradouro);
                Assert.AreEqual("SP", lido.Endereco.Uf);
                Assert.AreEqual("01010000", lido.Endereco.Cep);
                Assert.AreEqual("Sala 2", lido.Endereco.Complemento);
            }
        }

        /// <summary>
        /// Prova que o INDICE UNIQUE existe de fato no banco.
        ///
        /// A verificacao em ClienteAppServico da a mensagem amigavel, mas entre
        /// "verificar" e "gravar" existe uma janela em que outra requisicao pode
        /// inserir o mesmo documento. So o banco fecha essa janela.
        ///
        /// Este teste pula a camada de aplicacao de proposito - ele testa o BANCO.
        /// </summary>
        [TestMethod]
        public void Indice_unico_impede_documento_duplicado_no_banco()
        {
            var documentoRepetido = GeradorDeDadosDeTeste.Cpf();

            var primeiro = NovoCliente(documento: documentoRepetido);
            _repositorio.Adicionar(primeiro);
            _unidadeDeTrabalho.Salvar();

            // MESMO documento, cliente diferente: o banco deve recusar.
            var segundo = NovoCliente(documento: documentoRepetido);
            _repositorio.Adicionar(segundo);

            // O SQL Server recusa o INSERT: o EF embrulha o erro em
            // DbUpdateException, com a SqlException original por dentro.
            var excecao = Assert.ThrowsException<DbUpdateException>(() => _unidadeDeTrabalho.Salvar());

            Assert.IsNotNull(excecao.InnerException,
                "A excecao original do SQL Server precisa ser preservada para o diagnostico.");
        }

        [TestMethod]
        public void Busca_pagina_no_banco_e_nao_em_memoria()
        {
            for (var i = 1; i <= 5; i++)
            {
                _repositorio.Adicionar(NovoCliente(nome: "ZZZ Cliente Paginado " + i.ToString("D2")));
            }
            _unidadeDeTrabalho.Salvar();

            var pagina = _repositorio.Buscar("ZZZ Cliente Paginado", null, null, new Paginacao(1, 2));

            Assert.AreEqual(2, pagina.Itens.Count, "A pagina deve trazer apenas 2 registros.");
            Assert.AreEqual(5, pagina.TotalDeItens, "O total vem de um COUNT no banco.");
            Assert.AreEqual(3, pagina.TotalDePaginas);

            var segundaPagina = _repositorio.Buscar("ZZZ Cliente Paginado", null, null, new Paginacao(2, 2));

            Assert.AreEqual(2, segundaPagina.Itens.Count);

            // Nenhum registro se repete entre paginas - e isso so e garantido
            // porque a consulta tem OrderBy antes do Skip/Take.
            var idsPrimeira = pagina.Itens.Select(c => c.Id).ToList();
            var idsSegunda = segundaPagina.Itens.Select(c => c.Id).ToList();

            CollectionAssert.AreNotEquivalent(idsPrimeira, idsSegunda);
        }

        [TestMethod]
        public void Filtro_por_situacao_e_traduzido_para_sql()
        {
            var ativo = NovoCliente(nome: "YYY Ativo");
            var inativo = NovoCliente(nome: "YYY Inativo");
            inativo.Inativar();

            _repositorio.Adicionar(ativo);
            _repositorio.Adicionar(inativo);
            _unidadeDeTrabalho.Salvar();

            var somenteAtivos = _repositorio.Buscar("YYY", cidade: null, apenasAtivos: true, paginacao: new Paginacao(1, 20));
            var somenteInativos = _repositorio.Buscar("YYY", cidade: null, apenasAtivos: false, paginacao: new Paginacao(1, 20));

            Assert.AreEqual(1, somenteAtivos.TotalDeItens);
            Assert.AreEqual(1, somenteInativos.TotalDeItens);
            Assert.AreEqual("YYY Ativo", somenteAtivos.Itens[0].Nome);
        }

        [TestMethod]
        public void Alteracao_e_detectada_pelo_change_tracking_sem_metodo_atualizar()
        {
            var cliente = NovoCliente(nome: "Nome Original");
            _repositorio.Adicionar(cliente);
            _unidadeDeTrabalho.Salvar();

            var id = cliente.Id;

            // Carrega, altera e salva - SEM chamar nenhum "Atualizar".
            var carregado = _repositorio.ObterPorId(id);
            carregado.AlterarDadosCadastrais("Nome Alterado", carregado.Email, carregado.Telefone);
            _unidadeDeTrabalho.Salvar();

            using (var outroContexto = NovoContexto())
            {
                var lido = new ClienteRepositorio(outroContexto).ObterPorId(id);

                // Este teste documenta por que os repositorios nao tem Atualizar():
                // o EF compara o estado atual com os valores originais e gera o
                // UPDATE sozinho.
                Assert.AreEqual("Nome Alterado", lido.Nome);
            }
        }

        [TestMethod]
        public void Existe_com_email_ignora_o_proprio_registro_na_edicao()
        {
            var email = GeradorDeDadosDeTeste.Email("edicao");

            var cliente = NovoCliente(email: email);
            _repositorio.Adicionar(cliente);
            _unidadeDeTrabalho.Salvar();

            // Sem ignorar o proprio Id, encontraria a si mesmo e impediria
            // qualquer edicao do registro.
            Assert.IsTrue(_repositorio.ExisteComEmail(email));
            Assert.IsFalse(_repositorio.ExisteComEmail(email, idParaIgnorar: cliente.Id));
        }
    }
}
