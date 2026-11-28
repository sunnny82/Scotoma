using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Scotoma.Core;
using Scotoma.Gaze;
using Scotoma.Interaction;
using Scotoma.Monster;
using Scotoma.UI;

namespace Scotoma.Tests.EditMode
{
    public sealed class ScotomaCoreEditModeTests
    {
        private string tempSaveDir;

        [SetUp]
        public void SetUp()
        {
            tempSaveDir = Path.Combine(Path.GetTempPath(), "ScotomaTestSave_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaveDir);
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSaveDir);
        }

        [TearDown]
        public void TearDown()
        {
            ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            if (!string.IsNullOrEmpty(tempSaveDir) && Directory.Exists(tempSaveDir))
            {
                try { Directory.Delete(tempSaveDir, true); } catch { }
            }
        }

        [Test]
        public void G2_04_ListenerStereoCrossY_UsesListenerYaw_NotMonsterForwardOrHeight()
        {
            Assert.AreEqual(1f, GazeDetector.CalculateListenerStereoCrossY(Vector3.forward, Vector3.right * 5f), 0.001f);
            Assert.AreEqual(-1f, GazeDetector.CalculateListenerStereoCrossY(Vector3.forward, Vector3.left * 5f), 0.001f);
            Assert.AreEqual(0f, GazeDetector.CalculateListenerStereoCrossY(Vector3.forward, Vector3.forward * 5f), 0.001f);
            Assert.AreEqual(0f, GazeDetector.CalculateListenerStereoCrossY(Vector3.forward, Vector3.back * 5f), 0.001f);
            Assert.AreEqual(1f, GazeDetector.CalculateListenerStereoCrossY(new Vector3(0f, 4f, 1f), new Vector3(2f, -9f, 0f)), 0.001f);
            Assert.AreEqual(-1f, GazeDetector.CalculateListenerStereoCrossY(Vector3.back, Vector3.right * 5f), 0.001f);
            Assert.AreEqual(0f, GazeDetector.CalculateListenerStereoCrossY(Vector3.forward, Vector3.up * 3f), 0.001f);
        }
        [Test]
        public void G2_07_SurfaceAudio_FollowsExplicitHierarchy_RegardlessOfNameAndHeight()
        {
            GameObject parent = new GameObject("Concrete-looking but explicitly metal");
            GameObject child = new GameObject("Mat-looking collider");
            try
            {
                child.transform.SetParent(parent.transform);
                child.transform.position = new Vector3(300f, 50f, -200f);
                BoxCollider col = child.AddComponent<BoxCollider>();
                Assert.AreEqual(Scotoma.Audio.ScotomaSfxId.FootstepTile, Scotoma.Audio.SurfaceAudioTag.ResolveFootstep(col));
                var parentTag = parent.AddComponent<Scotoma.Audio.SurfaceAudioTag>();
                var parentSerialized = new SerializedObject(parentTag);
                parentSerialized.FindProperty("surface").enumValueIndex = (int)Scotoma.Audio.SurfaceAudioTag.SurfaceKind.Metal;
                parentSerialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual(Scotoma.Audio.ScotomaSfxId.FootstepMetal, Scotoma.Audio.SurfaceAudioTag.ResolveFootstep(col));
                var childTag = child.AddComponent<Scotoma.Audio.SurfaceAudioTag>();
                var childSerialized = new SerializedObject(childTag);
                childSerialized.FindProperty("surface").enumValueIndex = (int)Scotoma.Audio.SurfaceAudioTag.SurfaceKind.Mat;
                childSerialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual(Scotoma.Audio.ScotomaSfxId.FootstepMat, Scotoma.Audio.SurfaceAudioTag.ResolveFootstep(col));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }
        [Test]
        public void GazeDetector_MonsterVisionZones_AndCrossY_RespectExactAngularBoundaries()
        {
            GameObject monsterObj = new GameObject("TestMonster");
            GameObject playerObj = new GameObject("TestPlayer");
            GameObject camObj = new GameObject("TestCam");
            camObj.transform.SetParent(playerObj.transform, false);
            Camera cam = camObj.AddComponent<Camera>();
            GazeDetector detector = playerObj.AddComponent<GazeDetector>();

            try
            {
                monsterObj.transform.position = Vector3.zero;
                monsterObj.transform.rotation = Quaternion.identity; // Forward = +Z
                detector.PlayerCamera = cam;
                detector.CheckLineOfSight = false;
                detector.ConfigureMonsterVision(monsterObj.transform, 20.0f, 160.0f, 18.0f, 1.5f);

                // 1. Front blind spot (0 deg, distance 5m -> NOT detected)
                playerObj.transform.position = new Vector3(0.0f, 0.0f, 5.0f);
                detector.EvaluateGaze();
                Assert.AreEqual(MonsterVisionZone.FrontBlindSpot, detector.CurrentMonsterZone);
                Assert.IsTrue(detector.IsPlayerInMonsterFrontBlindSpot);
                Assert.IsFalse(detector.IsDetectedByMonster);

                // 2. Front blind spot boundary (18 deg, still inside ±20°)
                float rad18 = 18.0f * Mathf.Deg2Rad;
                playerObj.transform.position = new Vector3(Mathf.Sin(rad18) * 5.0f, 0.0f, Mathf.Cos(rad18) * 5.0f);
                detector.EvaluateGaze();
                Assert.AreEqual(MonsterVisionZone.FrontBlindSpot, detector.CurrentMonsterZone);
                Assert.IsFalse(detector.IsDetectedByMonster);

                // 3. Lateral right vision (+90 deg -> SideVision, CrossY > 0, detected)
                playerObj.transform.position = new Vector3(5.0f, 0.0f, 0.0f);
                detector.EvaluateGaze();
                Assert.AreEqual(MonsterVisionZone.SideVision, detector.CurrentMonsterZone);
                Assert.Greater(detector.MonsterCrossY, 0.5f);
                Assert.IsTrue(detector.IsDetectedByMonster);

                // 4. Lateral left vision (-45 deg -> SideVision, CrossY < 0, detected)
                float rad45 = 45.0f * Mathf.Deg2Rad;
                playerObj.transform.position = new Vector3(-Mathf.Sin(rad45) * 5.0f, 0.0f, Mathf.Cos(rad45) * 5.0f);
                detector.EvaluateGaze();
                Assert.AreEqual(MonsterVisionZone.SideVision, detector.CurrentMonsterZone);
                Assert.Less(detector.MonsterCrossY, -0.5f);
                Assert.IsTrue(detector.IsDetectedByMonster);

                // 5. Rear blind spot (175 deg -> RearBlindSpot, NOT detected at 5m)
                float rad175 = 175.0f * Mathf.Deg2Rad;
                playerObj.transform.position = new Vector3(Mathf.Sin(rad175) * 5.0f, 0.0f, Mathf.Cos(rad175) * 5.0f);
                detector.EvaluateGaze();
                Assert.AreEqual(MonsterVisionZone.RearBlindSpot, detector.CurrentMonsterZone);
                Assert.IsFalse(detector.IsDetectedByMonster);

                // 6. Proximity override inside front blind spot (1.0m <= 1.5m -> detected)
                playerObj.transform.position = new Vector3(0.0f, 0.0f, 1.0f);
                detector.EvaluateGaze();
                Assert.IsTrue(detector.IsWithinProximityRadius);
                Assert.IsTrue(detector.IsDetectedByMonster);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerObj);
                UnityEngine.Object.DestroyImmediate(monsterObj);
            }
        }

