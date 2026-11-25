#!/usr/bin/env python3
"""
Wave 1 Quality & Branding Setup:
- G3-02: Creates 5 differentiated URP Pipeline Assets (VeryLow..VeryHigh) in Assets/_Project/Settings/Quality/
         and wires all 6 tiers (0..5) in ProjectSettings/QualitySettings.asset + enables resizableWindow.
- G6-03: Configures ProjectSettings/ProjectSettings.asset with Scotoma Studio / SCOTOMA / v1.0.0 /
         Build 1 / App Icon / Studio Splash Screen.
"""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
UNITY = ROOT / "Unity" / "Scotoma_Project"
SETTINGS_DIR = UNITY / "Assets" / "_Project" / "Settings"
QUALITY_DIR = SETTINGS_DIR / "Quality"
PROJ_SETTINGS = UNITY / "ProjectSettings"

GUID_APP_ICON = "f1a2b3c4d5e64f708192a3b4c5d6e701"
GUID_SPLASH_LOGO = "f1a2b3c4d5e64f708192a3b4c5d6e702"
GUID_ULTRA_URP = "975c582e5b66f3443b4eadad26ec9cb4"

TIERS = [
    ("URP_0_VeryLow",  "a1000001c7b84e90a1b2c3d4e5f60000", {
        "m_SupportsHDR": "0", "m_MSAA": "1", "m_RenderScale": "0.75",
        "m_MainLightShadowmapResolution": "512", "m_AdditionalLightsPerObjectLimit": "2",
        "m_AdditionalLightShadowsSupported": "0", "m_AdditionalLightsShadowmapResolution": "512",
        "m_ShadowDistance": "18", "m_ShadowCascadeCount": "1",
        "m_SoftShadowsSupported": "0", "m_SoftShadowQuality": "1",
    }),
    ("URP_1_Low",      "a1000001c7b84e90a1b2c3d4e5f60001", {
        "m_SupportsHDR": "1", "m_MSAA": "1", "m_RenderScale": "0.85",
        "m_MainLightShadowmapResolution": "1024", "m_AdditionalLightsPerObjectLimit": "3",
        "m_AdditionalLightShadowsSupported": "0", "m_AdditionalLightsShadowmapResolution": "512",
        "m_ShadowDistance": "26", "m_ShadowCascadeCount": "1",
        "m_SoftShadowsSupported": "0", "m_SoftShadowQuality": "1",
    }),
    ("URP_2_Medium",   "a1000001c7b84e90a1b2c3d4e5f60002", {
        "m_SupportsHDR": "1", "m_MSAA": "2", "m_RenderScale": "0.95",
        "m_MainLightShadowmapResolution": "1024", "m_AdditionalLightsPerObjectLimit": "4",
        "m_AdditionalLightShadowsSupported": "0", "m_AdditionalLightsShadowmapResolution": "1024",
        "m_ShadowDistance": "36", "m_ShadowCascadeCount": "2",
        "m_SoftShadowsSupported": "1", "m_SoftShadowQuality": "1",
    }),
    ("URP_3_High",     "a1000001c7b84e90a1b2c3d4e5f60003", {
        "m_SupportsHDR": "1", "m_MSAA": "2", "m_RenderScale": "1",
        "m_MainLightShadowmapResolution": "2048", "m_AdditionalLightsPerObjectLimit": "4",
        "m_AdditionalLightShadowsSupported": "1", "m_AdditionalLightsShadowmapResolution": "1024",
        "m_ShadowDistance": "48", "m_ShadowCascadeCount": "2",
        "m_SoftShadowsSupported": "1", "m_SoftShadowQuality": "2",
    }),
    ("URP_4_VeryHigh", "a1000001c7b84e90a1b2c3d4e5f60004", {
        "m_SupportsHDR": "1", "m_MSAA": "4", "m_RenderScale": "1",
        "m_MainLightShadowmapResolution": "2048", "m_AdditionalLightsPerObjectLimit": "6",
        "m_AdditionalLightShadowsSupported": "1", "m_AdditionalLightsShadowmapResolution": "2048",
        "m_ShadowDistance": "65", "m_ShadowCascadeCount": "4",
        "m_SoftShadowsSupported": "1", "m_SoftShadowQuality": "2",
    }),
]


def set_yaml_field(text: str, key: str, value: str) -> str:
    pattern = rf"^([ \t]*{re.escape(key)}:).*$"
    replacement = rf"\1 {value}"
    new_text, count = re.subn(pattern, replacement, text, count=1, flags=re.MULTILINE)
    if count == 0:
        raise RuntimeError(f"Field '{key}' not found in YAML")
    return new_text


