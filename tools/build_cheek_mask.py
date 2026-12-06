"""Bake the cheek mask in face2 UV space from this model's neutral facial surface."""
import io
import json
import struct
from pathlib import Path

import numpy as np
from PIL import Image

project = Path(__file__).resolve().parents[1]
glb = (project / "avatar/YYB-Miku-Desktop.vrm").read_bytes()
length = struct.unpack_from("<I", glb, 12)[0]
model = json.loads(glb[20:20 + length])
start = 28 + length
dest = project / "MateEngine/MateEngineX_Data/StreamingAssets/YYBFace"
dest.mkdir(exist_ok=True)


def view(index):
    entry = model["bufferViews"][index]
    offset = start + entry.get("byteOffset", 0)
    return memoryview(glb)[offset:offset + entry["byteLength"]]


def accessor(index, dims):
    a = model["accessors"][index]
    typ = {5126: "<f4", 5125: "<u4", 5123: "<u2"}[a["componentType"]]
    return np.frombuffer(view(a["bufferView"]), dtype=typ, count=a["count"] * dims,
                         offset=a.get("byteOffset", 0)).reshape(-1, dims)


skin = next(p for p in model["meshes"][0]["primitives"]
            if model["materials"][p["material"]]["name"] == "face2")
face = model["materials"][skin["material"]]["pbrMetallicRoughness"]["baseColorTexture"]["index"]
atlas = bytes(view(model["images"][model["textures"][face]["source"]]["bufferView"]))
(dest / "face.png").write_bytes(atlas)
width, height = Image.open(io.BytesIO(atlas)).size
mask = np.zeros((height, width), dtype=np.uint8)
uv = accessor(skin["attributes"]["TEXCOORD_0"], 2) * [width, height]
xyz = accessor(skin["attributes"]["POSITION"], 3)
for tri in accessor(skin["indices"], 1).reshape(-1, 3):
    pos = xyz[tri]
    if pos[:, 1].max() < 1.393 or pos[:, 1].min() > 1.429 or pos[:, 2].max() < .023:
        continue
    tex = uv[tri]
    left, top = np.maximum(np.floor(tex.min(axis=0)).astype(int), 0)
    right, bottom = np.minimum(np.ceil(tex.max(axis=0)).astype(int), [width-1, height-1])
    edges = (tex[1:] - tex[0]).T
    if abs(np.linalg.det(edges)) < 1e-6 or left > right or top > bottom:
        continue
    yy, xx = np.mgrid[top:bottom+1, left:right+1]
    xy = np.stack((xx + .5, yy + .5), axis=-1)
    vw = (xy - tex[0]) @ np.linalg.inv(edges).T
    inside = (vw.min(axis=-1) >= -.0001) & (vw.sum(axis=-1) <= 1.0001)
    p = pos[0] + vw @ (pos[1:] - pos[0])
    dx = (np.abs(p[..., 0]) - .043) / .028
    dy = (p[..., 1] - 1.412 - .0025 * dx) / .012
    intensity = np.maximum(0, 1 - dx*dx - dy*dy)**1.35
    ink = (inside * (p[..., 2] > .023) * intensity * 255).astype(np.uint8)
    block = mask[top:bottom+1, left:right+1]
    np.maximum(block, ink, out=block)
ys, xs = np.nonzero(mask)
x, y = int(xs.min()), int(ys.min())
w, h = int(xs.max()) - x + 1, int(ys.max()) - y + 1
with (dest / "cheeks.bin").open("wb") as f:
    f.write(struct.pack("<6i", width, height, x, height-y-h, w, h))
    f.write(mask[y:y+h, x:x+w][::-1].tobytes())
print("YYB face2 cheek mask", (x, y, w, h), "peak", int(mask.max()))
