using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Scotoma.Core;
using Scotoma.EditorScripts;
using Scotoma.Interaction;

namespace Scotoma.Tests.EditMode
{
    public sealed class ScotomaPhase2P1EditModeTests
    {
        private string tempDir;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "ScotomaP1Tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempDir);
            ScotomaCrashDiagnostics.SetCustomDirectoryForTesting(tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            ScotomaSaveSystem.ActiveSlotIndex = 0;
            ScotomaCrashDiagnostics.SetCustomDirectoryForTesting(null);
            ScotomaUserSettings.Language = ScotomaLanguage.Korean;
            ScotomaUserSettings.CrashDiagnosticsEnabled = false;
            try
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
            catch { }
        }

        [Test]
        public void G2_06_UrpRendererFeatures_LinearColorSpace_And_Floor4ReflectionProbes()
        {
            Assert.AreEqual(ColorSpace.Linear, PlayerSettings.colorSpace, "G2-06: ColorSpace must be Linear");

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Phase2P1SetupTools.UniversalRendererDataPath);
            Assert.IsNotNull(rendererData, "UniversalRendererData.asset must exist");

            bool hasSsao = false;
            bool hasDecal = false;
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                ScriptableRendererFeature f = rendererData.rendererFeatures[i];
                if (f == null || !f.isActive) continue;
                string typeName = f.GetType().Name;
                if (typeName.IndexOf("ScreenSpaceAmbientOcclusion", StringComparison.OrdinalIgnoreCase) >= 0) hasSsao = true;
                if (typeName.IndexOf("DecalRendererFeature", StringComparison.OrdinalIgnoreCase) >= 0) hasDecal = true;
            }
            Assert.IsTrue(hasSsao, "G2-06: UniversalRendererData must contain active ScreenSpaceAmbientOcclusion feature");
            Assert.IsTrue(hasDecal, "G2-06: UniversalRendererData must contain active DecalRendererFeature");

