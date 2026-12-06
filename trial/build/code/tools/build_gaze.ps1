param([string]$ReferenceProject=$PSScriptRoot+'/..')
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$build = Join-Path $PSScriptRoot 'build'
$managed = Join-Path $ReferenceProject 'MateEngine/MateEngineX_Data/Managed'
$qa = Join-Path $project 'qa'
$frameworkCompiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$sdkRoot = Join-Path $env:ProgramFiles 'dotnet/sdk'
$compiler = Get-ChildItem -Path $sdkRoot -Filter csc.dll -Recurse |
    Where-Object { $_.Directory.Name -eq 'bincore' } | Sort-Object FullName -Descending | Select-Object -First 1
if (!$compiler) { throw 'Install the .NET SDK to build the portable gaze controller.' }
$original = Join-Path $build 'Assembly-CSharp.original.dll'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$release = [IO.Compression.ZipFile]::OpenRead((Join-Path $ReferenceProject 'tools/Public.Release.X3.3.0-HOTFIX-1.zip'))
try {
    $entry = $release.Entries | Where-Object { $_.FullName -match 'MateEngineX_Data/Managed/Assembly-CSharp\.dll$' } | Select-Object -First 1
    if (!$entry) { throw 'The official assembly was not found in the release.' }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $original, $true)
    $chat = $release.Entries | Where-Object { $_.FullName -match 'Managed/undream\.llmunity\.Runtime\.dll$' } | Select-Object -First 1
    [IO.Compression.ZipFileExtensions]::ExtractToFile($chat, (Join-Path $build 'chat.original.dll'), $true)
} finally { $release.Dispose() }

