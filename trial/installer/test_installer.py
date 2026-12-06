"""Build a throwaway release and exercise the real Windows downloader on loopback."""
import hashlib
import http.server
import os
import socket
import subprocess
import tempfile
import threading
import zipfile
from pathlib import Path

from build_installer import ARCHIVE_ROOT, INSTALLER, build


def test():
    with tempfile.TemporaryDirectory(prefix="Miku 试玩 安装测试 ") as tmp:
        root = Path(tmp)
        public, dest = root / "release", root / "安装目录 有空格"
        archive = root / "sample.zip"
        payload = os.urandom(190000)
        with zipfile.ZipFile(archive, "w") as zip_out:
            zip_out.writestr(ARCHIVE_ROOT + "/启动初音桌宠.exe", b"sample launcher - never executed")
            zip_out.writestr(ARCHIVE_ROOT + "/MateEngine/示例.bin", payload)
            long_asset = "MateEngine/" + "assets/" * 15 + "a" * 112 + ".bundle"
            zip_out.writestr(ARCHIVE_ROOT + "/" + long_asset, b"Unity bundle path")
        state = {"mode": "interrupt"}
        requests = []

        class Server(http.server.BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass

            def do_GET(self):
                name = self.path.rsplit("/", 1)[-1]
                contents = (public / name).read_bytes()
                header = self.headers.get("Range", "")
                start = int(header.split("=")[1].split("-")[0]) if header else 0
                requests.append((name, start))
                body = contents[start:]
                self.send_response(206 if header else 200)
                self.send_header("Content-Length", str(len(body)))
                if header:
                    self.send_header("Content-Range", f"bytes {start}-{len(contents)-1}/{len(contents)}")
                self.end_headers()
                if name.endswith(".002") and state["mode"] == "interrupt":
                    self.wfile.write(body[:24000])
                    self.wfile.flush()
                    self.connection.shutdown(socket.SHUT_RDWR)
                    return
                if name.endswith(".002") and state["mode"] == "corrupt":
                    body = bytes([body[0] ^ 1]) + body[1:]
                self.wfile.write(body)

        server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Server)
        worker = threading.Thread(target=server.serve_forever, daemon=True)
        worker.start()
        digest = hashlib.sha256(archive.read_bytes()).hexdigest()
        base = f"http://127.0.0.1:{server.server_port}/v-test"
        try:
            package = build(archive, public, "v-test", digest, base_url=base, part_limit=110000)
            assert len(package["parts"]) == 2
            directory = dest / ("v-test-" + digest[:12])
            def run():
                result = subprocess.run([str(public / INSTALLER), "--prepare-only", str(dest)], timeout=50, capture_output=True)
                state["last_error"] = result.stderr.decode("mbcs", errors="replace")
                if result.returncode and not requests:
                    raise AssertionError(state["last_error"])
                return result.returncode
            assert run() == 1 and not directory.exists()
            state["mode"] = "corrupt"
            assert run() == 1 and not directory.exists()
            assert requests[-1][0].endswith(".002") and requests[-1][1] == 24000, requests
            state["mode"] = "good"
            assert run() == 0, state["last_error"]
            assert not list(dest.glob("*.download"))
            assert (directory / "MateEngine/示例.bin").read_bytes() == payload
            assert len(str(directory / long_asset)) > 260
            assert (directory / long_asset).read_bytes() == b"Unity bundle path"
            assert (directory / ".installed-sha256").read_text() == digest
            assert len([r for r in requests if r[0].endswith(".001")]) == 1
        finally:
            server.shutdown()
            server.server_close()
            worker.join()
        assert run() == 0
        print("PASS: verified two chunks, interrupted transfer, byte-range resume, checksum refusal, retry, Chinese install path, offline reopen.")


if __name__ == "__main__":
    test()
