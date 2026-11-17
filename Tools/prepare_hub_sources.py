"""Stage the existing elevator's interior and measure duct end loops for the hub map."""
from pathlib import Path
import json
import struct
from collections import Counter, defaultdict
from prepare_escape_assets import multiply, transform, normal_matrix, vec, IDENTITY

ROOT = Path(__file__).resolve().parents[1]
TEMP = ROOT / 'Temp/HubSources'
TEMP.mkdir(parents=True, exist_ok=True)
raw = (ROOT / 'Unity/Scotoma_Project/Assets/ThirdParty/Sketchfab/SimpleElevator/ElevatorAnimation.glb').read_bytes()
length, kind = struct.unpack_from('<II', raw, 12)
assert kind == 0x4E4F534A
doc = json.loads(raw[20:20+length])
bin_length, bin_kind = struct.unpack_from('<II', raw, 20+length)
assert bin_kind == 0x004E4942
binary = raw[28+length:28+length+bin_length]


def accessor(index):
    a = doc['accessors'][index]; view = doc['bufferViews'][a['bufferView']]
    assert not a.get('sparse') and not a.get('normalized')
    fmt = '<' + {5126:'f',5125:'I',5123:'H',5121:'B'}[a['componentType']] * {'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]
    size = struct.calcsize(fmt); offset = view.get('byteOffset',0)+a.get('byteOffset',0)
    return [struct.unpack_from(fmt,binary,offset+i*view.get('byteStride',size)) for i in range(a['count'])]


parts = []
selected = {'ElevatorCage','ElevatorInteriorButtons','HandleElevator','HandleElevator.001','HandleElevator.002','Mirror'}


def visit(index,parent):
    node = doc['nodes'][index]; world=multiply(parent,transform(node))
    if node.get('name') in selected:
        nmat, determinant = normal_matrix(world)
        for j,primitive in enumerate(doc['meshes'][node['mesh']]['primitives']):
            attrs=primitive['attributes']
            def aligned(v):
                u=vec(v)
                return dict(x=u['z'],y=u['y'],z=-u['x'])
            positions=[aligned([sum(world[r][k]*v[k] for k in range(3))+world[r][3] for r in range(3)]) for v in accessor(attrs['POSITION'])]
            normals=[aligned([sum(nmat[r][k]*v[k] for k in range(3)) for r in range(3)]) for v in accessor(attrs['NORMAL'])]
            uv=[dict(x=v[0],y=1-v[1]) for v in accessor(attrs['TEXCOORD_0'])]
            indices=[v[0] for v in accessor(primitive['indices'])]
            if determinant>0:
                for k in range(0,len(indices),3):indices[k+1],indices[k+2]=indices[k+2],indices[k+1]
            parts.append(dict(name=node['name']+'_'+str(j),material=primitive['material'],vertices=positions,normals=normals,uv=uv,triangles=indices))
    for c in node.get('children',[]):visit(c,world)


for n in doc['scenes'][doc.get('scene',0)]['nodes']:visit(n,IDENTITY)
(TEMP/'LiftInterior.json').write_text(json.dumps(dict(parts=parts),separators=(',',':')))
print('Interior:',[(p['name'],p['material']) for p in parts])

# Welding before counting edges avoids treating UV seams as open ends.
source=json.loads((ROOT/'Temp/IndustrialEscape/ModularAirDuctKit.json').read_text())
ports=[]
for part in source['parts']:
    name=part['ancestry'][-2]
    if name not in {'air_duct_I','air_duct_sideways_90'}:continue
    vertex_map={};ids=[];positions=[]
    for v in part['vertices']:
        key=tuple(round(v[k],4) for k in ('x','y','z'))
        if key not in vertex_map:vertex_map[key]=len(positions);positions.append(key)
        ids.append(vertex_map[key])
    edges=Counter()
    for i in range(0,len(part['triangles']),3):
        tri=[ids[k] for k in part['triangles'][i:i+3]]
        for a,b in zip(tri,tri[1:]+tri[:1]):
            if a!=b:edges[tuple(sorted((a,b)))]+=1
    graph=defaultdict(set)
    for (a,b),count in edges.items():
        if count==1:graph[a].add(b);graph[b].add(a)
    groups=[];seen=set()
    for start in graph:
        if start in seen:continue
        todo=[start];seen.add(start);component=[]
        while todo:
            n=todo.pop();component.append(positions[n])
            for other in graph[n]:
                if other not in seen:seen.add(other);todo.append(other)
        if len(component)<4:continue
        mins=[min(v[k] for v in component) for k in range(3)];maxs=[max(v[k] for v in component) for k in range(3)]
        groups.append(dict(min=mins,max=maxs,points=len(component)))
    bmin=[min(v[k] for v in positions) for k in range(3)];bmax=[max(v[k] for v in positions) for k in range(3)]
    pivot=[(bmin[0]+bmax[0])/2,bmin[1],(bmin[2]+bmax[2])/2]
    data=dict(name=name,ports=[dict(center=[round((g['min'][k]+g['max'][k])/2-pivot[k],5) for k in range(3)],span=[round(g['max'][k]-g['min'][k],5) for k in range(3)],points=g['points']) for g in groups])
    ports.append(data)
print('Ports:',json.dumps(ports))
(TEMP/'DuctPorts.json').write_text(json.dumps(ports,separators=(',',':')))
