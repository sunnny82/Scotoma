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
    }
}
