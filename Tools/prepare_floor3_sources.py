"""Install the four user-downloaded Floor3 props without overwriting source files.

Run from the repository root; then use Scotoma > Floor3 > Prepare Room Assets.
CGTrader originals and its derived texture stay local under the publisher license.
"""
from __future__ import annotations

import io
from pathlib import Path
import stat
import zipfile

from PIL import Image, ImageOps

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Unity/Scotoma_Project/Assets"
IMPORTS = ROOT / "Temp/Imports"
PACKS = (
    ("Sketchfab/syringe.zip", "ThirdParty/Sketchfab/Syringe"),
    ("Sketchfab/hospital-stretcher.zip", "ThirdParty/Sketchfab/HospitalStretcher"),
    ("Sketchfab/kitchen-sink.zip", "ThirdParty/Sketchfab/KitchenSink"),
    ("CGTrader/MedicalTrolley/FBX.zip", "ThirdParty/CGTrader/MedicalTrolley"),
)
MODEL_FILES = {
    "ThirdParty/Sketchfab/Syringe": "source/syringefinal.fbx",
    "ThirdParty/Sketchfab/HospitalStretcher": "source/MacaTriangulate.fbx",
    "ThirdParty/Sketchfab/KitchenSink": "source/KitchenSink/KitchenSink.fbx",
    "ThirdParty/CGTrader/MedicalTrolley": "FBX/MedicalTrolley_LODS.fbx",
}
CREDITS = {
    "Syringe": ('"Syringe" by stfuaahil', "https://sketchfab.com/3d-models/syringe-324b3ed0026940808db353c8c6d7450e"),
    "HospitalStretcher": ('"Hospital Stretcher" by Gunnar Correa', "https://sketchfab.com/3d-models/hospital-stretcher-a74239ec0dfe454a906c339071855d87"),
    "KitchenSink": ('"Kitchen Sink" by HippoStance', "https://sketchfab.com/3d-models/kitchen-sink-504248ed68e3480a807aced6f002b2d5"),
}


def write_once(path: Path, data: bytes) -> None:
    if path.exists():
        if path.read_bytes() != data:
            if path.name == "CREDITS.txt" and path.read_text(encoding="utf-8").replace("\r\n", "\n") == data.decode("utf-8").replace("\r\n", "\n"):
                return
            raise ValueError(f"Existing source differs; refusing overwrite: {path}")
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)


def extract(raw: bytes, destination: Path, depth: int = 0) -> None:
    if depth > 2:
        raise ValueError("Unexpectedly deep nested ZIP")
    with zipfile.ZipFile(io.BytesIO(raw)) as archive:
        entries = archive.infolist()
        if len(entries) > 2000 or sum(e.file_size for e in entries) > 512 * 1024 * 1024:
            raise ValueError("Unexpected archive size")
        for entry in entries:
            path = (destination / entry.filename.replace("\\", "/")).resolve()
            if not path.is_relative_to(destination.resolve()) or stat.S_ISLNK(entry.external_attr >> 16):
                raise ValueError("Unsafe archive member")
            if entry.is_dir():
                continue
            data = archive.read(entry)
            write_once(path, data)
            if path.suffix.lower() == ".zip":
                extract(data, path.with_suffix(""), depth + 1)


def mask(name: str, roughness: Path, metallic: Path | None) -> None:
    rough = Image.open(roughness).convert("L")
    rough.thumbnail((1024, 1024), Image.Resampling.LANCZOS)
    metal = Image.open(metallic).convert("L").resize(rough.size, Image.Resampling.LANCZOS) if metallic else Image.new("L", rough.size, 0)
    zero = Image.new("L", rough.size, 0)
    packed = Image.merge("RGBA", (metal, zero, zero, ImageOps.invert(rough)))
    output = io.BytesIO()
    packed.save(output, format="PNG")
    path = ASSETS / f"_Project/Materials/Floor3/Textures/{name}_MetalSmooth.png"
    if path.exists():
        existing = Image.open(path).convert("RGBA")
        if existing.size == packed.size and existing.tobytes() == packed.tobytes():
            return
    write_once(path, output.getvalue())


def main() -> None:
    for source, target in PACKS:
        if not (IMPORTS / source).is_file() and not (ASSETS / target / MODEL_FILES[target]).is_file():
            raise FileNotFoundError(IMPORTS / source)
    for source, target in PACKS:
        if (IMPORTS / source).is_file():
            extract((IMPORTS / source).read_bytes(), ASSETS / target)
            print(f"Installed {target}")
        else:
            print(f"Using existing source {target}")
    for folder, (author, url) in CREDITS.items():
        credit = f"{author}\n{url}\nCreative Commons Attribution 4.0\nhttps://creativecommons.org/licenses/by/4.0/\nProject changes: URP materials, import texture limits, scale and placement.\n"
        write_once(ASSETS / f"ThirdParty/Sketchfab/{folder}/CREDITS.txt", credit.encode("utf-8"))
    sink = ASSETS / "ThirdParty/Sketchfab/KitchenSink/textures"
    mask("KitchenSink", sink / "KitchenSink_Roughness.png", sink / "KitchenSink_Metallic.png")
    cart = ASSETS / "ThirdParty/CGTrader/MedicalTrolley/FBX/Material"
    prefix = "TexSheet8_low_DefaultMaterial_"
    mask("MedicalTrolley", cart / (prefix + "Roughness.png"), cart / (prefix + "Metallic.png"))
    print("Prepared 1K URP metallic/smoothness masks. Source downloads remain intact.")


if __name__ == "__main__":
    main()
