"""Prepare the user's two CC BY Sketchfab downloads; keep source archives intact.

Run this script, then IndustrialEscapeAssets.Prepare() in Unity Edit mode.
Static glTF geometry is transformed into metres and Unity's coordinate system.
No package installation or scene changes are needed.
"""
from pathlib import Path
import json
import math
import shutil
import struct
import zipfile

ROOT = Path(__file__).resolve().parents[1]
IMPORTS = ROOT / 'Temp/Imports/Sketchfab'
ASSETS = ROOT / 'Unity/Scotoma_Project/Assets/ThirdParty/Sketchfab'
STAGE = ROOT / 'Temp/IndustrialEscape'
PACKS = [('free_modular_air_duct_kit.zip', 'ModularAirDuctKit'),
         ('ladder_railing_and_flood_light_set_up.zip', 'LadderRailingFloodLight')]


def multiply(a, b):
    return [[sum(a[r][k] * b[k][c] for k in range(4)) for c in range(4)] for r in range(4)]


IDENTITY = [[float(r == c) for c in range(4)] for r in range(4)]


def transform(node):
    if 'matrix' in node:
        return [[node['matrix'][c * 4 + r] for c in range(4)] for r in range(4)]
    x, y, z, w = node.get('rotation', (0, 0, 0, 1))
    scale = node.get('scale', (1, 1, 1))
    t = node.get('translation', (0, 0, 0))
    rotation = [[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
                [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]]
    return [[rotation[r][c] * scale[c] for c in range(3)] + [t[r]] for r in range(3)] + [[0, 0, 0, 1]]


def normal_matrix(m):
    a, b, c = m[0][:3]; d, e, f = m[1][:3]; g, h, i = m[2][:3]
    det = a*(e*i-f*h)-b*(d*i-f*g)+c*(d*h-e*g)
    if abs(det) < 1e-12:
        raise ValueError('Degenerate transform')
    cofactors = [[e*i-f*h, f*g-d*i, d*h-e*g], [c*h-b*i, a*i-c*g, b*g-a*h], [b*f-c*e, c*d-a*f, a*e-b*d]]
    return [[v / det for v in row] for row in cofactors], det


def vec(v):
    return dict(x=v[0], y=v[1], z=-v[2])


def prepare(archive, folder):
    target = ASSETS / folder
    target.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(IMPORTS / archive) as zipped:
        for entry in zipped.infolist():
            out = (target / entry.filename).resolve()
            if not out.is_relative_to(target.resolve()):
                raise ValueError('Unsafe archive member')
            if entry.is_dir():
                out.mkdir(parents=True, exist_ok=True)
            else:
                data = zipped.read(entry)
                if out.exists() and out.read_bytes() != data:
                    raise ValueError(f'Existing source differs: {out}')
                if not out.exists():
                    out.parent.mkdir(parents=True, exist_ok=True)
                    out.write_bytes(data)
    doc = json.loads((target / 'scene.gltf').read_text(encoding='utf-8'))
    if doc.get('skins') or doc.get('extensionsRequired'):
        raise ValueError('This static importer does not support skins or required extensions')
    buffers = []
    for buffer in doc['buffers']:
        path = (target / buffer['uri']).resolve()
        if not path.is_relative_to(target.resolve()):
            raise ValueError('Unsafe glTF buffer')
        buffers.append(path.read_bytes())

    def accessor(index):
        a = doc['accessors'][index]
        if a.get('sparse') or a.get('normalized'):
            raise ValueError('Unsupported accessor encoding')
        view = doc['bufferViews'][a['bufferView']]
        count = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
        fmt = '<' + {5126: 'f', 5125: 'I', 5123: 'H', 5121: 'B'}[a['componentType']] * count
        size = struct.calcsize(fmt)
        stride = view.get('byteStride', size)
        offset = view.get('byteOffset', 0) + a.get('byteOffset', 0)
        raw = buffers[view['buffer']]
        return [struct.unpack_from(fmt, raw, offset + j * stride) for j in range(a['count'])]

    parts = []
    # The ladder FBX was authored in centimetres; the downloaded glTF retains those values.
    unit_scale = .01 if folder == 'LadderRailingFloodLight' else 1.0

    def visit(index, parent, ancestry):
        node = doc['nodes'][index]
        world = multiply(parent, transform(node))
        name = node.get('name', str(index))
        lineage = ancestry + [name]
        if 'mesh' in node:
            normals_matrix, det = normal_matrix(world)
            for primitive_index, primitive in enumerate(doc['meshes'][node['mesh']]['primitives']):
                if primitive.get('mode', 4) != 4:
                    raise ValueError('Expected triangles')
                attributes = primitive['attributes']
                positions = accessor(attributes['POSITION'])
                vertices = [vec([unit_scale * (sum(world[r][k] * v[k] for k in range(3)) + world[r][3]) for r in range(3)]) for v in positions]
                normals = []
                if 'NORMAL' in attributes:
                    for v in accessor(attributes['NORMAL']):
                        n = [sum(normals_matrix[r][k] * v[k] for k in range(3)) for r in range(3)]
                        length = math.sqrt(sum(k*k for k in n))
                        normals.append(vec([k / length for k in n]))
                uv = [dict(x=v[0], y=1-v[1]) for v in accessor(attributes['TEXCOORD_0'])]
                triangles = [v[0] for v in accessor(primitive['indices'])] if 'indices' in primitive else list(range(len(vertices)))
                if det > 0:
                    for j in range(0, len(triangles), 3):
                        triangles[j+1], triangles[j+2] = triangles[j+2], triangles[j+1]
                if not all(math.isfinite(v[k]) for v in vertices for k in ('x', 'y', 'z')) or max(triangles) >= len(vertices):
                    raise ValueError('Invalid geometry')
                parts.append(dict(name=f'{name}_{primitive_index}', ancestry=lineage, vertices=vertices, normals=normals, uv=uv, triangles=triangles))
        for child in node.get('children', []):
            visit(child, world, lineage)

    for index in doc['scenes'][doc.get('scene', 0)]['nodes']:
        visit(index, IDENTITY, [])
    material = doc['materials'][0]

    def texture_path(index):
        return f'Assets/ThirdParty/Sketchfab/{folder}/' + doc['images'][doc['textures'][index]['source']]['uri']

    pbr = material['pbrMetallicRoughness']
    result = dict(name=folder, sourceUnitScale=unit_scale, parts=parts, baseColor=texture_path(pbr['baseColorTexture']['index']), normal=texture_path(material['normalTexture']['index']), metalRough=texture_path(pbr['metallicRoughnessTexture']['index']))
    STAGE.mkdir(parents=True, exist_ok=True)
    (STAGE / (folder + '.json')).write_text(json.dumps(result, separators=(',', ':')), encoding='utf-8')
    shutil.copy2(IMPORTS / 'Credit the Creator.txt', target / 'Credit the Creator.txt')
    print(folder, ':', len(parts), 'mesh parts,', sum(len(p['triangles'])//3 for p in parts), 'triangles')


if __name__ == '__main__':
    for archive, folder in PACKS:
        prepare(archive, folder)
