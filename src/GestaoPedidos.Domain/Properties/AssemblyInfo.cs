using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("GestaoPedidos.Domain")]
[assembly: AssemblyDescription("Entidades, Value Objects e regras de negocio. Nao depende de infraestrutura.")]
[assembly: AssemblyProduct("GestaoPedidos")]
[assembly: ComVisible(false)]
[assembly: Guid("a1b2c3d4-0001-4000-9000-000000000001")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

// Permite que o projeto de testes de unidade enxergue membros "internal".
// Usamos isso com parcimonia: o objetivo NAO é testar detalhe interno, e sim
// permitir que os testes montem cenarios usando construtores internal do
// dominio (ex.: ItemDoPedido) sem precisar afrouxar a visibilidade para todo
// o sistema. Repare que ItemDoPedido continua fechado para Web e Application.
[assembly: InternalsVisibleTo("GestaoPedidos.UnitTests")]
