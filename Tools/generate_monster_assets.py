#!/usr/bin/env python3
"""
Wave 3 Skinned Monster Asset Generator (G2-02)
Generates:
- 4 PBR textures (Flesh Albedo/Normal, Lateral Eye Albedo/Emission) + 3 URP Lit materials
- 7 real skeletal AnimationClip (.anim) files (Idle, Patrol, Chase, Search, FirstEncounter, SyringeHit, Death)
- ScotomaMonster.controller (AnimatorController with State, Speed, TriggerFirstEncounter, TriggerSyringeHit, TriggerDeath)
- Assets/_Project/Resources/Prefabs/ScotomaMonster.prefab (17-bone rig + SkinnedMeshRenderer + Animator + MonsterAI + 3D AudioSource)
"""
import hashlib
import math
import sys
import zlib
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
UNITY = ROOT / "Unity" / "Scotoma_Project"
ASSETS = UNITY / "Assets"

MAT_DIR = ASSETS / "_Project" / "Materials" / "Monster"
TEX_DIR = MAT_DIR / "Textures"
ANIM_DIR = ASSETS / "_Project" / "Animations" / "Monster"
PREFAB_DIR = ASSETS / "_Project" / "Resources" / "Prefabs"

URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
MONSTER_AI_SCRIPT_GUID = "5daaa209467e22d41a65282b41cecb99"
RIG_BUILDER_SCRIPT_GUID = "c7a8b9d0e1f24a3b8c9d0e1f2a3b4c01"


def g(key: str) -> str:
    return hashlib.md5(("scotoma_wave3_monster_" + key).encode("utf-8")).hexdigest()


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


