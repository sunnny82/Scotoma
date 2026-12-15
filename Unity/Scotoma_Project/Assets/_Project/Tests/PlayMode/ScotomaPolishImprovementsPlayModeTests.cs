using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Monster;
using Scotoma.Player;
using Scotoma.UI;

namespace Scotoma.Tests.PlayMode
{
    public sealed class ScotomaPolishImprovementsPlayModeTests
    {
        private static IEnumerator LoadSceneAndWait(string sceneName, int frames = 5)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            while (op != null && !op.isDone) yield return null;
            for (int i = 0; i < frames; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator Requirement1_And_2_NoTemporaryHandMeshes_And_MinimalHudWorks()
        {
            ScotomaSettingsSnapshot snap = ScotomaUserSettings.CaptureSnapshot();
            try
            {
                ScotomaUserSettings.ShowMinimalHud = true;
                FloorTransitionManager.Instance?.ResetFullRun();
                yield return LoadSceneAndWait("Entrance_Lobby", 5);

                PlayerController player = Object.FindAnyObjectByType<PlayerController>();
                Assert.IsNotNull(player);
                PlayerViewmodelController vm = player.ViewmodelController;
                Assert.IsNotNull(vm);
                Assert.IsTrue(vm.IsRigBuilt);
                Assert.IsFalse(vm.HasVisibleHandMesh, "No temporary procedural hand mesh should be visible");
                Assert.AreEqual(0, vm.RigRoot.GetComponentsInChildren<MeshRenderer>(true).Length,
                    "Viewmodel rig must contain zero procedural MeshRenderers when no custom prefab is assigned");

                HUDController hud = HUDController.Instance ?? Object.FindAnyObjectByType<HUDController>();
                Assert.IsNotNull(hud);
                Assert.IsTrue(hud.IsMinimalHudVisible, "Minimal clinical HUD must be visible during gameplay");
                Assert.IsFalse(string.IsNullOrEmpty(hud.MinimalHudHeaderText), "Minimal HUD header must show floor/status");
                Assert.IsFalse(string.IsNullOrEmpty(hud.MinimalHudObjectiveText), "Minimal HUD objective hint must be populated");

                ScotomaUserSettings.ShowMinimalHud = false;
                yield return null;
                Assert.IsFalse(hud.IsMinimalHudVisible, "Minimal HUD must hide when user setting is off");

                ScotomaUserSettings.ShowMinimalHud = true;
                yield return null;
                Assert.IsTrue(hud.IsMinimalHudVisible);
            }
            finally
            {
                ScotomaUserSettings.RestoreSnapshot(snap, false);
            }
        }

        [UnityTest]
        public IEnumerator Requirement3_Floor4MasterPassReturnTo1F_RetainsStage2Mutation()
        {
            yield return LoadSceneAndWait("Floor4_PatientWard", 5);

            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            Assert.IsNotNull(ftm);
            ftm.RecordKeycardCollected(KeycardRole.Floor4_MainEntrancePass);

            PlayerController p4 = Object.FindAnyObjectByType<PlayerController>();
            Assert.IsNotNull(p4);
            Assert.AreEqual(PlayerMutationStage.Stage2_ShortSprintFatigue, p4.MutationStage);

            // Simulate returning to 1F Lobby after acquiring Master Pass
            ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.Lobby1F);
            yield return LoadSceneAndWait("Entrance_Lobby", 5);

            PlayerController p1 = Object.FindAnyObjectByType<PlayerController>();
            Assert.IsNotNull(p1);
            Assert.AreEqual(PlayerMutationStage.Stage2_ShortSprintFatigue, p1.MutationStage,
                "Returning from 4F to 1F with Master Pass must preserve Stage2 mutation constraints");
            Assert.IsFalse(p1.CanJump, "Player must remain unable to jump after returning from 4F to 1F");

            ftm.ResetFullRun();
            yield return null;
            Assert.AreEqual(PlayerMutationStage.Stage0_Normal, p1.MutationStage,
                "ResetFullRun must restore Stage0_Normal for a new run");
        }

