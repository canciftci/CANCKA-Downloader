$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dist = New-Item -ItemType Directory -Force -Path 'dist'
$app = Join-Path $dist.FullName 'CANCKA-Downloader.exe'
$setup = Join-Path $dist.FullName 'CANCKA-Downloader-Kur.exe'
$options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', '/win32icon:app.ico',
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Web.Extensions.dll')
& $compiler @options "/out:$app" /r:System.Web.dll src\Product.cs src\App.cs src\Audio.cs src\MainWindow.cs src\Preferences.cs src\Updates.cs src\ChromeSetup.cs
if ($LASTEXITCODE) { throw 'App build failed.' }
$resources = @("/resource:$app,app.exe", "/resource:ffmpeg.json,ffmpeg.json")
foreach ($item in Get-ChildItem -File chrome) {
    $resources += "/resource:$($item.FullName),$($item.Name)"
}
& $compiler @options "/out:$setup" @resources /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll src\Product.cs src\Setup.cs src\ChromeSetup.cs
if ($LASTEXITCODE) { throw 'Installer build failed.' }
} finally { Pop-Location }
