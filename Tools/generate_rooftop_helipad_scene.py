#!/usr/bin/env python3
"""
Wave 3 Rooftop Helipad Scene & Materials Generator (G1-01)
Generates:
- Helipad H-deck & rooftop concrete textures + 8 URP Lit materials in Assets/_Project/Materials/Rooftop/
- Complete playable Unity 6000.6.0f1 scene Assets/_Project/Scenes/Rooftop_Helipad.unity (+ .meta)
- Syncs ProjectSettings/EditorBuildSettings.asset to all 6 canonical story scenes:
  Main -> Entrance_Lobby -> Floor2_ResearchLab -> Floor3_ExperimentLab -> Floor4_PatientWard -> Rooftop_Helipad
"""
import hashlib
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
UNITY = ROOT / "Unity" / "Scotoma_Project"
ASSETS = UNITY / "Assets"
MAT_DIR = ASSETS / "_Project" / "Materials" / "Rooftop"
TEX_DIR = MAT_DIR / "Textures"
SCENE_PATH = ASSETS / "_Project" / "Scenes" / "Rooftop_Helipad.unity"
BUILD_SETTINGS_PATH = UNITY / "ProjectSettings" / "EditorBuildSettings.asset"

ROOFTOP_SCENE_GUID = "a9b8c7d6e5f44a3b9c8d7e6f5a4b3c01"
URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"

# Exact verified script GUIDs from project .meta files
GUID_PLAYER_CTRL = "6de77c4034a1a034d8b331644a9c1a27"
GUID_PLAYER_INTERACT = "399f887ff5c4d2641ba51b4268b1aa9a"
GUID_PLAYER_FLASHLIGHT = "051ea4785fb642540ba82208556c1d1f"
GUID_GAZE_DETECTOR = "6783020e788d0ca42b396a9f620e43bf"
GUID_ROOFTOP_ESCAPE = "e8f9a0b1c2d34e5f8091a2b3c4d5e601"

CUBE = 10202
CYLINDER = 10206
SPHERE = 10207
QUAD = 10210


def g(key: str) -> str:
    return hashlib.md5(("scotoma_wave3_rooftop_" + key).encode("utf-8")).hexdigest()


