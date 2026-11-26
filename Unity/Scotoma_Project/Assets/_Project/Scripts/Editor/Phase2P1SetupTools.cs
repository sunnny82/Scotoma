using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Scotoma.Core;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// Phase 2 잔여 P1 에셋/렌더링/셰이더/씬 일괄 설정 도구 (G2-06, G4-05, G4-07, G5-03, G6-05).
    /// 메뉴 실행 시 URP RendererFeatures(SSAO·Decal), 4F ReflectionProbe 3종, Linear 색공간,
    /// ShaderVariantCollection + ScotomaShaderRegistry + GraphicsSettings.m_PreloadedShaders,
    /// IL2CPP/Stripping/CrashReport/Analytics 차단을 멱등(idempotent)하게 적용합니다.
    /// </summary>
    public static class Phase2P1SetupTools
    {
        public const string ShaderRegistryAssetPath = "Assets/_Project/Resources/Materials/ScotomaShaderRegistry.asset";
        public const string PreloadVariantsAssetPath = "Assets/_Project/Settings/ScotomaPreloadVariants.shadervariants";
        public const string LitTemplateMatPath = "Assets/_Project/Resources/Materials/M_RuntimeLit_Template.mat";
        public const string LitEmissionTemplateMatPath = "Assets/_Project/Resources/Materials/M_RuntimeLitEmission_Template.mat";
        public const string ParticlesUnlitTemplateMatPath = "Assets/_Project/Resources/Materials/M_RuntimeParticlesUnlit_Template.mat";
        public const string UniversalRendererDataPath = "Assets/_Project/Settings/UniversalRendererData.asset";
        public const string Floor4ScenePath = "Assets/_Project/Scenes/Floor4_PatientWard.unity";

        private static readonly string[] HighQualityUrpAssetPaths =
        {
            "Assets/_Project/Settings/UniversalRenderPipelineAsset.asset",
            "Assets/_Project/Settings/Quality/URP_3_High.asset",
            "Assets/_Project/Settings/Quality/URP_4_VeryHigh.asset"
        };

        [MenuItem("Scotoma/Phase 2/Apply All P1 Rendering & Shader Assets (G2-06 & G4-07)")]
        public static void ApplyAllPhase2P1AssetsAndSettings()
        {
            ApplyPlayerAndBuildSettings();
            ApplyShaderRegistryAndPreloadCollection();
            ApplyUrpRendererFeaturesAndQualityAssets();
            ApplyFloor4ReflectionProbes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Scotoma Phase2P1SetupTools] G2-06 / G4-05 / G4-07 / G5-03 / G6-05 에셋 및 설정 적용 완료.");
        }

        private static void ApplyPlayerAndBuildSettings()
        {
            // G2-06: Linear 색공간 + 선형 광원 강도
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
            }
            GraphicsSettings.lightsUseLinearIntensity = true;

            // G4-05: Windows Standalone IL2CPP + Low Stripping + Release + MethodOnly Stacktrace
            NamedBuildTarget standalone = NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(standalone, ManagedStrippingLevel.Low);
            PlayerSettings.SetIl2CppCompilerConfiguration(standalone, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppStacktraceInformation(standalone, Il2CppStacktraceInformation.MethodOnly);

            // G6-05: SENTIS_ANALYTICS_ENABLED 심볼 제거 (APP_UI_EDITOR_ONLY만 유지)
            string defines = PlayerSettings.GetScriptingDefineSymbols(standalone);
            if (!string.IsNullOrEmpty(defines) && defines.Contains("SENTIS_ANALYTICS_ENABLED"))
            {
                string[] parts = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                System.Collections.Generic.List<string> kept = new System.Collections.Generic.List<string>();
                for (int i = 0; i < parts.Length; i++)
                {
                    string p = parts[i].Trim();
                    if (!string.Equals(p, "SENTIS_ANALYTICS_ENABLED", StringComparison.Ordinal))
                    {
                        kept.Add(p);
                    }
                }
                PlayerSettings.SetScriptingDefineSymbols(standalone, string.Join(";", kept));
            }

            // G5-03 / G6-05: ProjectSettings.asset 직렬화 필드 직접 정합
            UnityEngine.Object[] psAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (psAssets != null && psAssets.Length > 0 && psAssets[0] != null)
            {
                SerializedObject psSo = new SerializedObject(psAssets[0]);
                SerializedProperty submitProp = psSo.FindProperty("submitAnalytics");
                if (submitProp != null) submitProp.boolValue = false;
                SerializedProperty crashProp = psSo.FindProperty("enableCrashReportAPI");
                if (crashProp != null) crashProp.boolValue = true;
                psSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ApplyShaderRegistryAndPreloadCollection()
        {
            EnsureAssetFolder("Assets/_Project/Resources");
            EnsureAssetFolder("Assets/_Project/Resources/Materials");
            EnsureAssetFolder("Assets/_Project/Settings");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? urpLit;
            Shader urpParticlesUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? urpUnlit;

            Material litTemplate = CreateOrUpdateMaterial(LitTemplateMatPath, urpLit, false);
            Material litEmissionTemplate = CreateOrUpdateMaterial(LitEmissionTemplateMatPath, urpLit, true);
            Material particlesTemplate = CreateOrUpdateMaterial(ParticlesUnlitTemplateMatPath, urpParticlesUnlit, false);

            ShaderVariantCollection svc = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(PreloadVariantsAssetPath);
            if (svc == null)
            {
                svc = new ShaderVariantCollection();
                AssetDatabase.CreateAsset(svc, PreloadVariantsAssetPath);
            }
            svc.Clear();

            TryAddVariant(svc, urpLit, PassType.ScriptableRenderPipeline);
            TryAddVariant(svc, urpLit, PassType.ScriptableRenderPipeline, "_EMISSION");
            TryAddVariant(svc, urpLit, PassType.ScriptableRenderPipeline, "_NORMALMAP");
            TryAddVariant(svc, urpLit, PassType.ScriptableRenderPipeline, "_NORMALMAP", "_EMISSION");
            TryAddVariant(svc, urpLit, PassType.ShadowCaster);
            TryAddVariant(svc, urpUnlit, PassType.ScriptableRenderPipeline);
            TryAddVariant(svc, urpParticlesUnlit, PassType.ScriptableRenderPipeline);
            EditorUtility.SetDirty(svc);

            ScotomaShaderRegistry reg = AssetDatabase.LoadAssetAtPath<ScotomaShaderRegistry>(ShaderRegistryAssetPath);
            if (reg == null)
            {
                reg = ScriptableObject.CreateInstance<ScotomaShaderRegistry>();
                AssetDatabase.CreateAsset(reg, ShaderRegistryAssetPath);
            }

            SerializedObject regSo = new SerializedObject(reg);
            regSo.FindProperty("urpLitShader").objectReferenceValue = urpLit;
            regSo.FindProperty("urpUnlitShader").objectReferenceValue = urpUnlit;
            regSo.FindProperty("urpParticlesUnlitShader").objectReferenceValue = urpParticlesUnlit;
            regSo.FindProperty("litTemplateMaterial").objectReferenceValue = litTemplate;
            regSo.FindProperty("litEmissionTemplateMaterial").objectReferenceValue = litEmissionTemplate;
            regSo.FindProperty("particlesUnlitTemplateMaterial").objectReferenceValue = particlesTemplate;
            regSo.FindProperty("preloadVariantCollection").objectReferenceValue = svc;
            regSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(reg);

            // GraphicsSettings.m_PreloadedShaders에 등록
            UnityEngine.Object[] gsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gsAssets != null && gsAssets.Length > 0 && gsAssets[0] != null)
            {
                SerializedObject gsSo = new SerializedObject(gsAssets[0]);
                SerializedProperty preloaded = gsSo.FindProperty("m_PreloadedShaders");
                if (preloaded != null && preloaded.isArray)
                {
                    bool alreadyListed = false;
                    for (int i = 0; i < preloaded.arraySize; i++)
                    {
                        if (preloaded.GetArrayElementAtIndex(i).objectReferenceValue == svc)
                        {
                            alreadyListed = true;
                            break;
                        }
                    }
                    if (!alreadyListed)
                    {
                        int idx = preloaded.arraySize;
                        preloaded.InsertArrayElementAtIndex(idx);
                        preloaded.GetArrayElementAtIndex(idx).objectReferenceValue = svc;
                    }
                }
                SerializedProperty linearProp = gsSo.FindProperty("m_LightsUseLinearIntensity");
                if (linearProp != null) linearProp.boolValue = true;
                gsSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ApplyUrpRendererFeaturesAndQualityAssets()
        {
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UniversalRendererDataPath);
            if (rendererData != null)
            {
                EnsureRendererFeature(rendererData, "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime", "ScreenSpaceAmbientOcclusion", ConfigureSsaoFeature);
                EnsureRendererFeature(rendererData, "UnityEngine.Rendering.Universal.DecalRendererFeature, Unity.RenderPipelines.Universal.Runtime", "DecalRendererFeature", null);
                rendererData.SetDirty();
                EditorUtility.SetDirty(rendererData);
            }

            for (int i = 0; i < HighQualityUrpAssetPaths.Length; i++)
            {
                UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighQualityUrpAssetPaths[i]);
                if (urpAsset == null) continue;

                SerializedObject so = new SerializedObject(urpAsset);
                SetBoolIfExists(so, "m_SoftShadowsSupported", true);
                SetBoolIfExists(so, "m_AdditionalLightShadowsSupported", true);
                SetBoolIfExists(so, "m_ReflectionProbeBlending", true);
                SetBoolIfExists(so, "m_ReflectionProbeBoxProjection", true);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urpAsset);
            }
        }

        private static void EnsureRendererFeature(UniversalRendererData rendererData, string qualifiedTypeName, string featureName, Action<ScriptableRendererFeature> configure)
        {
            Type featureType = Type.GetType(qualifiedTypeName);
            if (featureType == null)
            {
                Debug.LogWarning($"[Scotoma Phase2P1SetupTools] RendererFeature 타입을 찾지 못했습니다: {qualifiedTypeName}");
                return;
            }

            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                ScriptableRendererFeature existing = rendererData.rendererFeatures[i];
                if (existing != null && featureType.IsInstanceOfType(existing))
                {
                    existing.SetActive(true);
                    configure?.Invoke(existing);
                    EditorUtility.SetDirty(existing);
                    return;
                }
            }

            ScriptableRendererFeature created = ScriptableObject.CreateInstance(featureType) as ScriptableRendererFeature;
            if (created == null) return;
            created.name = featureName;
            created.SetActive(true);
            configure?.Invoke(created);

            AssetDatabase.AddObjectToAsset(created, rendererData);
            AssetDatabase.SaveAssets();

            SerializedObject so = new SerializedObject(rendererData);
            SerializedProperty featuresProp = so.FindProperty("m_RendererFeatures");
            SerializedProperty mapProp = so.FindProperty("m_RendererFeatureMap");

            int idx = featuresProp.arraySize;
            featuresProp.InsertArrayElementAtIndex(idx);
            featuresProp.GetArrayElementAtIndex(idx).objectReferenceValue = created;

            if (mapProp != null && mapProp.isArray)
            {
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(created, out _, out long localId))
                {
                    int mapIdx = mapProp.arraySize;
                    mapProp.InsertArrayElementAtIndex(mapIdx);
                    mapProp.GetArrayElementAtIndex(mapIdx).longValue = localId;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(created);
            EditorUtility.SetDirty(rendererData);
        }

        private static void ConfigureSsaoFeature(ScriptableRendererFeature ssao)
        {
            if (ssao == null) return;
            SerializedObject so = new SerializedObject(ssao);
            SerializedProperty settings = so.FindProperty("m_Settings");
            if (settings != null)
            {
                SetFloatIfExists(settings, "Intensity", 0.55f);
                SetFloatIfExists(settings, "Radius", 0.35f);
                SetFloatIfExists(settings, "DirectLightingStrength", 0.25f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ApplyFloor4ReflectionProbes()
        {
            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), Floor4ScenePath)))
            {
                return;
            }

            string previousScenePath = SceneManager.GetActiveScene().path;
            Scene floor4Scene = EditorSceneManager.OpenScene(Floor4ScenePath, OpenSceneMode.Single);

            EnsureReflectionProbe(floor4Scene, "ReflectionProbe_4F_Corridor", new Vector3(0.0f, 2.2f, 12.0f), new Vector3(14.0f, 5.0f, 22.0f));
            EnsureReflectionProbe(floor4Scene, "ReflectionProbe_4F_Isolation", new Vector3(4.95f, 2.2f, 25.0f), new Vector3(12.0f, 5.0f, 14.0f));
            EnsureReflectionProbe(floor4Scene, "ReflectionProbe_4F_Nursing", new Vector3(-5.0f, 2.2f, 36.0f), new Vector3(12.0f, 5.0f, 14.0f));

            EditorSceneManager.MarkSceneDirty(floor4Scene);
            EditorSceneManager.SaveScene(floor4Scene);

            if (!string.IsNullOrEmpty(previousScenePath) && !string.Equals(previousScenePath, Floor4ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
        }

        private static void EnsureReflectionProbe(Scene scene, string probeName, Vector3 position, Vector3 boxSize)
        {
            GameObject existing = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == probeName)
                {
                    existing = roots[i];
                    break;
                }
            }

            GameObject host = existing != null ? existing : new GameObject(probeName);
            host.transform.position = position;
            ReflectionProbe probe = host.GetComponent<ReflectionProbe>();
            if (probe == null)
            {
                probe = host.AddComponent<ReflectionProbe>();
            }
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.boxProjection = true;
            probe.size = boxSize;
            probe.resolution = 256;
            probe.intensity = 0.75f;
            probe.hdr = true;
        }

        private static Material CreateOrUpdateMaterial(string assetPath, Shader shader, bool withEmission)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (withEmission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.25f, 0.25f, 0.25f, 1.0f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void TryAddVariant(ShaderVariantCollection svc, Shader shader, PassType passType, params string[] keywords)
        {
            if (svc == null || shader == null) return;
            try
            {
                ShaderVariantCollection.ShaderVariant variant = keywords != null && keywords.Length > 0
                    ? new ShaderVariantCollection.ShaderVariant(shader, passType, keywords)
                    : new ShaderVariantCollection.ShaderVariant(shader, passType);
                svc.Add(variant);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Scotoma Phase2P1SetupTools] ShaderVariant 스킵({shader.name}/{passType}): {ex.Message}");
            }
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            int slash = folderPath.LastIndexOf('/');
            if (slash <= 0) return;
            string parent = folderPath.Substring(0, slash);
            string child = folderPath.Substring(slash + 1);
            EnsureAssetFolder(parent);
            AssetDatabase.CreateFolder(parent, child);
        }

        private static void SetBoolIfExists(SerializedObject so, string propName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Boolean)
            {
                prop.boolValue = value;
            }
        }

        private static void SetFloatIfExists(SerializedProperty parent, string relativeName, float value)
        {
            SerializedProperty prop = parent.FindPropertyRelative(relativeName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Float)
            {
                prop.floatValue = value;
            }
        }
    }
}
