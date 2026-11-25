using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Scotoma.Core;
using Scotoma.Gaze;
using Scotoma.Interaction;
using Scotoma.Player;

namespace Scotoma.Tests.EditMode
{
    public sealed class ScotomaWaveP1_1EditModeTests
    {
        [Test]
        public void G1_07_LegacyScriptsDeleted_AndZeroMapWalkthroughRefsInStoryScenes()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            Assert.IsFalse(File.Exists(Path.Combine(projectRoot, "Assets/_Project/Scripts/Core/GameManager.cs")), "GameManager.cs must be removed");
            Assert.IsFalse(File.Exists(Path.Combine(projectRoot, "Assets/_Project/Scripts/Interaction/BlastHatch.cs")), "BlastHatch.cs must be removed");
            Assert.IsFalse(File.Exists(Path.Combine(projectRoot, "Assets/_Project/Scripts/Player/MapWalkthroughControls.cs")), "MapWalkthroughControls.cs must be removed");

            string[] scenesToCheck =
            {
                "Assets/_Project/Scenes/Main.unity",
                "Assets/_Project/Scenes/Entrance_Lobby.unity",
                "Assets/_Project/Scenes/Floor2_ResearchLab.unity",
                "Assets/_Project/Scenes/Floor3_ExperimentLab.unity",
                "Assets/_Project/Scenes/Floor4_PatientWard.unity",
                "Assets/_Project/Scenes/Rooftop_Helipad.unity",
                "Assets/_Project/Scenes/Map_Blockout_A.unity"
            };
            const string oldWalkthroughGuid = "ee0d1ee62b8d14149af4f29bd50010e8";
            foreach (string rel in scenesToCheck)
            {
                string yaml = File.ReadAllText(Path.Combine(projectRoot, rel));
                Assert.IsFalse(yaml.Contains(oldWalkthroughGuid), $"Legacy MapWalkthroughControls still serialized in {rel}");
                Assert.IsFalse(yaml.Contains("MapWalkthroughControls"), $"MapWalkthroughControls reference still in {rel}");
            }
        }

        [Test]
        public void G2_05_CanonicalCorePrefabs_Player_Keycard_Door_AreValid()
        {
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
            Assert.IsNotNull(playerPrefab, "Player.prefab must exist");
            Assert.IsNotNull(playerPrefab.GetComponent<CharacterController>());
            Assert.IsNotNull(playerPrefab.GetComponent<PlayerController>());
            Assert.IsNotNull(playerPrefab.GetComponent<GazeDetector>());
            Assert.IsNotNull(playerPrefab.GetComponent<PlayerInteractor>());
            Assert.IsNotNull(playerPrefab.GetComponent<PlayerFlashlightController>());
            Assert.IsNotNull(playerPrefab.GetComponentInChildren<Camera>(true));

            GameObject keycardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Keycard.prefab");
            Assert.IsNotNull(keycardPrefab, "Keycard.prefab must exist");
            Assert.IsNotNull(keycardPrefab.GetComponent<Keycard>());
            Assert.IsNotNull(keycardPrefab.GetComponent<BoxCollider>());
            Assert.GreaterOrEqual(keycardPrefab.GetComponentsInChildren<MeshRenderer>(true).Length, 4);

            GameObject doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Door.prefab");
            Assert.IsNotNull(doorPrefab, "Door.prefab must exist");
            Assert.IsNotNull(doorPrefab.transform.Find("Door_Hinge"));
            Assert.GreaterOrEqual(doorPrefab.GetComponentsInChildren<MeshRenderer>(true).Length, 6);
            Assert.IsNotNull(doorPrefab.GetComponentInChildren<BoxCollider>(true));
        }

        [Test]
        public void G4_04_AllFiveGameplayScenes_SerializeFloorSceneMarkerRegistry()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string regMeta = File.ReadAllText(Path.Combine(projectRoot, "Assets/_Project/Scripts/Core/FloorSceneMarkerRegistry.cs.meta"));
            var m = System.Text.RegularExpressions.Regex.Match(regMeta, @"^guid:\s*([0-9a-f]{32})", System.Text.RegularExpressions.RegexOptions.Multiline);
            Assert.IsTrue(m.Success, "FloorSceneMarkerRegistry.cs.meta must have a valid GUID");
            string regGuid = m.Groups[1].Value;

            string[] gameplayScenes =
            {
                "Assets/_Project/Scenes/Entrance_Lobby.unity",
                "Assets/_Project/Scenes/Floor2_ResearchLab.unity",
                "Assets/_Project/Scenes/Floor3_ExperimentLab.unity",
                "Assets/_Project/Scenes/Floor4_PatientWard.unity",
                "Assets/_Project/Scenes/Rooftop_Helipad.unity"
            };
            foreach (string rel in gameplayScenes)
            {
                string yaml = File.ReadAllText(Path.Combine(projectRoot, rel));
                Assert.IsTrue(yaml.Contains(regGuid), $"FloorSceneMarkerRegistry missing from {rel}");
            }
        }
    }
}
