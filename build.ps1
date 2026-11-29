param([switch]$Test,[switch]$Installer,[string]$NsisPath)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path "$framework\csc.exe")) { $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$compiler = Join-Path $framework 'csc.exe'
$outputDir = Join-Path $PSScriptRoot 'dist\1.7.0'
[IO.Directory]::CreateDirectory($outputDir) | Out-Null
$refs = @('System.dll','System.Core.dll','System.Xml.dll','System.Xml.Linq.dll','System.Web.Extensions.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Xaml.dll','Microsoft.VisualBasic.dll')
$refs += @('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll','UIAutomationTypes.dll','UIAutomationProvider.dll','ReachFramework.dll','System.Printing.dll') | ForEach-Object { Join-Path "$framework\WPF" $_ }
$arguments = @('/nologo','/optimize+','/codepage:65001','/langversion:5','/platform:anycpu','/resource:src\UI\Styles.xaml,Styles')
foreach($ref in $refs) { $arguments += "/reference:$ref" }
$files = @(Get-ChildItem src -Recurse -Filter *.cs | Sort-Object FullName | ForEach-Object FullName)
& $compiler @arguments '/target:winexe' '/win32icon:src\UI\ChaosControl.ico' '/main:ChaosControl.App' "/out:$outputDir\ChaosControl.exe" @files
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o aplicativo.' }
if ($Test) {
    & $compiler @arguments '/target:exe' '/main:ChaosControl.Tests' "/out:$outputDir\Tests.exe" @files 'tests\Tests.cs'
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes.' }
    & "$outputDir\Tests.exe"
    if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes.' }
}
if ($Installer) {
    if (!$NsisPath) {
        $candidate = Get-Command makensis.exe -ErrorAction SilentlyContinue
        if ($candidate) { $NsisPath = $candidate.Source }
        elseif (Test-Path "${env:ProgramFiles(x86)}\NSIS\makensis.exe") { $NsisPath = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
        else { $NsisPath = Get-ChildItem "$env:LOCALAPPDATA\electron-builder\Cache\nsis" -Recurse -Filter makensis.exe -ErrorAction SilentlyContinue | Sort-Object { $_.FullName.Length } | Select-Object -First 1 -ExpandProperty FullName }
    }
    if (!$NsisPath) { throw 'Instale o NSIS 3 ou indique -NsisPath com o caminho de makensis.exe.' }
    & $NsisPath '/V2' 'installer\ChaosControl.nsi'
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao gerar o instalador.' }
}
Write-Host "Arquivos gerados em $outputDir"