def write_tex_meta(path: Path, guid: str, is_normal: bool = False):
    meta = path.with_suffix(".png.meta")
    meta.write_text(f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {0 if is_normal else 1}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 2
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  textureType: {1 if is_normal else 0}
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")


def generate_monster_textures_and_materials():
    write_folder_meta(MAT_DIR, "mat_monster")
    write_folder_meta(TEX_DIR, "tex_monster")

    S = 512
    rng = np.random.default_rng(7701)
    y, x = np.mgrid[0:S, 0:S] / float(S)

    # 1. Necrotic Flesh Albedo + Normal
    base_noise = rng.normal(0.0, 1.0, (S, S))
    # Smooth striations (muscle fibers / tendons)
    striations = np.sin(2 * math.pi * (x * 12.0 + 0.4 * np.sin(2 * math.pi * y * 4.0))) * 0.5 + 0.5
    mottle = (
        0.5
        + 0.25 * np.sin(2 * math.pi * (x * 3.0 + y * 2.0))
        + 0.18 * np.cos(2 * math.pi * (x * 7.0 - y * 6.0))
    )
    veins = np.exp(-np.abs(np.sin(2 * math.pi * (x * 5.0 + 0.35 * np.sin(2 * math.pi * y * 5.0)))) * 18.0)

    r = np.clip(0.24 + striations * 0.05 + mottle * 0.06 - veins * 0.09 + base_noise * 0.015, 0.06, 0.42)
    gr = np.clip(0.20 + striations * 0.04 + mottle * 0.04 - veins * 0.11 + base_noise * 0.012, 0.05, 0.36)
    b = np.clip(0.22 + striations * 0.04 + mottle * 0.05 - veins * 0.07 + base_noise * 0.014, 0.06, 0.38)
    flesh_albedo = Image.fromarray((np.stack([r, gr, b], axis=-1) * 255).astype(np.uint8), mode="RGB")
    p_fa = TEX_DIR / "Monster_Flesh_Albedo.png"
    flesh_albedo.save(p_fa)
    write_tex_meta(p_fa, g("Monster_Flesh_Albedo"), False)

    hfield = striations * 0.45 + veins * 0.55 + base_noise * 0.08
    dx = np.roll(hfield, -1, axis=1) - np.roll(hfield, 1, axis=1)
    dy = np.roll(hfield, -1, axis=0) - np.roll(hfield, 1, axis=0)
    nx, ny, nz = -dx * 2.2, -dy * 2.2, np.ones_like(hfield)
    nlen = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    flesh_norm = np.stack([nx / nlen * 0.5 + 0.5, ny / nlen * 0.5 + 0.5, nz / nlen * 0.5 + 0.5], axis=-1)
    p_fn = TEX_DIR / "Monster_Flesh_Normal.png"
    Image.fromarray((np.clip(flesh_norm, 0, 1) * 255).astype(np.uint8), mode="RGB").save(p_fn)
    write_tex_meta(p_fn, g("Monster_Flesh_Normal"), True)

    # 2. Lateral Protruding Eyeball Albedo & Emission (centered at UV 0.5, 0.5)
    dx_c = (x - 0.5) * 2.0
    dy_c = (y - 0.5) * 2.0
    rad = np.sqrt(dx_c * dx_c + dy_c * dy_c)
    ang = np.arctan2(dy_c, dx_c)

    # Sclera (jaundiced pale bone with radial red capillaries)
    capillary = np.exp(-np.abs(np.sin(ang * 14.0 + rad * 6.0)) * 12.0) * np.clip((rad - 0.36) * 2.2, 0.0, 1.0)
    er = np.clip(0.86 - rad * 0.14 + capillary * 0.15, 0.0, 1.0)
    eg = np.clip(0.78 - rad * 0.24 - capillary * 0.45, 0.0, 1.0)
    eb = np.clip(0.60 - rad * 0.28 - capillary * 0.45, 0.0, 1.0)

    # Iris (0.16 < rad < 0.36): intense predatory amber-crimson striations
    iris_mask = (rad < 0.36) & (rad >= 0.15)
    fibers = 0.5 + 0.5 * np.sin(ang * 36.0 + rad * 18.0)
    er = np.where(iris_mask, 0.92 + fibers * 0.08, er)
    eg = np.where(iris_mask, 0.30 + fibers * 0.28, eg)
    eb = np.where(iris_mask, 0.08 + fibers * 0.06, eb)

    # Dilated Pupil (rad < 0.15)
    pupil_mask = rad < 0.15
    er = np.where(pupil_mask, 0.02, er)
    eg = np.where(pupil_mask, 0.02, eg)
    eb = np.where(pupil_mask, 0.03, eb)

    p_ea = TEX_DIR / "Monster_Eye_Albedo.png"
    Image.fromarray((np.stack([er, eg, eb], axis=-1) * 255).astype(np.uint8), mode="RGB").save(p_ea)
    write_tex_meta(p_ea, g("Monster_Eye_Albedo"), False)

    # Emission map (iris glow only, dark pupil)
    glow = np.where(iris_mask, 0.85 + 0.15 * fibers, np.where(rad < 0.44, 0.16, 0.0))
    em_rgb = np.stack([glow * 1.0, glow * 0.24, glow * 0.07], axis=-1)
    p_ee = TEX_DIR / "Monster_Eye_Emission.png"
    Image.fromarray((np.clip(em_rgb, 0, 1) * 255).astype(np.uint8), mode="RGB").save(p_ee)
    write_tex_meta(p_ee, g("Monster_Eye_Emission"), False)

    # 3. Materials
    def write_mat(name: str, base_col, smoothness: float, metallic: float,
                  base_tex: str = None, norm_tex: str = None, em_tex: str = None, em_col=(0, 0, 0)):
        kws = []
        if norm_tex:
            kws.append("_NORMALMAP")
        if em_tex or max(em_col) > 0.01:
            kws.append("_EMISSION")
        kw_yaml = "\n".join(f"  - {k}" for k in kws) if kws else ""
        kw_section = f"  m_ValidKeywords:\n{kw_yaml}" if kw_yaml else "  m_ValidKeywords: []"

        tex_entries = []
        if base_tex:
            tex_entries.append(f"""    - _BaseMap:
        m_Texture: {{fileID: 2800000, guid: {base_tex}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}""")
        if norm_tex:
            tex_entries.append(f"""    - _BumpMap:
        m_Texture: {{fileID: 2800000, guid: {norm_tex}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}""")
        if em_tex:
            tex_entries.append(f"""    - _EmissionMap:
        m_Texture: {{fileID: 2800000, guid: {em_tex}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}""")
        tex_yaml = "    m_TexEnvs:\n" + "\n".join(tex_entries) if tex_entries else "    m_TexEnvs: []"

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
{kw_section}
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
{tex_yaml}
    m_Ints: []
    m_Floats:
    - _AlphaClip: 0
    - _BumpScale: 0.85
    - _Cull: 2
    - _Metallic: {metallic}
    - _ReceiveShadows: 1
    - _Smoothness: {smoothness}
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

    write_mat("M_ScotomaMonster_Flesh", (0.78, 0.72, 0.74), 0.34, 0.05,
              g("Monster_Flesh_Albedo"), g("Monster_Flesh_Normal"))
    write_mat("M_ScotomaMonster_BlindBridge", (0.05, 0.04, 0.05), 0.08, 0.02)
    write_mat("M_ScotomaMonster_LateralEye", (1.0, 0.96, 0.90), 0.88, 0.02,
              g("Monster_Eye_Albedo"), None, g("Monster_Eye_Emission"), (1.65, 0.38, 0.14))
    print("[G2-02] Generated monster PBR textures and 3 URP Lit materials.")


# ---------------------------------------------------------------------------
# 7 SKELETAL ANIMATION CLIPS (.anim) & ANIMATOR CONTROLLER (.controller)
# ---------------------------------------------------------------------------
def build_anim_clip(name: str, duration: float, loop: bool,
                    euler_curves: list, pos_curves: list):
    """
    euler_curves: [(path, [(t, rx, ry, rz), ...]), ...]
    pos_curves:   [(path, [(t, px, py, pz), ...]), ...]
    """
    def fmt_vec3_curve(path: str, keys: list) -> str:
        k_blocks = []
        for t, vx, vy, vz in keys:
            k_blocks.append(f"""      - serializedVersion: 3
        time: {t:.4f}
        value: {{x: {vx:.4f}, y: {vy:.4f}, z: {vz:.4f}}}
        inSlope: {{x: 0, y: 0, z: 0}}
        outSlope: {{x: 0, y: 0, z: 0}}
        tangentMode: 0
        weightedMode: 0
        inWeight: {{x: 0.33333334, y: 0.33333334, z: 0.33333334}}
        outWeight: {{x: 0.33333334, y: 0.33333334, z: 0.33333334}}""")
        return f"""  - curve:
      serializedVersion: 2
      m_Curve:
{chr(10).join(k_blocks)}
      m_PreInfinity: 2
      m_PostInfinity: 2
      m_RotationOrder: 4
    path: {path}"""

    e_yaml = "  m_EulerCurves:\n" + "\n".join(fmt_vec3_curve(p, k) for p, k in euler_curves) if euler_curves else "  m_EulerCurves: []"
    p_yaml = "  m_PositionCurves:\n" + "\n".join(fmt_vec3_curve(p, k) for p, k in pos_curves) if pos_curves else "  m_PositionCurves: []"

    # Build Unity Mecanim m_ClipBindingConstant.genericBindings (required for Animator runtime evaluation!)
    # Order matches Unity AnimationClip::GenerateGenericBindings: Position (attr=1, customType=0), then Euler (attr=4, customType=4)
    gb_blocks = []
    for path, _ in pos_curves:
        phash = zlib.crc32(path.encode("utf-8")) & 0xFFFFFFFF if path else 0
        gb_blocks.append(f"""    - serializedVersion: 2
      path: {phash}
      attribute: 1
      script: {{fileID: 0}}
      flags: 0
      classID: 4
      customType: 0
      isPPtrCurve: 0
      isIntCurve: 0
      isSerializeReferenceCurve: 0""")
    for path, _ in euler_curves:
        phash = zlib.crc32(path.encode("utf-8")) & 0xFFFFFFFF if path else 0
        gb_blocks.append(f"""    - serializedVersion: 2
      path: {phash}
      attribute: 4
      script: {{fileID: 0}}
      flags: 0
      classID: 4
      customType: 4
      isPPtrCurve: 0
      isIntCurve: 0
      isSerializeReferenceCurve: 0""")
    gb_yaml = "    genericBindings:\n" + "\n".join(gb_blocks) if gb_blocks else "    genericBindings: []"

    clip_yaml = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!74 &7400000
AnimationClip:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  serializedVersion: 7
  m_Legacy: 0
  m_Compressed: 0
  m_UseHighQualityCurve: 1
  m_RotationCurves: []
  m_CompressedRotationCurves: []
{e_yaml}
{p_yaml}
  m_ScaleCurves: []
  m_FloatCurves: []
  m_PPtrCurves: []
  m_SampleRate: 30
  m_WrapMode: 0
  m_Bounds:
    m_Center: {{x: 0, y: 1.05, z: 0}}
    m_Extent: {{x: 0.65, y: 1.15, z: 0.65}}
  m_ClipBindingConstant:
{gb_yaml}
    pptrCurveMapping: []
  m_AnimationClipSettings:
    serializedVersion: 2
    m_AdditiveReferencePoseClip: {{fileID: 0}}
    m_AdditiveReferencePoseTime: 0
    m_StartTime: 0
    m_StopTime: {duration:.4f}
    m_OrientationOffsetY: 0
    m_Level: 0
    m_CycleOffset: 0
    m_HasAdditiveReferencePose: 0
    m_LoopTime: {1 if loop else 0}
    m_LoopBlend: 0
    m_LoopBlendOrientation: 0
    m_LoopBlendPositionY: 0
    m_LoopBlendPositionXZ: 0
    m_KeepOriginalOrientation: 0
    m_KeepOriginalPositionY: 1
    m_KeepOriginalPositionXZ: 0
    m_HeightFromFeet: 0
    m_Mirror: 0
  m_EditorCurves: []
  m_EulerEditorCurves: []
  m_HasGenericRootTransform: 0
  m_HasMotionFloatCurves: 0
  m_Events: []
"""
    p = ANIM_DIR / f"{name}.anim"
    p.write_text(clip_yaml, encoding="utf-8")
    (ANIM_DIR / f"{name}.anim.meta").write_text(f"""fileFormatVersion: 2
guid: {g(name)}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 7400000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")


def generate_animations_and_controller():
    write_folder_meta(ASSETS / "_Project" / "Animations", "anim_root")
    write_folder_meta(ANIM_DIR, "anim_monster")

    P_PELVIS = "RigRoot/Pelvis"
    P_SPINE  = "RigRoot/Pelvis/Spine"
    P_CHEST  = "RigRoot/Pelvis/Spine/Chest"
    P_NECK   = "RigRoot/Pelvis/Spine/Chest/Neck"
    P_HEAD   = "RigRoot/Pelvis/Spine/Chest/Neck/Head"
    P_JAW    = "RigRoot/Pelvis/Spine/Chest/Neck/Head/Jaw"
    P_EYEL   = "RigRoot/Pelvis/Spine/Chest/Neck/Head/EyeStalk_L"
    P_EYER   = "RigRoot/Pelvis/Spine/Chest/Neck/Head/EyeStalk_R"
    P_UAL    = "RigRoot/Pelvis/Spine/Chest/UpperArm_L"
    P_FAL    = "RigRoot/Pelvis/Spine/Chest/UpperArm_L/Forearm_L"
    P_UAR    = "RigRoot/Pelvis/Spine/Chest/UpperArm_R"
    P_FAR    = "RigRoot/Pelvis/Spine/Chest/UpperArm_R/Forearm_R"
    P_THL    = "RigRoot/Pelvis/Thigh_L"
    P_CAL    = "RigRoot/Pelvis/Thigh_L/Calf_L"
    P_THR    = "RigRoot/Pelvis/Thigh_R"
    P_CAR    = "RigRoot/Pelvis/Thigh_R/Calf_R"

    # 1. Idle (2.4s creepy breathing + lateral eye-stalk twitch)
    build_anim_clip("Monster_Idle", 2.4, True, [
        (P_SPINE, [(0.0, 10, 0, 0), (1.2, 15, 0, 2), (2.4, 10, 0, 0)]),
        (P_HEAD,  [(0.0, 8, -4, -3), (1.2, 12, 5, 3), (2.4, 8, -4, -3)]),
        (P_EYEL,  [(0.0, 0, 0, 0), (0.8, 4, -8, 0), (1.6, -3, 6, 0), (2.4, 0, 0, 0)]),
        (P_EYER,  [(0.0, 0, 0, 0), (0.8, -3, 8, 0), (1.6, 4, -6, 0), (2.4, 0, 0, 0)]),
        (P_UAL,   [(0.0, 10, 0, 6), (1.2, 14, 0, 9), (2.4, 10, 0, 6)]),
        (P_UAR,   [(0.0, 10, 0, -6), (1.2, 14, 0, -9), (2.4, 10, 0, -6)]),
    ], [
        (P_PELVIS, [(0.0, 0, 0.96, 0), (1.2, 0, 0.93, 0), (2.4, 0, 0.96, 0)]),
    ])

    # 2. Patrol (1.2s stalking bipedal gait)
    build_anim_clip("Monster_Patrol", 1.2, True, [
        (P_SPINE, [(0.0, 14, -4, -3), (0.6, 14, 4, 3), (1.2, 14, -4, -3)]),
        (P_HEAD,  [(0.0, 10, -10, -4), (0.6, 10, 10, 4), (1.2, 10, -10, -4)]),
        (P_THL,   [(0.0, -24, 0, 0), (0.3, 4, 0, 0), (0.6, 22, 0, 0), (0.9, -4, 0, 0), (1.2, -24, 0, 0)]),
        (P_CAL,   [(0.0, 12, 0, 0), (0.3, 28, 0, 0), (0.6, 8, 0, 0), (0.9, 32, 0, 0), (1.2, 12, 0, 0)]),
        (P_THR,   [(0.0, 22, 0, 0), (0.3, -4, 0, 0), (0.6, -24, 0, 0), (0.9, 4, 0, 0), (1.2, 22, 0, 0)]),
        (P_CAR,   [(0.0, 8, 0, 0), (0.3, 32, 0, 0), (0.6, 12, 0, 0), (0.9, 28, 0, 0), (1.2, 8, 0, 0)]),
        (P_UAL,   [(0.0, 22, 0, 8), (0.6, -8, 0, 6), (1.2, 22, 0, 8)]),
        (P_UAR,   [(0.0, -8, 0, -6), (0.6, 22, 0, -8), (1.2, -8, 0, -6)]),
        (P_FAL,   [(0.0, -22, 0, 0), (0.6, -14, 0, 0), (1.2, -22, 0, 0)]),
        (P_FAR,   [(0.0, -14, 0, 0), (0.6, -22, 0, 0), (1.2, -14, 0, 0)]),
    ], [
        (P_PELVIS, [(0.0, 0, 0.94, 0), (0.3, 0, 0.98, 0), (0.6, 0, 0.94, 0), (0.9, 0, 0.98, 0), (1.2, 0, 0.94, 0)]),
    ])

    # 3. Chase (0.58s aggressive predator sprint)
    build_anim_clip("Monster_Chase", 0.58, True, [
        (P_SPINE, [(0.0, 26, -8, -5), (0.29, 26, 8, 5), (0.58, 26, -8, -5)]),
        (P_CHEST, [(0.0, 12, 6, 0), (0.29, 12, -6, 0), (0.58, 12, 6, 0)]),
        (P_HEAD,  [(0.0, -8, 0, -5), (0.29, -8, 0, 5), (0.58, -8, 0, -5)]),
        (P_JAW,   [(0.0, 26, 0, 0), (0.29, 34, 0, 0), (0.58, 26, 0, 0)]),
        (P_THL,   [(0.0, -44, 0, 0), (0.145, 8, 0, 0), (0.29, 42, 0, 0), (0.435, -8, 0, 0), (0.58, -44, 0, 0)]),
        (P_CAL,   [(0.0, 24, 0, 0), (0.145, 52, 0, 0), (0.29, 12, 0, 0), (0.435, 58, 0, 0), (0.58, 24, 0, 0)]),
        (P_THR,   [(0.0, 42, 0, 0), (0.145, -8, 0, 0), (0.29, -44, 0, 0), (0.435, 8, 0, 0), (0.58, 42, 0, 0)]),
        (P_CAR,   [(0.0, 12, 0, 0), (0.145, 58, 0, 0), (0.29, 24, 0, 0), (0.435, 52, 0, 0), (0.58, 12, 0, 0)]),
        (P_UAL,   [(0.0, -34, 0, 16), (0.29, 36, 0, 12), (0.58, -34, 0, 16)]),
        (P_UAR,   [(0.0, 36, 0, -12), (0.29, -34, 0, -16), (0.58, 36, 0, -12)]),
        (P_FAL,   [(0.0, -46, 0, 0), (0.29, -30, 0, 0), (0.58, -46, 0, 0)]),
        (P_FAR,   [(0.0, -30, 0, 0), (0.29, -46, 0, 0), (0.58, -30, 0, 0)]),
    ], [
        (P_PELVIS, [(0.0, 0, 0.88, 0), (0.145, 0, 0.95, 0), (0.29, 0, 0.88, 0), (0.435, 0, 0.95, 0), (0.58, 0, 0.88, 0)]),
    ])

    # 4. Search (2.2s crouched lateral head & eye-stalk scan)
    build_anim_clip("Monster_Search", 2.2, True, [
        (P_SPINE, [(0.0, 22, -10, -4), (1.1, 22, 10, 4), (2.2, 22, -10, -4)]),
        (P_NECK,  [(0.0, 8, -26, -8), (1.1, 8, 26, 8), (2.2, 8, -26, -8)]),
        (P_HEAD,  [(0.0, 10, -34, -14), (0.55, 6, 0, 0), (1.1, 10, 34, 14), (1.65, 6, 0, 0), (2.2, 10, -34, -14)]),
        (P_EYEL,  [(0.0, 0, -14, 0), (1.1, 0, 14, 0), (2.2, 0, -14, 0)]),
        (P_EYER,  [(0.0, 0, 14, 0), (1.1, 0, -14, 0), (2.2, 0, 14, 0)]),
        (P_UAL,   [(0.0, -12, 0, 18), (1.1, -6, 0, 22), (2.2, -12, 0, 18)]),
        (P_UAR,   [(0.0, -6, 0, -22), (1.1, -12, 0, -18), (2.2, -6, 0, -22)]),
    ], [
        (P_PELVIS, [(0.0, 0, 0.89, 0), (1.1, 0, 0.87, 0), (2.2, 0, 0.89, 0)]),
    ])

    # 5. FirstEncounter (1.4s towering reveal exposing lateral eyes)
    build_anim_clip("Monster_FirstEncounter", 1.4, False, [
        (P_SPINE, [(0.0, 24, 0, 0), (0.35, -6, 0, 0), (0.95, 2, 0, 0), (1.4, 14, 0, 0)]),
        (P_HEAD,  [(0.0, 16, 0, 0), (0.30, -14, 18, -16), (0.75, -10, -18, 16), (1.4, 8, 0, 0)]),
        (P_JAW,   [(0.0, 4, 0, 0), (0.35, 38, 0, 0), (1.0, 32, 0, 0), (1.4, 8, 0, 0)]),
        (P_UAL,   [(0.0, 10, 0, 8), (0.4, -22, 0, 48), (1.0, -18, 0, 42), (1.4, 10, 0, 8)]),
        (P_UAR,   [(0.0, 10, 0, -8), (0.4, -22, 0, -48), (1.0, -18, 0, -42), (1.4, 10, 0, -8)]),
    ], [
        (P_PELVIS, [(0.0, 0, 0.90, 0), (0.4, 0, 1.02, 0), (1.4, 0, 0.96, 0)]),
    ])

    # 6. SyringeHit (0.65s violent recoil spasm when injected in frontal blind spot)
    build_anim_clip("Monster_SyringeHit", 0.65, False, [
        (P_SPINE, [(0.0, 14, 0, 0), (0.18, -24, 16, -12), (0.42, 26, -14, 14), (0.65, 18, 0, 0)]),
        (P_HEAD,  [(0.0, 8, 0, 0), (0.18, -32, -28, 22), (0.42, 22, 24, -18), (0.65, 16, 0, 0)]),
        (P_JAW,   [(0.0, 6, 0, 0), (0.18, 42, 0, 0), (0.65, 36, 0, 0)]),
        (P_UAL,   [(0.0, 10, 0, 8), (0.20, -68, 0, 42), (0.65, -24, 0, 26)]),
        (P_UAR,   [(0.0, 10, 0, -8), (0.20, -68, 0, -42), (0.65, -24, 0, -26)]),
    ], [
        (P_PELVIS, [(0.0, 0, 0.95, 0), (0.20, 0, 0.98, -0.10), (0.65, 0, 0.82, -0.14)]),
    ])

    # 7. Death (1.15s full collapse onto floor)
    build_anim_clip("Monster_Death", 1.15, False, [
        (P_PELVIS, [(0.0, 0, 0, 0), (0.45, 24, 0, 14), (0.90, 84, 0, 10), (1.15, 88, 0, 8)]),
        (P_SPINE,  [(0.0, 18, 0, 0), (0.50, 32, -12, 8), (1.15, 12, -8, 6)]),
        (P_HEAD,   [(0.0, 16, 0, 0), (0.50, -18, 22, 16), (1.15, 12, 28, 12)]),
        (P_UAL,    [(0.0, -24, 0, 26), (0.65, -55, 0, 56), (1.15, -72, 0, 62)]),
        (P_UAR,    [(0.0, -24, 0, -26), (0.65, -48, 0, -48), (1.15, -62, 0, -54)]),
        (P_THL,    [(0.0, 0, 0, 0), (0.50, -34, 0, 8), (1.15, -14, 0, 12)]),
        (P_THR,    [(0.0, 0, 0, 0), (0.50, -18, 0, -8), (1.15, -8, 0, -10)]),
    ], [
        (P_PELVIS, [(0.0, 0, 0.82, -0.14), (0.45, 0, 0.56, -0.05), (0.90, 0, 0.22, 0.16), (1.15, 0, 0.19, 0.20)]),
    ])

    generate_controller()
    print("[G2-02] Generated 7 skeletal AnimationClips and ScotomaMonster.controller.")


def generate_controller():
    write_folder_meta(ASSETS / "_Project" / "Animations", "anim_root")
    write_folder_meta(ANIM_DIR, "anim_monster")

    # Build ScotomaMonster.controller (AnimatorController YAML)
    # State IDs
    ST_IDLE = 11020001
    ST_PATROL = 11020002
    ST_CHASE = 11020003
    ST_SEARCH = 11020004
    ST_FIRST = 11020005
    ST_HIT = 11020006
    ST_DEATH = 11020007
    SM_ID = 11070001

    # Unique Transition IDs (one AnimatorStateTransition sub-asset per outgoing edge)
    TR_ANY_FIRST = 11010001
    TR_ANY_HIT   = 11010002
    TR_ANY_DEATH = 11010003
    TR_FIRST_PAT = 11010004
    TR_HIT_DEATH = 11010005

    TR_IDLE_PATROL = 11010010
    TR_IDLE_CHASE  = 11010011
    TR_IDLE_SEARCH = 11010012

    TR_PATROL_IDLE   = 11010020
    TR_PATROL_CHASE  = 11010021
    TR_PATROL_SEARCH = 11010022

    TR_CHASE_PATROL = 11010030
    TR_CHASE_SEARCH = 11010031
    TR_CHASE_IDLE   = 11010032

    TR_SEARCH_PATROL = 11010040
    TR_SEARCH_CHASE  = 11010041
    TR_SEARCH_IDLE   = 11010042

    TR_DEATH_PATROL  = 11010050

    def state_block(sid: int, sname: str, clip_name: str, speed: float, tr_ids: list) -> str:
        tr_yaml = "\n".join(f"  - {{fileID: {tid}}}" for tid in tr_ids) if tr_ids else ""
        tr_sec = f"  m_Transitions:\n{tr_yaml}" if tr_yaml else "  m_Transitions: []"
        return f"""--- !u!1102 &{sid}
AnimatorState:
  serializedVersion: 6
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {sname}
  m_Speed: {speed}
  m_CycleOffset: 0
{tr_sec}
  m_StateMachineBehaviours: []
  m_Position: {{x: 50, y: 50, z: 0}}
  m_IKOnFeet: 0
  m_WriteDefaultValues: 1
  m_Mirror: 0
  m_SpeedParameterActive: 0
  m_MirrorParameterActive: 0
  m_CycleOffsetParameterActive: 0
  m_TimeParameterActive: 0
  m_Motion: {{fileID: 7400000, guid: {g(clip_name)}, type: 2}}
  m_Tag: 
  m_SpeedParameter: 
  m_MirrorParameter: 
  m_CycleOffsetParameter: 
  m_TimeParameter: """

    def trans_block(tid: int, dst: int, has_exit: int, exit_t: float, dur: float, conds: list, can_self: int = 0) -> str:
        if conds:
            c_blocks = "\n".join(
                f"  - m_ConditionMode: {mode}\n    m_ConditionEvent: {ev}\n    m_EventTreshold: {th}"
                for mode, ev, th in conds
            )
            c_sec = f"  m_Conditions:\n{c_blocks}"
        else:
            c_sec = "  m_Conditions: []"
        return f"""--- !u!1101 &{tid}
AnimatorStateTransition:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: 
{c_sec}
  m_DstStateMachine: {{fileID: 0}}
  m_DstState: {{fileID: {dst}}}
  m_Solo: 0
  m_Mute: 0
  m_IsExit: 0
  serializedVersion: 3
  m_TransitionDuration: {dur}
  m_TransitionOffset: 0
  m_ExitTime: {exit_t}
  m_HasExitTime: {has_exit}
  m_HasFixedDuration: 1
  m_InterruptionSource: 0
  m_OrderedInterruption: 1
  m_CanTransitionToSelf: {can_self}"""

    # Unity AnimatorConditionMode:
    # 1 = If (Bool/Trigger), 2 = IfNot (Bool), 3 = Greater, 4 = Less, 6 = Equals (Int), 7 = NotEqual (Int)
    COND_IF = 1
    COND_EQUALS = 6

    ctrl_parts = [f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!91 &9100000
AnimatorController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: ScotomaMonster
  serializedVersion: 5
  m_AnimatorParameters:
  - m_Name: State
    m_Type: 3
    m_DefaultFloat: 0
    m_DefaultInt: 1
    m_DefaultBool: 0
    m_Controller: {{fileID: 9100000}}
  - m_Name: Speed
    m_Type: 1
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {{fileID: 9100000}}
  - m_Name: TriggerFirstEncounter
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {{fileID: 9100000}}
  - m_Name: TriggerSyringeHit
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {{fileID: 9100000}}
  - m_Name: TriggerDeath
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {{fileID: 9100000}}
  m_AnimatorLayers:
  - serializedVersion: 5
    m_Name: Base Layer
    m_StateMachine: {{fileID: {SM_ID}}}
    m_Mask: {{fileID: 0}}
    m_Motions: []
    m_Behaviours: []
    m_BlendingMode: 0
    m_SyncedLayerIndex: -1
    m_DefaultWeight: 0
    m_IKPass: 0
    m_SyncedLayerAffectsTiming: 0
    m_Controller: {{fileID: 9100000}}
--- !u!1107 &{SM_ID}
AnimatorStateMachine:
  serializedVersion: 6
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: Base Layer
  m_ChildStates:
  - serializedVersion: 1
    m_State: {{fileID: {ST_IDLE}}}
    m_Position: {{x: 240, y: 40, z: 0}}
  - serializedVersion: 1
    m_State: {{fileID: {ST_PATROL}}}
    m_Position: {{x: 240, y: 120, z: 0}}
  - serializedVersion: 1
    m_State: {{fileID: {ST_CHASE}}}
    m_Position: {{x: 490, y: 120, z: 0}}
  - serializedVersion: 1
    m_State: {{fileID: {ST_SEARCH}}}
    m_Position: {{x: 490, y: 200, z: 0}}
  - serializedVersion: 1
    m_State: {{fileID: {ST_FIRST}}}
    m_Position: {{x: 240, y: 220, z: 0}}
  - serializedVersion: 1
    m_State: {{fileID: {ST_HIT}}}
    m_Position: {{x: 240, y: 310, z: 0}}
  - serializedVersion: 1
    m_State: {{fileID: {ST_DEATH}}}
    m_Position: {{x: 500, y: 310, z: 0}}
  m_ChildStateMachines: []
  m_AnyStateTransitions:
  - {{fileID: {TR_ANY_FIRST}}}
  - {{fileID: {TR_ANY_HIT}}}
  - {{fileID: {TR_ANY_DEATH}}}
  m_EntryTransitions: []
  m_StateMachineTransitions: {{}}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {{x: 30, y: 240, z: 0}}
  m_EntryPosition: {{x: 30, y: 120, z: 0}}
  m_ExitPosition: {{x: 740, y: 310, z: 0}}
  m_ParentStateMachinePosition: {{x: 800, y: 20, z: 0}}
  m_DefaultState: {{fileID: {ST_PATROL}}}"""]

    # AnyState Trigger transitions (m_ConditionMode: 1 = AnimatorConditionMode.If)
    ctrl_parts.append(trans_block(TR_ANY_FIRST, ST_FIRST, 0, 0.75, 0.12, [(COND_IF, "TriggerFirstEncounter", 0)], 0))
    ctrl_parts.append(trans_block(TR_ANY_HIT,   ST_HIT,   0, 0.75, 0.06, [(COND_IF, "TriggerSyringeHit", 0)], 0))
    ctrl_parts.append(trans_block(TR_ANY_DEATH, ST_DEATH, 0, 0.75, 0.10, [(COND_IF, "TriggerDeath", 0)], 0))

    # Exit-time transitions
    ctrl_parts.append(trans_block(TR_FIRST_PAT, ST_PATROL, 1, 0.92, 0.18, [], 0))
    ctrl_parts.append(trans_block(TR_HIT_DEATH, ST_DEATH,  1, 0.88, 0.12, [], 0))

    # Per-state Int transitions (m_ConditionMode: 6 = AnimatorConditionMode.Equals)
    ctrl_parts.append(trans_block(TR_IDLE_PATROL,   ST_PATROL, 0, 0.75, 0.18, [(COND_EQUALS, "State", 1)], 0))
    ctrl_parts.append(trans_block(TR_IDLE_CHASE,    ST_CHASE,  0, 0.75, 0.12, [(COND_EQUALS, "State", 2)], 0))
    ctrl_parts.append(trans_block(TR_IDLE_SEARCH,   ST_SEARCH, 0, 0.75, 0.18, [(COND_EQUALS, "State", 3)], 0))

    ctrl_parts.append(trans_block(TR_PATROL_IDLE,   ST_IDLE,   0, 0.75, 0.18, [(COND_EQUALS, "State", 0)], 0))
    ctrl_parts.append(trans_block(TR_PATROL_CHASE,  ST_CHASE,  0, 0.75, 0.12, [(COND_EQUALS, "State", 2)], 0))
    ctrl_parts.append(trans_block(TR_PATROL_SEARCH, ST_SEARCH, 0, 0.75, 0.18, [(COND_EQUALS, "State", 3)], 0))

    ctrl_parts.append(trans_block(TR_CHASE_PATROL,  ST_PATROL, 0, 0.75, 0.18, [(COND_EQUALS, "State", 1)], 0))
    ctrl_parts.append(trans_block(TR_CHASE_SEARCH,  ST_SEARCH, 0, 0.75, 0.18, [(COND_EQUALS, "State", 3)], 0))
    ctrl_parts.append(trans_block(TR_CHASE_IDLE,    ST_IDLE,   0, 0.75, 0.18, [(COND_EQUALS, "State", 0)], 0))

    ctrl_parts.append(trans_block(TR_SEARCH_PATROL, ST_PATROL, 0, 0.75, 0.18, [(COND_EQUALS, "State", 1)], 0))
    ctrl_parts.append(trans_block(TR_SEARCH_CHASE,  ST_CHASE,  0, 0.75, 0.12, [(COND_EQUALS, "State", 2)], 0))
    ctrl_parts.append(trans_block(TR_SEARCH_IDLE,   ST_IDLE,   0, 0.75, 0.18, [(COND_EQUALS, "State", 0)], 0))

    ctrl_parts.append(trans_block(TR_DEATH_PATROL,  ST_PATROL, 0, 0.75, 0.18, [(COND_EQUALS, "State", 1)], 0))

    # States
    ctrl_parts.append(state_block(ST_IDLE,   "Idle",           "Monster_Idle",           1.0, [TR_IDLE_PATROL, TR_IDLE_CHASE, TR_IDLE_SEARCH]))
    ctrl_parts.append(state_block(ST_PATROL, "Patrol",         "Monster_Patrol",         1.0, [TR_PATROL_IDLE, TR_PATROL_CHASE, TR_PATROL_SEARCH]))
    ctrl_parts.append(state_block(ST_CHASE,  "Chase",          "Monster_Chase",          1.0, [TR_CHASE_PATROL, TR_CHASE_SEARCH, TR_CHASE_IDLE]))
    ctrl_parts.append(state_block(ST_SEARCH, "Search",         "Monster_Search",         1.0, [TR_SEARCH_PATROL, TR_SEARCH_CHASE, TR_SEARCH_IDLE]))
    ctrl_parts.append(state_block(ST_FIRST,  "FirstEncounter", "Monster_FirstEncounter", 1.0, [TR_FIRST_PAT]))
    ctrl_parts.append(state_block(ST_HIT,    "SyringeHit",     "Monster_SyringeHit",     1.0, [TR_HIT_DEATH]))
    ctrl_parts.append(state_block(ST_DEATH,  "Death",          "Monster_Death",          1.0, [TR_DEATH_PATROL]))

    ctrl_path = ANIM_DIR / "ScotomaMonster.controller"
    ctrl_path.write_text("\n".join(ctrl_parts) + "\n", encoding="utf-8")
    (ANIM_DIR / "ScotomaMonster.controller.meta").write_text(f"""fileFormatVersion: 2
guid: {g("ScotomaMonster_Controller")}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 9100000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")
    print("[G2-02] Generated ScotomaMonster.controller.")


def generate_monster_prefab():
    write_folder_meta(PREFAB_DIR, "res_prefabs")

    # Canonical bone order matches ScotomaMonsterRigBuilder.CanonicalBoneNames
    # (name, parent_name, local_pos)
    bone_defs = [
        ("RigRoot",    None,         (0.0, 0.0, 0.0)),
        ("Pelvis",     "RigRoot",    (0.0, 0.96, 0.0)),
        ("Spine",      "Pelvis",     (0.0, 0.16, 0.02)),
        ("Chest",      "Spine",      (0.0, 0.34, 0.06)),
        ("Neck",       "Chest",      (0.0, 0.16, 0.06)),
        ("Head",       "Neck",       (0.0, 0.17, 0.05)),
        ("EyeStalk_L", "Head",       (-0.185, 0.02, 0.0)),
        ("EyeStalk_R", "Head",       (0.185, 0.02, 0.0)),
        ("Jaw",        "Head",       (0.0, -0.10, 0.04)),
        ("UpperArm_L", "Chest",      (-0.27, 0.06, 0.02)),
        ("Forearm_L",  "UpperArm_L", (-0.04, -0.40, 0.06)),
        ("UpperArm_R", "Chest",      (0.27, 0.06, 0.02)),
        ("Forearm_R",  "UpperArm_R", (0.04, -0.40, 0.06)),
        ("Thigh_L",    "Pelvis",     (-0.14, -0.04, 0.0)),
        ("Calf_L",     "Thigh_L",    (0.0, -0.46, -0.02)),
        ("Thigh_R",    "Pelvis",     (0.14, -0.04, 0.0)),
        ("Calf_R",     "Thigh_R",    (0.0, -0.46, -0.02)),
    ]

    ROOT_GO = 8100000000000000001
    ROOT_TR = 8100000000000000002
    ROOT_COL = 8100000000000000003
    ROOT_ANIM = 8100000000000000004
    ROOT_AI = 8100000000000000005
    ROOT_RIG = 8100000000000000006
    ROOT_AUD = 8100000000000000007

    MESH_GO = 8100000000000000011
    MESH_TR = 8100000000000000012
    MESH_SMR = 8100000000000000013

    LIGHT_GO = 8100000000000000021
    LIGHT_TR = 8100000000000000022
    LIGHT_C  = 8100000000000000023

    bone_go = {}
    bone_tr = {}
    for idx, (bname, _, _) in enumerate(bone_defs):
        bone_go[bname] = 8100000000000001000 + idx * 10 + 1
        bone_tr[bname] = 8100000000000001000 + idx * 10 + 2

    # Children map
    children_of = {bname: [] for bname, _, _ in bone_defs}
    for bname, parent, _ in bone_defs:
        if parent is not None:
            children_of[parent].append(bone_tr[bname])
    children_of["Head"].append(LIGHT_TR)

    canonical_order = [
        "Pelvis", "Spine", "Chest", "Neck", "Head",
        "EyeStalk_L", "EyeStalk_R",
        "UpperArm_L", "Forearm_L", "UpperArm_R", "Forearm_R",
        "Thigh_L", "Calf_L", "Thigh_R", "Calf_R",
        "Jaw", "RigRoot"
    ]
    smr_bones_yaml = "\n".join(f"  - {{fileID: {bone_tr[bn]}}}" for bn in canonical_order)

    blocks = [f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &{ROOT_GO}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {ROOT_TR}}}
  - component: {{fileID: {ROOT_COL}}}
  - component: {{fileID: {ROOT_ANIM}}}
  - component: {{fileID: {ROOT_AI}}}
  - component: {{fileID: {ROOT_RIG}}}
  - component: {{fileID: {ROOT_AUD}}}
  m_Layer: 0
  m_Name: ScotomaMonster
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{ROOT_TR}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {ROOT_GO}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children:
  - {{fileID: {bone_tr['RigRoot']}}}
  - {{fileID: {MESH_TR}}}
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!136 &{ROOT_COL}
CapsuleCollider:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {ROOT_GO}}}
  m_Material: {{fileID: 0}}
  m_IncludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_ExcludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_LayerOverridePriority: 0
  m_IsTrigger: 0
  m_ProvidesContacts: 0
  m_Enabled: 1
  serializedVersion: 2
  m_Radius: 0.38
  m_Height: 2.05
  m_Direction: 1
  m_Center: {{x: 0, y: 1.05, z: 0}}
