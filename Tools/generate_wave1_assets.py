#!/usr/bin/env python3
"""
Wave 1 Asset Generator for SCOTOMA: Blind Angle
- G2-01: Self-contained PBR textures (BaseColor, Normal, MetalSmooth, AO),
         Wheel material, and complete MedicalTrolley.prefab preserving exact GUIDs/root fileIDs.
- G6-03: Official 1024x1024 App Icon and 1024x512 Studio Splash Logo textures + .meta files.
"""
import math
import os
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
UNITY = ROOT / "Unity" / "Scotoma_Project"
ASSETS = UNITY / "Assets"

# Preserved GUIDs matching existing M_MedicalTrolley.mat
GUID_TROLLEY_ALBEDO = "72a0c5131ca1ef84a849804718820c13"
GUID_TROLLEY_NORMAL = "79a8bea73345a6a4c9b0d2f8ced27278"
GUID_TROLLEY_METALSMOOTH = "1b185d0dfbc4b284d802abaa7bb9ecdb"
GUID_TROLLEY_AO = "68882c4d5c84d634e9b3fbcea1956eb7"
GUID_TROLLEY_MAT = "a6585b584e59ab544847c1417986955f"
GUID_WHEEL_MAT = "d1e2f3a4b5c6478990a1b2c3d4e5f601"

GUID_APP_ICON = "f1a2b3c4d5e64f708192a3b4c5d6e701"
GUID_SPLASH_LOGO = "f1a2b3c4d5e64f708192a3b4c5d6e702"

URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"


def write_texture_meta(meta_path: Path, guid: str, is_normal: bool = False,
                       srgb: bool = True, is_sprite: bool = False,
                       max_size: int = 1024, readable: bool = False):
    tex_type = 1 if is_normal else (8 if is_sprite else 0)
    sprite_mode = 1 if is_sprite else 0
    srgb_val = 0 if (is_normal or not srgb) else 1
    alpha_is_trans = 1 if is_sprite else 0
    readable_val = 1 if readable else 0
    mipmap_val = 0 if is_sprite else 1

    content = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: {mipmap_val}
    sRGBTexture: {srgb_val}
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
  isReadable: {readable_val}
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 2
    mipBias: 0
    wrapU: {1 if is_sprite else 0}
    wrapV: {1 if is_sprite else 0}
    wrapW: 0
  nPOTScale: {0 if is_sprite else 1}
  lightmap: 0
  compressionQuality: 50
  spriteMode: {sprite_mode}
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: {alpha_is_trans}
  spriteTessellationDetail: -1
  textureType: {tex_type}
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    meta_path.write_text(content, encoding="utf-8")


