#requires -Version 5.1
[CmdletBinding(DefaultParameterSetName='Local')]
param(
    [Parameter(Mandatory,ParameterSetName='Local')][ValidatePattern('^[0-9a-fA-F]{40}$')][string]$SignerThumbprint,
    [Parameter(Mandatory,ParameterSetName='Foundation')][string]$PublisherSubject,
    [string]$SignTool = 'signtool.exe',
    [string]$MakeNsis = 'makensis.exe'
)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$repo = 'canciftci/CANCKA-Downloader'
$api = "https://api.github.com/repos/$repo"
$assetName = 'CANCKA-Downloader-Kur.exe'
Push-Location -LiteralPath $PSScriptRoot
try {
    if ($PSCmdlet.ParameterSetName -eq 'Local') {
        $certificate = Get-Item -LiteralPath "Cert:/CurrentUser/My/$SignerThumbprint"
        if (!$certificate.HasPrivateKey -or $certificate.NotAfter -le (Get-Date)) { throw 'A current publisher certificate is required.' }
    }
    $dirty = git status --porcelain
    if ($LASTEXITCODE -or $dirty) { throw 'Commit pending changes before releasing.' }
    $commit = git rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Cannot read the current commit.' }
    $remote = Invoke-RestMethod "$api/commits/main"
    if ($remote.sha -ne $commit) { throw 'The local commit must match the public main branch.' }
    if ($PSCmdlet.ParameterSetName -eq 'Local') {
        & ./build.ps1 -Release -SignerThumbprint $SignerThumbprint -SignTool $SignTool -MakeNsis $MakeNsis
    }
    $file = Get-Item -LiteralPath "dist/$assetName"
    if ($PublisherSubject) {
        $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
        if ($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate -or $signature.SignerCertificate.Subject -cne $PublisherSubject -or $file.VersionInfo.ProductName -cne 'CANCKA-Downloader') { throw 'Installer signature or product mismatch.' }
        $SignerThumbprint = $signature.SignerCertificate.Thumbprint
    }
    $version = [version]$file.VersionInfo.FileVersion
    $tag = 'v' + $version.ToString(3)
    $digest = 'sha256:' + (Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant()
    $latest = Invoke-RestMethod "$api/releases/latest"
    if ($latest.tag_name -eq $tag -and ($latest.assets | Where-Object { $_.name -ceq $assetName -and $_.digest -eq $digest })) {
        Write-Output "Already published: $($latest.html_url)"
        return
    }
    $releaseVersion = [version]$version.ToString(3)
    if ([version]$latest.tag_name.TrimStart('v') -ge $releaseVersion) { throw 'Increase the release version.' }
    $refs = @(Invoke-RestMethod "$api/git/matching-refs/tags/$tag" | ForEach-Object { $_ })
    if ($refs | Where-Object { $_.ref -ceq "refs/tags/$tag" -and $_.object.sha -ne $commit }) { throw 'The release tag already exists at another commit.' }
    $token = $env:GH_TOKEN
    if (!$token) {
        $credential = "protocol=https`nhost=github.com`nusername=canciftci`n`n" | git credential fill | ConvertFrom-StringData
        if ($LASTEXITCODE -or !$credential.password) { throw 'GitHub sign-in is required.' }
        $token = $credential.password
    }
    $headers = @{Authorization = 'Bearer ' + $token; Accept = 'application/vnd.github+json'}
    $page = 1
    do {
        $entries = @(Invoke-RestMethod "$api/releases?per_page=100&page=$page" -Headers $headers | ForEach-Object { $_ })
        $draft = $entries | Where-Object tag_name -CEQ $tag
        $page++
    } until ($draft -or $entries.Count -lt 100)
    $target = @{target_commitish = $commit}
    if (!$draft) {
        $target.tag_name = $tag
        $target.name = "CANCKA Downloader $tag"
        $target.draft = $true
        $target.generate_release_notes = $true
        $draft = Invoke-RestMethod "$api/releases" -Method Post -Headers $headers -ContentType 'application/json' -Body ($target | ConvertTo-Json)
    } elseif (!$draft.draft -or $draft.prerelease) { throw 'Expected a stable release draft.' }
    elseif ($draft.assets.Count -gt 0 -and $draft.target_commitish -ne $commit) { throw 'The draft contains assets from another build.' }
    $release = "$api/releases/$($draft.id)"
    if ($draft.target_commitish -ne $commit) {
        $draft = Invoke-RestMethod $release -Method Patch -Headers $headers -ContentType 'application/json' -Body (@{target_commitish=$commit} | ConvertTo-Json)
    }
    $asset = $draft.assets | Where-Object name -CEQ $assetName
    if (!$asset) {
        $upload = "https://uploads.github.com/repos/$repo/releases/$($draft.id)/assets?name=$assetName"
        $asset = Invoke-RestMethod $upload -Method Post -Headers $headers -ContentType 'application/octet-stream' -InFile $file.FullName
    } elseif ($asset.digest -ne $digest) {
        # Timestamped builds differ on retry. Validate the previously staged installer from this commit.
        $saved = Join-Path ([IO.Path]::GetTempPath()) ("CANCKA-" + [Guid]::NewGuid().ToString('N') + '.exe')
        try {
            $downloadHeaders = $headers.Clone()
            $downloadHeaders.Accept = 'application/octet-stream'
            Invoke-WebRequest "$api/releases/assets/$($asset.id)" -UseBasicParsing -Headers $downloadHeaders -OutFile $saved
            $signature = Get-AuthenticodeSignature -LiteralPath $saved
            $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($saved)
            if ($signature.Status -ne 'Valid' -or !$signature.TimeStamperCertificate -or $signature.SignerCertificate.Thumbprint -ne $SignerThumbprint -or $info.ProductName -cne 'CANCKA-Downloader' -or $info.FileVersion -ne $version.ToString()) { throw 'The staged installer failed publisher or version verification.' }
            $digest = 'sha256:' + (Get-FileHash -LiteralPath $saved).Hash.ToLowerInvariant()
        } finally { if (Test-Path -LiteralPath $saved) { Remove-Item -LiteralPath $saved } }
    }
    if ($asset.digest -ne $digest -or $asset.state -ne 'uploaded') { throw 'The draft asset differs from the signed installer. Inspect the draft before publishing.' }
    $latest = Invoke-RestMethod "$api/releases/latest"
    if ([version]$latest.tag_name.TrimStart('v') -ge $releaseVersion) { throw 'Another stable release has already been published.' }
    $null = Invoke-RestMethod $release -Method Patch -Headers $headers -ContentType 'application/json' -Body '{"draft":false,"make_latest":"true"}'
    $live = Invoke-RestMethod "$api/releases/latest"
    if ($live.tag_name -cne $tag -or !($live.assets | Where-Object { $_.name -ceq $assetName -and $_.digest -eq $digest })) { throw 'Could not verify the public release.' }
    Write-Output $live.html_url
} finally { Pop-Location }