        [Test]
        public void RuntimeFloorNavGrid_DetoursAroundWallObstacle_AndReusesOutputBuffer()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                floor.name = "NavTestFloor";
                floor.transform.position = new Vector3(0.0f, -0.5f, 0.0f);
                floor.transform.localScale = new Vector3(20.0f, 1.0f, 20.0f);

                // Vertical dividing wall blocking Z = 0 from X = -6 to X = +2 (gap on +X side)
                wall.name = "NavTestWall";
                wall.transform.position = new Vector3(-2.0f, 1.0f, 0.0f);
                wall.transform.localScale = new Vector3(8.0f, 2.5f, 0.8f);
                Physics.SyncTransforms();

                RuntimeFloorNavGrid grid = new RuntimeFloorNavGrid(Vector3.zero, 8.0f, 8.0f, 0.5f, 0.30f);
                grid.BuildFromPhysics(null, null);

                Assert.IsTrue(grid.IsBuilt);
                Assert.Greater(grid.WalkableCellCount, 100);
                Assert.IsFalse(grid.IsWorldPositionWalkable(new Vector3(-2.0f, 0.0f, 0.0f)), "Wall cell must be unwalkable");
                Assert.IsTrue(grid.IsWorldPositionWalkable(new Vector3(4.5f, 0.0f, 0.0f)), "Open gap cell must be walkable");

