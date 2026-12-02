param(
    [string]$MakeNsis = 'makensis.exe',
    [ValidateSet('All','Programs','Uninstaller','Installer')][string]$Stage = 'All',
    [switch]$Release,
    [string]$SignerThumbprint,
    [string]$TimestampUrl = 'http://timestamp.digicert.com',
    [string]$SignTool = 'signtool.exe'
)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
if ($Release -and $SignerThumbprint -notmatch '^[0-9A-Fa-f]{40}$') {
    throw 'İmzalı dağıtım için yayıncı sertifikasının parmak izini belirtin.'
}
function Sign-Product([string]$File) {
    if (!$Release) { return }
    & $SignTool sign /sha1 $SignerThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $File
    if ($LASTEXITCODE) { throw "İmza oluşturulamadı: $File" }
    & $SignTool verify /pa /all /tw $File
    $signature = Get-AuthenticodeSignature -LiteralPath $File
    if ($LASTEXITCODE -or $signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate -or
        $signature.SignerCertificate.Thumbprint -ne $SignerThumbprint) { throw "Yayıncı imzası doğrulanamadı: $File" }
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dist = New-Item -ItemType Directory -Force -Path 'dist'
$app = Join-Path $dist.FullName 'CANCKA-Downloader.exe'
$setup = Join-Path $dist.FullName 'CANCKA-Downloader-Kur.exe'
$helper = Join-Path $dist.FullName 'CANCKAMedia-Maintenance.exe'
$remover = Join-Path $dist.FullName 'CANCKAMedia-Kaldir.exe'
$options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', '/win32icon:app.ico',
    '/win32manifest:app.manifest', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Web.Extensions.dll')
if ($Stage -in 'All','Programs') {
$wpf = Join-Path (Split-Path $compiler) 'WPF'
$uia = @("/r:$wpf\UIAutomationClient.dll", "/r:$wpf\UIAutomationTypes.dll", "/r:$wpf\WindowsBase.dll")
& $compiler @options @uia /resource:logo.png,logo.png "/out:$app" /r:System.Web.dll src\BrandWindow.cs src\InstallFiles.cs src\Language.cs src\Product.cs src\App.cs src\Audio.cs src\MainWindow.cs src\MainView.cs src\BrandMenu.cs src\Preferences.cs src\Updates.cs src\BrowserOverlay.cs src\DownloadNotice.cs
if ($LASTEXITCODE) { throw 'App build failed.' }
Sign-Product $app
& $compiler @options /resource:logo.png,logo.png /resource:ffmpeg.json,ffmpeg.json "/out:$helper" /r:Microsoft.CSharp.dll src\BrandWindow.cs src\InstallFiles.cs src\Language.cs src\Product.cs src\Removal.cs
if ($LASTEXITCODE) { throw 'Maintenance build failed.' }
Sign-Product $helper
}
if ($Stage -in 'All','Uninstaller') {
$version = [Reflection.AssemblyName]::GetAssemblyName($app).Version.ToString()
& $MakeNsis /V2 /INPUTCHARSET UTF8 "/DVERSION=$version" remove.nsi
if ($LASTEXITCODE) { throw 'Uninstaller build failed.' }
$generator = Join-Path $dist.FullName 'make-remover.exe'
$created = Start-Process -FilePath $generator -WindowStyle Hidden -Wait -PassThru
if ($created.ExitCode) { throw 'Uninstaller generation failed.' }
Sign-Product $remover
}
if ($Stage -in 'All','Installer') {
$resources = @("/resource:$app,app.exe", "/resource:ffmpeg.json,ffmpeg.json", "/resource:engine.json,engine.json", "/resource:$remover,remove.exe", "/resource:LICENSE,license.txt")
& $compiler @options /resource:logo.png,logo.png "/out:$setup" @resources /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll src\BrandWindow.cs src\InstallFiles.cs src\Language.cs src\Product.cs src\Setup.cs
if ($LASTEXITCODE) { throw 'Installer build failed.' }
Sign-Product $setup
}
} finally { Pop-Location }
