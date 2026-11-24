using System.Collections.Generic;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Application.Clientes
{
    /// <summary>
    /// Casos de uso de Cliente.
    ///
    /// Repare nos nomes dos metodos: eles descrevem o que o USUARIO faz, nao o que
    /// o banco faz. "Inativar" em vez de "UpdateStatus", "Criar" em vez de "Insert".
    /// Isso é linguagem ubiqua: o nome no codigo é o mesmo nome usado na reuniao
    /// com quem entende do negocio. Quando os dois vocabularios divergem, tradutores
    /// mentais aparecem - e é neles que os mal-entendidos viram bug.
    ///
    /// A interface existe para o Controller depender do CONTRATO e nao da classe.
    /// Beneficio pratico: no teste do Controller injetamos um dublê e verificamos
    /// se ele chamou o caso de uso certo, sem tocar no banco.
    /// </summary>
    public interface IClienteAppServico
    {
        ResultadoPaginado<ClienteDto> Listar(FiltroDeClientes filtro);

        /// <summary>Cidades distintas ja cadastradas - alimenta o filtro da listagem.</summary>
        IReadOnlyList<string> ListarCidades();

        /// <summary>Retorna null quando nao existe - o Controller devolve 404.</summary>
        ClienteDto ObterPorId(int id);

        /// <summary>Retorna o Id gerado pelo banco.</summary>
        int Criar(DadosDoCliente dados);

        void Atualizar(int id, DadosDoCliente dados);

        void Inativar(int id);
        void Reativar(int id);
    }
}