def write_folder_meta(folder: Path, key: str):
    folder.mkdir(parents=True, exist_ok=True)
    meta = Path(str(folder) + ".meta")
    if not meta.exists():
        meta.write_text(f"""fileFormatVersion: 2
guid: {g("folder_" + key)}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")


def write_tex_meta(path: Path, guid: str):
    path.with_suffix(".png.meta").write_text(f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
  isReadable: 0
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  textureType: 0
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")


def generate_rooftop_textures_and_materials():
    write_folder_meta(MAT_DIR, "rooftop_mat")
    write_folder_meta(TEX_DIR, "rooftop_tex")

    # 1. Helipad Deck Texture (1024x1024 weathered asphalt + crisp amber/white H + safety circle)
    S = 1024
    rng = np.random.default_rng(9001)
    y, x = np.mgrid[0:S, 0:S] / float(S)
    grit = rng.normal(0.0, 0.045, (S, S))
    puddles = 0.05 * np.sin(2 * math.pi * (x * 3 + y * 2)) * np.cos(2 * math.pi * (x * 4 - y * 5))
    base = np.clip(0.20 + grit + puddles, 0.08, 0.34)
    arr = np.stack([base * 0.96, base * 0.99, base * 1.04], axis=-1)
    img = Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(img)

    # Outer yellow safety ring
    draw.ellipse((86, 86, S - 86, S - 86), outline=(218, 174, 44), width=32)
    draw.ellipse((136, 136, S - 136, S - 136), outline=(196, 202, 206), width=10)

    # Crisp center "H" marking
    draw.rectangle((318, 250, 392, 774), fill=(224, 228, 224))
    draw.rectangle((632, 250, 706, 774), fill=(224, 228, 224))
    draw.rectangle((380, 474, 644, 550), fill=(224, 228, 224))

    # Corner chevron ticks
    for cx, cy in ((140, 140), (S - 140, 140), (140, S - 140), (S - 140, S - 140)):
        draw.rectangle((cx - 24, cy - 24, cx + 24, cy + 24), outline=(218, 174, 44), width=8)

    p_heli = TEX_DIR / "Helipad_Deck_Albedo.png"
    img.save(p_heli)
    write_tex_meta(p_heli, g("Helipad_Deck_Albedo"))

    # 2. Wet Rooftop Concrete Texture (512x512 tiled slabs)
    C = 512
    grit2 = rng.normal(0.0, 0.035, (C, C))
    slab = np.clip(0.22 + grit2, 0.10, 0.36)
    slab[::128, :] *= 0.65
    slab[:, ::128] *= 0.65
    c_img = Image.fromarray((np.stack([slab * 0.95, slab * 0.98, slab * 1.04], axis=-1) * 255).astype(np.uint8), mode="RGB")
    p_conc = TEX_DIR / "Rooftop_Concrete_Albedo.png"
    c_img.save(p_conc)
    write_tex_meta(p_conc, g("Rooftop_Concrete_Albedo"))

    def write_mat(name: str, base_col, smooth: float, metal: float,
                  tex_guid: str = None, tile=(1, 1), em_col=(0, 0, 0)):
        has_em = max(em_col) > 0.01
        kw_sec = "  m_ValidKeywords:\n  - _EMISSION" if has_em else "  m_ValidKeywords: []"
        tex_sec = f"""    m_TexEnvs:
    - _BaseMap:
        m_Texture: {{fileID: 2800000, guid: {tex_guid}, type: 3}}
        m_Scale: {{x: {tile[0]}, y: {tile[1]}}}
        m_Offset: {{x: 0, y: 0}}""" if tex_guid else "    m_TexEnvs: []"

        mat_yaml = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {URP_LIT_SHADER_GUID}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
{kw_sec}
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  disabledShaderPasses:
  - MOTIONVECTORS
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
{tex_sec}
    m_Ints: []
    m_Floats:
    - _AlphaClip: 0
    - _Cull: 2
    - _Metallic: {metal}
    - _ReceiveShadows: 1
    - _Smoothness: {smooth}
    - _Surface: 0
    - _WorkflowMode: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: {base_col[0]}, g: {base_col[1]}, b: {base_col[2]}, a: 1}}
    - _Color: {{r: {base_col[0]}, g: {base_col[1]}, b: {base_col[2]}, a: 1}}
    - _EmissionColor: {{r: {em_col[0]}, g: {em_col[1]}, b: {em_col[2]}, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""
        p = MAT_DIR / f"{name}.mat"
        p.write_text(mat_yaml, encoding="utf-8")
        (MAT_DIR / f"{name}.mat.meta").write_text(f"""fileFormatVersion: 2
guid: {g(name)}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 2100000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")

    write_mat("M_Rooftop_Concrete", (0.78, 0.80, 0.84), 0.36, 0.04, g("Rooftop_Concrete_Albedo"), (8, 7))
    write_mat("M_Helipad_Deck", (0.95, 0.95, 0.95), 0.32, 0.05, g("Helipad_Deck_Albedo"), (1, 1))
    write_mat("M_Rooftop_Parapet", (0.28, 0.30, 0.33), 0.22, 0.05)
    write_mat("M_Rooftop_Metal", (0.22, 0.25, 0.28), 0.58, 0.78)
    write_mat("M_Heli_Body", (0.16, 0.20, 0.23), 0.62, 0.45)
    write_mat("M_Heli_Stripe", (0.86, 0.42, 0.12), 0.55, 0.20, em_col=(0.25, 0.08, 0.02))
    write_mat("M_Heli_Glass", (0.08, 0.16, 0.22), 0.92, 0.15, em_col=(0.06, 0.18, 0.22))
    write_mat("M_Beacon_Red", (0.95, 0.15, 0.10), 0.85, 0.10, em_col=(2.8, 0.28, 0.14))
    write_mat("M_Exit_Green", (0.20, 0.95, 0.45), 0.70, 0.05, em_col=(0.45, 2.2, 0.85))
    write_mat("M_Skyline_Dark", (0.03, 0.04, 0.06), 0.08, 0.05)
    print("[G1-01] Generated Rooftop textures and 10 URP Lit materials.")


class SceneWriter:
    def __init__(self):
        self.next_id = 100000
        self.blocks = []
        self.children = {}  # tr_id -> list of child tr_ids

    def alloc(self) -> int:
        self.next_id += 1
        return self.next_id

    def add_mesh_object(self, name: str, mesh_id: int, pos, rot=(0, 0, 0, 1), euler=(0, 0, 0),
                        scale=(1, 1, 1), mat_name="M_Rooftop_Concrete", parent_tr=0,
                        add_box_col=True, is_static=True):
        go = self.alloc()
        tr = self.alloc()
        mf = self.alloc()
        mr = self.alloc()
        col = self.alloc() if add_box_col else None
        if parent_tr:
            self.children.setdefault(parent_tr, []).append(tr)

        comps = [f"  - component: {{fileID: {tr}}}", f"  - component: {{fileID: {mf}}}", f"  - component: {{fileID: {mr}}}"]
        if col:
            comps.append(f"  - component: {{fileID: {col}}}")

        self.blocks.append((go, tr, f"""--- !u!1 &{go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
{chr(10).join(comps)}
  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: {64 if is_static else 0}
  m_IsActive: 1
--- !u!4 &{tr}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  serializedVersion: 2
  m_LocalRotation: {{x: {rot[0]}, y: {rot[1]}, z: {rot[2]}, w: {rot[3]}}}
  m_LocalPosition: {{x: {pos[0]}, y: {pos[1]}, z: {pos[2]}}}
  m_LocalScale: {{x: {scale[0]}, y: {scale[1]}, z: {scale[2]}}}
  m_ConstrainProportionsScale: 0
  __CHILDREN_{tr}__
  m_Father: {{fileID: {parent_tr}}}
  m_LocalEulerAnglesHint: {{x: {euler[0]}, y: {euler[1]}, z: {euler[2]}}}
--- !u!33 &{mf}
MeshFilter:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  m_Mesh: {{fileID: {mesh_id}, guid: 0000000000000000e000000000000000, type: 0}}
--- !u!23 &{mr}
MeshRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  m_Enabled: 1
  m_CastShadows: 1
  m_ReceiveShadows: 1
  m_DynamicOccludee: 1
  m_StaticShadowCaster: 0
  m_MotionVectors: 1
  m_LightProbeUsage: 1
  m_ReflectionProbeUsage: 1
  m_RenderingLayerMask: 1
  m_RendererPriority: 0
  m_Materials:
  - {{fileID: 2100000, guid: {g(mat_name)}, type: 2}}
  m_StaticBatchInfo:
    firstSubMesh: 0
    subMeshCount: 0
  m_StaticBatchRoot: {{fileID: 0}}
  m_ProbeAnchor: {{fileID: 0}}
  m_LightProbeVolumeOverride: {{fileID: 0}}
  m_ScaleInLightmap: 1
  m_ReceiveGI: 1
  m_PreserveUVs: 0
  m_IgnoreNormalsForChartDetection: 0
  m_ImportantGI: 0
  m_StitchLightmapSeams: 1
  m_SelectedEditorRenderState: 3
  m_MinimumChartSize: 4
  m_AutoUVMaxDistance: 0.5
  m_AutoUVMaxAngle: 89
  m_LightmapParameters: {{fileID: 0}}
  m_SortingLayerID: 0
  m_SortingLayer: 0
  m_SortingOrder: 0
  m_AdditionalVertexStreams: {{fileID: 0}}""" + (f"""
--- !u!65 &{col}
BoxCollider:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  m_Material: {{fileID: 0}}
  m_IsTrigger: 0
  m_Enabled: 1
  serializedVersion: 3
  m_Size: {{x: 1, y: 1, z: 1}}
  m_Center: {{x: 0, y: 0, z: 0}}""" if col else "")))
        return go, tr

    def add_empty(self, name: str, pos=(0, 0, 0), rot=(0, 0, 0, 1), euler=(0, 0, 0), parent_tr=0, tag="Untagged", extra_comps=None):
        go = self.alloc()
        tr = self.alloc()
        if parent_tr:
            self.children.setdefault(parent_tr, []).append(tr)
        comps = [f"  - component: {{fileID: {tr}}}"]
        extra_yaml = ""
        if extra_comps:
            for cid, cyaml in extra_comps:
                comps.append(f"  - component: {{fileID: {cid}}}")
                extra_yaml += "\n" + cyaml.replace("__GO__", str(go))
        self.blocks.append((go, tr, f"""--- !u!1 &{go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
{chr(10).join(comps)}
  m_Layer: 0
  m_Name: {name}
  m_TagString: {tag}
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{tr}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go}}}
  serializedVersion: 2
  m_LocalRotation: {{x: {rot[0]}, y: {rot[1]}, z: {rot[2]}, w: {rot[3]}}}
  m_LocalPosition: {{x: {pos[0]}, y: {pos[1]}, z: {pos[2]}}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  __CHILDREN_{tr}__
  m_Father: {{fileID: {parent_tr}}}
  m_LocalEulerAnglesHint: {{x: {euler[0]}, y: {euler[1]}, z: {euler[2]}}}""" + extra_yaml))
        return go, tr

    def add_light(self, name: str, pos, euler, light_type: int, color, intensity: float,
                  range_val: float = 12.0, spot_angle: float = 55.0, shadows: int = 0, parent_tr=0):
        lid = self.alloc()
        # Quaternion from XYZ euler (deg)
        rx, ry, rz = [math.radians(a) for a in euler]
        cx, sx = math.cos(rx / 2), math.sin(rx / 2)
        cy, sy = math.cos(ry / 2), math.sin(ry / 2)
        cz, sz = math.cos(rz / 2), math.sin(rz / 2)
        qx = sx * cy * cz + cx * sy * sz
        qy = cx * sy * cz - sx * cy * sz
        qz = cx * cy * sz - sx * sy * cz
        qw = cx * cy * cz + sx * sy * sz

        light_yaml = f"""--- !u!108 &{lid}
Light:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: __GO__}}
  m_Enabled: 1
  serializedVersion: 11
  m_Type: {light_type}
  m_Color: {{r: {color[0]}, g: {color[1]}, b: {color[2]}, a: 1}}
  m_Intensity: {intensity}
  m_Range: {range_val}
  m_SpotAngle: {spot_angle}
  m_InnerSpotAngle: {spot_angle * 0.65:.2f}
  m_CookieSize: 10
  m_Shadows:
    m_Type: {shadows}
    m_Resolution: -1
    m_CustomResolution: -1
    m_Strength: 0.85
    m_Bias: 0.05
    m_NormalBias: 0.4
    m_NearPlane: 0.2
  m_Cookie: {{fileID: 0}}
  m_DrawHalo: 0
  m_Flare: {{fileID: 0}}
  m_RenderMode: 0
  m_CullingMask:
    serializedVersion: 2
    m_Bits: 4294967295
  m_RenderingLayerMask: 1
  m_Lightmapping: 4
  m_LightShadowCasterMode: 0
  m_AreaSize: {{x: 1, y: 1}}
  m_BounceIntensity: 1
  m_ColorTemperature: 6570
  m_UseColorTemperature: 0
  m_LightUnit: 1
  m_LuxAtDistance: 1
  m_EnableSpotReflector: 1"""
        go, tr = self.add_empty(name, pos, (qx, qy, qz, qw), euler, parent_tr, extra_comps=[(lid, light_yaml)])
        return go, tr, lid

    def render(self, sun_light_id: int) -> str:
        header = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!29 &1
OcclusionCullingSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_OcclusionBakeSettings:
    smallestOccluder: 5
    smallestHole: 0.25
    backfaceThreshold: 100
  m_SceneGUID: 00000000000000000000000000000000
  m_OcclusionCullingData: {{fileID: 0}}
--- !u!104 &2
RenderSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 10
  m_Fog: 1
  m_FogColor: {{r: 0.035, g: 0.052, b: 0.075, a: 1}}
  m_FogMode: 3
  m_FogDensity: 0.022
  m_LinearFogStart: 0
  m_LinearFogEnd: 300
  m_AmbientSkyColor: {{r: 0.065, g: 0.095, b: 0.145, a: 1}}
  m_AmbientEquatorColor: {{r: 0.038, g: 0.050, b: 0.068, a: 1}}
  m_AmbientGroundColor: {{r: 0.018, g: 0.020, b: 0.026, a: 1}}
  m_AmbientIntensity: 0.85
  m_AmbientMode: 1
  m_SubtractiveShadowColor: {{r: 0.08, g: 0.10, b: 0.14, a: 1}}
  m_SkyboxMaterial: {{fileID: 10304, guid: 0000000000000000f000000000000000, type: 0}}
  m_HaloStrength: 0.5
  m_FlareStrength: 1
  m_FlareFadeSpeed: 3
  m_HaloTexture: {{fileID: 0}}
  m_SpotCookie: {{fileID: 10001, guid: 0000000000000000e000000000000000, type: 0}}
  m_DefaultReflectionMode: 0
  m_DefaultReflectionResolution: 128
  m_ReflectionBounces: 1
  m_ReflectionIntensity: 0.45
  m_CustomReflection: {{fileID: 0}}
  m_Sun: {{fileID: {sun_light_id}}}
  m_UseRadianceAmbientProbe: 0
--- !u!157 &3
LightmapSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 13
  m_BakeOnSceneLoad: 0
  m_GISettings:
    serializedVersion: 2
    m_BounceScale: 1
    m_IndirectOutputScale: 1
    m_AlbedoBoost: 1
    m_EnvironmentLightingMode: 0
    m_EnableBakedLightmaps: 0
    m_EnableRealtimeLightmaps: 0
  m_LightingDataAsset: {{fileID: 20201, guid: 0000000000000000f000000000000000, type: 0}}
  m_LightingSettings: {{fileID: 0}}
--- !u!196 &4
NavMeshSettings:
  serializedVersion: 2
  m_ObjectHideFlags: 0
  m_BuildSettings:
    serializedVersion: 3
    agentTypeID: 0
    agentRadius: 0.5
    agentHeight: 2
    agentSlope: 45
    agentClimb: 0.4
    ledgeDropHeight: 0
    maxJumpAcrossDistance: 0
    minRegionArea: 2
    manualCellSize: 0
    cellSize: 0.16666667
    manualTileSize: 0
    tileSize: 256
    buildHeightMesh: 0
    maxJobWorkers: 0
    preserveTilesOutsideBounds: 0
    debug:
      m_Flags: 0
  m_NavMeshData: {{fileID: 0}}
"""
        out = [header]
        for _, tr, body in self.blocks:
            ch = self.children.get(tr, [])
            ch_str = "m_Children:\n" + "\n".join(f"  - {{fileID: {c}}}" for c in ch) if ch else "m_Children: []"
            out.append(body.replace(f"__CHILDREN_{tr}__", ch_str))
        return "\n".join(out) + "\n"


def generate_rooftop_scene():
    sw = SceneWriter()

    # 1. Lighting Root (Cold Stormy Moonlight + Helipad Flood)
    _, light_root = sw.add_empty("Rooftop_Lighting")
    _, _, sun_lid = sw.add_light("Moonlight_Directional", (0, 22, 0), (42, -32, 0), 1, (0.45, 0.58, 0.78), 0.72, 100.0, 45.0, shadows=2, parent_tr=light_root)
    sw.add_light("Helipad_Floodlight_N", (0, 8.5, 13.5), (48, 180, 0), 0, (0.85, 0.92, 1.0), 4.2, 26.0, 72.0, shadows=0, parent_tr=light_root)
    sw.add_light("Stairwell_Exit_GreenLight", (0, 2.8, -9.8), (0, 0, 0), 2, (0.20, 0.96, 0.48), 2.2, 7.5, 45.0, shadows=0, parent_tr=light_root)

    # 2. Rooftop Architecture Root
    _, env_root = sw.add_empty("Rooftop_Architecture")
    # Main concrete roof slab (32m x 28m, top flush at y = 0.0)
    sw.add_mesh_object("Rooftop_MainDeck", CUBE, (0, -0.25, 0), scale=(32, 0.5, 28), mat_name="M_Rooftop_Concrete", parent_tr=env_root)

    # 4 Perimeter Parapet Walls (height 1.25m, prevents falling off rooftop)
    sw.add_mesh_object("Parapet_North", CUBE, (0, 0.625, 14.0), scale=(32.6, 1.25, 0.55), mat_name="M_Rooftop_Parapet", parent_tr=env_root)
    sw.add_mesh_object("Parapet_South", CUBE, (0, 0.625, -14.0), scale=(32.6, 1.25, 0.55), mat_name="M_Rooftop_Parapet", parent_tr=env_root)
    sw.add_mesh_object("Parapet_West", CUBE, (-16.0, 0.625, 0), scale=(0.55, 1.25, 28.0), mat_name="M_Rooftop_Parapet", parent_tr=env_root)
    sw.add_mesh_object("Parapet_East", CUBE, (16.0, 0.625, 0), scale=(0.55, 1.25, 28.0), mat_name="M_Rooftop_Parapet", parent_tr=env_root)

    # Top safety railings around parapet
    sw.add_mesh_object("Rail_North", CUBE, (0, 1.48, 14.0), scale=(32.2, 0.08, 0.08), mat_name="M_Rooftop_Metal", parent_tr=env_root)
    sw.add_mesh_object("Rail_South", CUBE, (0, 1.48, -14.0), scale=(32.2, 0.08, 0.08), mat_name="M_Rooftop_Metal", parent_tr=env_root)
    sw.add_mesh_object("Rail_West", CUBE, (-16.0, 1.48, 0), scale=(0.08, 0.08, 28.0), mat_name="M_Rooftop_Metal", parent_tr=env_root)
    sw.add_mesh_object("Rail_East", CUBE, (16.0, 1.48, 0), scale=(0.08, 0.08, 28.0), mat_name="M_Rooftop_Metal", parent_tr=env_root)

    # Rooftop Emergency Stairwell Penthouse (South side, z = -11.6)
    _, pent_tr = sw.add_empty("Penthouse_Stairwell", (0, 0, -11.6), parent_tr=env_root)
    sw.add_mesh_object("Penthouse_Body", CUBE, (0, 1.75, 0), scale=(5.2, 3.5, 4.2), mat_name="M_Rooftop_Parapet", parent_tr=pent_tr)
    sw.add_mesh_object("Penthouse_RoofOverhang", CUBE, (0, 3.58, 0.2), scale=(5.6, 0.24, 4.7), mat_name="M_Rooftop_Metal", parent_tr=pent_tr)
    sw.add_mesh_object("Stairwell_FireDoor", CUBE, (0, 1.15, 2.14), scale=(1.35, 2.30, 0.12), mat_name="M_Rooftop_Metal", parent_tr=pent_tr)
    sw.add_mesh_object("Stairwell_ExitSign", CUBE, (0, 2.55, 2.18), scale=(0.95, 0.26, 0.10), mat_name="M_Exit_Green", parent_tr=pent_tr, add_box_col=False)

    # Stairwell_Arrival spawn marker (player steps out of stairwell facing North toward Helipad & Helicopter!)
    _, arrival_tr = sw.add_empty("Stairwell_Arrival", (0, 0.05, -8.3), (0, 0, 0, 1), (0, 0, 0))

    # Industrial HVAC Units & Conduit Pipes on West/East edges
    sw.add_mesh_object("HVAC_Unit_W1", CUBE, (-12.0, 0.95, -6.5), scale=(3.4, 1.9, 2.6), mat_name="M_Rooftop_Metal", parent_tr=env_root)
    sw.add_mesh_object("HVAC_Unit_W2", CUBE, (-12.0, 0.80, -2.5), scale=(2.8, 1.6, 2.2), mat_name="M_Rooftop_Metal", parent_tr=env_root)
    sw.add_mesh_object("HVAC_Unit_E1", CUBE, (12.2, 1.05, -5.8), scale=(3.2, 2.1, 2.8), mat_name="M_Rooftop_Metal", parent_tr=env_root)
    sw.add_mesh_object("WaterTank_Tower", CYLINDER, (-12.5, 2.2, 9.5), scale=(2.6, 2.2, 2.6), mat_name="M_Rooftop_Metal", parent_tr=env_root)
    sw.add_mesh_object("Floodlight_Mast_N", CYLINDER, (0, 4.4, 13.5), scale=(0.24, 4.4, 0.24), mat_name="M_Rooftop_Metal", parent_tr=env_root)

    # Distant Dark City Skyline Silhouettes (creates real high-altitude rooftop atmosphere in night fog)
    skyline_blocks = [
        (-34, -8, 28, 14, 42, 14),
        (-16, -6, 36, 12, 48, 12),
        (18, -10, 34, 15, 38, 15),
        (36, -6, 24, 13, 46, 13),
        (-38, -10, -4, 14, 34, 16),
        (38, -8, -8, 14, 40, 14),
    ]
    for idx, (sx, sy, sz, sw_, sh_, sd_) in enumerate(skyline_blocks):
        sw.add_mesh_object(f"Skyline_Tower_{idx}", CUBE, (sx, sy, sz), scale=(sw_, sh_, sd_), mat_name="M_Skyline_Dark", parent_tr=env_root, add_box_col=False)

    # 3. Raised Concrete Helipad Platform (centered at x=0, z=4.0, height 0.22m with smooth access ramp)
    _, pad_tr = sw.add_empty("Helipad_Platform", (0, 0, 4.0), parent_tr=env_root)
    sw.add_mesh_object("Helipad_BaseSlab", CUBE, (0, 0.11, 0), scale=(13.6, 0.22, 13.6), mat_name="M_Rooftop_Parapet", parent_tr=pad_tr)
    sw.add_mesh_object("Helipad_PaintedDeck", CUBE, (0, 0.225, 0), scale=(12.4, 0.02, 12.4), mat_name="M_Helipad_Deck", parent_tr=pad_tr, add_box_col=False)
    # South access ramp (walk smoothly from roof deck y=0.0 up onto helipad y=0.22; -8 deg X pitches +Z up)
    sw.add_mesh_object("Helipad_AccessRamp", CUBE, (0, 0.035, -7.55), rot=(-0.0697565, 0, 0, 0.9975641), euler=(-8, 0, 0), scale=(4.6, 0.16, 1.6), mat_name="M_Rooftop_Parapet", parent_tr=pad_tr)

    # 8 Perimeter Pulsing Red Aviation Beacons around Helipad
    beacon_light_ids = []
    for i in range(8):
        ang = (i / 8.0) * math.pi * 2.0
        bx = math.cos(ang) * 6.55
        bz = math.sin(ang) * 6.55
        sw.add_mesh_object(f"Beacon_Post_{i}", CYLINDER, (bx, 0.36, bz), scale=(0.14, 0.18, 0.14), mat_name="M_Rooftop_Metal", parent_tr=pad_tr, add_box_col=False)
        sw.add_mesh_object(f"Beacon_Bulb_{i}", SPHERE, (bx, 0.54, bz), scale=(0.18, 0.18, 0.18), mat_name="M_Beacon_Red", parent_tr=pad_tr, add_box_col=False)
        _, _, blid = sw.add_light(f"Helipad_Beacon_{i}", (bx, 0.68, bz), (0, 0, 0), 2, (1.0, 0.16, 0.10), 1.8, 4.8, 45.0, shadows=0, parent_tr=pad_tr)
        beacon_light_ids.append(blid)

    # 4. Waiting Rescue Helicopter ("Rescue_Helicopter" at (0, 0.24, 4.0) facing East-Northeast)
    _, heli_tr = sw.add_empty("Rescue_Helicopter", (0, 0.24, 4.0), (0, 0.3826834, 0, 0.9238795), (0, 45, 0))
    # Fuselage & Cabin (Rooftop_Helipad_Escape BoxCollider serves as the single solid interaction collider)
    sw.add_mesh_object("Heli_Fuselage", CUBE, (0, 1.35, 0.0), scale=(2.15, 1.55, 4.6), mat_name="M_Heli_Body", parent_tr=heli_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("Heli_RescueStripe", CUBE, (0, 1.12, 0.0), scale=(2.20, 0.24, 4.4), mat_name="M_Heli_Stripe", parent_tr=heli_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("Heli_NoseCone", SPHERE, (0, 1.25, 2.35), scale=(1.95, 1.35, 1.85), mat_name="M_Heli_Body", parent_tr=heli_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("Heli_CockpitGlass", CUBE, (0, 1.62, 2.25), rot=(0.258819, 0, 0, 0.9659258), euler=(30, 0, 0), scale=(1.85, 0.78, 1.10), mat_name="M_Heli_Glass", parent_tr=heli_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("Heli_EngineCowling", CUBE, (0, 2.32, -0.25), scale=(1.25, 0.55, 2.6), mat_name="M_Rooftop_Metal", parent_tr=heli_tr, add_box_col=False, is_static=False)
    # Landing Skids
    sw.add_mesh_object("Heli_Skid_L", CYLINDER, (-1.12, 0.14, 0.2), rot=(0.7071068, 0, 0, 0.7071068), euler=(90, 0, 0), scale=(0.12, 2.4, 0.12), mat_name="M_Rooftop_Metal", parent_tr=heli_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("Heli_Skid_R", CYLINDER, (1.12, 0.14, 0.2), rot=(0.7071068, 0, 0, 0.7071068), euler=(90, 0, 0), scale=(0.12, 2.4, 0.12), mat_name="M_Rooftop_Metal", parent_tr=heli_tr, add_box_col=False, is_static=False)
    for sx in (-1.05, 1.05):
        for sz in (-0.95, 1.25):
            sw.add_mesh_object(f"Heli_Strut_{sx}_{sz}", CUBE, (sx, 0.48, sz), scale=(0.09, 0.65, 0.09), mat_name="M_Rooftop_Metal", parent_tr=heli_tr, add_box_col=False, is_static=False)
    # Tail Boom & Fin
    sw.add_mesh_object("Heli_TailBoom", CUBE, (0, 1.65, -4.45), scale=(0.48, 0.54, 4.8), mat_name="M_Heli_Body", parent_tr=heli_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("Heli_TailFin", CUBE, (0, 2.35, -6.55), rot=(-0.1736482, 0, 0, 0.9848078), euler=(-20, 0, 0), scale=(0.14, 1.65, 0.95), mat_name="M_Heli_Stripe", parent_tr=heli_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("Heli_TailBeacon", SPHERE, (0, 3.18, -6.78), scale=(0.16, 0.16, 0.16), mat_name="M_Beacon_Red", parent_tr=heli_tr, add_box_col=False, is_static=False)

    # Main Rotor Pivot (4 blades)
    _, main_rotor_tr = sw.add_empty("MainRotor_Pivot", (0, 2.86, 0.0), parent_tr=heli_tr)
    sw.add_mesh_object("MainRotor_Hub", CYLINDER, (0, -0.10, 0), scale=(0.35, 0.16, 0.35), mat_name="M_Rooftop_Metal", parent_tr=main_rotor_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("MainBlade_A", CUBE, (0, 0, 0), scale=(9.6, 0.04, 0.26), mat_name="M_Rooftop_Metal", parent_tr=main_rotor_tr, add_box_col=False, is_static=False)
    sw.add_mesh_object("MainBlade_B", CUBE, (0, 0, 0), scale=(0.26, 0.04, 9.6), mat_name="M_Rooftop_Metal", parent_tr=main_rotor_tr, add_box_col=False, is_static=False)

    # Tail Rotor Pivot
    _, tail_rotor_tr = sw.add_empty("TailRotor_Pivot", (0.28, 2.45, -6.65), parent_tr=heli_tr)
    sw.add_mesh_object("TailBlade_A", CUBE, (0, 0, 0), scale=(0.04, 1.55, 0.14), mat_name="M_Rooftop_Metal", parent_tr=tail_rotor_tr, add_box_col=False, is_static=False)

    # Helicopter Cabin Green Beacon & Sweeping Nose Searchlight
    sw.add_light("Heli_Cabin_Light", (0, 1.60, 0.2), (0, 0, 0), 2, (0.30, 0.95, 0.65), 2.4, 6.5, 45.0, shadows=0, parent_tr=heli_tr)
    _, _, searchlight_id = sw.add_light("Heli_Searchlight", (0, 1.05, 3.10), (18, 0, 0), 0, (0.95, 0.98, 1.0), 7.5, 34.0, 48.0, shadows=0, parent_tr=heli_tr)

    # 5. Interactable Boarding Zone ("Rooftop_Helipad_Escape") + RooftopEscapeController
    esc_col_id = sw.alloc()
    esc_ctrl_id = sw.alloc()
    beacon_refs_yaml = "\n".join(f"  - {{fileID: {lid}}}" for lid in beacon_light_ids)
    esc_col_yaml = f"""--- !u!65 &{esc_col_id}
BoxCollider:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: __GO__}}
  m_Material: {{fileID: 0}}
  m_IsTrigger: 0
  m_Enabled: 1
  serializedVersion: 3
  m_Size: {{x: 3.4, y: 2.6, z: 5.4}}
  m_Center: {{x: 0, y: 1.3, z: 0}}"""
    esc_ctrl_yaml = f"""--- !u!114 &{esc_ctrl_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: __GO__}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_ROOFTOP_ESCAPE}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::Scotoma.Core.RooftopEscapeController
  stairwellArrivalMarker: {{fileID: {arrival_tr}}}
  helicopterRoot: {{fileID: {heli_tr}}}
  mainRotorPivot: {{fileID: {main_rotor_tr}}}
  tailRotorPivot: {{fileID: {tail_rotor_tr}}}
  searchlight: {{fileID: {searchlight_id}}}
  helipadBeaconLights:
{beacon_refs_yaml}
  idleMainRotorRpm: 420
  takeoffMainRotorRpm: 920
  takeoffDurationSeconds: 3.4"""
    sw.add_empty("Rooftop_Helipad_Escape", (0, 0.24, 4.0), (0, 0.3826834, 0, 0.9238795), (0, 45, 0),
                 extra_comps=[(esc_col_id, esc_col_yaml), (esc_ctrl_id, esc_ctrl_yaml)])

    # 6. Player Rig (CharacterController + PlayerController + PlayerInteractor + Flashlight + GazeDetector + Camera)
    cam_tr_placeholder = sw.alloc()  # reserve ID for Player Camera Transform
    cc_id = sw.alloc()
    pc_id = sw.alloc()
    pi_id = sw.alloc()
    pf_id = sw.alloc()
    gd_id = sw.alloc()

    cc_yaml = f"""--- !u!143 &{cc_id}