def write_folder_meta(folder_path: Path, guid: str):
    meta = folder_path.with_suffix(".meta") if folder_path.suffix else Path(str(folder_path) + ".meta")
    if not meta.exists():
        meta.write_text(f"""fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")


def generate_urp_quality_assets():
    base_urp_path = SETTINGS_DIR / "UniversalRenderPipelineAsset.asset"
    base_text = base_urp_path.read_text(encoding="utf-8")

    # Upgrade Ultra tier (level 5) slightly for true top-tier differentiation
    ultra_text = base_text
    for k, v in {
        "m_ShadowDistance": "85",
        "m_ShadowCascadeCount": "4",
        "m_SoftShadowsSupported": "1",
        "m_AdditionalLightShadowsSupported": "1",
        "m_AdditionalLightsPerObjectLimit": "8",
    }.items():
        ultra_text = set_yaml_field(ultra_text, k, v)
    base_urp_path.write_text(ultra_text, encoding="utf-8")

    QUALITY_DIR.mkdir(parents=True, exist_ok=True)
    write_folder_meta(QUALITY_DIR, "a1000001c7b84e90a1b2c3d4e5f69999")

    for name, guid, overrides in TIERS:
        t = set_yaml_field(base_text, "m_Name", name)
        for k, v in overrides.items():
            t = set_yaml_field(t, k, v)
        asset_path = QUALITY_DIR / f"{name}.asset"
        asset_path.write_text(t, encoding="utf-8")
        (QUALITY_DIR / f"{name}.asset.meta").write_text(f"""fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 11400000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")

    # Wire all 6 levels (0..5) in QualitySettings.asset
    qs_path = PROJ_SETTINGS / "QualitySettings.asset"
    qs_text = qs_path.read_text(encoding="utf-8")
    all_guids = [g for _, g, _ in TIERS] + [GUID_ULTRA_URP]

    idx = 0
    def replace_crp(match):
        nonlocal idx
        if idx < len(all_guids):
            g = all_guids[idx]
            idx += 1
            return f"    customRenderPipeline: {{fileID: 11400000, guid: {g}, type: 2}}"
        return match.group(0)

    qs_new, count = re.subn(r"^[ \t]*customRenderPipeline:.*$", replace_crp, qs_text, flags=re.MULTILINE)
    if count != 6:
        raise RuntimeError(f"Expected 6 customRenderPipeline entries in QualitySettings.asset, found {count}")
    qs_path.write_text(qs_new, encoding="utf-8")
    print(f"[G3-02] Created 5 URP quality assets and wired all 6 QualitySettings tiers (0..5).")


def update_project_settings():
    ps_path = PROJ_SETTINGS / "ProjectSettings.asset"
    ps = ps_path.read_text(encoding="utf-8")

    ps = set_yaml_field(ps, "companyName", "Scotoma Studio")
    ps = set_yaml_field(ps, "productName", "SCOTOMA")
    ps = set_yaml_field(ps, "bundleVersion", "1.0.0")
    ps = set_yaml_field(ps, "resizableWindow", "1")
    ps = set_yaml_field(ps, "m_SplashScreenBackgroundColor", "{r: 0.03137255, g: 0.043137256, b: 0.05490196, a: 1}")
    ps = set_yaml_field(ps, "m_ShowUnitySplashScreen", "1")
    ps = set_yaml_field(ps, "m_ShowUnitySplashLogo", "0")
    ps = set_yaml_field(ps, "m_SplashScreenDrawMode", "0")

    # Standalone buildNumber -> 1
    ps, bn_count = re.subn(r"(buildNumber:\r?\n[ \t]*Standalone:)\s*\d+", r"\1 1", ps, count=1)
    if bn_count != 1:
        raise RuntimeError("Could not update buildNumber.Standalone")

    # Splash screen logo entry
    splash_block = (
        "  m_SplashScreenLogos:\n"
        f"  - logo: {{fileID: 21300000, guid: {GUID_SPLASH_LOGO}, type: 3}}\n"
        "    duration: 2"
    )
    ps, sp_count = re.subn(r"^[ \t]*m_SplashScreenLogos:.*(?:\r?\n[ \t]+- .*|\r?\n[ \t]+duration:.*)*",
                           splash_block, ps, count=1, flags=re.MULTILINE)
    if sp_count != 1:
        raise RuntimeError("Could not update m_SplashScreenLogos")

    # Build target icons (Default "" + Standalone)
    icons_block = (
        "  m_BuildTargetIcons:\n"
        "  - m_BuildTarget: \n"
        "    m_Icons:\n"
        "    - serializedVersion: 2\n"
        f"      m_Icon: {{fileID: 2800000, guid: {GUID_APP_ICON}, type: 3}}\n"
        "      m_Width: 1024\n"
        "      m_Height: 1024\n"
        "      m_Kind: 0\n"
        "  - m_BuildTarget: Standalone\n"
        "    m_Icons:\n"
        "    - serializedVersion: 2\n"
        f"      m_Icon: {{fileID: 2800000, guid: {GUID_APP_ICON}, type: 3}}\n"
        "      m_Width: 1024\n"
        "      m_Height: 1024\n"
        "      m_Kind: 0"
    )
    ps, ic_count = re.subn(
        r"^[ \t]*m_BuildTargetIcons:\s*\[\]",
        icons_block, ps, count=1, flags=re.MULTILINE
    )
    if ic_count != 1:
        # Handle re-run if already populated
        ps, ic_count2 = re.subn(
            r"^[ \t]*m_BuildTargetIcons:.*?(?=^[ \t]*m_BuildTargetPlatformIcons:)",
            icons_block + "\n", ps, count=1, flags=re.MULTILINE | re.DOTALL
        )
        if ic_count2 != 1:
            raise RuntimeError("Could not update m_BuildTargetIcons")

    ps_path.write_text(ps, encoding="utf-8")

    # Ensure Branding folder meta exists
    write_folder_meta(UNITY / "Assets" / "_Project" / "UI" / "Branding", "f1a2b3c4d5e64f708192a3b4c5d6e700")
    write_folder_meta(UNITY / "Assets" / "_Project" / "Materials" / "Floor3" / "Textures", "72a0c5131ca1ef84a849804718820c00")
    print("[G6-03] Updated ProjectSettings.asset (Scotoma Studio / SCOTOMA / v1.0.0 / Build 1 / Icon / Splash / resizableWindow=1).")


if __name__ == "__main__":
    generate_urp_quality_assets()
    update_project_settings()
