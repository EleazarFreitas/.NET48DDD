using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using GestaoPedidos.Application.Pedidos;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;

namespace GestaoPedidos.Web.Models
{
    /// <summary>
    /// ViewModel do formulário "novo pedido".
    ///
    /// === POR QUE ESTE ARQUIVO PRECISOU EXISTIR ===
    ///
    /// A tela postava direto no DTO `NovoPedido` da camada Application. Isso
    /// compila, roda e tem dois defeitos concretos:
    ///
    /// 1. O DTO não tem (nem deve ter) `[Required]`. Sem validação, escolher
    ///    "Selecione o cliente..." mandava `ClienteId = 0` para o servidor, o
    ///    caso de uso não achava o cliente 0 e o usuário levava uma faixa
    ///    vermelha de erro no topo — em vez de "Selecione o cliente" em
    ///    vermelho, embaixo do campo, que é o que a tela sabe fazer.
    ///
    /// 2. `ModelState.IsValid` ficava sempre true, então o `if` que protege a
    ///    action virava decoração. Um `if` que nunca é falso é pior que nenhum:
    ///    ele passa a impressão de que alguém está checando.
    ///
    /// Colocar `[Required]` no DTO resolveria o sintoma e criaria outro
    /// problema: `DataAnnotations` é vocabulário de TELA ("Informe o cliente"),
    /// e a API — que usa o mesmo caso de uso — não tem tela nem mensagem em
    /// português. Cada fronteira valida com o vocabulário dela.
    ///
    /// Veja o mesmo raciocínio, com mais detalhes, em `ClienteViewModels.cs`.
    /// </summary>
    public class NovoPedidoViewModel : IValidatableObject
    {
        /// <summary>
        /// Range começando em 1 (e não `[Required]`).
        ///
        /// `int` é um tipo de valor: quando o combo vem em branco, ele chega
        /// como 0, não como null — e `[Required]` considera 0 preenchido. Esse
        /// é um dos furos de validação mais comuns do MVC, e o sintoma é
        /// sempre o mesmo: "a validação não pega quando não escolho nada".
        ///
        /// `[Range(1, ...)]` pega, porque 0 está fora da faixa.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "Selecione o cliente do pedido.")]
        [Display(Name = "Cliente")]
        public int ClienteId { get; set; }

        /// <summary>
        /// Preenchido pelo autocomplete apenas para o usuário VER o nome
        /// escolhido. Quem vale é o ClienteId — dois clientes podem ter o
        /// mesmo nome, e adivinhar de quem se trata seria trabalho do servidor.
        /// </summary>
        [Display(Name = "Cliente")]
        public string NomeDoCliente { get; set; }

        [Display(Name = "Entregar no endereço cadastrado do cliente")]
        public bool UsarEnderecoDoCliente { get; set; }

        public EnderecoViewModel Endereco { get; set; }

        public NovoPedidoViewModel()
        {
            UsarEnderecoDoCliente = true;
            Endereco = new EnderecoViewModel();
        }

        /// <summary>
        /// Validação CONDICIONAL: os campos de endereço só são obrigatórios
        /// quando o usuário desmarca "usar o endereço do cliente".
        ///
        /// === POR QUE ISSO NÃO PODE SER FEITO COM [Required]? ===
        /// Porque `[Required]` é estático: ele olha um campo isoladamente e não
        /// enxerga o valor de outro. "Obrigatório SE outro campo for false" é
        /// uma relação entre campos, e `IValidatableObject` é o ponto que o
        /// próprio MVC oferece para isso — roda depois das DataAnnotations,
        /// como parte do mesmo `ModelState.IsValid`.
        ///
        /// A alternativa preguiçosa seria um `if` dentro da action. Aqui a
        /// regra fica junto do modelo que ela descreve, e a action continua com
        /// as mesmas 6 linhas de sempre.
        ///
        /// E note o que NÃO é validado aqui: formato de CEP, UF existente,
        /// tamanho de campo. Isso é regra do Value Object `Endereco`, no
        /// domínio, e continua valendo mesmo para quem não passa por esta tela.
        /// Aqui só checamos "o usuário preencheu?".
        /// </summary>
        public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
        {
            if (UsarEnderecoDoCliente) yield break;

            if (string.IsNullOrWhiteSpace(Endereco.Cep))
                yield return new ValidationResult("Informe o CEP de entrega.", new[] { "Endereco.Cep" });

            if (string.IsNullOrWhiteSpace(Endereco.Logradouro))
                yield return new ValidationResult("Informe o logradouro de entrega.", new[] { "Endereco.Logradouro" });

            if (string.IsNullOrWhiteSpace(Endereco.NumeroDoEndereco))
                yield return new ValidationResult("Informe o número.", new[] { "Endereco.NumeroDoEndereco" });

            if (string.IsNullOrWhiteSpace(Endereco.Bairro))
                yield return new ValidationResult("Informe o bairro.", new[] { "Endereco.Bairro" });

            if (string.IsNullOrWhiteSpace(Endereco.Cidade))
                yield return new ValidationResult("Informe a cidade.", new[] { "Endereco.Cidade" });

            if (string.IsNullOrWhiteSpace(Endereco.Uf))
                yield return new ValidationResult("Informe a UF.", new[] { "Endereco.Uf" });
        }

