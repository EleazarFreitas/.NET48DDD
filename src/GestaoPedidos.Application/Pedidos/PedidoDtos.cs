using System;
using System.Collections.Generic;
using System.Linq;
using GestaoPedidos.Domain.Comum;
using GestaoPedidos.Domain.Pedidos;

namespace GestaoPedidos.Application.Pedidos
{
    public class PedidoDto
    {
        public int Id { get; set; }
        public string Numero { get; set; }
        public int ClienteId { get; set; }
        public string NomeDoCliente { get; set; }
        public string Status { get; set; }
        public int StatusCodigo { get; set; }
        public DateTime DataDeCriacaoUtc { get; set; }
        public DateTime? DataDeFinalizacaoUtc { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Desconto { get; set; }
        public decimal Total { get; set; }
        public int QuantidadeDeItens { get; set; }
        public string EnderecoDeEntrega { get; set; }
        public string MotivoDoCancelamento { get; set; }
        public bool PodeSerEditado { get; set; }
        public PagamentoDto Pagamento { get; set; }
        public List<ItemDoPedidoDto> Itens { get; set; }

        public PedidoDto()
        {
            Itens = new List<ItemDoPedidoDto>();
        }

        /// <summary>
        /// O nome do cliente NAO esta no agregado Pedido (ele so guarda ClienteId),
        /// entao entra por parametro: quem chama ja carregou o cliente e nao vale a
        /// pena fazer o DTO ir buscar no banco - DTO nao acessa repositorio.
        /// </summary>
        public static PedidoDto De(Pedido pedido, string nomeDoCliente)
        {
            return new PedidoDto
            {
                Id = pedido.Id,
                Numero = pedido.Numero,
                ClienteId = pedido.ClienteId,
                NomeDoCliente = nomeDoCliente,
                Status = DescreverStatus(pedido.Status),
                StatusCodigo = (int)pedido.Status,
                DataDeCriacaoUtc = pedido.DataDeCriacaoUtc,
                DataDeFinalizacaoUtc = pedido.DataDeFinalizacaoUtc,
                Subtotal = pedido.Subtotal.Valor,
                Desconto = pedido.Desconto.Valor,
                Total = pedido.Total.Valor,
                QuantidadeDeItens = pedido.QuantidadeTotalDeItens,
                EnderecoDeEntrega = pedido.EnderecoDeEntrega.EmLinhaUnica,
                MotivoDoCancelamento = pedido.MotivoDoCancelamento,
                PodeSerEditado = pedido.PodeSerEditado(),
                Pagamento = pedido.Pagamento == null ? null : PagamentoDto.De(pedido.Pagamento),
                Itens = pedido.Itens.Select(ItemDoPedidoDto.De).ToList()
            };
        }

        /// <summary>
        /// Traducao do enum para texto de tela.
        ///
        /// Por que aqui e nao com [Display] no enum do dominio?
        /// Porque [Display] vem de System.ComponentModel.DataAnnotations e o texto
        /// e uma decisao de APRESENTACAO. Deixar o dominio decidir como escrever
        /// "Aguardando pagamento" na tela e misturar camadas - e amanha, com
        /// varios idiomas, o dominio teria que saber de idioma tambem.
        ///
        /// E PUBLICO porque o combo de filtro da listagem precisa montar a lista
        /// de status com os mesmos textos. Deixa-lo privado obrigaria a camada
        /// Web a ter o proprio switch - e dois switches sobre o mesmo enum
        /// divergem no dia em que um status novo aparecer. Um lugar so.
        /// </summary>
        public static string DescreverStatus(StatusDoPedido status)
        {
            switch (status)
            {
                case StatusDoPedido.Rascunho: return "Rascunho";
                case StatusDoPedido.AguardandoPagamento: return "Aguardando pagamento";
                case StatusDoPedido.Pago: return "Pago";
                case StatusDoPedido.Enviado: return "Enviado";
                case StatusDoPedido.Entregue: return "Entregue";
                case StatusDoPedido.Cancelado: return "Cancelado";
                default: return status.ToString();
            }
        }
    }

