# Gera o programa pronto para instalar na loja.
#   .\publicar.ps1                 -> executável autônomo (não precisa instalar o .NET no computador da loja)
#   .\publicar.ps1 -Leve           -> menor, mas exige o ".NET 8 Desktop Runtime" instalado
# Resultado na pasta: .\publicado\  (copie a pasta inteira ou só o EletronicaNewStar.exe)
param([switch]$Leve)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$saida = Join-Path $PSScriptRoot 'publicado'
if (Test-Path $saida) { Remove-Item $saida -Recurse -Force }

# Antes de publicar, roda os testes das regras de negócio
dotnet test tests/NewStar.Tests -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Os testes falharam. Nada foi publicado.' }

$args = @('publish', 'src/NewStar.Desktop', '-c', 'Release', '-r', 'win-x64', '-o', $saida, '--nologo', '-v', 'q')
if ($Leve) {
    $args += @('--self-contained', 'false')
} else {
    $args += @('--self-contained', 'true', '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true')
}
dotnet @args
if ($LASTEXITCODE -ne 0) { throw 'A publicação falhou.' }

Write-Host ''
Write-Host "Pronto: $saida\EletronicaNewStar.exe" -ForegroundColor Green
Write-Host 'Os dados do sistema ficam em %LOCALAPPDATA%\EletronicaNewStar (banco, fotos e backups).'
