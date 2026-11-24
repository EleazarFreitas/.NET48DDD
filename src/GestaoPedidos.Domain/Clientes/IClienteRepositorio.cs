using System.Collections.Generic;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Clientes
{
    /// <summary>
    /// Contrato de persistencia do agregado Cliente.
    ///
    /// POR QUE A INTERFACE FICA NO DOMAIN E A IMPLEMENTACAO NA INFRASTRUCTURE?
    /// Esse é o ponto mais importante de arquitetura do projeto inteiro.
    ///
    /// O dominio precisa DIZER o que precisa ("me devolva o cliente 10"), mas nao
    /// pode SABER como isso é feito (EF6? Dapper? arquivo? API?). Se a interface
    /// morasse na Infrastructure, o Domain teria que referenciar a Infrastructure
    /// e a seta de dependencia apontaria para o lado errado:
    ///
    ///     ERRADO:  Domain ---> Infrastructure  (dominio amarrado ao EF6)
    ///     CERTO:   Domain <--- Infrastructure  (EF6 implementa o contrato do dominio)
    ///
    /// Isso se chama Inversao de Dependencia, e o beneficio é concreto:
    /// nos testes de unidade trocamos o repositorio por um dublê em memoria e
    /// testamos a regra de negocio sem banco nenhum.
    /// Veja tests/GestaoPedidos.UnitTests/Aplicacao/ClienteAppServicoTestes.cs
    /// (o duble em memoria esta em tests/GestaoPedidos.UnitTests/Dubles/Dubles.cs).
    ///
    /// NOTE O QUE ESTE CONTRATO **NAO** TEM:
    /// nao existe Salvar()/SaveChanges() aqui. Gravar é responsabilidade da
    /// Unidade de Trabalho (IUnidadeDeTrabalho), porque um caso de uso pode alterar
    /// varios agregados e precisa gravar tudo em UMA transacao.
    ///
    /// E TAMBEM NAO É UM "REPOSITORIO GENERICO" IRepositorio&lt;T&gt;:
    /// um repositorio generico com Get/Add/Update/Delete/Query nao passa de um
    /// DbSet com outro nome - ele nao esconde nada, nao expressa o negocio e ainda
    /// tenta parecer arquitetura. Aqui cada metodo existe porque um caso de uso
    /// real precisa dele, e o nome diz o que o negocio quer.
    /// </summary>
    public interface IClienteRepositorio
    {
        Cliente ObterPorId(int id);

        /// <summary>
        /// Carrega varios clientes de uma vez.
        ///
        /// Gemeo de IProdutoRepositorio.ObterPorIds, e existe pelo mesmo motivo:
        /// EVITAR O PROBLEMA N+1. A tela de listagem de pedidos mostra o nome do
        /// cliente em cada linha. A versao ingenua seria:
        ///
        ///     foreach (var pedido in pagina.Itens)
        ///         var c = _clientes.ObterPorId(pedido.ClienteId);   // 1 SELECT por linha
        ///
        /// Com 100 pedidos na pagina, sao 100 idas ao banco para preencher uma
        /// coluna. Com este metodo, é 1 SELECT com WHERE Id IN (...).
        ///
        /// Veja Application/Pedidos/PedidoAppServico.cs (Listar).
        /// </summary>
        IReadOnlyList<Cliente> ObterPorIds(IEnumerable<int> ids);

        /// <summary>
        /// Usado para garantir a invariante "nao existem dois clientes com o mesmo
        /// CPF/CNPJ". O parametro idParaIgnorar existe por causa da EDICAO: ao
        /// editar o cliente 5, encontrar o proprio cliente 5 com aquele documento
        /// nao é duplicidade. Esquecer esse detalhe é um bug classico de CRUD.
        /// </summary>
        bool ExisteComDocumento(string numeroDoDocumento, int? idParaIgnorar = null);

        bool ExisteComEmail(string email, int? idParaIgnorar = null);

        /// <summary>
        /// Busca paginada da tela de listagem. A paginacao e os filtros sao
        /// aplicados NO BANCO (viram WHERE/OFFSET/FETCH no SQL Server) - nunca
        /// em memoria.
        ///
        /// === POR QUE OS FILTROS SAO PARAMETROS, E NAO UM OBJETO DE FILTRO? ===
        /// Porque FiltroDeClientes mora na camada Application, e o Domain nao
        /// pode enxergar a Application (a seta aponta ao contrario). Quando a
        /// lista de parametros crescer a ponto de incomodar, o caminho é um
        /// objeto de criterios DENTRO do proprio Domain - nao importar o da
        /// Application.
        /// </summary>
        ResultadoPaginado<Cliente> Buscar(string termoDeBusca, string cidade,
                                          bool? apenasAtivos, Paginacao paginacao);

        /// <summary>
        /// Cidades distintas ja cadastradas, em ordem alfabetica. Alimenta o
        /// combo do filtro da listagem.
        ///
        /// Por que o banco devolve a lista pronta, em vez de a tela carregar os
        /// clientes e extrair as cidades? Porque "SELECT DISTINCT Cidade" traz
        /// dezenas de strings; carregar os clientes traria a tabela inteira para
        /// a memoria do servidor de aplicacao para depois jogar quase tudo fora.
        /// </summary>
        IReadOnlyList<string> ListarCidades();

        /// <summary>
        /// Unico metodo de escrita do contrato - e repare no que NAO esta aqui.
        ///
        /// NAO EXISTE Atualizar(cliente): quando voce carrega uma entidade pelo
        /// ObterPorId, o EF6 passa a rastrea-la (change tracking). Basta alterar
        /// o objeto e chamar IUnidadeDeTrabalho.Salvar() - o EF descobre sozinho
        /// o que mudou e gera o UPDATE. Um metodo Atualizar() aqui seria ruido
        /// que nao faz nada.
        ///
        /// NAO EXISTE Remover(cliente): o cliente aparece em pedidos historicos,
        /// entao ele é INATIVADO (Cliente.Inativar), nunca apagado. A FK de
        /// Pedidos -> Clientes recusaria o DELETE de qualquer forma. Um contrato
        /// que oferece uma operacao impossivel so serve para alguem tentar.
        /// </summary>
        void Adicionar(Cliente cliente);
    }
}
