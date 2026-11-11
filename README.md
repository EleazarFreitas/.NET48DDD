# Gestão de Pedidos

Sistema de gestão de pedidos/vendas em **.NET Framework 4.8 + ASP.NET MVC 5**,
construído como **curso prático de desenvolvimento web profissional**.

O material do curso é o **próprio código-fonte**: cada arquivo explica, em
comentários, *por que* foi feito daquele jeito — inclusive quando a decisão foi
**não** usar um padrão.

> **Comece por [`docs/docs.md`](docs/docs.md)** — é o índice do curso.

O sistema está **completo e funcional**: compila sem avisos, os **165 testes**
passam, e todo botão de toda tela faz o que diz. Não há defeitos plantados nem
partes "deixadas como exercício".

---

## O que é este projeto

Um sistema real o suficiente para demonstrar os problemas do dia a dia:

- cadastro de **clientes**, **produtos** e **categorias**
- **pedidos** com itens, desconto por volume e controle de estoque
- **pagamento** simulado e ciclo de vida completo do pedido
- **autenticação** (cadastro, login, recuperação de senha, **2FA por e-mail**)
- **autorização** por perfil (Administrador / Vendedor)
- **área administrativa** com painel, usuários e auditoria
- **API REST** protegida por **JWT** (produtos e clientes)
- **upload** de imagens com validação de segurança, servidas por um endpoint
  autenticado — com **link assinado e temporário** para uso fora da sessão
- **logging** e **auditoria de negócio**

---

## Pré-requisitos

| Item | Observação |
|------|------------|
| **Visual Studio 2022+** | com a carga de trabalho *ASP.NET e desenvolvimento web* |
| **.NET Framework 4.8** | Developer Pack |
| **SQL Server LocalDB** | vem junto com o Visual Studio |

Confirme o LocalDB:

```powershell
sqllocaldb info      # deve listar MSSQLLocalDB
```

### Instalação automática

```powershell
git clone <url-do-repositorio>
cd .NET48DDD
.\scripts\setup.ps1
```

O script restaura os pacotes, compila a solução, cria o banco, aplica as
migrations e insere os dados de exemplo.

### Instalação manual

```powershell
# 1. Restaurar os pacotes NuGet
nuget restore GestaoPedidos.sln

# 2. Compilar
msbuild GestaoPedidos.sln /p:Configuration=Debug

# 3. Criar o banco e aplicar as migrations
.\scripts\database.ps1
```

---

## Como executar

1. Abra `GestaoPedidos.sln` no Visual Studio
2. Defina **GestaoPedidos.Web** como projeto de inicialização
3. Pressione **F5**

O Visual Studio abre o navegador na URL do IIS Express e cai direto na tela de
login (`/Conta/Login`) — a página inicial exige autenticação.

**Qual é a URL?** `https://localhost:44380`. A porta 44380 está na faixa que o
IIS Express reserva para HTTPS, e o projeto está configurado assim em quatro
lugares alinhados (`IISExpressSSLPort`, `IISUrl` e `SslPort` no `.csproj`, e
`Aplicacao:UrlBase` no `Web.config`).

Na primeira execução o navegador avisa sobre o certificado de desenvolvimento do
IIS Express — ele é autoassinado, e aceitar é o esperado em desenvolvimento.

