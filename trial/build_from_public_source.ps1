param([Parameter(Mandatory=$true)][string]$UpstreamZip)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$archive=(Resolve-Path -LiteralPath $UpstreamZip).Path
$expected='be7f41f0882dba35afe46d508d20d6d73bc188dc5884d7a5287cf956287a360c'
if((Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash -ne $expected){
    throw 'The upstream archive did not match the X3.3.0-HOTFIX-1 release SHA-256.'
}
$toolsFolder=Join-Path $root 'tools'
$zipAt=Join-Path $toolsFolder 'Public.Release.X3.3.0-HOTFIX-1.zip'
if(!(Test-Path -LiteralPath $zipAt)){
    try { New-Item -ItemType HardLink -Path $zipAt -Target $archive -ErrorAction Stop | Out-Null }
    catch { Copy-Item -LiteralPath $archive -Destination $zipAt }
}elseif((Get-FileHash -Algorithm SHA256 -LiteralPath $zipAt).Hash -ne $expected){
    throw 'The source tree contains a different upstream archive.'
}
$managed=[IO.Directory]::CreateDirectory((Join-Path $root 'MateEngine/MateEngineX_Data/Managed')).FullName
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead($archive)
try{
    foreach($entry in $zip.Entries){
        if($entry.FullName -match '(?:^|/)MateEngineX_Data/Managed/([A-Za-z0-9_.-]+\.dll)$'){
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $managed $Matches[1]),$true)
        }
    }
}finally{$zip.Dispose()}
& python (Join-Path $PSScriptRoot 'build_player.py')
if($LASTEXITCODE){throw 'Player or launcher compilation failed.'}
$out=Join-Path $PSScriptRoot 'build/runtime'
$csc=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $csc /nologo /optimize+ /target:winexe /codepage:65001 /reference:System.IO.Compression.FileSystem.dll /reference:System.IO.Compression.dll /reference:System.Windows.Forms.dll "/out:$(Join-Path $out '导入曲包.exe')" (Join-Path $PSScriptRoot 'src/MusicImport.cs')
if($LASTEXITCODE){throw 'Song-pack importer compilation failed.'}
Write-Host "Built runtime files in $out"
