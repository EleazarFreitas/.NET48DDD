using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Seguranca;

namespace GestaoPedidos.Infrastructure.Arquivos
{
    /// <summary>
    /// Armazenamento de uploads em disco.
    ///
    /// ===================================================================
    /// UPLOAD É UM DOS PONTOS MAIS PERIGOSOS DE QUALQUER APLICACAO WEB.
    /// Leia esta classe inteira antes de mexer em qualquer coisa de upload.
    ///
    /// O que um atacante tenta fazer com um formulario de upload:
    ///   1. enviar "virus.aspx" e depois acessa-lo pelo navegador, fazendo o
    ///      servidor EXECUTAR o codigo dele;
    ///   2. enviar "..\..\Web.config" para sobrescrever um arquivo do sistema
    ///      (path traversal);
    ///   3. enviar um arquivo de 10 GB para encher o disco (negacao de servico);
    ///   4. renomear "virus.exe" para "foto.jpg" e enganar a validacao de extensao.
    ///
    /// As quatro defesas correspondentes estao implementadas abaixo, cada uma
    /// marcada com DEFESA 1..4.
    /// ===================================================================
    /// </summary>
    public class ArmazenamentoLocalDeArquivos : IArmazenamentoDeArquivos
    {
        /// <summary>
        /// DEFESA 1 - LISTA DE PERMISSAO (allow list), nunca lista de bloqueio.
        ///
        /// O instinto de iniciante é bloquear o que é perigoso (.exe, .aspx...).
        /// Isso NAO funciona: é impossivel listar tudo que é perigoso, e basta
        /// esquecer uma extensao (.ashx, .config, .cshtml, .svc) para abrir a
        /// porta. Aqui invertemos: so entra o que esta nesta lista.
        /// </summary>
        private static readonly string[] ExtensoesPermitidas = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

        /// <summary>
        /// DEFESA 4 - ASSINATURA DO ARQUIVO ("magic bytes").
        ///
        /// A extensao é apenas parte do nome: qualquer um renomeia "virus.exe"
        /// para "foto.jpg". Os primeiros bytes, porem, identificam o formato de
        /// verdade. Aqui conferimos se o conteudo REALMENTE é uma imagem.
        ///
        /// Cada assinatura é uma lista de (posicao, bytes esperados). Quase todas
        /// comecam no byte 0; o WebP é a excecao que justifica o formato: ele é
        /// um container RIFF ("RIFF" + 4 bytes de tamanho + "WEBP"), e "RIFF"
        /// sozinho tambem abre .wav e .avi. Conferir so os 4 primeiros bytes
        /// deixaria um .wav renomeado passar como imagem - este codigo ja teve
        /// exatamente esse furo.
        /// </summary>
        private static readonly Dictionary<string, Assinatura[]> AssinaturasPorExtensao =
            new Dictionary<string, Assinatura[]>(StringComparer.OrdinalIgnoreCase)
            {
                { ".jpg",  new[] { new Assinatura(0, 0xFF, 0xD8, 0xFF) } },
                { ".jpeg", new[] { new Assinatura(0, 0xFF, 0xD8, 0xFF) } },
                { ".png",  new[] { new Assinatura(0, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A) } },
                { ".gif",  new[] { new Assinatura(0, 0x47, 0x49, 0x46, 0x38) } },            // "GIF8"
                { ".webp", new[] { new Assinatura(0, 0x52, 0x49, 0x46, 0x46),                // "RIFF"
                                   new Assinatura(8, 0x57, 0x45, 0x42, 0x50) } }             // "WEBP"
            };

        /// <summary>
        /// Um trecho de bytes esperado em uma posicao fixa do arquivo. Para uma
        /// extensao, TODAS as assinaturas listadas precisam bater.
        /// </summary>
        private sealed class Assinatura
        {
            public Assinatura(int posicao, params byte[] bytes)
            {
                Posicao = posicao;
                Bytes = bytes;
            }

            public int Posicao { get; private set; }
            public byte[] Bytes { get; private set; }
        }

