"""Embed the verified public player ZIP in one offline Windows installer."""
import argparse
import hashlib
import json
import os
import re
import subprocess
import tempfile
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ARCHIVE_ROOT = "初音未来桌宠试玩版"
INSTALLER = "MikuDesktop-Setup.exe"
PERSONAL_INSTALLER = "MikuDesktop-Personal.exe"
PERSONAL_TRACKS = ["mikumiku", "mothergoose", "senbonzakura", "spider", "romeo"]


def build(archive, output, tag, expected, *, icon=None, personal=False):
    if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,63}", tag):
        raise ValueError("Invalid release tag")
    sha = expected.lower()
    if not re.fullmatch("[0-9a-f]{64}", sha):
        raise ValueError("Expected a SHA-256 digest")
    with archive.open("rb") as file:
        if hashlib.file_digest(file, "sha256").hexdigest() != sha:
            raise ValueError("Input ZIP does not match the confirmed SHA-256")
    with zipfile.ZipFile(archive) as source_zip:
        source_zip.getinfo(f"{ARCHIVE_ROOT}/启动初音桌宠.exe")
        names = source_zip.namelist()
        marker = f"{ARCHIVE_ROOT}/profile/builtin-five"
        catalog = json.loads(source_zip.read(f"{ARCHIVE_ROOT}/profile/music/playlist.json").decode("utf-8-sig"))
        if (marker in names) != personal or [row["id"] for row in catalog] != (PERSONAL_TRACKS if personal else []):
            raise ValueError("Edition does not match the archive marker and playlist")
        for name in names:
            if not personal and (name.startswith(f"{ARCHIVE_ROOT}/profile/music/native/") and name.endswith(".ogg")
                                 or name.startswith(f"{ARCHIVE_ROOT}/MateEngine/MateEngineX_Data/StreamingAssets/YYBDances/") and name.endswith(".pose")
                                 or name.lower().endswith(".mikupack")):
                raise ValueError("The public EXE must not include the personal song pack")
            if name.lower().endswith((".gguf", ".safetensors")) or "/undreamai-v" in name.lower():
                raise ValueError("The public player cannot include chat weights or native inference backends")
            if not name.startswith(ARCHIVE_ROOT + "/"):
                raise ValueError("The archive must contain exactly the public player folder")
    output.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(dir=output, prefix=".build-") as tmp:
        stage = Path(tmp)
        package = dict(tag=tag, sha256=sha, folder=ARCHIVE_ROOT, size=archive.stat().st_size, personal=personal)
        filename = PERSONAL_INSTALLER if personal else INSTALLER
        manifest = stage / "package.json"
        manifest.write_text(json.dumps(package, ensure_ascii=False, indent=2), encoding="utf-8")
        compiler = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
        refs = Path(os.environ["ProgramFiles(x86)"]) / "Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8"
        flags = ["/nologo", "/noconfig", "/nostdlib+", "/target:winexe", "/platform:x64", "/optimize+", "/codepage:65001"]
        for name in ("mscorlib", "System", "System.Core", "System.Drawing", "System.Windows.Forms", "System.Web.Extensions", "System.IO.Compression"):
            flags.append(f"/reference:{refs / (name+'.dll')}")
        if icon:
            flags.append(f"/win32icon:{icon}")
        subprocess.run([str(compiler), *flags, f"/resource:{manifest},package.json", f"/resource:{archive.resolve()},player.zip", f"/out:{stage / filename}", str(HERE / "Setup.cs")], check=True)
        os.replace(stage / filename, output / filename)
        return package


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--zip", type=Path, required=True)
    parser.add_argument("--expected-sha256", required=True)
    parser.add_argument("--tag", required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--icon", type=Path)
    parser.add_argument("--personal", action="store_true", help="Embed the owner's five songs in the separate, local-only edition.")
    args = parser.parse_args()
    package = build(args.zip, args.out, args.tag, args.expected_sha256, icon=args.icon, personal=args.personal)
    print(json.dumps(package, ensure_ascii=False, indent=2))
