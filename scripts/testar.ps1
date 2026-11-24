<#
.SYNOPSIS
    Executa os testes automatizados.

.PARAMETER Unidade
    Executa apenas os testes de unidade (rapidos, sem banco).

.PARAMETER Integracao
    Executa apenas os testes de integracao (precisam do SQL Server).

.EXAMPLE
    .\scripts\testar.ps1
    .\scripts\testar.ps1 -Unidade
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuracao = 'Debug',

    [switch]$Unidade,

    [switch]$Integracao
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot

# ---------------------------------------------------------------------------
# Localizar o vstest.console.exe (vem com o Visual Studio)
# ---------------------------------------------------------------------------
$vstest = $null
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"

if (Test-Path $vswhere) {
    $caminhoVs = & $vswhere -latest -property installationPath 2>$null
    if ($caminhoVs) {
        $candidato = Join-Path $caminhoVs 'Common7\IDE\Extensions\TestPlatform\vstest.console.exe'
        if (Test-Path $candidato) { $vstest = $candidato }
    }
}

if (-not $vstest) {
    $doPath = Get-Command vstest.console.exe -ErrorAction SilentlyContinue
    if ($doPath) { $vstest = $doPath.Source }
}

if (-not $vstest) {
    throw 'vstest.console.exe nao encontrado. Instale o Visual Studio, ou use Teste > Executar Todos os Testes na IDE.'
}

# O adaptador do MSTest é o que permite ao vstest ENCONTRAR os testes.
# Sem ele, o comando roda e informa "0 testes" - sem erro nenhum.
$adaptador = Get-ChildItem -Path (Join-Path $raiz 'packages') -Directory -Filter 'MSTest.TestAdapter.*' |
             Select-Object -First 1

if (-not $adaptador) {
    throw "Pacote MSTest.TestAdapter nao encontrado. Rode 'nuget restore' primeiro."
}

$caminhoDoAdaptador = Join-Path $adaptador.FullName 'build\_common'

# ---------------------------------------------------------------------------
# Montar a lista de assemblies
# ---------------------------------------------------------------------------
$assemblies = @()

$executarTudo = -not ($Unidade -or $Integracao)

if ($Unidade -or $executarTudo) {
    $assemblies += Join-Path $raiz "tests\GestaoPedidos.UnitTests\bin\$Configuracao\GestaoPedidos.UnitTests.dll"
}

if ($Integracao -or $executarTudo) {
    $assemblies += Join-Path $raiz "tests\GestaoPedidos.IntegrationTests\bin\$Configuracao\GestaoPedidos.IntegrationTests.dll"
}

foreach ($a in $assemblies) {
    if (-not (Test-Path $a)) {
        throw "Assembly de teste nao encontrado: $a`nCompile a solucao antes (ou rode scripts\setup.ps1)."
    }
}

if ($Integracao -or $executarTudo) {
    Write-Host ''
    Write-Host '  Os testes de integracao usam o banco GestaoPedidos_Testes' -ForegroundColor DarkGray
    Write-Host '  (separado do banco de desenvolvimento). Ele e criado automaticamente.' -ForegroundColor DarkGray
}

Write-Host ''
& $vstest $assemblies "/TestAdapterPath:$caminhoDoAdaptador" '/Logger:console;verbosity=minimal'

if ($LASTEXITCODE -ne 0) {
    Write-Host ''
    Write-Host '  Ha testes falhando.' -ForegroundColor Red
    exit $LASTEXITCODE
}

Write-Host ''
Write-Host '  Todos os testes passaram.' -ForegroundColor Green
