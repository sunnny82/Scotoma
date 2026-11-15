"""Stage the six lobby downloads. Originals stay intact; Unity creates the final assets.

Run from the repository root before LobbyDownloadedAssets.Prepare(). The elevator's
closed exterior is converted to simple mesh data without installing a glTF package.
The original animated GLB is retained for a future functional elevator.
"""
import json
from pathlib import Path
import struct
import zipfile
import math

ROOT = Path(__file__).resolve().parents[1]
IMPORTS = ROOT / "Temp/Imports"
STAGE = ROOT / "Temp/LobbyAssetRefresh/Staged"


def extract(archive, destination):
    destination.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(archive) as zipped:
        for entry in zipped.infolist():
            if not (destination / entry.filename).resolve().is_relative_to(destination.resolve()):
                raise ValueError("Archive escapes its destination")
        zipped.extractall(destination)


for name in ("desktop-computer", "old-filing-cabinet", "simple-elevator-with-animation"):
    target = STAGE / "Sketchfab" / name
    extract(IMPORTS / "Sketchfab" / (name + ".zip"), target)
    for nested in list(target.rglob("*.zip")):
        extract(nested, nested.parent / nested.stem)

for name in ("mounted_fluorescent_lights", "office_notepads", "stationery_supplies"):
    extract(IMPORTS / "PolyHaven" / (name + "_2k.fbx.zip"), STAGE / "PolyHaven" / name)

raw = (STAGE / "Sketchfab/simple-elevator-with-animation/source/ElevatorAnimation.glb").read_bytes()
magic, version, total = struct.unpack_from("<III", raw)
assert magic == 0x46546C67 and version == 2 and total == len(raw)
json_length, json_kind = struct.unpack_from("<II", raw, 12)
assert json_kind == 0x4E4F534A
doc = json.loads(raw[20:20 + json_length])
bin_start = 20 + json_length
bin_length, bin_kind = struct.unpack_from("<II", raw, bin_start)
assert bin_kind == 0x004E4942
binary = raw[bin_start + 8:bin_start + 8 + bin_length]


def accessor(index):
    a = doc["accessors"][index]
    assert "sparse" not in a
    view = doc["bufferViews"][a["bufferView"]]
    count = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    fmt = {5126: "f", 5125: "I", 5123: "H", 5121: "B"}[a["componentType"]]
    size = struct.calcsize("<" + fmt * count)
    offset = view.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = view.get("byteStride", size)
    return [struct.unpack_from("<" + fmt * count, binary, offset + i * stride) for i in range(a["count"])]


def rotate(v, q):
    x, y, z, w = q
    tx, ty, tz = 2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])
    return (v[0] + w * tx + y * tz - z * ty,
            v[1] + w * ty + z * tx - x * tz,
            v[2] + w * tz + x * ty - y * tx)


def point(v, node):
    assert "matrix" not in node
    scale = node.get("scale", (1, 1, 1))
    p = rotate(tuple(v[i] * scale[i] for i in range(3)), node.get("rotation", (0, 0, 0, 1)))
    translation = node.get("translation", (0, 0, 0))
    return tuple(p[i] + translation[i] for i in range(3))


def normal(v, node):
    scale = node.get("scale", (1, 1, 1))
    n = rotate(tuple(v[i] / scale[i] for i in range(3)), node.get("rotation", (0, 0, 0, 1)))
    length = math.sqrt(sum(x * x for x in n))
    return tuple(x / length for x in n)


def unity_vector(v):
    return dict(x=v[0], y=v[1], z=-v[2])


parts = []
exterior = {"LeftOutsideDoor", "RightOutsideDoor", "ElevatorOutsideArmature", "ElevatorCallingButtons",
            "ElevatorCallingButtons.007", "ElevatorCallingButtons.006", "ElevatorCallingButtons.003"}
for node in doc["nodes"]:
    if node["name"] not in exterior:
        continue
    for p_index, primitive in enumerate(doc["meshes"][node["mesh"]]["primitives"]):
        assert primitive.get("mode", 4) == 4
        attributes = primitive["attributes"]
        vertices = [unity_vector(point(v, node)) for v in accessor(attributes["POSITION"])]
        normals = [unity_vector(normal(v, node)) for v in accessor(attributes["NORMAL"])]
        uv = [dict(x=v[0], y=1 - v[1]) for v in accessor(attributes["TEXCOORD_0"])]
        triangles = [v[0] for v in accessor(primitive["indices"])]
        for i in range(0, len(triangles), 3):
            triangles[i + 1], triangles[i + 2] = triangles[i + 2], triangles[i + 1]
        parts.append(dict(name=node["name"] + "_" + str(p_index), material=primitive["material"],
                          vertices=vertices, normals=normals, uv=uv, triangles=triangles))

# Images are embedded in this GLB. Extract the actual originals, not the web previews.
textures = STAGE / "Sketchfab/simple-elevator-with-animation/embedded"
textures.mkdir(exist_ok=True)
for i, image in enumerate(doc["images"]):
    view = doc["bufferViews"][image["bufferView"]]
    offset = view.get("byteOffset", 0)
    (textures / (str(i) + ".jpg")).write_bytes(binary[offset:offset + view["byteLength"]])

(STAGE / "ElevatorExterior.json").write_text(json.dumps(dict(parts=parts), separators=(",", ":")))
print("Staged six downloads and", len(parts), "elevator exterior mesh parts.")
for part in parts:
    print(part["name"], "material", part["material"], "triangles", len(part["triangles"]) // 3)
