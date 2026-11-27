$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dist = New-Item -ItemType Directory -Force -Path 'dist'
$app = Join-Path $dist.FullName 'CANCKA-Downloader.exe'
$setup = Join-Path $dist.FullName 'CANCKA-Downloader-Kur.exe'
$options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', '/win32icon:app.ico',
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Web.Extensions.dll')
$wpf = Join-Path (Split-Path $compiler) 'WPF'
$uia = @("/r:$wpf\UIAutomationClient.dll", "/r:$wpf\UIAutomationTypes.dll", "/r:$wpf\WindowsBase.dll")
& $compiler @options @uia /resource:logo.png,logo.png "/out:$app" /r:System.Web.dll src\BrandWindow.cs src\Language.cs src\Product.cs src\App.cs src\Audio.cs src\MainWindow.cs src\MainView.cs src\BrandMenu.cs src\Preferences.cs src\Updates.cs src\BrowserOverlay.cs src\DownloadNotice.cs
if ($LASTEXITCODE) { throw 'App build failed.' }
$resources = @("/resource:$app,app.exe", "/resource:ffmpeg.json,ffmpeg.json")
& $compiler @options /resource:logo.png,logo.png "/out:$setup" @resources /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll src\BrandWindow.cs src\Language.cs src\Product.cs src\Setup.cs
if ($LASTEXITCODE) { throw 'Installer build failed.' }
} finally { Pop-Location }