        /// <summary>
        /// Quantos bytes do inicio do arquivo precisam ser lidos para conferir a
        /// assinatura mais longa (WebP: posicao 8 + 4 bytes = 12).
        /// </summary>
        private const int TamanhoDoCabecalho = 12;

        private readonly string _pastaRaiz;
        private readonly string _urlBase;
        private readonly IConfiguracaoDaAplicacao _configuracao;
        private readonly ILogAplicacao _log;

        public ArmazenamentoLocalDeArquivos(string pastaRaiz, string urlBase,
                                            IConfiguracaoDaAplicacao configuracao,
                                            ILogAplicacao log)
        {
            _pastaRaiz = pastaRaiz;
            _urlBase = urlBase.TrimEnd('/');
            _configuracao = configuracao;
            _log = log;
        }

        public string Salvar(ArquivoParaUpload arquivo, string pasta)
        {
            if (arquivo == null || arquivo.Conteudo == null)
                throw new ExcecaoDeDominio("Nenhum arquivo foi enviado.");

            // DEFESA 3 - LIMITE DE TAMANHO.
            //
            // Existe tambem um limite no Web.config (maxRequestLength /
            // maxAllowedContentLength), que barra a requisicao ANTES de chegar
            // aqui. Este segundo limite protege os outros caminhos de entrada
            // (API, importacao) e deixa a regra visivel no codigo.
            if (arquivo.TamanhoEmBytes <= 0)
                throw new ExcecaoDeDominio("O arquivo enviado esta vazio.");

            if (arquivo.TamanhoEmBytes > _configuracao.TamanhoMaximoDeUploadEmBytes)
                throw new ExcecaoDeDominio(string.Format(
                    "O arquivo excede o tamanho maximo de {0} MB.",
                    _configuracao.TamanhoMaximoDeUploadEmBytes / (1024 * 1024)));

            // Path.GetExtension em cima do nome recebido serve APENAS para
            // descobrir a extensao - o nome em si sera descartado logo abaixo.
            var extensao = (Path.GetExtension(arquivo.NomeOriginal) ?? string.Empty).ToLowerInvariant();

            if (!ExtensoesPermitidas.Contains(extensao))
                throw new ExcecaoDeDominio(string.Format(
                    "Tipo de arquivo nao permitido. Envie uma imagem ({0}).",
                    string.Join(", ", ExtensoesPermitidas)));

            if (!ConteudoCorrespondeAExtensao(arquivo.Conteudo, extensao))
            {
                _log.Aviso("Upload recusado: conteudo nao corresponde a extensao {Extensao}.", extensao);

                throw new ExcecaoDeDominio(
                    "O conteudo do arquivo nao corresponde a uma imagem valida.");
            }

            // DEFESA 2 - IGNORAR COMPLETAMENTE O NOME ENVIADO PELO NAVEGADOR.
            //
            // O nome do arquivo é dado do usuario, e dado do usuario nunca vira
            // caminho no servidor. Gerando um GUID resolvemos de uma vez:
            //   - path traversal ("..\..\Web.config") - nao ha nome do usuario;
            //   - colisao de nomes (dois usuarios enviam "foto.jpg");
            //   - vazamento de informacao (nomes de arquivo revelam dados).
            var nomeGerado = Guid.NewGuid().ToString("N") + extensao;

            var pastaCompleta = Path.Combine(_pastaRaiz, pasta);

            if (!Directory.Exists(pastaCompleta))
                Directory.CreateDirectory(pastaCompleta);

            var caminhoFinal = Path.Combine(pastaCompleta, nomeGerado);

            // Conferencia final: mesmo com o GUID, validamos que o caminho
            // resolvido continua DENTRO da pasta prevista. É barato e protege
            // contra qualquer engano futuro em que "pasta" venha de outro lugar.
            GarantirQueCaminhoEstaDentroDaRaiz(caminhoFinal);

            arquivo.Conteudo.Position = 0;

            using (var destino = new FileStream(caminhoFinal, FileMode.Create, FileAccess.Write))
            {
                arquivo.Conteudo.CopyTo(destino);
            }

            _log.Informacao("Arquivo salvo. Pasta={Pasta} Nome={Nome}", pasta, nomeGerado);

            // Devolvemos so o NOME. O banco nunca guarda caminho de disco.
            return nomeGerado;
        }

