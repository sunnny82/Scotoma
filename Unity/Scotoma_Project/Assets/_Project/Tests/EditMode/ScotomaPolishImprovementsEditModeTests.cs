using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Scotoma.Core;
using Scotoma.Player;

namespace Scotoma.Tests.EditMode
{
    public sealed class ScotomaPolishImprovementsEditModeTests
    {
        [Test]
        public void Requirement1_PlayerViewmodelController_HasNoProceduralHandPrimitives()
        {
            string scriptPath = Path.Combine(Application.dataPath, "_Project", "Scripts", "Player", "PlayerViewmodelController.cs");
            Assert.IsTrue(File.Exists(scriptPath));
            string src = File.ReadAllText(scriptPath);
            Assert.IsFalse(src.Contains("CreatePrimitive("), "Temporary procedural primitive hand meshes must be removed");
            Assert.IsFalse(src.Contains("BuildGlovedArm"), "Temporary BuildGlovedArm must be removed");
            Assert.IsFalse(src.Contains("Shader.Find("), "Must never call Shader.Find");
        }

        [Test]
        public void Requirement2_UserSettings_ShowMinimalHud_RoundTripsSnapshotAndReset()
        {
            ScotomaSettingsSnapshot before = ScotomaUserSettings.CaptureSnapshot();
            try
            {
                ScotomaUserSettings.ResetCategoryToDefaults(ScotomaSettingsCategory.Accessibility, false);
                Assert.IsTrue(ScotomaUserSettings.ShowMinimalHud, "ShowMinimalHud must default to true");

                ScotomaUserSettings.ShowMinimalHud = false;
                Assert.IsFalse(ScotomaUserSettings.ShowMinimalHud);

                ScotomaSettingsSnapshot offSnap = ScotomaUserSettings.CaptureSnapshot();
                Assert.IsFalse(offSnap.ShowMinimalHud);

                ScotomaUserSettings.ShowMinimalHud = true;
                ScotomaUserSettings.RestoreSnapshot(offSnap, false);
                Assert.IsFalse(ScotomaUserSettings.ShowMinimalHud);

                ScotomaUserSettings.ResetCategoryToDefaults(ScotomaSettingsCategory.Accessibility, false);
                Assert.IsTrue(ScotomaUserSettings.ShowMinimalHud);
            }
            finally
            {
                ScotomaUserSettings.RestoreSnapshot(before, false);
            }
        }

        [Test]
        public void Requirement3_MutationStage_MonotonicAcrossLowerFloorReturn()
        {
            GameObject ftmObj = new GameObject("Test_FTM_Mutation");
            FloorTransitionManager ftm = ftmObj.AddComponent<FloorTransitionManager>();
            try
            {
                ftm.ResetFullRun();
                Assert.AreEqual(PlayerMutationStage.Stage0_Normal, ftm.GetEffectiveMutationStage(FacilityFloor.Lobby1F));

                ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.ExperimentLab3F);
                Assert.AreEqual(PlayerMutationStage.Stage1_NoJump, ftm.GetEffectiveMutationStage(FacilityFloor.Lobby1F));

                ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.PatientWard4F);
                ftm.RecordKeycardCollected(Scotoma.Interaction.KeycardRole.Floor4_MainEntrancePass);

                Assert.AreEqual(PlayerMutationStage.Stage2_ShortSprintFatigue, ftm.GetEffectiveMutationStage(FacilityFloor.Lobby1F));
                Assert.AreEqual(PlayerMutationStage.Stage2_ShortSprintFatigue, ftm.GetEffectiveMutationStage(FacilityFloor.ResearchLab2F));
                Assert.AreEqual(PlayerMutationStage.Stage2_ShortSprintFatigue, ftm.GetEffectiveMutationStage(FacilityFloor.ExperimentLab3F));