--- !u!95 &{ROOT_ANIM}
Animator:
  serializedVersion: 7
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {ROOT_GO}}}
  m_Enabled: 1
  m_Avatar: {{fileID: 0}}
  m_Controller: {{fileID: 9100000, guid: {g('ScotomaMonster_Controller')}, type: 2}}
  m_CullingMode: 0
  m_UpdateMode: 0
  m_ApplyRootMotion: 0
  m_LinearVelocityBlending: 0
  m_StabilizeFeet: 0
  m_AnimatePhysics: 0
  m_WarningMessage: 
  m_HasTransformHierarchy: 1
  m_AllowConstantClipSamplingOptimization: 1
  m_KeepAnimatorStateOnDisable: 0
  m_WriteDefaultValuesOnDisable: 0
--- !u!114 &{ROOT_AI}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {ROOT_GO}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {MONSTER_AI_SCRIPT_GUID}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  monsterAnimator: {{fileID: {ROOT_ANIM}}}
  spatialVoiceSource: {{fileID: {ROOT_AUD}}}
--- !u!114 &{ROOT_RIG}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {ROOT_GO}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {RIG_BUILDER_SCRIPT_GUID}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  skinnedMeshRenderer: {{fileID: {MESH_SMR}}}
  rigBones:
{smr_bones_yaml}
--- !u!82 &{ROOT_AUD}
AudioSource:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {ROOT_GO}}}
  m_Enabled: 1
  serializedVersion: 4
  OutputAudioMixerGroup: {{fileID: 0}}
  m_audioClip: {{fileID: 0}}
  m_PlayOnAwake: 0
  m_Volume: 0.85
  m_Pitch: 1
  Loop: 0
  Mute: 0
  Spatialize: 0
  SpatializePostEffects: 0
  Priority: 96
  DopplerLevel: 0.2
  MinDistance: 1.5
  MaxDistance: 24
  Pan2D: 0
  rolloffMode: 0
  BypassEffects: 0
  BypassListenerEffects: 0
  BypassReverbZones: 0
  rolloffCustomCurve:
    serializedVersion: 2
    m_Curve:
    - serializedVersion: 3
      time: 0
      value: 1
      inSlope: 0
      outSlope: 0
      tangentMode: 0
      weightedMode: 0
      inWeight: 0.33333334
      outWeight: 0.33333334
    - serializedVersion: 3
      time: 1
      value: 0
      inSlope: 0
      outSlope: 0
      tangentMode: 0
      weightedMode: 0
      inWeight: 0.33333334
      outWeight: 0.33333334
    m_PreInfinity: 2
    m_PostInfinity: 2
    m_RotationOrder: 4
  panLevelCustomCurve:
    serializedVersion: 2
    m_Curve:
    - serializedVersion: 3
      time: 0
      value: 1
      inSlope: 0
      outSlope: 0
      tangentMode: 0
      weightedMode: 0
      inWeight: 0.33333334
      outWeight: 0.33333334
    m_PreInfinity: 2
    m_PostInfinity: 2
    m_RotationOrder: 4
  spreadCustomCurve:
    serializedVersion: 2
    m_Curve:
    - serializedVersion: 3
      time: 0
      value: 0
      inSlope: 0
      outSlope: 0
      tangentMode: 0
      weightedMode: 0
      inWeight: 0.33333334
      outWeight: 0.33333334
    m_PreInfinity: 2
    m_PostInfinity: 2
    m_RotationOrder: 4
  reverbZoneMixCustomCurve:
    serializedVersion: 2
    m_Curve:
    - serializedVersion: 3
      time: 0
      value: 1
      inSlope: 0
      outSlope: 0
      tangentMode: 0
      weightedMode: 0
      inWeight: 0.33333334
      outWeight: 0.33333334
    m_PreInfinity: 2
    m_PostInfinity: 2
    m_RotationOrder: 4
