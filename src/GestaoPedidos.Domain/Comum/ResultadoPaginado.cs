using System;
using System.Collections.Generic;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// Página de resultados de uma consulta.
    ///
    /// Por que isso mora no Domain e não na Web?
    /// Porque a paginação precisa acontecer NO BANCO (Skip/Take no SQL), ou seja,
    /// ela nasce na consulta e atravessa Application e Web até a View. Se esse tipo
    /// morasse na Web, o Application teria que depender da Web — inversão errada.
    ///
    /// Armadilha clássica que este tipo evita:
    ///     var todos = _repositorio.ObterTodos();   // traz 500 mil linhas
    ///     return todos.Skip(0).Take(20);           // pagina EM MEMÓRIA
    /// Isso funciona com 10 registros em desenvolvimento e derruba a aplicação
    /// em produção. Veja a paginação correta em
    /// Infrastructure/Dados/Repositorios/ClienteRepositorio.cs.
    /// </summary>
    public class ResultadoPaginado<T>
    {
        public IReadOnlyList<T> Itens { get; private set; }
        public int TotalDeItens { get; private set; }
        public int PaginaAtual { get; private set; }
        public int TamanhoDaPagina { get; private set; }

        public ResultadoPaginado(IReadOnlyList<T> itens, int totalDeItens, int paginaAtual, int tamanhoDaPagina)
        {
            if (itens == null) throw new ArgumentNullException("itens");

            Itens = itens;
            TotalDeItens = totalDeItens;
            PaginaAtual = paginaAtual;
            TamanhoDaPagina = tamanhoDaPagina;
        }

        public int TotalDePaginas
        {
            get
            {
                if (TamanhoDaPagina <= 0) return 0;
                return (int)Math.Ceiling((double)TotalDeItens / TamanhoDaPagina);
            }
        }

        public bool TemPaginaAnterior { get { return PaginaAtual > 1; } }
        public bool TemProximaPagina { get { return PaginaAtual < TotalDePaginas; } }
    }
}