        public NovoPedido ParaNovoPedido()
        {
            return new NovoPedido
            {
                ClienteId = ClienteId,
                UsarEnderecoDoCliente = UsarEnderecoDoCliente,
                Endereco = Endereco.ParaDadosInformados()
            };
        }
    }

    /// <summary>
    /// Campos de endereço reaproveitados por mais de uma tela de pedido
    /// (criação e alteração de entrega).
    ///
    /// Reaproveitar aqui é seguro porque as duas telas pedem exatamente os
    /// mesmos campos, com os mesmos rótulos. Reaproveitar ViewModel entre telas
    /// que pedem coisas *parecidas* é como nasce o ViewModel com 40 campos onde
    /// cada tela usa 6 — aí o certo é duplicar.
    /// </summary>
    public class EnderecoViewModel
    {
        [Display(Name = "CEP")]
        public string Cep { get; set; }

        [Display(Name = "Logradouro")]
        public string Logradouro { get; set; }

        [Display(Name = "Número")]
        public string NumeroDoEndereco { get; set; }

        [Display(Name = "Complemento")]
        public string Complemento { get; set; }

        [Display(Name = "Bairro")]
        public string Bairro { get; set; }

        [Display(Name = "Cidade")]
        public string Cidade { get; set; }

        [Display(Name = "UF")]
        [StringLength(2, MinimumLength = 2, ErrorMessage = "A UF tem 2 letras.")]
        public string Uf { get; set; }

        public EnderecoDeEntregaInformado ParaDadosInformados()
        {
            return new EnderecoDeEntregaInformado
            {
                Cep = Cep,
                Logradouro = Logradouro,
                NumeroDoEndereco = NumeroDoEndereco,
                Complemento = Complemento,
                Bairro = Bairro,
                Cidade = Cidade,
                Uf = Uf
            };
        }
    }

    /// <summary>
    /// ViewModel da tela de alteração do endereço de entrega.
    ///
    /// Diferente do de criação, aqui TODOS os campos obrigatórios são sempre
    /// obrigatórios — não existe a opção "usar o endereço do cliente", porque
    /// quem chega nesta tela já decidiu digitar um endereço diferente.
    /// Por isso a validação volta a caber em `[Required]` simples, sem
    /// `IValidatableObject`: use a ferramenta mais simples que resolve.
    /// </summary>
    public class AlterarEntregaViewModel
    {
        public int PedidoId { get; set; }
        public string NumeroDoPedido { get; set; }

        [Required(ErrorMessage = "Informe o CEP.")]
        [Display(Name = "CEP")]
        public string Cep { get; set; }

        [Required(ErrorMessage = "Informe o logradouro.")]
        [StringLength(200)]
        [Display(Name = "Logradouro")]
        public string Logradouro { get; set; }

        [Required(ErrorMessage = "Informe o número.")]
        [StringLength(20)]
        [Display(Name = "Número")]
        public string NumeroDoEndereco { get; set; }

        [StringLength(100)]
        [Display(Name = "Complemento")]
        public string Complemento { get; set; }

        [Required(ErrorMessage = "Informe o bairro.")]
        [StringLength(100)]
        [Display(Name = "Bairro")]
        public string Bairro { get; set; }

        [Required(ErrorMessage = "Informe a cidade.")]
        [StringLength(100)]
        [Display(Name = "Cidade")]
        public string Cidade { get; set; }

