"""Generate the standalone player build from the same C# sources as the installed pet."""
from pathlib import Path
import re
import shutil
import subprocess

TRIAL = Path(__file__).resolve().parent
ROOT = TRIAL.parent
TOOLS = ROOT / "tools"
BUILD = TRIAL / "build" / "code"
SRC = BUILD / "tools"
QA = BUILD / "qa"

def replace(text, old, new):
    if old not in text:
        raise ValueError(f"Source changed, missing {old}")
    return text.replace(old, new)

def build():
    for folder in (SRC, QA, SRC / "build"):
        folder.mkdir(parents=True, exist_ok=True)
    script = (TOOLS / "build_gaze.ps1").read_text(encoding="utf-8-sig")
    script = replace(script, "$managed = Join-Path $project", "$managed = Join-Path $ReferenceProject")
    script = "param([string]$ReferenceProject=$PSScriptRoot+'/..')\n" + script
    script = replace(script, "(Join-Path $PSScriptRoot 'Public.Release.X3.3.0-HOTFIX-1.zip')", "(Join-Path $ReferenceProject 'tools/Public.Release.X3.3.0-HOTFIX-1.zip')")
    script = replace(script, "$interactionSources += Join-Path $PSScriptRoot 'PetPiano.cs'", "$interactionSources += Join-Path $PSScriptRoot 'TrialMedia.cs'\n$interactionSources += Join-Path $PSScriptRoot 'TrialChat.cs'\n$interactionSources += Join-Path $qa 'TrialPlayerProbe.cs'\n$interactionSources += Join-Path $PSScriptRoot 'PetPiano.cs'")
    sources = set(re.findall(r"'([\w.-]+\.cs)'", script))
    for name in sources:
        if name == "TrialChat.cs":
            shutil.copyfile(TRIAL / name, SRC / name)
            continue
        if name == "TrialMedia.cs":
            shutil.copyfile(TRIAL / "src" / name, SRC / name)
            continue
        if name == "TrialPlayerProbe.cs":
            shutil.copyfile(TRIAL / name, QA / name)
            continue
        if name == "GazeProbe.cs":
            code = (ROOT / "qa" / name).read_text(encoding="utf-8-sig")
            flag = 'if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-leg-drag-test")>=0)'
            code = replace(code, flag, 'if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-trial-player-test")>=0)\n            vrm.StartCoroutine(TrialPlayerProbe.Run());\n        else '+flag)
            (QA / name).write_text(code, encoding="utf-8-sig")
            continue
        original = TOOLS / name
        if not original.exists():
            shutil.copyfile(ROOT / "qa" / name, QA / name)
            continue
        code = original.read_text(encoding="utf-8-sig")
        if name in ("NearbyGaze.cs", "SkirtClick.cs"):
            previous = ('vrm.Vrm.Meta.Name != "YYB Miku | Desktop Pet"' if name == "NearbyGaze.cs"
                        else 'vrm.Vrm.Meta.Name!="YYB Miku | Desktop Pet"')
            code = replace(code, previous, '!TrialMedia.MatchesAvatar(vrm.Vrm.Meta.Name)')
        elif name == "PetChatLayout.cs":
            code = replace(code, 'hint.text="输入消息…"', 'hint.text=TrialChat.Hint')
        elif name == "DeskDance.cs":
            code = replace(code, '{"mikumiku","mothergoose","senbonzakura","spider","coinlocker","romeo"}', 'TrialMedia.Tracks')
            code = replace(code, 'Application.streamingAssetsPath,"YYBDances"', 'TrialMedia.Folder("YYBDances")')
            code = replace(code, 'key=="coinlocker"', 'false')
            code = replace(code, 'Path.Combine(project,"profile","music","playback.state")','Path.Combine(Application.persistentDataPath,"playback.state")')
        elif name == "NativeSongs.cs":
            code = replace(code, 'Path.GetFullPath(Path.Combine(Application.dataPath,"../../profile/music"))', 'TrialMedia.Music')
            code = replace(code, 'button.id=="dances" && clips.Count>0', 'button.id=="dances"')
            code = replace(code, 'player=host;', 'player=host;TrialMedia.ShowLibraryHint(host,entries.Count);')
        elif name in ("PetAudio.cs", "RomeoPerformance.cs"):
            folder = "YYBAudio" if name == "PetAudio.cs" else "YYBDances"
            code = replace(code, f'Path.Combine(Application.streamingAssetsPath,"{folder}")', f'TrialMedia.Folder("{folder}")')
        elif name == "PetPiano.cs":
            code = replace(code, 'Path.Combine(dir,"patchwork.json")','Path.Combine(TrialMedia.Folder("YYBPiano"),"patchwork.json")')
            code = replace(code, 'Path.Combine(dir,name+', 'Path.Combine(piano || box ? dir : TrialMedia.Folder("YYBPiano"),name+')
        elif name == "PianoMenu.cs":
            code = replace(code, '"拼凑的断音"', 'TrialMedia.PianoTitle')
        elif name == "PetDancePad.cs":
            code = replace(code, '{"把你给 Miku Miku 掉♪","千本樱"}','TrialMedia.PadNames')
            code = replace(code, '{"mikumiku","senbonzakura"}','TrialMedia.PadTracks')
        (SRC / name).write_text(code, encoding="utf-8-sig")
    (SRC / "build_gaze.ps1").write_text(script, encoding="utf-8-sig")
    shutil.copyfile(TOOLS / "build/Mono.Cecil.dll", SRC / "build/Mono.Cecil.dll")
    subprocess.run(["pwsh", "-NoProfile", "-File", str(SRC / "build_gaze.ps1"), "-ReferenceProject", str(ROOT)], check=True)
    subprocess.run(["pwsh", "-NoProfile", "-File", str(TOOLS / "trial/build-runtime.ps1"),
                    "-InputManagedDirectory", str(SRC / "build"), "-OutputDirectory", str(TRIAL / "build/runtime")], check=True)

if __name__ == "__main__":
    build()
