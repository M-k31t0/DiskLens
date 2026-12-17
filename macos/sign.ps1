# Sign a verified GitHub Actions disk image with the existing release key.
# This signature is checked by DiskLens. Apple Developer ID is separate.
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
$name = 'DiskLens-macOS-universal.dmg'
$dmg = (Resolve-Path -LiteralPath (Join-Path $Directory $name)).Path
$hash = (Get-FileHash -LiteralPath $dmg -Algorithm SHA256).Hash.ToLowerInvariant()
if ((Get-Content -LiteralPath "$dmg.sha256" -Raw).Trim() -cne "$hash  $name") { throw 'Disk image checksum mismatch' }
$stream = [IO.File]::OpenRead($dmg)
try {
    if ($stream.Length -lt 512 -or $stream.Length -gt 64MB) { throw 'Unexpected image size' }
    $stream.Position = $stream.Length - 512
    $magic = [byte[]]::new(4)
    if ($stream.Read($magic,0,4) -ne 4 -or [Text.Encoding]::ASCII.GetString($magic) -cne 'koly') { throw 'Missing UDIF trailer' }
} finally { $stream.Dispose() }
$info = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Info.plist') -Raw -Encoding utf8
if ($info -cnotmatch '<key>CFBundleShortVersionString</key>\s*<string>(\d+\.\d+\.\d+)</string>') { throw 'Missing Mac version' }
$version = $Matches[1]
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../src/UpdatePackage.cs') -Raw -Encoding utf8
$key = [Security.Cryptography.CngKey]::Open('DiskLens.GitHubRelease.v1')
$rsa = [Security.Cryptography.RSACng]::new($key)
try {
    $public = [Convert]::ToBase64String($rsa.ExportParameters($false).Modulus)
    if (!$source.Contains('PublicModulus="' + $public + '"')) { throw 'Unexpected update key' }
    $data = [Text.Encoding]::ASCII.GetBytes("$name`nv$version`n$hash`n")
    $algorithm = [Security.Cryptography.HashAlgorithmName]::SHA256
    $padding = [Security.Cryptography.RSASignaturePadding]::Pkcs1
    $sig = $rsa.SignData($data,$algorithm,$padding)
    if ($sig.Length -ne 384 -or !$rsa.VerifyData($data,$sig,$algorithm,$padding)) { throw 'Signature verification failed' }
    [IO.File]::WriteAllBytes("$dmg.sig",$sig)
    Write-Output "v$version $hash  $name"
} finally {
    $rsa.Dispose()
    $key.Dispose()
}