        public void Remover(string nomeDoArquivo, string pasta)
        {
            if (string.IsNullOrWhiteSpace(nomeDoArquivo)) return;

            // Mesmo vindo do nosso banco, tratamos o valor como suspeito:
            // GetFileName descarta qualquer componente de diretorio que tenha
            // entrado ali. "Confie, mas verifique" - especialmente em exclusao.
            var nomeSeguro = Path.GetFileName(nomeDoArquivo);

            var caminho = Path.Combine(_pastaRaiz, pasta, nomeSeguro);

            GarantirQueCaminhoEstaDentroDaRaiz(caminho);

            try
            {
                if (File.Exists(caminho)) File.Delete(caminho);
            }
            catch (IOException excecao)
            {
                // Arquivo em uso ou permissao negada. Aqui NAO relancamos, e este
                // é um dos poucos casos em que engolir é correto - mas repare que
                // registramos em log, entao nada some em silencio.
                //
                // O motivo: esta remocao é sempre secundaria (apagar a imagem
                // ANTIGA depois de trocar por uma nova). Derrubar a operacao de
                // negocio por causa de um arquivo orfao seria pior para o usuario
                // que deixar um arquivo sobrando no disco.
                _log.Aviso("Nao foi possivel remover o arquivo {Nome}: {Erro}", nomeSeguro, excecao.Message);
            }
        }

        /// <summary>
        /// Monta a URL publica do arquivo a partir da urlBase recebida no
        /// construtor (hoje "/arquivos", definida em
        /// Web/App_Start/ConfiguracaoDeDependencias.cs).
        ///
        /// Quem atende essa URL é o ArquivosController do projeto Web, pela rota
        /// "arquivos/{pasta}/{nome}" registrada em App_Start/RouteConfig.cs.
        /// Os arquivos NAO sao servidos direto do disco: eles ficam em App_Data,
        /// que o ASP.NET bloqueia de proposito. Veja o metodo Abrir abaixo.
        ///
        /// Repare que a URL nao contem caminho de disco nenhum - so a pasta
        /// logica e o nome gerado. Trocar disco por storage em nuvem mudaria
        /// esta linha e mais nada.
        /// </summary>
        public string ObterUrlPublica(string nomeDoArquivo, string pasta)
        {
            if (string.IsNullOrWhiteSpace(nomeDoArquivo)) return null;

            return string.Format("{0}/{1}/{2}", _urlBase, pasta, Path.GetFileName(nomeDoArquivo));
        }

        /// <summary>
        /// URL ASSINADA E TEMPORARIA - funciona SEM sessao, por tempo limitado.
        ///
        /// === QUANDO USAR ESTA, E NAO ObterUrlPublica? ===
        ///
        /// ObterUrlPublica devolve a URL normal, que passa por [Authorize]: é a
        /// que as TELAS usam, porque quem esta na tela tem cookie de sessao.
        ///
        /// Esta aqui serve para quando NAO existe sessao do outro lado:
        ///   - imagem dentro do corpo de um e-mail;
        ///   - link enviado a um sistema externo;
        ///   - qualquer consumidor que nao seja o navegador do usuario logado.
        ///
        /// A validade curta é proposital. Assinatura nao é revogavel: enquanto o
        /// prazo nao vencer, quem tiver o link entra. Emitir com 30 dias de
        /// validade seria, na pratica, publicar o arquivo.
        ///
        /// A matematica esta em Domain/Seguranca/AssinaturaDeLinkTemporario.cs -
        /// leia o comentario de la antes de usar isto em qualquer outro lugar.
        /// </summary>
        public string ObterUrlAssinada(string nomeDoArquivo, string pasta, TimeSpan validade)
        {
            if (string.IsNullOrWhiteSpace(nomeDoArquivo)) return null;

            var nome = Path.GetFileName(nomeDoArquivo);
            var expiraEmUtc = DateTime.UtcNow.Add(validade);

            var assinatura = AssinaturaDeLinkTemporario.Gerar(
                pasta, nome, expiraEmUtc, _configuracao.ChaveSecretaDeLinks);

            // === A URL ASSINADA É ABSOLUTA; A PUBLICA É RELATIVA ===
            //
            // ObterUrlPublica devolve "/arquivos/produtos/x.jpg" porque ela vai
            // para um <img> dentro do proprio site - o navegador completa o
            // resto sozinho, e uma URL relativa continua correta se a aplicacao
            // mudar de dominio.
            //
            // Esta aqui é o contrario: ela sera aberta FORA do site (um cliente
            // de e-mail, uma conversa, outro sistema), onde "/arquivos/..." nao
            // significa nada. Por isso prefixamos Aplicacao:UrlBase.
            //
            // É o tipo de detalhe que so aparece quando o link é realmente
            // enviado para fora - e ai a imagem chega quebrada sem nenhum erro
            // no log do servidor, porque a requisicao nunca chegou nele.
            return string.Format("{0}{1}/{2}/{3}?expira={4}&assinatura={5}",
                _configuracao.UrlBase, _urlBase, pasta, nome,
                AssinaturaDeLinkTemporario.ParaUnix(expiraEmUtc),
                Uri.EscapeDataString(assinatura));
        }

