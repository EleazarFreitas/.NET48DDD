using System;
using GestaoPedidos.Domain.Comum;

namespace GestaoPedidos.Domain.Auditoria
{
    public interface IAuditoriaRepositorio
    {
        void Adicionar(RegistroDeAuditoria registro);

        ResultadoPaginado<RegistroDeAuditoria> Buscar(string termoDeBusca, string entidade,
                                                      DateTime? dataInicial, DateTime? dataFinal,
                                                      Paginacao paginacao);
    }
}