        [UnityTest]
        public IEnumerator Requirement5_Floor2Keycard_IsUnoccludedByComputer()
        {
            FloorTransitionManager.Instance?.ResetFullRun();
            yield return LoadSceneAndWait("Floor2_ResearchLab", 5);

            FloorScenarioController ctrl = FloorScenarioController.Instance;
            Assert.IsNotNull(ctrl);
            Keycard card = ctrl.FloorObjectiveKeycard;
            Assert.IsNotNull(card, "2F objective keycard must spawn");

            GameObject crt = GameObject.Find("Observation_CRT_3.4");
            Assert.IsNotNull(crt);

            Vector2 cardXZ = new Vector2(card.transform.position.x, card.transform.position.z);
            Vector2 crtXZ = new Vector2(crt.transform.position.x, crt.transform.position.z);
            Assert.GreaterOrEqual(Vector2.Distance(cardXZ, crtXZ), 0.45f,
                "Spawned 2F keycard must not overlap Observation_CRT_3.4");

            Vector3 viewerEye = new Vector3(card.transform.position.x, 1.55f, card.transform.position.z - 1.05f);
            bool blocked = Physics.Linecast(viewerEye, card.transform.position + Vector3.up * 0.04f, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore);
            if (blocked)
            {
                bool hitCard = hit.transform == card.transform || hit.transform.IsChildOf(card.transform);
                Assert.IsTrue(hitCard, $"Line of sight to 2F keycard was occluded by {hit.transform.name}");
            }
        }

        [UnityTest]
        public IEnumerator Requirement6_Floor3SecondBlackout_ControlTerminalUnlocksColdStorageSyringe()
        {
            FloorTransitionManager.Instance?.ResetFullRun();
            yield return LoadSceneAndWait("Entrance_Lobby", 2);

            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            Assert.IsNotNull(ftm);
            ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.PatientWard4F);
            ftm.RecordKeycardCollected(KeycardRole.Floor4_MainEntrancePass);
            ftm.RecordPowerState(FacilityPowerState.SecondBlackout_Emergency);
            ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.ExperimentLab3F);

            // 1. 2F SOS 송신 전 3F 조기 진입: 통제실 단말이 배치되되 잠김 상태로 안내해야 함
            yield return LoadSceneAndWait("Floor3_ExperimentLab", 5);
            GameObject earlyTerminalObj = GameObject.Find("Runtime_3F_ColdStorage_Terminal");
            Assert.IsNotNull(earlyTerminalObj, "Control terminal must spawn even before 2F SOS so player gets feedback");
            IInteractable earlyTerminal = earlyTerminalObj.GetComponent<IInteractable>();
            Assert.IsNotNull(earlyTerminal);
            Assert.IsFalse(earlyTerminal.CanInteract(), "Terminal must be locked before 2F SOS radio transmission");

