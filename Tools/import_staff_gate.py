"""Install only the gate FBX and its five textures from the user's local Fab ZIP.

After this, run Scotoma > Map > Prepare Lobby Staff Gate in Unity.
Original licensed files remain local; tracked .meta files preserve scene references.
"""
from pathlib import Path
import zipfile

root = Path(__file__).resolve().parents[1]
archive = root / "Temp/Imports/Fab/rsg_ny_subway_station_gates_vending_fbx.zip"
destination = root / "Unity/Scotoma_Project/Assets/ThirdParty/RetroStyleGames/StaffGate"
destination.mkdir(parents=True, exist_ok=True)
names = {"Gates_And_Vending.fbx"} | {
    "MI_RSG_Subway_Turnstile_01_" + name + ".png"
    for name in ("BaseColor", "Normal", "MetallicRoughness", "Occlusion", "Emissive")
}
with zipfile.ZipFile(archive) as zipped:
    entries = {Path(entry.filename).name: entry for entry in zipped.infolist() if Path(entry.filename).name in names}
    if set(entries) != names:
        raise ValueError("The archive does not contain the six expected gate files")
    for name, entry in entries.items():
        target = destination / name
        if not target.exists():
            target.write_bytes(zipped.read(entry))
print("Gate sources installed. Run Prepare Lobby Staff Gate in Unity.")
