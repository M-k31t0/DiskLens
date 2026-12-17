param([switch]$FromApp,[switch]$SignUpdate,[switch]$FromStage)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
if ($FromApp -and $FromStage) { throw 'Select only one payload source' }

# Build locally by default. When adding an MSI to an existing release, keep
# the exact published executables and DLLs from the app directory.
if ($FromApp) {
    $payload = (Resolve-Path -LiteralPath 'app').Path
} else {
    if (!$FromStage) { & ./build.ps1 -Stage }
    $payload = (Resolve-Path -LiteralPath 'build/stage').Path
}
$icon = (Resolve-Path -LiteralPath 'build/DiskLens.ico').Path
$binary = Get-Item -LiteralPath (Join-Path $payload 'DiskLens.exe')
$version = ([version]$binary.VersionInfo.FileVersion).ToString(3)
$work = Join-Path $PSScriptRoot 'build/installer'
New-Item -ItemType Directory -Path $work -Force | Out-Null
$archive = Join-Path $PSScriptRoot 'build/wix314-binaries.zip'
if (!(Test-Path -LiteralPath $archive)) {
    Invoke-WebRequest 'https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip' -OutFile $archive
}
if ((Get-FileHash -LiteralPath $archive).Hash -ne '6AC824E1642D6F7277D0ED7EA09411A508F6116BA6FAE0AA5F2C7DAA2FF43D31') {
    throw 'WiX Toolset archive checksum mismatch'
}
$tools = Join-Path $PSScriptRoot 'build/wix314'
if (!(Test-Path -LiteralPath (Join-Path $tools 'light.exe'))) {
    Expand-Archive -LiteralPath $archive -DestinationPath $tools
}
$obj = Join-Path $work 'DiskLens.wixobj'
$msi = Join-Path $PSScriptRoot 'DiskLens-Setup-x64.msi'
& "$tools/candle.exe" -nologo -arch x64 "-dPayload=$payload" "-dIcon=$icon" "-dVersion=$version" -out $obj 'installer/DiskLens.wxs'
if ($LASTEXITCODE) { throw 'Installer compilation failed' }
# Per-user only (ICE91). A rebuild of the same three-part version replaces the
# old product instead of adding a second installation (ICE61).
& "$tools/light.exe" -nologo -sice:ICE91 -sice:ICE61 -ext "$tools/WixUIExtension.dll" -cultures:ja-jp -pdbout "$work/DiskLens.wixpdb" -out $msi $obj
if ($LASTEXITCODE) { throw 'Installer linking failed' }
$hash = (Get-FileHash -LiteralPath $msi -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$msi.sha256" -Value "$hash  DiskLens-Setup-x64.msi" -Encoding ascii
Get-Item -LiteralPath $msi,"$msi.sha256" | Select-Object Name,Length
if ($SignUpdate) {
    # Sign the exact asset name, tag and digest checked by DiskLens.
    $key = [Security.Cryptography.CngKey]::Open('DiskLens.GitHubRelease.v1')
    $rsa = [Security.Cryptography.RSACng]::new($key)
    try {
        $public = [Convert]::ToBase64String($rsa.ExportParameters($false).Modulus)
        $source = Get-Content -LiteralPath 'src/UpdatePackage.cs' -Raw -Encoding utf8
        if (!$source.Contains('PublicModulus="' + $public + '"')) { throw 'Unexpected update key' }
        $data = [Text.Encoding]::ASCII.GetBytes("DiskLens-Setup-x64.msi`nv$version`n$hash`n")
        $sig = $rsa.SignData($data,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
        [IO.File]::WriteAllBytes("$msi.sig",$sig)
        Get-Item -LiteralPath "$msi.sig" | Select-Object Name,Length
    } finally {
        $rsa.Dispose()
        $key.Dispose()
    }
}
