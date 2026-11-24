<#
.SYNOPSIS
    Regenera as listas de arquivos (<Compile> e <Content>) do projeto Web.

.DESCRIPTION
    O projeto usa o formato classico de .csproj (nao-SDK), no qual CADA arquivo
    precisa estar listado no projeto. Quando voce cria um arquivo pelo Visual
    Studio, ele faz isso sozinho.

    Este script serve para quando os arquivos foram criados FORA do Visual
    Studio (por outro editor, por um gerador, ou clonando uma pasta). Sem ele,
    o arquivo existe em disco mas nao é compilado - e voce recebe um erro
    "o tipo X nao pode ser encontrado" apesar de estar olhando para o codigo.

.EXAMPLE
    .\scripts\atualizar-csproj.ps1
#>
param(
    [string]$Raiz = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

$projeto = Join-Path $Raiz 'src\GestaoPedidos.Web\GestaoPedidos.Web.csproj'
$pastaWeb = Join-Path $Raiz 'src\GestaoPedidos.Web'

if (-not (Test-Path $projeto)) {
    throw "Projeto nao encontrado em $projeto"
}

Write-Host "Atualizando $projeto" -ForegroundColor Cyan

# Extensoes que entram como <Compile> (codigo) e como <Content> (vao para o site)
$extensoesDeCodigo = @('.cs')
$extensoesDeConteudo = @('.cshtml', '.config', '.asax', '.css', '.js', '.ico', '.png', '.jpg', '.svg', '.eot', '.ttf', '.woff', '.woff2')

$arquivos = Get-ChildItem -Path $pastaWeb -Recurse -File |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|packages|node_modules)\\' }

$compile = @()
$content = @()

foreach ($arquivo in $arquivos) {
    $relativo = $arquivo.FullName.Substring($pastaWeb.Length + 1)
    $extensao = $arquivo.Extension.ToLower()

    if ($extensoesDeCodigo -contains $extensao) {
        $compile += "    <Compile Include=`"$relativo`" />"
    }
    elseif ($extensoesDeConteudo -contains $extensao) {
        # O proprio .csproj e o packages.config nao entram como Content.
        if ($relativo -ne 'packages.config') {
            $content += "    <Content Include=`"$relativo`" />"
        }
    }
}

$compile = $compile | Sort-Object
$content = $content | Sort-Object

$xml = Get-Content $projeto -Raw

# Substitui os blocos entre os marcadores
$blocoCompile = ($compile -join "`r`n")
$blocoContent = ($content -join "`r`n")

$xml = [regex]::Replace($xml,
    '(?s)(<!--INICIO-COMPILE-->).*?(<!--FIM-COMPILE-->)',
    "`$1`r`n$blocoCompile`r`n    `$2")

$xml = [regex]::Replace($xml,
    '(?s)(<!--INICIO-CONTENT-->).*?(<!--FIM-CONTENT-->)',
    "`$1`r`n$blocoContent`r`n    `$2")

Set-Content -Path $projeto -Value $xml -Encoding UTF8

Write-Host "  $($compile.Count) arquivos de codigo" -ForegroundColor Green
Write-Host "  $($content.Count) arquivos de conteudo" -ForegroundColor Green
Write-Host "Pronto. Recarregue o projeto no Visual Studio." -ForegroundColor Cyan