--- !u!1 &{MESH_GO}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {MESH_TR}}}
  - component: {{fileID: {MESH_SMR}}}
  m_Layer: 0
  m_Name: Monster_SkinnedMesh
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{MESH_TR}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {MESH_GO}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: {ROOT_TR}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!137 &{MESH_SMR}
SkinnedMeshRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {MESH_GO}}}
  m_Enabled: 1
  m_CastShadows: 1
  m_ReceiveShadows: 1
  m_DynamicOccludee: 1
  m_StaticShadowCaster: 0
  m_MotionVectors: 1
  m_LightProbeUsage: 1
  m_ReflectionProbeUsage: 1
  m_RayTracingMode: 3
  m_RayTraceProcedural: 0
  m_RenderingLayerMask: 1
  m_RendererPriority: 0
  m_Materials:
  - {{fileID: 2100000, guid: {g('M_ScotomaMonster_Flesh')}, type: 2}}
  - {{fileID: 2100000, guid: {g('M_ScotomaMonster_BlindBridge')}, type: 2}}
  - {{fileID: 2100000, guid: {g('M_ScotomaMonster_LateralEye')}, type: 2}}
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
  serializedVersion: 2
  m_Quality: 0
  m_UpdateWhenOffscreen: 1
  m_SkinnedMotionVectors: 1
  m_Mesh: {{fileID: 0}}
  m_Bones:
{smr_bones_yaml}
  m_BlendShapeWeights: []
  m_RootBone: {{fileID: {bone_tr['Pelvis']}}}
  m_AABB:
    m_Center: {{x: 0, y: 1.05, z: 0.05}}
    m_Extent: {{x: 0.55, y: 1.15, z: 0.55}}
  m_DirtyAABB: 0
