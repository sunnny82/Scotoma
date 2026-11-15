"""Install the user's own licensed downloads; preserve the repository's Unity metadata."""
from pathlib import Path, PurePosixPath
import argparse
import stat
import tarfile
import zipfile


ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Unity/Scotoma_Project/Assets/ThirdParty"


def destination(base, name):
    relative = PurePosixPath(name)
    if relative.is_absolute() or ".." in relative.parts or ":" in name or "\\" in name:
        raise ValueError(f"Unsafe archive path: {name}")
    result = base.joinpath(*relative.parts)
    if not result.resolve().is_relative_to(base.resolve()):
        raise ValueError(f"Path escapes asset directory: {name}")
    return result


def install(path, contents):
    if path.exists():
        if path.read_bytes() != contents:
            raise FileExistsError(f"Existing file differs; left unchanged: {path}")
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(contents)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sources", type=Path, default=ROOT / "Temp/Imports/PolyHaven")
    args = parser.parse_args()
    litter = ASSETS / "AssetsFactory/FreeStreetLitterSampler"
    decals = ASSETS / "Taproot/FreeSurfaceDecals5Pack"
    with zipfile.ZipFile(args.sources / "freestreetlittersampler_fbx.zip") as archive:
        if sum(item.file_size for item in archive.infolist()) > 256 * 1024 * 1024:
            raise ValueError("Unexpectedly large litter archive")
        for item in archive.infolist():
            if item.is_dir():
                continue
            if stat.S_ISLNK(item.external_attr >> 16):
                raise ValueError("Archive symlink rejected")
            prefix = "FreeStreetLitterSampler-fbx/"
            if not item.filename.startswith(prefix):
                raise ValueError(f"Unexpected archive structure: {item.filename}")
            install(destination(litter, item.filename[len(prefix):]), archive.read(item))

    with tarfile.open(args.sources / "FreeSurfaceDecals5Pack.unitypackage", "r:gz") as archive:
        members = {member.name: member for member in archive.getmembers()}
        if sum(item.size for item in members.values()) > 128 * 1024 * 1024:
            raise ValueError("Unexpectedly large decal archive")
        for name, item in members.items():
            if not name.endswith("/pathname"):
                continue
            original = archive.extractfile(item).read().decode("utf-8-sig").strip()
            prefix = "Assets/FreeSurfaceDecals5Pack/"
            if not original.startswith(prefix):
                continue
            relative = original[len(prefix):]
            if not (relative.startswith("Textures/") or relative in ("README.txt", "LICENSE.txt")):
                continue
            entry = name.rsplit("/", 1)[0]
            source = members.get(entry + "/asset")
            if source is None:
                continue
            if not source.isfile():
                raise ValueError("Non-file asset rejected")
            path = destination(decals, relative)
            install(path, archive.extractfile(source).read())
            # Checked-in metadata includes the project's import settings and takes precedence.
            meta = path.with_name(path.name + ".meta")
            if not meta.exists() and entry + "/asset.meta" in members:
                install(meta, archive.extractfile(members[entry + "/asset.meta"]).read())
    print("Local source assets installed. In Unity, run Scotoma > Map > Prepare Detail Materials.")


if __name__ == "__main__":
    main()