        /// <summary>
        /// Confere a assinatura de um link temporario.
        ///
        /// Fica AQUI, e nao no Controller, pelo mesmo motivo que a validacao de
        /// nome de arquivo fica aqui: quem serve o arquivo e quem valida o acesso
        /// a ele precisam concordar, e duas copias da mesma regra divergem.
        /// O Controller so pergunta "posso?" e responde 404 quando a resposta é
        /// nao - sem distinguir o motivo.
        /// </summary>
        public bool AssinaturaEhValida(string nomeDoArquivo, string pasta,
                                       string expiraEmUnix, string assinatura)
        {
            if (string.IsNullOrWhiteSpace(nomeDoArquivo)) return false;
            if (string.IsNullOrWhiteSpace(pasta)) return false;

            return AssinaturaDeLinkTemporario.Conferir(
                pasta, Path.GetFileName(nomeDoArquivo), expiraEmUnix, assinatura,
                _configuracao.ChaveSecretaDeLinks, DateTime.UtcNow);
        }

        /// <summary>
        /// Abre o arquivo para leitura. Devolve null se ele nao existir.
        ///
        /// ===================================================================
        /// ESTE METODO RECEBE NOME DE ARQUIVO VINDO DA URL.
        /// Trate cada linha como se um atacante estivesse do outro lado - porque
        /// pode estar. As defesas sao as MESMAS da gravacao, e de proposito:
        /// quem escreve e quem le precisam concordar sobre o que é aceitavel.
        /// ===================================================================
        /// </summary>
        public ArquivoArmazenado Abrir(string nomeDoArquivo, string pasta)
        {
            if (string.IsNullOrWhiteSpace(nomeDoArquivo)) return null;
            if (string.IsNullOrWhiteSpace(pasta)) return null;

            // DEFESA A - DESCARTAR QUALQUER COMPONENTE DE DIRETORIO.
            //
            // GetFileName("../../Web.config") devolve "Web.config"; de
            // "..%2f..%2fWeb.config" ja decodificado, idem. O nome deixa de
            // poder navegar para fora, independentemente do que veio na URL.
            var nomeSeguro = Path.GetFileName(nomeDoArquivo);

            if (nomeSeguro != nomeDoArquivo) return null;

            // DEFESA B - A PASTA TAMBEM VEM DA URL, entao tambem é validada.
            // Sem isto, "/arquivos/../../App_Data/" seria uma tentativa valida.
            if (Path.GetFileName(pasta) != pasta) return null;

            // DEFESA C - LISTA DE PERMISSAO DE EXTENSAO, a mesma da gravacao.
            //
            // Mesmo que alguem consiga colocar um arquivo estranho na pasta por
            // outro caminho, ele nao sai por aqui. Servir é tao sensivel quanto
            // receber: um .config ou .cs devolvido ao navegador vaza o sistema.
            var extensao = (Path.GetExtension(nomeSeguro) ?? string.Empty).ToLowerInvariant();

            if (!ExtensoesPermitidas.Contains(extensao)) return null;

            var caminho = Path.Combine(_pastaRaiz, pasta, nomeSeguro);

            // DEFESA D - CONFERENCIA FINAL DO CAMINHO RESOLVIDO.
            //
            // As defesas acima ja deveriam bastar. Esta existe porque em
            // seguranca de arquivo o custo de uma verificacao a mais é uma
            // linha, e o custo de uma brecha é o servidor inteiro.
            GarantirQueCaminhoEstaDentroDaRaiz(caminho);

            // "Nao existe" nao é erro: é 404. Note que respondemos igual para
            // arquivo inexistente e para nome recusado pelas defesas acima -
            // assim ninguem descobre, pela diferenca de resposta, o que existe
            // no disco do servidor.
            if (!File.Exists(caminho)) return null;

            return new ArquivoArmazenado
            {
                Conteudo = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.Read),
                TipoDeConteudo = TipoDeConteudoDe(extensao)
            };
        }

