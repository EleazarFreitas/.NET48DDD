using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("GestaoPedidos.Infrastructure")]
[assembly: AssemblyDescription("EF6, ASP.NET Identity, e-mail, arquivos e logging. Implementa os contratos do Domain/Application.")]
[assembly: AssemblyProduct("GestaoPedidos")]
[assembly: ComVisible(false)]
[assembly: Guid("a1b2c3d4-0003-4000-9000-000000000003")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

// O projeto de testes de integracao precisa enxergar os DbSet internal do
// BancoDeDados para montar e conferir cenarios direto no banco.
[assembly: InternalsVisibleTo("GestaoPedidos.IntegrationTests")]