def generate_trolley_pbr_textures():
    tex_dir = ASSETS / "_Project" / "Materials" / "Floor3" / "Textures"
    tex_dir.mkdir(parents=True, exist_ok=True)

    size = 512
    rng = np.random.default_rng(20260301)

    # Brushed stainless steel directional grain + subtle clinical stain/wear
    fine_noise = rng.normal(0.0, 1.0, (size, size))
    row_streaks = rng.normal(0.0, 1.0, (size, 1))
    # Horizontal brushed streaks via simple moving average
    kernel = np.ones(17) / 17.0
    brushed = np.apply_along_axis(lambda r: np.convolve(r, kernel, mode="same"), 1, fine_noise)
    brushed = brushed * 0.65 + row_streaks * 0.35

    # Low-frequency mottled clinical oxidation / water-spot wear
    y_grid, x_grid = np.mgrid[0:size, 0:size] / float(size)
    wear = (
        0.5
        + 0.25 * np.sin(2.0 * math.pi * (x_grid * 2.0 + 0.13)) * np.cos(2.0 * math.pi * (y_grid * 3.0 - 0.21))
        + 0.15 * np.sin(2.0 * math.pi * (x_grid * 5.0 - y_grid * 4.0))
    )
    wear = np.clip(wear, 0.0, 1.0)

    # Edge weld/border darkening for AO and base color
    edge_x = np.minimum(x_grid, 1.0 - x_grid)
    edge_y = np.minimum(y_grid, 1.0 - y_grid)
    edge_dist = np.minimum(edge_x, edge_y)
    crevice = np.clip(edge_dist / 0.045, 0.55, 1.0)

    # 1. BaseColor (cool clinical brushed stainless steel with faint grime)
    base_val = np.clip(0.76 + brushed * 0.055 - (1.0 - wear) * 0.09, 0.35, 0.92) * crevice
    r = np.clip(base_val * 0.96, 0.0, 1.0)
    g = np.clip(base_val * 0.99, 0.0, 1.0)
    b = np.clip(base_val * 0.98, 0.0, 1.0)
    albedo = np.stack([r, g, b], axis=-1)
    albedo_img = Image.fromarray((albedo * 255).astype(np.uint8), mode="RGB")
    albedo_path = tex_dir / "MedicalTrolley_BaseColor.png"
    albedo_img.save(albedo_path)
    write_texture_meta(tex_dir / "MedicalTrolley_BaseColor.png.meta", GUID_TROLLEY_ALBEDO,
                       is_normal=False, srgb=True, max_size=1024)

    # 2. Normal Map from brushed heightfield
    height = brushed * 0.5 + wear * 0.25
    dx = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)
    dy = np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)
    strength = 1.6
    nx = -dx * strength
    ny = -dy * strength
    nz = np.ones_like(height)
    norm_len = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nx = (nx / norm_len) * 0.5 + 0.5
    ny = (ny / norm_len) * 0.5 + 0.5
    nz = (nz / norm_len) * 0.5 + 0.5
    normal_rgb = np.stack([nx, ny, nz], axis=-1)
    normal_img = Image.fromarray((np.clip(normal_rgb, 0, 1) * 255).astype(np.uint8), mode="RGB")
    normal_path = tex_dir / "MedicalTrolley_Normal.png"
    normal_img.save(normal_path)
    write_texture_meta(tex_dir / "MedicalTrolley_Normal.png.meta", GUID_TROLLEY_NORMAL,
                       is_normal=True, srgb=False, max_size=1024)

    # 3. MetallicGlossMap (R = Metallic ~0.82, A = Smoothness ~0.68 with brushed variation)
    metal = np.clip(0.84 - (1.0 - wear) * 0.14, 0.45, 0.94)
    smooth = np.clip(0.70 + brushed * 0.08 - (1.0 - wear) * 0.16, 0.28, 0.88)
    ms_rgba = np.stack([metal, metal, metal, smooth], axis=-1)
    ms_img = Image.fromarray((np.clip(ms_rgba, 0, 1) * 255).astype(np.uint8), mode="RGBA")
    ms_path = tex_dir / "MedicalTrolley_MetalSmooth.png"
    ms_img.save(ms_path)
    write_texture_meta(tex_dir / "MedicalTrolley_MetalSmooth.png.meta", GUID_TROLLEY_METALSMOOTH,
                       is_normal=False, srgb=False, max_size=1024)

    # 4. AO Map
    ao = np.clip(crevice * (0.92 + wear * 0.08), 0.45, 1.0)
    ao_img = Image.fromarray((ao * 255).astype(np.uint8), mode="L").convert("RGB")
    ao_path = tex_dir / "MedicalTrolley_AO.png"
    ao_img.save(ao_path)
    write_texture_meta(tex_dir / "MedicalTrolley_AO.png.meta", GUID_TROLLEY_AO,
                       is_normal=False, srgb=False, max_size=1024)

    # 5. Dark rubber wheel URP material
    wheel_mat_path = ASSETS / "_Project" / "Materials" / "Floor3" / "M_MedicalTrolley_Wheel.mat"
    wheel_mat = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: M_MedicalTrolley_Wheel
  m_Shader: {{fileID: 4800000, guid: {URP_LIT_SHADER_GUID}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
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
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
    - _AlphaClip: 0
    - _Cull: 2
    - _Metallic: 0.08
    - _ReceiveShadows: 1
    - _Smoothness: 0.24
    - _Surface: 0
    - _WorkflowMode: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: 0.11, g: 0.12, b: 0.13, a: 1}}
    - _Color: {{r: 0.11, g: 0.12, b: 0.13, a: 1}}
    - _EmissionColor: {{r: 0, g: 0, b: 0, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""
    wheel_mat_path.write_text(wheel_mat, encoding="utf-8")
    (wheel_mat_path.with_suffix(".mat.meta")).write_text(f"""fileFormatVersion: 2
guid: {GUID_WHEEL_MAT}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 2100000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")
    print("[G2-01] Generated PBR textures and wheel material.")


def build_medical_trolley_prefab():
    """
    Rebuilds MedicalTrolley.prefab preserving exact root GameObject/Transform fileIDs
    so all 6 PrefabInstances in Floor3_ExperimentLab.unity and Floor4_PatientWard.unity
    recover seamlessly with 0 missing references.
    Dimensions: width 0.78m (X), depth 0.48m (Z), height 0.95m (Y, wheels resting at y=0).
    """
    prefab_path = ASSETS / "_Project" / "Prefabs" / "Floor3" / "MedicalTrolley.prefab"

    root_go_id = 6233251815341595471
    root_tr_id = 5315429506598819110
    root_col_id = 5315429506598819999

    # Built-in mesh fileIDs from unity default resources
    CUBE = 10202
    CYLINDER = 10206

    # (name, mesh_id, pos(x,y,z), rot_quat(x,y,z,w), euler(x,y,z), scale(x,y,z), mat_guid)
    parts = [
        # 4 Corner Tubular Steel Legs (cylinder height=2 -> scale.y = 0.40 => 0.80m tall, y=0.10..0.90)
        ("Leg_FL", CYLINDER, (-0.36, 0.50, -0.21), (0, 0, 0, 1), (0, 0, 0), (0.024, 0.40, 0.024), GUID_TROLLEY_MAT),
        ("Leg_FR", CYLINDER, (0.36, 0.50, -0.21), (0, 0, 0, 1), (0, 0, 0), (0.024, 0.40, 0.024), GUID_TROLLEY_MAT),
        ("Leg_BL", CYLINDER, (-0.36, 0.50, 0.21), (0, 0, 0, 1), (0, 0, 0), (0.024, 0.40, 0.024), GUID_TROLLEY_MAT),
        ("Leg_BR", CYLINDER, (0.36, 0.50, 0.21), (0, 0, 0, 1), (0, 0, 0), (0.024, 0.40, 0.024), GUID_TROLLEY_MAT),

        # Lower Shelf Deck & Perimeter Lip (y = 0.25)
        ("Lower_Shelf_Deck", CUBE, (0.0, 0.25, 0.0), (0, 0, 0, 1), (0, 0, 0), (0.72, 0.022, 0.42), GUID_TROLLEY_MAT),
        ("Lower_Lip_Front", CUBE, (0.0, 0.275, -0.21), (0, 0, 0, 1), (0, 0, 0), (0.73, 0.032, 0.014), GUID_TROLLEY_MAT),
        ("Lower_Lip_Back", CUBE, (0.0, 0.275, 0.21), (0, 0, 0, 1), (0, 0, 0), (0.73, 0.032, 0.014), GUID_TROLLEY_MAT),
        ("Lower_Lip_Left", CUBE, (-0.36, 0.275, 0.0), (0, 0, 0, 1), (0, 0, 0), (0.014, 0.032, 0.42), GUID_TROLLEY_MAT),
        ("Lower_Lip_Right", CUBE, (0.36, 0.275, 0.0), (0, 0, 0, 1), (0, 0, 0), (0.014, 0.032, 0.42), GUID_TROLLEY_MAT),

        # Upper Main Shelf Deck & Raised Guard Lips (y = 0.78)
        ("Upper_Shelf_Deck", CUBE, (0.0, 0.78, 0.0), (0, 0, 0, 1), (0, 0, 0), (0.74, 0.026, 0.44), GUID_TROLLEY_MAT),
        ("Upper_Lip_Front", CUBE, (0.0, 0.808, -0.215), (0, 0, 0, 1), (0, 0, 0), (0.75, 0.036, 0.014), GUID_TROLLEY_MAT),
        ("Upper_Lip_Back", CUBE, (0.0, 0.808, 0.215), (0, 0, 0, 1), (0, 0, 0), (0.75, 0.036, 0.014), GUID_TROLLEY_MAT),
        ("Upper_Lip_Left", CUBE, (-0.365, 0.808, 0.0), (0, 0, 0, 1), (0, 0, 0), (0.014, 0.036, 0.43), GUID_TROLLEY_MAT),
        ("Upper_Lip_Right", CUBE, (0.365, 0.808, 0.0), (0, 0, 0, 1), (0, 0, 0), (0.014, 0.036, 0.43), GUID_TROLLEY_MAT),

        # Protective Guard Rails around upper shelf (y = 0.885)
        ("GuardRail_Back", CUBE, (0.0, 0.885, 0.21), (0, 0, 0, 1), (0, 0, 0), (0.72, 0.014, 0.014), GUID_TROLLEY_MAT),
        ("GuardRail_Front", CUBE, (0.0, 0.885, -0.21), (0, 0, 0, 1), (0, 0, 0), (0.72, 0.014, 0.014), GUID_TROLLEY_MAT),

        # Side Push Handles (top at y = 0.95m)
        ("Handle_Left_Bar", CYLINDER, (-0.38, 0.938, 0.0), (0.7071068, 0, 0, 0.7071068), (90, 0, 0), (0.024, 0.22, 0.024), GUID_TROLLEY_MAT),
        ("Handle_Right_Bar", CYLINDER, (0.38, 0.938, 0.0), (0.7071068, 0, 0, 0.7071068), (90, 0, 0), (0.024, 0.22, 0.024), GUID_TROLLEY_MAT),
        ("Handle_Left_PostF", CUBE, (-0.37, 0.915, -0.21), (0, 0, 0, 1), (0, 0, 0), (0.032, 0.055, 0.022), GUID_TROLLEY_MAT),
        ("Handle_Left_PostB", CUBE, (-0.37, 0.915, 0.21), (0, 0, 0, 1), (0, 0, 0), (0.032, 0.055, 0.022), GUID_TROLLEY_MAT),
        ("Handle_Right_PostF", CUBE, (0.37, 0.915, -0.21), (0, 0, 0, 1), (0, 0, 0), (0.032, 0.055, 0.022), GUID_TROLLEY_MAT),
        ("Handle_Right_PostB", CUBE, (0.37, 0.915, 0.21), (0, 0, 0, 1), (0, 0, 0), (0.032, 0.055, 0.022), GUID_TROLLEY_MAT),

        # Clinical Stainless Instrument Tray on Top Deck
        ("Instrument_Tray", CUBE, (-0.12, 0.805, 0.02), (0, 0.0871557, 0, 0.9961947), (0, 10, 0), (0.28, 0.024, 0.19), GUID_TROLLEY_MAT),

        # 4 Caster Forks + Dark Rubber Swivel Wheels (wheel diameter 0.08m, bottom flush at y=0.0)
        ("CasterFork_FL", CUBE, (-0.36, 0.085, -0.21), (0, 0, 0, 1), (0, 0, 0), (0.038, 0.045, 0.038), GUID_TROLLEY_MAT),
        ("CasterFork_FR", CUBE, (0.36, 0.085, -0.21), (0, 0, 0, 1), (0, 0, 0), (0.038, 0.045, 0.038), GUID_TROLLEY_MAT),
        ("CasterFork_BL", CUBE, (-0.36, 0.085, 0.21), (0, 0, 0, 1), (0, 0, 0), (0.038, 0.045, 0.038), GUID_TROLLEY_MAT),
        ("CasterFork_BR", CUBE, (0.36, 0.085, 0.21), (0, 0, 0, 1), (0, 0, 0), (0.038, 0.045, 0.038), GUID_TROLLEY_MAT),

        ("Wheel_FL", CYLINDER, (-0.36, 0.04, -0.21), (0, 0, 0.7071068, 0.7071068), (0, 0, 90), (0.08, 0.016, 0.08), GUID_WHEEL_MAT),
        ("Wheel_FR", CYLINDER, (0.36, 0.04, -0.21), (0, 0, 0.7071068, 0.7071068), (0, 0, 90), (0.08, 0.016, 0.08), GUID_WHEEL_MAT),
        ("Wheel_BL", CYLINDER, (-0.36, 0.04, 0.21), (0, 0, 0.7071068, 0.7071068), (0, 0, 90), (0.08, 0.016, 0.08), GUID_WHEEL_MAT),
        ("Wheel_BR", CYLINDER, (0.36, 0.04, 0.21), (0, 0, 0.7071068, 0.7071068), (0, 0, 90), (0.08, 0.016, 0.08), GUID_WHEEL_MAT),
    ]

    base_id = 7100000000000001000
    child_tr_ids = []
    blocks = []

    for idx, (name, mesh_id, pos, rot, euler, scl, mat_guid) in enumerate(parts):
        go_id = base_id + idx * 10 + 1
        tr_id = base_id + idx * 10 + 2
        mf_id = base_id + idx * 10 + 3
        mr_id = base_id + idx * 10 + 4
        child_tr_ids.append(tr_id)

        blocks.append(f"""--- !u!1 &{go_id}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {tr_id}}}
  - component: {{fileID: {mf_id}}}
  - component: {{fileID: {mr_id}}}
  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{tr_id}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  serializedVersion: 2
  m_LocalRotation: {{x: {rot[0]}, y: {rot[1]}, z: {rot[2]}, w: {rot[3]}}}
  m_LocalPosition: {{x: {pos[0]}, y: {pos[1]}, z: {pos[2]}}}
  m_LocalScale: {{x: {scl[0]}, y: {scl[1]}, z: {scl[2]}}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: {root_tr_id}}}
  m_LocalEulerAnglesHint: {{x: {euler[0]}, y: {euler[1]}, z: {euler[2]}}}
