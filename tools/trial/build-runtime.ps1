param([string]$OutputDirectory,[string]$InputManagedDirectory,[string]$AvatarLibrary)
$ErrorActionPreference='Stop'
$tools=$PSScriptRoot | Split-Path -Parent
$root=$tools | Split-Path -Parent
$managed=Join-Path $root 'MateEngine/MateEngineX_Data/Managed'
if(!$InputManagedDirectory){$InputManagedDirectory=$managed}
if(!$OutputDirectory){$OutputDirectory=Join-Path $PSScriptRoot 'build'}
$out=[IO.Directory]::CreateDirectory($OutputDirectory).FullName
$work=[IO.Directory]::CreateDirectory((Join-Path $out 'compiler')).FullName
$csc=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$fw=Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8'
$flags=@('/nologo','/noconfig','/optimize+','/codepage:65001','/nostdlib+')
$refs=@('mscorlib','System','System.Core','System.Web.Extensions','System.Windows.Forms'|ForEach-Object {'/reference:'+(Join-Path $fw ($_+'.dll'))})
$image=[IO.File]::ReadAllBytes((Join-Path $root 'MateEngine/MateEngineX_Data/StreamingAssets/YYBMenu/game-miku.png'))
$iconPath=Join-Path $work 'Miku.ico'
$icon=[IO.BinaryWriter]::new([IO.File]::Create($iconPath))
try{
    $icon.Write([UInt16]0);$icon.Write([UInt16]1);$icon.Write([UInt16]1)
    $icon.Write([byte]128);$icon.Write([byte]128);$icon.Write([UInt16]0);$icon.Write([UInt16]1);$icon.Write([UInt16]32)
    $icon.Write([UInt32]$image.Length);$icon.Write([UInt32]22);$icon.Write($image)
}finally{$icon.Dispose()}
& $csc @flags @refs /target:winexe "/win32icon:$iconPath" "/out:$(Join-Path $out '启动初音桌宠.exe')" (Join-Path $PSScriptRoot 'Launcher.cs')
if($LASTEXITCODE){throw 'Launcher compilation failed.'}
& $csc @flags @refs /target:winexe "/win32icon:$iconPath" "/out:$(Join-Path $out '启动个人五首版.exe')" (Join-Path $PSScriptRoot 'PersonalLauncher.cs')
if($LASTEXITCODE){throw 'Personal launcher compilation failed.'}
$sdk=Get-ChildItem -Path (Join-Path $env:ProgramFiles 'dotnet/sdk') -Filter csc.dll -Recurse | Where-Object {$_.Directory.Name -eq 'bincore'} | Sort-Object FullName -Descending | Select-Object -First 1
$unity=@('mscorlib','System','UnityEngine.CoreModule'|ForEach-Object {'/reference:'+(Join-Path $managed ($_+'.dll'))})
$helper=Join-Path $out 'MikuTrialPaths.dll'
& dotnet $sdk.FullName @flags @unity /target:library "/out:$helper" (Join-Path $PSScriptRoot 'MikuTrialPaths.cs')
if($LASTEXITCODE){throw 'Trial runtime compilation failed.'}
$cecil=Join-Path $work 'Mono.Cecil.dll'
Copy-Item -LiteralPath (Join-Path $tools 'build/Mono.Cecil.dll') -Destination $cecil -Force
$linker=Join-Path $work 'LinkTrial.exe'
& $csc /nologo /optimize+ /codepage:65001 "/reference:$cecil" "/out:$linker" (Join-Path $PSScriptRoot 'LinkTrial.cs')
if($LASTEXITCODE){throw 'Profile linker compilation failed.'}
foreach($file in 'Assembly-CSharp.dll','YYBDesktop.dll','undream.llmunity.Runtime.dll'){
    $inputDll=Join-Path $InputManagedDirectory $file
    if($file -eq 'YYBDesktop.dll' -and $AvatarLibrary){$inputDll=$AvatarLibrary}
    $ui=if($AvatarLibrary){$AvatarLibrary}else{Join-Path $InputManagedDirectory 'YYBDesktop.dll'}
    & $linker $helper $inputDll (Join-Path $out $file) $ui
    if($LASTEXITCODE){throw "Could not isolate $file"}
}
