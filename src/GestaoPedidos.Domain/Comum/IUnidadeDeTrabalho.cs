using System;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// Confirma no banco todas as alteracoes feitas durante um caso de uso.
    ///
    /// "ISSO NAO É UM UNIT OF WORK ARTIFICIAL?"
    /// É uma pergunta justa, porque na maioria dos projetos é. O DbContext do EF6
    /// JA É um Unit Of Work: ele rastreia as mudancas e grava tudo junto no
    /// SaveChanges. Envolve-lo em um "UnitOfWork" que so repassa a chamada, com
    /// uma propriedade por repositorio, é cerimonia pura.
    ///
    /// Esta interface existe por UM motivo concreto e verificavel: a camada
    /// Application nao referencia o EntityFramework (confira o .csproj dela, nao
    /// ha essa referencia). Sem este contrato, o caso de uso teria que receber o
    /// DbContext e, com ele, a Application passaria a depender do EF6 - ou seja,
    /// trocar de ORM significaria reescrever os casos de uso.
    ///
    /// POR QUE NAO DEIXAR O REPOSITORIO SALVAR?
    /// Porque um caso de uso pode alterar VARIOS agregados. Ao finalizar um pedido,
    /// mexemos no Pedido, em varios Produtos (estoque) e na Auditoria. Se cada
    /// repositorio salvasse sozinho, seriam tres transacoes: dando erro na segunda,
    /// o banco ficaria inconsistente (pedido finalizado, estoque nao baixado).
    /// Com uma unica chamada de Salvar(), ou tudo grava ou nada grava.
    ///
    /// Repare tambem no tamanho: DOIS metodos. Ele nao expoe repositorios, nao
    /// expoe DbSet, nao expoe EF. É a menor superficie que resolve o problema.
    /// </summary>
    public interface IUnidadeDeTrabalho
    {
        /// <summary>
        /// Grava tudo em uma unica transacao implicita do SaveChanges.
        /// Retorna a quantidade de linhas afetadas.
        /// </summary>
        int Salvar();

        /// <summary>
        /// Executa a acao dentro de uma transacao EXPLICITA.
        ///
        /// Quando isto é necessario, se o SaveChanges ja é transacional?
        /// Quando o caso de uso precisa de MAIS DE UM SaveChanges na mesma
        /// transacao - por exemplo, gravar o Pedido para o banco atribuir o Id e
        /// so depois gravar a auditoria usando esse Id. Sao dois SaveChanges;
        /// sem a transacao explicita, seriam duas transacoes separadas.
        ///
        /// Na maior parte dos casos de uso voce NAO precisa disto. Use Salvar().
        ///
        /// Voce vai encontrar PedidoAppServico.Finalizar e Cancelar usando-o com
        /// um UNICO Salvar() dentro. Tecnicamente é redundante (um SaveChanges
        /// ja é atomico); esta la porque a numeracao do pedido e a baixa de
        /// estoque com UPDLOCK exigem que a leitura e a gravacao aconteçam na
        /// MESMA transacao - e o SaveChanges sozinho so abrange a gravacao.
        /// Veja o comentario em PedidoRepositorio.GerarProximoNumero.
        /// </summary>
        void ExecutarEmTransacao(Action acao);
    }
}