--- !u!33 &{mf_id}
MeshFilter:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Mesh: {{fileID: {mesh_id}, guid: 0000000000000000e000000000000000, type: 0}}
--- !u!23 &{mr_id}
MeshRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_CastShadows: 1
  m_ReceiveShadows: 1
  m_DynamicOccludee: 1
  m_StaticShadowCaster: 0
  m_MotionVectors: 1
  m_LightProbeUsage: 1
  m_ReflectionProbeUsage: 1
  m_RayTracingMode: 2
  m_RayTraceProcedural: 0
  m_RayTracingAccelStructBuildFlagsOverride: 0
  m_RayTracingAccelStructBuildFlags: 1
  m_SmallMeshCulling: 1
  m_ForceMeshLod: -1
  m_MeshLodSelectionBias: 0
  m_RenderingLayerMask: 1
  m_RendererPriority: 0
  m_Materials:
  - {{fileID: 2100000, guid: {mat_guid}, type: 2}}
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
  m_AdditionalVertexStreams: {{fileID: 0}}""")

    children_yaml = "\n".join(f"  - {{fileID: {cid}}}" for cid in child_tr_ids)

    prefab_yaml = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &{root_go_id}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {root_tr_id}}}
  - component: {{fileID: {root_col_id}}}
  m_Layer: 0
  m_Name: MedicalTrolley
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{root_tr_id}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {root_go_id}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children:
{children_yaml}
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!65 &{root_col_id}
BoxCollider:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {root_go_id}}}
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
  serializedVersion: 3
  m_Size: {{x: 0.80, y: 0.95, z: 0.50}}
  m_Center: {{x: 0, y: 0.475, z: 0}}
""" + "\n".join(blocks) + "\n"

    prefab_path.write_text(prefab_yaml, encoding="utf-8")
    print(f"[G2-01] Rebuilt {prefab_path} with {len(parts)} self-contained parts and BoxCollider.")


