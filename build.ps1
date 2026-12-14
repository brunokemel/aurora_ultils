<#
.SYNOPSIS
Compila Aurora Dock sem baixar dependências; opcionalmente verifica e empacota.
.PARAMETER Test
Executa verificações isoladas e gera relatório e prévias em artifacts.
.PARAMETER Package
Inclui executável, fontes, licença e documentação no ZIP de distribuição.
.PARAMETER OutputDirectory
Diretório de saída relativo à raiz do projeto. Use outra pasta se bin estiver em uso.
#>
param([switch]$Test, [switch]$Package, [string]$OutputDirectory = 'bin')
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot

# Localiza o compilador e as referências do Framework instalado, sem exigir SDK ou NuGet.
$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath (Join-Path $frameworkRoot 'csc.exe'))) {
    $frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $frameworkRoot 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Instale ou ative o .NET Framework 4.8 do Windows.' }
$outputDirectory = Join-Path $projectRoot $OutputDirectory
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

# Desenha um ícone vetorial simples e grava o recurso ICO, sem baixar imagens.
Add-Type -AssemblyName System.Drawing
$bitmap = New-Object System.Drawing.Bitmap(64, 64)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::FromArgb(21, 32, 49))
$brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(163, 199, 255))
$graphics.FillEllipse($brush, 9, 9, 46, 46)
$font = New-Object System.Drawing.Font('Segoe UI', 38, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$ink = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(21, 32, 49))
$graphics.DrawString('a', $font, $ink, 15, 4)
$iconHandle = $bitmap.GetHicon()
$icon = [System.Drawing.Icon]::FromHandle($iconHandle)
$iconStream = [IO.File]::Create((Join-Path $outputDirectory 'AuroraDock.ico'))
try { $icon.Save($iconStream) } finally { $iconStream.Dispose(); $icon.Dispose(); $graphics.Dispose(); $bitmap.Dispose(); $brush.Dispose(); $ink.Dispose(); $font.Dispose() }
Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class AuroraBuildNative { [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon); }' -ErrorAction SilentlyContinue
[AuroraBuildNative]::DestroyIcon($iconHandle) | Out-Null

$references = @('System.dll', 'System.Core.dll', 'System.Management.dll', 'System.Xml.dll', 'System.Xaml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll') | ForEach-Object { '/reference:' + (Join-Path $frameworkRoot $_) }
$references += @('WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll') | ForEach-Object { '/reference:' + (Join-Path $frameworkRoot ('WPF\' + $_)) }
$sources = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }
$application = Join-Path $outputDirectory 'AuroraDock.exe'
$arguments = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/warn:4', '/utf8output', '/codepage:65001', "/out:$application", ('/win32manifest:' + (Join-Path $projectRoot 'src\app.manifest')), ('/win32icon:' + (Join-Path $outputDirectory 'AuroraDock.ico')), ('/resource:' + (Join-Path $projectRoot 'src\Theme.xaml') + ',Aurora.Theme.xaml')) + $references + $sources
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw 'A compilação falhou.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'src\App.config') -Destination ($application + '.config') -Force
Write-Output "Compilado: $application"
# O modo de teste recebe dados próprios e não executa a inicialização normal da aplicação.
if ($Test) {
    $artifacts = Join-Path $projectRoot 'artifacts'
    New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
    $process = Start-Process -FilePath $application -ArgumentList @('--self-test', '--data-dir', ('"' + $artifacts + '"')) -PassThru -WindowStyle Hidden
    if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'Verificação excedeu 30 segundos.' }
    if ($process.ExitCode -ne 0) {
        $errorLog = Join-Path $artifacts 'error.log'
        if (Test-Path -LiteralPath $errorLog) { Get-Content -LiteralPath $errorLog -Tail 35 }
        throw "Verificação falhou: $($process.ExitCode)"
    }
    Get-Content -LiteralPath (Join-Path $artifacts 'verification.txt') -Encoding UTF8
}
# Mantém o download individual alinhado à última compilação validada.
$downloadRoot = Join-Path $projectRoot 'Download'
New-Item -ItemType Directory -Path $downloadRoot -Force | Out-Null
foreach ($name in @('AuroraDock.exe', 'AuroraDock.exe.config', 'AuroraDock.ico')) {
    $sourcePath = Join-Path $outputDirectory $name
    $downloadPath = Join-Path $downloadRoot $name
    if ([IO.Path]::GetFullPath($sourcePath) -ne [IO.Path]::GetFullPath($downloadPath)) {
        Copy-Item -LiteralPath $sourcePath -Destination $downloadPath -Force
    }
}
if ($Package) {
    $releaseRoot = Join-Path $projectRoot 'release'
    # Um estágio novo evita incluir sobras de pacotes antigos na distribuição atual.
    $stagingRoot = Join-Path $releaseRoot ('staging-' + [Guid]::NewGuid().ToString('N'))
    $packageRoot = Join-Path $stagingRoot 'AuroraDock'
    New-Item -ItemType Directory -Path (Join-Path $packageRoot 'bin'), (Join-Path $packageRoot 'src') -Force | Out-Null
    foreach ($name in @('AuroraDock.exe', 'AuroraDock.exe.config', 'AuroraDock.ico')) {
        Copy-Item -LiteralPath (Join-Path $outputDirectory $name) -Destination (Join-Path $packageRoot 'bin') -Force
    }
    foreach ($name in @('build.ps1', 'Iniciar Aurora.cmd', 'Restaurar barra do Windows.cmd', 'README.md', 'LICENSE', 'CONTRIBUTING.md', 'SECURITY.md', 'CHANGELOG.md', '.editorconfig', '.gitattributes', '.gitignore')) {
        Copy-Item -LiteralPath (Join-Path $projectRoot $name) -Destination $packageRoot -Force
    }
    Copy-Item -LiteralPath (Join-Path $projectRoot 'docs') -Destination $packageRoot -Recurse -Force
    Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $packageRoot 'src') -Force
    }
    $archive = Join-Path $releaseRoot 'AuroraDock-Windows.zip'
    Compress-Archive -LiteralPath $packageRoot -DestinationPath $archive -Force
    Copy-Item -LiteralPath $archive -Destination (Join-Path $downloadRoot 'AuroraDock-Windows.zip') -Force
    # O estágio é descartável e foi criado dentro de release nesta execução.
    $resolvedStaging = (Resolve-Path -LiteralPath $stagingRoot).Path
    $resolvedRelease = (Resolve-Path -LiteralPath $releaseRoot).Path.TrimEnd('\') + '\'
    if (-not $resolvedStaging.StartsWith($resolvedRelease, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'O estágio do pacote está fora da pasta release.'
    }
    Remove-Item -LiteralPath $resolvedStaging -Recurse -Force
    Write-Output "Pacote: $archive"
}
