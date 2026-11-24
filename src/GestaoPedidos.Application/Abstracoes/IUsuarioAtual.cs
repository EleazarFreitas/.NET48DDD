namespace GestaoPedidos.Application.Abstracoes
{
    /// <summary>
    /// Quem esta logado na requisicao atual.
    ///
    /// A camada Application precisa disso para a AUDITORIA ("quem alterou este
    /// cliente?"). Mas ela nao pode chamar HttpContext.Current.User: alem de
    /// amarrar a Application ao ASP.NET, HttpContext.Current é nulo em teste, em
    /// job agendado e em qualquer codigo fora de uma requisicao web - o que
    /// transformaria os casos de uso em algo impossivel de testar.
    ///
    /// A implementacao web (Web/Infraestrutura/UsuarioAtualDaRequisicao.cs) le do
    /// HttpContext; nos testes usamos um dublê com um usuario fixo.
    ///
    /// CUIDADO COM O QUE ESTA INTERFACE **NAO** FAZ:
    /// ela informa QUEM É o usuario (identidade). Ela nao decide O QUE ele pode
    /// fazer (autorizacao) - isso é papel dos atributos [Authorize] nos Controllers.
    /// Misturar as duas coisas aqui seria espalhar a regra de acesso pelo sistema.
    /// </summary>
    public interface IUsuarioAtual
    {
        bool EstaAutenticado { get; }

        /// <summary>Id do usuario no ASP.NET Identity. Nulo quando anonimo.</summary>
        string Id { get; }

        string Email { get; }

        /// <summary>IP de origem, gravado na trilha de auditoria.</summary>
        string EnderecoIp { get; }
    }
}
