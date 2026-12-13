#!/usr/bin/env python3
"""
SCOTOMA External Licensed Assets Manifest, Verifier, Packager & Clean-Clone Bootstrapper (G5-01).

Manages the 5 .gitignore-excluded third-party asset packs whose publisher licenses
(Unity Asset Store EULA / Fab Standard License) prohibit redistributing raw source files
in a public Git repository while keeping committed .meta GUIDs in sync:
  1. Assets/ThirdParty/AssetsFactory/FreeStreetLitterSampler
  2. Assets/ThirdParty/Taproot/FreeSurfaceDecals5Pack
  3. Assets/ThirdParty/RetroStyleGames/StaffGate
  4. Assets/ThirdParty/FactoryProps/ElectricalShield
  5. Assets/RetroStyleGames

Subcommands:
  generate-manifest   Scan local project and write Tools/external_assets_manifest.json (SHA-256 + GUIDs).
  verify              Verify all referenced (or --strict: all) external assets against the manifest.
  pack                Bundle external assets into a versioned .zip + .sha256 for private team/CI storage.
  restore             Restore external assets from local zip/dir or SCOTOMA_ASSET_BUNDLE_URL and verify.
  hydrate-ci-stubs    Generate minimal valid placeholders for missing ignored assets (ephemeral CI tests only).
"""

from __future__ import annotations

import argparse
import glob
import hashlib
import json
import os
import re
import shutil
import struct
import sys
import urllib.request
import zipfile
import zlib
from pathlib import Path
from typing import Dict, List, Set, Tuple

PACKS = [
    {
        "id": "free-street-litter-sampler",
        "name": "Free Street Litter Sampler (AssetsFactory)",
        "relativeRoot": "Assets/ThirdParty/AssetsFactory/FreeStreetLitterSampler",
        "license": "Fab Standard License (Non-Redistributable Source)",
        "source": "Fab / AssetsFactory",
    },
    {
        "id": "free-surface-decals-5pack",
        "name": "Free Surface Decals 5-Pack (Taproot)",
        "relativeRoot": "Assets/ThirdParty/Taproot/FreeSurfaceDecals5Pack",
        "license": "Publisher Free License (Non-Redistributable Source)",
        "source": "Fab / Taproot",
    },
    {
        "id": "staff-gate-retrostyle",
        "name": "Subway Amenities & Staff Gate (RetroStyleGames)",
        "relativeRoot": "Assets/ThirdParty/RetroStyleGames/StaffGate",
        "license": "Fab Standard License (Non-Redistributable Source)",
        "source": "Fab / RetroStyleGames",
    },
    {
        "id": "electrical-shield-factoryprops",
        "name": "Electrical Shield (FactoryProps)",
        "relativeRoot": "Assets/ThirdParty/FactoryProps/ElectricalShield",
        "license": "Unity Asset Store Standard EULA",
        "source": "Unity Asset Store / FactoryProps",
    },
    {
        "id": "gas-station-retrostyle",
        "name": "Gas & Dash / RetroStyleGames Store Props",
        "relativeRoot": "Assets/RetroStyleGames",
        "license": "Unity Asset Store Standard EULA",
        "source": "Unity Asset Store / RetroStyleGames",
    },
    {
        "id": "hospital-horror-pack-dnk",
        "name": "PBR - Hospital Horror Pack. Free (DNK_DEV)",
        "relativeRoot": "Assets/Dnk_Dev/HospitalHorrorPack",
        "license": "Unity Asset Store Standard EULA",
        "source": "Unity Asset Store / DNK_DEV (80117)",
    },
]

CI_STUB_MARKER_REL = "Assets/ThirdParty/.scotoma_ci_stubs.json"
MANIFEST_REL = "Tools/external_assets_manifest.json"
UNITY_SUBDIR = "Unity/Scotoma_Project"


def repo_root_from_script() -> Path:
    return Path(__file__).resolve().parent.parent


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def read_meta_guid(asset_path: Path) -> str:
    meta_path = Path(str(asset_path) + ".meta")
    if not meta_path.is_file():
        return ""
    txt = meta_path.read_text(encoding="utf-8", errors="ignore")
    m = re.search(r"^guid:\s*([0-9a-f]{32})", txt, re.M)
    return m.group(1) if m else ""


def collect_project_referenced_guids(unity_root: Path) -> Set[str]:
    referenced: Set[str] = set()
    proj_dir = unity_root / "Assets" / "_Project"
    exts = ("*.unity", "*.prefab", "*.mat", "*.asset", "*.controller", "*.anim")
    for ext in exts:
        for file_path in proj_dir.rglob(ext):
            try:
                txt = file_path.read_text(encoding="utf-8", errors="ignore")
            except OSError:
                continue
            for g in re.findall(r"guid:\s*([0-9a-f]{32})", txt):
                referenced.add(g)
    return referenced