> **Deu `ERR_SSL_PROTOCOL_ERROR`?** Não é o certificado. É o IIS Express
> servindo **HTTP puro** na porta de HTTPS, porque o `applicationhost.config` da
> sua máquina ficou com dois *bindings* na mesma porta (um `http` e um `https`)
> — e uma porta TCP é uma coisa ou outra, nunca as duas.
>
> Rode `.\scripts\setup.ps1` de novo: ele detecta e corrige. Depois **feche o
> IIS Express** (ícone na bandeja) antes do próximo F5, porque ele mantém o
> *binding* antigo em memória.
>
> O diagnóstico passo a passo está na [seção 24 de `docs/docs.md`](docs/docs.md#24---debug-como-investigar-um-problema).

### Acesso inicial

```
E-mail: admin@gestaopedidos.local
Senha:  Admin@123456
```

Criado pela carga inicial (`Infrastructure/Migrations/CargaInicial.cs`).
**Troque a senha no primeiro acesso.**

> A senha fixa no código só é aceitável porque este é um projeto de estudo.
> O arquivo explica as alternativas corretas para um sistema real.

---

## E-mails em desenvolvimento

Não é preciso configurar SMTP. Os e-mails (código 2FA, confirmação, recuperação
de senha) são gravados como arquivos `.eml`:

```
src/GestaoPedidos.Web/App_Data/Emails/
```

Abra o arquivo mais recente com o Bloco de Notas ou com qualquer cliente de
e-mail. Para usar SMTP de verdade, troque **uma linha** no `Web.config`:

```xml
<add key="Email:Provedor" value="Smtp" />
```

---

## Arquitetura

Grafo real de referências entre projetos (conferido nos `.csproj`):

```
Domain           →  nada (nem projeto, nem NuGet)
Application      →  Domain
Infrastructure   →  Domain, Application
Web              →  Domain, Application, Infrastructure
```

As setas apontam **para dentro**: o `Domain` não conhece ninguém, e a `Web`
conhece todos. `Infrastructure` depende de `Application` porque é ela quem
**implementa** os contratos declarados em `Application/Abstracoes/`.

| Projeto | Responsabilidade | Nunca contém |
|---------|------------------|--------------|
| **Domain** | Entidades, Value Objects, regras de negócio | EF6, MVC, qualquer NuGet |
| **Application** | Casos de uso, DTOs, contratos de infraestrutura | Regra de negócio, HTTP |
| **Infrastructure** | EF6, Identity, e-mail, arquivos, logging | Regra de negócio |
| **Web** | Controllers, Views, filtros, API | Regra de negócio, SQL |

Isso não é só combinado — é **garantido pelo compilador**: os projetos `Domain` e
`Application` não têm sequer um `packages.config`, então é impossível usar o
`DbContext` dentro de uma entidade.

```
/src
    GestaoPedidos.Domain            regras de negócio
    GestaoPedidos.Application       casos de uso
    GestaoPedidos.Infrastructure    EF6, Identity, e-mail, log
    GestaoPedidos.Web               MVC 5, Razor, Web API, OWIN
/tests
    GestaoPedidos.UnitTests         116 testes, sem banco
    GestaoPedidos.IntegrationTests   49 testes, infraestrutura real
/docs
    docs.md                         o curso
/scripts
    setup.ps1                       instalação completa
    database.ps1                    criar/atualizar o banco (-Script, -Recriar)
    testar.ps1                      executar os testes (-Unidade, -Integracao)
    gerar-chaves.ps1                gerar segredos para produção
    atualizar-csproj.ps1            re-listar arquivos no .csproj do Web
```

> `atualizar-csproj.ps1` só é necessário quando você cria arquivos **fora** do
> Visual Studio. O `.csproj` é do formato clássico (não-SDK): cada arquivo
> precisa estar listado nele, senão existe em disco mas não é compilado.

---

## Onde estudar cada assunto

| Assunto | Comece por |
|---------|-----------|
| **Fluxo de uma requisição** | `Web/Controllers/ClientesController.cs` |
| **Caso de uso** | `Application/Clientes/ClienteAppServico.cs` |
| **Modelagem de domínio** | `Domain/Pedidos/Pedido.cs` |
| **Value Objects** | `Domain/Clientes/Documento.cs` |
| **Serviço de domínio** | `Domain/Pedidos/ReservaDeEstoque.cs` |
| **Entity Framework 6** | `Infrastructure/Dados/Repositorios/ClienteRepositorio.cs` |
| **SQL escrito à mão (e por quê)** | `Infrastructure/Dados/Repositorios/PedidoRepositorio.cs` |
| **Mapeamento / banco** | `Infrastructure/Dados/Mapeamentos/ClienteMap.cs` |
| **Injeção de dependência** | `Web/App_Start/ConfiguracaoDeDependencias.cs` |
| **Autenticação e 2FA** | `Web/Controllers/ContaController.cs` |
| **Segurança do 2FA** | `Domain/Seguranca/CodigoDeVerificacao.cs` |
| **Link assinado (HMAC)** | `Domain/Seguranca/AssinaturaDeLinkTemporario.cs` |
| **API e JWT** | `Web/Controllers/Api/TokenController.cs` |
| **Tratamento de erros** | `Web/Filtros/TratamentoDeErroFilter.cs` |
| **Upload seguro** | `Infrastructure/Arquivos/ArmazenamentoLocalDeArquivos.cs` |
| **Servir arquivo com segurança** | `Web/Controllers/ArquivosController.cs` |
| **Testes** | `tests/GestaoPedidos.UnitTests/Dominio/PedidoTestes.cs` |
| **Configuração** | `Web/Web.config` |

Alguns arquivos contêm mais de uma classe. A tabela de "onde mora cada classe"
está na [seção 03 de `docs/docs.md`](docs/docs.md#03---como-executar).

### O caminho recomendado para a primeira leitura

```
1. Web/Controllers/ClientesController.cs          (o que chega)
2. Application/Clientes/ClienteAppServico.cs      (o que é orquestrado)
3. Domain/Clientes/Cliente.cs                     (onde a regra mora)
4. Infrastructure/Dados/Repositorios/
       ClienteRepositorio.cs                      (como vira SQL)
5. Web/Views/Clientes/Index.cshtml                (como vira tela)
```

Depois repita com **Pedido**, que é o fluxo mais rico do sistema.

---

## Testes

```powershell
.\scripts\testar.ps1
```

Ou no Visual Studio: **Teste → Executar Todos os Testes** (`Ctrl+R, A`).

| Suíte | Quantidade | Precisa de banco |
|-------|-----------|------------------|
| UnitTests | 116 | Não |
| IntegrationTests | 49 | Sim (`GestaoPedidos_Testes`, criado automaticamente) |

Os testes de integração usam um banco **separado** e fazem rollback de tudo ao
final de cada teste.

O que **não** tem cobertura automatizada, e por quê, está na
[seção 23 de `docs/docs.md`](docs/docs.md#23---testes). O mapa só é útil se for
honesto sobre os buracos.

---

## API

```bash
# 1. Obter o token  (-k: o certificado de desenvolvimento é autoassinado)
curl -k -X POST https://localhost:44380/api/token \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@gestaopedidos.local","senha":"Admin@123456"}'

# 2. Usar o token
curl -k https://localhost:44380/api/produtos \
  -H "Authorization: Bearer SEU_TOKEN"
```

| Endpoint | Verbo | Quem pode |
|----------|-------|-----------|
| `/api/token` | POST | público (e-mail + senha) |
| `/api/produtos` | GET | qualquer token válido |
| `/api/produtos/{id}` | GET | qualquer token válido |
| `/api/produtos` | POST | **só Administrador** |
| `/api/produtos/{id}` | PUT | **só Administrador** |
| `/api/produtos/{id}` | DELETE | **só Administrador** — *inativa*, não exclui |
| `/api/clientes` | GET | qualquer token válido |
| `/api/clientes/{id}` | GET | qualquer token válido |
| `/api/clientes` | POST | qualquer token válido |
| `/api/clientes/{id}` | PUT | qualquer token válido |
| `/api/clientes/{id}` | DELETE | qualquer token válido — *inativa*, não exclui |
| `/api/clientes/{id}/reativacao` | PUT | qualquer token válido |

> Produtos exige Administrador e clientes não porque **as telas são assim**: só o
> Administrador mexe no catálogo, que define preço. A autorização da API tem que
> espelhar a das telas — senão a API vira o caminho fácil para fazer o que a tela
> não deixa.

Coisas que costumam surpreender, documentadas em
[`docs/docs.md` §21 e §22](docs/docs.md#21---api-rest):

- `/api/token` aplica **a mesma política das telas**: e-mail confirmado, bloqueio
  por tentativas (5 erros → 15 min) e **segundo fator**;
- um Vendedor com token válido recebe **403** (e não 401) nas operações de
  escrita — ele é conhecido, só não é autorizado;
- o status HTTP de um erro vem do **tipo** da exceção, nunca do texto da mensagem.

Com 2FA ligado, a emissão tem dois passos. A primeira chamada responde `401` com
`segundoFatorNecessario` e envia o código por e-mail; repita incluindo `codigo`:

```bash
# O codigo chega em src/GestaoPedidos.Web/App_Data/Emails/
curl -k -X POST https://localhost:44380/api/token \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@gestaopedidos.local","senha":"Admin@123456","codigo":"123456"}'
```

---

## Vai mexer no código?

Leia nesta ordem — são as três seções que você vai reler:

| Preciso… | Seção |
|----------|-------|
| entender o que acontece hoje / investigar um problema | [24 — Debug](docs/docs.md#24---debug-como-investigar-um-problema) |
| corrigir um defeito | [26 — Como corrigir um bug](docs/docs.md#26---como-corrigir-um-bug) |
| acrescentar algo novo | [25 — Como adicionar uma feature](docs/docs.md#25---como-adicionar-uma-feature) |

E rode `.\scripts\testar.ps1` antes de considerar pronto.

---

## Antes de usar em produção

Este projeto compila, os testes passam e a aplicação funciona — mas **isso não é
o mesmo que estar pronto para produção**.

Leia a [seção 31 de `docs/docs.md`](docs/docs.md#31---preparação-para-produção),
que separa com clareza o que o código já resolve e o que **depende da sua
infraestrutura** (certificado TLS, backup testado, monitoramento, alertas, plano
de rollback).

No mínimo, antes de publicar:

```powershell
.\scripts\gerar-chaves.ps1     # gere segredos novos e mova para fora do repositório
```

São **três** chaves secretas, e elas são separadas de propósito
(`Seguranca:ChaveDeCodigos`, `Jwt:Chave`, `Seguranca:ChaveDeLinks`): cada uma
protege uma coisa diferente, então um vazamento causa um estrago proporcional ao
que vazou — e não acesso total.

Confirme também que `Ambiente:Desenvolvimento` está `false`: é essa chave que
liga o `Secure` no cookie de autenticação e desliga o detalhamento de erros.

---

## Licença

Material didático. Use, modifique e ensine à vontade.
