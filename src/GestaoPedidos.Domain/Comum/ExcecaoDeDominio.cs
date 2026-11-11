using System;

namespace GestaoPedidos.Domain.Comum
{
    /// <summary>
    /// Exceção lançada quando uma REGRA DE NEGÓCIO é violada.
    ///
    /// Por que um tipo próprio, em vez de usar InvalidOperationException?
    /// Porque as camadas de cima precisam distinguir dois mundos muito diferentes:
    ///
    ///   - ExcecaoDeDominio  -> "o usuário tentou algo que o negócio não permite".
    ///                          Culpa do input. Resposta: HTTP 400 / mensagem na tela.
    ///                          A mensagem PODE ser mostrada ao usuário.
    ///
    ///   - Qualquer outra    -> "algo quebrou" (banco fora do ar, bug, null ref).
    ///                          Culpa nossa. Resposta: HTTP 500 + log + página amigável.
    ///                          A mensagem NÃO deve ser mostrada ao usuário.
    ///
    /// Veja como isso é usado em:
    ///   Web/Filtros/TratamentoDeErroFilter.cs        (MVC)
    ///   Web/Filtros/TratamentoDeErroApiFilter.cs     (Web API)
    ///
    /// Regra de ouro: a mensagem daqui é escrita para o USUÁRIO ler, então ela
    /// nunca deve conter nome de tabela, SQL, stack trace ou dado de outro usuário.
    /// </summary>
    [Serializable]
    public class ExcecaoDeDominio : Exception
    {
        public ExcecaoDeDominio(string mensagem) : base(mensagem)
        {
        }

        /// <summary>
        /// Atalho de guarda: lança a exceção quando a condição indica um estado inválido.
        /// Evita repetir `if (...) throw new ExcecaoDeDominio(...)` em todo lugar.
        /// </summary>
        public static void Se(bool condicaoInvalida, string mensagem)
        {
            if (condicaoInvalida) throw new ExcecaoDeDominio(mensagem);
        }
    }
}
