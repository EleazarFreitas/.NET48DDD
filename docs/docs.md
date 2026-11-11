# Curso prático: .NET Framework 4.8 + ASP.NET MVC 5

Este documento é o **índice do curso**. O material de verdade é o **código-fonte**:
cada arquivo tem comentários explicando *por que* ele é daquele jeito.

A documentação cobre **conceitos, arquitetura e fluxos**.
O código cobre **decisões locais**. Um não repete o outro.

> **Como estudar:** leia uma seção aqui, abra os arquivos indicados, e só então
> passe para a próxima. Tentar ler tudo de uma vez não funciona.

### O que este material é — e o que ele não é

Este não é um projeto com defeitos plantados para você encontrar. O sistema
**está completo e funcionando**: compila sem avisos, os 165 testes passam, e
todo botão de toda tela faz o que diz. O que você estuda aqui é um sistema
**pronto**, com o raciocínio de cada decisão escrito ao lado dela.

Por que isso vale mais do que exercícios? Porque a parte difícil de programar
não é escrever código que funciona — é decidir **onde** cada coisa mora, e
saber **defender** essa escolha em uma revisão. Ler decisões justificadas treina
exatamente isso.

Em vários pontos o texto conta que uma parte do sistema **já foi diferente** e
por que mudou. Isso não é confissão: é a informação mais útil que existe sobre
uma decisão. Saber que o combo de produtos já listou itens sem estoque explica,
melhor que qualquer teoria, por que a pergunta "o que pode ser vendido?" virou
um método do domínio.

### As três perguntas que o curso responde

