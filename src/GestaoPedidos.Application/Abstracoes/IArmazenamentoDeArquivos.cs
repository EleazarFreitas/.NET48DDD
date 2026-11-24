using System;
using System.IO;

namespace GestaoPedidos.Application.Abstracoes
{
    /// <summary>
    /// Arquivo recebido em um upload.
    ///
    /// Note que NAO é o HttpPostedFileBase do ASP.NET. Se fosse, a camada
    /// Application passaria a depender de System.Web e ficaria impossivel de
    /// testar fora de uma requisicao HTTP. O Controller converte o tipo da Web
    /// para este tipo neutro na fronteira - essa é a funcao de uma fronteira.
    /// </summary>
    public class ArquivoParaUpload
    {
        public string NomeOriginal { get; set; }
        public string TipoDeConteudo { get; set; }
        public long TamanhoEmBytes { get; set; }
        public Stream Conteudo { get; set; }
    }

    /// <summary>
    /// Arquivo lido de volta do armazenamento, pronto para ser enviado ao
    /// navegador.
    ///
    /// O TipoDeConteudo vem de CA, e nao do que o navegador informou no upload:
    /// o cabecalho Content-Type enviado pelo cliente é dado do usuario e pode
    /// mentir. Deduzir a partir da extensao - que por sua vez ja passou pela
    /// lista de permissao e pela conferencia de magic bytes na gravacao - é o
    /// unico caminho em que confiamos.
    /// </summary>
    public class ArquivoArmazenado
    {
        public Stream Conteudo { get; set; }
        public string TipoDeConteudo { get; set; }
    }

    /// <summary>
    /// Armazenamento de arquivos enviados pelos usuarios (imagens de produto,
    /// avatar do usuario).
    ///
    /// Por que abstrair? Porque a implementacao muda conforme o ambiente:
    /// hoje grava em disco (pasta App_Data), e num servidor com varias instancias
    /// isso teria que virar um storage compartilhado. O codigo que CHAMA nao muda.
    ///
    /// A implementacao concreta
    /// (Infrastructure/Arquivos/ArmazenamentoLocalDeArquivos.cs)
    /// concentra as protecoes de upload seguro:
    ///   - so aceita extensoes de imagem em lista de permissao;
    ///   - confere os "magic bytes" do arquivo, nao so a extensao;
    ///   - IGNORA o nome enviado pelo navegador e gera um nome novo (GUID);
    ///   - limita o tamanho.
    /// Esses cuidados estao explicados la, junto do codigo que os aplica.
    /// </summary>
    public interface IArmazenamentoDeArquivos
    {
        /// <summary>
        /// Salva o arquivo e devolve o NOME gerado (nunca o caminho completo).
        /// Lanca ExcecaoDeDominio quando o arquivo é recusado por regra de seguranca.
        /// </summary>
        string Salvar(ArquivoParaUpload arquivo, string pasta);

        void Remover(string nomeDoArquivo, string pasta);

        /// <summary>
        /// URL para exibir o arquivo em uma tag img DENTRO DO SISTEMA.
        ///
        /// Ela passa por ArquivosController, que exige sessao (a checagem é feita
        /// dentro da action, nao com [Authorize] na classe) - ou seja, so
        /// funciona para quem esta logado. Para e-mail e consumidores externos,
        /// use ObterUrlAssinada.
        /// </summary>
        string ObterUrlPublica(string nomeDoArquivo, string pasta);

        /// <summary>
        /// URL que funciona SEM sessao, valida pelo tempo informado.
        ///
        /// === POR QUE ISTO EXISTE ===
        /// As imagens ficam em App_Data e so sao servidas por um Controller que
        /// exige sessao. Isso protege dado pessoal (um avatar é dado pessoal),
        /// mas impede usar a imagem em um e-mail: o cliente de e-mail nao tem
        /// cookie de sessao, e a imagem chega quebrada.
        ///
        /// A resposta preguicosa seria tirar a exigencia de sessao e abrir a
        /// pasta inteira. Esta é a resposta certa: um link que prova, sozinho, que o
        /// servidor o autorizou - para UM arquivo e por POUCO tempo.
        ///
        /// Como é feito (HMAC sobre pasta+nome+validade) e quais sao os limites
        /// do mecanismo estao em Domain/Seguranca/AssinaturaDeLinkTemporario.cs.
        /// </summary>
        string ObterUrlAssinada(string nomeDoArquivo, string pasta, TimeSpan validade);

        /// <summary>
        /// Confere a assinatura recebida na query string de um link temporario.
        /// Devolve false para assinatura invalida, link expirado ou parametro
        /// ausente - sem distinguir o motivo, porque quem chama responde o mesmo
        /// 404 para todos os casos.
        /// </summary>
        bool AssinaturaEhValida(string nomeDoArquivo, string pasta,
                                string expiraEmUnix, string assinatura);

        /// <summary>
        /// Abre o arquivo para leitura, ou devolve null se ele nao existir.
        ///
        /// POR QUE ESTE METODO PRECISA EXISTIR?
        /// Porque os arquivos ficam em App_Data, que o ASP.NET bloqueia para
        /// acesso HTTP direto - de proposito, para ninguem baixar o banco de
        /// dados nem arquivos internos. Entao alguem precisa LER o arquivo e
        /// devolver o conteudo: é o ArquivosController, e este é o metodo que
        /// ele usa.
        ///
        /// O metodo devolve null (em vez de lancar) quando o arquivo nao existe,
        /// porque "nao existe" é uma resposta normal para quem serve arquivo:
        /// vira 404. Excecao fica para o que é anormal - nome invalido, extensao
        /// fora da lista, caminho tentando escapar da pasta.
        ///
        /// >>> QUEM CHAMA NAO PRECISA (E NAO DEVE) VALIDAR O NOME. <<<
        /// A implementacao trata o nome como dado hostil: descarta componentes
        /// de diretorio, confere a extensao contra a lista de permissao e
        /// verifica o caminho resolvido. Colocar essa validacao tambem no
        /// Controller espalharia a regra - e um dia as duas copias divergiriam.
        ///
        /// O chamador é responsavel por fechar o Stream devolvido.
        /// </summary>
        ArquivoArmazenado Abrir(string nomeDoArquivo, string pasta);
    }
}
