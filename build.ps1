# Gera dist\Pulso-Setup.exe usando so o que ja vem no Windows (compilador do .NET Framework 4.8).
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
New-Item -ItemType Directory -Force "$root\dist", "$root\obj" | Out-Null

# Icone: PNGs desenhados aqui e empacotados num .ico (formato PNG-dentro-de-ICO, aceito desde o Vista).
Add-Type -AssemblyName System.Drawing
$sizes = 256, 48, 32, 16
$pngs = foreach ($s in $sizes) {
    $b = New-Object Drawing.Bitmap $s, $s; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
    $g.Clear([Drawing.Color]::FromArgb(14, 15, 14))
    $k = $s / 256.0
    $pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(212, 255, 58)), ([Math]::Max(2, 20 * $k)); $pen.LineJoin = 'Miter'
    $pts = @(@(36, 140), @(88, 140), @(110, 80), @(146, 188), @(170, 118), @(220, 118)) | ForEach-Object { New-Object Drawing.PointF ($_[0] * $k), ($_[1] * $k) }
    $g.DrawLines($pen, [Drawing.PointF[]]$pts); $g.Dispose()
    $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); , $ms.ToArray()
}
$ico = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ico
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
[IO.File]::WriteAllBytes("$root\obj\pulso.ico", $ico.ToArray())

$out = "$root\obj\Pulso.exe"
$refs = 'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Management.dll', 'Microsoft.CSharp.dll',
        'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll' | ForEach-Object { "/r:$fw\$_" }
& "$fw\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 `
    "/win32icon:$root\obj\pulso.ico" "/win32manifest:$root\src\app.manifest" "/resource:$root\src\ui.xaml,ui.xaml" `
    "/out:$out" @refs "$root\src\Engine.cs" "$root\src\App.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar' }

# Autoteste do motor sem abrir o app (carregar a dll nao pede administrador).
$r = powershell -NoProfile -Command "[Reflection.Assembly]::LoadFrom('$out') | Out-Null; [Pulso.Engine]::SelfTest()"
if ($r -ne 'OK') { throw "Autoteste falhou: $r" }
# Leitura do versao.txt do atualizador.
Copy-Item $out "$root\obj\teste.dll" -Force  # carrega uma copia para nao travar o exe
[Reflection.Assembly]::LoadFrom("$root\obj\teste.dll") | Out-Null
$i = [Pulso.Updater]::Parse("2.10.3`r`n" + ('A' * 64) + "`n")
$ok = $i.Versao -eq [Version]'2.10.3' -and $i.Sha256 -eq ('a' * 64) -and -not [Pulso.Updater]::Parse('lixo') -and
      -not [Pulso.Updater]::Parse("2.0.1`nabc") -and [Pulso.Updater]::Atual.Revision -eq -1
if (-not $ok) { throw 'Autoteste do atualizador falhou' }

Copy-Item $out "$root\dist\Pulso-Setup.exe" -Force
"Pronto: $root\dist\Pulso-Setup.exe ($([math]::Round((Get-Item $out).Length / 1KB)) KB) - autoteste OK"
