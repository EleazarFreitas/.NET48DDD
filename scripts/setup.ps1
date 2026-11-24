<#
.SYNOPSIS
    Prepara o projeto para rodar: pacotes, compilacao e banco de dados.

.DESCRIPTION
    Execute uma unica vez apos clonar o repositorio.

    O script é SEGURO: ele nao apaga banco nem dados. Se o banco ja existir,
    apenas aplica as migrations que faltam.

.EXAMPLE
    .\scripts\setup.ps1
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuracao = 'Debug'
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot

function Escrever-Etapa([string]$texto) {
    Write-Host ''
    Write-Host "==> $texto" -ForegroundColor Cyan
}

function Escrever-Ok([string]$texto) {
    Write-Host "    OK - $texto" -ForegroundColor Green
}

function Escrever-Aviso([string]$texto) {
    Write-Host "    ! $texto" -ForegroundColor Yellow
}

Write-Host ''
Write-Host '  GESTAO DE PEDIDOS - preparacao do ambiente' -ForegroundColor White
Write-Host '  ------------------------------------------' -ForegroundColor DarkGray

# ---------------------------------------------------------------------------
# 1. Verificar as ferramentas
# ---------------------------------------------------------------------------
Escrever-Etapa 'Verificando as ferramentas necessarias'

# MSBuild: procuramos primeiro pelo vswhere (forma oficial de localizar o
# Visual Studio) e, se nao houver, tentamos o PATH.
$msbuild = $null
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"

if (Test-Path $vswhere) {
    $caminhoVs = & $vswhere -latest -requires Microsoft.Component.MSBuild -property installationPath 2>$null
    if ($caminhoVs) {
        $candidato = Join-Path $caminhoVs 'MSBuild\Current\Bin\MSBuild.exe'
        if (Test-Path $candidato) { $msbuild = $candidato }
    }
}

if (-not $msbuild) {
    $doPath = Get-Command msbuild.exe -ErrorAction SilentlyContinue
    if ($doPath) { $msbuild = $doPath.Source }
}

if (-not $msbuild) {
    throw "MSBuild nao encontrado. Instale o Visual Studio com o workload 'Desenvolvimento para ASP.NET e web'."
}
Escrever-Ok "MSBuild: $msbuild"

# NuGet: se nao estiver instalado, baixamos para a pasta scripts/ferramentas.
$nuget = (Get-Command nuget.exe -ErrorAction SilentlyContinue).Source

if (-not $nuget) {
    $pastaFerramentas = Join-Path $PSScriptRoot 'ferramentas'
    $nuget = Join-Path $pastaFerramentas 'nuget.exe'

    if (-not (Test-Path $nuget)) {
        Escrever-Aviso 'nuget.exe nao encontrado no PATH. Baixando...'
        New-Item -ItemType Directory -Force -Path $pastaFerramentas | Out-Null

        # TLS 1.2 é obrigatorio: o nuget.org recusa conexoes mais antigas, e o
        # PowerShell 5 nao usa TLS 1.2 por padrao.
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri 'https://dist.nuget.org/win-x86-commandline/latest/nuget.exe' -OutFile $nuget
    }
}
Escrever-Ok "NuGet: $nuget"

# LocalDB
$localdb = Get-Command sqllocaldb.exe -ErrorAction SilentlyContinue
if (-not $localdb) {
    Escrever-Aviso 'sqllocaldb nao encontrado. Se voce usa outro SQL Server, ajuste a connection string no Web.config.'
} else {
    $instancias = & sqllocaldb.exe info
    if ($instancias -notcontains 'MSSQLLocalDB') {
        Escrever-Aviso 'Criando a instancia MSSQLLocalDB...'
        & sqllocaldb.exe create MSSQLLocalDB | Out-Null
    }
    & sqllocaldb.exe start MSSQLLocalDB | Out-Null
    Escrever-Ok 'SQL Server LocalDB (MSSQLLocalDB) em execucao'
}

# ---------------------------------------------------------------------------
# 2. Restaurar os pacotes NuGet
# ---------------------------------------------------------------------------
Escrever-Etapa 'Restaurando os pacotes NuGet'

$solucao = Join-Path $raiz 'GestaoPedidos.sln'
& $nuget restore $solucao -NonInteractive

if ($LASTEXITCODE -ne 0) { throw 'Falha ao restaurar os pacotes NuGet.' }
Escrever-Ok 'Pacotes restaurados'

Escrever-Aviso 'Leia os avisos NU1901-NU1904 acima, se houver: eles indicam pacotes com vulnerabilidade conhecida.'

# ---------------------------------------------------------------------------
# 3. Compilar
# ---------------------------------------------------------------------------
Escrever-Etapa "Compilando a solucao ($Configuracao)"

& $msbuild $solucao /p:Configuration=$Configuracao /verbosity:minimal /nologo

if ($LASTEXITCODE -ne 0) { throw 'Falha na compilacao.' }
Escrever-Ok 'Compilacao concluida'

# ---------------------------------------------------------------------------
# 4. Banco de dados
# ---------------------------------------------------------------------------
Escrever-Etapa 'Criando/atualizando o banco de dados'

& (Join-Path $PSScriptRoot 'database.ps1') -Configuracao $Configuracao

