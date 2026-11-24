<#
.SYNOPSIS
    Gera chaves secretas criptograficamente seguras para producao.

.DESCRIPTION
    As chaves do Web.config versionado sao de DESENVOLVIMENTO e estao publicas
    em qualquer clone do repositorio. Antes de ir para producao voce PRECISA
    gerar chaves novas.

    Para que serve cada uma:

      Seguranca:ChaveDeCodigos
          "Pepper" do HMAC dos codigos 2FA. Sem ela, um vazamento do banco
          permitiria descobrir os codigos por forca bruta (sao so 1.000.000
          de combinacoes de 6 digitos).

      Jwt:Chave
          Assina os tokens da API. Quem tiver esta chave consegue FORJAR um
          token valido e entrar como qualquer usuario, inclusive administrador.

      Seguranca:ChaveDeLinks
          Assina os links temporarios de arquivo (imagem de produto enviada
          por e-mail). Quem tiver esta chave consegue forjar link para
          qualquer arquivo servido - e NADA ALEM DISSO. É uma chave separada
          das outras duas de proposito: o estrago de um vazamento fica
          proporcional ao que vazou. Veja Domain/Seguranca/AssinaturaDeLinkTemporario.cs.

    Trate as tres como senha de banco de dados.

    ATENCAO: a aplicacao aceita qualquer valor com 32+ caracteres
    (Infrastructure/Servicos/ConfiguracaoDoWebConfig.cs). Esse check barra
    apenas o esquecimento grosseiro - ele NAO mede entropia. A chave de
    desenvolvimento do Web.config passa nele, e é publica. Por isso este
    script existe: ele é a unica garantia de que as tres chaves de producao
    sao realmente aleatorias.

.EXAMPLE
    .\scripts\gerar-chaves.ps1
    .\scripts\gerar-chaves.ps1 -Arquivo segredos.config
#>
[CmdletBinding()]
param(
    [int]$Tamanho = 64,

    [string]$Arquivo
)

$ErrorActionPreference = 'Stop'

function Nova-Chave([int]$bytes) {
    # RandomNumberGenerator, e NAO Get-Random.
    #
    # Get-Random usa System.Random, um gerador PSEUDO-aleatorio semeado pelo
    # relogio: a sequencia é previsivel. Para material criptografico o correto é
    # sempre um gerador criptograficamente seguro.
    $buffer = New-Object byte[] $bytes
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $rng.GetBytes($buffer)
        return [Convert]::ToBase64String($buffer)
    }
    finally {
        $rng.Dispose()
    }
}

$chaveDeCodigos = Nova-Chave $Tamanho
$chaveJwt = Nova-Chave $Tamanho
$chaveDeLinks = Nova-Chave $Tamanho

$conteudo = @"
<?xml version="1.0" encoding="utf-8"?>
<!--
  SEGREDOS DE PRODUCAO - NAO VERSIONE ESTE ARQUIVO.

  Gerado em $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') por scripts/gerar-chaves.ps1

  Como usar:
    1. Salve este arquivo como "segredos.config" AO LADO do Web.config.
    2. No Web.config, aponte a secao appSettings para ele:

           <appSettings file="segredos.config">

       As chaves daqui SOBRESCREVEM as do Web.config.

    3. Confirme que "segredos.config" esta no .gitignore.

  ATENCAO: trocar estas chaves em um sistema ja em uso tem efeitos imediatos:
    - ChaveDeCodigos: os codigos 2FA em transito deixam de funcionar
      (o usuario so precisa pedir outro - impacto pequeno);
    - Jwt:Chave: TODOS os tokens de API emitidos sao invalidados na hora
      (os clientes precisam se autenticar de novo - planeje a troca);
    - Seguranca:ChaveDeLinks: os links temporarios ja enviados por e-mail
      passam a devolver 404 (quem precisar pede outro - impacto pequeno).
-->
<appSettings>
  <add key="Seguranca:ChaveDeCodigos" value="$chaveDeCodigos" />
  <add key="Jwt:Chave" value="$chaveJwt" />
  <add key="Seguranca:ChaveDeLinks" value="$chaveDeLinks" />
</appSettings>
"@

if ($Arquivo) {
    Set-Content -Path $Arquivo -Value $conteudo -Encoding UTF8
    Write-Host ''
    Write-Host "  Arquivo gerado: $Arquivo" -ForegroundColor Green
    Write-Host '  NAO versione este arquivo.' -ForegroundColor Yellow
}
else {
    Write-Host ''
    Write-Host '  CHAVES GERADAS' -ForegroundColor Green
    Write-Host '  --------------' -ForegroundColor DarkGray
    Write-Host ''
    Write-Host $conteudo
    Write-Host ''
    Write-Host '  Para gravar em arquivo:' -ForegroundColor Cyan
    Write-Host '     .\scripts\gerar-chaves.ps1 -Arquivo src\GestaoPedidos.Web\segredos.config' -ForegroundColor DarkGray
}

Write-Host ''
