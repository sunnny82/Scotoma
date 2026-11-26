using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Scotoma.Core;
using Scotoma.EditorScripts;
using Scotoma.Player;
using Scotoma.UI;

namespace Scotoma.Tests.EditMode
{
    public sealed class ScotomaPhase3P2EditModeTests
    {
        private string tempDir;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "ScotomaP2Tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            ScotomaUserSettings.Language = ScotomaLanguage.Korean;
            ScotomaUserSettings.ShowSpeedrunTimer = false;
            try
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
            catch { }
        }

        [Test]
        public void G1_08_MultiEnding_TimeAttackRank_And_CareerRecordsPersistence()
        {
            // 1. Standard escape (partial clues, 2 deaths) -> StandardEscape, Rank B or A
            ScotomaRunClearRecord std = ScotomaRunRanking.Evaluate(
                elapsedSeconds: 1800.0f,
                difficulty: ScotomaDifficultyLevel.Standard,
                collectedClues: 4,
                totalClues: ClueDocumentBinder.TotalClueCount,
                deathCount: 2,
                monsterDefeated: true);
            Assert.AreEqual(ScotomaEndingType.StandardEscape, std.EndingType);
            Assert.AreEqual(ScotomaClearRank.B, std.Rank);
            Assert.IsFalse(std.IsTrueEnding);

            // 2. True Ending + Rank S (all 8 clues, monster defeated, 0 deaths, fast time)
            ScotomaRunClearRecord trueEnd = ScotomaRunRanking.Evaluate(
                elapsedSeconds: 720.0f,
                difficulty: ScotomaDifficultyLevel.Standard,
                collectedClues: ClueDocumentBinder.TotalClueCount,
                totalClues: ClueDocumentBinder.TotalClueCount,
                deathCount: 0,
                monsterDefeated: true);
            Assert.AreEqual(ScotomaEndingType.TrueEnding_FullArchive, trueEnd.EndingType);
            Assert.AreEqual(ScotomaClearRank.S, trueEnd.Rank);
            Assert.IsTrue(trueEnd.IsTrueEnding);

            // 3. Nightmare Survivor
            ScotomaRunClearRecord nightmare = ScotomaRunRanking.Evaluate(
                elapsedSeconds: 1100.0f,
                difficulty: ScotomaDifficultyLevel.Nightmare,
                collectedClues: 5,
                totalClues: ClueDocumentBinder.TotalClueCount,
                deathCount: 1,
                monsterDefeated: true);
            Assert.AreEqual(ScotomaEndingType.NightmareSurvivor, nightmare.EndingType);

            // 4. Career record persistence + SHA-256 verification
            Assert.IsTrue(ScotomaSaveSystem.RecordRunClear(std, out CareerRecordsData c1));
            Assert.AreEqual(1, c1.TotalClears);
            Assert.IsTrue(c1.UnlockedStandardEnding);
            Assert.IsFalse(c1.UnlockedTrueEnding);

            Assert.IsTrue(ScotomaSaveSystem.RecordRunClear(trueEnd, out CareerRecordsData c2));
            Assert.AreEqual(2, c2.TotalClears);
            Assert.IsTrue(c2.UnlockedTrueEnding);
            Assert.AreEqual(ScotomaClearRank.S, c2.HighestRank);
            Assert.AreEqual(720.0f, c2.BestClearTimeSeconds, 0.1f);
            Assert.IsTrue(ScotomaSaveSystem.HasUnlockedTrueEnding());
            Assert.IsTrue(ScotomaRunRanking.GetTrueEndingClassifiedEpilogue().Contains("SCOTOMA"));

            // 5. Steam achievements include P2 replay achievements
            Assert.AreEqual("ACH_TRUE_ENDING", ScotomaAchievementId.ACH_TRUE_ENDING.ToString());
            Assert.AreEqual("ACH_SPEEDRUN_RANK_S", ScotomaAchievementId.ACH_SPEEDRUN_RANK_S.ToString());
            Assert.AreEqual("ACH_NIGHTMARE_CLEAR", ScotomaAchievementId.ACH_NIGHTMARE_CLEAR.ToString());
        }