    public class ItemDoPedidoDto
    {
        public int Id { get; set; }
        public int ProdutoId { get; set; }
        public string NomeDoProduto { get; set; }
        public decimal PrecoUnitario { get; set; }
        public int Quantidade { get; set; }
        public decimal Subtotal { get; set; }

        public static ItemDoPedidoDto De(ItemDoPedido item)
        {
            return new ItemDoPedidoDto
            {
                Id = item.Id,
                ProdutoId = item.ProdutoId,
                NomeDoProduto = item.NomeDoProduto,
                PrecoUnitario = item.PrecoUnitario.Valor,
                Quantidade = item.Quantidade,
                Subtotal = item.Subtotal.Valor
            };
        }
    }

    public class PagamentoDto
    {
        public string Forma { get; set; }
        public decimal Valor { get; set; }
        public DateTime DataDeConfirmacaoUtc { get; set; }
        public string IdentificadorDaTransacao { get; set; }

        public static PagamentoDto De(Pagamento pagamento)
        {
            return new PagamentoDto
            {
                Forma = pagamento.Forma.ToString(),
                Valor = pagamento.Valor.Valor,
                DataDeConfirmacaoUtc = pagamento.DataDeConfirmacaoUtc,
                IdentificadorDaTransacao = pagamento.IdentificadorDaTransacao
            };
        }
    }

    public class FiltroDePedidos
    {
        public string TermoDeBusca { get; set; }
        public int? ClienteId { get; set; }
        public StatusDoPedido? Status { get; set; }
        public DateTime? DataInicial { get; set; }
        public DateTime? DataFinal { get; set; }
        public int Pagina { get; set; }
        public int TamanhoDaPagina { get; set; }

        public FiltroDePedidos()
        {
            Pagina = 1;
            TamanhoDaPagina = Paginacao.TamanhoPadrao;
        }
    }

    /// <summary>
    /// Endereco informado pelo usuario, ainda em TEXTO CRU.
    ///
    /// Por que nao receber direto o Value Object Endereco do dominio?
    /// Porque Endereco.Criar RECUSA valores invalidos - e o que vem de um
    /// formulario e, por definicao, possivelmente invalido. Se a fronteira
    /// exigisse um Endereco ja pronto, alguem teria que construi-lo antes, e
    /// esse alguem seria o Controller: regra de validacao subindo para a camada
    /// de apresentacao.
    ///
    /// Este DTO e o "formulario preenchido" atravessando a fronteira. A
    /// conversao (e a validacao junto com ela) acontece no Application Service.
    /// E o mesmo padrao de DadosDoCliente - veja Clientes/ClienteDtos.cs.
    /// </summary>
    public class EnderecoDeEntregaInformado
    {
        public string Logradouro { get; set; }
        public string NumeroDoEndereco { get; set; }
        public string Complemento { get; set; }
        public string Bairro { get; set; }
        public string Cidade { get; set; }
        public string Uf { get; set; }
        public string Cep { get; set; }
    }

    /// <summary>
    /// Dados de entrada da criacao de um pedido.
    ///
    /// Repare no que NAO esta aqui: itens. Um pedido nasce VAZIO, em rascunho, e
    /// os itens sao adicionados depois, um a um. Isso nao e limitacao da tela -
    /// e o ciclo de vida do agregado (veja StatusDoPedido.cs). Aceitar itens na
    /// criacao daria dois caminhos para montar um pedido, e dois caminhos e o
    /// dobro de lugares onde a regra pode divergir.
    /// </summary>
    public class NovoPedido
    {
        public int ClienteId { get; set; }

        /// <summary>
        /// Quando true, o endereco de entrega e copiado do cadastro do cliente e
        /// a propriedade Endereco e ignorada.
        /// </summary>
        public bool UsarEnderecoDoCliente { get; set; }

        /// <summary>Usado apenas quando UsarEnderecoDoCliente e false.</summary>
        public EnderecoDeEntregaInformado Endereco { get; set; }

        public NovoPedido()
        {
            UsarEnderecoDoCliente = true;
            Endereco = new EnderecoDeEntregaInformado();
        }
    }
}
