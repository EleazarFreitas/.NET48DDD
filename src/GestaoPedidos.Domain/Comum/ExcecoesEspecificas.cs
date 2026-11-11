using System;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// "O registro pedido não existe."
    ///
    /// === POR QUE UM TIPO, E NÃO SÓ UMA MENSAGEM? ===
    /// Porque quem trata o erro precisa decidir um STATUS HTTP, e status é
    /// estrutura, não texto. A versão anterior deste projeto deduzia o status
    /// lendo a mensagem (`if (mensagem.Contains("nao encontrad"))`) — funcionava,
    /// mas bastava alguém reescrever a frase para o 404 virar 400 em silêncio.
    ///
    /// Com um tipo, quem decide é o compilador: `catch`/`is` não depende de
    /// redação. E a mensagem volta a ser o que deveria ser — texto para o
    /// usuário ler, livre para mudar.
    ///
    /// Traduções (veja Web/Filtros/TratamentoDeErroApiFilter.cs):
    ///     ExcecaoDeRegistroNaoEncontrado -> 404
    ///     ExcecaoDeRegistroDuplicado     -> 409
    ///     ExcecaoDeDominio (as demais)   -> 400
    /// </summary>
    [Serializable]
    public class ExcecaoDeRegistroNaoEncontrado : ExcecaoDeDominio
    {
        public ExcecaoDeRegistroNaoEncontrado(string mensagem) : base(mensagem)
        {
        }

        /// <summary>
        /// Monta a mensagem padrão a partir do nome do que se procurava.
        /// Existe para as mensagens não divergirem ("não encontrado",
        /// "inexistente", "não localizado") entre um caso de uso e outro.
        /// </summary>
        public static ExcecaoDeRegistroNaoEncontrado De(string oQue)
        {
            return new ExcecaoDeRegistroNaoEncontrado(oQue + " nao encontrado(a).");
        }
    }

    /// <summary>
    /// "Já existe um registro com esse valor único."
    ///
    /// Note que este tipo descreve uma regra sobre a COLEÇÃO (não existem dois
    /// clientes com o mesmo CPF), e por isso ele é lançado na camada Application,
    /// que consegue consultar o banco — nunca dentro da entidade, que só enxerga
    /// a si mesma. Veja Application/Clientes/ClienteAppServico.cs.
    ///
    /// A garantia real continua sendo o índice UNIQUE no banco. Esta exceção
    /// existe para produzir uma mensagem amigável antes de o banco recusar.
    /// </summary>
    [Serializable]
    public class ExcecaoDeRegistroDuplicado : ExcecaoDeDominio
    {
        public ExcecaoDeRegistroDuplicado(string mensagem) : base(mensagem)
        {
        }
    }
}