--- !u!1 &{LIGHT_GO}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {LIGHT_TR}}}
  - component: {{fileID: {LIGHT_C}}}
  m_Layer: 0
  m_Name: Monster_Eye_Glow
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{LIGHT_TR}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {LIGHT_GO}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0.02, z: 0.02}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: {bone_tr['Head']}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!108 &{LIGHT_C}
Light:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {LIGHT_GO}}}
  m_Enabled: 1
  serializedVersion: 11
  m_Type: 2
  m_Color: {{r: 1, g: 0.25, b: 0.12, a: 1}}
  m_Intensity: 0.72
  m_Range: 2.6
  m_SpotAngle: 30
  m_InnerSpotAngle: 21.80208
  m_CookieSize: 10
  m_Shadows:
    m_Type: 0
    m_Resolution: -1
    m_CustomResolution: -1
    m_Strength: 1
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
  m_BoundingSphereOverride: {{x: 0, y: 0, z: 0, w: 0}}
  m_UseBoundingSphereOverride: 0
  m_UseViewFrustumForShadowCasterBias: 1
  m_ForceVisible: 0
  m_ShadowRadius: 0
  m_ShadowAngle: 0
  m_LightUnit: 1
  m_LuxAtDistance: 1
  m_EnableSpotReflector: 1"""]

    for bname, parent, (px, py, pz) in bone_defs:
        father_id = ROOT_TR if parent is None else bone_tr[parent]
        ch = children_of[bname]
        ch_yaml = "  m_Children:\n" + "\n".join(f"  - {{fileID: {c}}}" for c in ch) if ch else "  m_Children: []"
        blocks.append(f"""--- !u!1 &{bone_go[bname]}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {bone_tr[bname]}}}
  m_Layer: 0
  m_Name: {bname}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{bone_tr[bname]}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {bone_go[bname]}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: {px}, y: {py}, z: {pz}}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
{ch_yaml}
  m_Father: {{fileID: {father_id}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}""")

    prefab_path = PREFAB_DIR / "ScotomaMonster.prefab"
    prefab_path.write_text("\n".join(blocks) + "\n", encoding="utf-8")
    (PREFAB_DIR / "ScotomaMonster.prefab.meta").write_text(f"""fileFormatVersion: 2
guid: {g("ScotomaMonster_Prefab")}
PrefabImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")
    print(f"[G2-02] Generated {prefab_path} with 17 skeletal bones, SkinnedMeshRenderer, Animator, MonsterAI, and 3D AudioSource.")


if __name__ == "__main__":
    if "--controller-only" in sys.argv:
        generate_controller()
        print("[G2-02] Regenerated ScotomaMonster.controller only (prefab/mesh untouched).")
    else:
        generate_monster_textures_and_materials()
        generate_animations_and_controller()
        generate_monster_prefab()
        print("[G2-02] All skinned monster assets generated successfully.")
