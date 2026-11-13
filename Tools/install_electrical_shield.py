"""Install the user's licensed Electrical shield download, retaining tracked GUIDs.

Use --manifest-only after importing through Unity, then run Prepare Lobby Electrical Room.
For a fresh checkout, the default installs the source files directly under ThirdParty.
"""
import argparse
import os
from pathlib import Path
import tarfile

root = Path(__file__).resolve().parents[1]
project = root / "Unity/Scotoma_Project"
destination = project / "Assets/ThirdParty/FactoryProps/ElectricalShield"
parser = argparse.ArgumentParser()
parser.add_argument("--manifest-only", action="store_true")
parser.add_argument("--archive", type=Path)
args = parser.parse_args()
archive = args.archive or (Path(os.environ["APPDATA"]) / "Unity/Asset Store-5.x/Factory props/3D ModelsProps/Electrical shield.unitypackage")
with tarfile.open(archive, "r:gz") as package:
    members = {m.name: m for m in package.getmembers()}
    sources = []
    for member in package.getmembers():
        if not member.name.endswith("/pathname"):
            continue
        name = package.extractfile(member).read().decode("utf-8").splitlines()[0].rstrip("\x00")
        relative = Path(name)
        if relative.parts[0] != "Assets" or ".." in relative.parts:
            raise ValueError("Unexpected source path")
        sources.append(name)
        if args.manifest_only:
            continue
        target = destination.joinpath(*relative.parts[1:])
        asset_key = member.name.rsplit("/", 1)[0] + "/asset"
        meta_key = member.name.rsplit("/", 1)[0] + "/asset.meta"
        if asset_key in members:
            if (project / relative).exists() and not target.exists():
                raise RuntimeError("Already imported at its original path: use --manifest-only and Unity's Prepare menu.")
            target.parent.mkdir(parents=True, exist_ok=True)
            if not target.exists():
                target.write_bytes(package.extractfile(members[asset_key]).read())
        else:
            target.mkdir(parents=True, exist_ok=True)
        meta = Path(str(target) + ".meta")
        if meta_key in members and not meta.exists():
            meta.write_bytes(package.extractfile(members[meta_key]).read())
manifest = root / "Temp/ElectricalShieldPaths.txt"
manifest.parent.mkdir(parents=True, exist_ok=True)
manifest.write_text("\n".join(sorted(set(sources))), encoding="utf-8")
print(f"Electrical shield: {len(set(sources))} source entries; manifest ready.")
