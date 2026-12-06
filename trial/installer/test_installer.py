"""Exercise the real offline installer in a new path and reject a damaged embedded ZIP."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile

from build_installer import ARCHIVE_ROOT, INSTALLER, PERSONAL_INSTALLER, PERSONAL_TRACKS, build


def test():
    with tempfile.TemporaryDirectory(prefix="初音 离线安装测试 ") as temp:
        base = Path(temp)
        archive = base / "public.zip"
        sample = os.urandom(200_000)
        long_name = "MateEngine/" + ("assets/" * 15) + "场景" * 48 + ".bundle"
        with zipfile.ZipFile(archive, "w") as z:
            z.writestr(ARCHIVE_ROOT + "/profile/music/playlist.json", "[]")
            z.writestr(ARCHIVE_ROOT + "/启动初音桌宠.exe", b"launcher fixture")
            z.writestr(ARCHIVE_ROOT + "/" + long_name, sample)
        digest = hashlib.sha256(archive.read_bytes()).hexdigest()
        release = base / "制作"
        build(archive, release, "v-test", digest)
        assert [f.name for f in release.iterdir()] == [INSTALLER]
        personal_zip = base / "personal.zip"
        with zipfile.ZipFile(personal_zip, "w") as z:
            z.writestr(ARCHIVE_ROOT + "/启动初音桌宠.exe", b"personal fixture")
            z.writestr(ARCHIVE_ROOT + "/profile/builtin-five", b"")
            z.writestr(ARCHIVE_ROOT + "/profile/music/playlist.json", json.dumps([{"id":x} for x in PERSONAL_TRACKS]))
        personal_hash = hashlib.sha256(personal_zip.read_bytes()).hexdigest()
        for source, sha, private_flag in ((personal_zip, personal_hash, False), (archive, digest, True)):
            try:
                build(source, base / "invalid", "v-test", sha, personal=private_flag)
            except ValueError:
                pass
            else:
                raise AssertionError("Edition mismatch should fail")
        personal_out = base / "personal-output"
        personal_dest = base / "personal-install"
        build(personal_zip, personal_out, "v-test", personal_hash, personal=True)
        subprocess.run([str(personal_out / PERSONAL_INSTALLER), "--prepare-only", str(personal_dest)], check=True)
        assert list(personal_dest.rglob("builtin-five"))
        archive.unlink()
        receiving = base / "朋友的文件夹"
        receiving.mkdir()
        exe = receiving / "朋友发来的初音.exe"
        shutil.copyfile(release / INSTALLER, exe)
        dest = base / "离线安装" / ("测试路径" * 11)
        args = [str(exe), "--prepare-only", str(dest)]
        env = dict(os.environ, HTTP_PROXY="http://127.0.0.1:1", HTTPS_PROXY="http://127.0.0.1:1", ALL_PROXY="http://127.0.0.1:1")
        subprocess.run(args, check=True, env=env)
        target = dest / ("v-test-" + digest[:12])
        asset = target / long_name
        assert len(str(asset)) > 260
        assert asset.read_bytes() == sample
        first_write = asset.stat().st_mtime_ns
        subprocess.run(args, check=True, env=env)
        assert asset.stat().st_mtime_ns == first_write
        assert (target / ".installed-sha256").read_text() == digest
        corrupt = bytearray(exe.read_bytes())
        at = corrupt.index(sample)
        corrupt[at] ^= 1
        exe.write_bytes(corrupt)
        bad_dest = base / "损坏测试"
        assert subprocess.run([str(exe), "--prepare-only", str(bad_dest)], env=env, capture_output=True).returncode == 1
        assert not list(bad_dest.iterdir())
        print("PASS: transferred a single EXE, installed offline to a long Chinese path, reopened offline, rejected corrupted contents.")


if __name__ == "__main__":
    test()
