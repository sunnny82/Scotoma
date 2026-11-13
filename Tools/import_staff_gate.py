"""Install the checkpoint and lobby fixture subset from the user's local Fab ZIP.

After this, run Scotoma > Map > Prepare Lobby Staff Gate and
Prepare Lobby Amenities in Unity to rebuild the local derived textures.
Original licensed files remain local; tracked .meta files preserve scene references.
"""
from pathlib import Path
import zipfile

root = Path(__file__).resolve().parents[1]
archive = root / "Temp/Imports/Fab/rsg_ny_subway_station_gates_vending_fbx.zip"
destination = root / "Unity/Scotoma_Project/Assets/ThirdParty/RetroStyleGames/StaffGate"
destination.mkdir(parents=True, exist_ok=True)
groups = ("Turnstile", "Water_Vending", "Snack_Vending", "Information_Stand", "Help_Point")
names = {"Gates_And_Vending.fbx"} | {
    "MI_RSG_Subway_" + group + "_01_" + name + ".png"
    for group in groups
    for name in ("BaseColor", "Normal", "MetallicRoughness", "Occlusion", "Emissive")
}
names.discard("MI_RSG_Subway_Information_Stand_01_Occlusion.png")
with zipfile.ZipFile(archive) as zipped:
    entries = {Path(entry.filename).name: entry for entry in zipped.infolist() if Path(entry.filename).name in names}
    if set(entries) != names:
        raise ValueError("The archive does not contain the expected gate and lobby fixture files")
    for name, entry in entries.items():
        target = destination / name
        if not target.exists():
            target.write_bytes(zipped.read(entry))
print("Gate and lobby fixture sources installed. Prepare their URP materials in Unity.")