def cmd_generate_manifest(repo_root: Path) -> int:
    unity_root = repo_root / UNITY_SUBDIR
    referenced_guids = collect_project_referenced_guids(unity_root)

    packs_out = []
    total_files = 0
    total_ref_files = 0
    total_bytes = 0

    for spec in PACKS:
        pack_dir = unity_root / spec["relativeRoot"]
        if not pack_dir.is_dir():
            print(f"[ERROR] Pack directory missing locally: {pack_dir}", file=sys.stderr)
            return 1

        entries = []
        pack_bytes = 0
        for p in sorted(pack_dir.rglob("*")):
            if not p.is_file() or p.name.endswith(".meta"):
                continue
            rel_unity = p.relative_to(unity_root).as_posix()
            size = p.stat().st_size
            guid = read_meta_guid(p)
            is_ref = bool(guid and guid in referenced_guids)
            entries.append(
                {
                    "path": rel_unity,
                    "size": size,
                    "sha256": sha256_file(p),
                    "guid": guid,
                    "referencedByProject": is_ref,
                }
            )
            pack_bytes += size
            total_files += 1
            if is_ref:
                total_ref_files += 1

        total_bytes += pack_bytes
        packs_out.append(
            {
                **spec,
                "fileCount": len(entries),
                "referencedCount": sum(1 for e in entries if e["referencedByProject"]),
                "totalBytes": pack_bytes,
                "files": entries,
            }
        )

    manifest = {
        "schemaVersion": 1,
        "unityProjectSubdir": UNITY_SUBDIR,
        "ciStubMarker": CI_STUB_MARKER_REL,
        "summary": {
            "packCount": len(packs_out),
            "totalFiles": total_files,
            "totalReferencedFiles": total_ref_files,
            "totalBytes": total_bytes,
        },
        "packs": packs_out,
    }

    out_path = repo_root / MANIFEST_REL
    out_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(
        f"[OK] Wrote {out_path} "
        f"(packs={len(packs_out)}, files={total_files}, referenced={total_ref_files}, size={total_bytes / (1024*1024):.2f} MB)"
    )
    return 0


def load_manifest(repo_root: Path) -> dict:
    manifest_path = repo_root / MANIFEST_REL
    if not manifest_path.is_file():
        raise FileNotFoundError(f"Manifest not found: {manifest_path}")
    return json.loads(manifest_path.read_text(encoding="utf-8"))


def cmd_verify(repo_root: Path, target_repo: Path, strict: bool, allow_ci_stubs: bool, skip_hash: bool) -> int:
    manifest = load_manifest(repo_root)
    unity_root = target_repo / manifest["unityProjectSubdir"]
    stub_marker = unity_root / manifest["ciStubMarker"]
    is_stubbed = stub_marker.is_file()

    if is_stubbed and not allow_ci_stubs:
        print(
            f"[FAIL] CI stub marker detected at {stub_marker}. "
            "Release builds require real licensed assets via: python Tools/scotoma_external_assets.py restore",
            file=sys.stderr,
        )
        return 2

    missing: List[str] = []
    mismatched: List[str] = []
    checked = 0

    for pack in manifest["packs"]:
        for entry in pack["files"]:
            if not strict and not entry["referencedByProject"]:
                continue
            checked += 1
            fp = unity_root / entry["path"]
            if not fp.is_file():
                missing.append(entry["path"])
                continue
            if not skip_hash and not is_stubbed:
                actual = sha256_file(fp)
                if actual != entry["sha256"]:
                    mismatched.append(entry["path"])

    if missing or mismatched:
        print(
            f"[FAIL] External asset verification failed (checked={checked}, missing={len(missing)}, hash_mismatch={len(mismatched)})",
            file=sys.stderr,
        )
        for m in missing[:10]:
            print(f"  MISSING: {m}", file=sys.stderr)
        for m in mismatched[:10]:
            print(f"  HASH_MISMATCH: {m}", file=sys.stderr)
        return 1

    mode_label = "CI_STUBS_ALLOWED" if is_stubbed else ("STRICT_SHA256" if strict else "REFERENCED_SHA256")
    print(f"[PASS] External assets verified ({mode_label}, checked={checked}, missing=0, mismatch=0)")
    return 0