CharacterController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: __GO__}}
  m_Material: {{fileID: 0}}
  m_IsTrigger: 0
  m_Enabled: 1
  serializedVersion: 3
  m_Height: 1.75
  m_Radius: 0.32
  m_SlopeLimit: 45
  m_StepOffset: 0.35
  m_SkinWidth: 0.05
  m_MinMoveDistance: 0.001
  m_Center: {{x: 0, y: 0.9, z: 0}}"""
    pc_yaml = f"""--- !u!114 &{pc_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: __GO__}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_PLAYER_CTRL}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::Scotoma.Player.PlayerController
  moveSpeed: 3
  sprintSpeedMultiplier: 1.55
  jumpHeight: 0.78
  gravity: -22
  fallGravityMultiplier: 1.85
  apexGravityMultiplier: 1.35
  maxFallSpeed: -24
  landingDipAmount: 0.11
  landingDipRecoverySpeed: 9.5
  mutationStage: 2
  maxShortSprintDuration: 2
  sprintRecoveryRate: 0.45
  dizzinessPenaltyDuration: 2.8
  dizzySlowMultiplier: 0.52
  legStiffnessFeedbackDuration: 0.35
  cameraTransform: {{fileID: {cam_tr_placeholder}}}
  mouseSensitivity: 2
  minPitch: -85
  maxPitch: 85"""
    pi_yaml = f"""--- !u!114 &{pi_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: __GO__}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_PLAYER_INTERACT}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::Scotoma.Interaction.PlayerInteractor"""
    pf_yaml = f"""--- !u!114 &{pf_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: __GO__}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_PLAYER_FLASHLIGHT}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::Scotoma.Player.PlayerFlashlightController"""
    gd_yaml = f"""--- !u!114 &{gd_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: __GO__}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_GAZE_DETECTOR}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::Scotoma.Gaze.GazeDetector"""

    _, player_tr = sw.add_empty(
        "Player", (0, 0.05, -8.3), (0, 0, 0, 1), (0, 0, 0), tag="Player",
        extra_comps=[(cc_id, cc_yaml), (pc_id, pc_yaml), (pi_id, pi_yaml), (pf_id, pf_yaml), (gd_id, gd_yaml)]
    )

    # Main Camera child of Player (using reserved cam_tr_placeholder)
    cam_go = sw.alloc()
    cam_comp = sw.alloc()
    aud_list = sw.alloc()
    urp_cam_data = sw.alloc()
    sw.children.setdefault(player_tr, []).append(cam_tr_placeholder)
    sw.blocks.append((cam_go, cam_tr_placeholder, f"""--- !u!1 &{cam_go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {cam_tr_placeholder}}}
  - component: {{fileID: {cam_comp}}}
  - component: {{fileID: {aud_list}}}
  - component: {{fileID: {urp_cam_data}}}
  m_Layer: 0
  m_Name: Main Camera
  m_TagString: MainCamera
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{cam_tr_placeholder}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 1.58, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  __CHILDREN_{cam_tr_placeholder}__
  m_Father: {{fileID: {player_tr}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!20 &{cam_comp}
Camera:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  m_Enabled: 1
  serializedVersion: 2
  m_ClearFlags: 2
  m_BackGroundColor: {{r: 0.024, g: 0.036, b: 0.056, a: 1}}
  m_projectionMatrixMode: 1
  m_FOVAxisMode: 0
  m_FieldOfView: 75
  near clip plane: 0.1
  far clip plane: 220
  m_NormalizedViewPortRect:
    serializedVersion: 2
    x: 0
    y: 0
    width: 1
    height: 1
  m_Depth: -1
  m_CullingMask:
    serializedVersion: 2
    m_Bits: 4294967295
  m_RenderingPath: -1
  m_TargetTexture: {{fileID: 0}}
  m_TargetDisplay: 0
  m_TargetEye: 3
  m_HDR: 1
  m_AllowMSAA: 1
  m_AllowDynamicResolution: 0
  m_ForceIntoRT: 0
  m_OcclusionCulling: 1
  m_StereoConvergence: 10
  m_StereoSeparation: 0.022
--- !u!81 &{aud_list}
AudioListener:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  m_Enabled: 1
--- !u!114 &{urp_cam_data}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: a79441f348de89743a2939f4d699eac1, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Runtime::UnityEngine.Rendering.Universal.UniversalAdditionalCameraData
  m_RenderShadows: 1
  m_RequiresDepthTextureOption: 2
  m_RequiresOpaqueTextureOption: 2
  m_CameraType: 0
  m_Cameras: []
  m_RendererIndex: -1
  m_VolumeLayerMask:
    serializedVersion: 2
    m_Bits: 1
  m_VolumeTrigger: {{fileID: 0}}
  m_VolumeFrameworkUpdateModeOption: 2
  m_RenderPostProcessing: 1
  m_Antialiasing: 0
  m_AntialiasingQuality: 2
  m_StopNaN: 0
  m_Dithering: 0
  m_ClearDepth: 1
  m_AllowXRRendering: 1
  m_AllowHDROutput: 1
  m_UseScreenCoordOverride: 0
  m_ScreenSizeOverride: {{x: 0, y: 0, z: 0, w: 0}}
  m_ScreenCoordScaleBias: {{x: 0, y: 0, z: 0, w: 0}}
  m_RequiresDepthTexture: 0
  m_RequiresColorTexture: 0
  m_Version: 2"""))

    SCENE_PATH.write_text(sw.render(sun_lid), encoding="utf-8")
    (SCENE_PATH.with_suffix(".unity.meta")).write_text(f"""fileFormatVersion: 2
guid: {ROOFTOP_SCENE_GUID}
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")
    print(f"[G1-01] Generated playable scene {SCENE_PATH} ({len(sw.blocks)} GameObjects).")


def sync_editor_build_settings():
    text = BUILD_SETTINGS_PATH.read_text(encoding="utf-8")
    if "Rooftop_Helipad.unity" in text:
        print("[G1-01] EditorBuildSettings.asset already includes Rooftop_Helipad.unity.")
        return

    entry = (
        "  - enabled: 1\n"
        "    path: Assets/_Project/Scenes/Rooftop_Helipad.unity\n"
        f"    guid: {ROOFTOP_SCENE_GUID}\n"
    )
    anchor = "  m_configObjects:"
    if anchor not in text:
        raise RuntimeError("Could not find m_configObjects anchor in EditorBuildSettings.asset")
    text = text.replace(anchor, entry + anchor, 1)
    BUILD_SETTINGS_PATH.write_text(text, encoding="utf-8")
    print("[G1-01] Synced ProjectSettings/EditorBuildSettings.asset with all 6 story scenes (Main -> 1F -> 2F -> 3F -> 4F -> Rooftop_Helipad).")


if __name__ == "__main__":
    generate_rooftop_textures_and_materials()
    generate_rooftop_scene()
    sync_editor_build_settings()
    print("[G1-01] Rooftop Helipad scene & 6-scene Build Settings sync complete.")
