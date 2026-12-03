# Publica uma versao nova: .\publicar.ps1 2.0.1 "o que mudou"
# Troca o numero da versao, compila, grava versao.txt (versao + sha256) e envia pro GitHub.
# Os apps instalados veem a atualizacao na proxima vez que abrirem.
param([Parameter(Mandatory)][string]$Versao, [string]$Mensagem = "Versao $Versao")
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if ($Versao -notmatch '^\d+\.\d+\.\d+$') { throw 'Versao no formato 2.0.1' }

function Set-Text($file, $pattern, $value) {
    $t = [IO.File]::ReadAllText($file, [Text.Encoding]::UTF8) -replace $pattern, $value
    [IO.File]::WriteAllText($file, $t, (New-Object Text.UTF8Encoding $false))
}
Set-Text "$root\src\App.cs" 'Assembly(File)?Version\("[\d.]+"\)' "Assembly`$1Version(`"$Versao.0`")"
Set-Text "$root\src\app.manifest" 'version="[\d.]+" name="DevStack.Pulso"' "version=`"$Versao.0`" name=`"DevStack.Pulso`""

& "$root\build.ps1"
$hash = (Get-FileHash "$root\dist\Pulso-Setup.exe" -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$root\versao.txt", "$Versao`n$hash`n")

git -C $root add -A
git -C $root commit -m $Mensagem
git -C $root tag "v$Versao"
git -C $root push origin main --tags
"Publicado v$Versao"
