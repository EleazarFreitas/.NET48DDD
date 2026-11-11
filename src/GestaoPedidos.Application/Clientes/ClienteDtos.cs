using System;
using GestaoPedidos.Domain.Clientes;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Application.Clientes
{
    /// <summary>
    /// DADOS DE ENTRADA do cadastro/edicao de cliente.
    ///
    /// POR QUE NAO PASSAR A ENTIDADE Cliente DIRETO DO CONTROLLER?
    /// Porque a entidade nao tem construtor publico nem setters publicos - ela so
    /// aceita valores validos. Quem vem da tela e texto cru, possivelmente invalido
    /// ("abc" no CPF, e-mail sem arroba). Este DTO e o "formulario preenchido": ele
    /// atravessa a fronteira em bruto, e o Application Service transforma texto em
    /// Value Object, deixando as validacoes acontecerem no dominio.
    ///
    /// Se o Controller recebesse a entidade e o model binder do ASP.NET tentasse
    /// preenche-la, ele precisaria de setters publicos - e la se vao todas as
    /// protecoes do agregado.
    /// </summary>
    public class DadosDoCliente
    {
        public string Nome { get; set; }
        public string Email { get; set; }
        public string Documento { get; set; }
        public string Telefone { get; set; }

        public string Logradouro { get; set; }
        public string NumeroDoEndereco { get; set; }
        public string Complemento { get; set; }
        public string Bairro { get; set; }
        public string Cidade { get; set; }
        public string Uf { get; set; }
        public string Cep { get; set; }
    }

    /// <summary>
    /// DADOS DE SAIDA do cliente.
    ///
    /// POR QUE DEVOLVER DTO E NAO A PROPRIA ENTIDADE?
    /// 1. A View receberia um objeto com metodos de negocio (cliente.Inativar()).
    ///    Mais cedo ou mais tarde alguem chamaria um deles dentro do Razor, e
    ///    regra de negocio na View e exatamente o que queremos evitar.
    /// 2. Serializar a entidade na API exporia campos internos sem querer, e
    ///    qualquer refatoracao no dominio quebraria o contrato publico da API.
    /// 3. Aqui o Documento ja vem formatado para exibicao - formatacao e problema
    ///    de apresentacao, e o dominio guarda so digitos.
    ///
    /// E QUANDO **NAO** CRIAR UM DTO?
    /// Nao crie um DTO por camada so para ter simetria. Repare que usamos ESTE
    /// MESMO DTO na tela de detalhe e na listagem, porque os campos sao os mesmos.
    /// Criar um "ClienteResumoDto" identico seria duplicacao sem beneficio. Se um
    /// dia a listagem precisar de menos colunas por performance, ai sim nasce o DTO
    /// enxuto - por um motivo concreto, medido.
    /// </summary>
    public class ClienteDto
    {
        public int Id { get; set; }
        public string Nome { get; set; }
        public string Email { get; set; }
        public string Documento { get; set; }
        public string DocumentoFormatado { get; set; }
        public string Telefone { get; set; }
        public bool Ativo { get; set; }
        public DateTime DataDeCadastroUtc { get; set; }

        public string Logradouro { get; set; }
        public string NumeroDoEndereco { get; set; }
        public string Complemento { get; set; }
        public string Bairro { get; set; }
        public string Cidade { get; set; }
        public string Uf { get; set; }
        public string Cep { get; set; }
        public string EnderecoCompleto { get; set; }

        /// <summary>
        /// Conversao entidade -> DTO em UM lugar so.
        ///
        /// Fazemos a mao, de proposito, sem AutoMapper. Em um projeto de
        /// aprendizado, o mapeamento automatico esconde justamente o que o aluno
        /// precisa enxergar (a fronteira entre as camadas) e troca erros de
        /// compilacao por erros silenciosos em tempo de execucao quando um nome
        /// muda. Escrever a mao custa 20 linhas e o compilador vira seu revisor.
        /// </summary>
        public static ClienteDto De(Cliente cliente)
        {
            return new ClienteDto
            {
                Id = cliente.Id,
                Nome = cliente.Nome,
                Email = cliente.Email.Valor,
                Documento = cliente.Documento.Numero,
                DocumentoFormatado = cliente.Documento.Formatado,
                Telefone = cliente.Telefone,
                Ativo = cliente.Ativo,
                DataDeCadastroUtc = cliente.DataDeCadastroUtc,
                Logradouro = cliente.Endereco.Logradouro,
                NumeroDoEndereco = cliente.Endereco.Numero,
                Complemento = cliente.Endereco.Complemento,
                Bairro = cliente.Endereco.Bairro,
                Cidade = cliente.Endereco.Cidade,
                Uf = cliente.Endereco.Uf,
                Cep = cliente.Endereco.Cep,
                EnderecoCompleto = cliente.Endereco.EmLinhaUnica
            };
        }
    }

    /// <summary>
    /// Filtros da tela de listagem. Existe para nao termos um metodo com 6
    /// parametros soltos - o que convida a trocar a ordem dos argumentos sem o
    /// compilador reclamar (dois strings seguidos sao facilmente invertidos).
    /// </summary>
    public class FiltroDeClientes
    {
        public string TermoDeBusca { get; set; }

        /// <summary>
        /// Cidade exata. Null ou vazio = todas.
        /// O combo da tela e montado com IClienteAppServico.ListarCidades().
        /// </summary>
        public string Cidade { get; set; }

        public bool? ApenasAtivos { get; set; }
        public int Pagina { get; set; }
        public int TamanhoDaPagina { get; set; }

        public FiltroDeClientes()
        {
            Pagina = 1;
            TamanhoDaPagina = Paginacao.TamanhoPadrao;
        }
    }
}