                List<Vector3> path = new List<Vector3>(32);
                bool found = grid.ComputePath(new Vector3(-2.0f, 0.0f, -4.0f), new Vector3(-2.0f, 0.0f, 4.0f), path);
                Assert.IsTrue(found, "A* must find detour path around wall");
                Assert.GreaterOrEqual(path.Count, 2);

                bool passedThroughRightGap = false;
                for (int i = 0; i < path.Count; i++)
                {
                    if (path[i].x > 1.8f) passedThroughRightGap = true;
                }
                Assert.IsTrue(passedThroughRightGap, "Detour path must route around the +X end of the wall");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(wall);
                UnityEngine.Object.DestroyImmediate(floor);
                Physics.SyncTransforms();
            }
        }

        [Test]
        public void ScotomaSaveSystem_RoundTrip_TamperRejection_AndBackupRecovery()
        {
            RunProgressState progress = RunProgressState.CreateInitial();
            progress.CurrentFloor = FacilityFloor.ExperimentLab3F;
            progress.PowerState = FacilityPowerState.PowerRestored;
            progress.HasLobby1FKeycard = true;
            progress.HasFloor2To3FKeycard = true;

            List<ClueDocumentData> clues = new List<ClueDocumentData>
            {
                new ClueDocumentData
                {
                    DocumentId = "clue_test_01",
                    Title = "임상 테스트 기록",
                    BodyText = "정면 사각지대 검증용 테스트 문서"
                }
            };

            Assert.IsTrue(ScotomaSaveSystem.SaveCheckpoint(progress, 123.5f, true, clues));
            Assert.IsTrue(ScotomaSaveSystem.HasValidCheckpoint());
            Assert.IsTrue(ScotomaSaveSystem.TryLoadCheckpoint(out CheckpointSaveData loaded));
            Assert.AreEqual(FacilityFloor.ExperimentLab3F, loaded.Progress.CurrentFloor);
            Assert.AreEqual(123.5f, loaded.RunElapsedSeconds, 0.01f);
            Assert.IsTrue(loaded.LastArrivalViaStairwell);
            Assert.AreEqual(1, loaded.CollectedClues.Count);

            // Second save creates .bak backup of the valid first save
            progress.CurrentFloor = FacilityFloor.PatientWard4F;
            Assert.IsTrue(ScotomaSaveSystem.SaveCheckpoint(progress, 245.0f, false, clues));
            Assert.IsTrue(File.Exists(ScotomaSaveSystem.CheckpointBackupPath));

            // Corrupt primary file -> must automatically recover from .bak
            File.WriteAllText(ScotomaSaveSystem.CheckpointFilePath, "{ \"corrupted\": true, \"Checksum\": \"0000\" }");
            Assert.IsTrue(ScotomaSaveSystem.TryLoadCheckpoint(out CheckpointSaveData recovered));
            Assert.AreEqual(FacilityFloor.ExperimentLab3F, recovered.Progress.CurrentFloor, "Must recover previous valid .bak checkpoint");

            // Corrupt both primary & backup -> must cleanly reject
            File.WriteAllText(ScotomaSaveSystem.CheckpointBackupPath, "{ broken json");
            Assert.IsFalse(ScotomaSaveSystem.TryLoadCheckpoint(out _));
        }

        [Test]
        public void BreakerPuzzlePreset_60kW_HasUniqueRequiredSolution_AndDetectsOverload()
        {
            BreakerPuzzleConfig preset = BreakerPuzzleConfig.CreateBasementMainPreset();
            Assert.AreEqual(60, preset.TargetLoadKw);
            Assert.AreEqual(60, preset.MaxSafeLoadKw);
            Assert.AreEqual(5, preset.Switches.Length);

            int validSolutions = 0;
            int overloadCombinations = 0;
            int solutionMask = -1;

            int totalSubsets = 1 << preset.Switches.Length;
            for (int mask = 0; mask < totalSubsets; mask++)
            {
                int sumKw = 0;
                bool allRequiredOn = true;
                for (int i = 0; i < preset.Switches.Length; i++)
                {
                    bool on = (mask & (1 << i)) != 0;
                    if (on) sumKw += preset.Switches[i].LoadKw;
                    if (preset.Switches[i].IsRequired && !on) allRequiredOn = false;
                }

                if (sumKw > preset.MaxSafeLoadKw)
                {
                    overloadCombinations++;
                }
                if (sumKw == preset.TargetLoadKw && allRequiredOn)
                {
                    validSolutions++;
                    solutionMask = mask;
                }
            }

            Assert.AreEqual(1, validSolutions, "B1 60kW breaker puzzle must have exactly one unique solution");
            Assert.AreEqual((1 << 0) | (1 << 1) | (1 << 2), solutionMask, "Unique solution must be SW-01 + SW-02 + SW-03");
            Assert.Greater(overloadCombinations, 0, "Puzzle must have overload combinations > 60kW");
        }

        [Test]
        public void ScotomaInput_AssetStructure_AndRebindingPersistence_RoundTrip()
        {
            InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Settings/ScotomaControls.inputactions");
            Assert.IsNotNull(asset, "ScotomaControls.inputactions must exist");

            InputActionMap playerMap = asset.FindActionMap("Player", false);
            InputActionMap uiMap = asset.FindActionMap("UI", false);
            Assert.IsNotNull(playerMap, "Player action map required");
            Assert.IsNotNull(uiMap, "UI action map required");

            string[] requiredPlayerActions =
            {
                "Move", "LookMouse", "LookGamepad", "Interact", "Sprint", "Crouch",
                "Jump", "Flashlight", "Pause", "PrimaryClick", "SecondaryCancel", "QuickReset",
                "BreakerSlot1", "BreakerSlot2", "BreakerSlot3", "BreakerSlot4", "BreakerSlot5"
            };
            foreach (string actionName in requiredPlayerActions)
            {
                Assert.IsNotNull(playerMap.FindAction(actionName, false), $"Missing Player action: {actionName}");
            }

            Assert.GreaterOrEqual(asset.controlSchemes.Count, 2, "Must define Keyboard&Mouse and Gamepad control schemes");

            // Test binding override export / import / reset round-trip
            ScotomaInput.InitializeWithAsset(asset, loadPlayerPrefsOverrides: false);
            try
            {
                Assert.AreEqual("E", ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Interact));

                InputAction interact = ScotomaInput.GetRebindableAction(ScotomaRebindableAction.Interact);
                int kbIdx = ScotomaInput.GetPrimaryKeyboardBindingIndex(interact);
                Assert.GreaterOrEqual(kbIdx, 0);
                interact.ApplyBindingOverride(kbIdx, "<Keyboard>/g");
                Assert.AreEqual("G", ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Interact));

                string savedJson = ScotomaInput.ExportBindingOverridesJson();
                Assert.IsFalse(string.IsNullOrEmpty(savedJson));

                ScotomaInput.InitializeWithAsset(asset, loadPlayerPrefsOverrides: false);
                Assert.AreEqual("E", ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Interact));

                ScotomaInput.ImportBindingOverridesJson(savedJson, persistToPlayerPrefs: false);
                Assert.AreEqual("G", ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Interact));

                ScotomaInput.ResetAllBindings();
                Assert.AreEqual("E", ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Interact));
            }
            finally
            {
                ScotomaInput.Shutdown();
            }
        }

        [Test]
        public void ScotomaDifficulty_ThreeTierProfiles_MaintainExpectedOrdering()
        {
            ScotomaDifficultyProfile explore = ScotomaDifficulty.GetProfile(ScotomaDifficultyLevel.Explorer);
            ScotomaDifficultyProfile standard = ScotomaDifficulty.GetProfile(ScotomaDifficultyLevel.Standard);
            ScotomaDifficultyProfile nightmare = ScotomaDifficulty.GetProfile(ScotomaDifficultyLevel.Nightmare);

            Assert.Greater(explore.FrontBlindHalfAngle, standard.FrontBlindHalfAngle);
            Assert.Greater(standard.FrontBlindHalfAngle, nightmare.FrontBlindHalfAngle);
            Assert.Less(explore.MaxSideVisionRange, standard.MaxSideVisionRange);
            Assert.Less(standard.MaxSideVisionRange, nightmare.MaxSideVisionRange);
            Assert.GreaterOrEqual(standard.MaxSideVisionRange, 9.0f, "표준 난이도 괴물 탐지 거리는 실내 복도 긴장감을 유지할 수 있어야 합니다.");
            Assert.LessOrEqual(standard.MaxSideVisionRange, 13.0f, "표준 난이도 괴물 탐지 거리는 실내 복도 스케일을 과도하게 초과하지 않아야 합니다.");
            Assert.Less(explore.ProximityContactRadius, standard.ProximityContactRadius);
            Assert.Less(standard.ProximityContactRadius, nightmare.ProximityContactRadius);
            Assert.Less(explore.BaseChaseSpeed, nightmare.BaseChaseSpeed);
            Assert.GreaterOrEqual(explore.MaxPlayerHitsBeforeDeath, 2);
            Assert.GreaterOrEqual(standard.MaxPlayerHitsBeforeDeath, 2);
            Assert.AreEqual(1, nightmare.MaxPlayerHitsBeforeDeath);
            Assert.Greater(nightmare.SprintHearingRange, 0.0f);
        }

        [Test]
        public void ScotomaUserSettings_ResetCategoryToDefaults_OnlyResetsTargetCategory()
        {
            ScotomaSettingsSnapshot original = ScotomaUserSettings.CaptureSnapshot();
            try
            {
                ScotomaUserSettings.Difficulty = ScotomaDifficultyLevel.Nightmare;
                ScotomaUserSettings.ShowSpeedrunTimer = true;
                ScotomaUserSettings.ReduceMotionSickness = true;
                ScotomaUserSettings.ColorblindMode = ScotomaColorblindMode.HighContrast;
                ScotomaUserSettings.BrightnessExposure = 0.55f;
                ScotomaUserSettings.MasterVolume = 0.25f;
                ScotomaUserSettings.MouseSensitivity = 4.2f;
                ScotomaUserSettings.FieldOfView = 88.0f;
                ScotomaUserSettings.InvertY = true;

                // Controls 탭만 초기화 시 Audio / Gameplay / Accessibility / Display 값은 유지되어야 한다.
                ScotomaUserSettings.ResetCategoryToDefaults(ScotomaSettingsCategory.Controls, false);
                Assert.AreEqual(ScotomaUserSettings.DefaultMouseSensitivity, ScotomaUserSettings.MouseSensitivity, 0.01f);
                Assert.AreEqual(ScotomaUserSettings.DefaultFieldOfView, ScotomaUserSettings.FieldOfView, 0.05f);
                Assert.IsFalse(ScotomaUserSettings.InvertY);
                Assert.AreEqual(0.25f, ScotomaUserSettings.MasterVolume, 0.01f);
                Assert.AreEqual(ScotomaDifficultyLevel.Nightmare, ScotomaUserSettings.Difficulty);
                Assert.IsTrue(ScotomaUserSettings.ReduceMotionSickness);
                Assert.AreEqual(0.55f, ScotomaUserSettings.BrightnessExposure, 0.02f);

                // Audio 탭만 초기화 시 Gameplay / Accessibility 값은 유지되어야 한다.
                ScotomaUserSettings.ResetCategoryToDefaults(ScotomaSettingsCategory.Audio, false);
                Assert.AreEqual(ScotomaUserSettings.DefaultMasterVolume, ScotomaUserSettings.MasterVolume, 0.01f);
                Assert.AreEqual(ScotomaDifficultyLevel.Nightmare, ScotomaUserSettings.Difficulty);
                Assert.AreEqual(ScotomaColorblindMode.HighContrast, ScotomaUserSettings.ColorblindMode);

                // Gameplay 탭만 초기화 시 Accessibility 값은 유지되어야 한다.
                ScotomaUserSettings.ResetCategoryToDefaults(ScotomaSettingsCategory.GameplayLanguageDiagnostics, false);
                Assert.AreEqual(ScotomaDifficultyLevel.Standard, ScotomaUserSettings.Difficulty);
                Assert.IsFalse(ScotomaUserSettings.ShowSpeedrunTimer);
                Assert.IsTrue(ScotomaUserSettings.ReduceMotionSickness);
            }
            finally
            {
                ScotomaUserSettings.RestoreSnapshot(in original, true);
            }
        }

        [Test]
        public void WorldSigns_AllIndoorScenes_UseDepthTestedTMPInsteadOfLegacyTextMesh()
        {
            string[] indoorScenes =
            {
                "Assets/_Project/Scenes/Entrance_Lobby.unity",
                "Assets/_Project/Scenes/Floor2_ResearchLab.unity",
                "Assets/_Project/Scenes/Floor3_ExperimentLab.unity",
                "Assets/_Project/Scenes/Floor4_PatientWard.unity"
            };

            string previousScenePath = SceneManager.GetActiveScene().path;
            try
            {
                for (int s = 0; s < indoorScenes.Length; s++)
                {
                    Scene scene = EditorSceneManager.OpenScene(indoorScenes[s], OpenSceneMode.Single);
                    TextMesh[] legacyMeshes = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    for (int i = 0; i < legacyMeshes.Length; i++)
                    {
                        TextMesh tm = legacyMeshes[i];
                        if (tm == null || tm.gameObject.scene != scene) continue;
                        MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                        bool bakedDisabled = mr != null && !mr.enabled && tm.transform.Find("Depth_Tested_Lettering") != null;
                        Assert.IsTrue(
                            bakedDisabled,
                            $"{indoorScenes[s]}에 벽 투과 레거시 TextMesh가 남아 있습니다: {tm.gameObject.name} ('{tm.text}')");
                    }

                    TextMeshPro[] tmpSigns = UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    int floorSignCount = 0;
                    for (int i = 0; i < tmpSigns.Length; i++)
                    {
                        TextMeshPro tmp = tmpSigns[i];
                        if (tmp == null || tmp.gameObject.scene != scene) continue;
                        Assert.IsNotNull(tmp.font, $"{indoorScenes[s]} TMP 표지판 폰트가 비어 있습니다: {tmp.gameObject.name}");
                        if (tmp.transform.parent != null &&
                            tmp.transform.parent.name.IndexOf("FloorSign", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            floorSignCount++;
                            Assert.IsFalse(string.IsNullOrEmpty(tmp.text));
                        }
                    }

                    Assert.GreaterOrEqual(floorSignCount, 5, $"{indoorScenes[s]} 비상계단 층 표지판 TMP는 최소 5개(1F~4F, RF)여야 합니다.");
                }
            }
            finally
            {
                if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
                {
                    EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
                }
                else
                {
                    EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity", OpenSceneMode.Single);
                }
            }
        }
    }
}
