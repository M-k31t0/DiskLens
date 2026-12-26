param([switch]$Tests,[switch]$Stage)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
foreach($dir in 'build','app'){if(-not (Test-Path $dir)){New-Item -ItemType Directory -Path $dir | Out-Null}}
$version='1.0.4402.50'
if(-not (Test-Path 'build/wv.zip')){
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile 'build/wv.zip'
}
if((Get-FileHash 'build/wv.zip').Hash -ne 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'){throw 'WebView2 SDK checksum mismatch'}
if(-not (Test-Path 'build/wv/lib/net462/Microsoft.Web.WebView2.Core.dll')){Expand-Archive 'build/wv.zip' 'build/wv'}
$files=@('build/wv/lib/net462/Microsoft.Web.WebView2.Core.dll','build/wv/lib/net462/Microsoft.Web.WebView2.WinForms.dll','build/wv/runtimes/win-x64/native/WebView2Loader.dll','build/wv/LICENSE.txt','build/wv/NOTICE.txt')
if($Tests){$dest='build';$main='DiskLens.Checks';$kind='exe';$output='build/Checks.exe'}
elseif($Stage){
    $dest='build/stage';$main='DiskLens.Program';$kind='winexe';$output='build/stage/DiskLens.exe'
    if(-not (Test-Path $dest)){New-Item -ItemType Directory -Path $dest | Out-Null}
}
else{$dest='app';$main='DiskLens.Program';$kind='winexe';$output='app/DiskLens.exe'}
foreach($f in $files){Copy-Item -LiteralPath $f -Destination $dest -Force}
Add-Type -AssemblyName System.Drawing
$stream=[IO.File]::Create((Join-Path $PSScriptRoot 'build/DiskLens.ico'))
$writer=[IO.BinaryWriter]::new($stream)
try{
    $sizes=@(16,24,32,48,64,128,256)
    $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    $frames=[Collections.Generic.List[byte[]]]::new()
    foreach($sz in $sizes){
        $bmp=[Drawing.Bitmap]::new($sz,$sz)
        $g=[Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode='AntiAlias'
        $g.ScaleTransform($sz/128.0,$sz/128.0)
        $g.FillEllipse([Drawing.Brushes]::White,2,2,124,124)
        $start=-88
        foreach($seg in @(@('#2886F7',132),@('#6258DB',108),@('#AC84E0',56),@('#3AC5B6',64))){
            $pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($seg[0]),[single]31)
            $g.DrawArc($pen,22,22,84,84,$start,$seg[1]-4);$pen.Dispose();$start+=$seg[1]
        }
        $g.Dispose()
        $data=[IO.MemoryStream]::new();$bmp.Save($data,[Drawing.Imaging.ImageFormat]::Png);$bmp.Dispose()
        $frame=$data.ToArray();$frames.Add($frame);$data.Dispose()
        $writer.Write([byte]($sz%256));$writer.Write([byte]($sz%256));$writer.Write([uint16]0)
        $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([int]$frame.Length);$writer.Write([int]$offset)
        $offset+=$frame.Length
    }
    foreach($frame in $frames){$writer.Write([byte[]]$frame)}
}finally{$writer.Dispose();$stream.Dispose()}
$flags=@('/nologo','/optimize+','/codepage:65001','/platform:x64',"/target:$kind","/out:$output","/main:$main",'/win32icon:build/DiskLens.ico','/win32manifest:src/app.manifest',
    '/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.Net.Http.dll',
    "/r:$dest/Microsoft.Web.WebView2.Core.dll","/r:$dest/Microsoft.Web.WebView2.WinForms.dll",
    '/resource:src/index.html,index.html','/resource:src/styles.css,styles.css','/resource:src/caption-catalog.js,caption-catalog.js',
    '/resource:src/folder-captions.js,folder-captions.js','/resource:src/app.js,app.js')
$source=@(Get-ChildItem -LiteralPath src -Filter '*.cs' | ForEach-Object {$_.FullName})
if($Tests){
    $flags+='/define:DISKLENS_TESTS'
    $source+=@((Join-Path $PSScriptRoot 'tests/Checks.cs'),(Join-Path $PSScriptRoot 'tests/Updates.cs'))
}
& $compiler @flags @source
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
Write-Output $output
if($Tests){
    $restart=$flags -replace '^/out:.*$','/out:build/Restart.exe' -replace '^/main:.*$','/main:DiskLens.Restart'
    & $compiler @restart @source (Join-Path $PSScriptRoot 'tests/Restart.cs')
    if($LASTEXITCODE -ne 0){throw 'Restart test compilation failed'}
    Write-Output 'build/Restart.exe'
}
