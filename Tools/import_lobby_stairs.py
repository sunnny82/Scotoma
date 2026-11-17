"""Install the user's CC0 1K Poly Haven fire-escape download without overwriting sources."""
from pathlib import Path, PurePosixPath
import stat
import zipfile

ROOT = Path(__file__).resolve().parents[1]
ARCHIVE = ROOT / 'Temp/Imports/PolyHaven/modular_fire_escape_1k.fbx.zip'
TARGET = ROOT / 'Unity/Scotoma_Project/Assets/ThirdParty/PolyHaven/modular_fire_escape'


def main():
    installed = 0
    with zipfile.ZipFile(ARCHIVE) as archive:
        if sum(item.file_size for item in archive.infolist()) > 128 * 1024 * 1024:
            raise ValueError('Unexpected archive size')
        for item in archive.infolist():
            if item.is_dir():
                continue
            relative = PurePosixPath(item.filename)
            if relative.is_absolute() or '..' in relative.parts or ':' in item.filename or '\\' in item.filename:
                raise ValueError('Unsafe archive path')
            if stat.S_ISLNK(item.external_attr >> 16):
                raise ValueError('Archive symlink rejected')
            if relative.suffix.lower() not in {'.fbx', '.png', '.txt'}:
                continue
            destination = TARGET.joinpath(*relative.parts)
            if not destination.resolve().is_relative_to(TARGET.resolve()):
                raise ValueError('Destination outside source folder')
            content = archive.read(item)
            if destination.exists():
                if destination.read_bytes() != content:
                    raise FileExistsError(destination)
                continue
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(content)
            installed += 1
    print(f'Installed {installed} CC0 stair source files.')


if __name__ == '__main__':
    main()