| Pergunta | Onde |
|----------|------|
| **Como isso funciona hoje?** | seções 00 a 23 |
| **Como eu investigo quando quebra?** | [seção 24](#24---debug-como-investigar-um-problema) |
| **Como eu mudo sem quebrar?** | seções [25](#25---como-adicionar-uma-feature) e [26](#26---como-corrigir-um-bug) |

As três últimas são as que você vai reler. As outras você lê uma vez.

---

## Índice

| # | Assunto | Onde estudar no código |
|---|---------|------------------------|
| [00](#00---visão-geral) | Visão geral | — |
| [01](#01---preparação-do-ambiente) | Preparação do ambiente | `scripts/` |
| [02](#02---arquitetura) | Arquitetura | os 4 `.csproj` em `src/` |
| [03](#03---como-executar) | Como executar | `README.md` |
| [04](#04---mvc-o-fluxo-de-uma-requisição) | MVC | `Web/Controllers/ClientesController.cs` |
| [05](#05---domain-o-coração-do-sistema) | Domain | `Domain/Pedidos/Pedido.cs` |
| [06](#06---ddd-na-prática) | DDD pragmático | `Domain/` |
| [07](#07---injeção-de-dependência) | Injeção de dependência | `Web/App_Start/ConfiguracaoDeDependencias.cs` |
| [08](#08---entity-framework-6) | EF6 | `Infrastructure/Dados/Repositorios/ClienteRepositorio.cs` |
| [09](#09---sql-server) | SQL Server | `Infrastructure/Migrations/` |
| [10](#10---crud-completo) | CRUD | `Categorias` (o mais simples) |
| [11](#11---views-e-razor) | Views e Razor | `Web/Views/Clientes/` |
| [12](#12---bootstrap) | Bootstrap | `Web/Views/Shared/_Layout.cshtml` |
| [13](#13---jquery-e-ajax) | jQuery e AJAX | `Web/Scripts/app/` |
| [14](#14---autenticação) | Autenticação | `Web/Controllers/ContaController.cs` |
| [15](#15---autorização) | Autorização | `Web/Areas/Admin/Controllers/` |
| [16](#16---roles) | Roles | `Infrastructure/Migrations/CargaInicial.cs` |
| [17](#17---2fa-autenticação-em-dois-fatores) | 2FA | `Domain/Seguranca/CodigoDeVerificacao.cs` |
| [18](#18---e-mail) | E-mail | `Infrastructure/Emails/` |
| [19](#19---logging-e-auditoria) | Logging e auditoria | `Infrastructure/Logging/LogSerilog.cs` |
| [20](#20---tratamento-de-erros) | Tratamento de erros | `Web/Filtros/TratamentoDeErroFilter.cs` |
| [21](#21---api-rest) | API REST | `Web/Controllers/Api/ProdutosApiController.cs` |
| [22](#22---jwt) | JWT | `Web/Controllers/Api/TokenController.cs` |
| [23](#23---testes) | Testes | `tests/` |
| [24](#24---debug-como-investigar-um-problema) | Debug | — |
| [25](#25---como-adicionar-uma-feature) | Nova feature | — |
| [26](#26---como-corrigir-um-bug) | Corrigir bug | — |
| [27](#27---upload-de-arquivos) | Upload | `Infrastructure/Arquivos/` |
| [28](#28---área-administrativa) | Admin | `Web/Areas/Admin/` |
| [29](#29---segurança) | Segurança | — |
| [30](#30---performance) | Performance | — |
| [31](#31---preparação-para-produção) | Produção | `Web/Web.Release.config` |
| [32](#32---checklist-final) | Checklist | — |

---

## 00 - Visão geral

### O sistema

**Gestão de Pedidos**: cadastro de clientes e produtos, montagem de pedidos,
controle de estoque, pagamento (simulado), área administrativa e uma API REST.

O domínio foi escolhido porque permite demonstrar situações reais:
regras de negócio com estado (o ciclo de vida do pedido), invariantes
(estoque nunca negativo), concorrência, transações envolvendo várias tabelas,
relatórios e permissões diferentes por perfil.

### O que este projeto NÃO é

Não é uma arquitetura "de referência" para impressionar. Várias decisões aqui
são deliberadamente **mais simples** do que você veria em projetos que exibem
CQRS, MediatR, Event Sourcing e sete camadas.

A pergunta que guiou cada decisão foi:

> "Um desenvolvedor júnior vai entender **por que** isso existe?"

Quando a resposta era não, simplificamos. Os pontos onde escolhemos o caminho
mais simples estão comentados no código, explicando o trade-off.

### Modelo mental que você deve levar daqui

> Cada parte do sistema tem uma responsabilidade. Eu consigo descobrir onde uma
> regra deve ficar, seguir o fluxo de uma requisição, testar meu código, depurar
> um problema e adicionar uma funcionalidade sem espalhar lógica pela aplicação.

---

## 01 - Preparação do ambiente

### O que instalar

| Ferramenta | Versão | Observação |
|------------|--------|------------|
| Visual Studio | 2022 ou superior, Community serve | Workload **"Desenvolvimento para ASP.NET e web"** |
| .NET Framework 4.8 | Developer Pack | Vem com o workload acima |
| SQL Server | LocalDB | Já vem com o Visual Studio |

Para conferir se o LocalDB está disponível:

```powershell
sqllocaldb info
```

Deve listar `MSSQLLocalDB`. Se não listar:

```powershell
sqllocaldb create MSSQLLocalDB
sqllocaldb start MSSQLLocalDB
```

### Setup automático

```powershell
.\scripts\setup.ps1
```

O script restaura os pacotes, compila, cria o banco, aplica as migrations e
insere os dados de exemplo. Veja a seção [03](#03---como-executar) para os
passos manuais equivalentes.

---

## 02 - Arquitetura

### Quatro projetos, uma direção de dependência

```
        ┌─────────────────────────────────────────┐
        │  Web  (MVC 5, Razor, Web API, OWIN)     │  ← apresentação
        └────────────────┬────────────────────────┘
                         │
        ┌────────────────▼────────────────────────┐
        │  Infrastructure  (EF6, Identity, SMTP)  │  ← tecnologia
        └────────────────┬────────────────────────┘
                         │
        ┌────────────────▼────────────────────────┐
        │  Application  (casos de uso)            │  ← orquestração
        └────────────────┬────────────────────────┘
                         │
        ┌────────────────▼────────────────────────┐
        │  Domain  (entidades e regras)           │  ← negócio
        └─────────────────────────────────────────┘
```

**As setas apontam para dentro.** O Domain não conhece ninguém.

O diagrama acima mostra a direção conceitual. O grafo **real** de referências,
conferido nos quatro `.csproj`, é este:

```
Domain            →  nada (nem projeto, nem pacote NuGet)
Application       →  Domain
Infrastructure    →  Domain, Application
Web               →  Domain, Application, Infrastructure
UnitTests         →  Domain, Application
IntegrationTests  →  Domain, Application, Infrastructure, Web
```

(A referência dos testes de integração à `Web` existe por um motivo só: o filtro
anti-forgery precisa de `HttpContext` e da *machine key* reais — veja a
[seção 23](#23---testes).)

Dois pontos que o desenho simplificado esconde:

- a **Web referencia os quatro projetos diretamente**, não só a Infrastructure.
  Ela precisa disso para injetar `IClienteAppServico` (Application), tratar
  `ExcecaoDeDominio` (Domain) e registrar `ClienteRepositorio` no container
  (Infrastructure);
- a **Infrastructure depende da Application**, e não o contrário. Parece
  invertido, mas é exatamente o ponto: quem declara o contrato
  (`Application/Abstracoes/IEnviadorDeEmail.cs`) é a camada de dentro, e quem o
  implementa (`Infrastructure/Emails/EnviadorDeEmailSmtp.cs`) é a de fora.

### Responsabilidade de cada projeto

| Projeto | Contém | NUNCA contém |
|---------|--------|--------------|
| **Domain** | Entidades, Value Objects, regras, invariantes, interfaces de repositório | EF6, MVC, `System.Web`, qualquer pacote NuGet |
| **Application** | Casos de uso, DTOs, contratos de infraestrutura | Regra de negócio, HTTP, EF6 |
| **Infrastructure** | DbContext, mapeamentos, repositórios, e-mail, arquivos, log | Regra de negócio, decisão de apresentação |
| **Web** | Controllers, Views, filtros, ViewModels, configuração | Regra de negócio, SQL, acesso a banco |

### Como isso é *garantido*, e não só combinado

Abra `src/GestaoPedidos.Domain/GestaoPedidos.Domain.csproj`. Repare que:

- não existe `packages.config`;
- as únicas referências são assemblies base do .NET.

**Se alguém tentar usar o DbContext dentro de uma entidade, o projeto não
compila.** A regra deixa de depender de disciplina e passa a ser verificada pelo
compilador. O mesmo vale para o projeto Application.

### Por que não mais camadas?

Quatro projetos já separam o que precisa ser separado. Criar
`Domain.Interfaces`, `Domain.Services`, `Application.Commands`,
`CrossCutting.IoC` só aumentaria a quantidade de arquivos e saltos que você
precisa dar para entender um fluxo, sem separar nada de novo.

---

## 03 - Como executar

Detalhes completos no `README.md`. Em resumo:

```powershell
.\scripts\setup.ps1        # restaura, compila, cria o banco
```

Depois abra `GestaoPedidos.sln` no Visual Studio, defina
**GestaoPedidos.Web** como projeto de inicialização e pressione **F5**.

**Usuário inicial:** `admin@gestaopedidos.local` / `Admin@123456`

A porta configurada é a **44380** (`GestaoPedidos.Web.csproj`); use a URL que o
Visual Studio abrir. A página inicial exige login, então você cai direto em
`/Conta/Login`.

### Os outros scripts

| Comando | O que faz |
|---------|-----------|
| `.\scripts\testar.ps1` | roda as duas suítes |
| `.\scripts\testar.ps1 -Unidade` | só as de unidade (não precisa de banco) |
| `.\scripts\testar.ps1 -Integracao` | só as de integração |
| `.\scripts\database.ps1` | aplica as migrations pendentes |
| `.\scripts\database.ps1 -Script` | **gera o SQL sem executar** — é assim que se aplica migration em produção |
| `.\scripts\database.ps1 -Recriar` | apaga e recria o banco (pede confirmação digitando o nome) |
| `.\scripts\gerar-chaves.ps1` | gera segredos novos para produção |
| `.\scripts\atualizar-csproj.ps1` | re-lista os arquivos no `.csproj` do Web |

### Onde mora cada classe

O projeto usa arquivos com **mais de um tipo** quando os tipos são pequenos e
sempre lidos juntos. Isso reduz a quantidade de arquivos, mas atrapalha quem
procura uma classe pelo nome do arquivo. Guarde esta tabela:

| Se você procura | Abra |
|-----------------|------|
| `CodigoDeVerificacaoRepositorio` | `Infrastructure/Dados/Repositorios/AuditoriaRepositorio.cs` |
| `CategoriaRepositorio` | `Infrastructure/Dados/Repositorios/ProdutoRepositorio.cs` |
| `CategoriaMap` | `Infrastructure/Dados/Mapeamentos/ProdutoMap.cs` |
| `ItemDoPedidoMap`, `PagamentoMap` | `Infrastructure/Dados/Mapeamentos/PedidoMap.cs` |
| `CodigoDeVerificacaoMap` | `Infrastructure/Dados/Mapeamentos/RegistroDeAuditoriaMap.cs` |
| `RelogioDoSistema` | `Infrastructure/Servicos/ConfiguracaoDoWebConfig.cs` |
| `ConfiguracaoDeLog` | `Infrastructure/Logging/LogSerilog.cs` |
| `DashboardController`, `AuditoriaController`, `UsuariosController`, `ControllerAdministrativoBase` | `Web/Areas/Admin/Controllers/ControllersAdmin.cs` |
| `ErroController` | `Web/Controllers/HomeController.cs` |
| `GerenciadorDeUsuarios`, `GerenciadorDeLogin` | `Web/Infraestrutura/GerenciadoresDeIdentidade.cs` |
| `DispensarAntiForgeryAttribute` | `Web/Filtros/ValidarAntiForgeryEmPostAttribute.cs` |
| `ProdutoApiModel` | `Web/Controllers/Api/ProdutosApiController.cs` |
| `ClienteApiModel` | `Web/Controllers/Api/ClientesApiController.cs` |
| `ExcecaoDeRegistroNaoEncontrado`, `ExcecaoDeRegistroDuplicado` | `Domain/Comum/ExcecoesEspecificas.cs` |
| `EnderecoViewModel`, `AlterarEntregaViewModel`, `PedidoListaViewModel` | `Web/Models/PedidoViewModels.cs` |
| `EnderecoDeEntregaInformado` | `Application/Pedidos/PedidoDtos.cs` |
| `PedidoDeTokenModel` | `Web/Controllers/Api/TokenController.cs` |
| `UsuariosListaViewModel`, `UsuarioAdminViewModel`, `AuditoriaListaViewModel`, `ExtensoesDeUsuario` | `Web/Areas/Admin/Controllers/ControllersAdmin.cs` |
| `ProdutoListaViewModel` | `Web/Models/ProdutoViewModels.cs` |
| `CategoriaListaViewModel` | `Web/Models/CategoriaViewModels.cs` |
| Todos os dublês de teste | `tests/GestaoPedidos.UnitTests/Dubles/Dubles.cs` |
| DTOs e filtros de um caso de uso | no mesmo arquivo do `AppServico`, ou em `*Dtos.cs` |

> No Visual Studio, `Ctrl+,` (Ir Para Tudo) encontra qualquer tipo pelo nome,
> independentemente do arquivo. Use isso em vez de navegar pela árvore.

---

## 04 - MVC: o fluxo de uma requisição

### O caminho completo

```
Navegador: GET /Clientes/Detalhes/5
    │
    ▼
[1] ROUTE            Web/App_Start/RouteConfig.cs
    "{controller}/{action}/{id}" → ClientesController.Detalhes(5)
    │
    ▼
[2] FILTROS          Web/App_Start/FilterConfig.cs (globais: anti-forgery, erros)
                     + [Authorize] declarado em cada Controller
    está logado?   anti-forgery → é POST?
    │
    ▼
[3] CONTROLLER       Web/Controllers/ClientesController.cs
    recebe o id, NÃO decide regra, delega
    │
    ▼
[4] APPLICATION      Application/Clientes/ClienteAppServico.cs
    orquestra: busca, valida duplicidade, chama o domínio, grava
    │
    ▼
[5] DOMAIN           Domain/Clientes/Cliente.cs
    aplica a REGRA (nome mínimo, CPF válido, pode comprar?)
    │
    ▼
[6] REPOSITORY       Infrastructure/Dados/Repositorios/ClienteRepositorio.cs
    traduz a intenção em LINQ
    │
    ▼
[7] EF6 → SQL SERVER
    SELECT ... FROM Clientes WHERE Id = @p0
    │
    ▼ (volta)
[8] DTO              Application/Clientes/ClienteDtos.cs
[9] VIEWMODEL        Web/Models/ClienteViewModels.cs
[10] RAZOR           Web/Views/Clientes/Detalhes.cshtml
[11] HTML → Navegador
```

> **Faça isto antes de seguir em frente.** Abra os arquivos das etapas 3 a 6
> lado a lado e siga a chamada `ObterPorId(5)` atravessando as camadas. Dez
> minutos aqui poupam horas depois: é este caminho que você vai percorrer toda
> vez que precisar investigar ou mudar alguma coisa.

### Conceitos, e onde vê-los funcionando

| Conceito | Arquivo |
|----------|---------|
| Routing | `App_Start/RouteConfig.cs` |
| Model Binding | `ClientesController.Index(string termoDeBusca, ...)` |
| ModelState / Validação | `ClientesController.Novo` — o `if (!ModelState.IsValid)` |
| ViewModel | `Models/ClienteViewModels.cs` |
| Partial View | `Views/Shared/_Paginacao.cshtml` |
| Layout | `Views/Shared/_Layout.cshtml` |
| TempData | `Views/Shared/_Alertas.cshtml` |
| ActionResult / 404 | `ClientesController.Detalhes` — `HttpNotFound()` |
| Filtros | `Filtros/TratamentoDeErroFilter.cs` |
| Anti-forgery | `Filtros/ValidarAntiForgeryEmPostAttribute.cs` |
| PRG (Post/Redirect/Get) | `ClientesController.Novo` — `RedirectToAction` |

### ViewBag x ViewData x TempData

| | Vive | Use quando |
|---|------|-----------|
| `ViewBag` / `ViewData` | Só nesta requisição | Passar algo pequeno para a View (uma lista de combo) |
| `TempData` | **Sobrevive a um redirecionamento** | Mensagem de sucesso após um POST |
| **Model tipado** | — | **Sempre que possível.** É o único com verificação em tempo de compilação |

Use `Model` por padrão. `ViewBag` é o caso excepcional, não o normal.

---

## 05 - Domain: o coração do sistema

Leia nesta ordem:

1. **`Domain/Comum/Entidade.cs`** — o que é identidade
2. **`Domain/Comum/ObjetoDeValor.cs`** — o que é valor
3. **`Domain/Clientes/Documento.cs`** — um Value Object que **se paga**
4. **`Domain/Clientes/Cliente.cs`** — um agregado simples
5. **`Domain/Pedidos/Pedido.cs`** — o agregado rico, com invariantes
6. **`Domain/Pedidos/ReservaDeEstoque.cs`** — o único serviço de domínio

### A regra de ouro

> Se uma regra fala sobre **os dados de uma entidade**, ela mora **na entidade**.

```csharp
// ERRADO - regra de negócio no Application Service:
if (pedido.Status != StatusDoPedido.Rascunho)
    throw new Exception("não pode alterar");
pedido.Itens.Add(novoItem);

// CERTO - a entidade protege a si mesma:
pedido.AdicionarItem(produto, quantidade);
```

Na versão errada, cada novo caminho (uma API, uma importação, um job) precisa
**lembrar** de repetir o `if`. Na certa, é impossível furar: não existe outro
caminho para mexer nos itens.

### Entidade anêmica: o anti-padrão mais comum

Uma entidade que é só um saco de propriedades públicas não é um modelo de
domínio — é um DTO com nome bonito. Repare que em todas as entidades deste
projeto os `set` são `private` e as mudanças passam por métodos com **nome de
negócio** (`Finalizar`, `Cancelar`, `BaixarEstoque`).

---

## 06 - DDD na prática

Este projeto usa DDD **de forma pragmática**: pegamos as ideias que resolvem
problemas reais e deixamos de fora a cerimônia.

### O que usamos, e onde

| Conceito | Exemplo no código | Por quê |
|----------|-------------------|---------|
| **Entity** | `Cliente`, `Produto`, `Pedido` | Têm identidade e ciclo de vida |
| **Value Object** | `Dinheiro`, `Email`, `Documento`, `Endereco` | Validação embutida, comparação por conteúdo |
| **Aggregate Root** | `Pedido` (contém `ItemDoPedido` e `Pagamento`) | Precisam ser salvos e validados juntos |
| **Invariante** | "itens só mudam em Rascunho" | É a razão de o agregado existir |
| **Domain Service** | `ReservaDeEstoque` | A regra cruza Pedido **e** vários Produtos |
| **Linguagem ubíqua** | `Finalizar`, `Cancelar`, `BaixarEstoque` | O nome no código é o nome na reunião |

### O que decidimos NÃO usar — e por quê

Isto é tão importante quanto o que usamos.

**Não criamos Value Object para `Cliente.Telefone`.**
Não há nenhuma regra de negócio sobre telefone neste sistema. Um VO ali custaria
uma classe, um mapeamento no EF e um teste, sem proteger nada.

**Não criamos Domain Service para o desconto do pedido.**
O cálculo usa exclusivamente dados do próprio pedido, então mora em
`Pedido.Desconto`. Tirar de lá deixaria a entidade anêmica.
Veja o comentário em `Domain/Pedidos/Pedido.cs`.

**Não criamos repositório genérico `IRepositorio<T>`.**
Um repositório com `Get/Add/Update/Delete/Query` é um `DbSet` com outro nome:
não esconde nada, não expressa o negócio, e ainda tenta parecer arquitetura.
Cada método dos nossos repositórios existe porque um caso de uso precisa dele.

**Não usamos CQRS, MediatR nem eventos de domínio.**
Não há nenhum problema neste sistema que eles resolvam. Pegamos só a ideia útil
de separar leitura de escrita nos **relatórios**
(`Application/Relatorios/IConsultaDeRelatorios.cs`) e paramos aí.

**Não criamos DTO por camada.**
Usamos o mesmo `ClienteDto` na listagem e no detalhe, porque os campos são os
mesmos. Duplicar por simetria é trabalho sem retorno.

### Como escolher o tamanho de um agregado

`Cliente` **não** contém a lista de pedidos. Se contivesse, responder "este
cliente está ativo?" carregaria 10 anos de histórico na memória.

> **Regra prática:** agregados referenciam outros agregados **por Id**.
> Se você precisa de dados de outro agregado para *exibir*, isso é **consulta** —
> e consulta pode juntar o que quiser.

---

## 07 - Injeção de dependência

Container: **Autofac** (compatível com MVC 5 e Web API 2).

Arquivo único de composição:
**`Web/App_Start/ConfiguracaoDeDependencias.cs`**

### A cadeia

```
ClientesController
   pede  IClienteAppServico
            ↓
         ClienteAppServico
            pede  IClienteRepositorio
                     ↓
                  ClienteRepositorio
                     pede  BancoDeDados (DbContext)
```

Você nunca escreve esse encadeamento: o Autofac deduz dos construtores.

### Por que não `new ClienteService()` no Controller?

1. O Controller viraria uma fábrica (teria que montar repositório, DbContext,
   auditoria, relógio e log).
2. Passaria a depender da Infrastructure — invertendo a seta da arquitetura.
3. Testar exigiria um SQL Server de verdade.
4. A decisão de "qual implementação usar" ficaria espalhada por dezenas de
   arquivos, em vez de estar em um só.

### Tempo de vida: onde nascem os bugs

| Lifetime | Use para | Erro clássico |
|----------|----------|---------------|
| `InstancePerRequest` | DbContext, repositórios, serviços de aplicação | — |
| `SingleInstance` | Configuração, log, relógio (sem estado) | **DbContext como singleton**: funciona com 1 usuário e corrompe dados com 2 |
| `InstancePerDependency` | Objetos leves e sem estado | DbContext assim quebra o "tudo ou nada" da transação |

### Quando uma abstração seria exagero

Veja `Application/Pedidos/PedidoAppServico.cs`: o `ReservaDeEstoque` é criado
com `new`, e isso está **certo**. Ele é lógica pura, sem I/O, sem estado e sem
segunda implementação possível.

> A regra não é "nunca use `new`".
> É: **não use `new` para dependências que tocam o mundo externo (banco, rede,
> arquivo, relógio) ou que você precisa trocar.**

Outras abstrações e a justificativa de cada uma:

| Interface | Por que existe |
|-----------|----------------|
| `IEnviadorDeEmail` | **Duas implementações reais** (arquivo em dev, SMTP em produção) |
| `IRelogio` | Permite testar expiração sem esperar 5 minutos |
| `IArmazenamentoDeArquivos` | Disco hoje, storage compartilhado depois |
| `ILogAplicacao` | Mantém a Application livre do Serilog |
| `IUsuarioAtual` | Mantém a Application livre do `HttpContext` |
| `IUnidadeDeTrabalho` | Permite commit sem a Application conhecer o EF6 |

---

## 08 - Entity Framework 6

**Arquivo mais importante:**
`Infrastructure/Dados/Repositorios/ClienteRepositorio.cs`
Os comentários do método `Buscar()` cobrem quase todo problema de performance
que você vai encontrar na vida real.

### O que o DbContext faz

1. Mapeia classes para tabelas
2. Traduz LINQ para SQL
3. **Rastreia alterações** (por isso não existe método `Atualizar`)
4. É a **unidade de trabalho** (1 `SaveChanges` = 1 transação)
5. É um cache de identidade

### IQueryable x IEnumerable: a distinção que mais importa

```csharp
// VIRA SQL — o banco filtra
_contexto.Clientes.Where(c => c.Ativo).Count();
//  SELECT COUNT(*) FROM Clientes WHERE Ativo = 1

// RODA EM MEMÓRIA — traz a tabela inteira e depois filtra
_contexto.Clientes.ToList().Where(c => c.Ativo).Count();
//  SELECT * FROM Clientes     ← 500 mil linhas na memória
```

> Enquanto você encadeia `Where`/`Any`/`Count` sobre um `IQueryable`, tudo vira
> SQL. No momento em que chama `ToList()`, `First()` ou faz `foreach`, a consulta
> **executa** — e o que vier depois roda no servidor de aplicação.

### AsNoTracking

| | Use |
|---|-----|
| **Com** `AsNoTracking()` | Toda consulta só de leitura (listagens, relatórios) |
| **Sem** | Quando vai alterar e salvar |

Esquecer o "sem" é sutil: veja o comentário em
`CodigoDeVerificacaoRepositorio.ObterNaoUtilizados` — que fica em
`Infrastructure/Dados/Repositorios/**AuditoriaRepositorio.cs**`, e não em um
arquivo com o nome da classe (veja a tabela da [seção 03](#03---como-executar)).

Com `AsNoTracking`, o contador de tentativas do 2FA nunca seria gravado, e a
proteção contra força bruta viraria decoração **sem nenhum erro visível**.

### N+1: o problema de performance mais comum com ORM

```csharp
// ERRADO — 1 consulta + 20 consultas
foreach (var item in pedido.Itens)
    var p = _produtos.ObterPorId(item.ProdutoId);

// CERTO — 1 consulta
var produtos = _produtos.ObterPorIds(pedido.Itens.Select(i => i.ProdutoId));
```

Veja `IProdutoRepositorio.ObterPorIds` e o uso em
`PedidoAppServico.Finalizar`.

### Lazy loading: desligado neste projeto

`Infrastructure/Dados/BancoDeDados.cs` desliga o lazy loading.

Com ele ligado, acessar `pedido.Itens` dispara um `SELECT` escondido — dentro de
um `foreach` sobre 100 pedidos, viram 100 consultas sem ninguém escrever uma
linha de consulta. Funciona perfeitamente com 10 registros de teste e derruba a
aplicação em produção.

Desligado, quem precisa de dados relacionados **precisa pedir** com `Include()`.

> **Se uma lista relacionada aparecer vazia sem motivo, a primeira coisa a
> verificar é se falta um `Include`.**
> Existe um teste de integração que demonstra exatamente isso:
> `tests/GestaoPedidos.IntegrationTests/PedidoFluxoTestes.cs` →
> `Sem_include_os_itens_nao_sao_carregados`.

### Concorrência

`Produto` e `Pedido` têm uma coluna `RowVersion` (`IsRowVersion()`). O EF passa
a gerar:

```sql
UPDATE Produtos SET ... WHERE Id = @id AND RowVersion = @rowVersionOriginal
```

Se outra pessoa alterou a linha no meio do caminho, 0 linhas são afetadas e o EF
lança `DbUpdateConcurrencyException` — em vez de sobrescrever silenciosamente o
trabalho do outro usuário.

Tratamento: `PedidoAppServico.Finalizar`.

---

## 09 - SQL Server

### Migrations

O banco é versionado **junto com o código**.

```powershell
# No Console do Gerenciador de Pacotes (Visual Studio):
Add-Migration NomeDaMudanca -ProjectName GestaoPedidos.Infrastructure
Update-Database              -ProjectName GestaoPedidos.Infrastructure

# Gerar o SQL sem executar — USE ISSO EM PRODUÇÃO:
Update-Database -Script      -ProjectName GestaoPedidos.Infrastructure
```

Pela linha de comando: `.\scripts\database.ps1`

### Revisando uma migration antes de aplicar

**Sempre leia o arquivo gerado.** Procure especialmente por:

| Comando | Risco |
|---------|-------|
| `DropColumn` / `DropTable` | **PERDA DE DADOS** |
| `AlterColumn` reduzindo tamanho | Truncamento ou falha |
| Índice em tabela grande | A migration pode levar horas |

> Renomear uma propriedade faz o EF gerar `DropColumn` + `AddColumn`. Os dados da
> coluna **somem**. O correto é trocar à mão por `RenameColumn`.

### Olhando o banco de verdade

```sql
-- Tabelas
SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE';

-- Índices de uma tabela
SELECT i.name, i.is_unique, c.name AS coluna
FROM sys.indexes i
JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
WHERE i.object_id = OBJECT_ID('Clientes');

-- Chaves estrangeiras
SELECT OBJECT_NAME(parent_object_id) AS tabela,
       OBJECT_NAME(referenced_object_id) AS referencia
FROM sys.foreign_keys;

-- Quais migrations já foram aplicadas
SELECT MigrationId FROM __MigrationHistory ORDER BY MigrationId;
```

### Value Objects no banco

Um Value Object **não vira tabela** — vira colunas na tabela do dono
(ComplexType). Confira:

```sql
SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Clientes';
-- Id, Nome, Email, Documento, TipoDeDocumento, Telefone,
-- Logradouro, NumeroDoEndereco, Complemento, Bairro, Cidade, Uf, Cep, ...
```

Mapeamento: `Infrastructure/Dados/Mapeamentos/ClienteMap.cs`

### Índices: por que importam

Sem índice, para achar "todos os clientes ativos" o SQL Server lê a tabela
**inteira** (*table scan*).

Crie índice em: colunas usadas em `WHERE`, chaves estrangeiras, e colunas de
`ORDER BY` de listagem.
**Não** crie em tudo: cada índice deixa `INSERT`/`UPDATE` mais lento e ocupa
espaço.

---

## 10 - CRUD completo

Estude na ordem de complexidade:

| Ordem | Entidade | O que demonstra |
|-------|----------|-----------------|
| 1º | **Categoria** | O esqueleto mínimo. Use como modelo |
| 2º | **Cliente** | Value Objects, duplicidade, transação, auditoria |
| 3º | **Produto** | Upload de arquivo, concorrência |
| 4º | **Pedido** | Agregado rico, múltiplos agregados, estoque |

Compare `CategoriaAppServico` com `ClienteAppServico`: o **padrão é o mesmo**,
mas a quantidade de código acompanha a complexidade real do problema.
Consistência está no desenho; volume está no problema.

---

## 11 - Views e Razor

### Sintaxe essencial

```cshtml
@variavel              @* imprime ESCAPADO (protege contra XSS) *@
@Html.Raw(x)           @* imprime SEM escapar — PERIGOSO *@
@{ ... }               @* bloco de código C# *@
@if / @foreach         @* estruturas de controle *@
@RenderBody()          @* onde a View filha entra no Layout *@
@section Scripts { }   @* script específico da página *@
@* comentário Razor *@ @* não vai para o HTML *@
```

### XSS: a proteção que você pode desligar sem querer

`@cliente.Nome` escapa automaticamente. Se o nome fosse
`<script>alert(1)</script>`, o navegador **exibe o texto** em vez de executar.

**Essa proteção só some se você usar `@Html.Raw()`.** Use apenas com conteúdo
que **você** gerou e sabe ser seguro — nunca com texto vindo do usuário ou do
banco.

O mesmo vale em JavaScript: `.text()` escapa, `.html()` não.
Veja `Web/Scripts/app/pedidos.js`.

### Organização

| Arquivo | Papel |
|---------|-------|
| `Views/Shared/_Layout.cshtml` | Molde de todas as telas |
| `Views/_ViewStart.cshtml` | Define o layout padrão |
| `Views/Shared/_Alertas.cshtml` | Mensagens de sucesso/erro |
| `Views/Shared/_Paginacao.cshtml` | Paginação reutilizável |
| `Views/Web.config` | Namespaces do Razor + **bloqueio de acesso direto às Views** |

### Um formulário serve "Novo" e "Editar"

`Views/Clientes/Formulario.cshtml` atende as duas telas. Duplicar em dois
arquivos quase iguais significaria corrigir todo ajuste em dois lugares — e
esquecer um deles.

### Validação: duas camadas, papéis diferentes

| Camada | Onde | Papel |
|--------|------|-------|
| **Cliente** (navegador) | DataAnnotations + `_ScriptsDeValidacao` | **Experiência**. Pode ser burlada |
| **Servidor** | `ModelState` + Value Objects + entidades | **Garantia**. É o que protege |

> Validação no cliente é conveniência. Validação no servidor é segurança.
> Você precisa das duas, e nunca só da primeira.

### Uma armadilha do Razor que você vai encontrar

Blocos de código aninhados dentro de `if`/`else`, e chaves dentro do cabeçalho
de um `foreach`, às vezes confundem o analisador. O erro que aparece —
`Unexpected "{" after "@" character` — aponta para uma linha **diferente** da
causa real.

Solução: prepare os dados no bloco `@{ }` do topo da View e deixe o markup só
desenhando. Veja o comentário no topo de `Views/Clientes/Index.cshtml`.

---

## 12 - Bootstrap

Versão **5.3**. As telas usam apenas classes utilitárias do framework.

| Componente | Exemplo |
|------------|---------|
| Grid | `row` / `col-md-6` |
| Card | `Views/Clientes/Detalhes.cshtml` |
| Tabela | `table table-striped align-middle` |
| Badge | `Views/Pedidos/Index.cshtml` (cor por status) |
| Alerta | `Views/Shared/_Alertas.cshtml` |
| **Modal** | `Views/Pedidos/Detalhes.cshtml` (cancelamento) |
| Navbar + dropdown | `Views/Shared/_Layout.cshtml` |

### CSS próprio

`Content/site.css` contém **apenas** o que o Bootstrap não resolve — com destaque
para a ponte entre as classes de validação do ASP.NET
(`input-validation-error`) e as do Bootstrap 5.

> Antes de escrever CSS, verifique se já existe uma classe utilitária.
> Reescrever o que o framework faz é o caminho mais rápido para um CSS que
> ninguém entende.

### A cor do badge não fica na View nem no domínio

Fica em `Web/Models/AuxiliarDeStatus.cs`. Na View seria um `switch` repetido em
duas telas; no domínio, a entidade `Pedido` passaria a conhecer classes CSS do
Bootstrap.

---

## 13 - jQuery e AJAX

### Organização

```
Scripts/app/comum.js      → comportamentos globais (confirmação, duplo envio)
Scripts/app/mascaras.js   → CPF/CNPJ, CEP, telefone
Scripts/app/pedidos.js    → autocomplete de clientes via AJAX
```

E eles **não vão todos juntos** (`App_Start/BundleConfig.cs`):

| Bundle | Contém | Carregado em |
|--------|--------|--------------|
| `~/bundles/app` | `comum.js`, `mascaras.js` | **todas** as páginas (`_Layout.cshtml`) |
| `~/bundles/pedidos` | `pedidos.js` | só em `Pedidos/Novo.cshtml`, via `@section Scripts` |

Por que separar? Porque `pedidos.js` serve a **uma** tela. No bundle comum, ele
era baixado, lido e executado em toda página do sistema — inclusive na tela de
login — para procurar um elemento `[data-autocomplete-cliente]` que só existe
em um lugar.

> Não é questão de bytes: é a regra de **só executar código onde ele faz
> sentido**. Script de tela carrega na tela.

**`pedidos.js` é usado pela tela de novo pedido** (`Views/Pedidos/Novo.cshtml`),
no campo de escolha do cliente.

Vale saber por que ele existe. Aquela tela tinha um `<select>` comum, preenchido
pelo Controller com `TamanhoDaPagina = 100`. Funciona — até o cliente número
101 ser cadastrado. A partir dali ele simplesmente **não existe** para quem
vende: o combo não o mostra, nada falha, nada avisa, e o vendedor conclui que o
cadastro não foi feito.

Trocar pelo autocomplete resolveu três coisas de uma vez:

1. qualquer cliente é alcançável, com qualquer tamanho de base;
2. a tela carrega mais rápido — não há 100 `<option>` no HTML inicial;
3. o `PedidosController` **perdeu** a dependência de `IClienteAppServico`, que
   existia só para preencher aquele combo.

O item 3 é o mais interessante: uma dependência que existe apenas para alimentar
um controle de tela quase sempre indica que a tela está resolvendo do jeito
errado. A lista de parâmetros do construtor é um termômetro barato de
acoplamento — use-o.

**Não existe `<script>` solto dentro das Views.** Script inline não é
reaproveitável, não entra no bundle, não é cacheado e é ruim de depurar.

### O padrão `data-*` em vez de `onclick`

As Views **marcam** o elemento (`data-confirmar`, `data-mascara`) e o JavaScript
encontra os elementos por esse atributo. HTML e comportamento ficam separados.

### A regra mais importante

> **Nenhuma regra de negócio em JavaScript.**

JavaScript roda no computador do usuário e é totalmente controlável por ele.
Calcular desconto, decidir se um pedido pode ser finalizado ou conferir permissão
no JavaScript é o mesmo que não conferir nada.

O que o JS faz aqui: confirmar ação, aplicar máscara, mostrar "carregando",
buscar sugestões. **Toda decisão que importa acontece no servidor.**

### AJAX e anti-forgery: um token, dois transportes

O filtro global (`ValidarAntiForgeryEmPostAttribute`) exige token em **todo**
POST, PUT e DELETE, inclusive via AJAX.

O token é sempre o **mesmo par** (cookie + token de requisição). O que muda é
apenas como o token de requisição viaja:

| Origem | Como o token chega | Quem monta |
|--------|--------------------|------------|
| Formulário | campo oculto `__RequestVerificationToken` no corpo | `@Html.AntiForgeryToken()` na View |
| AJAX | cabeçalho `RequestVerificationToken` | `$.ajaxSetup` em `comum.js` |

**Por que o AJAX não usa o campo?** Porque uma chamada AJAX normalmente envia
JSON, e não um formulário codificado — não existe "campo oculto" dentro de um
corpo JSON. O cabeçalho é o caminho padrão nesse caso.

O servidor entende os dois: se o cabeçalho está presente, ele valida com
`AntiForgery.Validate(cookieToken, tokenDoCabecalho)`; se não, usa a sobrecarga
sem argumentos, que lê o campo do formulário.

> **O cabeçalho enfraquece a proteção?** Não. O que impede o CSRF é o atacante
> não conseguir **ler** o nosso cookie (regra de same-origin), e portanto não
> conseguir produzir o token correspondente — isso vale igual para campo e para
> cabeçalho. Um site de terceiros ainda esbarra em outra barreira: não consegue
> sequer *adicionar* cabeçalho customizado numa requisição cross-origin sem
> passar pelo preflight do CORS, que este projeto não habilita.

**Pré-requisito para o AJAX:** a página precisa ter um `@Html.AntiForgeryToken()`
em algum lugar, senão não há de onde ler o token.

#### Este trecho já esteve quebrado — e a lição vale mais que o código

Durante a auditoria descobriu-se que o `comum.js` mandava o token no cabeçalho e
o servidor validava **apenas** o campo do formulário. Os dois lados existiam, o
código parecia completo, e a proteção não funcionava para AJAX nenhum.

Ninguém percebeu porque **não havia nenhum POST via AJAX no projeto** — o defeito
só apareceria no dia em que alguém escrevesse o primeiro.

Hoje existem 11 testes automatizados cobrindo isso
(`tests/GestaoPedidos.IntegrationTests/AntiForgeryTestes.cs`): token válido no
cabeçalho, token válido no campo, ausente, adulterado, cookie sem token, token
sem cookie, e par trocado.

> É a mesma lição da [seção 17](#17---2fa-autenticação-em-dois-fatores):
> **"está configurado" não é o mesmo que "está funcionando".** Metade de uma
> proteção parece proteção inteira até alguém testar de ponta a ponta.

### Debounce

`pedidos.js` espera 300 ms antes de buscar. Sem isso, digitar "padaria" (7
letras) dispararia 7 consultas ao banco, e as respostas poderiam chegar fora de
ordem.

---

## 14 - Autenticação

Mecanismo: **ASP.NET Identity + OWIN cookie**.

### Autenticação ≠ Autorização

| | Pergunta | Onde |
|---|---------|------|
| **Autenticação** | "Quem é você?" | `ContaController`, `GerenciadorDeLogin` |
| **Autorização** | "O que você pode?" | `[Authorize]` nos Controllers |

Estar autenticado **não** significa poder tudo.

### Fluxo de login

```
[Login] e-mail + senha
   │
   ├── senha errada ─────► conta a tentativa (lockout) + mensagem VAGA
   │
   └── senha certa
        │
        ├── 2FA desligado ─► cria o cookie de sessão. FIM.
        │
        └── 2FA ligado
             │
             └─► redireciona para [EnviarCodigo]   ← veja a nota abaixo
                  │
                  ├── gera código de 6 dígitos (aleatório criptográfico)
                  ├── grava o HASH no banco
                  ├── envia por e-mail
                  └─► [VerificarCodigo]
                        │
                        ├── correto ─► cria o cookie de sessão. FIM.
                        └── errado  ─► conta a tentativa (máx. 5)
```

> **Detalhe que causa muito tempo perdido:** o cookie temporário de 2FA é escrito
> na **resposta**, então não existe ainda na **requisição** atual. Por isso o
> fluxo precisa **redirecionar** antes de tentar identificar o usuário. Fazer
> tudo na mesma action devolve `null` e joga o usuário de volta no login, sem
> explicação. Veja o comentário em `ContaController.Login`.

### O que o Identity já resolve (e você não deve reimplementar)

| Recurso | Para quê |
|---------|----------|
| `PasswordHash` | PBKDF2 + salt. **Senha nunca em texto puro** |
| `SecurityStamp` | Trocar a senha invalida as outras sessões — mas veja a ressalva abaixo |
| `AccessFailedCount` | Base do bloqueio por força bruta |
| `TwoFactorEnabled` | Liga/desliga o 2FA por usuário |
| `EmailConfirmed` | E-mail verificado |

> **A invalidação de sessões não é instantânea.** Quem confere o `SecurityStamp`
> é o `OnValidateIdentity`, configurado com `validateInterval: 30 minutos` em
> `Startup.Auth.cs`. Então trocar a senha derruba as outras sessões **em até 30
> minutos**, não na hora. É a mesma janela descrita na
> [seção 16](#16---roles) para roles, e por isso a mensagem de sucesso em
> `PerfilController.AlterarSenha` fala no futuro.

### Os números concretos da autenticação

Todos conferidos no código — não decore, mas saiba onde cada um mora:

| Parâmetro | Valor | Onde |
|-----------|-------|------|
| Duração da sessão | 8 horas, deslizante | `Startup.Auth.cs` (`ExpireTimeSpan`, `SlidingExpiration`) |
| Revalidação da identidade | 30 minutos | `Startup.Auth.cs` (`validateInterval`) |
| Cookie temporário de 2FA | 10 minutos | `Startup.Auth.cs` (`UseTwoFactorSignInCookie`) |
| Bloqueio por tentativas | 5 erros → 15 min | `GerenciadoresDeIdentidade.cs` |
| Senha mínima | 8 caracteres, com maiúscula, minúscula, dígito e símbolo | `GerenciadoresDeIdentidade.cs` (`PasswordValidator`) |
| Link de redefinição de senha | 6 horas | `GerenciadoresDeIdentidade.cs` (`TokenLifespan`) |
| Código de 2FA / confirmação | 5 minutos, 5 tentativas | `Domain/Seguranca/CodigoDeVerificacao.cs` |
| Token JWT da API | 30 minutos | `Web.config` (`Jwt:DuracaoEmMinutos`) |

### Confirmação de e-mail: onde ela é exigida de verdade

Esta é uma fonte de confusão, então vale a precisão. O cadastro cria o usuário
com `EmailConfirmed = false` e envia um **código de 6 dígitos** (não um link).
Mas o login das telas **não exige a confirmação**: `ContaController.Login` chama
`PasswordSignInAsync`, que não olha esse campo.

A confirmação é exigida em exatamente três pontos:

| Onde | O que acontece sem confirmar |
|------|------------------------------|
| `POST /api/token` | 401 — não emite token |
| `ContaController.EsqueciSenha` | não envia o e-mail de redefinição (mas responde a mesma mensagem, para não revelar nada) |
| `ProvedorDeSegundoFator` | **o 2FA é silenciosamente ignorado** — ver [seção 17](#17---2fa-autenticação-em-dois-fatores) |

> O terceiro caso é o perigoso, e é por isso que a tela de perfil mostra o estado
> da confirmação de e-mail ao lado da opção de 2FA.

### Mensagens propositalmente vagas

O login responde **"E-mail ou senha inválidos"**, nunca "este e-mail não existe".

Se diferenciasse, um atacante testaria uma lista de e-mails e descobriria quais
existem no sistema (*enumeração de usuários*) — o que já é um vazamento e ainda
direciona o ataque apenas para contas reais.

O mesmo cuidado vale em `EsqueciSenha`, que é uma tela **pública**.

### Bloqueio por tentativas

5 erros → 15 minutos bloqueado.

Por que não bloqueio permanente? Porque viraria uma arma: qualquer um erraria a
senha 5 vezes de propósito para trancar a conta da vítima.

---

## 15 - Autorização

```csharp
[Authorize]                            // logado (qualquer perfil)
[Authorize(Roles = "Administrador")]   // logado E administrador
[AllowAnonymous]                       // público
```

### Segurança por construção, não por disciplina

Todos os controllers administrativos herdam de
`ControllerAdministrativoBase`, que já carrega
`[Authorize(Roles = "Administrador")]`.

Se dependesse de repetir o atributo em cada controller, um controller novo criado
sem ele ficaria acessível a qualquer usuário logado — e **nada quebraria, nada
avisaria**.

> Prefira sempre o padrão seguro **por construção** ao padrão seguro **por
> disciplina**.

### Esconder o menu NÃO é segurança

```cshtml
@if (User.IsInRole("Administrador")) { ... }   @* isto é cosmético *@
```

Qualquer pessoa digita `/Admin/Usuarios` na barra de endereços. Quem protege é o
`[Authorize]` no servidor. O mesmo vale para os botões de ação na tela de pedido.

### 401 x 403

| Código | Significa |
|--------|-----------|
| **401** Unauthorized | "Não sei quem você é" → faça login |
| **403** Forbidden | "Sei quem você é, mas você não pode" |

São trocados o tempo todo. Veja `Views/Erro/AcessoNegado.cshtml`.

---

## 16 - Roles

Dois perfis, criados na carga inicial
(`Infrastructure/Migrations/CargaInicial.cs`):

| Role | Pode |
|------|------|
| **Administrador** | Tudo, incluindo `/Admin`, exclusão de categorias e **escrita no catálogo de produtos** |
| **Vendedor** | Clientes, categorias e pedidos; produtos **só leitura** |

A escrita em produtos é exclusiva do Administrador **nas telas e na API**
(`ProdutosController` e `ProdutosApiController` carregam o mesmo
`[Authorize(Roles = "Administrador")]` nas actions de escrita). O motivo e a
armadilha de deixar as duas portas divergirem estão na
[seção 21](#21---api-rest).

**Por que só dois?** Porque só existem dois perfis reais neste sistema. Criar
"Gerente", "Supervisor" e "Auditor" sem que ninguém os use seria complexidade
decorativa. Papel se cria quando alguém precisa dele.

### Uma armadilha do seed que custou o bloqueio do administrador

O seed cria o administrador com um `UserManager` montado à mão, porque a camada
Infrastructure não conhece o `GerenciadorDeUsuarios` da Web. Consequência: ele
**não herda as políticas** configuradas lá — inclusive
`UserLockoutEnabledByDefault`.

O resultado era silencioso e grave: a coluna `AspNetUsers.LockoutEnabled` ficava
`0` para o administrador, e com ela em `0` o `IsLockedOutAsync` **sempre**
devolve `false`. A conta mais visada do sistema aceitava tentativas de senha
ilimitadas, na tela e na API, enquanto `/Admin/Usuarios` mostrava "não
bloqueado" e a documentação prometia "5 tentativas, 15 minutos".

Usuários criados pelo cadastro público nunca tiveram esse problema — eles passam
pelo `GerenciadorDeUsuarios`. O furo era exclusivo de quem instalasse o sistema e
usasse a conta padrão.

Veja `CargaInicial.CriarAdministrador`: hoje a política é definida
explicitamente, e há uma autocorreção para bancos instalados antes do conserto.

> **Lição:** quando um objeto é construído em dois lugares diferentes, as
> políticas precisam ser aplicadas nos dois. Ou, melhor ainda, o objeto deveria
> ser construído em um lugar só.

### Cadastro público nunca escolhe a própria role

`ContaController.Registrar` sempre atribui **Vendedor**. Promoção é feita por
outro administrador em `/Admin/Usuarios` — e é **auditada**.

### O último administrador não pode se remover

`UsuariosController.AlterarPermissao` impede. Sem isso, o sistema ficaria sem
ninguém capaz de administrá-lo, e a recuperação exigiria mexer direto no banco.

### Claims e a janela de 30 minutos

As roles vão para o cookie como *claims*, então o sistema não consulta o banco a
cada requisição. **Consequência:** se um administrador remover sua role agora,
seu cookie continua dizendo que você é admin até a revalidação.

`Startup.Auth.cs` revalida a identidade a cada 30 minutos
(`validateInterval`). É um equilíbrio entre segurança e custo — e você precisa
saber que essa janela existe.

---

## 17 - 2FA (autenticação em dois fatores)

**Arquivo central:** `Domain/Seguranca/CodigoDeVerificacao.cs`

Toda a segurança está **na entidade**, não espalhada pelo controller.

### As seis regras da entidade

| # | Regra | Protege contra |
|---|-------|----------------|
| 1 | Código **nunca** gravado em texto puro | Vazamento do banco |
| 2 | Hash **HMAC-SHA256** com chave do servidor | Força bruta sobre o hash vazado |
| 3 | Expira em **5 minutos** | Janela de ataque |
| 4 | Máximo **5 tentativas** | Força bruta (são só 1.000.000 de códigos) |
| 5 | **Uso único** | Reaproveitamento de código interceptado |
| 6 | Comparação em **tempo constante** | *Timing attack* |

### E as duas regras do serviço

Estas duas a entidade não teria como aplicar sozinha, porque dependem de olhar
para **os outros códigos** do mesmo usuário. Moram em
`Application/Seguranca/ServicoDeCodigoDeVerificacao.cs`:

| # | Regra | Protege contra |
|---|-------|----------------|
| 7 | Gerar um código novo **invalida todos os anteriores** | Vários códigos válidos ao mesmo tempo — pedir "reenviar" 5 vezes multiplicaria as chances de acerto |
| 8 | **Máximo 5 envios por 15 minutos**, por usuário e propósito | Usar o sistema como arma de spam contra o e-mail de alguém (e queimar a reputação do nosso SMTP) |

O limite da regra 8 vem da chave `Seguranca:LimiteDeCodigosPorJanela` no
`Web.config`; a janela de 15 minutos é uma constante do serviço. Quando estoura,
`GerarEEnviar` devolve `false` e a tela responde *"Muitas solicitações de código"*
— **sem dizer quantos envios faltam**, o que só ajudaria quem está abusando.

### Quando o 2FA simplesmente não acontece

`ProvedorDeSegundoFator.IsValidProviderForUserAsync` devolve
`TwoFactorEnabled && EmailConfirmed`. Faltando **qualquer um dos dois**, o
Identity conclui que não há segundo fator aplicável e faz o login direto.

| Situação | 2FA é aplicado? |
|----------|-----------------|
| `TwoFactorEnabled` ligado, e-mail confirmado | Sim |
| `TwoFactorEnabled` ligado, e-mail **não** confirmado | **Não** — e a tela continua mostrando o 2FA como ativo |
| Login pela API (`POST /api/token`) | **Sim** — ver abaixo |

### O 2FA na API

A regra do sistema é **uma só**: se o usuário ligou o segundo fator, a senha
sozinha não dá acesso — por nenhuma porta. O que muda entre a web e a API é
apenas como o estado intermediário é carregado:

| | Nas telas (cookie) | Na API (JWT) |
|---|---|---|
| Depois da senha | cookie **temporário** de 2FA (10 min) | nada: a API é sem estado |
| O que o usuário faz | digita o código na tela | repete a chamada com `codigo` |
| O servidor "lembra"? | sim, pelo cookie assinado | não |

```
POST /api/token  { email, senha }
   → 401  { "erro": "...", "segundoFatorNecessario": true }   + código por e-mail

POST /api/token  { email, senha, codigo }
   → 200  { "access_token": "..." }
```

**Por que a segunda chamada repete e-mail e senha?** Porque a API não tem sessão.
Se aceitasse `codigo` sozinho, quem interceptasse um código de 6 dígitos entraria
sem saber a senha — o segundo fator viraria o **único** fator. Repetir a senha
garante que os dois fatores são apresentados juntos.

**Por que reaproveitamos o mesmo código das telas?** Porque a regra é a mesma e
mora no domínio (`Domain/Seguranca/CodigoDeVerificacao.cs`): hash HMAC, 5
minutos, 5 tentativas, uso único, invalidação do anterior e limite de envios.
Escrever um segundo mecanismo "para a API" duplicaria seis regras de segurança —
e a cópia divergiria na primeira manutenção.

> **Este é o ponto da arquitetura em camadas.** O domínio não sabe o que é cookie
> nem o que é JWT, então serve aos dois sem alteração.

### Bloqueio por tentativas vale nas duas portas

Um detalhe que passou despercebido por muito tempo neste projeto: o
`TokenController` usava `UserManager.FindAsync(email, senha)`, que **não**
incrementa `AccessFailedCount` nem consulta o bloqueio.

O efeito: a tela travava a conta em 5 tentativas e a API aceitava tentativas
**ilimitadas na mesma conta**. Um atacante simplesmente ignoraria a tela.

Hoje a API confere `IsLockedOutAsync`, chama `AccessFailedAsync` a cada senha
errada e zera o contador quando a senha confere — a mesma política, aplicada nas
duas portas.

> **Uma proteção vale pela porta mais fraca, não pela mais forte.** Sempre que
> existir mais de um caminho de autenticação, verifique os dois.

### Por que HMAC e não SHA-256 puro?

O código tem 6 dígitos = 1 milhão de possibilidades. Um SHA-256 simples seria
quebrado em segundos se o banco vazasse (basta gerar o hash dos 1.000.000 de
códigos e comparar).

Com HMAC, o atacante **também precisa da chave secreta**, que não está no banco —
fica na configuração do servidor. Isso se chama *pepper*.

### Por que não PBKDF2/BCrypt, como em senha?

As ameaças são diferentes. Senha vive por anos e é reutilizada pelo usuário em
outros sites → precisa de hash lento. Este código vive 5 minutos, permite 5
tentativas e é descartado. Usar PBKDF2 aqui só deixaria cada login lento sem
ganho prático.

### Onde o código em texto puro existe

**Apenas** na variável local `codigoEmTextoPuro` de
`ServicoDeCodigoDeVerificacao.GerarEEnviar` (gerada, passada ao hash e passada ao
e-mail) e no corpo do e-mail. Nunca em log, nunca na URL, nunca em `TempData`,
nunca no banco.

### Uma armadilha silenciosa e perigosa

O `SignInManager` só exige o segundo fator se houver um **provedor registrado**.
Sem `RegisterTwoFactorProvider(...)`, a coluna `TwoFactorEnabled` fica marcada, a
tela mostra o 2FA ativo — **e a senha sozinha continua entrando**. Nada falha,
nada avisa.

Veja `Web/Infraestrutura/ProvedorDeSegundoFator.cs`.

> **Lição geral:** proteção de segurança precisa ser **testada de ponta a ponta**.
> "Está configurado" não é o mesmo que "está funcionando".

### Testando o 2FA localmente

1. Entre como `admin@gestaopedidos.local` (esse usuário já vem com o e-mail
   confirmado — sem isso o passo 2 não teria efeito)
2. Perfil → marque "Autenticação em dois fatores" → Salvar
3. Saia e entre de novo
4. Abra a pasta `src/GestaoPedidos.Web/App_Data/Emails/`
5. O arquivo `.eml` mais recente contém o código
6. Digite o código

Vale testar também os caminhos de erro, que são onde as regras aparecem:

| Teste | Resultado esperado |
|-------|--------------------|
| Digitar o código errado 5 vezes | *"Número máximo de tentativas excedido"* |
| Esperar mais de 5 minutos | *"O código expirou"* |
| Usar o mesmo código duas vezes | *"Este código já foi utilizado"* |
| Clicar em "reenviar" e usar o código **antigo** | Recusado — o novo invalidou o anterior (regra 7) |
| Pedir código 6 vezes seguidas | *"Muitas solicitações de código"* (regra 8) |

---

## 18 - E-mail

**O melhor exemplo de injeção de dependência do projeto**: duas implementações
reais do mesmo contrato, escolhidas por configuração.

| Implementação | Arquivo | Quando | O que faz |
|---------------|---------|--------|-----------|
| `EnviadorDeEmailEmArquivo` | `Infrastructure/Emails/EnviadorDeEmailEmArquivo.cs` | Desenvolvimento | Grava um `.eml` em `App_Data/Emails` |
| `EnviadorDeEmailSmtp` | `Infrastructure/Emails/EnviadorDeEmailSmtp.cs` | Produção | Envia por SMTP |

> A pasta é `Emails/`, no plural. O contrato fica em
> `Application/Abstracoes/IEnviadorDeEmail.cs`.

### Trocar não exige mudar código

```xml
<!-- Web.config -->
<add key="Email:Provedor" value="Arquivo" />   <!-- ou "Smtp" -->
```

Quem decide é o container: `ConfiguracaoDeDependencias.RegistrarServicosDeInfraestrutura`.
Nenhuma linha de `ServicoDeCodigoDeVerificacao` sabe disso — ele só conhece a
interface.

### Por que o modo arquivo importa

Um desenvolvedor novo clona o repositório, aperta F5 e testa o 2FA inteiro: sem
conta de e-mail, sem senha de aplicativo, sem internet. E evita mandar e-mail de
teste para um endereço real por engano — algo que acontece toda hora com base de
produção copiada para homologação.

### Onde os corpos de e-mail são montados

**Não existe** uma camada central de modelos de e-mail neste projeto. São dois
lugares, e só dois:

| Arquivo | Método | O que monta |
|---------|--------|-------------|
| `Application/Seguranca/ServicoDeCodigoDeVerificacao.cs` | `MontarMensagem` | código de 2FA e de confirmação de e-mail |
| `Web/Controllers/ContaController.cs` | `EnviarEmailDeRedefinicao` | link de redefinição de senha |

Os dois montam HTML por concatenação, e isso é seguro **por um motivo
específico**: nenhum dos dois interpola texto digitado por um usuário. Um
interpola um código numérico gerado pelo sistema; o outro, um link já passado
por `HttpUtility.HtmlAttributeEncode`.

> **Se você criar um e-mail que inclua nome, endereço ou qualquer texto vindo do
> banco, a responsabilidade de escapar passa a ser sua.** `CorpoHtml` é HTML de
> verdade: o Razor não está no caminho para proteger você aqui.

### Limitação assumida do envio SMTP

O envio é **síncrono**: a requisição do usuário espera o servidor SMTP responder.
Em um sistema com volume real, o certo seria enfileirar a mensagem e ter um
processo separado enviando, com política de *retry*.

Não fizemos porque exigiria mais um processo e uma tabela, sem ensinar nada sobre
camadas. Mas **saber o limite do que você escreveu faz parte do trabalho**.

---

## 19 - Logging e auditoria

### São coisas diferentes

| | **Log técnico** | **Auditoria de negócio** |
|---|---|---|
| Onde | `App_Data/Logs/*.log` (Serilog) | Tabela `RegistrosDeAuditoria` |
| Público | Desenvolvedor, suporte | Gestor, cliente, jurídico |
| Pergunta | "Por que quebrou?" | "Quem alterou este preço?" |
| Retenção | Some na rotação (30 dias) | Precisa durar anos |
| Transação | Sem garantia | **Mesma transação do fato** |

O ponto do "mesma transação" é o que mais importa: se a alteração for desfeita
por um erro, o registro de auditoria precisa ser desfeito junto. Um log em
arquivo não daria essa garantia — e a trilha **mentiria**.

### Log estruturado

```csharp
// RUIM  — cada mensagem é um texto único, só dá para procurar com Ctrl+F
_log.Informacao("Cliente " + id + " criado");

// BOM   — "ClienteId" vira um CAMPO consultável
_log.Informacao("Cliente criado. Id={ClienteId}", id);
```

### Níveis

| Nível | Use para |
|-------|----------|
| `Informacao` | Fatos de negócio relevantes |
| `Aviso` | Algo estranho, mas a aplicação seguiu |
| `Erro` | Falhou e alguém precisa olhar. **Sempre com a exceção junto** |
| `Seguranca` | Login, logout, falha de autenticação, mudança de permissão |

### O que NUNCA registrar

- senha, nem "só para depurar"
- token JWT completo (quem tem o log, tem a sessão)
- **código 2FA** (quem tem o log, passa pelo segundo fator)
- dado pessoal além do necessário

> Trate o arquivo de log como **público**: ele vai para ferramentas de terceiros,
> é lido por muita gente e fica guardado por muito tempo.

Procure por `codigo` em `ServicoDeCodigoDeVerificacao.cs`: registramos **que** um
código foi enviado, nunca **qual**.

### Por que a auditoria é explícita e não automática no `SaveChanges`

É tentador: um `override` e tudo ficaria auditado "de graça". Mas o interceptador
vê *"UPDATE na tabela Clientes, coluna Ativo de 1 para 0"* — isso não é
informação de negócio.

A trilha útil diz *"Fulano INATIVOU o cliente Padaria do João"*, e esse
significado só quem chama conhece. A chamada explícita custa uma linha e deixa
visível o que está sendo gravado.

### `Registrar()` não grava — e essa é a armadilha

`IAuditoriaServico.Registrar` apenas **adiciona** o registro ao contexto. Quem
grava é a Unidade de Trabalho.

Isso é proposital: é o que permite a auditoria entrar na **mesma transação** do
fato auditado. Nos casos de uso do domínio funciona sozinho, porque o próprio
caso de uso chama `Salvar()` no fim.

**Fora de um caso de uso, era uma armadilha.** O `UsuariosController` da área
Admin chamava `Registrar(...)` e nunca `Salvar()` — resultado: a permissão
mudava, a tela dizia "Permissões atualizadas" e o registro era **descartado em
silêncio**. O controller mais sensível do sistema tinha trilha vazia.

Por que justamente ali? Porque aquele controller **não tem caso de uso**: quem
persiste a mudança de permissão é o `UserManager` do Identity, por outro
caminho. Não havia nenhum `Salvar()` no fim do método para a auditoria pegar
carona.

### A correção não foi "lembrar de chamar `Salvar()`"

A primeira versão da correção acrescentou um `GravarAuditoria()` privado no
controller. Resolvia o caso — e deixava **a mesma armadilha armada** para a
próxima action que alguém criasse ali.

A correção definitiva foi um segundo método no serviço:

```csharp
void Registrar(...);          // entra na transação de quem chamou
void RegistrarEGravar(...);   // abre a própria gravação
```

Agora não há o que lembrar. Quem tem transação própria usa o primeiro; quem não
tem usa o segundo.

| Use | Quando | Garantia |
|-----|--------|----------|
| `Registrar` | dentro de um caso de uso que já grava a mudança de negócio | fato e trilha na **mesma** transação — não existe "cliente inativado sem registro de quem inativou" |
| `RegistrarEGravar` | fora de um caso de uso (área Admin) | a trilha é gravada; **não** há transação única com o fato |

> **Prefira sempre tornar o erro impossível a confiar que alguém vai lembrar.**
> É a mesma ideia do anti-forgery global e da classe base do Admin
> ([seção 29](#29---segurança)).

Os testes em `AuditoriaPersistenciaTestes.cs` fixam o contrato nos três sentidos:
`Registrar` sozinho **não** grava, `Registrar` + `Salvar` grava, e
`RegistrarEGravar` grava sem depender de quem chamou. Se alguém "simplificar" o
segundo método transformando-o num apelido do primeiro, o teste fica vermelho —
e o defeito para no build, em vez de reaparecer como trilha vazia meses depois.

> **Uma limitação honesta:** naquele controller a requisição tem *dois*
> `DbContext` — o do Autofac (auditoria) e o do OWIN (`UserManager`). Então a
> mudança de permissão e o registro de auditoria vão em transações **diferentes**.
> Isso não vale para as entidades do domínio, onde tudo passa por um contexto só.
> O comentário no código explica por que não unificamos.

---

## 20 - Tratamento de erros

**Arquivos:** `Web/Filtros/TratamentoDeErroFilter.cs` (MVC) e
`TratamentoDeErroApiFilter.cs` (API).

### Dois tipos de erro

| Tipo | Significa | Resposta | Mensagem |
|------|-----------|----------|----------|
| `ExcecaoDeDominio` | O usuário tentou algo que o negócio não permite | 400 / mensagem na tela | **Pode** ser mostrada |
| Qualquer outra | Bug, banco fora do ar, null reference | 500 + log completo | **Nunca** mostrada |

Essa separação é o que permite dar mensagens úteis sem expor detalhes internos.

### Três tipos, e não um

Nem toda violação de regra merece o mesmo status HTTP. Por isso `ExcecaoDeDominio`
tem duas filhas, em `Domain/Comum/ExcecoesEspecificas.cs`:

| Tipo | Status na API | Quando |
|------|---------------|--------|
| `ExcecaoDeRegistroNaoEncontrado` | **404** | "o recurso pedido não existe" |
| `ExcecaoDeRegistroDuplicado` | **409** | "já existe um registro com esse valor único" |
| `ExcecaoDeDominio` | **400** | qualquer outra regra de negócio violada |

**Por que tipos, e não um `if` sobre o texto da mensagem?** Porque o filtro da
API já fazia isso:

```csharp
if (mensagem.IndexOf("nao encontrad", StringComparison.OrdinalIgnoreCase) >= 0)
    return HttpStatusCode.NotFound;
```

Funcionava — e bastava alguém melhorar a redação de uma mensagem (coisa que
ninguém considera arriscada) para um 404 virar 400. Sem erro de compilação, sem
teste quebrando, sem nada no log.

> **Status HTTP é estrutura; estrutura se expressa com tipo.** Mensagem é texto
> para humano ler, e texto para humano tem que poder mudar livremente.

Repare que os testes acompanham essa decisão: eles verificam o **tipo exato**,
e não o tipo base. Testar `ExcecaoDeDominio` passaria mesmo se alguém trocasse a
exceção por uma genérica — e o contrato HTTP mudaria em silêncio. Veja
`ClienteAppServicoTestes.Nao_permite_dois_clientes_com_o_mesmo_documento`.

Para o MVC a diferença não aparece: as três viram a mesma faixa vermelha na
tela, porque o usuário de uma tela não precisa saber de status HTTP. É a API que
precisa — e é por isso que a distinção vive no domínio, e não no filtro.

### Tradução de exceções nas fronteiras

`DbUpdateConcurrencyException` (do EF6) é traduzida para `ExcecaoDeConcorrencia`
(nossa) em `UnidadeDeTrabalho.Salvar()`. Sem isso, a Application precisaria de um
`catch` da exceção do EF — e passaria a depender dele.

A **InnerException original é sempre preservada**; sem ela, o log perde a pista
do que aconteceu de verdade.

### O anti-exemplo

```csharp
try { _servico.Criar(dados); }
catch (Exception) { }        // ← NUNCA FAÇA ISSO
```

Por que é tão ruim:

1. O usuário clica em "Salvar", não vê erro, e **acredita que salvou**.
2. Não há log: nem você fica sabendo.
3. Esconde bugs reais (`NullReference`, falha de conexão) como se fossem normais.
4. Na hora de investigar, não há rastro nenhum.

> Um erro que aparece na tela é barato. Um erro silencioso custa dias de
> investigação — e às vezes dados perdidos.

**Regra:** só use `catch` quando você **sabe o que fazer** com aquela exceção
específica. Se a resposta for "nada", não capture — deixe subir.

Os poucos `catch` justificados deste projeto estão comentados explicando o
porquê: `ArmazenamentoLocalDeArquivos.Remover` e `Global.asax.cs`
(`Application_Error`).

### Desenvolvimento x produção

| | `Ambiente:Desenvolvimento = true` | `false` (produção) |
|---|---|---|
| Tela de erro | Mostra stack trace | Mensagem amigável |
| API | Devolve `detalhe` | Omite |

Mostrar stack trace ao usuário final entrega ao atacante nomes de classes,
caminhos do servidor e versões das bibliotecas.

---

## 21 - API REST

**Base:** `/api` — autenticação por JWT.

| Endpoint | Verbo | Quem pode | Retorna |
|----------|-------|-----------|---------|
| `/api/token` | POST | público | 200, 400, 401, 429 |
| `/api/produtos` | GET | token válido | 200, 401 |
| `/api/produtos/{id}` | GET | token válido | 200, 401, 404 |
| `/api/produtos` | POST | **Administrador** | 201, 400, 401, 403, 409 |
| `/api/produtos/{id}` | PUT | **Administrador** | 200, 400, 401, 403, 404, 409 |
| `/api/produtos/{id}` | DELETE | **Administrador** | 204, 401, 403, 404 |
| `/api/clientes` | GET | token válido | 200, 401 |
| `/api/clientes/{id}` | GET | token válido | 200, 401, 404 |
| `/api/clientes` | POST | token válido | 201, 400, 401, 409 |
| `/api/clientes/{id}` | PUT | token válido | 200, 400, 401, 404, 409 |
| `/api/clientes/{id}` | DELETE | token válido | 204, 401, 404 |
| `/api/clientes/{id}/reativacao` | PUT | token válido | 204, 401, 404 |

### Por que produtos exige Administrador e clientes não

Porque **as telas também são assim**: qualquer usuário autenticado cadastra
cliente, mas só o Administrador mexe no catálogo — que define preço e, portanto,
receita.

> **A autorização da API tem que espelhar a das telas.**
> Quando as duas divergem, a API vira o caminho mais fácil para fazer o que a
> tela não deixa — e ninguém percebe, porque quem revisa a tela não abre o
> controller da API.

#### Este projeto já violou a própria regra — no sentido contrário

Vale contar, porque é a prova de que a regra não se cumpre sozinha. Por um bom
tempo `ProdutosApiController` exigia Administrador para escrever, e
`ProdutosController` (a tela) tinha só `[Authorize]`: qualquer Vendedor alterava
preço pelo formulário, enquanto a API recusava. Esta seção afirmava que "as
telas também são assim", a [seção 16](#16---roles) dizia que Vendedor podia
mexer em produtos, e as duas conviveram sem que ninguém notasse.

Repare no mecanismo da falha: cada frase estava certa **sobre o arquivo que
descrevia**. O erro só existia na comparação entre os dois — exatamente a classe
de defeito da [seção 29](#29---segurança). Hoje as actions de escrita dos dois
controllers carregam o mesmo `[Authorize(Roles = "Administrador")]`, e a tela
esconde os botões para quem não pode (cosmético; a proteção é o atributo).

### `/api/clientes/{id}/reativacao`: por que um sub-recurso?

Porque "reativar" é um **verbo**, e URL de REST nomeia **coisas**. Modelando a
reativação como um sub-recurso ("a reativação deste cliente"), o verbo volta
para onde ele mora: o método HTTP.

`PUT` é o certo aqui por ser **idempotente** — reativar duas vezes deixa
igualmente reativado. Com `POST`, um cliente que reenvia por *timeout* não sabe
se a segunda chamada teve efeito.

E vale dizer: `POST /clientes/5/reativar` não é um erro grave, e muitas APIs boas
fazem assim. O que importa é escolher um padrão e segui-lo no sistema inteiro.

O `POST /api/token` pode responder **429 Too Many Requests** quando o limite de
envio de códigos de segundo fator é atingido (veja a
[seção 17](#17---2fa-autenticação-em-dois-fatores)).

Dois comportamentos que o contrato precisa deixar explícitos:

- **`DELETE` inativa, não exclui.** Produto vendido aparece em pedidos históricos
  e não pode sumir do banco. Para o cliente da API o recurso deixou de estar
  disponível, que é a semântica esperada — o importante é estar documentado.
- **Leitura é para qualquer token; escrita é só para Administrador.** Um Vendedor
  autenticado recebe **403**, não 401. Ele é conhecido; apenas não é autorizado.

### Os códigos que você precisa conhecer

| Código | Significa | Use quando |
|--------|-----------|------------|
| **200** OK | Deu certo, com dados | GET, PUT |
| **201** Created | Criei o recurso | POST de criação (+ header `Location`) |
| **204** No Content | Deu certo, sem conteúdo | DELETE |
| **400** Bad Request | **Você** errou a requisição | Campo faltando, tipo errado |
| **401** Unauthorized | "Não sei quem você é" | Sem token / token inválido |
| **403** Forbidden | "Sei quem você é, mas não pode" | Sem permissão |
| **404** Not Found | Não existe | — |
| **409** Conflict | Conflito com o estado atual | SKU duplicado, concorrência |
| **500** | **Nós** erramos | Sempre com log |

> **Regra de ouro:** erro do cliente = 4xx. Erro nosso = 5xx.
> Devolver 500 para erro do cliente polui o monitoramento e esconde os problemas
> de verdade.

### Erro vira status HTTP **pelo tipo**, nunca pelo texto

Nenhuma action da API tem `try/catch`. Quem traduz é
`Filtros/TratamentoDeErroApiFilter.cs`:

| Exceção | Status | Exemplo |
|---------|--------|---------|
| `ExcecaoDeRegistroNaoEncontrado` | **404** | "Cliente não encontrado" |
| `ExcecaoDeRegistroDuplicado` | **409** | "Já existe um produto com este SKU" |
| `ExcecaoDeConcorrencia` | **409** | dois usuários no mesmo registro |
| `ExcecaoDeDominio` (as demais) | **400** | "Quantidade deve ser maior que zero" |
| qualquer outra | **500** | + log completo, detalhe só em desenvolvimento |

Os dois primeiros tipos ficam em `Domain/Comum/ExcecoesEspecificas.cs`.

**Por que tipos, e não uma cadeia de `if` sobre a mensagem?** Este filtro já
funcionou assim:

```csharp
if (mensagem.IndexOf("nao encontrad", StringComparison.OrdinalIgnoreCase) >= 0)
    return HttpStatusCode.NotFound;
```

Funcionava, e era uma armadilha: bastava alguém melhorar a redação de uma
mensagem — coisa que ninguém considera arriscada — para um 404 virar 400. Sem
erro de compilação, sem teste quebrando, sem nada no log.

A regra geral vale muito além deste arquivo:

> **Status HTTP é estrutura; estrutura se expressa com tipo, e aí o compilador
> participa da conversa. Mensagem é texto para humano ler, e texto para humano
> tem que poder mudar livremente.**

Precisa de um status novo? Crie o tipo em `Domain/Comum`, lance-o no caso de uso
e acrescente **uma linha** no filtro. Não volte a olhar a mensagem.

### O mesmo Application Service atende MVC e API

`ProdutosApiController` usa o mesmo `IProdutoAppServico` do
`ProdutosController`. **Este é um dos pontos mais importantes da arquitetura em
camadas:** a regra foi escrita uma vez e serve às duas interfaces.

Se a lógica estivesse dentro do Controller MVC, seria preciso copiar tudo — e as
duas cópias divergiriam na primeira manutenção.

### Modelo de entrada separado do ViewModel

`ProdutoApiModel` é separado de `ProdutoFormViewModel` porque o formulário tem
upload (`HttpPostedFileBase`), que não faz sentido em JSON. Compartilhar a classe
faria uma mudança na tela quebrar o **contrato público** da API — e clientes
externos não se atualizam junto com você.

### Testando

```bash
# 1. Obter o token
curl -k -X POST https://localhost:44380/api/token \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@gestaopedidos.local","senha":"Admin@123456"}'

# 2. Usar
curl -k https://localhost:44380/api/produtos \
  -H "Authorization: Bearer SEU_TOKEN_AQUI"
```

---

## 22 - JWT

**Arquivos:** `Web/Infraestrutura/GeradorDeTokenJwt.cs` e
`Web/Controllers/Api/TokenController.cs`

### Cookie x JWT

| | **Cookie** (nossas telas) | **JWT** (nossa API) |
|---|---|---|
| Quem consome | Navegador | App mobile, outro serviço |
| Enviado como | Automático pelo navegador | Header `Authorization` |
| Sofre CSRF? | **Sim** → exige anti-forgery | Não (precisa ser posto manualmente) |
| Dá para revogar? | **Sim** (na revalidação do cookie, em até 30 min — [seção 14](#14---autenticação)) | **Não**, até expirar |
| Some no logout? | Sim | Não — continua válido |

### O erro mais comum de quem está começando

Trocar o cookie por JWT em uma aplicação MVC tradicional "porque JWT é moderno".
Isso **piora** o sistema:

- o token precisa ser guardado no navegador — em `localStorage`, qualquer falha
  de XSS o rouba (o cookie `HttpOnly` o JavaScript nem lê);
- você perde a revogação imediata;
- você reimplementa à mão o que Identity + OWIN já fazem prontos;
- não ganha nada: o navegador já manda cookie sozinho.

> **Regra prática:** navegador conversando com o próprio site → **cookie**.
> Cliente sem navegador (app, integração, outro backend) → **JWT**.

### Anatomia

```
eyJhbGciOi...  .  eyJzdWIiOiI...  .  SflKxwRJSM...
[ CABEÇALHO ]     [  PAYLOAD   ]     [ ASSINATURA ]
```

> **As duas primeiras partes são apenas Base64, não criptografia.** Qualquer
> pessoa cola o token em jwt.io e **lê** o conteúdo. A assinatura impede
> **adulterar**, não impede **ler**.

Consequência absoluta: **nunca** coloque senha, CPF ou qualquer segredo no
payload. Só o Id do usuário, o e-mail e as roles.

### O que a emissão do token confere

`TokenController.Emitir` verifica, nesta ordem:

1. **conta bloqueada?** (`IsLockedOutAsync`) — mesma política das telas;
2. **senha confere?** (`CheckPasswordAsync`; senha errada chama `AccessFailedAsync`);
3. **e-mail confirmado?**
4. **segundo fator**, quando `TwoFactorEnabled` está ligado.

Só depois disso o JWT é emitido. Os detalhes do passo 4 estão na
[seção 17](#17---2fa-autenticação-em-dois-fatores).

> Ao construir uma API sobre um sistema que já tem segundo fator e bloqueio por
> tentativas, **decida explicitamente** o que acontece com cada um deles na API.
> Neste projeto os dois já estiveram ausentes por omissão — a senha sozinha
> emitia token, e a força bruta não era contada.

### Revogação: a limitação que você precisa conhecer

Um JWT é autocontido — a API valida a assinatura e confia, sem consultar o banco.
Isso o torna rápido **e impossível de desligar** antes de expirar. Nem trocar a
senha o invalida.

Estratégias reais:

1. **Tokens curtos** (aqui: 30 minutos) — é a defesa que usamos.
2. **Refresh token** guardado no banco, revogável. Não implementamos: exigiria
   outra tabela, rotação e tratamento de reuso, sem ensinar nada novo sobre
   camadas.
3. **Lista de revogação** (`jti`) — funciona, mas destrói a principal vantagem do
   JWT, porque volta a exigir consulta a cada requisição.

### Uma armadilha da API atrás de cookie

Por padrão, o middleware de cookie transforma 401 em um **302 para a tela de
login**. Para o navegador é certo; para a API é errado — o cliente pede JSON e
recebe o HTML do login.

`Startup.Auth.cs` corrige isso em `OnApplyRedirect`. É um dos ajustes mais
esquecidos ao adicionar uma API a um projeto MVC existente.

---

## 23 - Testes

```
tests/
├── GestaoPedidos.UnitTests/         116 testes — milissegundos, sem banco
│   ├── Dominio/                     regras puras: entidades e Value Objects
│   ├── Aplicacao/                   orquestração: transação, auditoria, N+1
│   └── Dubles/Dubles.cs             todas as implementações falsas, num arquivo só
│
└── GestaoPedidos.IntegrationTests/   49 testes — segundos, infraestrutura real
```

**Total: 165.** Rode com `.\scripts\testar.ps1`.

### O mapa dos testes de unidade

| Arquivo | O que trava |
|---------|-------------|
| `Dominio/PedidoTestes.cs` | ciclo de vida, desconto por volume, "rascunho não altera item" |
| `Dominio/ProdutoTestes.cs` | ajuste de estoque e "o que pode ser vendido" |
| `Dominio/ReservaDeEstoqueTestes.cs` | "se um item faltar, NADA é baixado" |
| `Dominio/ValueObjectsTestes.cs` | CPF/CNPJ, e-mail, dinheiro, endereço |
| `Dominio/CodigoDeVerificacaoTestes.cs` | 2FA: expiração, uso único, limite de tentativas |
| `Dominio/AssinaturaDeLinkTemporarioTestes.cs` | link assinado: 1 caso feliz, 7 tentativas de burlar |
| `Dominio/PaginacaoTestes.cs` | `?tamanho=999999` não derruba nada |
| `Aplicacao/ClienteAppServicoTestes.cs` | duplicidade, transação, auditoria |
| `Aplicacao/PedidoAppServicoTestes.cs` | reposição de estoque, concorrência, N+1, endereço |
| `Aplicacao/ProdutoAppServicoTestes.cs` | estoque chega à entidade, imagem não some na edição |

### O mapa dos testes de integração

| Arquivo | O que só o banco/disco prova |
|---------|------------------------------|
| `ClienteRepositorioTestes.cs` | Value Object sobrevive à ida e volta; índice `UNIQUE` existe |
| `FiltroPorCidadeTestes.cs` | *collation*, tradução do `ComplexType` para SQL |
| `NumeracaoDePedidoTestes.cs` | sequência por ano; o banco recusa número duplicado |
| `PedidoFluxoTestes.cs` | fluxo completo em transação real |
| `AuditoriaPersistenciaTestes.cs` | `Registrar` não grava sozinho; `RegistrarEGravar` grava |
| `ArmazenamentoDeArquivosTestes.cs` | *path traversal*, *magic bytes* (inclusive `RIFF` sem `WEBP`), extensão na leitura e na gravação, tamanho |
| `AntiForgeryTestes.cs` | token no cabeçalho e no campo, adulteração, par trocado |

### Um teste de segurança se escreve ao contrário

Em uma **funcionalidade**, o caso feliz é o principal e os erros são variações.
Em uma **proteção**, é o contrário: o caso feliz é uma linha, e o que precisa de
cobertura são as tentativas de burlar.

`AssinaturaDeLinkTemporarioTestes.cs` mostra isso: *um* teste de "link válido
funciona" e *sete* de ataque — trocar o arquivo, trocar a pasta, esticar a data,
usar link vencido, inventar assinatura, omitir parâmetros, assinar com outra
chave. Cada um corresponde a algo que alguém tentaria de verdade.

O projeto de **unidade** referencia apenas Domain e Application: se um teste de
regra de negócio precisasse do EF6, seria sinal de que a regra está no lugar
errado.

O de **integração** referencia também Infrastructure e Web. A referência à Web
existe por um motivo específico: testar o filtro anti-forgery exige um
`HttpContext` e a *machine key* que assina o token — infraestrutura de verdade.

### As três formas de testar

| | **Unidade** | **Integração** | **Manual** |
|---|---|---|---|
| Testa | Uma regra isolada | As peças **juntas** | A experiência |
| Depende de | Nada (memória) | Banco real | Tudo |
| Velocidade | Milissegundos | Segundos | Minutos |
| Quantidade | Muitos | Alguns | Poucos |
| Pega | Erro de lógica | Erro de mapeamento, SQL, constraint | Erro visual e de usabilidade |

### O que só o teste de integração pega

Um teste de unidade com repositório em memória **nunca** descobre que:

- o mapeamento do Value Object está errado;
- o índice `UNIQUE` não foi criado;
- a consulta LINQ não pode ser traduzida para SQL;
- o campo `nvarchar(20)` não cabe o valor gerado;
- a transação não faz rollback como você imaginava.

São justamente esses erros que aparecem só em produção.

### Onde este projeto NÃO tem cobertura automatizada — e por quê

Um mapa de testes só é útil se for honesto sobre os buracos.

| Não coberto | Por quê |
|-------------|---------|
| Fluxo do `TokenController` (2FA + *lockout* na API) | depende do `UserManager` do OWIN, de `HttpContext` e de envio de e-mail. Montar isso exigiria reproduzir metade do pipeline — e o teste passaria a verificar a *imitação* do Identity, não o Identity. Verificado executando. |
| Duas criações de pedido **simultâneas** | a suíte isola cada teste em um `TransactionScope` sem *commit*; duas conexões concorrentes ali travariam uma na outra para sempre, e o teste penduraria a suíte até o *timeout* em vez de falhar. O que dá para cobrir com segurança está em `NumeracaoDePedidoTestes.cs`. |
| Renderização das Views | erro de Razor aparece no primeiro F5; teste de HTML quebra a cada ajuste de layout. Custo alto, retorno baixo. |
| `ProdutoRepositorio.ListarDisponiveisParaVenda`, `CodigoDeVerificacaoRepositorio.ContarGeradosRecentemente` e `ConsultaDeRelatorios` | consultas sem teste de integração próprio. A **regra** que cada uma traduz está testada no domínio ou na Application contra o dublê; o que falta é a prova de que o `WHERE` e o `GROUP BY` dizem a mesma coisa que a regra. É o primeiro buraco a fechar se você for mexer nessas consultas. |
| Autorização dos Controllers (`[Authorize(Roles = ...)]`) | não há teste que confirme quais actions exigem Administrador. A divergência entre tela e API em Produtos (ver [seção 21](#21---api-rest)) passou despercebida justamente por isso. |

> Isto está **escrito** em vez de silenciado de propósito. Afirmar cobertura que
> não existe é pior que não ter cobertura: alguém vai confiar nela.

### O que vale a pena testar

| Vale | Não vale |
|------|----------|
| "Pedido pago não pode ter itens alterados" | "A propriedade Nome devolve o nome" |
| "Desconto de 10% a partir de R$ 1.000" | Construtores triviais |
| "Sem estoque → nada é baixado" | Mapeamentos (isso é integração) |
| Validação de CPF | Getters/setters |

> **A regra de desconto tem duas faixas**, não uma: 5% a partir de R$ 500,00 e
> 10% a partir de R$ 1.000,00 — e a comparação é `>=`, não "acima de". Confira em
> `Pedido.Desconto`. É exatamente esse tipo de detalhe que o teste de fronteira
> abaixo existe para travar.

> Teste escrito só para subir a cobertura não protege nada e ainda encarece toda
> refatoração. **Cobertura é consequência, não objetivo.**

### Domínio ou Application? A pergunta que decide onde o teste mora

Os dois projetos de teste de `Pedido` existem e testam coisas **diferentes**:

| Arquivo | Testa | Precisa de dublê? |
|---------|-------|-------------------|
| `Dominio/PedidoTestes.cs` | Regras: ciclo de vida, desconto, "rascunho não altera item" | **Não** — só `new Pedido(...)` |
| `Aplicacao/PedidoAppServicoTestes.cs` | Orquestração: transação, concorrência, auditoria, N+1 | Sim — repositórios em memória |

A pergunta a fazer é: **quem toma essa decisão?**

- "Pedido entregue não pode ser cancelado" → decide o `Pedido` → teste de domínio.
- "Cancelamento repõe estoque se o pedido já foi finalizado" → a *decisão* é do
  domínio (`CancelamentoDeveReporEstoque`), mas **obedecer** é da Application →
  teste nos dois lugares, verificando coisas distintas.
- "Conflito de concorrência vira mensagem amigável" → só a Application sabe →
  teste de Application.

> **O vício mais comum nesta camada é repetir regra de domínio no teste do
> AppService.** Se você montou quatro dublês para verificar um cálculo, o teste
> está no projeto errado: dobra o custo de mudar a regra e não protege nada a
> mais.

Um caso que merece atenção é
`Listar_busca_os_nomes_dos_clientes_sem_cair_em_N_mais_1`. Ele conta **quantas
consultas** o caso de uso fez, o que é incomum — normalmente se testa resultado,
não implementação. Aqui vale porque a tela fica **idêntica** nas duas versões:
com N+1 ou sem, o usuário vê os mesmos nomes. Nenhum outro teste pegaria a
regressão; só o cronômetro em produção pegaria. Os contadores que tornam isso
possível estão em `ClienteRepositorioEmMemoria` — um dublê pode registrar *como*
foi chamado, não apenas devolver dados.

### Saiba o que o seu dublê mente

`PedidoRepositorioEmMemoria.ObterPorId` e `ObterCompletoPorId` devolvem o **mesmo
objeto**, porque em memória os itens sempre estão carregados. No EF6 a diferença
é real: sem `Include()`, `pedido.Itens` vem vazio.

Ou seja, **nenhum teste de unidade pegaria um `Include` esquecido.** É por isso
que `PedidoFluxoTestes.Sem_include_os_itens_nao_sao_carregados` vive no projeto
de integração, com banco de verdade.

Saber onde o dublê se afasta do real é o que evita a falsa sensação de
segurança — a suíte verde que não protege o caminho que quebra.

### Testando fronteiras

Repare em `PedidoTestes.cs`: o desconto é testado com 499,96 / 500,00 / 1.000,00
— ou seja, logo abaixo e exatamente em cima de cada uma das duas faixas.
É **na fronteira** que moram os erros de `>` versus `>=`. Testar com 300 e 2.000
passaria mesmo com a comparação errada.

### Isolamento no teste de integração

Cada teste roda dentro de um `TransactionScope` que **nunca** recebe `Commit`.
No fim, o rollback devolve o banco ao estado anterior. Assim um teste não suja os
dados do seguinte.

Os dados (CPF, e-mail, SKU) são **gerados únicos** — veja
`GeradorDeDadosDeTeste.cs`. Valores fixos colidiriam com a carga inicial, e o
teste só falharia em quem rodasse com o banco populado.

### Executando

```powershell
# Visual Studio: Teste → Executar Todos os Testes (Ctrl+R, A)

# Linha de comando:
.\scripts\testar.ps1
```

---

## 24 - Debug: como investigar um problema

Esta é a seção que você mais vai reler. Ela não ensina a usar o depurador —
ensina a **não perder tempo procurando no lugar errado**.

### O método: quatro perguntas, nesta ordem

Toda investigação neste sistema cabe em quatro perguntas. A ordem importa mais
que as ferramentas: pular uma é como o problema vira "misterioso".

| # | Pergunta | Como responder |
|---|----------|----------------|
| 1 | **A requisição saiu do navegador?** | F12 → Network. Sem linha nova, o problema é no cliente — nem chegou ao servidor. |
| 2 | **Qual foi o status?** | A mesma aba. 302 é sucesso; 200 com a mesma tela é validação; 500 é exceção. |
| 3 | **O servidor registrou alguma coisa?** | `App_Data/Logs/app-AAAAMMDD.log`. Procure o `[ERR]` mais recente. |
| 4 | **Em qual camada morreu?** | Breakpoints seguindo o fluxo, de fora para dentro: Controller → Application → Domain → Repositório. |

> **Nunca comece pelo passo 4.** Colocar breakpoint antes de saber o status é o
> erro mais comum: você depura minuciosamente um código que a requisição sequer
> alcançou.

### Onde o fluxo passa — o mapa que orienta os breakpoints

Este é o caminho de **toda** operação de escrita do sistema. Guarde-o: cada
seta é um lugar onde um dado pode parar.

```
Navegador
   │  (1) a requisição saiu?
   ▼
RouteConfig.cs ─────────────► rota errada = 404
   │
   ▼
Controller               (2) ModelState.IsValid — o formulário passou?
   │                         traduz ViewModel → DTO
   ▼
Application Service      (3) busca dados, verifica regra de COLEÇÃO (duplicidade),
   │                         abre transação, registra auditoria
   ▼
Domínio (Entidade)       (4) regra de NEGÓCIO — lança ExcecaoDeDominio
   │
   ▼
Repositório (EF6)        (5) LINQ vira SQL
   │
   ▼
SQL Server               (6) constraint, índice UNIQUE, FK
```

Para cada camada, a pergunta que a identifica:

| Camada | Pergunta que ela responde | Se o erro está aqui, a mensagem fala de... |
|--------|---------------------------|--------------------------------------------|
| Controller | "o formulário veio preenchido?" | campo de tela, `ModelState` |
| Application | "existe? já existe outro igual?" | "não encontrado", "já existe" |
| Domínio | "o negócio permite isso?" | status do pedido, estoque, CPF inválido |
| Repositório/EF | "isso vira SQL?" | `LINQ to Entities não reconhece o método` |
| SQL Server | "os dados são consistentes?" | violação de constraint, FK, `UNIQUE` |

### Tabela de sintomas → primeiro lugar para olhar

| Sintoma | Comece por |
|---------|-----------|
| Tela de erro vermelha com mensagem legível | É `ExcecaoDeDominio`: regra de negócio. Procure o `throw` pela mensagem. |
| Tela de erro genérica ("Erro interno") | Não é regra: é bug. O log tem a *stack trace* completa. |
| Formulário volta com campo em vermelho | `ModelState` — o ViewModel recusou. Passo 3 abaixo. |
| Botão não faz nada | JavaScript. F12 → Console. Provavelmente `$ is not defined` ou erro no `data-*`. |
| AJAX devolve **500** sem explicação | Token anti-forgery ausente ou inválido: `HttpAntiForgeryException` não é `ExcecaoDeDominio`, então o filtro de erro responde 500. Veja [seção 13](#13---jquery-e-ajax). |
| Listagem vazia com filtro preenchido | Filtro opcional virando `WHERE campo = NULL`. Veja `ClienteRepositorio.Buscar`. |
| Tela lenta que era rápida com poucos dados | N+1. [Seção 30](#30---performance). |
| **"Salvou" e o dado não mudou** | O cenário mais difícil. Veja abaixo. |

### Cenário: *"A tela diz que salvou e o dado não mudou"*

Este é o pior tipo de defeito que existe, e vale estudar com calma: **nada
falha**. Não há exceção, não há log, não há status de erro. O sistema responde
"sucesso" e está mentindo.

Aconteceu neste projeto, duas vezes:

| Onde | O que acontecia |
|------|-----------------|
| Edição de produto | o campo "quantidade em estoque" chegava até o DTO e parava ali: `Produto.AlterarDados` não recebia esse parâmetro. A tela dizia "Produto atualizado com sucesso". |
| Alteração de permissão (Admin) | `_auditoria.Registrar(...)` era chamado, mas ninguém chamava `Salvar()`. A permissão mudava, a tela confirmava, e a trilha ficava vazia. |

Repare no que os dois têm em comum: **o dado percorreu quase todo o caminho e
parou numa fronteira**. Ninguém "errou uma conta" — alguém esqueceu de ligar
dois pedaços.

#### Como investigar

1. **Confirme no banco, não na tela.**

   ```sql
   SELECT Id, Nome, QuantidadeEmEstoque FROM Produtos WHERE Id = 5;
   ```

   Se o banco tem o valor antigo, o problema é de **gravação**. Se tem o novo,
   é de **exibição** (cache, `ViewBag` não recarregado, tela lendo outro campo).

2. **Ligue o log do SQL** e veja se o `UPDATE` sequer foi gerado:

   ```csharp
   // no construtor de BancoDeDados, temporariamente
   Database.Log = mensagem => System.Diagnostics.Debug.WriteLine(mensagem);
   ```

   - **Nenhum `UPDATE`** → o EF não viu mudança nenhuma. Ou a entidade não está
     sendo rastreada (`AsNoTracking` numa consulta de escrita), ou o valor nunca
     chegou a ser atribuído.
   - **`UPDATE` sem a coluna esperada** → o valor não chegou à entidade. É o
     caso do estoque: o dado morreu antes.
   - **`UPDATE` correto** → foi gravado; investigue a exibição.

3. **Siga o dado de trás para frente**, e não do começo. Comece na entidade e
   pergunte "quem me atribui?":

   ```
   Produto.QuantidadeEmEstoque   ← quem atribui?
     └── AjustarEstoque(...)     ← quem chama?
           └── ProdutoAppServico.Atualizar   ← recebe o valor?
                 └── DadosDoProduto.QuantidadeEmEstoque  ← foi preenchido?
                       └── ProdutosController.ConverterParaDados
                             └── ProdutoFormViewModel  ← veio do formulário?
   ```

   O elo quebrado aparece em um minuto. Indo no sentido contrário, você percorre
   seis arquivos até desconfiar do sétimo.

#### Como evitar que volte

Escreva o teste **na camada onde o dado parou** — não no domínio. No caso do
estoque, o domínio estava perfeito: `Produto.AjustarEstoque` funcionava. O que
faltava era um teste de **caso de uso** provando que o valor chega até lá. Está
em `Aplicacao/ProdutoAppServicoTestes.cs`.

> **Teste de domínio não substitui teste de caso de uso.** O primeiro prova que
> a regra está certa; o segundo prova que alguém a chama com os dados certos.

### Cenário: *"Salvar cliente não funciona"*

Investigue **seguindo o fluxo**, de fora para dentro. Não chute.

#### Passo 1 — Reproduza e observe o navegador

Abra **F12 → Network**. Clique em Salvar.

| O que você vê | Significa |
|---------------|-----------|
| Nenhuma requisição | O formulário nem enviou → JavaScript ou validação do cliente |
| Status 302 | Funcionou (PRG) — o problema é outro |
| Status 200 com a mesma tela | `ModelState` inválido → vá ao passo 3 |
| Status 500 | Exceção no servidor → vá ao passo 2 |
| Status 404 | Rota errada |

#### Passo 2 — Leia o log

```
src/GestaoPedidos.Web/App_Data/Logs/app-AAAAMMDD.log
```

Procure o `[ERR]` mais recente. **A causa real costuma estar na
`InnerException`**, não na primeira linha.

#### Passo 3 — ModelState

Breakpoint em `ClientesController.Novo`, na linha `if (!ModelState.IsValid)`.

Na **Janela Imediata** (`Ctrl+Alt+I`), cole:

```csharp
ModelState.Where(e => e.Value.Errors.Count > 0)
          .Select(e => e.Key + ": " + e.Value.Errors.First().ErrorMessage)
```

Isso lista **exatamente** qual campo reprovou e por quê.

#### Passo 4 — Application Service

Breakpoint em `ClienteAppServico.Criar`. Avance com **F10** e observe:

- `Email.De(...)` lançou? → formato inválido
- `Documento.De(...)` lançou? → dígito verificador
- `ExisteComDocumento` devolveu `true`? → duplicidade

#### Passo 5 — Domínio

Se a exceção nasce em `Cliente.Criar`, é regra de negócio. A mensagem da
`ExcecaoDeDominio` diz qual.

#### Passo 6 — EF e SQL

Para ver o SQL gerado, adicione temporariamente no construtor de `BancoDeDados`:

```csharp
Database.Log = mensagem => System.Diagnostics.Debug.WriteLine(mensagem);
```

O SQL aparece na janela **Saída** do Visual Studio.

#### Passo 7 — O banco

```sql
SELECT TOP 10 * FROM Clientes ORDER BY Id DESC;
```

Se a linha está lá, o problema é de **exibição**, não de gravação.

### Cenário: *"O F5 não abre — `ERR_SSL_PROTOCOL_ERROR`"*

Este caso ensina uma coisa que vale para muito além dele: **ler o erro que a
ferramenta deu, e não o erro que você imaginou.**

#### Passo 1 — Leia o código do erro

O navegador distingue duas famílias, e elas têm causas opostas:

| Erro | Significa | Onde investigar |
|------|-----------|-----------------|
| `ERR_CERT_AUTHORITY_INVALID`, `ERR_CERT_DATE_INVALID` | O TLS funcionou; você **não confia** no certificado | O certificado |
| `ERR_SSL_PROTOCOL_ERROR` | Não houve TLS nenhum — o servidor respondeu **texto HTTP** | O *binding* da porta |

Quem lê "SSL" e corre recriar o certificado perde a tarde: no segundo caso o
certificado nunca chegou a ser usado.

#### Passo 2 — Pergunte ao Windows o que está registrado na porta

Quem decide se uma porta fala HTTP ou HTTPS não é o IIS Express: é o driver
`http.sys` do Windows. Pergunte a ele:

```powershell
netsh http show servicestate view=requestq | Select-String 44380
```

| O que aparece | Significa |
|---------------|-----------|
| `HTTPS://LOCALHOST:44380/` | Correto |
| `HTTP://LOCALHOST:44380/` | **Achou o problema** — a porta de HTTPS está servindo HTTP |
| nada | O IIS Express não está rodando |

#### Passo 3 — Confirme com o cliente

```bash
curl -vk https://localhost:44380/
```

`wrong version number` é a mensagem do OpenSSL para "mandei um handshake TLS e
recebi texto comum de volta". É o mesmo fato do passo 2, visto do outro lado.

Vale checar que o certificado está lá — para **descartá-lo**, não para acusá-lo:

```powershell
netsh http show sslcert ipport=0.0.0.0:44380
```

#### Passo 4 — A causa

`.vs\GestaoPedidos\config\applicationhost.config`, no site `GestaoPedidos.Web`:

```xml
<bindings>
    <binding protocol="http"  bindingInformation="*:44380:localhost" />  <!-- sobra -->
    <binding protocol="https" bindingInformation="*:44380:localhost" />
</bindings>
```

> **Uma porta TCP é HTTP ou HTTPS, nunca as duas.** O `http.sys` registra o
> primeiro binding e ignora o segundo. Como o `http` vem primeiro, a 44380 vira
> HTTP puro e o binding `https` simplesmente não existe.

A correção é apagar a linha do `http`. Depois **feche o IIS Express** — ele
mantém o binding antigo em memória e reabrir o navegador não adianta.

O `scripts/setup.ps1` faz isso por você (etapa 5), e a etapa lê a porta do
`.csproj` em vez de repetir `44380` — script e projeto divergirem foi
exatamente o que criou o problema.

#### A lição que fica

A URL de desenvolvimento está declarada em **quatro** lugares:

| Onde | O quê |
|------|-------|
| `GestaoPedidos.Web.csproj` | `IISExpressSSLPort` |
| `GestaoPedidos.Web.csproj` | `IISUrl` e `SslPort` (em `WebProjectProperties`) |
| `Web.config` | `Aplicacao:UrlBase` |
| `.vs\...\applicationhost.config` | o `binding` de verdade |

Os três primeiros são **intenção**; o último é o que **acontece**. Quando eles
divergem, o sintoma aparece longe da causa — e é por isso que o comentário no
`.csproj` lista os quatro juntos. `SslPort` estava faltando, e foi essa ausência
que deixou o Visual Studio improvisar o binding duplicado.

> O `.vs/` está no `.gitignore`: cada máquina gera o seu. Um bug que só existe na
> máquina de uma pessoa costuma morar exatamente aí — em arquivo local, não
> versionado, que ninguém revisa.

### Ferramentas do Visual Studio

| Ferramenta | Atalho | Quando usar |
|------------|--------|-------------|
| Breakpoint | `F9` | Parar em uma linha |
| **Breakpoint condicional** | botão direito no breakpoint | "Só quando `id == 42`" — evita apertar F5 cem vezes |
| Step Over / Into | `F10` / `F11` | Avançar linha a linha |
| **Locals / Watch** | — | Ver o valor das variáveis |
| **Call Stack** | `Ctrl+Alt+C` | **Quem chamou isto?** |
| **Imediata** | `Ctrl+Alt+I` | Executar código durante a pausa |
| **Exception Settings** | `Ctrl+Alt+E` | Marque "Common Language Runtime Exceptions" para parar **no momento em que a exceção nasce** |

> A última é a mais subutilizada. Com ela, em vez de ver a exceção já embrulhada
> três camadas acima, o depurador para **na linha exata** onde ela foi lançada.

---

## 25 - Como adicionar uma feature

Existem dois roteiros, e escolher o errado custa caro: aplicar as 18 etapas para
acrescentar um filtro é burocracia; aplicar as 5 para criar um agregado novo é
dívida.

| Se a mudança é... | Use |
|-------------------|-----|
| um campo, um filtro, uma ação em algo que já existe | o **roteiro curto**, logo abaixo |
| um conceito NOVO do negócio (uma entidade que ainda não existe) | o **roteiro completo** |

### A pergunta que decide

> **Estou acrescentando um dado a um conceito existente, ou criando um conceito?**

"Filtrar clientes por cidade" não cria conceito: cidade já existe dentro de
`Endereco`. "Cadastro de fornecedor" cria.

---

### Roteiro curto — acrescentar um filtro (exemplo real: cidade)

Este é o caminho que o filtro por cidade percorreu de verdade neste projeto.
Cinco arquivos, sempre **de dentro para fora**:

**1. Contrato do repositório** (`Domain/Clientes/IClienteRepositorio.cs`)

```csharp
ResultadoPaginado<Cliente> Buscar(string termoDeBusca, string cidade,
                                  bool? apenasAtivos, Paginacao paginacao);

IReadOnlyList<string> ListarCidades();
```

> Por que parâmetros e não um objeto de filtro? Porque `FiltroDeClientes` mora
> na Application, e o Domain não pode enxergá-la — a seta aponta ao contrário.

**2. Implementação** (`Infrastructure/.../ClienteRepositorio.cs`)

```csharp
if (!string.IsNullOrWhiteSpace(cidade))
{
    var cidadeFiltrada = cidade.Trim();
    consulta = consulta.Where(c => c.Endereco.Cidade == cidadeFiltrada);
}
```

Três decisões nessas quatro linhas:

- **`if` em volta** — sem ele, filtro vazio vira `WHERE Cidade = NULL` e a
  listagem some. É o bug clássico de filtro opcional.
- **`==` e não `Contains`** — comparação exata usa o índice `IX_Clientes_Cidade`;
  `LIKE '%x%'` varre a tabela mesmo com índice, e ainda traz cidades cujo nome
  contém a procurada. O índice foi acrescentado **depois** da migration inicial,
  em `AdicionaIndiceDeCidade` — o exemplo real de "campo filtrado = map +
  migration" — e `FiltroPorCidadeTestes` confere no `sys.indexes` que ele
  existe, porque um índice que some não quebra nada: só deixa a tela lenta.
- **variável local** — `cidade.Trim()` dentro da expressão LINQ nem sempre é
  traduzível; extrair antes é o hábito seguro.

**3. Filtro e caso de uso** (`Application/Clientes/`) — o campo no
`FiltroDeClientes` e o repasse em `ClienteAppServico.Listar`.

**4. ViewModel** (`Web/Models/ClienteViewModels.cs`) — o campo **e**, o mais
esquecido, a entrada em `ValoresDeRota()`:

```csharp
if (!string.IsNullOrWhiteSpace(Cidade)) valores["cidade"] = Cidade;
```

> **Esquecer essa linha é o erro nº 1 ao criar um filtro.** Sem ela tudo
> funciona — até o usuário ir para a página 2 e o filtro sumir. Nada quebra,
> ninguém é avisado, e o sistema só parece ruim.

**5. Controller e View** — o parâmetro na action e o `<select>` na tela.

**6. Testes** — um de unidade (a orquestração) e um de integração (o que só o
banco sabe: *collation*, tradução do `ComplexType`). Veja
`FiltroPorCidadeTestes.cs`.

### Roteiro curto — acrescentar uma ação (exemplo: alterar endereço de entrega)

1. **Método na entidade**, com o nome do negócio e a regra dentro
   (`Pedido.AlterarEnderecoDeEntrega` recusa pedido já enviado).
2. **Método no caso de uso**: busca, converte texto em Value Object, chama a
   entidade, **registra auditoria**, salva. Nenhum `if` de negócio.
3. **ViewModel + View** com a validação de tela.
4. **Actions GET e POST** no Controller, terminando em `RedirectToAction`.
5. **Botão na tela**, escondido conforme o estado — lembrando que esconder é
   conveniência; quem recusa de verdade é a entidade.
6. **Testes**: a regra no domínio, a orquestração (auditoria!) na Application.

---

### Roteiro completo — um conceito novo

Usando **"cadastro de Fornecedor"** como exemplo.

### 1. Entenda o requisito

Antes de escrever código, responda:

- Quais dados? Quais são **obrigatórios**?
- Que **regras** existem? ("CNPJ único", "não excluir com pedidos")
- Quem pode usar? (Vendedor? Só Admin?)
- Precisa de auditoria?

### 2. Modele o domínio

Pergunte-se:
- É uma **entidade** (tem identidade) ou **value object** (é um valor)?
- É um **agregado próprio** ou parte de outro?
- Que **invariantes** precisa proteger?

### 3. Crie a entidade

`Domain/Fornecedores/Fornecedor.cs` — copie o padrão de
`Domain/Produtos/Categoria.cs` (o mais simples):
construtor `protected`, `set` privados, fábrica `Criar`, métodos de negócio.

### 4. Crie a interface do repositório

`Domain/Fornecedores/IFornecedorRepositorio.cs` — **só os métodos que um caso de
uso realmente precisa**.

### 5. Crie o mapeamento EF

`Infrastructure/Dados/Mapeamentos/FornecedorMap.cs` — tabela, tamanhos,
obrigatoriedade, índices.

Registre em `BancoDeDados.OnModelCreating`:

```csharp
modelBuilder.Configurations.Add(new FornecedorMap());
```

E adicione o `DbSet`:

```csharp
internal DbSet<Fornecedor> Fornecedores { get { return Set<Fornecedor>(); } }
```

> Use `Set<T>()`, e não `{ get; set; }`. O EF6 só preenche automaticamente
> propriedades **públicas**; com `internal` e auto-property, o DbSet fica **nulo**.

### 6. Crie a migration

```powershell
Add-Migration AdicionaFornecedor -ProjectName GestaoPedidos.Infrastructure
```

**Leia o arquivo gerado** antes de aplicar.

```powershell
Update-Database -ProjectName GestaoPedidos.Infrastructure
```

### 7. Implemente o repositório

`Infrastructure/Dados/Repositorios/FornecedorRepositorio.cs` — copie o padrão de
`ClienteRepositorio` (atenção a `AsNoTracking` e paginação no banco).

### 8. Crie o caso de uso

`Application/Fornecedores/FornecedorAppServico.cs` + DTOs.
Lembre: **nenhum `if` de negócio aqui**.

### 9. Registre no container

Em `ConfiguracaoDeDependencias.cs`:

```csharp
construtor.RegisterType<FornecedorRepositorio>().As<IFornecedorRepositorio>().InstancePerRequest();
construtor.RegisterType<FornecedorAppServico>().As<IFornecedorAppServico>().InstancePerRequest();
```

> **Esquecer este passo** gera *"Nenhum construtor sem parâmetros foi definido
> para este objeto"* — mensagem que não diz nada sobre DI. Quando vir isso,
> venha aqui primeiro.

### 10. Crie o ViewModel

`Web/Models/FornecedorViewModels.cs` — com `[Display]`, `[Required]`, etc.

### 11. Crie o Controller

`Web/Controllers/FornecedoresController.cs` — copie `CategoriasController`.
Actions finas, `[Authorize]`, PRG no POST.

### 12. Crie as Views

`Web/Views/Fornecedores/Index.cshtml` e `Formulario.cshtml`.

### 13. Adicione ao menu

`Views/Shared/_Layout.cshtml`

### 14. Autorização

`[Authorize]` basta? Ou alguma action precisa de
`[Authorize(Roles = "Administrador")]`?

### 15. Auditoria e log

Ações que alteram dados relevantes → `_auditoria.Registrar(...)` **se houver um `Salvar()` logo adiante**; caso contrário, `_auditoria.RegistrarEGravar(...)`.

E não esqueça as ações que **desfazem** (reativar, desbloquear): uma trilha que registra só metade das mudanças engana mais do que trilha nenhuma, porque parece completa. Veja [seção 19](#19---logging-e-auditoria).

### 16. Testes

- Regras da entidade → `tests/GestaoPedidos.UnitTests/Dominio/`
- Caso de uso → `tests/GestaoPedidos.UnitTests/Aplicacao/`
- Mapeamento (ida e volta ao banco) → `tests/GestaoPedidos.IntegrationTests/`

### 17. Teste manualmente

Criar, editar, listar, filtrar, paginar, **e os caminhos de erro**.

### 18. Revise

**Arquitetura**
- [ ] Alguma regra de negócio vazou para o Controller ou para a View?
- [ ] O Domain continua sem referência a EF/MVC (nem `packages.config`)?
- [ ] O caso de uso ficou sem nenhum `if` de negócio?

**Banco**
- [ ] Toda consulta de leitura usa `AsNoTracking`?
- [ ] A paginação acontece no banco (`Skip`/`Take`), nunca em memória?
- [ ] Existe índice para as colunas que a tela filtra e ordena?
- [ ] Nenhuma consulta dentro de laço (N+1) — inclusive chamadas a serviços que
      consultam por dentro, como `UserManager.GetRoles`?

**Web**
- [ ] Os POSTs têm anti-forgery e terminam em `RedirectToAction` (PRG)?
- [ ] O `ModelState.IsValid` é de fato capaz de ser falso? (`[Range(1, ...)]`
      para combos, e não `[Required]` — `int` vazio chega como 0)
- [ ] Os filtros novos entraram em `ValoresDeRota()` e, se não têm campo
      visível, viajam em `<input type="hidden">` no formulário de busca?
- [ ] Toda action de escrita dá um retorno visível ao usuário (`TempData`)?

**Segurança e rastro**
- [ ] A autorização da API espelha a das telas?
- [ ] Ações relevantes registram auditoria — inclusive as que *desfazem*
      (reativar, desbloquear)?
- [ ] Se não há `Salvar()` logo adiante, foi usado `RegistrarEGravar`?
- [ ] As exceções novas usam os tipos certos (`ExcecaoDeRegistroNaoEncontrado`,
      `ExcecaoDeRegistroDuplicado`), para a API responder 404/409?

**Antes de dizer "pronto"**
- [ ] `.\scripts\testar.ps1` verde?
- [ ] Build sem **avisos** novos (não só sem erros)?
- [ ] Os caminhos de erro foram testados à mão, e não só o caminho feliz?

---

## 26 - Como corrigir um bug

O objetivo **não** é "vá no arquivo X e altere Y". É o **processo**.

### Cenário: *"Cliente não aparece na listagem"*

#### 1. Reproduza

Qual cliente? Com qual filtro? Sempre ou às vezes? Só você ou todos?

> Bug que você não consegue reproduzir, você não consegue confirmar que corrigiu.

#### 2. Defina o comportamento esperado

"Ao buscar por 'Padaria', o cliente 'Padaria do João' deve aparecer."

#### 3. Isole a camada

Trabalhe **de trás para frente** — é mais rápido:

```sql
-- O dado existe no banco?
SELECT * FROM Clientes WHERE Nome LIKE '%Padaria%';
```

| Resultado | Conclusão |
|-----------|-----------|
| Não retorna | O problema é na **gravação**, não na listagem |
| Retorna, mas `Ativo = 0` | O filtro "somente ativos" está escondendo — **não é bug** |
| Retorna e está ativo | O problema é da listagem → continue |

#### 4. Logs

`App_Data/Logs/` — algum aviso no horário?

#### 5. Breakpoint, seguindo o fluxo

`ClientesController.Index` → `ClienteAppServico.Listar` →
`ClienteRepositorio.Buscar`

Inspecione: o `filtro` chegou certo? O `total` bate? `pagina.Itens.Count` é o
esperado?

#### 6. Veja o SQL

Se `Itens` vier vazio mas o `SELECT` manual funciona, o problema está na
**tradução da consulta**. Ative `Database.Log` (seção 24, passo 6) e compare o
SQL gerado com o seu.

#### 7. Corrija **no lugar certo**

Esta é a parte que separa um bom desenvolvedor.

| Sintoma | Correção errada (remendo) | Correção certa |
|---------|---------------------------|----------------|
| Cliente inativo não aparece | Remover o filtro da listagem | Deixar claro na tela que o filtro está ativo |
| Total de páginas errado | Ajustar o número na View | Corrigir o `Count()` no repositório |
| Acento não encontra | `ToLower()` nos dois lados | Ajustar o *collation* da coluna |

> Se a correção é um `if` na View para "consertar" o que veio errado, você está
> tratando o sintoma. Suba até onde o dado nasceu errado.

#### 8. Escreva um teste que falha **antes** da correção

Este é o passo que impede o bug de voltar:

```csharp
[TestMethod]
public void Busca_por_nome_parcial_encontra_o_cliente()
{
    _servico.Criar(DadosValidos(/* Nome = "Padaria do Joao" */));

    var resultado = _servico.Listar(new FiltroDeClientes { TermoDeBusca = "Padaria" });

    Assert.AreEqual(1, resultado.TotalDeItens);
}
```

Rode **antes** de corrigir: ele precisa **falhar**. Um teste que passa antes da
correção não está testando o bug.

#### 9. Valide

O caso original funciona? Os casos vizinhos continuam funcionando?

#### 10. Revise o impacto

A correção afeta a API? Os relatórios? A área Admin?

---

## 27 - Upload de arquivos

**Arquivo:** `Infrastructure/Arquivos/ArmazenamentoLocalDeArquivos.cs`

Upload é um dos pontos mais perigosos de qualquer aplicação web.

### O que um atacante tenta — e a defesa

| Ataque | Defesa | Onde |
|--------|--------|------|
| Enviar `virus.aspx` e acessá-lo pelo navegador | **Lista de permissão** de extensões | `ExtensoesPermitidas` |
| `..\..\Web.config` (*path traversal*) | **Ignorar o nome enviado**; gerar GUID | `Guid.NewGuid() + extensao` |
| Arquivo de 10 GB | Limite no código **e** no Web.config | `TamanhoMaximoDeUploadEmBytes` |
| Renomear `virus.exe` → `foto.jpg` | Conferir os **magic bytes** | `ConteudoCorrespondeAExtensao` |

### Lista de permissão, nunca lista de bloqueio

O instinto é bloquear o perigoso (`.exe`, `.aspx`). Isso **não funciona**: é
impossível listar tudo, e basta esquecer uma extensão (`.ashx`, `.config`,
`.cshtml`, `.svc`) para abrir a porta.

Inverta: **só entra o que está na lista**.

### O nome do arquivo nunca vem do usuário

O nome é dado do usuário, e dado do usuário **não vira caminho no servidor**.
Gerando um GUID resolvemos de uma vez: path traversal, colisão de nomes e
vazamento de informação.

### O banco guarda o nome, nunca o caminho

`Produto.NomeDoArquivoDeImagem` guarda só `a1b2c3.jpg`. Quem transforma nome em
caminho é o `IArmazenamentoDeArquivos`. Assim, mudar a pasta (ou ir para storage
em nuvem) não exige reescrever linha nenhuma do banco.

### Como a imagem chega até a tela

Os arquivos ficam em `~/App_Data/Uploads/<pasta>/`, e **o ASP.NET bloqueia
acesso HTTP direto a `App_Data`** — de propósito: é essa recusa que impede
baixarem o banco de dados, os logs e os e-mails que também moram ali.

Então quem serve a imagem é um Controller:

```
Salvar    → grava em  ~/App_Data/Uploads/produtos/<guid>.jpg
Banco     → guarda    "<guid>.jpg"          (só o nome, nunca o caminho)
Exibir    → monta     "/arquivos/produtos/<guid>.jpg"
Navegador → GET       /arquivos/produtos/<guid>.jpg
              ↓
          Web.config  <location path="arquivos">  → manda para o ASP.NET
              ↓
          RouteConfig  rota "arquivos/{pasta}/{nome}"
              ↓
          ArquivosController.Obter   [Authorize]
              ↓
          IArmazenamentoDeArquivos.Abrir  → valida e devolve o Stream
```

**São três peças que só funcionam juntas** — e é isso que torna este fluxo um
bom estudo de caso:

| Peça | Sem ela |
|------|---------|
| `<location path="arquivos">` no `Web.config` | o IIS vê ".jpg", entrega ao handler de arquivo estático, não acha o arquivo físico e devolve **404 antes do ASP.NET** |
| A rota em `RouteConfig.cs` | a URL cairia na rota padrão e viraria `controller=arquivos, action=produtos` |
| O `ArquivosController` | ninguém lê o arquivo de dentro de `App_Data` |

> **Como reconhecer o 404 do IIS:** ele traz o cabeçalho `X-SourceFiles` com o
> caminho de disco que o servidor tentou abrir. Se você vir isso, o problema é de
> *handler*, não de rota nem de Controller.

### As defesas de quem SERVE o arquivo

Receber arquivo é perigoso; **servir também é**. O nome vem da URL, ou seja, do
usuário. `ArmazenamentoLocalDeArquivos.Abrir` aplica:

| Defesa | Contra |
|--------|--------|
| `Path.GetFileName` e recusa se o nome mudou | `../../Web.config`, `..%2f`, caminho absoluto |
| Pasta validada (lista fechada, na rota **e** no Controller) | `/arquivos/../../App_Data/` |
| Extensão conferida contra a mesma lista de permissão da gravação | devolver `.config`, `.cs` ou `.eml` ao navegador |
| Caminho resolvido conferido contra a raiz | qualquer escape que tenha passado pelas anteriores |
| `Content-Type` deduzido da **extensão**, nunca do que o cliente enviou | o navegador interpretar a "imagem" como HTML |
| Sessão **ou** link assinado — nunca "o nome é difícil de adivinhar" | avatar (dado pessoal) acessível a quem tiver a URL |
| Toda recusa devolve o **mesmo 404** | descobrir, pela diferença de resposta, o que existe no servidor |

### As duas formas de provar que você pode ver o arquivo

O `ArquivosController` aceita **duas** provas, e só essas duas:

1. **Ter sessão** — o caso das telas do sistema: o cookie de autenticação chega
   junto com a requisição da tag `<img>`.
2. **Apresentar um link assinado** — a URL traz `expira` e `assinatura`, e o
   servidor recalcula o HMAC para conferir.

> **Repare que o `[Authorize]` NÃO está na classe.** Ele não pode estar: um
> filtro de classe roda *antes* da action e recusaria o link assinado sem nem
> olhar para a assinatura. A autorização aqui é feita **dentro** da action,
> porque existem duas portas válidas.
>
> É um caso legítimo de fugir do padrão "proteja na classe", e ele cobra um
> preço: ao criar uma action nova nesse Controller, a proteção **não vem de
> graça**. Por isso a decisão está documentada no topo do arquivo.

### O link assinado e temporário

`Domain/Seguranca/AssinaturaDeLinkTemporario.cs`

**O problema.** Exigir sessão está certo, e tem uma consequência prática: essas
imagens **não funcionam em e-mail**. O cliente de e-mail não tem cookie, e a
imagem chega quebrada.

A saída errada seria remover a proteção e publicar a pasta. A saída certa é um
link que carrega **a própria prova** de que o servidor o autorizou — para **um
arquivo só** e por **pouco tempo**:

```
/arquivos/produtos/abc.jpg?expira=1789012345&assinatura=9f8a...
```

O servidor calcula `HMAC-SHA256(pasta + nome + expira, chaveSecreta)` e põe o
resultado na URL. Ao receber a requisição, recalcula e compara. Disso saem três
propriedades:

| Propriedade | Por quê |
|-------------|---------|
| **Não dá para forjar** | sem a chave, ninguém produz a assinatura de outro arquivo |
| **Não dá para estender** | `expira` faz parte do que é assinado; mudar a data invalida tudo |
| **Não guarda estado** | nada vai ao banco — o servidor *recalcula* a resposta |

É exatamente o mecanismo das *pre-signed URLs* do Amazon S3 e do Azure Blob.

**Onde ver funcionando:** abra um produto com imagem
(`/Produtos/Detalhes/{id}`). Abaixo da foto há o link temporário, pronto para
copiar — e ele abre em uma janela anônima, sem login.

#### Três detalhes que parecem pequenos e não são

- **O separador `|` entre os campos.** Concatenar sem separador criaria uma
  ambiguidade explorável: pasta `"produtos"` + arquivo `"a.jpg"` e pasta
  `"produto"` + arquivo `"sa.jpg"` produziriam a mesma carga (`produtosa.jpg`) e
  a mesma assinatura válida. Essa família de erro tem nome — *ambiguidade de
  concatenação* — e aparece sempre que campos de tamanho variável viram uma
  string só.

- **Base64url, e não Base64.** O alfabeto comum usa `+`, `/` e `=`, que precisam
  de escape em URL e costumam ser corrompidos por quem copia e cola o link.

- **Uma chave própria (`Seguranca:ChaveDeLinks`).** São três chaves no
  `Web.config`, e não uma. Se a de links vazar, o atacante forja link de imagem
  — e nada além disso. Com chave única, o mesmo vazamento permitiria forjar
  token JWT e entrar como qualquer usuário. Isso se chama **separação de
  segredos por propósito**.

#### A limitação que você precisa conhecer

O link **não é revogável**: enquanto não expirar, quem o tiver entra. É a mesma
limitação do JWT, e pelo mesmo motivo — a validação não consulta nada. Daí a
validade curta (`Arquivos:ValidadeDoLinkEmMinutos`, 1 hora por padrão), e daí
ele só servir para conteúdo cuja exposição temporária seja aceitável. Para um
documento sigiloso, a resposta certa continua sendo exigir sessão.

#### Como isso é testado

`Dominio/AssinaturaDeLinkTemporarioTestes.cs`: **um** teste de caso feliz e
**sete** de ataque — trocar o arquivo, trocar a pasta, esticar a data, usar link
vencido, inventar assinatura, omitir parâmetros, assinar com outra chave.

O de "omitir parâmetros" merece atenção: é a família da famosa falha de JWT com
`alg: none`, em que o verificador aceita a **ausência de prova** como prova.

E o armazenamento em si tem 14 testes de integração contra o disco de verdade
(`ArmazenamentoDeArquivosTestes.cs`) — *path traversal* em quatro variações,
*magic bytes* (incluindo o `.wav` disfarçado de `.webp`), extensão na leitura e
na gravação, tamanho.

### Na edição, arquivo vazio significa "manter"

Um erro comum: o usuário edita o preço e **perde a foto** porque o campo de
upload veio vazio. Veja `ProdutosController.ConverterArquivo`, que devolve `null`
nesse caso.

---

## 28 - Área administrativa

**Pasta:** `Web/Areas/Admin/`

| Tela | O que faz |
|------|-----------|
| Dashboard | Indicadores, vendas por dia, mais vendidos |
| Usuários | Conceder/remover roles, desbloquear |
| Auditoria | Consulta da trilha (**só leitura**) |

### O que é uma Area

Um "sub-site" com Controllers e Views próprios. Aqui a separação é por **nível de
acesso**: tudo em `/Admin` exige a role Administrador.

> **A pasta não protege nada.** Pasta separada é organização; autorização é
> código — está em `ControllerAdministrativoBase`.

### A auditoria não tem editar nem excluir

E isso é proposital. **Uma trilha que pode ser alterada não prova nada.** Se o
próprio administrador pudesse apagar o registro do que fez, a auditoria seria
inútil.

### A única exceção arquitetural do projeto

`UsuariosController` recebe o `BancoDeDados` **diretamente**. Por quê?

"Usuário" não é entidade do nosso domínio — é do ASP.NET Identity. Criar
`IUsuarioRepositorio` + `UsuarioAppServico` + `UsuarioDto` para envolver o
`UserManager` seria uma camada inteira sem nenhuma regra de negócio dentro:
apenas repasse.

A exceção está **documentada e limitada a um controller**. Se você copiar esse
modelo para Clientes ou Pedidos, está cometendo o erro que a arquitetura existe
para evitar.

#### O preço da exceção: dois `DbContext` na mesma requisição

Toda exceção arquitetural cobra um preço. O desta você precisa saber calcular,
porque é o tipo de coisa que não aparece em teste nenhum — só em produção, meses
depois, quando alguém pergunta "por que a auditoria não bate?".

Uma requisição a `/Admin/Usuarios` carrega **dois** `DbContext` diferentes:

| Contexto | Quem cria | Quem usa |
|----------|-----------|----------|
| `BancoDeDados` do Autofac | container, `InstancePerRequest` | `IAuditoriaServico` (injetado no controller) |
| `BancoDeDados` do OWIN | `CreatePerOwinContext`, em `Startup.Auth.cs` | `UserManager` / `RoleManager` do Identity |

Dois contextos significam **duas transações**. Conceder uma permissão e registrar
essa concessão na trilha de auditoria são gravações independentes: se a segunda
falhar, a primeira permanece. Não existe "tudo ou nada" aqui.

Compare com qualquer caso de uso do domínio — `PedidoAppServico.Finalizar` altera
pedido, itens, estoque e auditoria em **um** contexto e **um** `SaveChanges`.
A garantia existe lá, e não existe aqui.

#### O bug que isso já causou neste projeto

Não é hipótese. `IAuditoriaServico.Registrar` apenas *adiciona* o registro ao
contexto — quem grava é a Unidade de Trabalho. Nos casos de uso do domínio isso
funciona sozinho, porque o caso de uso já chama `Salvar()` no fim para persistir
a mudança de negócio, e a auditoria vai junto.

**Aqui não havia caso de uso, então não havia ninguém chamando `Salvar()`.**

O efeito era invisível e grave:

- a tela dizia "Permissões atualizadas";
- a permissão **realmente mudava** (quem grava isso é o `UserManager`, no contexto do OWIN);
- o registro de auditoria era descartado no fim da requisição.

Resultado: o controller mais sensível do sistema tinha trilha **vazia** — enquanto
a documentação afirmava que toda ação ali era auditada. A correção definitiva foi
o método `IAuditoriaServico.RegistrarEGravar`, que abre a própria gravação — a
história completa, incluindo a primeira versão da correção (um `GravarAuditoria()`
privado no controller) e por que ela foi descartada, está na
[seção 19](#19---logging-e-auditoria).

> **A lição não é "nunca abra exceção".** É que uma exceção tem consequências que
> se propagam para longe do lugar onde ela foi aberta. Aqui ela custou uma
> garantia transacional e um bug silencioso de compliance.

#### Por que não unificar, então?

Unificar exigiria fazer o OWIN resolver o contexto do Autofac — mudança de
infraestrutura maior do que o problema justifica neste projeto.

O que **não** se pode é fingir que a garantia existe. Por isso o limite está
escrito em três lugares: no comentário do método, aqui, e na tabela acima.

**Quando decidir por conta própria:** aceite uma exceção assim quando (a) o
código envolvido não tem regra de negócio, (b) o custo da camada seria só
repasse, e (c) você consegue escrever, em uma frase, qual garantia está abrindo
mão. Se travar no item (c), não é exceção — é atalho.

---

## 29 - Segurança

Checklist do que está implementado e **onde**:

| Item | Onde |
|------|------|
| **Anti-forgery (CSRF)** | Filtro **global**, em formulário **e** AJAX — `ValidarAntiForgeryEmPostAttribute` |
| **XSS** | Razor escapa por padrão; `.text()` no JS |
| **SQL Injection** | EF6 sempre parametriza. **Zero SQL concatenado no projeto** |
| **Validação servidor** | `ModelState` + Value Objects + entidades |
| **Hash de senha** | Identity (PBKDF2 + salt) |
| **Política de senha** | 8+ caracteres, maiúscula, minúscula, dígito e símbolo |
| **Segredos** | `appSettings` + arquivo externo em produção |
| **Cookie de autenticação** | `HttpOnly` e `SameSite=Lax` sempre; `Secure` automático fora de desenvolvimento (`Startup.Auth.cs`) |
| **Força bruta** | Lockout 5 tentativas / 15 min — nas telas **e** em `/api/token` |
| **2FA** | Hash, expiração, tentativas, uso único, invalidação do anterior, limite de envios — nas telas **e** na API |
| **Upload seguro** | Lista de permissão, magic bytes, GUID, limite |
| **Download seguro** | sessão **ou** link assinado, pasta em lista fechada, extensão validada, caminho resolvido, 404 uniforme |
| **Link temporário de arquivo** | HMAC-SHA256 sobre pasta+nome+validade, chave própria, comparação em tempo constante ([seção 27](#27---upload-de-arquivos)) |
| **Path traversal** | Nome gerado na gravação + nome saneado e caminho resolvido na leitura |
| **Open redirect** | `Url.IsLocalUrl` em `RedirecionarComSeguranca` |
| **Enumeração de usuários** | Mensagens vagas no login e no "esqueci a senha" |
| **Cabeçalhos** | `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` |
| **Exposição de versão** | `X-Powered-By` (`Web.config`), `X-AspNet-Version` (`enableVersionHeader`) e `X-AspNetMvc-Version` (`Global.asax.cs`) |
| **Logs seguros** | Nunca senha, token ou código 2FA |
| **Trilha de auditoria** | Gravada na mesma chamada da ação, incluindo a área Admin |

### A falha de segurança mais comum não é um erro de código

Em quase todo caso real de proteção que "existia e não protegia", o código dos
dois lados estava **certo**. O que faltava era a **ligação** entre eles.

Seis exemplos concretos, todos corrigidos, todos deste projeto:

| Proteção | O que estava errado | Onde estudar |
|----------|---------------------|--------------|
| **Anti-forgery em AJAX** | o cliente mandava o token no cabeçalho; o servidor lia só o campo do formulário | [seção 13](#13---jquery-e-ajax) |
| **2FA na API** | `/api/token` nunca consultava `TwoFactorEnabled` — a senha bastava | [seção 17](#17---2fa-autenticação-em-dois-fatores) |
| **Lockout na API** | `/api/token` não contava tentativas: força bruta ilimitada por ali | [seção 17](#17---2fa-autenticação-em-dois-fatores) |
| **Lockout do administrador** | a conta do *seed* tinha `LockoutEnabled = 0`: o bloqueio nunca se aplicava a ela | [seção 16](#16---roles) |
| **Cookie `Secure`** | dependia de uma chave do `Web.Release.config` que não governa o cookie do OWIN | [seção 31](#31---preparação-para-produção) |
| **Escrita em Produtos** | a API exigia Administrador; a tela aceitava qualquer Vendedor — e a documentação jurava que as duas eram iguais | [seção 21](#21---api-rest) |

Repare no padrão. Em nenhum deles havia criptografia mal feita, comparação
insegura ou SQL concatenado. Havia um lado falando e o outro não escutando.

> **Nenhuma das seis seria descoberta lendo um arquivo.** Cinco apareceram ao
> **executar**; a sexta, ao **comparar dois arquivos lado a lado**. Revisão de
> código é excelente para achar erro de lógica, e é justamente cega para o que
> só existe entre dois componentes.

#### O que fazer com essa informação

| Pergunta | Por que ela pega o que a revisão não pega |
|----------|------------------------------------------|
| "Quem **lê** o que eu escrevi aqui?" | Anti-forgery: o cliente escrevia no cabeçalho, o servidor lia o campo |
| "Esta proteção tem **mais de uma porta de entrada**?" | 2FA e lockout existiam na tela e não na API |
| "Este dado de configuração é **realmente consultado**?" | `LockoutEnabled = 0` no seed; chave do `Web.Release.config` que ninguém lia |
| "Eu vi isso **acontecer**, ou só vi o código que deveria fazer acontecer?" | as seis |
| "Os **dois lados** que eu afirmo serem iguais estão abertos lado a lado?" | tela e API de Produtos: cada arquivo estava certo sozinho |

A última é a mais valiosa, e vale para muito além de segurança. Este projeto
aplica a mesma regra ao próprio material: onde a documentação afirma que algo
funciona, alguém executou — e onde não há cobertura automatizada, a
[seção 23](#23---testes) diz isso com todas as letras.

#### E o antídoto estrutural: segurança por construção

Corrigir cada caso é o mínimo. O que evita o próximo é tirar a decisão das mãos
de quem pode esquecer:

| Em vez de... | O projeto faz |
|--------------|---------------|
| `[ValidateAntiForgeryToken]` em cada POST | filtro **global**; a exceção é que precisa ser declarada |
| `[Authorize(Roles = "Administrador")]` em cada controller Admin | uma **classe base** que já tem o atributo |
| lembrar de chamar `Salvar()` depois de `Registrar()` | `RegistrarEGravar` para quem não tem transação própria |
| conferir "tem estoque?" em cada tela que vende | `Produto.DisponivelParaVenda()`, uma regra com nome e teste |
| deduzir o status HTTP lendo a mensagem de erro | tipos de exceção — o compilador participa |

> Prefira sempre o padrão **seguro por construção** ao padrão **seguro por
> disciplina**. Disciplina falha em um dia corrido; construção não.

> **HTTPS** merece uma nota à parte: o projeto **não força** HTTPS. Não há
> redirecionamento HTTP→HTTPS no código — isso é configuração do servidor web,
> e está na lista da [seção 31](#31---preparação-para-produção). O que existe é o
> cabeçalho **HSTS**, inserido pelo `Web.Release.config` só na publicação em
> Release — e ele só faz sentido **depois** que o certificado estiver válido,
> porque o navegador grava a instrução por um ano. Leia o comentário no arquivo
> antes de publicar.

### Dependências desatualizadas

Uma das formas mais comuns de um sistema ficar vulnerável **sem ninguém ter
escrito uma linha insegura**.

O `nuget restore` avisa (`NU1901`–`NU1904`). **Leia esses avisos.** Este projeto
usa `System.IdentityModel.Tokens.Jwt` **6.35.0** exatamente por isso: as versões
anteriores à 6.34.0 têm a CVE-2024-21319.

No Visual Studio: *Gerenciar Pacotes NuGet → aba Atualizações*.

### Open redirect: um ataque elegante e pouco conhecido

```
https://nosso-sistema/Conta/Login?urlDeRetorno=https://site-falso.com
```

O link parece legítimo (**o domínio é o nosso**), a vítima faz login de verdade
e, logo depois, é jogada em uma cópia idêntica da nossa tela, que pede a senha
"de novo". Como ela acabou de vir do site verdadeiro, não desconfia.

`Url.IsLocalUrl` aceita apenas caminhos do próprio site.

---

## 30 - Performance

### Onde os problemas realmente aparecem

| Problema | Sintoma | Correção |
|----------|---------|----------|
| **N+1** | Tela lenta que piora com o volume | `ObterPorIds`, `Include` |
| **Sem paginação** | Consumo de memória cresce sem parar | `Skip`/`Take` **no banco** |
| **Paginação em memória** | `ToList()` antes do `Skip` | Paginar antes de materializar |
| **Sem `AsNoTracking`** | Listagens lentas, memória alta | Usar em toda leitura |
| **Sem índice** | Filtro lento em tabela grande | Criar índice |
| **`LIKE '%x%'`** | Não usa índice | Full-Text Search, se necessário |
| **HTML proporcional ao volume** | Página trava no navegador com muitos registros | Janela de páginas no `_Paginacao` |

### N+1 também acontece fora do "seu" código

O N+1 de livro é um `foreach` com um `ObterPorId` dentro. O deste projeto era
mais disfarçado — e por isso mais instrutivo. Ficava na tela de usuários do
Admin:

```csharp
.Select(u => new UsuarioAdminViewModel
{
    // ...
    Roles = string.Join(", ", Usuarios.GetRoles(u.Id))   // <-- aqui
})
```

Com 200 usuários na tela: **1 consulta para a lista + 200 para as permissões**.

Repare no que *não* havia ali: nenhum LINQ suspeito, nenhum *lazy loading*,
nenhuma linha com cara de consulta. Havia uma chamada a um método do
`UserManager` — que por dentro vai ao banco.

> **N+1 não é um problema "do Entity Framework".** É o padrão de consultar
> dentro de um laço, com qualquer ferramenta. Sempre que um método for chamado
> uma vez por item de uma lista, pergunte o que ele faz por dentro.

A correção é sempre a mesma: **uma** consulta para todos os ids, e um dicionário
em memória. Veja `UsuariosController.ObterRolesPorUsuario`.

### O HTML também precisa parar de crescer

A paginação no banco resolve metade do problema: a consulta devolve 25 linhas
independentemente do tamanho da tabela. A outra metade é o que a tela **desenha**.

O `_Paginacao.cshtml` deste projeto renderizava um link para **cada** página.
Com 40 registros é uma barrinha simpática; com 200 mil registros são 8.000
elementos `<li>` em cada carregamento — a página trava no navegador, e o
servidor gastou tempo montando HTML que ninguém clica.

Hoje ele mostra no máximo uma janela de páginas em volta da atual, mais atalhos
para a primeira e a última. O custo do HTML passa a ser **constante**.

> O mesmo raciocínio da paginação no banco, aplicado um andar acima: **nunca
> deixe o volume de dados decidir o tamanho da resposta** — nem a do SQL, nem a
> do HTML.

### A regra mais importante

> **Não otimize antes de medir.**

Escreva o código claro primeiro. Quando houver lentidão, **meça** (SQL Server
Profiler, `Database.Log`, aba Network) e otimize o que realmente está lento.

Veja um exemplo honesto em `PedidoRepositorio.Buscar`: o comentário explica qual
seria a versão mais rápida (projeção direta) e **por que não a usamos** — o ganho
não compensaria a perda de legibilidade no volume deste projeto.

### Quando a projeção se paga

`Infrastructure/Dados/Repositorios/ConsultaDeRelatorios.cs`.

"Produtos mais vendidos" via repositório carregaria todos os pedidos do período
com todos os itens para somar em memória: centenas de MB e dezenas de segundos.
Um `GROUP BY` no SQL Server devolve 10 linhas em milissegundos.

> A diferença não é "estilo": é a diferença entre a tela abrir e a aplicação cair.

---

## 31 - Preparação para produção

### O que o `Web.Release.config` já faz

Ao publicar em Release, a transformação automaticamente:

- remove `debug="true"`
- troca `customErrors` para `On`
- define `Ambiente:Desenvolvimento = false`
- troca o provedor de e-mail para SMTP
- define `Aplicacao:UrlBase` como um placeholder que você **precisa** alterar
- liga `requireSSL` em `httpCookies` (cookies do `System.Web`)
- insere o cabeçalho `Strict-Transport-Security` (HSTS) — **só ative com
  certificado válido**; o navegador grava a instrução por um ano

> **O que ela NÃO faz:** ligar o `Secure` no cookie de autenticação (esse cookie
> é do OWIN e obedece só ao `CookieSecure` de `Startup.Auth.cs`), nem mexer na
> connection string e nos segredos — de propósito, para que nada sensível fique
> em arquivo versionado. Os dois estão na lista abaixo por isso.

### O que depende de VOCÊ

| Item | Ação |
|------|------|
| **Segredos** | Gere chaves novas (`scripts/gerar-chaves.ps1`) e mova para arquivo externo |
| **Connection string** | Aponte para o SQL Server real: troque a seção por `<connectionStrings configSource="conexoes.config" />` e mantenha o arquivo fora do versionamento (ou defina no próprio IIS) |
| **`Aplicacao:UrlBase`** | Troque o placeholder `https://ALTERE-PARA-SEU-DOMINIO` |
| **Cookie `Secure`** | Nada a fazer: já vira `Always` quando `Ambiente:Desenvolvimento` é `false` — **confirme** que a chave está `false` |
| **SMTP** | Preencha host, porta e credenciais em `<system.net><mailSettings>` (hoje são `ALTERE`) |
| **Senha do admin** | Troque a senha inicial no primeiro acesso |
| **Migrations** | `Update-Database -Script`, revise o SQL, aplique em janela controlada |
| **Backup** | Configure **antes** de aplicar qualquer migration |
| **Chaves secretas** | Gere valores novos com `.\scripts\gerar-chaves.ps1` — são **três** (`Seguranca:ChaveDeCodigos`, `Jwt:Chave`, `Seguranca:ChaveDeLinks`) e cada uma protege uma coisa diferente |
| **Validade do link de arquivo** | `Arquivos:ValidadeDoLinkEmMinutos` — link assinado não é revogável; quanto menor, melhor ([seção 27](#27---upload-de-arquivos)) |

### O que depende da INFRAESTRUTURA (e nenhum código resolve)

Este projeto **não** é "production-ready" só porque compila e os testes passam.
Ainda faltam, e dependem do seu ambiente:

- certificado TLS válido e redirecionamento HTTP→HTTPS no servidor
- backup automatizado **com restauração testada**
- monitoramento e alertas (o log em arquivo não avisa ninguém às 3h)
- centralização de logs, se houver mais de uma instância
- e-mail em fila (o envio síncrono atual trava a requisição)
- **health check** — não existe nenhum. A página inicial não serve: ela é
  `[Authorize]`, então um monitor sem credencial recebe um redirecionamento para
  o login e conclui que o site está no ar mesmo com o banco fora. A única página
  anônima é `/Home/Sobre`, que não toca no banco e portanto também não prova nada
- plano de rollback
- rate limiting / WAF na borda
- revisão de permissões do usuário do banco (nunca `sa`)

> Chamar de "pronto para produção" um sistema que compila é o erro que gera
> incidente na primeira semana. Seja específico sobre **o que está** e **o que
> não está** pronto.

---

## 32 - Checklist final

Antes de publicar:

```
[ ] Debug desativado (Web.Release.config)
[ ] Connection string do ambiente correta
[ ] Segredos gerados e FORA do controle de versão
[ ] HTTPS com certificado válido
[ ] customErrors = On (sem stack trace na tela)
[ ] Logging gravando em pasta com permissão de escrita
[ ] Banco criado e migrations aplicadas (via script revisado)
[ ] Backup configurado e restauração TESTADA
[ ] Usuário administrador criado e senha inicial TROCADA
[ ] Authentication funcionando
[ ] Authorization testada com um usuário NÃO-admin
[ ] 2FA testado de ponta a ponta
[ ] AntiForgery ativo (teste um POST sem token)
[ ] Ambiente:Desenvolvimento = false (e o que liga o CookieSecure = Always)
[ ] 2FA testado tambem em POST /api/token
[ ] Lockout testado tambem em POST /api/token
[ ] Upload protegido (teste enviar um .exe renomeado)
[ ] Logs sem senha, token ou código 2FA
[ ] Pacotes sem vulnerabilidade conhecida (leia os avisos do restore)
[ ] Testes passando (unidade + integração)
[ ] Build em Release sem erros
[ ] Monitoramento e alertas configurados
[ ] Plano de rollback definido
```

---

## Para onde ir depois

### O que você leva daqui

Um conjunto de práticas que **não** dependem do .NET Framework: separação de
responsabilidades, inversão de dependência, modelagem de domínio, testes que
valem a pena, e o hábito de perguntar *"onde esta regra deveria morar?"*.

Isso se transfere inteiro para .NET moderno, Java, Node ou qualquer outra
plataforma. O que muda é a sintaxe e as bibliotecas — não o raciocínio.

### As cinco ideias que resumem o curso

1. **Regra de negócio mora na entidade.** Se você escreveu `if (pedido.Status ==
   ...)` fora do domínio, a regra vazou. [Seção 05](#05---domain-o-coração-do-sistema).

2. **Abstração só se paga quando existe uma segunda implementação ou algo a
   substituir em teste.** `IRelogio` existe; `IReservaDeEstoque` não — e as duas
   decisões estão justificadas no código. [Seção 07](#07---injeção-de-dependência).

3. **Segurança por construção, não por disciplina.** Anti-forgery global,
   `[Authorize]` na classe base do Admin, `RegistrarEGravar` para quem não tem
   transação própria. Tudo que depende de alguém *lembrar* um dia falha.
   [Seção 29](#29---segurança).

4. **Valide na fronteira, garanta no banco.** A verificação em C# produz a
   mensagem amigável; o índice `UNIQUE` produz a garantia. Você precisa das
   duas, e pelos motivos certos. [Seção 09](#09---sql-server).

5. **Dívida técnica escrita é decisão; dívida escondida é armadilha.** Onde este
   projeto abre mão de algo, está dito onde a pessoa vai encontrar o problema.

### Se você for mudar este projeto

Na ordem, sempre:

1. [Seção 24](#24---debug-como-investigar-um-problema) — entenda o que acontece hoje.
2. [Seção 26](#26---como-corrigir-um-bug) — se for um defeito.
3. [Seção 25](#25---como-adicionar-uma-feature) — se for algo novo.
4. `scripts\testar.ps1` — antes de considerar pronto.

### Coisas que este projeto deliberadamente NÃO faz

Conhecer os limites de um sistema faz parte de conhecê-lo. Nenhum dos itens
abaixo é esquecimento — cada um foi decidido e está explicado no código:

| Ausente | Por quê | Onde está escrito |
|---------|---------|-------------------|
| *Refresh token* na API | o token dura 30 min e é renovado com nova autenticação; *refresh* exigiria estado no servidor, que é o que o JWT evita | [seção 22](#22---jwt) |
| Fila para envio de e-mail | o envio é síncrono e pequeno; fila traz infraestrutura (worker, *retry*, *dead letter*) sem problema medido que a justifique | [seção 18](#18---e-mail) |
| `PATCH` na API | exige distinguir "campo ausente" de "campo nulo" em JSON; `PATCH` pela metade é pior que `PATCH` nenhum | `Controllers/Api/ClientesApiController.cs` |
| Gateway de pagamento real | `Pagamento` é simulado; a integração real mudaria a modelagem (agregado próprio, *webhook*, idempotência) | `Domain/Pedidos/Pagamento.cs` |
| `AutoMapper` | mapeamento à mão custa 20 linhas e transforma erro de execução em erro de compilação | `Application/Clientes/ClienteDtos.cs` |
| Repositório genérico `IRepositorio<T>` | seria um `DbSet` com outro nome: não esconde nada e não expressa o negócio | `Domain/Clientes/IClienteRepositorio.cs` |

Se você for implementar algum deles, comece pelo arquivo da última coluna: o
raciocínio que levou à ausência é o mesmo que vai dizer se o seu caso mudou.
