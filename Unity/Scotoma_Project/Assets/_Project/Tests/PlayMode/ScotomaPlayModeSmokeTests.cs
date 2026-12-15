using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Monster;
using Scotoma.UI;

namespace Scotoma.Tests.PlayMode
{
    public sealed class ScotomaPlayModeSmokeTests
    {
        private static readonly string[] ExpectedMixerParams = { "MasterVol", "AmbienceVol", "SfxVol", "UiVol", "BioVol" };

        [SetUp]
        public void ResetPersistentSingletonsBeforeEachTest()
        {
            // Never allow an automated run to reset the player's real checkpoint.
            string testSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "ScotomaSmokeTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(testSave);
            PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            BreakerPuzzleUI.Instance?.ForceCloseImmediate(false);
            FloorTransitionManager.Instance?.ResetFullRun();
            FloorSceneMarkerRegistry.ResetFallbackCounter();
        }

        [TearDown]
        public void RestoreSaveDirectoryAfterTest()
        {
            ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
        }

        private static IEnumerator LoadSceneAndWaitFrames(string sceneName, int frames = 3)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.IsNotNull(op, $"Failed to start loading scene: {sceneName}");
            while (!op.isDone)
            {
                yield return null;
            }
            for (int i = 0; i < frames; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator MainTitleScene_BootsCleanly_ZeroButtonOverlap_InputSystemUI_AndPlayModeMixer()
        {
            yield return LoadSceneAndWaitFrames("Main", 4);

            // 1. EventSystem uses InputSystemUIInputModule (no legacy StandaloneInputModule)
            EventSystem es = Object.FindAnyObjectByType<EventSystem>();
            Assert.IsNotNull(es, "Main scene must have an EventSystem");
            Assert.IsNull(es.GetComponent<StandaloneInputModule>(), "StandaloneInputModule must not exist");
            Assert.IsNotNull(es.GetComponent<InputSystemUIInputModule>(), "InputSystemUIInputModule must be active");

            // 2. ScotomaInput initialized
            ScotomaInput.EnsureInitialized();
            Assert.IsTrue(ScotomaInput.IsInitialized);
            Assert.IsNotNull(ScotomaInput.ActionAsset);

            // 3. MainNavigation active buttons have zero vertical overlap
            TitleMenuController title = Object.FindAnyObjectByType<TitleMenuController>();
            Assert.IsNotNull(title, "TitleMenuController must exist in Main scene");
            GameObject navObj = GameObject.Find("MainNavigation");
            Assert.IsNotNull(navObj, "MainNavigation must exist in Main scene");

            Button[] buttons = navObj.GetComponentsInChildren<Button>(false);
            List<Rect> screenRects = new List<Rect>();
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                RectTransform rt = buttons[i].GetComponent<RectTransform>();
                if (rt == null || !buttons[i].gameObject.activeInHierarchy) continue;
                rt.GetWorldCorners(corners);
                float minX = corners[0].x;
                float minY = corners[0].y;
                float width = corners[2].x - corners[0].x;
                float height = corners[2].y - corners[0].y;
                if (width > 1.0f && height > 1.0f)
                {
                    screenRects.Add(new Rect(minX, minY, width, height));
                }
            }
            Assert.GreaterOrEqual(screenRects.Count, 3, "MainNavigation must display at least 3 active buttons");
            for (int i = 0; i < screenRects.Count; i++)
            {
                for (int j = i + 1; j < screenRects.Count; j++)
                {
                    // Shrink by 1px tolerance so flush borders don't false-positive
                    Rect a = new Rect(screenRects[i].x + 1f, screenRects[i].y + 1f, screenRects[i].width - 2f, screenRects[i].height - 2f);
                    Rect b = new Rect(screenRects[j].x + 1f, screenRects[j].y + 1f, screenRects[j].width - 2f, screenRects[j].height - 2f);
                    Assert.IsFalse(a.Overlaps(b), $"MainNavigation buttons {i} and {j} overlap: {screenRects[i]} vs {screenRects[j]}");
                }
            }

            // 4. AudioMixer PlayMode GetFloat & SetFloat work on all 5 parameters
            ScotomaAudioManager audio = ScotomaAudioManager.Instance ?? Object.FindAnyObjectByType<ScotomaAudioManager>();
            Assert.IsNotNull(audio, "ScotomaAudioManager must bootstrap");
            Assert.IsNotNull(audio.ActiveAudioMixer, "ActiveAudioMixer must be loaded");
            Assert.IsTrue(audio.IsMixerParametersBound, "AudioMixer parameters must be bound");
            foreach (string param in ExpectedMixerParams)
            {
                Assert.IsTrue(audio.ActiveAudioMixer.GetFloat(param, out float val), $"GetFloat failed for {param}");
                Assert.IsTrue(audio.ActiveAudioMixer.SetFloat(param, val), $"SetFloat failed for {param}");
            }
        }

        [UnityTest]
        public IEnumerator EntranceLobby_And_Floor2_BootCleanly()
        {
            yield return LoadSceneAndWaitFrames("Entrance_Lobby", 4);
            Assert.IsNotNull(Object.FindAnyObjectByType<LobbyPowerAndPuzzleController>(), "LobbyPowerAndPuzzleController required on 1F");
            Assert.IsNotNull(Object.FindAnyObjectByType<Scotoma.Player.PlayerController>(), "PlayerController required on 1F");

            yield return LoadSceneAndWaitFrames("Floor2_ResearchLab", 4);
            Assert.IsNotNull(Object.FindAnyObjectByType<Scotoma.Player.PlayerController>(), "PlayerController required on 2F");
            Assert.IsNotNull(Object.FindAnyObjectByType<FloorScenarioController>(), "FloorScenarioController required on 2F");
        }

