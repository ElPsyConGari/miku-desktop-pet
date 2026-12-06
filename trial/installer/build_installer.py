"""Split a verified public Windows ZIP and build the matching offline-capable installer."""
import argparse
import hashlib
import json
import os
import re
import subprocess
import tempfile
import zipfile
from pathlib import Path
from urllib.parse import urlparse

HERE = Path(__file__).resolve().parent
REPOSITORY = "ElPsyConGari/miku-desktop-pet"
ARCHIVE_ROOT = "初音未来桌宠试玩版"
ASSET = "MikuDesktop-Windows-x64.zip"
INSTALLER = "MikuDesktop-Setup.exe"
BLOCK = 1024 * 1024
PART_LIMIT = 1536 * BLOCK


def build(archive, output, tag, expected, *, base_url=None, part_limit=PART_LIMIT, icon=None):
    if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,63}", tag):
        raise ValueError("Invalid release tag")
    sha = expected.lower()
    if not re.fullmatch("[0-9a-f]{64}", sha) or not 0 < part_limit < 2 * 1024**3:
        raise ValueError("Expected a SHA-256 digest and part size less than 2 GiB")
    if base_url is None:
        base_url = f"https://github.com/{REPOSITORY}/releases/download/{tag}"
    elif urlparse(base_url).hostname not in ("127.0.0.1", "localhost", "::1"):
        raise ValueError("Custom test URLs must use a loopback server")
    with zipfile.ZipFile(archive) as source_zip:
        source_zip.getinfo(f"{ARCHIVE_ROOT}/启动初音桌宠.exe")
        for name in source_zip.namelist():
            if not name.startswith(ARCHIVE_ROOT + "/"):
                raise ValueError("The archive must contain exactly the public player folder")
    output.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(dir=output, prefix=".build-") as tmp:
        stage = Path(tmp)
        parts = []
        whole = hashlib.sha256()
        with archive.open("rb") as source:
            remaining = archive.stat().st_size
            while remaining:
                name = f"{ASSET}.{len(parts)+1:03}"
                size = min(remaining, part_limit)
                part = hashlib.sha256()
                with (stage / name).open("wb") as dest:
                    count = size
                    while count:
                        block = source.read(min(BLOCK, count))
                        if not block:
                            raise ValueError("Input archive changed during packaging")
                        count -= len(block)
                        dest.write(block)
                        part.update(block)
                        whole.update(block)
                remaining -= size
                parts.append(dict(url=base_url.rstrip("/") + "/" + name, size=size, sha256=part.hexdigest()))
        if whole.hexdigest() != sha:
            raise ValueError("Input ZIP does not match the confirmed SHA-256")
        package = dict(tag=tag, sha256=sha, folder=ARCHIVE_ROOT, parts=parts)
        manifest = stage / "package.json"
        manifest.write_text(json.dumps(package, ensure_ascii=False, indent=2), encoding="utf-8")
        compiler = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
        refs = Path(os.environ["ProgramFiles(x86)"]) / "Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8"
        flags = ["/nologo", "/noconfig", "/nostdlib+", "/target:winexe", "/platform:x64", "/optimize+", "/codepage:65001"]
        for name in ("mscorlib", "System", "System.Core", "System.Drawing", "System.Windows.Forms", "System.Web.Extensions", "System.IO.Compression"):
            flags.append(f"/reference:{refs / (name+'.dll')}")
        if icon:
            flags.append(f"/win32icon:{icon}")
        subprocess.run([str(compiler), *flags, f"/resource:{manifest},package.json", f"/out:{stage / INSTALLER}", str(HERE / "Setup.cs")], check=True)
        files = [stage / INSTALLER] + [stage / p["url"].rsplit("/", 1)[1] for p in parts]
        for file in files:
            os.replace(file, output / file.name)
        return package


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--zip", type=Path, required=True)
    parser.add_argument("--expected-sha256", required=True)
    parser.add_argument("--tag", required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--icon", type=Path)
    args = parser.parse_args()
    package = build(args.zip, args.out, args.tag, args.expected_sha256, icon=args.icon)
    print(json.dumps(package, ensure_ascii=False, indent=2))
