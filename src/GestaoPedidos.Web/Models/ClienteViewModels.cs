using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using GestaoPedidos.Application.Clientes;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Web.Models
{
    /// <summary>
    /// ViewModel do FORMULARIO de cliente.
    ///
    /// === VIEWMODEL x DTO x ENTIDADE - AS TRES COISAS SAO DIFERENTES ===
    ///
    ///   ENTIDADE   (Domain)      : regras de negocio. Nao sai da aplicacao.
    ///   DTO        (Application) : dados trafegando entre camadas.
    ///   VIEWMODEL  (Web)         : o que UMA TELA especifica precisa.
    ///
    /// O ViewModel tem coisas que so existem por causa da tela:
    ///   - atributos [Display] com o rotulo do campo;
    ///   - [Required] para a validacao do lado do cliente;
    ///   - a lista de UFs para preencher o combo;
    ///   - mascaras e formatacao.
    ///
    /// Nada disso faz sentido no dominio. Se colocassemos [Display(Name="CPF")]
    /// na entidade Cliente, o dominio estaria decidindo o texto de um rotulo de
    /// tela - e quando aparecesse um segundo idioma, ou uma API sem tela nenhuma,
    /// ficaria claro o erro.
    ///
    /// === O RISCO QUE O VIEWMODEL EVITA: OVER-POSTING ===
    /// Se a action recebesse a entidade Cliente direto, o model binder tentaria
    /// preencher TODAS as propriedades a partir do formulario. Um atacante
    /// acrescentaria "Ativo=true" ou "Id=99" no POST e alteraria campos que a
    /// tela nem mostra. Com ViewModel, so existe o que voce declarou aqui.
    /// </summary>
    public class ClienteFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Informe o nome do cliente.")]
        [StringLength(150, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 150 caracteres.")]
        [Display(Name = "Nome / Razao social")]
        public string Nome { get; set; }

        [Required(ErrorMessage = "Informe o e-mail.")]
        // [EmailAddress] gera a validacao no navegador (experiencia melhor).
        // Ele NAO substitui o Value Object Email do dominio: a validacao do lado
        // do cliente e conveniencia e pode ser burlada com qualquer ferramenta
        // de requisicao. A garantia real esta no dominio.
        [EmailAddress(ErrorMessage = "Informe um e-mail valido.")]
        [StringLength(160)]
        [Display(Name = "E-mail")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Informe o CPF ou CNPJ.")]
        [Display(Name = "CPF / CNPJ")]
        public string Documento { get; set; }

        [StringLength(20)]
        [Display(Name = "Telefone")]
        public string Telefone { get; set; }

        [Required(ErrorMessage = "Informe o logradouro.")]
        [StringLength(200)]
        [Display(Name = "Logradouro")]
        public string Logradouro { get; set; }

        [Required(ErrorMessage = "Informe o numero.")]
        [StringLength(20)]
        [Display(Name = "Numero")]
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

        [Required(ErrorMessage = "Selecione a UF.")]
        [StringLength(2, MinimumLength = 2)]
        [Display(Name = "UF")]
        public string Uf { get; set; }

        [Required(ErrorMessage = "Informe o CEP.")]
        [Display(Name = "CEP")]
        public string Cep { get; set; }

        public bool EhEdicao { get { return Id > 0; } }

        /// <summary>
        /// Converte o que veio da tela no DTO que o caso de uso entende.
        /// A conversao mora no ViewModel (e nao no Controller) para manter o
        /// Controller fino e para que a mesma traducao possa ser reaproveitada.
        /// </summary>
        public DadosDoCliente ParaDadosDoCliente()
        {
            return new DadosDoCliente
            {
                Nome = Nome,
                Email = Email,
                Documento = Documento,
                Telefone = Telefone,
                Logradouro = Logradouro,
                NumeroDoEndereco = NumeroDoEndereco,
                Complemento = Complemento,
                Bairro = Bairro,
                Cidade = Cidade,
                Uf = Uf,
                Cep = Cep
            };
        }

        public static ClienteFormViewModel De(ClienteDto dto)
        {
            return new ClienteFormViewModel
            {
                Id = dto.Id,
                Nome = dto.Nome,
                Email = dto.Email,
                Documento = dto.DocumentoFormatado,
                Telefone = dto.Telefone,
                Logradouro = dto.Logradouro,
                NumeroDoEndereco = dto.NumeroDoEndereco,
                Complemento = dto.Complemento,
                Bairro = dto.Bairro,
                Cidade = dto.Cidade,
                Uf = dto.Uf,
                Cep = dto.Cep
            };
        }

        /// <summary>Lista fixa para o combo de UF. Dado de referencia, nao de negocio.</summary>
        public static readonly string[] UnidadesFederativas =
        {
            "AC","AL","AP","AM","BA","CE","DF","ES","GO","MA","MT","MS","MG","PA","PB",
            "PR","PE","PI","RJ","RN","RS","RO","RR","SC","SP","SE","TO"
        };
    }

    /// <summary>
    /// ViewModel da tela de LISTAGEM. Carrega os resultados E o estado dos
    /// filtros, para que a tela consiga redesenhar a busca preenchida e montar
    /// os links de paginacao preservando o filtro atual.
    /// </summary>
    public class ClienteListaViewModel
    {
        public IReadOnlyList<ClienteDto> Clientes { get; set; }

        [Display(Name = "Buscar")]
        public string TermoDeBusca { get; set; }

        [Display(Name = "Cidade")]
        public string Cidade { get; set; }

        [Display(Name = "Situacao")]
        public bool? ApenasAtivos { get; set; }

        public int PaginaAtual { get; set; }
        public int TotalDePaginas { get; set; }
        public int TotalDeItens { get; set; }
        public int TamanhoDaPagina { get; set; }

        public bool TemPaginaAnterior { get { return PaginaAtual > 1; } }
        public bool TemProximaPagina { get { return PaginaAtual < TotalDePaginas; } }

        public static ClienteListaViewModel De(ResultadoPaginado<ClienteDto> resultado, FiltroDeClientes filtro)
        {
            return new ClienteListaViewModel
            {
                Clientes = resultado.Itens,
                TermoDeBusca = filtro.TermoDeBusca,
                Cidade = filtro.Cidade,
                ApenasAtivos = filtro.ApenasAtivos,
                PaginaAtual = resultado.PaginaAtual,
                TotalDePaginas = resultado.TotalDePaginas,
                TotalDeItens = resultado.TotalDeItens,
                TamanhoDaPagina = resultado.TamanhoDaPagina
            };
        }

        /// <summary>
        /// Os filtros atuais como dicionario de rota.
        ///
        /// === POR QUE ISSO NAO FICA NA VIEW? ===
        /// Porque montar a query string a mao no Razor
        /// ("?termoDeBusca=@Model.TermoDeBusca&cidade=...") esquece um
        /// parametro toda vez que alguem cria um filtro novo - e o esquecimento
        /// e silencioso: a tela continua funcionando, so que trocar de pagina
        /// perde o filtro. Com um metodo so, o filtro novo entra em um lugar e
        /// passa a valer na paginacao inteira.
        ///
        /// Filtro vazio nao entra no dicionario, para a URL nao encher de
        /// "&cidade=&apenasAtivos=" - URL suja e dificil de ler quando voce
        /// precisa depurar exatamente o que a tela pediu.
        /// </summary>
        public Dictionary<string, object> ValoresDeRota()
        {
            var valores = new Dictionary<string, object>();

            if (!string.IsNullOrWhiteSpace(TermoDeBusca)) valores["termoDeBusca"] = TermoDeBusca;
            if (!string.IsNullOrWhiteSpace(Cidade)) valores["cidade"] = Cidade;
            if (ApenasAtivos.HasValue) valores["apenasAtivos"] = ApenasAtivos.Value;
            if (TamanhoDaPagina != Paginacao.TamanhoPadrao) valores["tamanho"] = TamanhoDaPagina;

            return valores;
        }
    }
}
