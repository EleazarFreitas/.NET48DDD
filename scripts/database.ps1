<#
.SYNOPSIS
    Cria ou atualiza o banco de dados aplicando as migrations pendentes.

.DESCRIPTION
    Usa o ef6.exe (a mesma ferramenta por tras do Update-Database do Visual
    Studio) para aplicar as migrations e rodar a carga inicial.

    ESTE SCRIPT NAO APAGA NADA.
    Se o banco ja existir, apenas aplica o que falta. Para recriar do zero,
    use -Recriar - e ele PEDE CONFIRMACAO antes de apagar.

.PARAMETER Script
    Em vez de aplicar, gera o SQL em um arquivo para revisao.
    É ASSIM QUE SE APLICA MIGRATION EM PRODUCAO: gere, revise, execute.

.PARAMETER Recriar
    Apaga e recria o banco. Pede confirmacao explicita.

.EXAMPLE
    .\scripts\database.ps1
    .\scripts\database.ps1 -Script
    .\scripts\database.ps1 -Recriar
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuracao = 'Debug',

    [switch]$Script,

    [switch]$Recriar
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot

$pastaBin = Join-Path $raiz "src\GestaoPedidos.Infrastructure\bin\$Configuracao"
$assembly = Join-Path $pastaBin 'GestaoPedidos.Infrastructure.dll'

if (-not (Test-Path $assembly)) {
    throw "Assembly nao encontrado em $assembly. Compile a solucao antes (ou rode scripts\setup.ps1)."
}

# ---------------------------------------------------------------------------
# Localizar o ef6.exe
#
# Ele vem dentro do pacote NuGet do EntityFramework, na pasta tools.
# ---------------------------------------------------------------------------
$ef6 = Get-ChildItem -Path (Join-Path $raiz 'packages') -Filter 'ef6.exe' -Recurse -ErrorAction SilentlyContinue |
       Where-Object { $_.FullName -match 'net45' } |
       Select-Object -First 1

if (-not $ef6) {
    throw "ef6.exe nao encontrado. Rode 'nuget restore GestaoPedidos.sln' primeiro."
}

# ---------------------------------------------------------------------------
# Arquivo de configuracao
#
# O ef6.exe precisa da connection string. Usamos a do projeto Web, que é a
# mesma que a aplicacao usa - assim nao existe risco de o script criar um banco
# diferente do que a aplicacao abre.
# ---------------------------------------------------------------------------
$configuracaoWeb = Join-Path $raiz 'src\GestaoPedidos.Web\Web.config'

if (-not (Test-Path $configuracaoWeb)) {
    throw "Web.config nao encontrado em $configuracaoWeb"
}

# Le o nome do banco apenas para exibir ao usuario.
$xml = [xml](Get-Content $configuracaoWeb)
$conexao = ($xml.configuration.connectionStrings.add | Where-Object { $_.name -eq 'GestaoPedidos' }).connectionString
$nomeDoBanco = if ($conexao -match 'Initial Catalog=([^;]+)') { $Matches[1] } else { '(desconhecido)' }

Write-Host ''
Write-Host "    Banco: $nomeDoBanco" -ForegroundColor DarkGray
Write-Host "    Conexao: $conexao" -ForegroundColor DarkGray

# ---------------------------------------------------------------------------
# Recriar (destrutivo) - EXIGE CONFIRMACAO
# ---------------------------------------------------------------------------
if ($Recriar) {
    Write-Host ''
    Write-Host '  ATENCAO: isto vai APAGAR o banco e TODOS os dados dele.' -ForegroundColor Red
    Write-Host "  Banco alvo: $nomeDoBanco" -ForegroundColor Red
    Write-Host ''

    $resposta = Read-Host "  Digite o nome do banco ($nomeDoBanco) para confirmar"

    if ($resposta -ne $nomeDoBanco) {
        Write-Host '  Cancelado. Nada foi alterado.' -ForegroundColor Yellow
        return
    }

    Write-Host '  Apagando o banco...' -ForegroundColor Yellow

    $comandoSql = "IF DB_ID('$nomeDoBanco') IS NOT NULL BEGIN " +
                  "ALTER DATABASE [$nomeDoBanco] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                  "DROP DATABASE [$nomeDoBanco]; END"

    & sqlcmd -S '(localdb)\MSSQLLocalDB' -Q $comandoSql | Out-Null
    Write-Host '    Banco apagado.' -ForegroundColor DarkGray
}

# ---------------------------------------------------------------------------
# Gerar script (para producao) ou aplicar (desenvolvimento)
# ---------------------------------------------------------------------------
if ($Script) {
    $saida = Join-Path $raiz 'migrations.sql'

    Write-Host ''
    Write-Host '    Gerando o script SQL (nada sera executado)...' -ForegroundColor Cyan

    & $ef6.FullName database update --assembly $assembly --config $configuracaoWeb --script | Out-File -FilePath $saida -Encoding UTF8

    if ($LASTEXITCODE -ne 0) { throw 'Falha ao gerar o script.' }

    Write-Host "    Script gerado em: $saida" -ForegroundColor Green
    Write-Host ''
    Write-Host '    ANTES DE EXECUTAR EM PRODUCAO, REVISE O ARQUIVO.' -ForegroundColor Yellow
    Write-Host '    Procure especialmente por DropColumn e DropTable: eles APAGAM DADOS.' -ForegroundColor Yellow
    Write-Host '    E faca backup antes.' -ForegroundColor Yellow
    return
}

Write-Host ''
Write-Host '    Aplicando as migrations...' -ForegroundColor Cyan

& $ef6.FullName database update --assembly $assembly --config $configuracaoWeb

if ($LASTEXITCODE -ne 0) { throw 'Falha ao aplicar as migrations.' }

Write-Host '    OK - Banco atualizado e dados iniciais carregados.' -ForegroundColor Green
