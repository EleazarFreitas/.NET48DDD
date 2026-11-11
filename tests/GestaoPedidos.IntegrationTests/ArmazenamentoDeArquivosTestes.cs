using System;
using System.IO;
using System.Text;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Infrastructure.Arquivos;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GestaoPedidos.IntegrationTests
{
    /// <summary>
    /// Testes do armazenamento de arquivos.
    ///
    /// === POR QUE ESTES TESTES SAO DE INTEGRACAO, E NAO DE UNIDADE? ===
    /// Porque o que estamos testando E o disco. Um teste com sistema de arquivos
    /// falso provaria que a nossa logica esta certa contra a NOSSA imitacao de
    /// disco - e justamente as diferencas entre a imitacao e o disco de verdade
    /// (como Path.GetFullPath resolve "..", o que acontece com um nome invalido)
    /// sao o que queremos verificar.
    ///
    /// Estes testes NAO usam banco, entao nao herdam de TesteDeIntegracaoBase:
    /// eles criam e apagam a propria pasta temporaria.
    ///
    /// === O QUE ESTA SENDO PROTEGIDO AQUI ===
    /// O metodo Abrir recebe nome de arquivo VINDO DA URL (veja
    /// Web/Controllers/ArquivosController.cs). Se ele aceitasse um nome
    /// malicioso, qualquer visitante autenticado leria Web.config, o banco de
    /// dados em App_Data ou os e-mails gravados em disco.
    ///
    /// Por isso cada tentativa de escapar da pasta tem um teste proprio: se
    /// alguem "simplificar" as defesas do Abrir, um destes quebra.
    /// </summary>
    [TestClass]
    public class ArmazenamentoDeArquivosTestes
    {
        private string _pastaRaiz;
        private ArmazenamentoLocalDeArquivos _armazenamento;

        private const string Pasta = "produtos";

        [TestInitialize]
        public void Preparar()
        {
            _pastaRaiz = Path.Combine(Path.GetTempPath(), "GestaoPedidos_Testes_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_pastaRaiz);

            _armazenamento = new ArmazenamentoLocalDeArquivos(
                _pastaRaiz, "/arquivos", new ConfiguracaoFalsaDeUpload(), new LogQueNaoFazNada());
        }

        [TestCleanup]
        public void Limpar()
        {
            if (Directory.Exists(_pastaRaiz)) Directory.Delete(_pastaRaiz, recursive: true);
        }

        // ====================================================================
        // CAMINHO FELIZ: grava e le de volta
        // ====================================================================

        [TestMethod]
        public void Salva_e_abre_a_imagem_de_volta()
        {
            var nomeGerado = SalvarPngValido();

            var arquivo = _armazenamento.Abrir(nomeGerado, Pasta);

            Assert.IsNotNull(arquivo, "O arquivo recem-gravado deveria ser encontrado.");

            using (arquivo.Conteudo)
            {
                Assert.AreEqual("image/png", arquivo.TipoDeConteudo);
                Assert.IsTrue(arquivo.Conteudo.Length > 0, "O conteudo nao deveria estar vazio.");
            }
        }

        [TestMethod]
        public void O_nome_gerado_nao_tem_relacao_com_o_nome_enviado()
        {
            var nomeGerado = SalvarPngValido("../../Web.config.png");

            // O nome do usuario e DESCARTADO: sobra apenas GUID + extensao.
            StringAssert.EndsWith(nomeGerado, ".png");
            Assert.IsFalse(nomeGerado.Contains("Web.config"));
            Assert.IsFalse(nomeGerado.Contains(".."));
        }

        [TestMethod]
        public void O_tipo_de_conteudo_vem_da_extensao()
        {
            var nome = SalvarPngValido();

            var arquivo = _armazenamento.Abrir(nome, Pasta);

            Assert.IsNotNull(arquivo);

            using (arquivo.Conteudo)
            {
                // O upload declarou "text/html" no Content-Type (veja
                // SalvarPngValido). Servir com aquilo permitiria que o navegador
                // executasse o arquivo como pagina. Ignoramos o que o cliente
                // disse e usamos a extensao, ja validada por magic bytes.
                Assert.AreEqual("image/png", arquivo.TipoDeConteudo);
            }
        }

        // ====================================================================
        // PATH TRAVERSAL - cada variacao que um atacante tentaria
        // ====================================================================

        [TestMethod]
        public void Nao_abre_arquivo_fora_da_pasta_com_barra_invertida()
        {
            CriarArquivoSensivelForaDaPasta();

            Assert.IsNull(_armazenamento.Abrir(@"..\segredo.jpg", Pasta));
        }

        [TestMethod]
        public void Nao_abre_arquivo_fora_da_pasta_com_barra_normal()
        {
            CriarArquivoSensivelForaDaPasta();

            Assert.IsNull(_armazenamento.Abrir("../segredo.jpg", Pasta));
        }

        [TestMethod]
        public void Nao_abre_arquivo_por_caminho_absoluto()
        {
            var caminhoAbsoluto = CriarArquivoSensivelForaDaPasta();

            Assert.IsNull(_armazenamento.Abrir(caminhoAbsoluto, Pasta));
        }

        [TestMethod]
        public void Nao_aceita_pasta_que_tenta_escapar()
        {
            var nome = SalvarPngValido();

            // A pasta tambem vem da URL - tambem e dado hostil.
            Assert.IsNull(_armazenamento.Abrir(nome, "../produtos"));
            Assert.IsNull(_armazenamento.Abrir(nome, @"..\produtos"));
        }

        // ====================================================================
        // LISTA DE PERMISSAO DE EXTENSAO NA LEITURA
        // ====================================================================

        [TestMethod]
        public void Nao_serve_arquivo_com_extensao_fora_da_lista()
        {
            // Simula um arquivo que chegou a pasta por qualquer outro caminho.
            // Servir e tao sensivel quanto receber: um .config devolvido ao
            // navegador vaza connection string e chaves.
            var pastaCompleta = Path.Combine(_pastaRaiz, Pasta);
            Directory.CreateDirectory(pastaCompleta);
            File.WriteAllText(Path.Combine(pastaCompleta, "perigoso.config"), "<configuration/>");

            Assert.IsNull(_armazenamento.Abrir("perigoso.config", Pasta));
        }

        // ====================================================================
        // AUSENTE / INVALIDO
        // ====================================================================

        [TestMethod]
        public void Arquivo_inexistente_devolve_null()
        {
            Assert.IsNull(_armazenamento.Abrir("nao-existe.jpg", Pasta));
        }

        [TestMethod]
        public void Nome_vazio_devolve_null()
        {
            Assert.IsNull(_armazenamento.Abrir(null, Pasta));
            Assert.IsNull(_armazenamento.Abrir("", Pasta));
            Assert.IsNull(_armazenamento.Abrir("   ", Pasta));
        }

        // ====================================================================
        // GRAVACAO: as defesas que ja existiam continuam valendo
        // ====================================================================

        [TestMethod]
        public void Recusa_arquivo_cujo_conteudo_nao_corresponde_a_extensao()
        {
            // Um executavel renomeado para .jpg: a extensao passa, os magic
            // bytes nao.
            var conteudo = new MemoryStream(new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03 }); // "MZ" = .exe

            try
            {
                _armazenamento.Salvar(new ArquivoParaUpload
                {
                    NomeOriginal = "virus.jpg",
                    TipoDeConteudo = "image/jpeg",
                    TamanhoEmBytes = conteudo.Length,
                    Conteudo = conteudo
                }, Pasta);

                Assert.Fail("Deveria ter recusado: o conteudo nao e uma imagem.");
            }
            catch (ExcecaoDeDominio)
            {
                // esperado
            }
        }

        [TestMethod]
        public void Recusa_arquivo_maior_que_o_limite_configurado()
        {
            // O conteudo e um PNG legitimo; a unica coisa errada e o tamanho
            // declarado, um byte acima do limite do duble (2 MB). O limite de
            // verdade mora na configuracao - este teste prova que o Salvar o
            // consulta, e nao que "2 MB" esta certo.
            var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01 };

            try
            {
                _armazenamento.Salvar(new ArquivoParaUpload
                {
                    NomeOriginal = "grande.png",
                    TipoDeConteudo = "image/png",
                    TamanhoEmBytes = 2 * 1024 * 1024 + 1,
                    Conteudo = new MemoryStream(bytes)
                }, Pasta);

                Assert.Fail("Deveria ter recusado: o arquivo excede o limite configurado.");
            }
            catch (ExcecaoDeDominio excecao)
            {
                StringAssert.Contains(excecao.Message, "tamanho maximo");
            }
        }

        [TestMethod]
        public void Recusa_extensao_fora_da_lista_na_gravacao()
        {
            // Lista de PERMISSAO: .exe nem chega a ter os magic bytes conferidos.
            // Repare que o conteudo e um PNG valido - a recusa e pela extensao.
            var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01 };

            try
            {
                _armazenamento.Salvar(new ArquivoParaUpload
                {
                    NomeOriginal = "foto.exe",
                    TipoDeConteudo = "image/png",
                    TamanhoEmBytes = bytes.Length,
                    Conteudo = new MemoryStream(bytes)
                }, Pasta);

                Assert.Fail("Deveria ter recusado: .exe nao esta na lista de permissao.");
            }
            catch (ExcecaoDeDominio excecao)
            {
                StringAssert.Contains(excecao.Message, "nao permitido");
            }
        }

        [TestMethod]
        public void Recusa_webp_que_e_so_um_container_riff_de_outro_formato()
        {
            // "RIFF" abre .wav e .avi tambem; o que diz "WebP" sao os bytes 8-11.
            // Este .wav renomeado ja passou pela defesa de magic bytes quando ela
            // conferia apenas os 4 primeiros bytes.
            var wav = new byte[] { 0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00,
                                   0x57, 0x41, 0x56, 0x45, 0x66, 0x6D, 0x74, 0x20 }; // RIFF....WAVEfmt

            try
            {
                _armazenamento.Salvar(new ArquivoParaUpload
                {
                    NomeOriginal = "som.webp",
                    TipoDeConteudo = "image/webp",
                    TamanhoEmBytes = wav.Length,
                    Conteudo = new MemoryStream(wav)
                }, Pasta);

                Assert.Fail("Deveria ter recusado: RIFF sem 'WEBP' nao e uma imagem WebP.");
            }
            catch (ExcecaoDeDominio)
            {
                // esperado
            }
        }

        // ====================================================================
        // APOIO
        // ====================================================================

        private string SalvarPngValido(string nomeOriginal = "foto.png")
        {
            // Assinatura real de PNG seguida de bytes quaisquer.
            var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01 };
            var conteudo = new MemoryStream(bytes);

            return _armazenamento.Salvar(new ArquivoParaUpload
            {
                NomeOriginal = nomeOriginal,
                // De proposito um tipo MENTIROSO: quem serve o arquivo nao pode
                // confiar neste campo.
                TipoDeConteudo = "text/html",
                TamanhoEmBytes = bytes.Length,
                Conteudo = conteudo
            }, Pasta);
        }

        /// <summary>
        /// Cria um arquivo FORA da pasta de uploads e devolve o caminho completo.
        /// E o "segredo" que as tentativas de path traversal tentam alcancar.
        /// </summary>
        private string CriarArquivoSensivelForaDaPasta()
        {
            var caminho = Path.Combine(_pastaRaiz, "segredo.jpg");
            File.WriteAllText(caminho, "conteudo que nao deve vazar");
            return caminho;
        }

        private class ConfiguracaoFalsaDeUpload : IConfiguracaoDaAplicacao
        {
            public bool AmbienteDeDesenvolvimento { get { return true; } }
            public string NomeDaAplicacao { get { return "Testes"; } }
            public string UrlBase { get { return "http://localhost"; } }
            public string RemetenteDeEmail { get { return "testes@local"; } }
            public string NomeDoRemetenteDeEmail { get { return "Testes"; } }
            public byte[] ChaveSecretaDeCodigos { get { return Encoding.UTF8.GetBytes(new string('k', 32)); } }
            public byte[] ChaveSecretaDeJwt { get { return Encoding.UTF8.GetBytes(new string('j', 32)); } }
            public byte[] ChaveSecretaDeLinks { get { return Encoding.UTF8.GetBytes(new string('l', 32)); } }
            public string EmissorDeJwt { get { return "testes"; } }
            public string AudienciaDeJwt { get { return "testes"; } }
            public TimeSpan DuracaoDoTokenJwt { get { return TimeSpan.FromMinutes(30); } }
            public int LimiteDeCodigosPorJanela { get { return 5; } }
            public int TamanhoMaximoDeUploadEmBytes { get { return 2 * 1024 * 1024; } }
            public TimeSpan ValidadeDeLinkDeArquivo { get { return TimeSpan.FromMinutes(60); } }
        }

        private class LogQueNaoFazNada : ILogAplicacao
        {
            public void Informacao(string mensagem, params object[] parametros) { }
            public void Aviso(string mensagem, params object[] parametros) { }
            public void Erro(Exception excecao, string mensagem, params object[] parametros) { }
            public void Seguranca(string mensagem, params object[] parametros) { }
        }
    }
}
