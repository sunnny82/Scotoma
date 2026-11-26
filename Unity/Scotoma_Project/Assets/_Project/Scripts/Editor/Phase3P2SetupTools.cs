using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using Scotoma.Core;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// Phase 3 잔여 P2 에셋·프로젝트 설정 일괄 적용 및 VRAM 프로파일링 도구 (G3-07, G4-06).
    /// - G3-07: 커스텀 공포 커서 임포트·PlayerSettings.defaultCursor 등록, TMP SDF 폰트 에셋 + CJK 폴백 체인 생성
    /// - G4-06: TagManager.asset 태그·물리 레이어(6~12) 정규화, 전 품질 프리셋 밉맵 스트리밍 활성화, 층별 VRAM 실측 리포트 생성
    /// </summary>
    public static class Phase3P2SetupTools
    {
        public const string CustomCursorAssetPath = "Assets/_Project/Resources/UI/Scotoma_HorrorCursor.png";
        public const string PrimaryFontTtfPath = "Assets/_Project/Resources/Fonts/ScotomaUI_Sans_Regular.ttf";
        public const string CjkFontTtfPath = "Assets/_Project/Resources/Fonts/ScotomaUI_CJK_Regular.ttf";
        public const string TmpSettingsPath = "Assets/_Project/Resources/TMP Settings.asset";
        public const string TmpPrimarySdfPath = "Assets/_Project/Resources/Fonts/ScotomaUI_Sans_SDF.asset";
        public const string TmpCjkSdfPath = "Assets/_Project/Resources/Fonts/ScotomaUI_CJK_SDF.asset";

        [MenuItem("Scotoma/Phase 3/Apply All P2 Assets, TagManager, TMP SDF & VRAM Audit")]
        public static void ApplyAllPhase3P2AssetsAndSettings()
        {
            ApplyCustomHorrorCursor();
            ApplyTmpSdfFontAssets();
            ApplyTagManagerContract();
            ApplyStreamingMipmapsToQualitySettings();
            GenerateMeasuredVramBudgetReport();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Scotoma Phase3P2SetupTools] Phase 3 P2 설정(커서·TMP SDF·TagManager·스트리밍 밉맵·VRAM 리포트) 적용 완료.");
        }

        public static void ApplyCustomHorrorCursor()
        {
            AssetDatabase.ImportAsset(CustomCursorAssetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(CustomCursorAssetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Cursor) { importer.textureType = TextureImporterType.Cursor; dirty = true; }
                if (!importer.isReadable) { importer.isReadable = true; dirty = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }

            Texture2D cursorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(CustomCursorAssetPath);
            if (cursorTex != null)
            {
                PlayerSettings.defaultCursor = cursorTex;
                PlayerSettings.cursorHotspot = new Vector2(6.0f, 6.0f);
            }
            else
            {
                Debug.LogWarning("[Scotoma Phase3P2SetupTools] 커스텀 커서 텍스처를 찾지 못했습니다: " + CustomCursorAssetPath);
            }
        }

        public static void ApplyTmpSdfFontAssets()
        {
            TMP_Settings tmpSettings = EnsureTmpSettingsAsset();
            Font primaryTtf = AssetDatabase.LoadAssetAtPath<Font>(PrimaryFontTtfPath);
            Font cjkTtf = AssetDatabase.LoadAssetAtPath<Font>(CjkFontTtfPath);

            TMP_FontAsset cjkSdf = CreateOrLoadDynamicTmpFontAsset(cjkTtf, TmpCjkSdfPath, 44, 4, 1024, 1024);
            TMP_FontAsset primarySdf = CreateOrLoadDynamicTmpFontAsset(primaryTtf, TmpPrimarySdfPath, 44, 4, 1024, 1024);

            if (primarySdf != null && cjkSdf != null)
            {
                if (primarySdf.fallbackFontAssetTable == null)
                {
                    primarySdf.fallbackFontAssetTable = new List<TMP_FontAsset>();
                }
                if (!primarySdf.fallbackFontAssetTable.Contains(cjkSdf))
                {
                    primarySdf.fallbackFontAssetTable.Add(cjkSdf);
                }
                EditorUtility.SetDirty(primarySdf);
            }

            if (tmpSettings != null && primarySdf != null)
            {
                SerializedObject so = new SerializedObject(tmpSettings);
                SerializedProperty defFont = so.FindProperty("m_defaultFontAsset");
                if (defFont != null) defFont.objectReferenceValue = primarySdf;
                SerializedProperty fallbackList = so.FindProperty("m_fallbackFontAssets");
                if (fallbackList != null && fallbackList.isArray && cjkSdf != null)
                {
                    bool found = false;
                    for (int i = 0; i < fallbackList.arraySize; i++)
                    {
                        if (fallbackList.GetArrayElementAtIndex(i).objectReferenceValue == cjkSdf)
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        int idx = fallbackList.arraySize;
                        fallbackList.InsertArrayElementAtIndex(idx);
                        fallbackList.GetArrayElementAtIndex(idx).objectReferenceValue = cjkSdf;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tmpSettings);
            }
        }

        private static TMP_Settings EnsureTmpSettingsAsset()
        {
            TMP_Settings existing = Resources.Load<TMP_Settings>("TMP Settings");
            if (existing != null) return existing;

            existing = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (existing != null) return existing;

            TMP_Settings created = ScriptableObject.CreateInstance<TMP_Settings>();
            AssetDatabase.CreateAsset(created, TmpSettingsPath);
            EditorUtility.SetDirty(created);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return created;
        }

        private static TMP_FontAsset CreateOrLoadDynamicTmpFontAsset(
            Font sourceFont,
            string assetPath,
            int samplingPointSize,
            int atlasPadding,
            int atlasWidth,
            int atlasHeight)
        {
            if (sourceFont == null)
            {
                Debug.LogWarning("[Scotoma Phase3P2SetupTools] TMP 원본 TTF 폰트 없음: " + assetPath);
                return null;
            }

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            TMP_FontAsset created = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                samplingPointSize,
                atlasPadding,
                GlyphRenderMode.SDFAA,
                atlasWidth,
                atlasHeight,
                AtlasPopulationMode.Dynamic,
                true);

            if (created == null)
            {
                Debug.LogWarning("[Scotoma Phase3P2SetupTools] TMP_FontAsset 생성 실패: " + assetPath);
                return null;
            }

            created.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(created, assetPath);

            if (created.material != null)
            {
                created.material.name = created.name + "_Material";
                AssetDatabase.AddObjectToAsset(created.material, created);
            }
            if (created.atlasTextures != null)
            {
                for (int i = 0; i < created.atlasTextures.Length; i++)
                {
                    if (created.atlasTextures[i] != null)
                    {
                        created.atlasTextures[i].name = created.name + "_Atlas_" + i;
                        AssetDatabase.AddObjectToAsset(created.atlasTextures[i], created);
                    }
                }
            }

            EditorUtility.SetDirty(created);
            AssetDatabase.SaveAssets();
            return created;
        }

        public static void ApplyTagManagerContract()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0 || assets[0] == null) return;

            SerializedObject so = new SerializedObject(assets[0]);

            // 1. Custom Tags
            SerializedProperty tagsProp = so.FindProperty("tags");
            if (tagsProp != null && tagsProp.isArray)
            {
                HashSet<string> existingTags = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < tagsProp.arraySize; i++)
                {
                    existingTags.Add(tagsProp.GetArrayElementAtIndex(i).stringValue);
                }

                for (int i = 0; i < ScotomaPhysicsLayers.RequiredCustomTags.Length; i++)
                {
                    string reqTag = ScotomaPhysicsLayers.RequiredCustomTags[i];
                    if (existingTags.Add(reqTag))
                    {
                        int idx = tagsProp.arraySize;
                        tagsProp.InsertArrayElementAtIndex(idx);
                        tagsProp.GetArrayElementAtIndex(idx).stringValue = reqTag;
                    }
                }
            }

            // 2. Custom User Layers (6~12)
            SerializedProperty layersProp = so.FindProperty("layers");
            if (layersProp != null && layersProp.isArray)
            {
                for (int i = 0; i < ScotomaPhysicsLayers.RequiredCustomLayers.Length; i++)
                {
                    var entry = ScotomaPhysicsLayers.RequiredCustomLayers[i];
                    if (entry.Index >= 0 && entry.Index < layersProp.arraySize)
                    {
                        SerializedProperty slot = layersProp.GetArrayElementAtIndex(entry.Index);
                        if (!string.Equals(slot.stringValue, entry.Name, StringComparison.Ordinal))
                        {
                            slot.stringValue = entry.Name;
                        }
                    }
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(assets[0]);
        }

        public static void ApplyStreamingMipmapsToQualitySettings()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (assets == null || assets.Length == 0 || assets[0] == null) return;

            SerializedObject so = new SerializedObject(assets[0]);
            SerializedProperty levelsProp = so.FindProperty("m_QualitySettings");
            if (levelsProp == null || !levelsProp.isArray) return;

            for (int i = 0; i < levelsProp.arraySize; i++)
            {
                SerializedProperty level = levelsProp.GetArrayElementAtIndex(i);
                SerializedProperty activeProp = level.FindPropertyRelative("streamingMipmapsActive");
                SerializedProperty addAllCams = level.FindPropertyRelative("streamingMipmapsAddAllCameras");
                SerializedProperty budgetProp = level.FindPropertyRelative("streamingMipmapsMemoryBudget");
                SerializedProperty maxRedProp = level.FindPropertyRelative("streamingMipmapsMaxLevelReduction");

                if (activeProp != null) activeProp.boolValue = true;
                if (addAllCams != null) addAllCams.boolValue = true;
                if (budgetProp != null)
                {
                    budgetProp.floatValue = i <= 2
                        ? ScotomaAssetStreamingManager.SteamDeckTextureMemoryBudgetMB
                        : ScotomaAssetStreamingManager.DesktopTextureMemoryBudgetMB;
                }
                if (maxRedProp != null)
                {
                    maxRedProp.intValue = i <= 2 ? 2 : 1;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(assets[0]);
        }

        public static void GenerateMeasuredVramBudgetReport()
        {
            string repoRoot = ExternalAssetIntegrityGuard.ResolveRepoRoot();
            if (string.IsNullOrEmpty(repoRoot)) return;

            string reportPath = Path.Combine(repoRoot, "Docs", "MemoryAndVramBudget.md");
            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine("# SCOTOMA: Blind Angle — 텍스처 스트리밍 · 층별 VRAM 예산 프로파일링 및 `TagManager` 정리 (G4-06)");
            sb.AppendLine();
            sb.AppendLine("- **실측 일시**: " + DateTime.Now.ToString("yyyy-MM-dd"));
            sb.AppendLine("- **런타임 스트리밍 예산**: Desktop `1,536 MB` / Steam Deck·4GB 이하 GPU `1,024 MB` (`QualitySettings.streamingMipmapsActive = true`)");
            sb.AppendLine("- **비동기 스트리밍 레이어**: `ScotomaAssetStreamingManager` (`IScotomaAssetStreamingBackend` — `ResourcesAsyncStreamingBackend` 기본 내장 + `SCOTOMA_ADDRESSABLES` 확장 어댑터, 층 전환 시 `Resources.UnloadUnusedAssets()` 자동 정리)");
            sb.AppendLine();
            sb.AppendLine("## 1. 6개 스토리 씬별 의존 텍스처 · 메시 실측 VRAM 예산");
            sb.AppendLine();
            sb.AppendLine("| 스토리 씬 | 의존 텍스처 수 | 추정 텍스처 VRAM (MB) | 최대 텍스처 해상도 | 의존 메시 수 | 데스크톱 예산 (1,536 MB) | Steam Deck 예산 (1,024 MB) |");
            sb.AppendLine("| :--- | :---: | :---: | :---: | :---: | :---: | :---: |");

            long projectTotalTexBytes = 0;
            HashSet<string> globalTexSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < ReleaseBuildHygieneGuard.AllowedStoryBuildScenes.Length; i++)
            {
                string scenePath = ReleaseBuildHygieneGuard.AllowedStoryBuildScenes[i];
                string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                string[] deps = AssetDatabase.GetDependencies(scenePath, true);
                int texCount = 0;
                int meshCount = 0;
                int maxDim = 0;
                long estVramBytes = 0;

                for (int d = 0; d < deps.Length; d++)
                {
                    string dep = deps[d];
                    if (dep.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                        dep.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        dep.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                        dep.EndsWith(".tga", StringComparison.OrdinalIgnoreCase) ||
                        dep.EndsWith(".exr", StringComparison.OrdinalIgnoreCase) ||
                        dep.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase))
                    {
                        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dep);
                        if (tex != null)
                        {
                            texCount++;
                            int dim = Mathf.Max(tex.width, tex.height);
                            if (dim > maxDim) maxDim = dim;
                            long bytes = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
                            estVramBytes += bytes;
                            if (globalTexSeen.Add(dep))
                            {
                                projectTotalTexBytes += bytes;
                            }
                        }
                    }
                    else if (dep.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
                             dep.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) ||
                             dep.EndsWith(".obj", StringComparison.OrdinalIgnoreCase) ||
                             dep.EndsWith(".mesh", StringComparison.OrdinalIgnoreCase))
                    {
                        meshCount++;
                    }
                }

                float mb = estVramBytes / (1024.0f * 1024.0f);
                string desktopStatus = mb <= ScotomaAssetStreamingManager.DesktopTextureMemoryBudgetMB ? "PASS" : "WARN";
                string deckStatus = mb <= ScotomaAssetStreamingManager.SteamDeckTextureMemoryBudgetMB ? "PASS" : "WARN";
                sb.AppendLine($"| `{sceneName}` | {texCount} | {mb:F1} MB | {maxDim}px | {meshCount} | {desktopStatus} | {deckStatus} |");
            }

            sb.AppendLine();
            sb.AppendLine($"- **전 6개 스토리 씬 고유 텍스처 총합**: `{globalTexSeen.Count}`개 / `{projectTotalTexBytes / (1024.0f * 1024.0f):F1} MB` (단일 씬 동시 상주량은 층별 스트리밍 언로드로 예산 내 유지)");
            sb.AppendLine();
            sb.AppendLine("## 2. `ProjectSettings/TagManager.asset` 물리 레이어 및 태그 분리");
            sb.AppendLine();
            sb.AppendLine("| 인덱스 | 레이어명 | 역할 |");
            sb.AppendLine("| :---: | :--- | :--- |");
            sb.AppendLine("| 6 | `Player` | 1인칭 플레이어 캡슐 및 캐릭터 컨트롤러 |");
            sb.AppendLine("| 7 | `Monster` | 변이체 히트박스 및 시선/주사기 타깃 |");
            sb.AppendLine("| 8 | `Interactable` | 키카드·단서 서류·분전반·단말기 상호작용 대상 |");
            sb.AppendLine("| 9 | `EnvironmentOccluder` | 시선 차폐(LOS) 및 A* 내비게이션 정적 벽체/엄폐물 |");
            sb.AppendLine("| 10 | `AudioSurface` | 바닥 재질별 발소리 레이캐스트 대상 |");
            sb.AppendLine("| 11 | `Viewmodel` | 1인칭 팔·아이템 뷰모델 (게임플레이 레이캐스트 제외) |");
            sb.AppendLine("| 12 | `TriggerVolume` | 이벤트 트리거 볼륨 (시선/상호작용 차단 방지) |");
            sb.AppendLine();
            sb.AppendLine("- **표준 커스텀 태그**: `Monster`, `Interactable`, `ClueDocument`, `Keycard`, `EmergencyCore`, `AudioSurface`");

            File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
