using System.Linq;
using System.Web.Mvc;
using GestaoPedidos.Application.Abstracoes;
using GestaoPedidos.Application.Produtos;

namespace GestaoPedidos.Web.Controllers
{
    /// <summary>
    /// ============================================================================
    /// SERVE OS ARQUIVOS ENVIADOS PELOS USUARIOS (imagens de produto e avatares)
    /// ============================================================================
    ///
    /// === POR QUE ISTO PRECISA DE UM CONTROLLER? ===
    ///
    /// Os uploads sao gravados em ~/App_Data/Uploads. O ASP.NET BLOQUEIA acesso
    /// HTTP direto a App_Data, e isso e uma protecao que voce NAO quer desligar:
    /// e ela que impede baixarem o banco de dados, logs e e-mails que tambem
    /// moram ali.
    ///
    /// A alternativa preguicosa seria mover os uploads para uma pasta publica
    /// (ex.: ~/Uploads) e deixar o IIS servir. Nao fizemos, e vale entender o
    /// motivo: numa pasta publica, TODO arquivo que chegar ali fica acessivel -
    /// inclusive um que entre por um bug futuro. E o IIS serviria o arquivo sem
    /// passar por [Authorize], sem conferir extensao e sem nenhum log nosso.
    ///
    /// Com um Controller no meio, cada leitura passa por autorizacao, validacao
    /// e pelas mesmas defesas da gravacao. O custo e uma classe pequena.
    ///
    /// === DUAS FORMAS DE PROVAR QUE VOCE PODE VER O ARQUIVO ===
    ///
    ///   1. TER SESSAO. E o caso das telas do sistema: o cookie de autenticacao
    ///      chega junto com a requisicao da tag img.
    ///
    ///   2. APRESENTAR UM LINK ASSINADO. A URL traz "expira" e "assinatura", e o
    ///      servidor recalcula o HMAC para conferir. E o caso das imagens dentro
    ///      de um e-mail, onde nao existe sessao nenhuma.
    ///
    /// O que NAO existe e uma terceira forma. Sem sessao e sem assinatura
    /// valida, a resposta e 404 - e o nome do arquivo ser um GUID dificil de
    /// adivinhar NAO conta como protecao. Isso se chama "seguranca por
    /// obscuridade", e nao e seguranca: a URL vaza pelo historico, pelo
    /// cabecalho Referer, por um print de tela.
    ///
    /// >>> REPARE QUE O [Authorize] NAO ESTA NA CLASSE. <<<
    /// Ele nao pode estar: um filtro de classe roda ANTES da action e recusaria
    /// o link assinado sem nem olhar para a assinatura. A autorizacao aqui e
    /// feita DENTRO da action, porque ela tem duas portas validas.
    ///
    /// Esse e um caso legitimo de fugir do padrao "proteja na classe". Ele exige
    /// cuidado: ao criar uma action nova neste Controller, a protecao NAO vem de
    /// graca - voce precisa escreve-la. Por isso a decisao esta documentada aqui
    /// em cima, e nao escondida.
    ///
    /// === ONDE ESTAO AS VALIDACOES DE SEGURANCA? ===
    ///
    /// A validacao do NOME do arquivo (path traversal, extensao, caminho
    /// resolvido) esta em ArmazenamentoLocalDeArquivos.Abrir, junto das defesas
    /// de gravacao. Aqui validamos apenas a PASTA, porque a lista de pastas
    /// validas e uma decisao da aplicacao, nao do armazenamento.
    /// </summary>
    public class ArquivosController : Controller
    {
        /// <summary>
        /// Lista de permissao das pastas que podem ser servidas.
        ///
        /// Repare que sao as MESMAS constantes usadas na gravacao - e nao
        /// strings soltas repetidas aqui. Se alguem renomear a pasta de avatares
        /// e esquecer deste arquivo, o projeto nao compila, em vez de quebrar em
        /// producao.
        ///
        /// A rota tambem restringe a pasta (RouteConfig.cs). Sao duas barreiras
        /// de proposito: a rota barra cedo e barato; esta aqui e a que vale,
        /// porque continua valendo se alguem mudar a rota depois.
        /// </summary>
        private static readonly string[] PastasPermitidas =
        {
            ProdutoAppServico.PastaDeImagens,
            PerfilController.PastaDeAvatares
        };

        private readonly IArmazenamentoDeArquivos _arquivos;

        public ArquivosController(IArmazenamentoDeArquivos arquivos)
        {
            _arquivos = arquivos;
        }

        /// <summary>
        /// GET /arquivos/{pasta}/{nome}
        /// GET /arquivos/{pasta}/{nome}?expira={unix}&amp;assinatura={hmac}
        ///
        /// Exemplo: /arquivos/produtos/3f2b1a....jpg
        ///
        /// Respostas:
        ///   200 - a imagem
        ///   404 - qualquer recusa
        ///
        /// >>> TODOS OS CASOS DE RECUSA DEVOLVEM O MESMO 404, DE PROPOSITO. <<<
        ///
        /// Pasta fora da lista, nome recusado, arquivo inexistente, assinatura
        /// adulterada, link expirado, sem sessao: um 404 para tudo.
        ///
        /// Responder "pasta invalida" para um caso, "link expirado" para outro e
        /// "nao autenticado" para um terceiro entrega a quem sonda o servidor um
        /// mapa do mecanismo - e confirma quais arquivos existem. Uma resposta
        /// so nao conta nada.
        ///
        /// Repare que nem sequer redirecionamos para o login quando nao ha
        /// sessao. Redirecionar ja seria uma informacao ("este arquivo existe,
        /// faca login") e, em uma tag img, produziria o HTML da tela de login
        /// no lugar da imagem - que e pior do que uma imagem quebrada.
        /// </summary>
        [HttpGet]
        public ActionResult Obter(string pasta, string nome, string expira, string assinatura)
        {
            if (!PastasPermitidas.Contains(pasta)) return HttpNotFound();

            if (!PodeVer(pasta, nome, expira, assinatura)) return HttpNotFound();

            var arquivo = _arquivos.Abrir(nome, pasta);

            if (arquivo == null) return HttpNotFound();

            // File(Stream, ...) assume a posse do stream: o ASP.NET o fecha
            // depois de escrever a resposta. Por isso NAO ha "using" aqui -
            // fechar o stream antes do envio produziria uma imagem truncada,
            // ou um ObjectDisposedException dificil de relacionar com a causa.
            return File(arquivo.Conteudo, arquivo.TipoDeConteudo);
        }

        /// <summary>
        /// As duas portas de autorizacao, nesta ordem.
        ///
        /// A SESSAO E CONFERIDA PRIMEIRO porque e o caminho de 99% das
        /// requisicoes (as telas do sistema) e nao custa nada. So quem nao tem
        /// sessao paga o calculo do HMAC - o que, de quebra, evita que um
        /// atacante sem sessao force o servidor a calcular assinaturas em massa.
        ///
        /// Metodo privado e nao um filtro: um filtro precisaria dos parametros
        /// da rota e da configuracao, e ficaria mais longo que estas seis
        /// linhas. Quando a regra e local e pequena, um metodo e mais honesto
        /// que uma abstracao.
        /// </summary>
        private bool PodeVer(string pasta, string nome, string expira, string assinatura)
        {
            if (User != null && User.Identity != null && User.Identity.IsAuthenticated)
                return true;

            return _arquivos.AssinaturaEhValida(nome, pasta, expira, assinatura);
        }
    }
}