        [Required(ErrorMessage = "Informe a UF.")]
        [StringLength(2, MinimumLength = 2, ErrorMessage = "A UF tem 2 letras.")]
        [Display(Name = "UF")]
        public string Uf { get; set; }

        public EnderecoDeEntregaInformado ParaDadosInformados()
        {
            return new EnderecoDeEntregaInformado
            {
                Cep = Cep,
                Logradouro = Logradouro,
                NumeroDoEndereco = NumeroDoEndereco,
                Complemento = Complemento,
                Bairro = Bairro,
                Cidade = Cidade,
                Uf = Uf
            };
        }
    }

    /// <summary>
    /// ViewModel da LISTAGEM de pedidos: os resultados e o estado dos filtros.
    ///
    /// Guardar o filtro junto do resultado é o que permite à tela redesenhar a
    /// busca preenchida e — mais importante — montar os links de paginação
    /// preservando o filtro. Sem isso, ir para a página 2 perde a busca, que é
    /// um dos bugs de listagem mais comuns e mais irritantes que existem.
    /// </summary>
    public class PedidoListaViewModel
    {
        public IReadOnlyList<PedidoDto> Pedidos { get; set; }

        [Display(Name = "Buscar")]
        public string TermoDeBusca { get; set; }

        [Display(Name = "Cliente")]
        public int? ClienteId { get; set; }

        [Display(Name = "Situação")]
        public int? Status { get; set; }

        [Display(Name = "De")]
        public DateTime? DataInicial { get; set; }

        [Display(Name = "Até")]
        public DateTime? DataFinal { get; set; }

        public int PaginaAtual { get; set; }
        public int TotalDePaginas { get; set; }
        public int TotalDeItens { get; set; }
        public int TamanhoDaPagina { get; set; }

        public bool TemPaginaAnterior { get { return PaginaAtual > 1; } }
        public bool TemProximaPagina { get { return PaginaAtual < TotalDePaginas; } }

        public static PedidoListaViewModel De(ResultadoPaginado<PedidoDto> resultado, FiltroDePedidos filtro)
        {
            return new PedidoListaViewModel
            {
                Pedidos = resultado.Itens,
                TermoDeBusca = filtro.TermoDeBusca,
                ClienteId = filtro.ClienteId,
                Status = filtro.Status.HasValue ? (int?)filtro.Status.Value : null,
                DataInicial = filtro.DataInicial,
                DataFinal = filtro.DataFinal,
                PaginaAtual = resultado.PaginaAtual,
                TotalDePaginas = resultado.TotalDePaginas,
                TotalDeItens = resultado.TotalDeItens,
                TamanhoDaPagina = resultado.TamanhoDaPagina
            };
        }

        /// <summary>
        /// Reconstrói os valores do filtro como um dicionário de rota, para os
        /// links de paginação e para o seletor de "itens por página".
        ///
        /// Existe aqui, e não na View, porque montar query string à mão no
        /// Razor (`?termo=@Model.Termo&status=...`) esquece um parâmetro toda
        /// vez que um filtro novo é criado — e o esquecimento é silencioso.
        /// </summary>
        public Dictionary<string, object> ValoresDeRota()
        {
            var valores = new Dictionary<string, object>();

            if (!string.IsNullOrWhiteSpace(TermoDeBusca)) valores["termoDeBusca"] = TermoDeBusca;
            if (ClienteId.HasValue) valores["clienteId"] = ClienteId.Value;
            if (Status.HasValue) valores["status"] = Status.Value;
            if (DataInicial.HasValue) valores["dataInicial"] = DataInicial.Value.ToString("yyyy-MM-dd");
            if (DataFinal.HasValue) valores["dataFinal"] = DataFinal.Value.ToString("yyyy-MM-dd");
            if (TamanhoDaPagina != Paginacao.TamanhoPadrao) valores["tamanho"] = TamanhoDaPagina;

            return valores;
        }

        /// <summary>Texto amigável do status, para redesenhar o combo do filtro.</summary>
        public static IEnumerable<KeyValuePair<int, string>> StatusDisponiveis()
        {
            foreach (StatusDoPedido valor in Enum.GetValues(typeof(StatusDoPedido)))
                yield return new KeyValuePair<int, string>((int)valor, PedidoDto.DescreverStatus(valor));
        }
    }
}