            // 2. 2F SOS 송신 완료 후 3F 진입: 단말 활성화 및 NC-7 주사기 해제 정상 동작
            ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.ResearchLab2F);
            var radioMethod = typeof(FloorTransitionManager).GetMethod(
                "TryRecordHelicopterRescueRequest",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(radioMethod);
            Assert.IsTrue((bool)radioMethod.Invoke(ftm, null));
            ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.ExperimentLab3F);

            yield return LoadSceneAndWait("Floor3_ExperimentLab", 5);

            FloorScenarioController ctrl = FloorScenarioController.Instance;
            Assert.IsNotNull(ctrl);
            NecrosisSyringePickup syringe = ctrl.ActiveSyringePickup;
            Assert.IsNotNull(syringe, "NC-7 syringe must spawn in 3F during 2nd blackout after 2F SOS");
            Assert.IsTrue(syringe.IsLockedInColdStorage, "Syringe must start locked in cold storage until Control Room terminal is used");
            Assert.IsFalse(syringe.CanInteract());

            GameObject terminalObj = GameObject.Find("Runtime_3F_ColdStorage_Terminal");
            Assert.IsNotNull(terminalObj, "East Observation Control terminal must spawn in 2nd blackout");
            IInteractable terminal = terminalObj.GetComponent<IInteractable>();
            Assert.IsNotNull(terminal);
            Assert.IsTrue(terminal.CanInteract());

            terminal.OnInteractComplete();
            yield return null;

            Assert.IsFalse(syringe.IsLockedInColdStorage, "Cold storage syringe must unlock after using Control Room terminal");
            Assert.IsTrue(syringe.CanInteract());
            Assert.IsTrue(ftm.Progress.IsFloor3ColdStorageUnlocked);

            ftm.ResetFullRun();
        }

        [UnityTest]
        public IEnumerator Requirement7_Floor4Monster_PatrolsMultiZoneWard_AllWalkable()
        {
            FloorTransitionManager.Instance?.ResetFullRun();
            yield return LoadSceneAndWait("Floor4_PatientWard", 6);

            FloorScenarioController ctrl = FloorScenarioController.Instance;
            Assert.IsNotNull(ctrl);
            MonsterAI monster = ctrl.ActiveMonster;
            Assert.IsNotNull(monster);
            Assert.IsTrue(monster.IsDynamicRoamEnabled, "4F monster must enable dynamic ward-wide roaming");
            Assert.GreaterOrEqual(monster.PatrolWaypointCount, 10, "4F monster must patrol a multi-zone network (>= 10 waypoints)");

            bool hasWest = false;
            bool hasEast = false;
            bool hasNorth = false;
            var pathBuf = new System.Collections.Generic.List<Vector3>(32);

            for (int i = 0; i < monster.PatrolWaypoints.Length; i++)
            {
                Vector3 wp = monster.PatrolWaypoints[i].position;
                if (wp.x < -8.0f) hasWest = true;
                if (wp.x > 8.0f) hasEast = true;
                if (wp.z > 30.0f) hasNorth = true;

                Assert.GreaterOrEqual(wp.z, 5.5f, $"Waypoint {i} ({wp}) must stay outside spawn safe zone Z < 5.5");
                Assert.IsTrue(monster.NavGrid.IsWorldPositionWalkable(wp), $"Snapped waypoint {i} ({wp}) must be walkable");
                Assert.IsTrue(monster.NavGrid.ComputePath(monster.transform.position, wp, pathBuf) && pathBuf.Count > 0,
                    $"Monster must be able to compute a valid A* path to waypoint {i} ({wp})");
            }

            Assert.IsTrue(hasWest, "4F monster patrol must reach West ward wing");
            Assert.IsTrue(hasEast, "4F monster patrol must reach East ward wing");
            Assert.IsTrue(hasNorth, "4F monster patrol must reach North corridor");
        }

        [UnityTest]
        public IEnumerator Floor2SecondBlackout_MonsterRoamsInsteadOfAutoChasing_AndCannotEnterElevator()
        {
            ScotomaSettingsSnapshot snap = ScotomaUserSettings.CaptureSnapshot();
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "Floor2BlackoutRoamTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            try
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                yield return LoadSceneAndWait("Entrance_Lobby", 2);

                FloorTransitionManager ftm = FloorTransitionManager.Instance;
                Assert.IsNotNull(ftm);
                ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.ResearchLab2F);
                ftm.RecordKeycardCollected(KeycardRole.Floor2_ToElevator3F);
                ftm.RecordFloor2IsolationSubjectReleased();
                var breachMethod = typeof(FloorTransitionManager).GetMethod(
                    "RecordFloor2PreparationRoomBreached",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(breachMethod);
                breachMethod.Invoke(ftm, null);
                ftm.RecordPowerState(FacilityPowerState.SecondBlackout_Emergency);

                yield return LoadSceneAndWait("Floor2_ResearchLab", 30);

                FloorScenarioController ctrl = FloorScenarioController.Instance;
                Assert.IsNotNull(ctrl);
                MonsterAI monster = ctrl.ActiveMonster;
                Assert.IsNotNull(monster, "2F monster must bind during 2nd blackout after prep breach");
                Assert.IsTrue(monster.isActiveAndEnabled);
                Assert.AreEqual(MonsterState.Patrolling, monster.CurrentState,
                    "2F monster must roam (Patrolling) instead of auto-chasing on 2nd blackout arrival");
                Assert.IsTrue(monster.IsDynamicRoamEnabled, "2F monster must enable dynamic roaming");
                Assert.GreaterOrEqual(monster.PatrolWaypointCount, 6, "2F monster must have interior patrol waypoints");

                NextAreaElevator elevator = Object.FindAnyObjectByType<NextAreaElevator>();
                Assert.IsNotNull(elevator);
                Assert.IsNotNull(elevator.CabinCenter);
                Assert.IsFalse(monster.NavGrid.IsWorldPositionWalkable(elevator.CabinCenter.position),
                    "Elevator cabin interior must be excluded from 2F monster NavGrid");

                // Verify pursuit speed limits stay below player sprint (4.65 m/s) across all difficulties
                ScotomaUserSettings.Difficulty = ScotomaDifficultyLevel.Explorer;
                Assert.Less(Floor2IsolationEncounter.ResolvePursuitSpeedLimit(), 4.65f);
                ScotomaUserSettings.Difficulty = ScotomaDifficultyLevel.Standard;
                Assert.Less(Floor2IsolationEncounter.ResolvePursuitSpeedLimit(), 4.65f);
                ScotomaUserSettings.Difficulty = ScotomaDifficultyLevel.Nightmare;
                Assert.Less(Floor2IsolationEncounter.ResolvePursuitSpeedLimit(), 4.65f);
            }
            finally
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                ScotomaUserSettings.RestoreSnapshot(snap, false);
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }

        [UnityTest]
        public IEnumerator SmoothPlay_B1StairCollapseReload_SpawnsInsideBasement_And_LobbyRestartPreservesRun()
        {
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "SmoothPlayB1Test_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            try
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                yield return LoadSceneAndWait("Entrance_Lobby", 3);

                FloorTransitionManager ftm = FloorTransitionManager.Instance;
                Assert.IsNotNull(ftm);
                ftm.RecordBasementDoorUnlocked();
                ftm.RecordBasementStairCollapsed();

                // 계단 붕괴 직후 1F 씬 재로드 시 로비 갇힘(Softlock) 없이 B1 전기실 내부에 스폰되어야 함
                yield return LoadSceneAndWait("Entrance_Lobby", 5);
                PlayerController player = Object.FindAnyObjectByType<PlayerController>();
                Assert.IsNotNull(player);
                Assert.Less(player.transform.position.y, -2.0f, "Player must spawn in B1 after stair collapse reload");
                Assert.Less(player.transform.position.x, -14.5f, "Player must spawn past collapsed stair blocker");

                // 2차 정전 복귀 상태에서 1F Pause 체크포인트 재시작이 전체 런을 초기화하지 않아야 함
                ftm.RecordPowerState(FacilityPowerState.PowerRestored);
                ftm.RecordKeycardCollected(KeycardRole.Floor4_MainEntrancePass);
                ftm.RecordPowerState(FacilityPowerState.SecondBlackout_Emergency);
                ftm.CaptureFloorEntrySnapshot();
                LobbyPowerAndPuzzleController.Instance.RestartCurrentFloorFromSnapshot();
                yield return null;
                Assert.IsTrue(ftm.Progress.HasMainEntrancePass, "Lobby snapshot restart must preserve prior floor progress");
                Assert.AreEqual(FacilityPowerState.SecondBlackout_Emergency, ftm.Progress.PowerState);
                Assert.AreEqual(0, ftm.DeathCountThisRun, "Manual floor restart must not increment death count");
            }
            finally
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }

        [UnityTest]
        public IEnumerator SmoothPlay_Floor4RestartAfterDefeat_RevivesMonster_And_ElevatorEarlyDepartWorks()
        {
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "SmoothPlayF4Test_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            try
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                yield return LoadSceneAndWait("Entrance_Lobby", 2);

                FloorTransitionManager ftm = FloorTransitionManager.Instance;
                Assert.IsNotNull(ftm);
                ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.PatientWard4F);
                ftm.RecordPowerState(FacilityPowerState.SecondBlackout_Emergency);
                ftm.RecordNecrosisSyringeCollected();

                yield return LoadSceneAndWait("Floor4_PatientWard", 6);
                FloorScenarioController ctrl = FloorScenarioController.Instance;
                Assert.IsNotNull(ctrl);
                MonsterAI monster = ctrl.ActiveMonster;
                Assert.IsNotNull(monster);

                // 4F 괴물 처치 후 현재 층 체크포인트 재시작 시 괴물이 정상 부활해야 함
                ftm.RecordMonsterDefeated();
                var stateField = typeof(MonsterAI).GetField("currentState",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                stateField?.SetValue(monster, MonsterState.Defeated);
                Assert.IsTrue(monster.IsDefeated);

                ctrl.RestartCurrentFloorCheckpoint();
                yield return null;
                Assert.IsFalse(monster.IsDefeated, "Restarting 4F checkpoint after defeat must revive monster when rolled back");
                Assert.IsFalse(ftm.Progress.IsMonsterDefeated);

                // 엘리베이터 문이 60% 열린 상태에서 TryRequestDeparture(true) 허용 검증
                NextAreaElevator elev = Object.FindAnyObjectByType<NextAreaElevator>();
                Assert.IsNotNull(elev);
                PlayerController player = Object.FindAnyObjectByType<PlayerController>();
                Assert.IsNotNull(player);
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = elev.CabinCenter.position;
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();

                var openingField = typeof(NextAreaElevator).GetField("opening",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var targetOpenField = typeof(NextAreaElevator).GetField("targetOpen",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                openingField?.SetValue(elev, 0.65f);
                targetOpenField?.SetValue(elev, true);
                Assert.IsFalse(elev.IsOpen);
                Assert.IsTrue(elev.IsOpeningOrOpen);
                ftm.RecordPowerState(FacilityPowerState.PowerRestored);
                ftm.RecordKeycardCollected(KeycardRole.Floor4_MainEntrancePass);
                bool departed = false;
                elev.OnElevatorDeparted += () => departed = true;
                Assert.IsTrue(elev.TryRequestDeparture(true), "Early departure at >=55% door opening must succeed");
                Assert.IsTrue(departed);
            }
            finally
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }

        [UnityTest]
        public IEnumerator CreditsAndEndingCredits_UseSerifTmpTypography_AndCleanLayout()
        {
            yield return LoadSceneAndWait("Main", 4);

            Font serifBold = ScotomaUiTheme.GetDocumentFont(true);
            Font serifRegular = ScotomaUiTheme.GetDocumentFont(false);
            Assert.IsNotNull(serifBold, "Serif Bold font must resolve from Gowun Batang");
            Assert.IsNotNull(serifRegular, "Serif Regular font must resolve from Gowun Batang");

            PauseAndOptionsUI overlay = PauseAndOptionsUI.EnsureInstance();
            Assert.IsNotNull(overlay);

            overlay.OpenStandaloneCredits(null);
            yield return null;
            Assert.IsTrue(overlay.IsCreditsOpen);
            GameObject credTitleObj = GameObject.Find("CredTitle");
            Assert.IsNotNull(credTitleObj);
            var credTitle = credTitleObj.GetComponent<UnityEngine.UI.Text>();
            Assert.IsNotNull(credTitle);
            Assert.AreEqual(serifBold, credTitle.font, "Main credits header must use Gowun Batang serif font");
            Assert.IsNotNull(GameObject.Find("CreditsHeroTeam"));
            Assert.IsNotNull(GameObject.Find("CreditsFooterNotice"));
            overlay.ForceCloseImmediate(false);
            yield return null;

            var showEndingMethod = typeof(PauseAndOptionsUI).GetMethod(
                "ShowEndingCredits",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(showEndingMethod);
            showEndingMethod.Invoke(overlay, null);
            yield return null;

            GameObject endTitleObj = GameObject.Find("CreditTitle");
            Assert.IsNotNull(endTitleObj);
            var endTitle = endTitleObj.GetComponent<UnityEngine.UI.Text>();
            Assert.IsNotNull(endTitle);
            Assert.AreEqual(serifBold, endTitle.font, "Ending credits title must use Gowun Batang serif font");
            Assert.AreEqual(TextAnchor.MiddleCenter, endTitle.alignment);
            Assert.IsNotNull(GameObject.Find("CreditThanks"));
            Assert.IsNotNull(GameObject.Find("CreditClosingStamp"));
            GameObject endDetailsBtn = GameObject.Find("EndingCreditsDetails");
            GameObject endRoll = GameObject.Find("EndingCreditsRoll");
            Assert.IsNotNull(endDetailsBtn);
            Assert.IsNotNull(endRoll);
            Assert.IsFalse(endDetailsBtn.transform.IsChildOf(endRoll.transform),
                "Details button must be pinned in bottom bar, not embedded inside the scrolling roll");

            overlay.ForceCloseImmediate(false);
            Time.timeScale = 1f;
        }
    }
}