# ---------------------------------------------------------------------------
# 5. Conferir a configuracao do IIS Express
#
# O Visual Studio guarda as portas do site em
#     .vs\GestaoPedidos\config\applicationhost.config
# um arquivo LOCAL, que o .gitignore nao versiona: cada maquina gera o seu.
#
# E ja aconteceu de ele sair errado, com um binding http E um https na MESMA
# porta. Uma porta TCP é HTTP ou HTTPS, nunca as duas: o http.sys registra o
# primeiro binding e ignora o segundo. O IIS Express passa a servir HTTP puro
# na porta de HTTPS, e o F5 morre com ERR_SSL_PROTOCOL_ERROR - que PARECE erro
# de certificado, mas é erro de protocolo. O diagnostico completo esta em
# docs\docs.md, secao 24.
#
# Esta etapa detecta e corrige isso. Ela é uma CONVENIENCIA, nao um
# pre-requisito: se qualquer coisa der errado aqui, avisamos e seguimos, porque
# nada do que veio antes depende dela.
# ---------------------------------------------------------------------------
Escrever-Etapa 'Conferindo a configuracao do IIS Express'

try {
    $csprojWeb = Join-Path $raiz 'src\GestaoPedidos.Web\GestaoPedidos.Web.csproj'

    # A porta é LIDA DO CSPROJ, nunca fixada aqui. Script e projeto divergirem
    # foi exatamente a origem do bug que esta etapa existe para evitar - repetir
    # o numero aqui seria plantar a proxima divergencia.
    $portaSsl = ([xml](Get-Content $csprojWeb)).Project.PropertyGroup.IISExpressSSLPort |
                Where-Object { $_ } | Select-Object -First 1

    $configIis = Join-Path $raiz '.vs\GestaoPedidos\config\applicationhost.config'

    if (-not $portaSsl) {
        Escrever-Aviso 'Nao foi possivel ler IISExpressSSLPort do csproj. Etapa ignorada.'
    }
    elseif (-not (Test-Path $configIis)) {
        Escrever-Ok "Nada a conferir ainda - o Visual Studio cria o applicationhost.config no primeiro F5 (porta $portaSsl)."
    }
    else {
        # PreserveWhitespace ANTES do Load, senao o Save() reindenta o arquivo
        # inteiro e a "correcao de uma linha" vira um diff de centenas.
        # Mexer o minimo no arquivo de outra ferramenta é boa educacao.
        $xml = New-Object System.Xml.XmlDocument
        $xml.PreserveWhitespace = $true
        $xml.Load($configIis)

        $site = $xml.configuration.'system.applicationHost'.sites.site |
                Where-Object { $_.name -eq 'GestaoPedidos.Web' }

        if (-not $site) {
            Escrever-Aviso 'O site GestaoPedidos.Web ainda nao existe no applicationhost.config. Etapa ignorada.'
        }
        else {
            # O defeito: um binding http apontando para a porta de HTTPS.
            # O @() garante array mesmo quando ha um unico binding no arquivo.
            $intrusos = @($site.bindings.binding | Where-Object {
                $_.protocol -eq 'http' -and $_.bindingInformation -match ":$($portaSsl):"
            })

            if ($intrusos.Count -eq 0) {
                Escrever-Ok "Bindings corretos - a porta $portaSsl responde so por HTTPS."
            }
            else {
                foreach ($intruso in $intrusos) {
                    # Remove junto a indentacao que precede o elemento; sem isso
                    # sobra uma linha em branco no lugar do binding removido.
                    $anterior = $intruso.PreviousSibling

                    if ($anterior -and $anterior.NodeType -eq [System.Xml.XmlNodeType]::Whitespace) {
                        [void]$anterior.ParentNode.RemoveChild($anterior)
                    }

                    [void]$intruso.ParentNode.RemoveChild($intruso)
                }

                $xml.Save($configIis)

                Escrever-Ok "Corrigido: removido binding http indevido na porta $portaSsl."
                Escrever-Aviso 'FECHE o IIS Express (icone na bandeja) antes do F5 - ele mantem o binding antigo em memoria.'
            }
        }
    }
}
catch {
    Escrever-Aviso "Nao foi possivel conferir o applicationhost.config: $($_.Exception.Message)"
    Escrever-Aviso 'Isso nao impede o setup. Se o F5 der ERR_SSL_PROTOCOL_ERROR, veja docs\docs.md secao 24.'
}

# ---------------------------------------------------------------------------
# Pronto
# ---------------------------------------------------------------------------
Write-Host ''
Write-Host '  PRONTO' -ForegroundColor Green
Write-Host '  ------' -ForegroundColor DarkGray
Write-Host ''
Write-Host '  1. Abra GestaoPedidos.sln no Visual Studio'
Write-Host '  2. Defina GestaoPedidos.Web como projeto de inicializacao'
Write-Host '  3. Pressione F5'
Write-Host ''
Write-Host '  Usuario:  ' -NoNewline; Write-Host 'admin@gestaopedidos.local' -ForegroundColor Yellow
Write-Host '  Senha:    ' -NoNewline; Write-Host 'Admin@123456' -ForegroundColor Yellow
Write-Host ''
Write-Host '  Os e-mails de desenvolvimento sao gravados em:'
Write-Host '     src\GestaoPedidos.Web\App_Data\Emails\' -ForegroundColor DarkGray
Write-Host ''
Write-Host '  Comece o curso por docs\docs.md' -ForegroundColor Cyan
Write-Host ''
