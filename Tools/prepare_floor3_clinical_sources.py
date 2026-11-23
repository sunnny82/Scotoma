"""Install the two user-downloaded CC BY lab props, preserving existing sources."""
from pathlib import Path
import io
import zipfile
import sys
from PIL import Image, ImageOps
sys.dont_write_bytecode = True
from prepare_floor3_sources import write_once

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'Unity/Scotoma_Project/Assets'
DOWNLOADS = ROOT / 'Temp/Imports/Sketchfab'
TARGET = ASSETS / 'ThirdParty/Sketchfab'

def member(archive, name):
    info = archive.getinfo(name)
    if info.file_size > 128 * 1024 * 1024:
        raise ValueError('Unexpected source file size')
    return archive.read(info)

def install(name, zip_name, inner_zip, inner_model, model_name, textures):
    destination = TARGET / name
    if not (DOWNLOADS / zip_name).exists():
        required = [destination / 'source' / model_name] + [destination / 'textures' / n for n in textures]
        if not all(p.is_file() for p in required):
            raise FileNotFoundError(DOWNLOADS / zip_name)
        return
    # Only fixed filenames are read and mapped to fixed output paths; no ZIP path is extracted.
    with zipfile.ZipFile(DOWNLOADS / zip_name) as outer:
        with zipfile.ZipFile(io.BytesIO(member(outer, inner_zip))) as inner:
            write_once(destination / 'source' / model_name, member(inner, inner_model))
            for target, source in textures.items():
                selected = outer if source.startswith('textures/') else inner
                write_once(destination / 'textures' / target, member(selected, source))
    print('Installed', name)

def packed(name, rgb, rough):
    r = Image.open(rough).convert('L'); r.thumbnail((1024, 1024), Image.Resampling.LANCZOS)
    channels = Image.open(rgb).convert('RGB').resize(r.size, Image.Resampling.LANCZOS).split()
    result = Image.merge('RGBA', (*channels, ImageOps.invert(r)))
    output = ASSETS / '_Project/Materials/Floor3/Clinical/Textures' / (name + '.png')
    if output.exists():
        old = Image.open(output).convert('RGBA')
        if old.size == result.size and old.tobytes() == result.tobytes(): return
    buf = io.BytesIO(); result.save(buf, format='PNG'); write_once(output, buf.getvalue())

def main():
    micro_textures = {f'microscope_{suffix}.tga': f'microscope/microscope_{suffix}.tga'
                      for suffix in ('diffuse', 'normal_map', 'roughness', 'reflection', 'emissive')}
    cabinet_textures = {f'T_Laboratory_cabinet_{suffix}.jpeg': f'textures/T_Laboratory_cabinet_{suffix}.jpeg'
                        for suffix in ('metal_Diffuse', 'metal_Normal', 'metal_Metalic', 'metal_Roughness',
                                       'metal_AmbientOcclusion', 'glass_Diffuse', 'glass_Opacity',
                                       'glass_Roughness', 'glass_Metalic', 'glass_AmbientOcclusion')}
    install('Microscope', 'microscope.zip', 'source/microscope.zip', 'microscope/microscope.fbx', 'microscope.fbx', micro_textures)
    install('LaboratoryCabinet', 'laboratory-cabinet-storage-pbr-low-poly-free.zip',
            'source/Laboratory_cabinet_NakedSingularity.zip',
            'Laboratory_cabinet_NakedSingularity/Laboratory_cabinet_NakedSingularity.fbx',
            'Laboratory_cabinet_NakedSingularity.fbx', cabinet_textures)
    credits = {
        'Microscope': ('"Microscope" by lionclaw0612', 'https://sketchfab.com/3d-models/microscope-dd9e73d51edb43198bd40d0bbd2dd54e'),
        'LaboratoryCabinet': ('"Laboratory Cabinet Storage | PBR Low poly | FREE" by Naked Singularity Studio', 'https://sketchfab.com/3d-models/laboratory-cabinet-storage-pbr-low-poly-free-6c5d3bde09dd4f55ad973d8429441190'),
    }
    for name, (author, url) in credits.items():
        note = (f'{author}\n{url}\nCreative Commons Attribution 4.0\nhttps://creativecommons.org/licenses/by/4.0/\n'
                'Project changes: URP material conversion, 1K texture import limits, scale and placement.\n')
        if name == 'LaboratoryCabinet': note += 'Publisher NoAI tag retained: not for generative AI inputs or training.\n'
        write_once(TARGET / name / 'CREDITS.txt', note.encode('utf-8'))
    p = TARGET / 'Microscope/textures'
    packed('Microscope_SpecSmooth', p / 'microscope_reflection.tga', p / 'microscope_roughness.tga')
    p = TARGET / 'LaboratoryCabinet/textures'
    packed('Cabinet_MetalSmooth', p / 'T_Laboratory_cabinet_metal_Metalic.jpeg', p / 'T_Laboratory_cabinet_metal_Roughness.jpeg')
    print('Prepared source models, credits and 1K URP masks.')

if __name__ == '__main__':
    main()