def cmd_pack(repo_root: Path, output_zip: Path, referenced_only: bool) -> int:
    manifest = load_manifest(repo_root)
    unity_root = repo_root / manifest["unityProjectSubdir"]
    output_zip.parent.mkdir(parents=True, exist_ok=True)

    packed = 0
    with zipfile.ZipFile(output_zip, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for pack in manifest["packs"]:
            for entry in pack["files"]:
                if referenced_only and not entry["referencedByProject"]:
                    continue
                src = unity_root / entry["path"]
                if not src.is_file():
                    print(f"[ERROR] Missing source file while packing: {src}", file=sys.stderr)
                    return 1
                zf.write(src, arcname=entry["path"])
                packed += 1

    digest = sha256_file(output_zip)
    sha_sidecar = Path(str(output_zip) + ".sha256")
    sha_sidecar.write_text(f"{digest}  {output_zip.name}\n", encoding="utf-8")
    size_mb = output_zip.stat().st_size / (1024 * 1024)
    print(f"[OK] Packed {packed} files into {output_zip} ({size_mb:.2f} MB, sha256={digest[:16]}...)")
    return 0


def cmd_restore(repo_root: Path, target_repo: Path, source: str | None, verify_strict: bool) -> int:
    manifest = load_manifest(repo_root)
    unity_root = target_repo / manifest["unityProjectSubdir"]
    src_value = source or os.environ.get("SCOTOMA_ASSET_BUNDLE_URL") or os.environ.get("SCOTOMA_ASSET_BUNDLE_PATH")
    if not src_value:
        print(
            "[ERROR] No restore source given. Pass --source <zip|dir|url> or set SCOTOMA_ASSET_BUNDLE_URL / SCOTOMA_ASSET_BUNDLE_PATH.",
            file=sys.stderr,
        )
        return 1

    temp_zip: Path | None = None
    try:
        if src_value.startswith("http://") or src_value.startswith("https://"):
            req = urllib.request.Request(src_value)
            auth = os.environ.get("SCOTOMA_ASSET_BUNDLE_AUTH")
            if auth:
                req.add_header("Authorization", auth)
            temp_zip = target_repo / ".scotoma_bundle_download.zip"
            print(f"[INFO] Downloading external asset bundle from {src_value} ...")
            with urllib.request.urlopen(req, timeout=120) as resp, temp_zip.open("wb") as out_f:
                shutil.copyfileobj(resp, out_f)
            zip_path = temp_zip
            is_dir = False
        else:
            p = Path(src_value)
            if not p.exists():
                print(f"[ERROR] Restore source does not exist: {p}", file=sys.stderr)
                return 1
            zip_path = p
            is_dir = p.is_dir()

        restored = 0
        if is_dir:
            src_unity = zip_path / manifest["unityProjectSubdir"] if (zip_path / manifest["unityProjectSubdir"]).is_dir() else zip_path
            for pack in manifest["packs"]:
                for entry in pack["files"]:
                    src_file = src_unity / entry["path"]
                    if src_file.is_file():
                        dst_file = unity_root / entry["path"]
                        dst_file.parent.mkdir(parents=True, exist_ok=True)
                        shutil.copy2(src_file, dst_file)
                        restored += 1
        else:
            with zipfile.ZipFile(zip_path, "r") as zf:
                for member in zf.infolist():
                    if member.is_dir():
                        continue
                    rel = Path(member.filename)
                    if rel.is_absolute() or ".." in rel.parts:
                        raise ValueError(f"Unsafe zip entry path: {member.filename}")
                    dst = unity_root / rel
                    dst.parent.mkdir(parents=True, exist_ok=True)
                    with zf.open(member, "r") as src_stream, dst.open("wb") as dst_stream:
                        shutil.copyfileobj(src_stream, dst_stream)
                    restored += 1

        stub_marker = unity_root / manifest["ciStubMarker"]
        if stub_marker.is_file():
            stub_marker.unlink()

        print(f"[OK] Restored {restored} files into {unity_root}")
        return cmd_verify(repo_root, target_repo, strict=verify_strict, allow_ci_stubs=False, skip_hash=False)
    finally:
        if temp_zip is not None and temp_zip.is_file():
            temp_zip.unlink()


def make_minimal_png(width: int = 4, height: int = 4, rgba: Tuple[int, int, int, int] = (128, 128, 128, 255)) -> bytes:
    raw = b"".join(b"\x00" + bytes(rgba) * width for _ in range(height))

    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b"")


def make_minimal_tga(width: int = 4, height: int = 4) -> bytes:
    header = struct.pack("<BBBHHBHHHHBB", 0, 0, 2, 0, 0, 0, 0, 0, width, height, 32, 0x20)
    pixels = bytes([128, 128, 128, 255]) * (width * height)
    return header + pixels


