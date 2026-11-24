using System.Data.Entity.Infrastructure.Annotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestaoPedidos.Infrastructure.Dados.Mapeamentos
{
    /// <summary>
    /// Pequeno atalho para declarar indices na Fluent API do EF6.
    ///
    /// Sem ele, cada indice exigiria esta expressao:
    ///
    ///     .HasColumnAnnotation("Index",
    ///         new IndexAnnotation(new IndexAttribute("UX_Clientes_Email") { IsUnique = true }))
    ///
    /// Repetida em cada um dos 17 indices dos mapeamentos, ela vira ruido e esconde o que importa (o nome do indice
    /// e se ele é unico). Esta classe existe so para isso: legibilidade.
    ///
    /// Repare que ela NAO é uma abstracao nem uma camada - é um atalho de 10
    /// linhas, sem interface, sem injecao. Esse é o tipo de "helper" que se
    /// justifica: resolve uma repeticao real e nao esconde comportamento nenhum.
    ///
    /// === POR QUE INDICES IMPORTAM ===
    /// Um indice é como o indice remissivo de um livro: sem ele, para achar todos
    /// os clientes ativos, o SQL Server le a tabela INTEIRA (table scan).
    ///
    /// Crie indice em:
    ///   - colunas usadas em WHERE (filtros de tela);
    ///   - chaves estrangeiras (o EF nao cria sozinho em todos os casos);
    ///   - colunas usadas em ORDER BY de listagem.
    ///
    /// Nao crie indice em tudo: cada indice deixa INSERT/UPDATE mais lento e ocupa
    /// espaco. Indice se justifica por consulta que existe de verdade.
    /// </summary>
    internal static class IndiceDeBanco
    {
        public static IndexAnnotation Criar(string nome, bool unico = false, int ordem = 0)
        {
            return new IndexAnnotation(new IndexAttribute(nome, ordem) { IsUnique = unico });
        }
    }
}