            string prevScene = SceneManager.GetActiveScene().path;
            Scene floor4 = EditorSceneManager.OpenScene(Phase2P1SetupTools.Floor4ScenePath, OpenSceneMode.Single);
            ReflectionProbe[] probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include);
            Assert.GreaterOrEqual(probes.Length, 3, "G2-06: Floor4_PatientWard must contain at least 3 ReflectionProbes");
            if (!string.IsNullOrEmpty(prevScene) && !string.Equals(prevScene, Phase2P1SetupTools.Floor4ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }
        }

        [Test]
        public void G3_04_Localization_TablesLoaded_KeyParity_And_LanguageSwitch()
        {
            ScotomaLocalization.EnsureLoaded();
            Assert.GreaterOrEqual(ScotomaLocalization.KoreanEntryCount, 40, "KO table must have >= 40 entries");
            Assert.AreEqual(ScotomaLocalization.KoreanEntryCount, ScotomaLocalization.EnglishEntryCount, "KO and EN tables must have equal key count");

            ScotomaUserSettings.Language = ScotomaLanguage.Korean;
            Assert.AreEqual("일시정지", ScotomaLocalization.Get("pause.title"));

            ScotomaUserSettings.Language = ScotomaLanguage.English;
            Assert.AreEqual("Paused", ScotomaLocalization.Get("pause.title"));
            Assert.AreEqual("Inventory & Clue Log", ScotomaLocalization.Get("inventory.title"));

            ScotomaUserSettings.Language = ScotomaLanguage.Korean;
            Assert.AreEqual("일시정지", ScotomaLocalization.Get("pause.title"));
        }

        [Test]
        public void G4_05_StandaloneIL2CPP_ManagedStripping_And_LinkXml()
        {
            string linkXmlPath = Path.Combine(Application.dataPath, "_Project", "link.xml");
            Assert.IsTrue(File.Exists(linkXmlPath), "G4-05: Assets/_Project/link.xml must exist");
            string xml = File.ReadAllText(linkXmlPath);
            Assert.IsTrue(xml.Contains("Scotoma.Runtime"), "link.xml must preserve Scotoma.Runtime");

            NamedBuildTarget standalone = NamedBuildTarget.Standalone;
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(standalone), "G4-05: Standalone scripting backend must be IL2CPP");
            Assert.AreEqual(ManagedStrippingLevel.Low, PlayerSettings.GetManagedStrippingLevel(standalone), "G4-05: Standalone managed stripping must be Low");
        }

        [Test]
        public void G4_07_ShaderRegistry_PreloadedVariants_And_NoRuntimeShaderFind()
        {
            ScotomaShaderRegistry reg = AssetDatabase.LoadAssetAtPath<ScotomaShaderRegistry>(Phase2P1SetupTools.ShaderRegistryAssetPath);
            Assert.IsNotNull(reg, "G4-07: ScotomaShaderRegistry.asset must exist");
            Assert.IsNotNull(reg.UrpLitShader, "UrpLitShader must be serialized");
            Assert.IsNotNull(reg.LitEmissionTemplateMaterial, "LitEmissionTemplateMaterial must be serialized");
            Assert.IsTrue(reg.LitEmissionTemplateMaterial.IsKeywordEnabled("_EMISSION"), "Emission template must preserve _EMISSION keyword");
            Assert.IsNotNull(reg.PreloadVariantCollection, "PreloadVariantCollection must be serialized");
            Assert.GreaterOrEqual(reg.PreloadVariantCollection.variantCount, 4, "PreloadVariantCollection must contain shader variants");

            UnityEngine.Object[] gsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            Assert.IsNotNull(gsAssets);
            SerializedObject gsSo = new SerializedObject(gsAssets[0]);
            SerializedProperty preloaded = gsSo.FindProperty("m_PreloadedShaders");
            Assert.GreaterOrEqual(preloaded.arraySize, 1, "G4-07: GraphicsSettings.m_PreloadedShaders must register ScotomaPreloadVariants");

            // Ensure no runtime scripts outside ScotomaShaderRegistry.cs call Shader.Find(
            string runtimeScriptsRoot = Path.Combine(Application.dataPath, "_Project", "Scripts");
            string[] csFiles = Directory.GetFiles(runtimeScriptsRoot, "*.cs", SearchOption.AllDirectories);
            List<string> offending = new List<string>();
            for (int i = 0; i < csFiles.Length; i++)
            {
                string path = csFiles[i].Replace('\\', '/');
                if (path.Contains("/Editor/") || path.EndsWith("ScotomaShaderRegistry.cs", StringComparison.OrdinalIgnoreCase)) continue;
                string content = File.ReadAllText(csFiles[i]);
                if (Regex.IsMatch(content, @"\bShader\.Find\s*\("))
                {
                    offending.Add(path);
                }
            }
            Assert.AreEqual(0, offending.Count, "G4-07: Runtime Shader.Find calls found outside ScotomaShaderRegistry.cs: " + string.Join(", ", offending));
        }

        [Test]
        public void G4_08_SaveSystem_SchemaV1Upgrade_And_MultiSlotIsolation()
        {
            // Multi-slot isolation (slot 0 vs slot 1)
            RunProgressState p0 = RunProgressState.CreateInitial();
            p0.CurrentFloor = FacilityFloor.ResearchLab2F;
            p0.HasLobby1FKeycard = true;

            RunProgressState p1 = RunProgressState.CreateInitial();
            p1.CurrentFloor = FacilityFloor.PatientWard4F;
            p1.HasMainEntrancePass = true;

            Assert.IsTrue(ScotomaSaveSystem.SaveCheckpointToSlot(0, p0, 120.0f, false, null));
            Assert.IsTrue(ScotomaSaveSystem.SaveCheckpointToSlot(1, p1, 340.0f, true, null));

            Assert.IsTrue(ScotomaSaveSystem.TryLoadCheckpointFromSlot(0, out CheckpointSaveData loaded0));
            Assert.IsTrue(ScotomaSaveSystem.TryLoadCheckpointFromSlot(1, out CheckpointSaveData loaded1));
            Assert.AreEqual(FacilityFloor.ResearchLab2F, loaded0.Progress.CurrentFloor);
            Assert.AreEqual(FacilityFloor.PatientWard4F, loaded1.Progress.CurrentFloor);
            Assert.AreEqual(ScotomaSaveSystem.CurrentSchemaVersion, loaded0.SchemaVersion);
            Assert.IsFalse(ScotomaSaveSystem.HasValidCheckpoint(2));

            // Direct v1 -> v2 schema upgrader cleans deprecated duplicate clue IDs
            CheckpointSaveData legacyV1 = new CheckpointSaveData
            {
                SchemaVersion = 1,
                SlotIndex = 0,
                RunElapsedSeconds = float.NaN,
                Progress = p0,
                CollectedClues = new List<ClueDocumentData>
                {
                    new ClueDocumentData { DocumentId = "2F_Necrosis_Drug_Protocol", Title = "Old Duplicate" },
                    new ClueDocumentData { DocumentId = "1F_Lobby_Guard_Log", Title = "Valid Clue" }
                },
                CollectedFragments = null
            };
            bool upgraded = ScotomaSaveSystem.UpgradeCheckpointSchemaIfNeeded(legacyV1, 2);
            Assert.IsTrue(upgraded, "v1 data must upgrade to v2");
            Assert.AreEqual(2, legacyV1.SchemaVersion);
            Assert.AreEqual(2, legacyV1.SlotIndex);
            Assert.AreEqual(0.0f, legacyV1.RunElapsedSeconds);
            Assert.IsNotNull(legacyV1.CollectedFragments);
            Assert.AreEqual(1, legacyV1.CollectedClues.Count, "Deprecated duplicate clue ID must be pruned during v1->v2 upgrade");
            Assert.AreEqual("1F_Lobby_Guard_Log", legacyV1.CollectedClues[0].DocumentId);
        }

        [Test]
        public void G5_03_CrashReporting_And_OptInCrashDiagnostics()
        {
            UnityEngine.Object[] psAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            SerializedObject psSo = new SerializedObject(psAssets[0]);
            Assert.IsTrue(psSo.FindProperty("enableCrashReportAPI").boolValue, "G5-03: enableCrashReportAPI must be enabled");

            // Opted-out by default -> must NOT write file
            ScotomaUserSettings.CrashDiagnosticsEnabled = false;
            Assert.IsFalse(ScotomaCrashDiagnostics.RecordExceptionIfOptedIn("TestOptOutException", "stack", LogType.Exception));
            Assert.AreEqual(0, ScotomaCrashDiagnostics.GetStoredReportCount());

            // Opted-in -> writes sanitized local crash report JSON
            ScotomaUserSettings.CrashDiagnosticsEnabled = true;
            Assert.IsTrue(ScotomaCrashDiagnostics.RecordExceptionIfOptedIn("TestOptInException", "at Foo.Bar()", LogType.Exception));
            Assert.AreEqual(1, ScotomaCrashDiagnostics.GetStoredReportCount());
        }

        [Test]
        public void G5_04_ReleaseBuildHygieneGuard_PassesWith6StoryScenesOnly()
        {
            ReleaseHygieneAuditResult audit = ReleaseBuildHygieneGuard.AuditReleaseHygiene();
            Assert.IsTrue(audit.IsClean, "G5-04 hygiene violations: " + string.Join("; ", audit.Violations));
            Assert.AreEqual(6, audit.EnabledStorySceneCount, "Exactly 6 official story scenes must be enabled in Build Settings");
        }

        [Test]
        public void G6_04_SteamPlatformFallback_Achievements_RichPresence_And_Cloud()
        {
            LocalSteamPlatformFallback fallback = new LocalSteamPlatformFallback();
            Assert.IsTrue(fallback.Initialize(ScotomaSteamManager.DefaultSteamAppId));
            Assert.IsTrue(fallback.UnlockAchievement(ScotomaAchievementId.ACH_POWER_RESTORED_1F.ToString()));
            Assert.IsTrue(fallback.IsAchievementUnlocked(ScotomaAchievementId.ACH_POWER_RESTORED_1F.ToString()));
            fallback.SetRichPresence("status", "4F Patient Ward");
            Assert.AreEqual("status=4F Patient Ward", fallback.CurrentRichPresence);

            byte[] payload = System.Text.Encoding.UTF8.GetBytes("{\"slot\":0}");
            Assert.IsTrue(fallback.CloudWriteBytes("scotoma_checkpoint.json", payload));
            Assert.IsTrue(fallback.CloudReadBytes("scotoma_checkpoint.json", out byte[] readBack));
            Assert.AreEqual("{\"slot\":0}", System.Text.Encoding.UTF8.GetString(readBack));
            Assert.IsTrue(fallback.CloudDelete("scotoma_checkpoint.json"));
            Assert.IsFalse(fallback.CloudReadBytes("scotoma_checkpoint.json", out _));
        }

        [Test]
        public void G6_05_TelemetryDisabled_InferenceRemoved_And_LegalDocsPresent()
        {
            UnityEngine.Object[] psAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            SerializedObject psSo = new SerializedObject(psAssets[0]);
            Assert.IsFalse(psSo.FindProperty("submitAnalytics").boolValue, "G6-05: submitAnalytics must be disabled");

            string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone);
            Assert.IsFalse(defines.Contains("SENTIS_ANALYTICS_ENABLED"), "G6-05: SENTIS_ANALYTICS_ENABLED must be removed");

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string manifestJson = File.ReadAllText(Path.Combine(projectRoot, "Packages", "manifest.json"));
            Assert.IsFalse(manifestJson.Contains("com.unity.ai.inference"), "G6-05: unused com.unity.ai.inference must be removed from manifest.json");

            string pipelineCfgPath = Path.Combine(projectRoot, "ProjectSettings", "Packages", "com.unity.pipeline", "EditorPipelineConfig.json");
            if (File.Exists(pipelineCfgPath))
            {
                string pipelineCfg = File.ReadAllText(pipelineCfgPath);
                Assert.IsTrue(pipelineCfg.Contains("\"m_EvalTelemetryEnabled\": false"), "G6-05: EditorPipelineConfig telemetry must be disabled");
            }

            Assert.IsNotNull(ThirdPartyNoticesBuildPostprocessor.ResolveLegalDocumentPath("EULA.md"), "G6-05: EULA.md must exist");
            Assert.IsNotNull(ThirdPartyNoticesBuildPostprocessor.ResolveLegalDocumentPath("PRIVACY_POLICY.md"), "G6-05: PRIVACY_POLICY.md must exist");
            Assert.IsNotNull(ThirdPartyNoticesBuildPostprocessor.ResolveLegalDocumentPath("THIRD_PARTY_NOTICES.txt"), "G6-02: THIRD_PARTY_NOTICES.txt must exist");
        }
    }
}