$library = Join-Path $build 'YYBDesktop.dll'
$refs = 'mscorlib','System','System.Core','Newtonsoft.Json','UnityEngine.CoreModule','UnityEngine.AnimationModule','UnityEngine.InputLegacyModule','Kirurobo.UniWindowController','UnityEngine.AudioModule','UnityEngine.UI','UnityEngine.UIModule','Unity.TextMeshPro','UnityEngine.TextRenderingModule','UnityEngine.ImageConversionModule','UnityEngine.UnityWebRequestModule','UnityEngine.UnityWebRequestAudioModule','undream.llmunity.Runtime','VRM10','UniGLTF','UniHumanoid','VrmLib'
$refArgs = @($refs | ForEach-Object { '/reference:' + (Join-Path $managed ($_ + '.dll')) })
$refArgs += '/reference:' + (Join-Path $managed 'UnityEngine.IMGUIModule.dll')
$interactionSources = @('PetRest.cs','PetLimbControl.cs','LegSkirtCloth.cs','GarmentContact.cs','ChestCover.cs','PetDancePad.cs','DancePadMenu.cs','WotaTechnique.cs','WotaFootwork.cs','LimbBodyContact.cs','AvatarBodyHull.cs','PetWindowDrag.cs','PetOutfitTouch.cs','PetDragSurface.cs','SkirtClick.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ })
$interactionSources += @('RestProbe.cs','LimbProbe.cs','LegClothProbe.cs','ChestCoverProbe.cs','WindowDragProbe.cs','OutfitProbe.cs','DancePadProbe.cs','WotaStageProbe.cs','TorsoMeshProbe.cs' | ForEach-Object { Join-Path $qa $_ })
$interactionSources += Join-Path $qa 'ChatVoiceProbe.cs'
$interactionSources += Join-Path $qa 'PersonaProbe.cs'
$interactionSources += Join-Path $qa 'MusicPropProbe.cs'
$interactionSources += Join-Path $PSScriptRoot 'PetItemDisplay.cs'
$interactionSources += Join-Path $qa 'GuitarProbe.cs'
$interactionSources += Join-Path $qa 'DanceClothProbe.cs'
$interactionSources += Join-Path $qa 'DragClothProbe.cs'
$interactionSources += Join-Path $PSScriptRoot 'DanceSkirtEnvelope.cs'
$interactionSources += Join-Path $PSScriptRoot 'DragSkirtFabric.cs'
$interactionSources += Join-Path $qa 'WotaArmProbe.cs'
$interactionSources += Join-Path $qa 'PianoProbe.cs'
$interactionSources += Join-Path $PSScriptRoot 'TrialMedia.cs'
$interactionSources += Join-Path $PSScriptRoot 'TrialChat.cs'
$interactionSources += Join-Path $qa 'TrialPlayerProbe.cs'
$interactionSources += Join-Path $PSScriptRoot 'PetPiano.cs'
$interactionSources += Join-Path $PSScriptRoot 'PetGuitar.cs'
$interactionSources += Join-Path $PSScriptRoot 'PianoMenu.cs'
$interactionSources += Join-Path $PSScriptRoot 'PetWotagei.cs'
$interactionSources += Join-Path $PSScriptRoot 'WotaArmPose.cs'
$interactionSources += Join-Path $PSScriptRoot 'PetChatProfile.cs'
$interactionSources += Join-Path $PSScriptRoot 'PetSpeech.cs'
$interactionSources += Join-Path $PSScriptRoot 'RomeoPerformance.cs'
& dotnet $compiler.FullName /nologo /noconfig /nostdlib+ /langversion:latest /optimize+ /target:library "/out:$library" "/reference:$original" @refArgs @interactionSources (Join-Path $PSScriptRoot 'WalkPolicy.cs') (Join-Path $PSScriptRoot 'PetGiftCursor.cs') (Join-Path $PSScriptRoot 'CloseupTouchDriver.cs') (Join-Path $qa 'WalkProbe.cs') (Join-Path $qa 'CursorProbe.cs') (Join-Path $qa 'CloseupProbe.cs') (Join-Path $PSScriptRoot 'GazeRange.cs') (Join-Path $PSScriptRoot 'NearbyGaze.cs') (Join-Path $qa 'GazeProbe.cs') (Join-Path $qa 'MenuProbe.cs') (Join-Path $qa 'StageSweep.cs') (Join-Path $qa 'ActionProbe.cs') (Join-Path $PSScriptRoot 'PetAudio.cs') (Join-Path $PSScriptRoot 'DeskDance.cs') (Join-Path $PSScriptRoot 'DanceViewport.cs') (Join-Path $PSScriptRoot 'PetActions.cs') (Join-Path $PSScriptRoot 'PetActionMenu.cs') (Join-Path $PSScriptRoot 'PetGift.cs') (Join-Path $PSScriptRoot 'PetChatLayout.cs') (Join-Path $PSScriptRoot 'SakuraFan.cs') (Join-Path $PSScriptRoot 'NativeSongs.cs') (Join-Path $PSScriptRoot 'BodyTouch.cs') (Join-Path $PSScriptRoot 'TapGesture.cs') (Join-Path $qa 'TouchProbe.cs')
if ($LASTEXITCODE) { exit $LASTEXITCODE }

$test = Join-Path $build 'GazeRangeTests.exe'
& $frameworkCompiler /nologo "/out:$test" (Join-Path $PSScriptRoot 'GazeRange.cs') (Join-Path $qa 'GazeRangeTests.cs')
if ($LASTEXITCODE) { exit $LASTEXITCODE }
& $test
if ($LASTEXITCODE) { exit $LASTEXITCODE }

$tapTest = Join-Path $build 'TapGestureTests.exe'
& $frameworkCompiler /nologo "/out:$tapTest" (Join-Path $PSScriptRoot 'TapGesture.cs') (Join-Path $qa 'TapGestureTests.cs')
if ($LASTEXITCODE) { exit $LASTEXITCODE }
& $tapTest
if ($LASTEXITCODE) { exit $LASTEXITCODE }

$linker = Join-Path $build 'LinkGaze.exe'
& $frameworkCompiler /nologo "/out:$linker" "/reference:$(Join-Path $build 'Mono.Cecil.dll')" (Join-Path $PSScriptRoot 'LinkGaze.cs') (Join-Path $PSScriptRoot 'WalkLink.cs') (Join-Path $PSScriptRoot 'LimbLink.cs') (Join-Path $PSScriptRoot 'OutfitLink.cs')
if ($LASTEXITCODE) { exit $LASTEXITCODE }
& $linker $managed $original $library (Join-Path $build 'Assembly-CSharp.dll')
if ($LASTEXITCODE) { exit $LASTEXITCODE }
& $linker (Join-Path $build 'chat.original.dll') (Join-Path $build 'undream.llmunity.Runtime.dll') $library
exit $LASTEXITCODE