        /// <summary>
        /// Tipo MIME a partir da extensao - nunca do que o navegador informou
        /// no upload.
        ///
        /// Junto com o cabecalho X-Content-Type-Options: nosniff (Web.config),
        /// isto impede que um arquivo seja interpretado pelo navegador como algo
        /// diferente do que declaramos.
        /// </summary>
        private static string TipoDeConteudoDe(string extensao)
        {
            switch (extensao)
            {
                case ".png": return "image/png";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                default: return "image/jpeg";   // .jpg e .jpeg
            }
        }

        private static bool ConteudoCorrespondeAExtensao(Stream conteudo, string extensao)
        {
            Assinatura[] assinaturas;
            if (!AssinaturasPorExtensao.TryGetValue(extensao, out assinaturas)) return false;

            if (!conteudo.CanSeek) return false;

            conteudo.Position = 0;

            var cabecalho = new byte[TamanhoDoCabecalho];
            var lidos = conteudo.Read(cabecalho, 0, cabecalho.Length);

            // Devolvemos o stream ao inicio: quem chamou ainda vai grava-lo, e um
            // stream posicionado no meio gravaria o arquivo truncado. Esquecer
            // isto gera imagens corrompidas sem nenhuma mensagem de erro.
            conteudo.Position = 0;

            // Todas as assinaturas da extensao precisam bater, cada uma na sua
            // posicao. Um arquivo menor que a assinatura nao é a imagem que diz ser.
            return assinaturas.All(assinatura =>
                assinatura.Posicao + assinatura.Bytes.Length <= lidos &&
                !assinatura.Bytes.Where((b, i) => cabecalho[assinatura.Posicao + i] != b).Any());
        }

        private void GarantirQueCaminhoEstaDentroDaRaiz(string caminho)
        {
            // GetFullPath normaliza o caminho: resolve "..", ".", barras
            // repetidas e caminho relativo, revelando para onde a string aponta.
            // Comparar strings sem normalizar antes e inutil.
            //
            // O que ele NAO faz: seguir links simbolicos ou junctions. Isso é
            // resolvido pelo sistema de arquivos ao abrir, nao pela string - e
            // nao é um problema aqui porque a pasta de uploads é nossa e nao
            // contem links criados por usuario (os nomes sao GUIDs gerados por
            // este proprio codigo).
            //
            // Comparamos com a barra final INCLUIDA. Sem ela, a raiz "C:\Uploads"
            // aceitaria "C:\Uploads2\qualquer-coisa" como se estivesse dentro -
            // o erro classico de StartsWith em caminho.
            var raizResolvida = Path.GetFullPath(_pastaRaiz)
                                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                                + Path.DirectorySeparatorChar;
            var caminhoResolvido = Path.GetFullPath(caminho);

            if (!caminhoResolvido.StartsWith(raizResolvida, StringComparison.OrdinalIgnoreCase))
            {
                _log.Aviso("Tentativa de acesso a caminho fora da pasta de uploads foi bloqueada.");
                throw new ExcecaoDeDominio("Caminho de arquivo invalido.");
            }
        }
    }
}