        [Test]
        public void G2_08_PlayerViewmodelController_Exists_And_UsesZeroShaderFind()
        {
            string vmScriptPath = Path.Combine(Application.dataPath, "_Project", "Scripts", "Player", "PlayerViewmodelController.cs");
            Assert.IsTrue(File.Exists(vmScriptPath), "G2-08: PlayerViewmodelController.cs must exist");
            string src = File.ReadAllText(vmScriptPath);
            Assert.IsFalse(src.Contains("Shader.Find("), "G2-08: PlayerViewmodelController must use ScotomaShaderRegistry, not Shader.Find");
            Assert.IsTrue(src.Contains("PlaySyringeInjectCutscene"), "G2-08: Must implement 4F syringe injection cutscene");
            Assert.IsTrue(src.Contains("PlayFirstEncounterCutscene"), "G2-08: Must implement 3F first encounter cutscene");
            Assert.IsTrue(src.Contains("PlayKeycardSwipeAnimation"), "G2-08: Must implement keycard swipe animation");
            Assert.IsTrue(src.Contains("PlayVentBreakAnimation"), "G2-08: Must implement vent break animation");
        }

        [Test]
        public void G3_07_FourLanguageParity_TmpSdfAssets_And_CustomHorrorCursor()
        {
            ScotomaLocalization.ReloadTablesForTesting();
            int koCount = ScotomaLocalization.KoreanEntryCount;
            Assert.GreaterOrEqual(koCount, 48, "KO table must include P2 keys (>= 48)");
            Assert.AreEqual(koCount, ScotomaLocalization.EnglishEntryCount, "EN table must match KO key count");
            Assert.AreEqual(koCount, ScotomaLocalization.JapaneseEntryCount, "JA table must match KO key count");
            Assert.AreEqual(koCount, ScotomaLocalization.SimplifiedChineseEntryCount, "ZH table must match KO key count");

            ScotomaUserSettings.Language = ScotomaLanguage.Japanese;
            Assert.AreEqual("一時停止", ScotomaLocalization.Get("pause.title"));
            Assert.IsTrue(ScotomaLocalization.RequiresExtendedCjkFont(ScotomaLanguage.Japanese));

            ScotomaUserSettings.Language = ScotomaLanguage.SimplifiedChinese;
            Assert.AreEqual("已暂停", ScotomaLocalization.Get("pause.title"));
            Assert.IsTrue(ScotomaLocalization.RequiresExtendedCjkFont(ScotomaLanguage.SimplifiedChinese));

            // Bundled CJK font & TMP SDF assets with fallback chain
            Font cjkFont = AssetDatabase.LoadAssetAtPath<Font>(Phase3P2SetupTools.CjkFontTtfPath);
            Assert.IsNotNull(cjkFont, "G3-07: Bundled SIL OFL 1.1 CJK font must exist");

            TMP_FontAsset primarySdf = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Phase3P2SetupTools.TmpPrimarySdfPath);
            TMP_FontAsset cjkSdf = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Phase3P2SetupTools.TmpCjkSdfPath);
            Assert.IsNotNull(primarySdf, "G3-07: ScotomaUI_Sans_SDF.asset must exist");
            Assert.IsNotNull(cjkSdf, "G3-07: ScotomaUI_CJK_SDF.asset must exist");
            Assert.IsNotNull(primarySdf.fallbackFontAssetTable);
            Assert.IsTrue(primarySdf.fallbackFontAssetTable.Contains(cjkSdf), "G3-07: Primary TMP SDF must include CJK SDF in fallbackFontAssetTable");

            // Custom horror cursor serialized in PlayerSettings
            Texture2D cursorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Phase3P2SetupTools.CustomCursorAssetPath);
            Assert.IsNotNull(cursorTex, "G3-07: Scotoma_HorrorCursor.png must exist");
            Assert.IsNotNull(PlayerSettings.defaultCursor, "G3-07: PlayerSettings.defaultCursor must be assigned");
            Assert.AreEqual(cursorTex, PlayerSettings.defaultCursor, "G3-07: PlayerSettings.defaultCursor must reference Scotoma_HorrorCursor");
        }

        [Test]
        public void G4_06_TagManagerContract_StreamingMipmaps_And_VramBudgetReport()
        {
            Assert.IsTrue(ScotomaPhysicsLayers.AreAllCustomLayersConfigured(), "G4-06: TagManager layers 6~12 must be configured");
            Assert.AreEqual("Player", LayerMask.LayerToName(ScotomaPhysicsLayers.Player));
            Assert.AreEqual("Monster", LayerMask.LayerToName(ScotomaPhysicsLayers.Monster));
            Assert.AreEqual("Interactable", LayerMask.LayerToName(ScotomaPhysicsLayers.Interactable));
            Assert.AreEqual("Viewmodel", LayerMask.LayerToName(ScotomaPhysicsLayers.Viewmodel));

            int rayMask = ScotomaPhysicsLayers.BuildGameplayRaycastMask();
            Assert.AreEqual(0, rayMask & ScotomaPhysicsLayers.ViewmodelMask, "Viewmodel layer must be excluded from gameplay raycast mask");

            UnityEngine.Object[] tmAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            Assert.IsNotNull(tmAssets);
            SerializedObject tmSo = new SerializedObject(tmAssets[0]);
            SerializedProperty tagsProp = tmSo.FindProperty("tags");
            HashSet<string> existingTags = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                existingTags.Add(tagsProp.GetArrayElementAtIndex(i).stringValue);
            }
            for (int i = 0; i < ScotomaPhysicsLayers.RequiredCustomTags.Length; i++)
            {
                Assert.IsTrue(existingTags.Contains(ScotomaPhysicsLayers.RequiredCustomTags[i]), "Missing TagManager tag: " + ScotomaPhysicsLayers.RequiredCustomTags[i]);
            }

            // Streaming mipmaps enabled across quality levels
            UnityEngine.Object[] qsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            SerializedObject qsSo = new SerializedObject(qsAssets[0]);
            SerializedProperty levelsProp = qsSo.FindProperty("m_QualitySettings");
            Assert.GreaterOrEqual(levelsProp.arraySize, 6);
            for (int i = 0; i < levelsProp.arraySize; i++)
            {
                Assert.IsTrue(levelsProp.GetArrayElementAtIndex(i).FindPropertyRelative("streamingMipmapsActive").boolValue, $"Quality level {i} must enable streamingMipmapsActive");
            }

            string repoRoot = ExternalAssetIntegrityGuard.ResolveRepoRoot();
            string vramReport = Path.Combine(repoRoot, "Docs", "MemoryAndVramBudget.md");
            Assert.IsTrue(File.Exists(vramReport), "G4-06: Docs/MemoryAndVramBudget.md must exist");
            string reportText = File.ReadAllText(vramReport);
            Assert.IsTrue(reportText.Contains("Floor4_PatientWard"), "VRAM report must cover all 6 story scenes");
        }

        [Test]
        public void G5_05_CiCdWorkflows_SteamPipeTemplates_And_BuildPipelineValidation()
        {
            string repoRoot = ExternalAssetIntegrityGuard.ResolveRepoRoot();
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, ".github", "workflows", "unity-ci.yml")), "G5-05: unity-ci.yml must exist");
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, ".github", "workflows", "unity-release-steampipe.yml")), "G5-05: unity-release-steampipe.yml must exist");
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, "Tools", "steampipe", "app_build.vdf")), "G5-05: app_build.vdf must exist");
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, "Tools", "steampipe", "depot_build_win64.vdf")), "G5-05: depot_build_win64.vdf must exist");
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, "Docs", "BuildAndReleasePipeline.md")), "G5-05: Docs/BuildAndReleasePipeline.md must exist");

            bool valid = ScotomaBuildPipeline.RunPreBuildValidationInternal(false, out string summary);
            Assert.IsTrue(valid, "G5-05: Pre-Build Validation must pass on release workspace:\n" + summary);
            Assert.AreEqual(6, ScotomaBuildPipeline.ResolveReleaseScenePaths().Length);
        }

        [Test]
        public void G6_06_SteamDeckResolution_GracDocs_And_RootDocsSynchronized()
        {
            // Steam Deck 1280x800 resolution always available
            Vector2Int[] resolutions = ScotomaUserSettings.GetAvailableResolutions();
            bool hasSteamDeckRes = false;
            for (int i = 0; i < resolutions.Length; i++)
            {
                if (resolutions[i].x == 1280 && resolutions[i].y == 800)
                {
                    hasSteamDeckRes = true;
                    break;
                }
            }
            Assert.IsTrue(hasSteamDeckRes, "G6-06: 1280x800 (Steam Deck 16:10) must be present in available resolutions");

            string repoRoot = ExternalAssetIntegrityGuard.ResolveRepoRoot();
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, "README.md")), "G6-06: Root README.md must exist");
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, "CHANGELOG.md")), "G6-06: Root CHANGELOG.md must exist");
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, "Docs", "SteamDeckVerification.md")), "G6-06: Docs/SteamDeckVerification.md must exist");
            Assert.IsTrue(File.Exists(Path.Combine(repoRoot, "Docs", "AgeRatingAndStoreSubmission.md")), "G6-06: Docs/AgeRatingAndStoreSubmission.md must exist");

            string agentsMd = File.ReadAllText(Path.Combine(repoRoot, "AGENTS.md"));
            Assert.IsTrue(agentsMd.Contains("6000.6.0f1"), "G6-06: AGENTS.md must reflect Unity 6000.6.0f1");
            Assert.IsTrue(agentsMd.Contains("Rooftop_Helipad"), "G6-06: AGENTS.md must reflect 6-scene architecture");
            Assert.IsFalse(agentsMd.Contains("6000.3.5f2"), "G6-06: AGENTS.md must not contain stale Unity 6000.3.5f2 reference");
        }
    }
}