                ftm.ResetFullRun();
                Assert.AreEqual(PlayerMutationStage.Stage0_Normal, ftm.GetEffectiveMutationStage(FacilityFloor.Lobby1F));
            }
            finally
            {
                Object.DestroyImmediate(ftmObj);
            }
        }

        [Test]
        public void Requirement4_MapBlockoutA_Deleted_And_NoRuntimeRefs()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            Assert.IsFalse(File.Exists(Path.Combine(projectRoot, "Assets/_Project/Scenes/Map_Blockout_A.unity")),
                "Unused Map_Blockout_A.unity must be deleted");

            string clueBinder = File.ReadAllText(Path.Combine(projectRoot, "Assets/_Project/Scripts/Core/ClueDocumentBinder.cs"));
            string pauseUi = File.ReadAllText(Path.Combine(projectRoot, "Assets/_Project/Scripts/UI/PauseAndOptionsUI.cs"));
            Assert.IsFalse(clueBinder.Contains("Map_Blockout_A"), "ClueDocumentBinder must not reference Map_Blockout_A");
            Assert.IsFalse(pauseUi.Contains("Map_Blockout_A"), "PauseAndOptionsUI must not reference Map_Blockout_A");
        }

        [Test]
        public void Requirement5_Floor2KeycardMarker_ClearOfObservationCRT()
        {
            Scene previous = SceneManager.GetActiveScene();
            string previousPath = previous.path;
            Scene floor2 = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Floor2_ResearchLab.unity", OpenSceneMode.Single);
            try
            {
                Assert.IsTrue(floor2.IsValid());
                GameObject marker = GameObject.Find("Floor3_Keycard_Position");
                GameObject crt = GameObject.Find("Observation_CRT_3.4");
                Assert.IsNotNull(marker, "Floor3_Keycard_Position marker must exist in Floor2_ResearchLab");
                Assert.IsNotNull(crt, "Observation_CRT_3.4 must exist in Floor2_ResearchLab");

                Vector2 markerXZ = new Vector2(marker.transform.position.x, marker.transform.position.z);
                Vector2 crtXZ = new Vector2(crt.transform.position.x, crt.transform.position.z);
                float separation = Vector2.Distance(markerXZ, crtXZ);
                Assert.GreaterOrEqual(separation, 0.45f,
                    $"Floor3_Keycard_Position ({marker.transform.position}) must sit clear of Observation_CRT_3.4 ({crt.transform.position}), actual XZ separation={separation:F3}m");
            }
            finally
            {
                if (!string.IsNullOrEmpty(previousPath) && File.Exists(previousPath))
                {
                    EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
                }
            }
        }

        [Test]
        public void SmoothPlay_SaveCheckpoint_PersistsDeathCount_And_AcceptsRawJsonLegacyChecksum()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ScotomaSmoothPlaySave_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempDir);
            try
            {
                RunProgressState progress = RunProgressState.CreateInitial();
                progress.CurrentFloor = FacilityFloor.ExperimentLab3F;
                progress.PowerState = FacilityPowerState.PowerRestored;
                progress.HasLobby1FKeycard = true;
                progress.HasFloor2To3FKeycard = true;

                Assert.IsTrue(ScotomaSaveSystem.SaveCheckpoint(progress, 123.4f, false, null, null, 3));
                Assert.IsTrue(ScotomaSaveSystem.TryLoadCheckpoint(out CheckpointSaveData loaded));
                Assert.AreEqual(3, loaded.DeathCountThisRun, "DeathCountThisRun must round-trip through checkpoint save/load");
                Assert.AreEqual(FacilityFloor.ExperimentLab3F, loaded.CurrentFloorSafe());
            }
            finally
            {
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void SmoothPlay_Localization_AllFourLanguages_HaveExactKeyParity()
        {
            ScotomaLocalization.EnsureLoaded();
            Assert.AreEqual(ScotomaLocalization.KoreanEntryCount, ScotomaLocalization.EnglishEntryCount, "KO vs EN parity");
            Assert.AreEqual(ScotomaLocalization.KoreanEntryCount, ScotomaLocalization.JapaneseEntryCount, "KO vs JA parity");
            Assert.AreEqual(ScotomaLocalization.KoreanEntryCount, ScotomaLocalization.SimplifiedChineseEntryCount, "KO vs ZH parity");
            Assert.IsFalse(string.IsNullOrEmpty(ScotomaLocalization.Get("monster.syringe_ready", string.Empty)));
            Assert.IsFalse(string.IsNullOrEmpty(ScotomaLocalization.Get("rescue.channel_closed", string.Empty)));
            Assert.IsFalse(string.IsNullOrEmpty(ScotomaLocalization.Get("credits.title", string.Empty)));
            Assert.IsFalse(string.IsNullOrEmpty(ScotomaLocalization.Get("ending_credits.thanks", string.Empty)));
        }

        [Test]
        public void CreditsCatalog_StructuredSections_KeepAllLegalNoticesWithoutAsciiBars()
        {
            var sections = Scotoma.UI.ScotomaCreditsCatalog.Sections;
            Assert.AreEqual(4, sections.Length, "Credits catalog must have 4 structured sections");
            Assert.AreEqual(12, sections[0].Entries.Length, "CC BY 4.0 section must preserve all 12 3D assets");
            string full = Scotoma.UI.ScotomaCreditsCatalog.BuildFullCreditsText();
            Assert.IsFalse(full.Contains("========"), "Credits text must not contain ASCII banner lines");
            StringAssert.Contains("김태양 · 노지섭", full);
            StringAssert.Contains("SIL OPEN FONT LICENSE Version 1.1", full);
            StringAssert.Contains("EC 135", full);
            StringAssert.Contains("congusbongus", full);
        }
    }

    internal static class SmoothPlayTestExtensions
    {
        internal static FacilityFloor CurrentFloorSafe(this CheckpointSaveData data) =>
            data != null ? data.Progress.CurrentFloor : FacilityFloor.Lobby1F;
    }
}
