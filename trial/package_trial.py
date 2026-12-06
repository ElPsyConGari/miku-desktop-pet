"""Build the local, separately shareable public player and the owner's private media supplement."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import zlib
import zipfile

TRIAL = Path(__file__).resolve().parent
ROOT = TRIAL.parent
ENGINE = ROOT / "MateEngine"
ASSETS = Path("MateEngineX_Data/StreamingAssets")
ASSET = ENGINE / ASSETS
MANAGED = Path("MateEngineX_Data/Managed")
OUTPUT = ROOT.parents[1] / "初音桌宠交付"
PLAYER = OUTPUT / "初音未来桌宠试玩版"
PRIVATE = OUTPUT / "个人自用"
PACK = PRIVATE / "初音桌宠·五首个人曲包.mikupack"
ARCHIVE = OUTPUT / "初音未来桌宠试玩版-Windows-x64.zip"
IDS = ("mikumiku", "mothergoose", "senbonzakura", "spider", "romeo")
DEMO = ("trial-breeze", "trial-lights")
UTF = "utf-8-sig"

def sha(path):
    with path.open("rb") as file:
        return hashlib.file_digest(file, "sha256").hexdigest()

def copy(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, target)

def tree(src, dst):
    if not src.is_dir():
        raise FileNotFoundError(src)
    shutil.copytree(src, dst, dirs_exist_ok=True)

def private():
    PRIVATE.mkdir(parents=True, exist_ok=True)
    profile = ROOT / "profile/music"
    catalog = json.loads((profile / "playlist.json").read_text(encoding=UTF))
    tracks = [song for song in catalog if song["id"] in IDS]
    assert tuple(item["id"] for item in tracks) == IDS
    files = {f"music/native/{id}.ogg": profile / "native" / (id+".ogg") for id in IDS}
    files.update({f"YYBDances/{id}.pose": ASSET / "YYBDances" / (id+".pose") for id in IDS})
    for name in ("romeo.performance", "romeo-microphone.mesh"):
        files["YYBDances/"+name] = ASSET / "YYBDances" / name
    for name in ("patchwork.json", "patchwork.wav"):
        files["YYBPiano/"+name] = ASSET / "YYBPiano" / name
    for file in (ASSET / "YYBAudio").rglob("*"):
        if file.is_file() and file.suffix.lower() in (".wav", ".json"):
            files[file.relative_to(ASSET).as_posix()] = file
    credits = TRIAL / "credits/personal"
    if credits.is_dir():
        for file in credits.rglob("*"):
            if file.is_file():
                files["credits/"+file.relative_to(credits).as_posix()] = file
    metadata = {
        "pack.json": dict(format="miku-personal-v1", trackIds=list(IDS)),
        "music/playlist.json": tracks
    }
    tmp = PACK.with_suffix(".tmp")
    with zipfile.ZipFile(tmp, "w") as output:
        for name in sorted(list(files) + list(metadata)):
            info = zipfile.ZipInfo(name)
            info.compress_type = zipfile.ZIP_DEFLATED
            with output.open(info, "w") as dest:
                if name in metadata:
                    dest.write(json.dumps(metadata[name], ensure_ascii=False, indent=2).encode())
                else:
                    with files[name].open("rb") as source:
                        shutil.copyfileobj(source, dest, 1024*1024)
    tmp.replace(PACK)
    (PLAYER / "profile").mkdir(parents=True, exist_ok=True)
    (PLAYER / "profile/曲包校验.txt").write_text(sha(PACK)+"\n", encoding="ascii")
    print("Private pack", len(files), "assets,", PACK.stat().st_size, flush=True)

def base():
    PLAYER.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(ROOT / "tools/Public.Release.X3.3.0-HOTFIX-1.zip") as official:
        official.extractall(PLAYER / "MateEngine")
    copy(ASSET / "llama-3.2-3b-instruct-q4_k_m.gguf", PLAYER/"MateEngine"/ASSETS/"llama-3.2-3b-instruct-q4_k_m.gguf")
    # Unity's shipped index contains the hash and chat template for this GGUF.
    for name in ("YYBFace", "YYBItems", "YYBMenu"):
        tree(ASSET / name, PLAYER/"MateEngine"/ASSETS/name)
    settings = json.loads((ROOT/"profile/settings.json").read_text(encoding=UTF))
    settings.update(selectedModelPath="", startWithWindows=False, enableRandomAvatar=False, alarms=[], timers=[], selectedLocaleCode="zh")
    (PLAYER / "profile").mkdir(exist_ok=True)
    (PLAYER / "profile/settings.json").write_text(json.dumps(settings, ensure_ascii=False, indent=2), encoding="utf-8")
    prompt = (ROOT / "profile/初音人设.txt").read_text(encoding=UTF)
    start = prompt.index("桌宠歌单里有")
    end = prompt.index("。", start) + 1
    (PLAYER / "profile/初音人设.txt").write_text(prompt[:start]+prompt[end:], encoding="utf-8")
    print("Player base ready", flush=True)

def finalize():
    public = TRIAL / "public-assets"
    runtime = TRIAL / "build/runtime"
    model_index = json.loads((ASSET/"LLMManager.json").read_text(encoding=UTF))
    model_index["downloadOnStart"] = False
    (PLAYER/"MateEngine"/ASSETS/"LLMManager.json").write_text(json.dumps(model_index, ensure_ascii=False, indent=2), encoding="utf-8")
    options = PLAYER/"profile/settings.json"
    settings = json.loads(options.read_text(encoding=UTF))
    settings["selectedLocaleCode"] = "zh"
    options.write_text(json.dumps(settings, ensure_ascii=False, indent=2), encoding="utf-8")
    for name in ("MikuTrialPaths.dll","Assembly-CSharp.dll","undream.llmunity.Runtime.dll","YYBDesktop.dll"):
        copy(runtime/name, PLAYER/"MateEngine"/MANAGED/name)
    copy(runtime/"启动初音桌宠.exe", PLAYER/"启动初音桌宠.exe")
    copy(runtime/"启动个人五首版.exe", PRIVATE/"启动个人五首版.exe")
    target = PLAYER/"导入曲包.exe"
    csc = Path(os.environ["WINDIR"])/"Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    subprocess.run([str(csc),"/nologo","/optimize+","/target:winexe","/codepage:65001","/reference:System.IO.Compression.FileSystem.dll","/reference:System.IO.Compression.dll","/reference:System.Windows.Forms.dll","/out:"+str(target),str(TRIAL/"src/MusicImport.cs")],check=True)
    tree(public/"avatar", PLAYER/"avatar")
    tree(public/"music", PLAYER/"profile/music")
    for name in ("YYBAudio","YYBDances","YYBPiano"):
        tree(public/name, PLAYER/"MateEngine"/ASSETS/name)
    tree(TRIAL/"credits/public", PLAYER/"借物与许可")
    copy(TRIAL/"怎么玩.txt", PLAYER/"怎么玩.txt")
    copy(public/"示例曲说明.txt", PLAYER/"借物与许可/内置示例曲.txt")
    playlist=json.loads((PLAYER/"profile/music/playlist.json").read_text(encoding=UTF))
    assert tuple(s["id"] for s in playlist)==DEMO
    for id in DEMO:
        assert (PLAYER/"MateEngine"/ASSETS/"YYBDances"/(id+".pose")).is_file()
    assert (PLAYER/"profile/曲包校验.txt").read_text().strip() == sha(PACK)

def archive():
    temp = ARCHIVE.with_suffix(".partial")
    with zipfile.ZipFile(temp, "w", zipfile.ZIP_DEFLATED, compresslevel=4) as output:
        for file in sorted(PLAYER.rglob("*")):
            if file.is_file():
                output.write(file, PLAYER.name+"/"+file.relative_to(PLAYER).as_posix())
    temp.replace(ARCHIVE)
    (OUTPUT/"校验值-SHA256.txt").write_text(
        "\n".join(sha(file)+"  "+file.name for file in (ARCHIVE,PACK))+"\n", encoding="utf-8")
    print(ARCHIVE, ARCHIVE.stat().st_size, flush=True)

def check_archive():
    files = {PLAYER.name+"/"+f.relative_to(PLAYER).as_posix(): f for f in PLAYER.rglob("*") if f.is_file()}
    with zipfile.ZipFile(ARCHIVE) as z:
        records = {i.filename: i for i in z.infolist() if not i.is_dir()}
        if set(records) - set(files):
            raise ValueError("Unexpected files in public ZIP; build a fresh archive.")
        changed = []
        for name, file in files.items():
            record = records.get(name)
            if record is None or record.file_size != file.stat().st_size:
                changed.append(name)
                continue
            checksum = 0
            with file.open("rb") as f:
                for block in iter(lambda: f.read(4*1024*1024), b""):
                    checksum = zlib.crc32(block, checksum)
            if checksum != record.CRC:
                changed.append(name)
    return changed

def refresh():
    changed = check_archive()
    if changed:
        sevenzip = shutil.which("7z") or str(Path(os.environ["ProgramFiles"])/"7-Zip/7z.exe")
        print("Refreshing",len(changed),"public files",flush=True)
        with tempfile.TemporaryDirectory() as tmp:
            paths = Path(tmp)/"paths.txt"
            paths.write_text("\n".join(changed)+"\n", encoding="utf-8")
            subprocess.run([sevenzip,"u","-tzip","-scsUTF-8","-up1q1r2x2y2z2w2","-mx=3",
                            str(ARCHIVE),"@"+str(paths)],cwd=OUTPUT,check=True)
        if check_archive():
            raise ValueError("The refreshed ZIP differs from the player.")
    (OUTPUT/"校验值-SHA256.txt").write_text(
        "\n".join(sha(file)+"  "+file.name for file in (ARCHIVE,PACK))+"\n",encoding="utf-8")
    print("Verified archive matches staged player:",sha(ARCHIVE),flush=True)

if __name__=="__main__":
    tasks={"base":base, "private":private, "finalize":finalize, "archive":archive, "refresh":refresh}
    for op in argparse.ArgumentParser().parse_known_args()[1]:
        tasks[op]()