def generate_branding_icons():
    brand_dir = ASSETS / "_Project" / "UI" / "Branding"
    brand_dir.mkdir(parents=True, exist_ok=True)

    # 1. 1024x1024 App Icon: Dark clinical horror emblem — central blind-spot void + dual lateral eyes
    S = 1024
    y, x = np.mgrid[0:S, 0:S]
    cx, cy = S * 0.5, S * 0.5
    dist = np.sqrt((x - cx) ** 2 + (y - cy) ** 2) / (S * 0.5)

    bg_r = np.clip(10 + 18 * np.exp(-dist * 1.8), 0, 255)
    bg_g = np.clip(14 + 28 * np.exp(-dist * 1.8), 0, 255)
    bg_b = np.clip(18 + 30 * np.exp(-dist * 1.8), 0, 255)
    arr = np.stack([bg_r, bg_g, bg_b, np.full_like(bg_r, 255)], axis=-1).astype(np.uint8)
    icon = Image.fromarray(arr, mode="RGBA")
    draw = ImageDraw.Draw(icon, "RGBA")

    # Outer clinical bezel ring
    draw.ellipse((48, 48, S - 48, S - 48), outline=(48, 126, 124, 210), width=10)
    draw.ellipse((78, 78, S - 78, S - 78), outline=(28, 70, 74, 150), width=4)

    # Lateral danger arcs (20 deg to 160 deg on left & right representing lateral vision)
    draw.arc((116, 116, S - 116, S - 116), start=112, end=248, fill=(215, 58, 42, 220), width=20)
    draw.arc((116, 116, S - 116, S - 116), start=-68, end=68, fill=(215, 58, 42, 220), width=20)

    # Frontal blind spot safe cone arc (top & bottom cyan clinical reticle ticks)
    draw.arc((132, 132, S - 132, S - 132), start=250, end=290, fill=(78, 212, 204, 235), width=10)
    draw.arc((132, 132, S - 132, S - 132), start=70, end=110, fill=(78, 212, 204, 235), width=10)

    # Central dark scotoma blind-spot void (vertical clinical pupil gap)
    draw.ellipse((392, 270, 632, 754), fill=(5, 7, 10, 255), outline=(60, 145, 140, 180), width=5)

    # Left & Right protruding lateral eyes (crimson-amber glowing iris)
    for ex in (285, 739):
        ey = 512
        draw.ellipse((ex - 108, ey - 108, ex + 108, ey + 108), fill=(180, 38, 22, 70))
        draw.ellipse((ex - 80, ey - 80, ex + 80, ey + 80), fill=(228, 194, 132, 255), outline=(170, 44, 24, 255), width=7)
        draw.ellipse((ex - 44, ey - 44, ex + 44, ey + 44), fill=(196, 42, 22, 255))
        draw.ellipse((ex - 20, ey - 20, ex + 20, ey + 20), fill=(10, 8, 10, 255))
        draw.ellipse((ex - 30, ey - 32, ex - 10, ey - 12), fill=(255, 248, 230, 210))

    # Crosshair guide lines
    draw.line((512, 150, 512, 250), fill=(78, 212, 204, 200), width=5)
    draw.line((512, 774, 512, 874), fill=(78, 212, 204, 200), width=5)

    icon_path = brand_dir / "ScotomaAppIcon.png"
    icon.save(icon_path)
    write_texture_meta(brand_dir / "ScotomaAppIcon.png.meta", GUID_APP_ICON,
                       is_normal=False, srgb=True, is_sprite=False, max_size=1024)

    # 2. 1024x512 Studio Splash Logo (transparent background for Unity SplashScreen)
    W, H = 1024, 512
    splash = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sdraw = ImageDraw.Draw(splash, "RGBA")

    # Mini emblem on top center
    em_cx, em_cy = W // 2, 165
    sdraw.arc((em_cx - 105, em_cy - 105, em_cx + 105, em_cy + 105), start=112, end=248, fill=(215, 58, 42, 235), width=8)
    sdraw.arc((em_cx - 105, em_cy - 105, em_cx + 105, em_cy + 105), start=-68, end=68, fill=(215, 58, 42, 235), width=8)
    sdraw.arc((em_cx - 96, em_cy - 96, em_cx + 96, em_cy + 96), start=250, end=290, fill=(78, 212, 204, 240), width=5)
    sdraw.arc((em_cx - 96, em_cy - 96, em_cx + 96, em_cy + 96), start=70, end=110, fill=(78, 212, 204, 240), width=5)
    for ox in (-56, 56):
        sdraw.ellipse((em_cx + ox - 24, em_cy - 24, em_cx + ox + 24, em_cy + 24), fill=(228, 194, 132, 255), outline=(180, 42, 24, 255), width=3)
        sdraw.ellipse((em_cx + ox - 11, em_cy - 11, em_cx + ox + 11, em_cy + 11), fill=(18, 12, 14, 255))

    # Crisp typography using bundled IBM Plex Sans KR Bold
    font_path = ASSETS / "_Project" / "Resources" / "Fonts" / "ScotomaUI_Sans_Bold.ttf"
    if font_path.exists():
        title_font = ImageFont.truetype(str(font_path), 76)
        sub_font = ImageFont.truetype(str(font_path), 26)
    else:
        title_font = ImageFont.load_default()
        sub_font = ImageFont.load_default()

    title_txt = "SCOTOMA STUDIO"
    tb = sdraw.textbbox((0, 0), title_txt, font=title_font)
    tw = tb[2] - tb[0]
    sdraw.text(((W - tw) // 2, 295), title_txt, font=title_font, fill=(235, 242, 242, 255))

    sub_txt = "BLIND ANGLE  //  CLINICAL HORROR DIVISION"
    sb = sdraw.textbbox((0, 0), sub_txt, font=sub_font)
    sw = sb[2] - sb[0]
    sdraw.text(((W - sw) // 2, 392), sub_txt, font=sub_font, fill=(96, 196, 190, 220))

    splash_path = brand_dir / "ScotomaSplashLogo.png"
    splash.save(splash_path)
    write_texture_meta(brand_dir / "ScotomaSplashLogo.png.meta", GUID_SPLASH_LOGO,
                       is_normal=False, srgb=True, is_sprite=True, max_size=1024)
    print("[G6-03] Generated ScotomaAppIcon.png and ScotomaSplashLogo.png.")


def cleanup_empty_cgtrader_dir():
    cg_dir = ASSETS / "ThirdParty" / "CGTrader" / "MedicalTrolley"
    if cg_dir.exists():
        for root_dir, dirs, files in os.walk(cg_dir, topdown=False):
            p = Path(root_dir)
            try:
                if not any(p.iterdir()):
                    p.rmdir()
            except OSError:
                pass


if __name__ == "__main__":
    generate_trolley_pbr_textures()
    build_medical_trolley_prefab()
    generate_branding_icons()
    cleanup_empty_cgtrader_dir()
    print("[Wave1] All Wave 1 visual assets generated successfully.")