def make_minimal_prefab() -> bytes:
    return (
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
        "--- !u!1 &100000\nGameObject:\n  m_Name: CI_Stub_Placeholder\n  m_Component:\n  - component: {fileID: 400000}\n  m_IsActive: 1\n"
        "--- !u!4 &400000\nTransform:\n  m_GameObject: {fileID: 100000}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n"
        "  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n"
    ).encode("utf-8")


def cmd_hydrate_ci_stubs(repo_root: Path, target_repo: Path) -> int:
    manifest = load_manifest(repo_root)
    unity_root = target_repo / manifest["unityProjectSubdir"]
    png_bytes = make_minimal_png()
    tga_bytes = make_minimal_tga()
    prefab_bytes = make_minimal_prefab()

    hydrated = 0
    for pack in manifest["packs"]:
        for entry in pack["files"]:
            if not entry["referencedByProject"]:
                continue
            dst = unity_root / entry["path"]
            if dst.is_file():
                continue
            dst.parent.mkdir(parents=True, exist_ok=True)
            ext = dst.suffix.lower()
            if ext == ".png":
                dst.write_bytes(png_bytes)
            elif ext == ".tga":
                dst.write_bytes(tga_bytes)
            elif ext == ".prefab":
                dst.write_bytes(prefab_bytes)
            elif ext == ".obj":
                dst.write_text("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n", encoding="utf-8")
            else:
                dst.write_bytes(b"SCOTOMA_CI_STUB_PLACEHOLDER\n")
            hydrated += 1

    stub_marker = unity_root / manifest["ciStubMarker"]
    stub_marker.parent.mkdir(parents=True, exist_ok=True)
    stub_marker.write_text(
        json.dumps(
            {
                "mode": "CI_STUBS",
                "hydratedCount": hydrated,
                "warning": "Temporary CI placeholders only. Release builds are blocked until real assets are restored.",
            },
            indent=2,
        )
        + "\n",
        encoding="utf-8",
    )
    print(f"[OK] Hydrated {hydrated} CI stub files (marker={stub_marker})")
    return cmd_verify(repo_root, target_repo, strict=False, allow_ci_stubs=True, skip_hash=True)


def main() -> int:
    parser = argparse.ArgumentParser(description="SCOTOMA external licensed assets tool (G5-01)")
    sub = parser.add_subparsers(dest="cmd", required=True)

    sub.add_parser("generate-manifest", help="Generate Tools/external_assets_manifest.json from local project")

    p_ver = sub.add_parser("verify", help="Verify external assets against manifest")
    p_ver.add_argument("--target", type=Path, default=None, help="Target repo root (default: current repo)")
    p_ver.add_argument("--strict", action="store_true", help="Verify ALL files in all 5 packs, not just referenced")
    p_ver.add_argument("--allow-ci-stubs", action="store_true", help="Allow CI stub marker (test-only mode)")
    p_ver.add_argument("--skip-hash", action="store_true", help="Check file presence only without SHA-256")

    p_pack = sub.add_parser("pack", help="Pack licensed external assets into a private zip + .sha256")
    p_pack.add_argument("--output", type=Path, required=True, help="Output .zip path")
    p_pack.add_argument("--referenced-only", action="store_true", help="Pack only _Project-referenced assets")

    p_res = sub.add_parser("restore", help="Restore external assets from zip/dir/URL and verify")
    p_res.add_argument("--source", type=str, default=None, help="Local .zip, directory, or HTTPS URL")
    p_res.add_argument("--target", type=Path, default=None, help="Target repo root (default: current repo)")
    p_res.add_argument("--strict", action="store_true", help="Verify ALL files after restore")

    p_stub = sub.add_parser("hydrate-ci-stubs", help="Hydrate minimal CI placeholder files for missing ignored assets")
    p_stub.add_argument("--target", type=Path, default=None, help="Target repo root (default: current repo)")

    args = parser.parse_args()
    root = repo_root_from_script()

    if args.cmd == "generate-manifest":
        return cmd_generate_manifest(root)
    if args.cmd == "verify":
        return cmd_verify(root, args.target or root, args.strict, args.allow_ci_stubs, args.skip_hash)
    if args.cmd == "pack":
        return cmd_pack(root, args.output, args.referenced_only)
    if args.cmd == "restore":
        return cmd_restore(root, args.target or root, args.source, args.strict)
    if args.cmd == "hydrate-ci-stubs":
        return cmd_hydrate_ci_stubs(root, args.target or root)
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
