param([switch]$Stage)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
& ./build.ps1 -Stage:$Stage
$dest=if($Stage){'build/stage'}else{'app'}
Copy-Item -LiteralPath USAGE.md -Destination (Join-Path $dest 'README.md') -Force
$runtime = @('DiskLens.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','LICENSE.txt','NOTICE.txt','README.md') | ForEach-Object { Join-Path $dest $_ }
Compress-Archive -LiteralPath $runtime -DestinationPath 'DiskLens-Windows-x64.zip' -CompressionLevel Optimal -Force
$src = @('src','tests','docs','installer','macos','.github','build.ps1','package.ps1','installer.ps1','README.md','USAGE.md','DEVELOPMENT.md','.gitignore','.gitattributes')
Compress-Archive -LiteralPath $src -DestinationPath 'DiskLens-source.zip' -CompressionLevel Optimal -Force
Get-Item 'DiskLens-Windows-x64.zip','DiskLens-source.zip' | Select-Object Name,Length