        [UnityTest]
        public IEnumerator Floor3_ExperimentLab_HasIntactTrolleys_AndSkinnedMonsterRig()
        {
            yield return LoadSceneAndWaitFrames("Floor3_ExperimentLab", 4);

            int trolleyCount = 0;
            int brokenMeshes = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (!t.name.Contains("MedicalTrolley")) continue;
                trolleyCount++;
                foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) brokenMeshes++;
                }
            }
            Assert.GreaterOrEqual(trolleyCount, 3, "Floor3 must contain at least 3 MedicalTrolley instances");
            Assert.AreEqual(0, brokenMeshes, "MedicalTrolley must have zero null meshes");

            MonsterAI monster = Object.FindAnyObjectByType<MonsterAI>(FindObjectsInactive.Include);
            Assert.IsNotNull(monster, "MonsterAI must exist on Floor3");
            SkinnedMeshRenderer smr = monster.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Animator anim = monster.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(smr, "Monster must use SkinnedMeshRenderer");
            Assert.AreEqual(67, smr.bones.Length);
            Assert.IsNotNull(anim);
            Assert.AreEqual("ScotomaMonster", anim.runtimeAnimatorController.name);
        }

        [UnityTest]
        public IEnumerator Floor4_GameOverRespawn_And_RooftopHelipad_EscapeSequence()
        {
            yield return LoadSceneAndWaitFrames("Floor4_PatientWard", 4);

            // Verify GameOver overlay & retry lifecycle
            PauseAndOptionsUI pauseUi = PauseAndOptionsUI.EnsureInstance();
            Assert.IsNotNull(pauseUi);
            bool retryInvoked = false;
            pauseUi.ShowGameOver("자동화 테스트 사망 검증", () => retryInvoked = true);
            yield return null;
            Assert.IsTrue(pauseUi.IsGameOver);
            pauseUi.TriggerGameOverRetry();
            yield return null;
            Assert.IsTrue(retryInvoked, "GameOver retry callback must fire");
            Assert.IsFalse(pauseUi.IsGameOver);

            // Load Rooftop_Helipad & verify escape setup
            yield return LoadSceneAndWaitFrames("Rooftop_Helipad", 4);
            RooftopEscapeController escapeCtrl = RooftopEscapeController.Instance ?? Object.FindAnyObjectByType<RooftopEscapeController>();
            Assert.IsNotNull(escapeCtrl, "RooftopEscapeController required on Rooftop_Helipad");

            GameObject ramp = GameObject.Find("Helipad_AccessRamp");
            Assert.IsNotNull(ramp, "Helipad_AccessRamp required");
            float southY = ramp.transform.TransformPoint(new Vector3(0.0f, 0.0f, -0.5f)).y;
            float northY = ramp.transform.TransformPoint(new Vector3(0.0f, 0.0f, 0.5f)).y;
            Assert.Greater(northY, southY, "Helipad_AccessRamp must slope upward from south to north");

            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.RooftopHelipad);
            }
            escapeCtrl.OnInteractComplete();
            yield return null;
            Assert.IsTrue(RooftopEscapeController.IsEscapeSequenceRunning, "Rooftop helicopter escape sequence must start");
            pauseUi.ForceCloseImmediate(false);
        }

        [UnityTest]
        public IEnumerator G1_09_And_G4_04_VerticalCore_MarkerRegistry_ZeroFallback_And_NavGrid_E2E()
        {
            // 1. 1F Entrance_Lobby: MarkerRegistry zero-fallback, emergency stairwell & basement collapse ready
            FloorSceneMarkerRegistry.ResetFallbackCounter();
            yield return LoadSceneAndWaitFrames("Entrance_Lobby", 4);
            Assert.IsNotNull(FloorSceneMarkerRegistry.Active, "1F must have FloorSceneMarkerRegistry");
            Assert.AreEqual(0, FloorSceneMarkerRegistry.FallbackFindCountThisScene, "1F must execute 0 GameObject.Find fallbacks");
            Assert.IsNotNull(FloorSceneMarkerRegistry.ResolveObject("Lobby_Emergency_Stairwell"), "1F Lobby_Emergency_Stairwell required");
            Assert.IsNotNull(FloorSceneMarkerRegistry.ResolveObject("Lobby_Basement_Stairs"), "1F Lobby_Basement_Stairs required");
            Assert.IsNotNull(Object.FindAnyObjectByType<BasementStairCollapseEffect>(), "1F BasementStairCollapseEffect must be bound");

            // 2. 2F ResearchLab: MarkerRegistry zero-fallback
            FloorSceneMarkerRegistry.ResetFallbackCounter();
            yield return LoadSceneAndWaitFrames("Floor2_ResearchLab", 4);
            Assert.IsNotNull(FloorSceneMarkerRegistry.Active, "2F must have FloorSceneMarkerRegistry");
            Assert.AreEqual(0, FloorSceneMarkerRegistry.FallbackFindCountThisScene, "2F must execute 0 GameObject.Find fallbacks");

            // 3. 3F ExperimentLab: MarkerRegistry zero-fallback + vertical core + NavGrid walkability + stairwell arrival
            FloorSceneMarkerRegistry.ResetFallbackCounter();
            yield return LoadSceneAndWaitFrames("Floor3_ExperimentLab", 4);
            Assert.IsNotNull(FloorSceneMarkerRegistry.Active, "3F must have FloorSceneMarkerRegistry");
            Assert.AreEqual(0, FloorSceneMarkerRegistry.FallbackFindCountThisScene, "3F must execute 0 GameObject.Find fallbacks");
            Assert.IsNotNull(FloorSceneMarkerRegistry.ResolveObject("Stairwell_Arrival"), "3F Stairwell_Arrival marker required");
            Assert.IsNotNull(FloorSceneMarkerRegistry.ResolveObject("Upper_Emergency_Stair_Exit"), "3F Upper_Emergency_Stair_Exit marker required");
            Assert.IsNotNull(FloorSceneMarkerRegistry.ResolveObject("Emergency_Fire_Door_Hinge"), "3F Emergency_Fire_Door_Hinge required");
            MonsterAI m3 = Object.FindAnyObjectByType<MonsterAI>(FindObjectsInactive.Include);
            Assert.IsNotNull(m3);
            Assert.IsNotNull(m3.NavGrid, "3F Monster NavGrid must be built");
            Assert.Greater(m3.NavGrid.WalkableCellCount, 200, "3F NavGrid must have sufficient walkable corridor area");
            List<Vector3> path3F = new List<Vector3>(32);
            Assert.IsTrue(m3.NavGrid.ComputePath(m3.transform.position, new Vector3(0.0f, 0.0f, 8.0f), path3F), "3F Monster NavGrid must compute corridor path");

            // 4. 4F PatientWard: MarkerRegistry zero-fallback + vertical core + NavGrid walkability + pathfinding
            FloorSceneMarkerRegistry.ResetFallbackCounter();
            yield return LoadSceneAndWaitFrames("Floor4_PatientWard", 4);
            Assert.IsNotNull(FloorSceneMarkerRegistry.Active, "4F must have FloorSceneMarkerRegistry");
            Assert.AreEqual(0, FloorSceneMarkerRegistry.FallbackFindCountThisScene, "4F must execute 0 GameObject.Find fallbacks");
            Assert.IsNotNull(FloorSceneMarkerRegistry.ResolveObject("Stairwell_Arrival"), "4F Stairwell_Arrival marker required");
            Assert.IsNotNull(FloorSceneMarkerRegistry.ResolveObject("Upper_Emergency_Stair_Exit"), "4F Upper_Emergency_Stair_Exit marker required");
            MonsterAI m4 = Object.FindAnyObjectByType<MonsterAI>(FindObjectsInactive.Include);
            Assert.IsNotNull(m4);
            Assert.IsNotNull(m4.NavGrid, "4F Monster NavGrid must be built");
            Assert.Greater(m4.NavGrid.WalkableCellCount, 200, "4F NavGrid must have sufficient walkable corridor area");
            List<Vector3> path4F = new List<Vector3>(32);
            Assert.IsTrue(m4.NavGrid.ComputePath(m4.transform.position, new Vector3(0.0f, 0.0f, 16.0f), path4F), "4F Monster NavGrid must compute corridor path");

            // 5. Rooftop_Helipad: MarkerRegistry zero-fallback
            FloorSceneMarkerRegistry.ResetFallbackCounter();
            yield return LoadSceneAndWaitFrames("Rooftop_Helipad", 4);
            Assert.IsNotNull(FloorSceneMarkerRegistry.Active, "Rooftop must have FloorSceneMarkerRegistry");
            Assert.AreEqual(0, FloorSceneMarkerRegistry.FallbackFindCountThisScene, "Rooftop must execute 0 GameObject.Find fallbacks");
        }

        [UnityTest]
        public IEnumerator WaveP1_2_Onboarding_ConfirmModals_Accessibility_And_UiFocus_E2E()
        {
            // Clean defaults before test
            ScotomaUserSettings.ResetToDefaults();
            ScotomaSaveSystem.DeleteCheckpoint();

            // 1. G3-05 & G3-08 on Main Title scene (with checkpoint saved so Continue button appears = 6 buttons)
            RunProgressState dummyProgress = new RunProgressState
            {
                CurrentFloor = FacilityFloor.ResearchLab2F,
                HasLobby1FKeycard = true
            };
            ScotomaSaveSystem.SaveCheckpoint(dummyProgress, 123.0f, false, null);

            yield return LoadSceneAndWaitFrames("Main", 4);
            TitleMenuController title = Object.FindAnyObjectByType<TitleMenuController>();
            Assert.IsNotNull(title);
            Assert.IsTrue(title.HasRuntimeContinueButton, "Continue button must appear when checkpoint exists");
            Assert.IsTrue(title.HasRuntimeCreditsButton, "Credits button must appear");

            // MainNavigation uses VerticalLayoutGroup & explicit navigation chain (4 core tabs + Continue = 5)
            GameObject navObj = GameObject.Find("MainNavigation");
            Assert.IsNotNull(navObj.GetComponent<VerticalLayoutGroup>(), "MainNavigation must have VerticalLayoutGroup");
            Button[] navButtons = navObj.GetComponentsInChildren<Button>(false);
            Assert.AreEqual(5, navButtons.Length, "MainNavigation must have 5 active buttons with Continue (Credits is bottom-left)");
            Assert.AreEqual(Navigation.Mode.Explicit, navButtons[0].navigation.mode, "MainNavigation buttons must have explicit gamepad/keyboard navigation");

            // G3-05: Clicking NewGame while checkpoint exists must open overwrite confirm dialog, NOT delete checkpoint
            title.NewGame();
            yield return null;
            Assert.IsTrue(title.IsNewGameConfirmOpen, "NewGame with existing checkpoint must open confirmation dialog");
            Assert.IsTrue(ScotomaSaveSystem.HasValidCheckpoint(), "Checkpoint must NOT be deleted before user confirms");
            title.CloseDialog();
            yield return null;
            Assert.IsFalse(title.IsNewGameConfirmOpen);
            Assert.IsTrue(ScotomaSaveSystem.HasValidCheckpoint(), "Canceling NewGame confirmation must keep checkpoint intact");
            ScotomaSaveSystem.DeleteCheckpoint();

            // 2. G1-06 & G3-06 & G3-05 & G3-08 on Entrance_Lobby (1F)
            yield return LoadSceneAndWaitFrames("Entrance_Lobby", 4);
            HUDController hud = HUDController.Instance ?? Object.FindAnyObjectByType<HUDController>();
            Assert.IsNotNull(hud, "HUDController must exist on 1F");
            Assert.IsTrue(hud.IsOnboardingActive, "G1-06: 1F onboarding guide must be active on fresh start");
            Assert.AreEqual(0, hud.CurrentOnboardingStepIndex);

            // G3-06: Closed Captions (CC)
            ScotomaUserSettings.ClosedCaptionsEnabled = true;
            hud.NotifyAudioCaption(ScotomaSfxId.MonsterFootstep, Vector3.right * 5.0f, true);
            yield return null;
            Assert.GreaterOrEqual(hud.ActiveClosedCaptionCount, 1, "G3-06: Closed captions must display when enabled");
            Assert.IsTrue(hud.LatestClosedCaptionText.Contains("변이체 발소리"), "Caption text must describe monster footstep");

            // G3-06: Motion Sickness Reduction on PlayerController
            Scotoma.Player.PlayerController player = Object.FindAnyObjectByType<Scotoma.Player.PlayerController>();
            Assert.IsNotNull(player);
            ScotomaUserSettings.ReduceMotionSickness = true;
            player.SetMutationStage(Scotoma.Player.PlayerMutationStage.Stage2_ShortSprintFatigue, true);
            yield return null;
            yield return null;
            Assert.IsTrue(player.IsMotionReductionActive);
            Assert.AreEqual(0.0f, player.ActiveChromaticAberrationIntensity, 0.001f, "G3-06: ChromaticAberration must be 0 when ReduceMotionSickness is enabled");
            Assert.AreEqual(0.0f, player.ActiveLensDistortionIntensity, 0.001f, "G3-06: LensDistortion must be 0 when ReduceMotionSickness is enabled");

            // G3-05 & G3-08: PauseAndOptionsUI ConfirmModal & Gamepad Focus
            PauseAndOptionsUI pauseUi = PauseAndOptionsUI.EnsureInstance();
            pauseUi.OpenPauseMenu();
            yield return null;
            Assert.IsTrue(PauseAndOptionsUI.IsOpen);
            Assert.IsNotNull(EventSystem.current.currentSelectedGameObject, "G3-08: PauseMain must auto-select a button for pad/keyboard");
            pauseUi.RequestReturnToTitle();
            yield return null;
            Assert.IsTrue(pauseUi.IsConfirmModalOpen, "G3-05: ReturnToTitle must open ConfirmModal");
            Assert.IsNotNull(EventSystem.current.currentSelectedGameObject, "G3-08: ConfirmModal must auto-select Cancel button");
            pauseUi.CancelConfirmModal();
            yield return null;
            Assert.IsFalse(pauseUi.IsConfirmModalOpen, "CancelConfirmModal must close ConfirmModal safely");
            pauseUi.ForceCloseImmediate(false);

            // G3-06 & G3-08: BreakerPuzzleUI Colorblind + Expand Scaler + Gamepad Focus
            ScotomaUserSettings.ColorblindMode = ScotomaColorblindMode.DeuteranopiaProtanopia;
            BreakerPuzzleUI breakerUi = BreakerPuzzleUI.EnsureInstance();
            CanvasScaler breakerScaler = breakerUi.GetComponent<CanvasScaler>();
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, breakerScaler.screenMatchMode, "G3-08: BreakerPuzzleUI must use Expand CanvasScaler");
            breakerUi.OpenPuzzle(BreakerPuzzleConfig.CreateBasementMainPreset(), Vector3.zero, null, null, null);
            yield return null;
            Assert.IsTrue(BreakerPuzzleUI.IsOpen);
            Assert.IsNotNull(EventSystem.current.currentSelectedGameObject, "G3-08: BreakerPuzzleUI must auto-select first switch for pad/keyboard");
            breakerUi.ForceCloseImmediate(false);

            ScotomaUserSettings.ResetToDefaults();
        }

        [UnityTest]
        public IEnumerator ClueFragments_InventoryUI_CheckpointRollback_And_SecondBlackoutSyringe_E2E()
        {
            // 1. Clue consolidation & Fragment partial -> complete assembly
            Assert.AreEqual(8, ClueDocumentBinder.TotalClueCount, "Consolidated clue count must be 8");
            DocumentReaderUI reader = DocumentReaderUI.EnsureInstance();
            reader.ResetReadHistory();

            ClueDocumentData testParent = new ClueDocumentData
            {
                DocumentId = "Test_Frag_Doc",
                Title = "테스트 조각 문서",
                BodyText = "전체 복원 본문"
            };
            ClueFragmentData frag1 = new ClueFragmentData
            {
                FragmentId = "Test_Frag_Doc#1",
                ParentDocumentId = testParent.DocumentId,
                FragmentIndex = 1,
                TotalFragments = 2,
                FragmentExcerpt = "첫 번째 조각 내용",
                ParentDocument = testParent
            };
            ClueFragmentData frag2 = new ClueFragmentData
            {
                FragmentId = "Test_Frag_Doc#2",
                ParentDocumentId = testParent.DocumentId,
                FragmentIndex = 2,
                TotalFragments = 2,
                FragmentExcerpt = "두 번째 조각 내용",
                ParentDocument = testParent
            };

            bool done1 = reader.CollectFragment(frag1, false);
            Assert.IsFalse(done1, "1/2 fragment must remain incomplete");
            Assert.IsFalse(reader.HasReadDocument(testParent.DocumentId));
            Assert.AreEqual(1, reader.CollectedFragmentCount);

            // 2. FloorEntrySnapshot rollback: rolls back items & incomplete fragments, preserves completed clues
            yield return LoadSceneAndWaitFrames("Floor3_ExperimentLab", 4);
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            Assert.IsNotNull(ftm);

            // On 1st visit (PowerRestored), 3F must NOT spawn NecrosisSyringePickup
            Assert.IsNull(Object.FindAnyObjectByType<Scotoma.Interaction.NecrosisSyringePickup>(), "1st visit 3F must not spawn syringe before 2nd blackout");

            ftm.CaptureFloorEntrySnapshot();
            // Simulate picking up 3F->4F keycard, 1 incomplete fragment, AND 1 completed clue on 3F
            ftm.RecordKeycardCollected(Scotoma.Interaction.KeycardRole.Floor3_ToElevator4F);
            ClueDocumentData completedDoc = new ClueDocumentData { DocumentId = "Test_Completed_On_3F", Title = "완성 단서", BodyText = "본문" };
            reader.OpenDocument(completedDoc);
            reader.ForceCloseImmediate();
            ClueFragmentData incompleteOn3F = new ClueFragmentData
            {
                FragmentId = "Test_3F_Incomplete#1",
                ParentDocumentId = "Test_3F_Incomplete",
                FragmentIndex = 1,
                TotalFragments = 2,
                FragmentExcerpt = "3층 미완성 조각",
                ParentDocument = new ClueDocumentData { DocumentId = "Test_3F_Incomplete", Title = "미완성", BodyText = "전체" }
            };
            reader.CollectFragment(incompleteOn3F, false);
            Assert.IsTrue(ftm.Progress.HasFloor3To4FKeycard);
            Assert.IsTrue(reader.HasCollectedFragment(incompleteOn3F.FragmentId));

            // Trigger rollback (simulating GameOver checkpoint retry)
            ftm.RollbackCurrentFloorItemsAndIncompleteFragments();
            Assert.IsFalse(ftm.Progress.HasFloor3To4FKeycard, "Item acquired on current floor must roll back on GameOver");
            Assert.IsFalse(reader.HasCollectedFragment(incompleteOn3F.FragmentId), "Incomplete fragment acquired on current floor must roll back on GameOver");
            Assert.IsTrue(reader.HasReadDocument(completedDoc.DocumentId), "Completed clue must be preserved after GameOver rollback");

            // Complete frag2 -> assembles into completed clue
            bool done2 = reader.CollectFragment(frag2, false);
            Assert.IsTrue(done2, "2/2 fragment must assemble complete document");
            Assert.IsTrue(reader.HasReadDocument(testParent.DocumentId));

            // 3. InventoryUI Q-key overlay opens, pauses timeScale, switches 3 tabs, and closes cleanly
            InventoryUI inv = InventoryUI.EnsureInstance();
            inv.OpenInventory(InventoryUI.InventoryTab.Items);
            yield return null;
            Assert.IsTrue(InventoryUI.IsOpen);
            Assert.AreEqual(0.0f, Time.timeScale, 0.001f, "InventoryUI must pause Time.timeScale");
            inv.SelectTab(InventoryUI.InventoryTab.CompletedClues);
            inv.SelectTab(InventoryUI.InventoryTab.Fragments);
            inv.CloseInventory();
            yield return null;
            Assert.IsFalse(InventoryUI.IsOpen);
            Assert.Greater(Time.timeScale, 0.5f);

            // 4. 2nd Blackout on 3F spawns NecrosisSyringePickup (after 2F SOS radio) & 4F removes backup syringe
            ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.ResearchLab2F);
            ftm.RecordPowerState(FacilityPowerState.SecondBlackout_Emergency);
            var radioMethod = typeof(FloorTransitionManager).GetMethod(
                "TryRecordHelicopterRescueRequest",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(radioMethod);
            Assert.IsTrue((bool)radioMethod.Invoke(ftm, null));
            ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.ExperimentLab3F);
            yield return LoadSceneAndWaitFrames("Floor3_ExperimentLab", 4);
            Assert.IsNotNull(Object.FindAnyObjectByType<Scotoma.Interaction.NecrosisSyringePickup>(), "2nd blackout 3F must spawn NecrosisSyringePickup");
            Assert.IsTrue(ftm.CanTravelByEmergencyStairwell(FacilityFloor.PatientWard4F));

            yield return LoadSceneAndWaitFrames("Floor4_PatientWard", 4);
            Assert.IsNull(Object.FindAnyObjectByType<Scotoma.Interaction.NecrosisSyringePickup>(), "4F must not spawn backup syringe (3F single location)");
            Assert.IsTrue(ftm.CanTravelByEmergencyStairwell(FacilityFloor.ExperimentLab3F), "4F must allow emergency stairwell descent to 3F during 2nd blackout");

            reader.ResetReadHistory();
        }

        [UnityTest]
        public IEnumerator Phase2_AllRemainingP1_Runtime_E2E()
        {
            // 1. G4-07 Shader registry warmup & serialized material instantiation
            Assert.IsTrue(ScotomaShaderRegistry.HasWarmedUp, "ScotomaShaderRegistry must warm up variants on startup");
            Assert.IsNotNull(ScotomaShaderRegistry.Instance, "ScotomaShaderRegistry.asset must load from Resources");
            Material runtimeEmissionMat = ScotomaShaderRegistry.CreateLitMaterialInstance("PM_Test_Emission", true);
            Assert.IsNotNull(runtimeEmissionMat);
            Assert.IsTrue(runtimeEmissionMat.IsKeywordEnabled("_EMISSION"));
            Object.Destroy(runtimeEmissionMat);

            // 2. G6-04 Steam manager bootstrap, achievement unlock, Rich Presence, and Overlay auto-pause
            yield return LoadSceneAndWaitFrames("Entrance_Lobby", 4);
            ScotomaSteamManager steam = ScotomaSteamManager.EnsureInstance();
            Assert.IsNotNull(steam);
            Assert.IsTrue(steam.IsSteamReady);
            steam.UnlockAchievement(ScotomaAchievementId.ACH_POWER_RESTORED_1F);
            Assert.IsTrue(steam.IsAchievementUnlocked(ScotomaAchievementId.ACH_POWER_RESTORED_1F));
            steam.UpdateRichPresenceForFloor(FacilityFloor.Lobby1F, false);
            Assert.IsTrue(steam.CurrentRichPresence.Contains("1F Main Lobby"));

            // Overlay activation triggers automatic game pause
            PauseAndOptionsUI pauseUi = PauseAndOptionsUI.EnsureInstance();
            pauseUi.ForceCloseImmediate(false);
            yield return null;
            steam.NotifyOverlayActivated(true);
            yield return null;
            Assert.IsTrue(PauseAndOptionsUI.IsOpen, "Steam Overlay activation must auto-pause gameplay");
            Assert.AreEqual(0.0f, Time.timeScale, 0.001f);
            pauseUi.ResumeGame();
            yield return null;
            Assert.IsFalse(PauseAndOptionsUI.IsOpen);

            // 3. G3-04 Live KO <-> EN localization switching
            ScotomaUserSettings.Language = ScotomaLanguage.English;
            Assert.AreEqual("Paused", ScotomaLocalization.Get("pause.title"));
            ScotomaUserSettings.Language = ScotomaLanguage.Korean;
            Assert.AreEqual("일시정지", ScotomaLocalization.Get("pause.title"));

            // 4. G4-08 Single checkpoint save + Steam Cloud mirror + simplified TitleMenu (no save slot button)
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScotomaPM_P1_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tempDir);
            try
            {
                ScotomaSaveSystem.SetCustomDirectoryForTesting(tempDir);
                RunProgressState p = RunProgressState.CreateInitial();
                p.CurrentFloor = FacilityFloor.ExperimentLab3F;
                Assert.IsTrue(ScotomaSaveSystem.SaveCheckpoint(p, 95.0f, false, null));
                Assert.IsTrue(steam.TryReadCloudFile(System.IO.Path.GetFileName(ScotomaSaveSystem.CheckpointFilePath), out string cloudJson));
                Assert.IsTrue(cloudJson.Contains("\"SchemaVersion\": 2") || cloudJson.Contains("\"SchemaVersion\":2"));

                yield return LoadSceneAndWaitFrames("Main", 4);
                TitleMenuController title = Object.FindAnyObjectByType<TitleMenuController>();
                Assert.IsNotNull(title);
                Assert.IsTrue(title.HasRuntimeContinueButton, "Title menu must show Continue when checkpoint exists");
                Assert.IsTrue(title.HasRuntimeCreditsButton, "Title menu must expose bottom-left Credits button");
            }
            finally
            {
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
                try { System.IO.Directory.Delete(tempDir, true); } catch { }
            }
        }

        [UnityTest]
        public IEnumerator Phase3_AllRemainingP2_Runtime_E2E()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScotomaPM_P2_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tempDir);
            try
            {
                ScotomaSaveSystem.SetCustomDirectoryForTesting(tempDir);

                // 1. G3-07: Custom Horror Cursor, TMP SDF fallback chain, and 4-language (KO/EN/JA/ZH) live switching
                Assert.IsTrue(ScotomaUiTheme.ApplyCustomHorrorCursor(), "G3-07: Custom horror cursor must load and apply");
                Assert.IsNotNull(ScotomaUiTheme.GetTmpTerminalFont(), "G3-07: TMP primary SDF font asset must load");
                Assert.IsNotNull(ScotomaUiTheme.GetTmpCjkFallbackFont(), "G3-07: TMP CJK fallback SDF font asset must load");

                ScotomaUserSettings.Language = ScotomaLanguage.Japanese;
                Assert.AreEqual("一時停止", ScotomaLocalization.Get("pause.title"));
                Assert.IsNotNull(ScotomaUiTheme.GetTerminalFont(false));

                ScotomaUserSettings.Language = ScotomaLanguage.SimplifiedChinese;
                Assert.AreEqual("已暂停", ScotomaLocalization.Get("pause.title"));

                ScotomaUserSettings.Language = ScotomaLanguage.Korean;
                Assert.AreEqual("일시정지", ScotomaLocalization.Get("pause.title"));

                // 2. G2-08 & G1-08 & G4-06 on Entrance_Lobby
                yield return LoadSceneAndWaitFrames("Entrance_Lobby", 4);

                Scotoma.Player.PlayerController player = Object.FindAnyObjectByType<Scotoma.Player.PlayerController>();
                Assert.IsNotNull(player);
                Scotoma.Player.PlayerViewmodelController vm = player.ViewmodelController;
                Assert.IsNotNull(vm, "G2-08: PlayerViewmodelController must auto-attach to PlayerController");
                Assert.IsTrue(vm.IsRigBuilt, "G2-08: Viewmodel rig must be constructed under player camera");

                vm.PlayKeycardSwipeAnimation();
                yield return null;
                Assert.IsTrue(vm.IsActionAnimating, "G2-08: Keycard swipe animation must play");
                Assert.AreEqual(Scotoma.Player.PlayerViewmodelItem.SecurityKeycard, vm.ActiveItem);

                vm.PlaySyringeInjectCutscene(null);
                yield return null;
                Assert.IsTrue(vm.IsCutscenePlaying, "G2-08: 4F Syringe injection cutscene must trigger cleanly");
                Assert.AreEqual(Scotoma.Player.PlayerViewmodelItem.NecrosisSyringe, vm.ActiveItem);

                // G1-08: Speedrun timer HUD toggle + True Ending evaluation & career persistence
                HUDController hud = HUDController.Instance ?? Object.FindAnyObjectByType<HUDController>();
                Assert.IsNotNull(hud);
                ScotomaUserSettings.ShowSpeedrunTimer = true;
                yield return null;
                Assert.IsTrue(hud.IsSpeedrunTimerVisible, "G1-08: Speedrun timer HUD must show when enabled");
                ScotomaUserSettings.ShowSpeedrunTimer = false;
                yield return null;
                Assert.IsFalse(hud.IsSpeedrunTimerVisible, "G1-08: Speedrun timer HUD must hide when disabled");

                ScotomaRunClearRecord trueRecord = ScotomaRunRanking.Evaluate(
                    680.0f,
                    ScotomaDifficultyLevel.Standard,
                    ClueDocumentBinder.TotalClueCount,
                    ClueDocumentBinder.TotalClueCount,
                    0,
                    true);
                Assert.AreEqual(ScotomaEndingType.TrueEnding_FullArchive, trueRecord.EndingType);
                Assert.AreEqual(ScotomaClearRank.S, trueRecord.Rank);
                Assert.IsTrue(ScotomaSaveSystem.RecordRunClear(trueRecord, out CareerRecordsData savedCareer));
                Assert.IsTrue(savedCareer.UnlockedTrueEnding);

                // G4-06: Asset streaming manager + async resource load + memory trim
                ScotomaAssetStreamingManager streamer = ScotomaAssetStreamingManager.EnsureInstance();
                Assert.IsNotNull(streamer);
                Assert.IsTrue(QualitySettings.streamingMipmapsActive, "G4-06: streamingMipmapsActive must be enabled");
                Texture2D asyncCursor = null;
                yield return streamer.LoadAssetAsync<Texture2D>(ScotomaUiTheme.CustomCursorResourcePath, tex => asyncCursor = tex);
                Assert.IsNotNull(asyncCursor, "G4-06: Async streaming backend must load cursor texture");
                int beforeTrim = streamer.MemoryTrimCount;
                streamer.TrimUnusedMemoryAfterTransition();
                for (int i = 0; i < 6 && streamer.MemoryTrimCount == beforeTrim; i++) yield return null;
                Assert.Greater(streamer.MemoryTrimCount, beforeTrim, "G4-06: Memory trim must complete after transition");

                // G6-06: Steam Deck profile applies cleanly without UI exceptions
                ScotomaUserSettings.ApplySteamDeckRecommendedProfile();
                Assert.AreEqual(1280, ScotomaUserSettings.ResolutionWidth);
                Assert.AreEqual(800, ScotomaUserSettings.ResolutionHeight);
                Assert.AreEqual(60, ScotomaUserSettings.TargetFpsCap);
            }
            finally
            {
                ScotomaUserSettings.ResetToDefaults();
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
                try { System.IO.Directory.Delete(tempDir, true); } catch { }
            }
        }

        [UnityTest]
        public IEnumerator EmergencyStairwell_5LevelDoors_RooftopDescent_And_NoDuplicate1FKeyPickups_E2E()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm != null)
            {
                ftm.ResetFullRun();
            }

            // 1. 1F: 키카드·지하실 열쇠 각 1개만 존재 (이중 배치/이중 감지 방지) + 2차 정전 비상계단 문 4개(2F/3F/4F/RF)
            yield return LoadSceneAndWaitFrames("Entrance_Lobby", 4);
            ftm = FloorTransitionManager.Instance;
            Assert.IsNotNull(ftm);
            ftm.RecordPowerState(FacilityPowerState.SecondBlackout_Emergency);

            Keycard[] lobbyCards = Object.FindObjectsByType<Keycard>(FindObjectsInactive.Exclude);
            int lobbyKeycardCount = 0;
            int basementKeyCount = 0;
            for (int i = 0; i < lobbyCards.Length; i++)
            {
                if (lobbyCards[i].Role == KeycardRole.Lobby1F_GateAndElevator2F) lobbyKeycardCount++;
                else if (lobbyCards[i].Role == KeycardRole.Lobby1F_BasementDoorKey) basementKeyCount++;
            }
            Assert.AreEqual(1, lobbyKeycardCount, "1F 로비 보안 키카드는 정확히 1개여야 합니다.");
            Assert.AreEqual(1, basementKeyCount, "지하 전기실 열쇠는 정확히 1개여야 합니다.");

            AssertStairwellDoorTargets(FacilityFloor.Lobby1F, new[]
            {
                FacilityFloor.ResearchLab2F,
                FacilityFloor.ExperimentLab3F,
                FacilityFloor.PatientWard4F,
                FacilityFloor.RooftopHelipad
            });

            // 2. 2F: 비상계단 문 4개(1F/3F/4F/RF)
            yield return LoadSceneAndWaitFrames("Floor2_ResearchLab", 4);
            AssertStairwellDoorTargets(FacilityFloor.ResearchLab2F, new[]
            {
                FacilityFloor.Lobby1F,
                FacilityFloor.ExperimentLab3F,
                FacilityFloor.PatientWard4F,
                FacilityFloor.RooftopHelipad
            });

            // 3. 3F: 비상계단 문 4개(1F/2F/4F/RF)
            yield return LoadSceneAndWaitFrames("Floor3_ExperimentLab", 4);
            AssertStairwellDoorTargets(FacilityFloor.ExperimentLab3F, new[]
            {
                FacilityFloor.Lobby1F,
                FacilityFloor.ResearchLab2F,
                FacilityFloor.PatientWard4F,
                FacilityFloor.RooftopHelipad
            });

            // 4. 4F: 비상계단 문 4개(1F/2F/3F/RF)
            yield return LoadSceneAndWaitFrames("Floor4_PatientWard", 4);
            AssertStairwellDoorTargets(FacilityFloor.PatientWard4F, new[]
            {
                FacilityFloor.Lobby1F,
                FacilityFloor.ResearchLab2F,
                FacilityFloor.ExperimentLab3F,
                FacilityFloor.RooftopHelipad
            });

            // 5. 옥상: 4F 재하강 방화문 존재 및 2차 정전 시 즉시 상호작용 가능
            yield return LoadSceneAndWaitFrames("Rooftop_Helipad", 4);
            ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.RooftopHelipad);
            EmergencyStairFloorDoor[] roofDoors = Object.FindObjectsByType<EmergencyStairFloorDoor>(FindObjectsInactive.Exclude);
            Assert.GreaterOrEqual(roofDoors.Length, 1, "Rooftop_Helipad must have descent EmergencyStairFloorDoor");
            bool has4FDescent = false;
            for (int i = 0; i < roofDoors.Length; i++)
            {
                if (roofDoors[i].TargetFloor == FacilityFloor.PatientWard4F)
                {
                    has4FDescent = true;
                    Assert.IsFalse(roofDoors[i].RequiresRooftopKey, "옥상->4층 재하강은 열쇠 제한 없이 허용되어야 합니다.");
                    Assert.IsTrue(roofDoors[i].CanInteract(), "옥상->4층 재하강 방화문이 활성화되어 있어야 합니다.");
                    Assert.IsFalse(string.IsNullOrEmpty(roofDoors[i].GetInteractPrompt()));
                }
            }
            Assert.IsTrue(has4FDescent, "Rooftop_Helipad must expose a PatientWard4F descent door");
        }

        [UnityTest]
        public IEnumerator OptionsModal_Tabs_FooterOrder_TabScopedReset_And_SaveRevert_WorkAsExpected()
        {
            ScotomaSettingsSnapshot baseline = ScotomaUserSettings.CaptureSnapshot();
            try
            {
                ScotomaUserSettings.ResetToDefaults();
                yield return LoadSceneAndWaitFrames("Main", 3);

                PauseAndOptionsUI ui = PauseAndOptionsUI.EnsureInstance();
                bool closedCalled = false;
                ui.OpenStandaloneOptions(() => closedCalled = true);
                yield return null;

                // 1. 기본 선택 탭은 '게임플레이 · 언어 · 진단'이며 타 탭 패널은 비활성화
                Assert.IsTrue(ui.IsOptionsOpen);
                Assert.AreEqual(ScotomaSettingsCategory.GameplayLanguageDiagnostics, ui.ActiveOptionsTab);

                Transform optionsCard = ui.transform.Find("PauseAndOptions_Backdrop/OptionsCard");
                Assert.IsNotNull(optionsCard, "OptionsCard must exist");

                Transform scrollContent = optionsCard.Find("OptionsScroll_Viewport/OptionsScroll_Content");
                Assert.IsNotNull(scrollContent, "OptionsScroll_Content must exist");
                Assert.IsTrue(scrollContent.Find("TabPanel_Gameplay").gameObject.activeSelf);
                Assert.IsFalse(scrollContent.Find("TabPanel_Accessibility").gameObject.activeSelf);
                Assert.IsFalse(scrollContent.Find("TabPanel_DisplayGraphics").gameObject.activeSelf);
                Assert.IsFalse(scrollContent.Find("TabPanel_Audio").gameObject.activeSelf);
                Assert.IsFalse(scrollContent.Find("TabPanel_Controls").gameObject.activeSelf);
                Assert.IsFalse(scrollContent.Find("TabPanel_KeyBindings").gameObject.activeSelf);

                // 2. 하단 버튼 3개 순서: 좌->우 (저장하기, 기본값 복원, 돌아가기)
                Transform footerRow = optionsCard.Find("OptionsFooterRow");
                Assert.IsNotNull(footerRow, "OptionsFooterRow must exist");
                Assert.AreEqual(3, footerRow.childCount, "OptionsFooterRow must have exactly 3 buttons");
                Assert.AreEqual("Btn_SaveOpt", footerRow.GetChild(0).name);
                Assert.AreEqual("Btn_ResetOpt", footerRow.GetChild(1).name);
                Assert.AreEqual("Btn_BackFromOpt", footerRow.GetChild(2).name);

                // 3. 탭 전환 및 탭 한정 기본값 복원 검증
                ui.SelectOptionsTab(ScotomaSettingsCategory.Audio, false);
                yield return null;
                Assert.AreEqual(ScotomaSettingsCategory.Audio, ui.ActiveOptionsTab);
                Assert.IsTrue(scrollContent.Find("TabPanel_Audio").gameObject.activeSelf);
                Assert.IsFalse(scrollContent.Find("TabPanel_Gameplay").gameObject.activeSelf);

                ScotomaUserSettings.MasterVolume = 0.30f;
                ScotomaUserSettings.MouseSensitivity = 4.5f;

                ui.SelectOptionsTab(ScotomaSettingsCategory.Controls, false);
                yield return null;
                ui.TriggerResetActiveOptionsTab();
                Assert.AreEqual(ScotomaUserSettings.DefaultMouseSensitivity, ScotomaUserSettings.MouseSensitivity, 0.01f, "선택 탭(Controls)만 기본값 복원되어야 합니다.");
                Assert.AreEqual(0.30f, ScotomaUserSettings.MasterVolume, 0.01f, "비선택 탭(Audio)의 변경 값은 유지되어야 합니다.");

                // 4. A안: 저장 없이 돌아가기 시 진입 시점 스냅샷으로 되돌림
                ui.TriggerBackFromOptions();
                yield return null;
                Assert.IsTrue(closedCalled);
                Assert.IsFalse(ui.IsOptionsOpen);
                Assert.AreEqual(ScotomaUserSettings.DefaultMasterVolume, ScotomaUserSettings.MasterVolume, 0.01f, "저장 없이 돌아가기 시 미저장 변경은 복원되어야 합니다.");

                // 5. 저장하기 후 돌아가기 시 변경 값 영구 유지 + 재오픈 시 기본 탭 재선택
                closedCalled = false;
                ui.OpenStandaloneOptions(() => closedCalled = true);
                yield return null;
                Assert.AreEqual(ScotomaSettingsCategory.GameplayLanguageDiagnostics, ui.ActiveOptionsTab, "재팝업 시 기본 탭은 게임플레이 · 언어 · 진단이어야 합니다.");

                ui.SelectOptionsTab(ScotomaSettingsCategory.Audio, false);
                ScotomaUserSettings.MasterVolume = 0.42f;
                ui.TriggerSaveOptions();
                ui.TriggerBackFromOptions();
                yield return null;

                Assert.IsTrue(closedCalled);
                Assert.AreEqual(0.42f, ScotomaUserSettings.MasterVolume, 0.01f, "저장하기 후 돌아가기 시 변경 값이 유지되어야 합니다.");
            }
            finally
            {
                PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
                ScotomaUserSettings.RestoreSnapshot(in baseline, true);
            }
        }

        private static void AssertStairwellDoorTargets(FacilityFloor currentFloor, FacilityFloor[] expectedTargets)
        {
            EmergencyStairFloorDoor[] doors = Object.FindObjectsByType<EmergencyStairFloorDoor>(FindObjectsInactive.Exclude);
            Assert.AreEqual(expectedTargets.Length, doors.Length, $"{currentFloor} 비상계단은 정확히 {expectedTargets.Length}개 타 층 방화문을 가져야 합니다.");

            HashSet<FacilityFloor> found = new HashSet<FacilityFloor>();
            for (int i = 0; i < doors.Length; i++)
            {
                EmergencyStairFloorDoor d = doors[i];
                Assert.AreNotEqual(currentFloor, d.TargetFloor, $"{currentFloor} 비상계단에 자기 층({currentFloor}) 이동 문이 중복되면 안 됩니다.");
                Assert.IsTrue(found.Add(d.TargetFloor), $"{currentFloor} 비상계단에 중복 목적지 문({d.TargetFloor})이 있습니다.");
                Assert.IsFalse(string.IsNullOrEmpty(d.GetInteractPrompt()), $"{currentFloor}->{d.TargetFloor} 방화문 프롬프트가 비어 있습니다.");

                if (d.TargetFloor == FacilityFloor.RooftopHelipad)
                {
                    Assert.IsTrue(d.RequiresRooftopKey, "옥상 방화문은 옥상 열쇠가 필요해야 합니다.");
                    Assert.IsFalse(d.CanInteract(), "옥상 열쇠 미소지 시 옥상 방화문은 잠겨 있어야 합니다.");
                }
                else
                {
                    Assert.IsFalse(d.RequiresRooftopKey, $"{d.TargetFloor} 방화문은 옥상 외 층이므로 열쇠 제한이 없어야 합니다.");
                    Assert.IsTrue(d.CanInteract(), $"2차 정전 상태에서 {currentFloor}->{d.TargetFloor} 방화문은 자유 출입 가능해야 합니다.");
                }
            }

            for (int i = 0; i < expectedTargets.Length; i++)
            {
                Assert.IsTrue(found.Contains(expectedTargets[i]), $"{currentFloor} 비상계단에 {expectedTargets[i]} 방화문이 누락되었습니다.");
            }
        }
    }
}
