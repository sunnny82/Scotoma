"""Install the five downloaded CC0 lobby assets without overwriting existing source files."""
from pathlib import Path, PurePosixPath
import stat
import zipfile

ROOT = Path(__file__).resolve().parents[1]
SOURCES = ROOT / "Temp/Imports/PolyHaven"
ASSETS = ROOT / "Unity/Scotoma_Project/Assets/ThirdParty"
PACKS = {
    "marble_01_2k.zip": "PolyHaven/marble_01",
    "potted_plant_01_1k.fbx.zip": "PolyHaven/potted_plant_01",
    "wall_clock_1k.fbx.zip": "PolyHaven/wall_clock",
    "Metal032_2K-JPG.zip": "AmbientCG/Metal032",
    "PaintedPlaster017_2K-JPG.zip": "AmbientCG/PaintedPlaster017",
}


def main():
    count = 0
    for name, target in PACKS.items():
        base = ASSETS / target
        with zipfile.ZipFile(SOURCES / name) as archive:
            if sum(item.file_size for item in archive.infolist()) > 256 * 1024 * 1024:
                raise ValueError("Unexpected archive size: " + name)
            for item in archive.infolist():
                if item.is_dir():
                    continue
                rel = PurePosixPath(item.filename)
                if rel.is_absolute() or ".." in rel.parts or ":" in item.filename or "\\" in item.filename:
                    raise ValueError("Unsafe archive path: " + item.filename)
                if stat.S_ISLNK(item.external_attr >> 16):
                    raise ValueError("Archive symlink rejected")
                # Unity uses the source FBX and PBR maps; DCC scene files are unnecessary.
                if rel.suffix.lower() not in {".fbx", ".png", ".jpg", ".exr", ".txt"}:
                    continue
                path = base.joinpath(*rel.parts)
                if not path.resolve().is_relative_to(base.resolve()):
                    raise ValueError("Archive escapes destination")
                content = archive.read(item)
                if path.exists():
                    if path.read_bytes() != content:
                        raise FileExistsError("Existing file differs: " + str(path))
                    continue
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(content)
                count += 1
    print(f"Installed {count} source files from five CC0 downloads.")


if __name__ == "__main__":
    main()
