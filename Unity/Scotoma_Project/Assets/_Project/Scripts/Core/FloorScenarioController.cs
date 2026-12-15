using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Scotoma.Audio;
using Scotoma.Gaze;
using Scotoma.Interaction;
using Scotoma.Monster;
using Scotoma.Player;
using Scotoma.UI;

namespace Scotoma.Core
{
    /// <summary>
    /// 2층 연구원 업무실(Floor2_ResearchLab), 3층 약물 임상 실험실(Floor3_ExperimentLab),
    /// 4층 피실험자 병동(Floor4_PatientWard)의 게임플레이(층별 변이 발동, 2F 단서·3F 키카드,
    /// 3F/4F 괴물 스폰·순찰·첫 조우·정면 맹점 주사 처치, 엘리베이터/비상계단 층간 씬 전환,
    /// 체크포인트 리스폰)를 원본 씬(.unity) 수정 없이 런타임에 자동 바인딩하는 시나리오 컨트롤러입니다.
    /// </summary>
    public sealed class FloorScenarioController : MonoBehaviour
    {
        private static FloorScenarioController instance;
        public static FloorScenarioController Instance => instance;

        private enum FloorLookTarget
        {
            None = 0,
            ElevatorDoor,
            EmergencyStairDoor
        }

        [Header("Active Floor (Read-Only)")]
        [SerializeField] private FacilityFloor activeFloor = FacilityFloor.ExperimentLab3F;

        private PlayerController player;
        private Camera playerCamera;
        private GazeDetector gazeDetector;
        private MonsterAI runtimeMonster;
        private Keycard floorObjectiveKeycard;
        private Keycard runtimeRooftopKey;
        private NecrosisSyringePickup runtimeSyringePickup;
        private Floor3ColdStorageTerminal coldStorageTerminal;
        private Light coldStorageTerminalLed;
        private NextAreaElevator floorNextAreaElevator;
        private Transform emergencyStairEntry;
        private Quaternion emergencyStairOpenRotation;
        private bool hasElevatorPortal = true;
        private bool hasStairPortal = true;

        private Vector3 arrivalSpawnPosition;
        private Quaternion arrivalSpawnRotation = Quaternion.identity;
        private Renderer floor2PursuitCheckpointTile;
        private CharacterController floor2CheckpointPlayer;
        private Vector3 elevatorPortalPosition;
        private Vector3 stairPortalPosition;
        private Vector3 monsterSpawnPosition;
        private Quaternion monsterSpawnRotation = Quaternion.identity;

        private Light elevatorLedLight;
        private Light stairLedLight;
        private float elevatorLedPulseTimer = 0.0f;
        private float stairLedPulseTimer = 0.0f;
        private bool elevatorLedSuccess = false;
        private bool stairLedSuccess = false;

        private bool waitingForFirstEncounter = false;
        private float firstEncounterDelayTimer = 0.0f;
        private Vector3 firstEncounterJunction;
        private Vector3 firstEncounterWestExit;
        private const int FirstEncounterResumeWaypoint = 3;
        private bool isRespawning = false;
        private Coroutine delayedMonologueCoroutine;
        private Coroutine deathSequenceCoroutine;
        private MonsterCaptureFraming captureFraming;
        private float captureFramingStartedAt;
        private bool captureControllerWasEnabled;
        private PlayerFlashlightController captureFlashlight;
        private bool captureFlashlightWasOn;
        private Light captureFaceLight;

        private bool hasAppliedPendingDeathRollback;

        public bool IsCaptureFramingActive => captureFraming != null;
        public bool IsDeathOrRespawnActive => isRespawning || captureFraming != null;

        private readonly List<Material> runtimeMaterials = new List<Material>(8);
        private readonly List<GameObject> runtimeObjects = new List<GameObject>(16);
        private readonly List<UnityEngine.Object> runtimePropDisposables = new List<UnityEngine.Object>(24);
        private readonly List<Light> upperFacilityLights = new List<Light>(32);
        private readonly List<float> upperOriginalLightIntensities = new List<float>(32);
        private readonly List<bool> upperOriginalLightEnabled = new List<bool>(32);
        private bool hasSavedUpperRenderSettings = false;
        private Color upperOrigSky;
        private Color upperOrigEquator;
        private Color upperOrigGround;
        private Color upperOrigAmbientLight;
        private float upperOrigAmbientIntensity = 1.0f;
        private float upperOrigReflectionIntensity = 1.0f;
        private Color upperOrigFogColor;
        private float upperOrigFogDensity = 0.012f;

        public FacilityFloor ActiveFloor => activeFloor;
        public MonsterAI ActiveMonster => runtimeMonster;
        public Keycard FloorObjectiveKeycard => floorObjectiveKeycard;
        public NecrosisSyringePickup ActiveSyringePickup => runtimeSyringePickup;

        /// <summary>
        /// 4층 정문 마스터 패스의 런당 랜덤 후보 위치(3곳)에 대응하는 단서 쪽지 위치 설명을 반환합니다.
        /// </summary>
        public static string GetFloor4PassLocationHint(int slotIndex)
        {
            switch (slotIndex)
            {
                case 1: return "북동쪽 간호 스테이션 당직 데스크 위";
                case 2: return "북서쪽 C·2인실 병상 옆 탁자 위";
                default: return "북서쪽 간호기록실 책상 위";
            }
        }

        private sealed class Floor3ColdStorageTerminal : MonoBehaviour, IInteractable, ILockedInteractableFeedback
        {
            private Action onUnlocked;
            private bool isUnlocked;
            private bool isEmergencyChannelReady = true;

            public float HoldDuration => 0.0f;
            public bool IsUnlocked => isUnlocked;

            public void Configure(bool initiallyUnlocked, Action unlockCallback, bool emergencyChannelReady = true)
            {
                isUnlocked = initiallyUnlocked;
                onUnlocked = unlockCallback;
                isEmergencyChannelReady = emergencyChannelReady;
            }

            public bool CanInteract() => !isUnlocked && isEmergencyChannelReady;

            public string GetInteractPrompt()
            {
                if (isUnlocked) return string.Empty;
                return isEmergencyChannelReady
                    ? "[E] 약물 준비실 저온 보관함 비상 해제"
                    : "저온 보관함 제어 단말 (외부 비상 채널 미개방)";
            }

            public void OnInteractComplete()
            {
                if (isUnlocked || !isEmergencyChannelReady) return;
                isUnlocked = true;
                onUnlocked?.Invoke();
            }

            public void OnLockedInteractAttempt()
            {
                if (isUnlocked || isEmergencyChannelReady) return;
                ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, transform.position, 0.72f, 12.0f, 0.96f, 1.04f);
                HUDController.Instance?.ShowMonologue(
                    ScotomaLocalization.Get("rescue.channel_closed", "회선이 끊겨 있어... 아직 외부 비상 신호가 열리지 않았어."),
                    3.8f);
            }

            public void ResetInteractable()
            {
                isUnlocked = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapOnInitialLoad()
        {
            EnsureForActiveScene();
        }

        /// <summary>
        /// 현재 활성 씬이 2층(Floor2_ResearchLab), 3층(Floor3_ExperimentLab), 4층(Floor4_PatientWard)인 경우
        /// 런타임 시나리오 컨트롤러를 자동으로 생성·바인딩합니다.
        /// </summary>
        public static void EnsureForActiveScene()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            FacilityFloor detectedFloor;
            if (activeScene.name == "Floor2_ResearchLab")
            {
                detectedFloor = FacilityFloor.ResearchLab2F;
            }
            else if (activeScene.name == "Floor3_ExperimentLab")
            {
                detectedFloor = FacilityFloor.ExperimentLab3F;
            }
            else if (activeScene.name == "Floor4_PatientWard")
            {
                detectedFloor = FacilityFloor.PatientWard4F;
            }
            else
            {
                return;
            }

            if (instance != null && instance.gameObject.scene == activeScene)
            {
                return;
            }

            GameObject host = new GameObject("Runtime_FloorScenarioController");
            FloorScenarioController ctrl = host.AddComponent<FloorScenarioController>();
            ctrl.InitializeForFloor(detectedFloor);
        }

        private void Awake()
        {
            if (instance != null && instance != this && instance.gameObject.scene == gameObject.scene)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        private void OnDestroy()
        {
            EndCaptureFraming();
            if (delayedMonologueCoroutine != null)
            {
                StopCoroutine(delayedMonologueCoroutine);
                delayedMonologueCoroutine = null;
            }
            if (deathSequenceCoroutine != null)
            {
                StopCoroutine(deathSequenceCoroutine);
                deathSequenceCoroutine = null;
            }

            if (instance == this)
            {
                instance = null;
            }

            if (runtimeMonster != null)
            {
                runtimeMonster.OnPlayerCaught -= HandlePlayerCaught;
                runtimeMonster.OnPlayerInjured -= HandlePlayerInjured;
                runtimeMonster.OnMonsterDefeated -= HandleMonsterDefeated;
            }

            if (floorObjectiveKeycard != null)
            {
                floorObjectiveKeycard.OnKeycardCollected -= HandleObjectiveKeycardCollected;
            }

            if (runtimeRooftopKey != null)
            {
                runtimeRooftopKey.OnKeycardCollected -= HandleRooftopKeyCollected;
            }

            if (runtimeSyringePickup != null)
            {
                runtimeSyringePickup.OnSyringeCollected -= HandleSyringeCollected;
            }

            if (floorNextAreaElevator != null)
            {
                floorNextAreaElevator.OnElevatorDeparted -= HandleNextAreaElevatorDeparted;
            }

            for (int i = 0; i < runtimeMaterials.Count; i++)
            {
                if (runtimeMaterials[i] != null)
                {
                    Destroy(runtimeMaterials[i]);
                }
            }
            runtimeMaterials.Clear();

            for (int i = 0; i < runtimeObjects.Count; i++)
            {
                if (runtimeObjects[i] != null)
                {
                    Destroy(runtimeObjects[i]);
                }
            }
            runtimeObjects.Clear();

            for (int i = 0; i < runtimePropDisposables.Count; i++)
            {
                if (runtimePropDisposables[i] != null)
                {
                    Destroy(runtimePropDisposables[i]);
                }
            }
            runtimePropDisposables.Clear();
            RestoreUpperFloorLighting();
        }

        private void InitializeForFloor(FacilityFloor floor)
        {
            activeFloor = floor;

            EnsureCoreManagersAndPlayer();
            if (player == null) return;

            SyncStandaloneProgressIfNeeded(floor);

            if (floor == FacilityFloor.ResearchLab2F)
            {
                SetupFloor2ResearchLab();
            }
            else if (floor == FacilityFloor.ExperimentLab3F)
            {
                SetupFloor3ExperimentLab();
            }
            else if (floor == FacilityFloor.PatientWard4F)
            {
                SetupFloor4PatientWard();
            }

            RefreshPortalLedStates();
            ApplyUpperFloorPowerLighting();
        }

        private void ApplyUpperFloorPowerLighting()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            FacilityPowerState powerState = ftm != null ? ftm.Progress.PowerState : FacilityPowerState.PowerRestored;
            bool isSecondBlackout = powerState == FacilityPowerState.SecondBlackout_Emergency;

            if (!hasSavedUpperRenderSettings)
            {
                upperOrigSky = RenderSettings.ambientSkyColor;
                upperOrigEquator = RenderSettings.ambientEquatorColor;
                upperOrigGround = RenderSettings.ambientGroundColor;
                upperOrigAmbientLight = RenderSettings.ambientLight;
                upperOrigAmbientIntensity = RenderSettings.ambientIntensity;
                upperOrigReflectionIntensity = RenderSettings.reflectionIntensity;
                upperOrigFogColor = RenderSettings.fogColor;
                upperOrigFogDensity = RenderSettings.fogDensity;
                hasSavedUpperRenderSettings = true;
            }

            if (upperFacilityLights.Count == 0)
            {
                Light[] sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                for (int i = 0; i < sceneLights.Length; i++)
                {
                    Light l = sceneLights[i];
                    if (l == null) continue;
                    string n = l.name;
                    if (n.StartsWith("Runtime_", StringComparison.Ordinal) ||
                        n.StartsWith("Flashlight_", StringComparison.Ordinal) ||
                        n == "Unread_Clue_Glint" ||
                        n == "Prop_SubtleGlint" ||
                        n == "Monster_Eye_Glow")
                    {
                        continue;
                    }
                    upperFacilityLights.Add(l);
                    upperOriginalLightIntensities.Add(l.intensity);
                    upperOriginalLightEnabled.Add(l.enabled);
                }
            }

            if (isSecondBlackout)
            {
                for (int i = 0; i < upperFacilityLights.Count; i++)
                {
                    Light l = upperFacilityLights[i];
                    if (l == null) continue;
                    bool keepDimEmergency = l.name.Contains("Emergency") || l.name.Contains("Stair");
                    l.enabled = keepDimEmergency;
                    l.intensity = keepDimEmergency ? (upperOriginalLightIntensities[i] * 0.16f) : 0.0f;
                }

                RenderSettings.ambientSkyColor = new Color(0.025f, 0.020f, 0.024f, 1.0f);
                RenderSettings.ambientEquatorColor = new Color(0.016f, 0.014f, 0.018f, 1.0f);
                RenderSettings.ambientGroundColor = new Color(0.008f, 0.007f, 0.009f, 1.0f);
                RenderSettings.ambientLight = new Color(0.022f, 0.018f, 0.022f, 1.0f);
                RenderSettings.ambientIntensity = 0.22f;
                RenderSettings.reflectionIntensity = 0.20f;
                RenderSettings.fogColor = new Color(0.008f, 0.006f, 0.009f, 1.0f);
                RenderSettings.fogDensity = 0.024f;
                PlayerFlashlightController.ActiveInstance?.SyncForPowerState(powerState, true);
            }
            else
            {
                PlayerFlashlightController.ActiveInstance?.SyncForPowerState(powerState, false);
            }

            if (floorNextAreaElevator != null) floorNextAreaElevator.SyncCabinLightVisual();
        }

        private void RestoreUpperFloorLighting()
        {
            for (int i = 0; i < upperFacilityLights.Count; i++)
            {
                Light l = upperFacilityLights[i];
                if (l == null) continue;
                l.enabled = upperOriginalLightEnabled[i];
                l.intensity = upperOriginalLightIntensities[i];
            }
            if (floorNextAreaElevator != null) floorNextAreaElevator.SyncCabinLightVisual();
            upperFacilityLights.Clear();
            upperOriginalLightIntensities.Clear();
            upperOriginalLightEnabled.Clear();

            if (hasSavedUpperRenderSettings)
            {
                RenderSettings.ambientSkyColor = upperOrigSky;
                RenderSettings.ambientEquatorColor = upperOrigEquator;
                RenderSettings.ambientGroundColor = upperOrigGround;
                RenderSettings.ambientLight = upperOrigAmbientLight;
                RenderSettings.ambientIntensity = upperOrigAmbientIntensity;
                RenderSettings.reflectionIntensity = upperOrigReflectionIntensity;
                RenderSettings.fogColor = upperOrigFogColor;
                RenderSettings.fogDensity = upperOrigFogDensity;
            }
        }

        private void EnsureCoreManagersAndPlayer()
        {
            player = FindAnyObjectByType<PlayerController>();
            if (player == null) return;

            playerCamera = player.GetComponentInChildren<Camera>();
            if (playerCamera == null)
            {
                playerCamera = Camera.main;
            }

            // (G1-07) 2F/3F/4F에서는 개발·맵탐색용 MapWalkthroughControls를 자동 주입하지 않고
            // PlayerController 및 PauseAndOptionsUI가 정식 커서 캡처·포커스 일시정지를 통합 제어합니다.
            PlayerInteractor interactor = player.GetComponent<PlayerInteractor>();
            if (interactor == null)
            {
                interactor = player.gameObject.AddComponent<PlayerInteractor>();
            }

            gazeDetector = player.GetComponentInChildren<GazeDetector>();
            if (gazeDetector == null)
            {
                gazeDetector = player.gameObject.AddComponent<GazeDetector>();
            }
            gazeDetector.PlayerCamera = playerCamera;
            player.GazeDetector = gazeDetector;

            HUDController.EnsureRuntimeReticleForActiveScene();
        }

        private void SyncStandaloneProgressIfNeeded(FacilityFloor floor)
        {
#if !UNITY_INCLUDE_TESTS
            if (!Debug.isDebugBuild) return;
#endif
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null) return;

            // 에디터·개발 빌드에서 3F/4F 씬을 단독 실행(Direct Play)한 경우에만 테스트용 기본 전력·층 상태 정합 (G5-03 릴리즈 격리)
            if (ftm.CurrentFloor != floor)
            {
                ftm.SyncCurrentFloorFromDirectSceneLaunch(floor);
            }
        }

        #region 2F Research Lab Setup (Plug-and-Play Auto Binding)

        private void SetupFloor2ResearchLab()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            RunProgressState progress = ftm != null ? ftm.Progress : RunProgressState.CreateInitial();

            Transform rescueRadio = FindFirstMarkerTransform("Security_Communications_Radio");
            Floor2RescueRadio.Bind(rescueRadio);

            bool viaStair = ftm != null && ftm.LastArrivalViaStairwell;
            Transform spawnMarker = viaStair
                ? FindFirstMarkerTransform("Stair_Arrival_From_1F", "Stair_Arrival_From_2F", "Emergency_Stair_Connection_NotImplemented", "Stair_Arrival_From_Roof")
                : FindFirstMarkerTransform("Elevator_Arrival_From_1F", "Player_Arrival_Position");

            if (spawnMarker != null)
            {
                arrivalSpawnPosition = spawnMarker.position + Vector3.up * 0.05f;
                arrivalSpawnRotation = Quaternion.Euler(0.0f, spawnMarker.eulerAngles.y, 0.0f);
                TeleportPlayerTo(arrivalSpawnPosition, arrivalSpawnRotation);
            }
            else
            {
                // 2층 씬에 별도 스폰 마커가 아직 없으면 씬에 배치된 플레이어 초기 위치/방향을 그대로 존중
                arrivalSpawnPosition = player.transform.position;
                arrivalSpawnRotation = player.transform.rotation;
            }

            GameObject checkpointDeck = FloorSceneMarkerRegistry.ResolveObject("Deck_12_8") ?? GameObject.Find("Deck_12_8");
            floor2PursuitCheckpointTile = checkpointDeck?.GetComponentInChildren<Renderer>();
            floor2CheckpointPlayer = player.GetComponent<CharacterController>();
            if (IsFloor2PursuitCheckpointActive(progress))
                TeleportToFloorCheckpoint();

            // 2층은 정상 신체 상태 (0단계: 걷기·달리기·점프·웅크리기 모두 가능)
            player.SetMutationStageByFloor(2, false);

            // 1. 승강기 연동: 씬에 1F 방식의 NextAreaElevator가 있으면 자동 바인딩하고,
            //    없으면 3F/4F 표준 마커(Elevator_2F_Code / Elevator_2F_Door / Closed_Lift_Door)를 바인딩
            floorNextAreaElevator = FindAnyObjectByType<NextAreaElevator>();
            if (floorNextAreaElevator != null)
            {
                floorNextAreaElevator.NextAreaId = "Floor3_ExperimentLab";
                floorNextAreaElevator.BindAccessControl(CanUseCurrentFloorElevator, TriggerElevatorFeedback);
                floorNextAreaElevator.OnElevatorDeparted -= HandleNextAreaElevatorDeparted;
                floorNextAreaElevator.OnElevatorDeparted += HandleNextAreaElevatorDeparted;

                if (floorNextAreaElevator.CallButton != null)
                {
                    elevatorPortalPosition = floorNextAreaElevator.CallButton.position;
                    elevatorLedLight = CreateDiegeticLed("Runtime_2F_Elevator_LED", elevatorPortalPosition + new Vector3(0.0f, 0.14f, 0.06f), Color.red);
                }
                hasElevatorPortal = false; // NextAreaElevator가 직접 문/출발 상호작용 처리
            }
            else
            {
                Transform elevMarker = FindFirstMarkerTransform("Elevator_2F_Code", "Elevator_2F_Door", "Closed_Lift_Door", "Elevator_Door");
                if (elevMarker != null)
                {
                    elevatorPortalPosition = new Vector3(elevMarker.position.x, Mathf.Clamp(elevMarker.position.y, 1.1f, 1.5f), elevMarker.position.z);
                    elevatorLedLight = CreateDiegeticLed("Runtime_2F_Elevator_LED", elevatorPortalPosition + new Vector3(0.0f, 0.22f, 0.08f), Color.red);
                    hasElevatorPortal = true;
                }
                else
                {
                    // 마커 미배치 시에도 스폰 지점 바로 뒤쪽을 임시 승강기 복귀 포탈로 구성하여 진행 막힘 방지
                    elevatorPortalPosition = arrivalSpawnPosition - arrivalSpawnRotation * Vector3.forward * 1.35f + Vector3.up * 1.25f;
                    elevatorLedLight = CreateDiegeticLed("Runtime_2F_Elevator_LED", elevatorPortalPosition + Vector3.up * 0.22f, Color.red);
                    hasElevatorPortal = true;
                }
            }

            // 2. 비상계단 입구 방화문 힌지 연결 (전 층 5단 비상계단 내부 방화문은 EmergencyStairFloorDoor가 직접 처리)
            emergencyStairEntry = FindFirstMarkerTransform("Emergency_Fire_Door_Hinge");
            if (emergencyStairEntry != null)
            {
                Quaternion currentRot = emergencyStairEntry.localRotation;
                emergencyStairOpenRotation = Quaternion.Angle(currentRot, Quaternion.identity) > 10.0f
                    ? currentRot
                    : Quaternion.Euler(0.0f, -94.0f, 0.0f);
            }
            hasStairPortal = false;

            // 3. 3층행 보안 키카드 자동 바인딩 (씬에 수동 배치된 Keycard가 있으면 그대로 활용, 없으면 마커 위치에 런타임 스폰)
            if (!progress.HasFloor2To3FKeycard)
            {
                Keycard existing2FKey = FindExistingKeycardByRole(KeycardRole.Floor2_ToElevator3F);
                if (existing2FKey != null)
                {
                    floorObjectiveKeycard = existing2FKey;
                    floorObjectiveKeycard.OnKeycardCollected += HandleObjectiveKeycardCollected;
                }
                else
                {
                    Transform keyMarker = FindFirstMarkerTransform(
                        "Floor3_Keycard_Position",
                        "Floor3_Keycard_Position_NotImplemented",
                        "Keycard_2F_Spawn",
                        "Keycard_3F_Spawn");

                    Vector3 keyPos = keyMarker != null
                        ? keyMarker.position
                        : (arrivalSpawnPosition + arrivalSpawnRotation * Vector3.forward * 4.0f + Vector3.up * 0.95f);

                    // CRT 모니터(Observation_CRT_3.4)와 겹쳐 시야가 가려지는 현상을 런타임에도 이중 방지
                    keyPos = EnsureFloor2KeycardClearOfMonitor(keyPos);

                    floorObjectiveKeycard = SpawnRuntimeKeycard(
                        "Runtime_Keycard_2F_To_3F",
                        keyPos,
                        2,
                        KeycardRole.Floor2_ToElevator3F,
                        new Color(0.25f, 0.95f, 0.62f),
                        new Color(0.10f, 0.58f, 0.35f));
                    floorObjectiveKeycard.OnKeycardCollected += HandleObjectiveKeycardCollected;
                }
            }

            // 4. 2층 진입 독백 (지시 배제, 현장 감각 중심)
            string entryLine = (viaStair || progress.PowerState == FacilityPowerState.SecondBlackout_Emergency)
                ? "여기도 완전히 암흑이야... 어디선가 끌리는 소리가 나."
                : "형광등 아래가 너무 고요해... 사람은 하나도 안 보여.";
            if (progress.PowerState == FacilityPowerState.SecondBlackout_Emergency && !progress.HasHelicopterRescueRequest)
            {
                entryLine = ScotomaLocalization.Get("rescue.locate_radio", "2층까지 완전히 암흑이야... 어디선가 끌리는 소리가 나.");
            }
            QueueDelayedMonologue(entryLine, 0.45f, 4.2f);
        }

        private void UpdateFloor2PursuitCheckpoint()
        {
            if (floor2PursuitCheckpointTile == null || floor2CheckpointPlayer == null ||
                !floor2CheckpointPlayer.isGrounded || player.IsForcedLookActive) return;

            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null || ftm.IsTransitioning) return;

            RunProgressState progress = ftm.Progress;
            if (progress.CurrentFloor != FacilityFloor.ResearchLab2F ||
                progress.PowerState != FacilityPowerState.PowerRestored ||
                !progress.HasFloor2To3FKeycard || !progress.HasReleasedFloor2IsolationSubject ||
                progress.HasReachedFloor2PursuitCheckpoint) return;

            Bounds tile = floor2PursuitCheckpointTile.bounds;
            tile.Expand(new Vector3(0f, 0.60f, 0f));
            if (tile.Contains(player.transform.position)) ftm.RecordFloor2PursuitCheckpoint();
        }

        private bool IsFloor2PursuitCheckpointActive(RunProgressState progress) =>
            activeFloor == FacilityFloor.ResearchLab2F && floor2PursuitCheckpointTile != null &&
            progress.PowerState == FacilityPowerState.PowerRestored && progress.HasFloor2To3FKeycard &&
            progress.HasReachedFloor2PursuitCheckpoint;

        private void TeleportToFloorCheckpoint()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm != null && IsFloor2PursuitCheckpointActive(ftm.Progress))
            {
                Vector3 spawn = floor2PursuitCheckpointTile.bounds.center + Vector3.up * 0.05f;
                TeleportPlayerTo(spawn, Quaternion.LookRotation(Vector3.left));
                return;
            }

            TeleportPlayerTo(arrivalSpawnPosition, arrivalSpawnRotation);
        }

        private void HandleNextAreaElevatorDeparted()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null || ftm.IsTransitioning) return;
            if (activeFloor == FacilityFloor.ResearchLab2F)
            {
                if (isRespawning || !ftm.Progress.HasFloor2To3FKeycard) return;
                var escape = floorNextAreaElevator.GetComponent<Floor2ElevatorEscape>();
                var encounter = FindAnyObjectByType<Floor2IsolationEncounter>();
                Transform creature = runtimeMonster != null ? runtimeMonster.transform : encounter?.EscapeCreature;
                if (escape != null && escape.TryPlay(player, creature, encounter,
                    () => ftm.TryTravelByElevator(FacilityFloor.ExperimentLab3F)))
                    return;

                ftm.TryTravelByElevator(FacilityFloor.ExperimentLab3F);
            }
            else
                HandleElevatorPortalInteract(ftm);
        }

        private void BindUpperFloorCore()
        {
            floorNextAreaElevator = FindAnyObjectByType<NextAreaElevator>();
            if (floorNextAreaElevator != null)
            {
                floorNextAreaElevator.BindAccessControl(CanUseCurrentFloorElevator, TriggerElevatorFeedback);
                floorNextAreaElevator.OnElevatorDeparted += HandleNextAreaElevatorDeparted;
                hasElevatorPortal = false;
                if (floorNextAreaElevator.CallButton != null)
                    elevatorPortalPosition = floorNextAreaElevator.CallButton.position;
            }

            // 비상계단 각 층 진입 문은 EmergencyStairFloorDoor(IInteractable)로 통합 제어한다.
            hasStairPortal = false;
            emergencyStairEntry = FindFirstMarkerTransform("Emergency_Fire_Door_Hinge");
            if (emergencyStairEntry != null)
            {
                Quaternion currentRot = emergencyStairEntry.localRotation;
                emergencyStairOpenRotation = Quaternion.Angle(currentRot, Quaternion.identity) > 10.0f
                    ? currentRot
                    : Quaternion.Euler(0.0f, -94.0f, 0.0f);
            }
        }

        #endregion

        #region 3F Experiment Lab Setup

        private void SetupFloor3ExperimentLab()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            RunProgressState progress = ftm != null ? ftm.Progress : RunProgressState.CreateInitial();

            bool viaStair = ftm != null && ftm.LastArrivalViaStairwell;
            bool playFirstEncounter = !progress.HasSeenFirstEncounter3F && !viaStair;
            Transform stairArrival = viaStair ? FindFirstMarkerTransform("Stairwell_Arrival") : null;
            arrivalSpawnPosition = stairArrival != null ? stairArrival.position : viaStair
                ? FindMarkerPosition("Emergency_Stair_Connection_NotImplemented", new Vector3(11.5f, 0.05f, 1.5f)) + Vector3.up * 0.05f
                : FindMarkerPosition("Player_Arrival_Position", new Vector3(0.0f, 0.05f, 1.5f));
            arrivalSpawnRotation = stairArrival != null ? stairArrival.rotation : Quaternion.identity;
            TeleportPlayerTo(arrivalSpawnPosition, arrivalSpawnRotation);

            // 1차 유전자 변이 발현 (점프 불가)
            player.SetMutationStageByFloor(3, true);
            // Keep the arrival FOV subtle even while the mutation pulse is still active.
            if (playFirstEncounter)
            {
                player.ApplyUserSettings();
                player.TriggerFirstEncounterZoom(1.35f, 0.10f);
            }

            // 포탈 좌표 및 LED 배치
            Vector3 elevMarker = FindMarkerPosition("Elevator_3F_Code", new Vector3(0.0f, 1.35f, 0.12f));
            elevatorPortalPosition = new Vector3(elevMarker.x, 1.25f, elevMarker.z + 0.14f);

            Vector3 stairMarker = FindMarkerPosition("Stair_Placeholder_Code", new Vector3(11.5f, 1.35f, 0.12f));
            stairPortalPosition = new Vector3(stairMarker.x, 1.25f, stairMarker.z + 0.14f);
            BindUpperFloorCore();

            elevatorLedLight = CreateDiegeticLed("Runtime_3F_Elevator_LED", elevatorPortalPosition + new Vector3(0.0f, 0.18f, 0.08f), Color.red);
            stairLedLight = CreateDiegeticLed("Runtime_3F_Stair_LED", stairPortalPosition + new Vector3(0.0f, 0.18f, 0.08f), Color.red);

            // 4층행 보안 키카드 스폰 (북동 투약 실험실 깊숙한 처치 카트 — 초반 10초 컷 방지 및 서쪽 우회로 탐색 유도)
            if (!progress.HasFloor3To4FKeycard)
            {
                Vector3 keyPos = ResolveSceneObjectPosition("Dosing_Record_Left_On_Trolley", new Vector3(12.20f, 0.86f, 24.83f));
                keyPos = new Vector3(keyPos.x - 0.14f, Mathf.Max(0.85f, keyPos.y + 0.02f), keyPos.z);
                floorObjectiveKeycard = SpawnRuntimeKeycard(
                    "Runtime_Keycard_3F_To_4F",
                    keyPos,
                    3,
                    KeycardRole.Floor3_ToElevator4F,
                    new Color(0.15f, 0.90f, 0.95f),
                    new Color(0.08f, 0.55f, 0.65f));
                floorObjectiveKeycard.OnKeycardCollected += HandleObjectiveKeycardCollected;
            }

            // 변이 세포 괴사 약물 주사기 배치 (2차 정전 시: 동측 관찰·통제실 단말 비상 해제 -> 북서 약물 준비실 최심부 작업대 회수 2단계 동선)
            bool isSecondBlackout3F = progress.PowerState == FacilityPowerState.SecondBlackout_Emergency;
            if (isSecondBlackout3F && !progress.HasNecrosisSyringe)
            {
                if (progress.HasHelicopterRescueRequest)
                {
                    Vector3 deepPrepPos = ResolveSceneObjectPosition("Preparation_Bench_A_Clinical_Worktop", new Vector3(-10.55f, 0.85f, 26.85f));
                    BindOrSpawnNecrosisSyringe(null, new Vector3(deepPrepPos.x, Mathf.Max(0.85f, deepPrepPos.y + 0.04f), deepPrepPos.z));
                    if (runtimeSyringePickup != null)
                    {
                        runtimeSyringePickup.SetColdStorageLocked(!progress.IsFloor3ColdStorageUnlocked);
                    }
                }
                // 2F SOS 송신 전 3F에 먼저 방문해도 통제실 단말을 배치해 이유를 안내한다.
                SpawnFloor3ColdStorageTerminal(progress.IsFloor3ColdStorageUnlocked, progress.HasHelicopterRescueRequest);
            }

            // 3층 괴물 스폰 (복도 끝 First_Encounter_Position_NotImplemented에서 정면 응시 대기 -> 첫 조우 연출 후 순찰 시작)
            monsterSpawnPosition = FindMarkerPosition("First_Encounter_Position_NotImplemented", new Vector3(0.0f, 0.0f, 22.0f));
            monsterSpawnPosition.y = 0.0f;
            monsterSpawnRotation = Quaternion.Euler(0.0f, 180.0f, 0.0f);

            // 3층 직각 복도 교차점 기반 순찰 루프 (대각선 벽 관통 방지: 중앙복도 X=0 <-> 서측 우회로 X=-11, Z=6/19)
            float lowerZ = FindMarkerPosition("West_Bypass_Lower", new Vector3(-6.75f, 0.0f, 6.0f)).z;
            float spineX = FindMarkerPosition("West_Bypass_Spine", new Vector3(-11.0f, 0.0f, 12.5f)).x;
            firstEncounterWestExit = FindMarkerPosition("West_Bypass_Upper", new Vector3(-6.75f, 0.0f, 19.0f));
            float upperZ = firstEncounterWestExit.z;
            float mainX = monsterSpawnPosition.x;
            firstEncounterJunction = new Vector3(mainX, 0f, upperZ);

            Transform[] waypoints3F = CreatePatrolWaypoints(new[]
            {
                monsterSpawnPosition,
                firstEncounterJunction,
                new Vector3(mainX, 0.0f, lowerZ),
                new Vector3(spineX, 0.0f, lowerZ),
                new Vector3(spineX, 0.0f, upperZ),
                new Vector3(mainX, 0.0f, upperZ)
            });

            runtimeMonster = SpawnRuntimeMonster(monsterSpawnPosition, monsterSpawnRotation, waypoints3F, false, true, null);

            if (playFirstEncounter)
            {
                // 첫 조우가 시작될 때까지 괴물을 복도 끝에 세워 둔다.
                runtimeMonster.enabled = false;
                waitingForFirstEncounter = true;
                firstEncounterDelayTimer = 1.05f;
                QueueDelayedMonologue("종아리가 돌처럼 뻣뻣해... 발이 바닥에서 떨어지질 않아.", 0.35f, 4.2f);
            }
            else if (isSecondBlackout3F && !progress.HasNecrosisSyringe)
            {
                string line = progress.HasHelicopterRescueRequest
                    ? ScotomaLocalization.Get("rescue.find_nc7", "어둠 속에서 약품 냄새가 더 진해졌어... 저것도 아직 여기 있어.")
                    : ScotomaLocalization.Get("rescue.locate_radio", "2층까지 완전히 암흑이야... 어디선가 끌리는 소리가 나.");
                QueueDelayedMonologue(line, 0.4f, 4.2f);
            }
            else
            {
                QueueDelayedMonologue("아직 저게 복도를 훑고 있어...", 0.4f, 3.8f);
            }
        }

        #endregion

        #region 4F Patient Ward Setup

        private void SetupFloor4PatientWard()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            RunProgressState progress = ftm != null ? ftm.Progress : RunProgressState.CreateInitial();

            bool viaStair = ftm != null && ftm.LastArrivalViaStairwell;
            Transform stairArrival = viaStair ? FindFirstMarkerTransform("Stairwell_Arrival") : null;
            arrivalSpawnPosition = stairArrival != null ? stairArrival.position : viaStair
                ? FindMarkerPosition("Stair_Arrival_From_Roof", new Vector3(11.5f, 0.05f, 1.5f))
                : FindMarkerPosition("Elevator_Arrival_From_3F", new Vector3(0.0f, 0.05f, 1.5f));
            arrivalSpawnRotation = stairArrival != null ? stairArrival.rotation : Quaternion.identity;
            TeleportPlayerTo(arrivalSpawnPosition, arrivalSpawnRotation);

            // 2차 유전자 변이 발현 (점프 불가 + 단거리 달리기 직후 현기증/호흡곤란)
            player.SetMutationStageByFloor(4, true);

            // 포탈 좌표 및 LED 배치
            Vector3 liftDoor = FindMarkerPosition("Closed_Lift_Door", new Vector3(0.0f, 1.19f, 0.14f));
            elevatorPortalPosition = new Vector3(liftDoor.x, 1.25f, liftDoor.z + 0.16f);

            Vector3 stairDoor = FindMarkerPosition("Stair_Fire_Door", new Vector3(11.5f, 1.13f, 0.14f));
            stairPortalPosition = new Vector3(stairDoor.x, 1.25f, stairDoor.z + 0.16f);
            BindUpperFloorCore();

            elevatorLedLight = CreateDiegeticLed("Runtime_4F_Elevator_LED", elevatorPortalPosition + new Vector3(0.0f, 0.18f, 0.10f), Color.red);
            stairLedLight = CreateDiegeticLed("Runtime_4F_Stair_LED", stairPortalPosition + new Vector3(0.0f, 0.18f, 0.10f), Color.red);

            // 1층 로비 정문 출입증 스폰 (런당 3개 후보 구역 중 1곳 랜덤 배치: 북서 간호기록실 / 북동 간호 스테이션 / 북서 C·2인실)
            if (!progress.HasMainEntrancePass)
            {
                int passSlot = ftm != null ? ftm.ResolveFloor4PassSpawnIndex(3) : 0;
                Vector3 passPos = ResolveFloor4PassSpawnPosition(passSlot);
                floorObjectiveKeycard = SpawnRuntimeKeycard(
                    "Runtime_Pass_4F_MainEntrance",
                    passPos,
                    4,
                    KeycardRole.Floor4_MainEntrancePass,
                    new Color(1.0f, 0.78f, 0.22f),
                    new Color(0.65f, 0.45f, 0.08f));
                floorObjectiveKeycard.OnKeycardCollected += HandleObjectiveKeycardCollected;
            }

            // 괴사 주사기는 2차 정전 시 3F 약물 준비실 단일 위치에서만 획득 (4F 백업 주사기 제거, 4F→3F 비상계단 하행 지원)
            bool isSecondBlackout4F = progress.PowerState == FacilityPowerState.SecondBlackout_Emergency;

            // 옥상 열쇠 준비 (괴물 처치 시 드롭, 이미 처치되었으나 미회수 상태면 격리실 바닥에 활성화)
            Vector3 isolationPos = FindMarkerPosition("Isolation_Monster_And_Rooftop_Key_Future", new Vector3(4.95f, 0.0f, 24.95f));
            if (!progress.HasRooftopEscapeKey)
            {
                runtimeRooftopKey = SpawnRuntimeKeycard(
                    "Runtime_Key_4F_RooftopEscape",
                    new Vector3(isolationPos.x, 0.26f, isolationPos.z),
                    5,
                    KeycardRole.Rooftop_EscapeKey,
                    new Color(1.0f, 0.90f, 0.30f),
                    new Color(0.75f, 0.62f, 0.10f));
                runtimeRooftopKey.OnKeycardCollected += HandleRooftopKeyCollected;
                runtimeRooftopKey.gameObject.SetActive(progress.IsMonsterDefeated);
            }

            // 4층 클라이맥스 괴물 스폰 (전 병동 3-권역 13개 웨이포인트 다이내믹 순찰 — 스폰 안전구역 Z<5.5m 제외)
            if (!progress.IsMonsterDefeated)
            {
                monsterSpawnPosition = new Vector3(isolationPos.x, 0.0f, isolationPos.z);
                monsterSpawnRotation = Quaternion.Euler(0.0f, 90.0f, 0.0f);

                Transform[] waypoints4F = CreatePatrolWaypoints(new[]
                {
                    // 권역 1: 격리실 & 중앙 복도 축
                    monsterSpawnPosition,
                    new Vector3(1.40f, 0.0f, 25.00f),
                    new Vector3(-1.20f, 0.0f, 25.00f),
                    new Vector3(1.50f, 0.0f, 18.00f),
                    new Vector3(-1.20f, 0.0f, 10.50f),
                    // 권역 2: 서측 복도 & 병실·북서 기록실 축
                    new Vector3(-13.50f, 0.0f, 15.50f),
                    new Vector3(-12.50f, 0.0f, 22.50f),
                    new Vector3(-12.50f, 0.0f, 32.50f),
                    new Vector3(-4.80f, 0.0f, 33.00f),
                    // 권역 3: 북동 간호 스테이션 & 동측 린넨·관찰실 축
                    new Vector3(4.00f, 0.0f, 33.00f),
                    new Vector3(12.00f, 0.0f, 31.50f),
                    new Vector3(12.00f, 0.0f, 22.50f),
                    new Vector3(12.00f, 0.0f, 13.00f)
                });

                runtimeMonster = SpawnRuntimeMonster(
                    monsterSpawnPosition,
                    monsterSpawnRotation,
                    waypoints4F,
                    isSecondBlackout4F,
                    true,
                    runtimeRooftopKey != null ? runtimeRooftopKey.gameObject : null);
                runtimeMonster.ConfigureDynamicRoam(true, 5.5f);
                runtimeMonster.PlayerHasNecrosisSyringe = progress.HasNecrosisSyringe;
            }

            // 상황별 진입 1줄 독백
            if (viaStair || progress.IsEmergencyStairwellUnlocked)
            {
                string line = progress.IsMonsterDefeated
                    ? "복도가... 소름 끼칠 정도로 조용해."
                    : "어둠 너머에서 거친 숨소리가 울려...";
                QueueDelayedMonologue(line, 0.45f, 4.2f);
            }
            else
            {
                QueueDelayedMonologue("숨이 목 끝까지 차올라... 가슴이 찢어질 것 같아.", 0.45f, 4.2f);
            }
        }

        #endregion

        #region Update, Reticle & Portal Interactions

        private void Update()
        {
            if (player == null) return;
            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame) return;
            if (PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame) return;
            if (BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame) return;
            if (InventoryUI.IsOpen || Time.frameCount == InventoryUI.LastClosedFrame) return;

            if (ScotomaInput.DebugResetPressedThisFrame() && !isRespawning)
            {
                RestartCurrentFloorCheckpoint();
                return;
            }

            UpdateFirstEncounterTrigger();
            UpdateLedPulseTimers();

            if (isRespawning) return;
            if (!player.CanMove || Cursor.lockState != CursorLockMode.Locked) return;
            if (activeFloor == FacilityFloor.ResearchLab2F) UpdateFloor2PursuitCheckpoint();
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            if (ScotomaInput.InteractPressedThisFrame())
            {
                HandleFloorPortalInteraction();
            }
        }

        private void LateUpdate()
        {
            if (captureFraming == null) return;
            captureFraming.Apply(Time.time - captureFramingStartedAt);
        }

        private void BeginCaptureFraming(float duration)
        {
            if (playerCamera == null || runtimeMonster == null || captureFraming != null) return;
            captureControllerWasEnabled = player != null && player.enabled;
            if (captureControllerWasEnabled) player.enabled = false;

            captureFraming = new MonsterCaptureFraming(playerCamera, runtimeMonster.transform,
                duration, ScotomaUserSettings.ReduceMotionSickness);
            captureFramingStartedAt = Time.time;
            // 가까이에서 기본 손전등이 얼굴을 과노출시키지 않도록 연출 전용 약한 광원으로 바꾼다.
            captureFlashlight = player != null ? player.GetComponent<PlayerFlashlightController>() : null;
            captureFlashlightWasOn = captureFlashlight != null && captureFlashlight.IsOn;
            if (captureFlashlight != null) captureFlashlight.SetFlashlightOn(false, false);
            var lightObject = new GameObject("Runtime_CaptureFaceLight");
            lightObject.transform.SetParent(playerCamera.transform, false);
            captureFaceLight = lightObject.AddComponent<Light>();
            captureFaceLight.type = LightType.Spot;
            captureFaceLight.range = 1.4f;
            captureFaceLight.spotAngle = 78f;
            captureFaceLight.innerSpotAngle = 44f;
            captureFaceLight.color = new Color(0.86f, 0.91f, 0.97f);
            captureFaceLight.intensity = 1.4f;
            captureFaceLight.shadows = LightShadows.None;
            captureFraming.Apply(0f);
        }

        private void EndCaptureFraming()
        {
            if (captureFraming == null) return;
            captureFraming.Restore();
            captureFraming = null;
            if (captureFaceLight != null)
            {
                captureFaceLight.enabled = false;
                Destroy(captureFaceLight.gameObject);
                captureFaceLight = null;
            }
            if (captureFlashlight != null)
                captureFlashlight.SetFlashlightOn(captureFlashlightWasOn, false);
            captureFlashlight = null;
            if (captureControllerWasEnabled && player != null) player.enabled = true;
            captureControllerWasEnabled = false;
        }

        public void RestartCurrentFloorCheckpoint()
        {
            if (player == null || isRespawning) return;
            FloorTransitionManager.Instance?.RollbackCurrentFloorItemsAndIncompleteFragments(false);
            RestoreCurrentFloorPickupsAfterRollback();
            TeleportToFloorCheckpoint();
            player.ClearTransientMovementStates();
            player.ClearInjuryState();
            player.SetMutationStageByFloor((int)activeFloor, false);
            ResetMonsterForFloorCheckpoint();
            RefreshPortalLedStates();
        }

        private void ResetMonsterForFloorCheckpoint()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (runtimeMonster == null || (ftm != null && ftm.Progress.IsMonsterDefeated)) return;

            runtimeMonster.ResetMonster(monsterSpawnPosition, monsterSpawnRotation);
            bool isSecondBlackout = ftm != null && ftm.Progress.PowerState == FacilityPowerState.SecondBlackout_Emergency;
            if (activeFloor == FacilityFloor.ResearchLab2F && !isSecondBlackout)
                runtimeMonster.BeginScriptedPursuit(Floor2IsolationEncounter.PursuitDuration,
                    Floor2IsolationEncounter.ResolvePursuitSpeedLimit(), Floor2IsolationEncounter.PursuitRampUpSeconds);
        }

        private void RestoreCurrentFloorPickupsAfterRollback()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            RunProgressState progress = ftm != null ? ftm.Progress : RunProgressState.CreateInitial();

            if (floorObjectiveKeycard != null)
            {
                bool shouldBeOwned = (activeFloor == FacilityFloor.ResearchLab2F && progress.HasFloor2To3FKeycard) ||
                                     (activeFloor == FacilityFloor.ExperimentLab3F && progress.HasFloor3To4FKeycard) ||
                                     (activeFloor == FacilityFloor.PatientWard4F && progress.HasMainEntrancePass);
                if (!shouldBeOwned)
                {
                    floorObjectiveKeycard.ResetInteractable();
                }
            }

            if (runtimeSyringePickup != null && !progress.HasNecrosisSyringe)
            {
                runtimeSyringePickup.ResetInteractable();
                runtimeSyringePickup.SetColdStorageLocked(!progress.IsFloor3ColdStorageUnlocked);
            }

            if (coldStorageTerminal != null)
            {
                coldStorageTerminal.Configure(progress.IsFloor3ColdStorageUnlocked, HandleFloor3ColdStorageUnlocked, progress.HasHelicopterRescueRequest);
                if (coldStorageTerminalLed != null)
                {
                    coldStorageTerminalLed.color = !progress.HasHelicopterRescueRequest
                        ? new Color(0.88f, 0.22f, 0.18f)
                        : progress.IsFloor3ColdStorageUnlocked
                            ? new Color(0.15f, 1.0f, 0.35f)
                            : new Color(0.95f, 0.56f, 0.16f);
                }
            }

            if (runtimeRooftopKey != null && !progress.HasRooftopEscapeKey)
            {
                runtimeRooftopKey.ResetInteractable();
                runtimeRooftopKey.gameObject.SetActive(progress.IsMonsterDefeated);
            }

            ClueDocumentBinder.Instance?.ResetAllBoundDocuments();
        }

        private void UpdateFirstEncounterTrigger()
        {
            if (!waitingForFirstEncounter || runtimeMonster == null || player == null) return;

            firstEncounterDelayTimer -= Time.deltaTime;
            bool walkedForward = player.transform.position.z >= 3.2f;
            if (firstEncounterDelayTimer <= 0.0f || walkedForward)
            {
                waitingForFirstEncounter = false;
                runtimeMonster.enabled = true;
                runtimeMonster.TriggerFirstEncounter(firstEncounterJunction, firstEncounterWestExit, FirstEncounterResumeWaypoint);
                HUDController.Instance?.ShowMonologue("저게... 사람 눈이 왜 양옆으로 벌어져 있는 거야.", 4.4f);
            }
        }

        private void UpdateLedPulseTimers()
        {
            if (elevatorLedPulseTimer > 0.0f)
            {
                elevatorLedPulseTimer = Mathf.Max(0.0f, elevatorLedPulseTimer - Time.deltaTime);
                if (elevatorLedLight != null)
                {
                    if (elevatorLedSuccess)
                    {
                        elevatorLedLight.color = new Color(0.15f, 1.0f, 0.35f);
                        elevatorLedLight.intensity = 1.9f;
                    }
                    else
                    {
                        float blink = Mathf.PingPong(Time.time * 12.0f, 1.0f);
                        elevatorLedLight.color = new Color(1.0f, 0.12f, 0.12f);
                        elevatorLedLight.intensity = blink * 2.0f;
                    }
                }
                if (elevatorLedPulseTimer <= 0.0f) RefreshPortalLedStates();
            }

            if (stairLedPulseTimer > 0.0f)
            {
                stairLedPulseTimer = Mathf.Max(0.0f, stairLedPulseTimer - Time.deltaTime);
                if (stairLedLight != null)
                {
                    if (stairLedSuccess)
                    {
                        stairLedLight.color = new Color(0.15f, 1.0f, 0.35f);
                        stairLedLight.intensity = 1.9f;
                    }
                    else
                    {
                        float blink = Mathf.PingPong(Time.time * 12.0f, 1.0f);
                        stairLedLight.color = new Color(1.0f, 0.12f, 0.12f);
                        stairLedLight.intensity = blink * 2.0f;
                    }
                }
                if (stairLedPulseTimer <= 0.0f) RefreshPortalLedStates();
            }
        }

        /// <summary>
        /// HUDController 중앙 조준점이 2F/3F/4F 승강기 설비를 정확히 조준 중인지 판정합니다.
        /// </summary>
        public bool TryEvaluateLookTarget(Camera cam, out bool isAvailableToUse)
        {
            return EvaluateLookTargetInternal(cam, out isAvailableToUse) != FloorLookTarget.None;
        }

        /// <summary>
        /// 현재 조준 중인 2F/3F/4F 층 설비(승강기 호출 버튼·객실 출발)의 0-GC 컨텍스트 프롬프트를 반환합니다.
        /// </summary>
        public bool TryGetActiveLookPrompt(Camera cam, out string prompt, out bool isAvailable)
        {
            if (player != null && player.IsForcedLookActive)
            {
                prompt = string.Empty;
                isAvailable = false;
                return false;
            }

            FloorLookTarget target = EvaluateLookTargetInternal(cam, out isAvailable);
            if (target == FloorLookTarget.ElevatorDoor)
            {
                if (floorNextAreaElevator != null && floorNextAreaElevator.IsPlayerInsideCabin)
                {
                    if (!floorNextAreaElevator.IsOpeningOrOpen)
                    {
                        prompt = isAvailable ? "[E] 승강기 문 열기" : "[E] 승강기 제어 패널 확인";
                    }
                    else
                    {
                        prompt = isAvailable ? "[E] 승강기 출발" : "[E] 승강기 제어 패널 확인";
                    }
                    return true;
                }

                FloorTransitionManager ftm = FloorTransitionManager.Instance;
                bool powerOff = ftm != null && ftm.Progress.PowerState != FacilityPowerState.PowerRestored;
                prompt = isAvailable
                    ? "[E] 승강기 호출"
                    : powerOff
                        ? "[E] 승강기 (전원 차단)"
                        : "[E] 승강기 호출 (보안 카드 필요)";
                return true;
            }

            prompt = string.Empty;
            return false;
        }

        private FloorLookTarget EvaluateLookTargetInternal(Camera cam, out bool isAvailableToUse)
        {
            isAvailableToUse = false;
            if (cam == null || player == null || isRespawning) return FloorLookTarget.None;

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;

            if (floorNextAreaElevator != null &&
                (floorNextAreaElevator.IsPlayerInsideCabin ||
                 (floorNextAreaElevator.CallButton != null &&
                  IsAimingAtTarget(camPos, camFwd, elevatorPortalPosition, 2.25f, 0.32f, 0.90f))))
            {
                isAvailableToUse = CanUseCurrentFloorElevator();
                return FloorLookTarget.ElevatorDoor;
            }

            if (hasElevatorPortal && IsAimingAtTarget(camPos, camFwd, elevatorPortalPosition, 2.3f, 0.58f, 0.90f))
            {
                isAvailableToUse = CanUseCurrentFloorElevator();
                return FloorLookTarget.ElevatorDoor;
            }

            if (hasStairPortal && IsAimingAtTarget(camPos, camFwd, stairPortalPosition, 2.3f, 0.58f, 0.90f))
            {
                isAvailableToUse = CanUseCurrentFloorEmergencyStair();
                return FloorLookTarget.EmergencyStairDoor;
            }

            return FloorLookTarget.None;
        }

        private void HandleFloorPortalInteraction()
        {
            FloorLookTarget target = EvaluateLookTargetInternal(playerCamera, out _);
            if (target == FloorLookTarget.None) return;

            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null || ftm.IsTransitioning) return;

            if (target == FloorLookTarget.ElevatorDoor)
            {
                if (floorNextAreaElevator == null)
                    HandleElevatorPortalInteract(ftm);
            }
            else if (target == FloorLookTarget.EmergencyStairDoor)
            {
                HandleEmergencyStairPortalInteract(ftm);
            }
        }

        private void HandleElevatorPortalInteract(FloorTransitionManager ftm)
        {
            if (activeFloor == FacilityFloor.ResearchLab2F)
            {
                if (ftm.TryTravelByElevator(FacilityFloor.ExperimentLab3F))
                {
                    TriggerElevatorFeedback(true);
                }
                else
                {
                    TriggerElevatorFeedback(false);
                    string msg = ftm.Progress.PowerState != FacilityPowerState.PowerRestored
                        ? "전기가 끊겨 움직이지 않아."
                        : "이 카드로는 안 열려.";
                    HUDController.Instance?.ShowMonologue(msg, 3.4f);
                }
                return;
            }

            if (activeFloor == FacilityFloor.ExperimentLab3F)
            {
                if (ftm.TryTravelByElevator(FacilityFloor.PatientWard4F))
                {
                    TriggerElevatorFeedback(true);
                }
                else
                {
                    TriggerElevatorFeedback(false);
                    string msg = ftm.Progress.PowerState != FacilityPowerState.PowerRestored
                        ? "전기가 끊겨 반응이 없어."
                        : "단말기가 붉게 점멸해. 권한이 맞지 않나 봐.";
                    HUDController.Instance?.ShowMonologue(msg, 3.4f);
                }
            }
            else if (activeFloor == FacilityFloor.PatientWard4F)
            {
                if (ftm.Progress.PowerState == FacilityPowerState.SecondBlackout_Emergency)
                {
                    TriggerElevatorFeedback(false);
                    HUDController.Instance?.ShowMonologue("승강기는 완전히 멈춰 버렸어.", 3.4f);
                    return;
                }

                if (ftm.Progress.HasMainEntrancePass && ftm.TryTravelByElevator(FacilityFloor.Lobby1F))
                {
                    TriggerElevatorFeedback(true);
                }
                else
                {
                    TriggerElevatorFeedback(false);
                    HUDController.Instance?.ShowMonologue("아직 호출 버튼이 먹히질 않아.", 3.4f);
                }
            }
        }

        private void HandleEmergencyStairPortalInteract(FloorTransitionManager ftm)
        {
            if (!ftm.Progress.IsEmergencyStairwellUnlocked)
            {
                TriggerStairFeedback(false);
                HUDController.Instance?.ShowMonologue("방화문이 잠겨 있어.", 3.2f);
            }
        }

        private bool CanUseCurrentFloorElevator()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null) return false;

            if (activeFloor == FacilityFloor.ResearchLab2F)
            {
                // 3F 키카드 습득 직후 저장·재접속으로 관찰실·A9 CCTV·추격전을 우회하는 시퀀스 브레이크 차단
                bool requiresIsolationRelease = FindAnyObjectByType<Floor2IsolationEncounter>() != null;
                return ftm.CanTravelByElevator(FacilityFloor.ExperimentLab3F) &&
                       (!requiresIsolationRelease || ftm.Progress.HasReleasedFloor2IsolationSubject);
            }

            if (activeFloor == FacilityFloor.ExperimentLab3F)
            {
                return ftm.CanTravelByElevator(FacilityFloor.PatientWard4F);
            }

            if (activeFloor == FacilityFloor.PatientWard4F)
            {
                return ftm.Progress.HasMainEntrancePass && ftm.CanTravelByElevator(FacilityFloor.Lobby1F);
            }

            return false;
        }

        private bool CanUseCurrentFloorEmergencyStair()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            return ftm != null && ftm.Progress.IsEmergencyStairwellUnlocked;
        }

        private void TriggerElevatorFeedback(bool granted)
        {
            elevatorLedSuccess = granted;
            elevatorLedPulseTimer = 1.4f;
            if (granted)
            {
                PlayerViewmodelController.ActiveInstance?.PlayKeycardSwipeAnimation();
            }
            ScotomaAudioManager.Instance?.PlaySfx3D(
                granted ? ScotomaSfxId.TerminalGranted : ScotomaSfxId.TerminalDenied,
                elevatorPortalPosition,
                0.85f,
                16.0f,
                0.98f,
                1.02f);
        }

        private void TriggerStairFeedback(bool granted)
        {
            stairLedSuccess = granted;
            stairLedPulseTimer = 1.4f;
            ScotomaAudioManager.Instance?.PlaySfx3D(
                granted ? ScotomaSfxId.TerminalGranted : ScotomaSfxId.TerminalDenied,
                stairPortalPosition,
                0.85f,
                16.0f,
                0.98f,
                1.02f);
        }

        private void RefreshPortalLedStates()
        {
            bool stairAvailable = CanUseCurrentFloorEmergencyStair();
            if (emergencyStairEntry != null)
                emergencyStairEntry.localRotation = stairAvailable ? emergencyStairOpenRotation : Quaternion.identity;

            if (elevatorLedLight != null)
            {
                bool avail = CanUseCurrentFloorElevator();
                elevatorLedLight.color = avail ? new Color(0.15f, 1.0f, 0.35f) : new Color(1.0f, 0.16f, 0.12f);
                elevatorLedLight.intensity = avail ? 1.45f : 0.85f;
            }

            if (stairLedLight != null)
            {
                stairLedLight.color = stairAvailable ? new Color(0.15f, 1.0f, 0.35f) : new Color(1.0f, 0.16f, 0.12f);
                stairLedLight.intensity = stairAvailable ? 1.45f : 0.75f;
            }
        }

        #endregion

        #region Event Callbacks & Checkpoint Respawn

        private void HandleObjectiveKeycardCollected(Keycard card)
        {
            RefreshPortalLedStates();
            if (card.Role == KeycardRole.Floor2_ToElevator3F)
            {
                HUDController.Instance?.ShowMonologue("3층 임상 구역 보안 카드야.", 3.6f);
            }
            else if (card.Role == KeycardRole.Floor3_ToElevator4F)
            {
                HUDController.Instance?.ShowMonologue("4층 병동 출입 카드야.", 3.6f);
            }
            else if (card.Role == KeycardRole.Floor4_MainEntrancePass)
            {
                HUDController.Instance?.ShowMonologue("정문 마스터 패스... 손이 떨려서 제대로 쥐어지질 않아.", 4.2f);
                // 마스터 패스 회수 직후 복귀 동선(중앙 복도) 쪽으로 변이체 순찰 유도하여 탈출 긴장감 강화
                runtimeMonster?.DirectPatrolTowardPoint(new Vector3(1.50f, 0.0f, 18.00f));
            }
        }

        private void SpawnFloor3ColdStorageTerminal(bool alreadyUnlocked, bool emergencyChannelReady = true)
        {
            Vector3 compPos = ResolveSceneObjectPosition("Control_Computer", new Vector3(10.40f, 0.84f, 15.88f));
            GameObject termObj = new GameObject("Runtime_3F_ColdStorage_Terminal");
            termObj.transform.SetParent(transform, false);
            termObj.transform.position = new Vector3(compPos.x, Mathf.Max(0.95f, compPos.y + 0.16f), compPos.z);
            runtimeObjects.Add(termObj);

            BoxCollider col = termObj.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.62f, 0.46f, 0.54f);

            coldStorageTerminal = termObj.AddComponent<Floor3ColdStorageTerminal>();
            coldStorageTerminal.Configure(alreadyUnlocked, HandleFloor3ColdStorageUnlocked, emergencyChannelReady);

            Color ledColor = !emergencyChannelReady
                ? new Color(0.88f, 0.22f, 0.18f)
                : alreadyUnlocked
                    ? new Color(0.15f, 1.0f, 0.35f)
                    : new Color(0.95f, 0.56f, 0.16f);
            coldStorageTerminalLed = CreateDiegeticLed(
                "Runtime_3F_ColdStorage_LED",
                termObj.transform.position + new Vector3(0.0f, 0.18f, -0.22f),
                ledColor);
        }

        private void HandleFloor3ColdStorageUnlocked()
        {
            FloorTransitionManager.Instance?.RecordFloor3ColdStorageUnlocked();
            if (runtimeSyringePickup != null)
            {
                runtimeSyringePickup.SetColdStorageLocked(false);
            }
            if (coldStorageTerminalLed != null)
            {
                coldStorageTerminalLed.color = new Color(0.15f, 1.0f, 0.35f);
                coldStorageTerminalLed.intensity = 1.6f;
            }
            Vector3 sfxPos = coldStorageTerminal != null ? coldStorageTerminal.transform.position : new Vector3(10.40f, 1.0f, 15.88f);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, sfxPos, 0.90f, 18.0f, 0.96f, 1.04f);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.DoorSlide, new Vector3(-10.55f, 1.0f, 26.85f), 0.72f, 28.0f, 0.90f, 0.98f);
            HUDController.Instance?.ShowMonologue("멀리서 묵직한 잠금 장치가 풀리는 소리가 울렸어.", 4.2f);
            // 동측 통제실에서 북서 준비실로 넘어가는 중앙 복도 교차로에 긴장감 조성
            runtimeMonster?.DirectPatrolTowardPoint(new Vector3(0.0f, 0.0f, 19.0f));
        }

        private static Vector3 EnsureFloor2KeycardClearOfMonitor(Vector3 candidatePos)
        {
            GameObject crt = FloorSceneMarkerRegistry.ResolveObject("Observation_CRT_3.4") ?? GameObject.Find("Observation_CRT_3.4");
            if (crt != null)
            {
                Vector3 crtPos = crt.transform.position;
                float dx = candidatePos.x - crtPos.x;
                float dz = candidatePos.z - crtPos.z;
                if ((dx * dx + dz * dz) < 0.20f)
                {
                    return new Vector3(3.98f, 0.82f, 34.26f);
                }
            }
            return candidatePos;
        }

        private static Vector3 ResolveSceneObjectPosition(string objectName, Vector3 fallback)
        {
            GameObject found = FloorSceneMarkerRegistry.ResolveObject(objectName);
            if (found == null && !string.IsNullOrEmpty(objectName))
            {
                found = GameObject.Find(objectName);
            }
            return found != null ? found.transform.position : fallback;
        }

        private static Vector3 ResolveFloor4PassSpawnPosition(int slotIndex)
        {
            switch (slotIndex)
            {
                case 1:
                {
                    Vector3 desk = ResolveSceneObjectPosition("Shift_Log", new Vector3(3.83f, 0.86f, 38.22f));
                    return new Vector3(desk.x + 0.35f, Mathf.Max(0.85f, desk.y + 0.02f), desk.z);
                }
                case 2:
                {
                    Vector3 pad = ResolveSceneObjectPosition("Patient_Notepad", new Vector3(-10.24f, 0.85f, 29.62f));
                    return new Vector3(pad.x + 0.14f, Mathf.Max(0.85f, pad.y + 0.02f), pad.z - 0.25f);
                }
                default:
                    return FindMarkerPosition("Main_Entrance_Pass_Future", new Vector3(-5.08f, 0.86f, 37.92f));
            }
        }

        private void HandleSyringeCollected(NecrosisSyringePickup pickup)
        {
            if (runtimeMonster != null)
            {
                runtimeMonster.PlayerHasNecrosisSyringe = true;
            }
            HUDController.Instance?.ShowMonologue(ScotomaLocalization.Get("rescue.syringe_acquired",
                "유리관 안이 얼음처럼 차가워... 딱 한 번뿐인 기회야."), 4.0f);
        }

        private void HandlePlayerInjured()
        {
            HUDController.Instance?.ShowMonologue("윽...! 정신 차려야 해.", 3.6f);
        }

        internal void BindFloor2EncounterMonster(MonsterAI monster)
        {
            if (activeFloor != FacilityFloor.ResearchLab2F || runtimeMonster != null) return;
            runtimeMonster = monster;
            monsterSpawnPosition = monster.transform.position;
            monsterSpawnRotation = monster.transform.rotation;
            monster.OnPlayerCaught += HandlePlayerCaught;
            monster.OnPlayerInjured += HandlePlayerInjured;
        }

        internal void UnbindFloor2EncounterMonster(MonsterAI monster)
        {
            if (runtimeMonster != monster || monster == null) return;
            monster.OnPlayerCaught -= HandlePlayerCaught;
            monster.OnPlayerInjured -= HandlePlayerInjured;
            runtimeMonster = null;
        }

        private void HandleMonsterDefeated()
        {
            HUDController.Instance?.ShowMonologue("멈췄어... 바닥에 금속이 부딪히는 소리가 났어.", 4.2f);
        }

        private void HandleRooftopKeyCollected(Keycard key)
        {
            RefreshPortalLedStates();
            HUDController.Instance?.ShowMonologue(ScotomaLocalization.Get("rescue.roof_key_acquired",
                "차가운 쇠붙이... 'RF'라고 각인되어 있어."), 3.8f);
        }

        private void HandlePlayerCaught()
        {
            if (isRespawning) return;
            if (deathSequenceCoroutine != null)
            {
                StopCoroutine(deathSequenceCoroutine);
            }
            deathSequenceCoroutine = StartCoroutine(FloorPlayerDeathSequenceRoutine());
        }

        /// <summary>
        /// 괴물에게 포착되었을 때 충격 연출(피격 줌·사운드·암전) 후 전용 GameOver UI를 표시해
        /// 사망 사유와 함께 체크포인트 재도전 / 타이틀 복귀 선택지를 제공합니다.
        /// </summary>
        private IEnumerator FloorPlayerDeathSequenceRoutine()
        {
            isRespawning = true;
            if (player != null)
            {
                player.CanMove = false;
            }

            HUDController.Instance?.ClearMonologue();
            var audio = ScotomaAudioManager.Instance;
            audio?.SetCaptureAmbienceDucked(true);
            audio?.PlaySfx2D(ScotomaSfxId.MonsterCaptureGrab, 0.64f);

            try
            {
                float duration = runtimeMonster != null ? runtimeMonster.BeginCapture() : 0f;
                const float fadeSeconds = 0.42f;
                const float screamLeadIn = 0.31f;
                float visibleUntil = Time.time;
                float shockAt = Time.time;
                if (playerCamera != null && runtimeMonster != null && duration > fadeSeconds)
                {
                    BeginCaptureFraming(duration);
                    // 카메라 이동은 LateUpdate에서 머리 애니메이션 평가 후 처리하고,
                    // 암전이 진행되는 동안에도 얼굴 정면 구도를 유지한다.
                    visibleUntil = Time.time + duration - fadeSeconds;
                    if (captureFraming != null)
                        shockAt = Mathf.Min(visibleUntil, captureFramingStartedAt + captureFraming.ApproachSeconds - screamLeadIn);
                }

                while (Time.time < shockAt) yield return null;
                double screamEndsAt = AudioSettings.dspTime;
                const ScotomaSfxId scream = ScotomaSfxId.MonsterCaptureShock;
                if (audio != null && !audio.IsWorldAudioPaused && audio.SfxVolume * audio.MasterVolume > 0.001f)
                {
                    AudioClip screamClip = audio.GetSfxClip(scream);
                    if (screamClip != null)
                    {
                        audio.PlaySfx2D(scream, 0.94f, 1f, 1f);
                        screamEndsAt += screamClip.length + 0.05f;
                    }
                }

                while (Time.time < visibleUntil) yield return null;
                FloorTransitionManager ftm = FloorTransitionManager.Instance;
                if (ftm != null)
                    yield return ftm.PlayExternalFade(0f, 1f, fadeSeconds);
                else
                    yield return WaitUnscaledSeconds(fadeSeconds);

                // Game Over pauses world audio. Keep the fade timing and let the scream finish first.
                while (AudioSettings.dspTime < screamEndsAt) yield return null;
            }
            finally
            {
                audio?.SetCaptureAmbienceDucked(false);
                EndCaptureFraming();
            }

            bool caughtByAudio = runtimeMonster != null && runtimeMonster.LastCatchWasAudio;
            bool caughtByProximity = runtimeMonster != null && runtimeMonster.LastCatchWasProximity;
            string causeOfDeath = caughtByAudio
                ? "달리는 발소리가 변이체에게 들켰습니다.\n가까울 때는 걷거나 몸을 낮춰 이동하세요."
                : caughtByProximity
                    ? "변이체와 너무 가까이 부딪혀 발각되었습니다.\n거리를 두고 움직이세요."
                    : "변이체의 시야에 노출되었습니다.\n엄폐물과 사각지대를 활용해 피하세요.";

            // 사망 확정 시점에 즉시 현재 층 롤백 및 사망 횟수 기록을 적용해 GameOver → 타이틀 복귀 시 롤백/노데스 우회를 차단한다.
            FloorTransitionManager.Instance?.RollbackCurrentFloorItemsAndIncompleteFragments(true);
            hasAppliedPendingDeathRollback = true;

            PauseAndOptionsUI overlay = PauseAndOptionsUI.EnsureInstance();
            if (overlay != null)
            {
                overlay.ShowGameOver(causeOfDeath, HandleGameOverRetrySelected);
            }
            else
            {
                deathSequenceCoroutine = StartCoroutine(FloorCheckpointResumeAfterGameOverRoutine());
            }
        }

        private void HandleGameOverRetrySelected()
        {
            if (deathSequenceCoroutine != null)
            {
                StopCoroutine(deathSequenceCoroutine);
            }
            deathSequenceCoroutine = StartCoroutine(FloorCheckpointResumeAfterGameOverRoutine());
        }

        /// <summary>
        /// GameOver UI에서 '체크포인트 재도전'을 선택했을 때 수집 키카드·단서를 유지한 채
        /// 현재 층 도착 지점으로 안전하게 복귀시킵니다.
        /// </summary>
        private IEnumerator FloorCheckpointResumeAfterGameOverRoutine()
        {
            isRespawning = true;

            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (!hasAppliedPendingDeathRollback)
            {
                ftm?.RollbackCurrentFloorItemsAndIncompleteFragments(true);
            }
            hasAppliedPendingDeathRollback = false;
            RestoreCurrentFloorPickupsAfterRollback();

            TeleportToFloorCheckpoint();
            if (player != null)
            {
                player.CanMove = false;
                player.ClearTransientMovementStates();
                player.ClearInjuryState();
                player.SetMutationStageByFloor((int)activeFloor, false);
            }

            ResetMonsterForFloorCheckpoint();
            RefreshPortalLedStates();

            if (ftm != null)
            {
                yield return ftm.PlayExternalFade(1.0f, 0.0f, 0.40f);
            }
            else
            {
                yield return WaitUnscaledSeconds(0.20f);
            }

            if (player != null)
            {
                player.CanMove = Cursor.lockState == CursorLockMode.Locked;
            }

            HUDController.Instance?.ShowMonologue("다시 정신이 들었어... 조심해야 해.", 3.6f);
            isRespawning = false;
            deathSequenceCoroutine = null;
        }

        private void QueueDelayedMonologue(string line, float delay, float duration)
        {
            if (delayedMonologueCoroutine != null)
            {
                StopCoroutine(delayedMonologueCoroutine);
            }
            delayedMonologueCoroutine = StartCoroutine(ShowDelayedMonologue(line, delay, duration));
        }

        private IEnumerator ShowDelayedMonologue(string line, float delay, float duration)
        {
            yield return WaitUnscaledSeconds(delay);
            HUDController.Instance?.ShowMonologue(line, duration);
            delayedMonologueCoroutine = null;
        }

        private static IEnumerator WaitUnscaledSeconds(float seconds)
        {
            float elapsed = 0.0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        #endregion

        #region Runtime Entity Builders (No Scene Modification)

        private MonsterAI SpawnRuntimeMonster(
            Vector3 spawnPos,
            Quaternion spawnRot,
            Transform[] waypoints,
            bool allowSyringe,
            bool requireSyringe,
            GameObject rooftopKeyObj)
        {
            GameObject monsterRoot;
            GameObject monsterPrefab = Resources.Load<GameObject>("Prefabs/ScotomaMonster");
            if (monsterPrefab != null)
            {
                monsterRoot = Instantiate(monsterPrefab, spawnPos, spawnRot);
                monsterRoot.name = "Scotoma_Monster";
                ScotomaMonsterRigBuilder rigBuilder = monsterRoot.GetComponent<ScotomaMonsterRigBuilder>();
                rigBuilder?.EnsureSkinnedMeshBound();
            }
            else
            {
                // 프리팹 누락 시 비상 폴백 (정상 빌드에서는 Prefabs/ScotomaMonster.prefab 사용)
                Debug.LogWarning("[FloorScenarioController] Resources/Prefabs/ScotomaMonster 프리팹을 찾지 못해 비상 스킨드 리그를 동적 구성합니다.");
                monsterRoot = new GameObject("Scotoma_Monster_Fallback");
                monsterRoot.transform.position = spawnPos;
                monsterRoot.transform.rotation = spawnRot;
                CapsuleCollider bodyCol = monsterRoot.AddComponent<CapsuleCollider>();
                bodyCol.center = new Vector3(0.0f, 1.05f, 0.0f);
                bodyCol.radius = 0.38f;
                bodyCol.height = 2.05f;
            }
            runtimeObjects.Add(monsterRoot);

            MonsterAI ai = monsterRoot.GetComponent<MonsterAI>();
            if (ai == null)
            {
                ai = monsterRoot.AddComponent<MonsterAI>();
            }
            var elevator = floorNextAreaElevator != null ? floorNextAreaElevator : FindAnyObjectByType<NextAreaElevator>();
            Bounds? cabin = elevator != null && elevator.TryGetCabinBounds(out Bounds bounds) ? bounds : null;
            ai.ConfigureRuntime(player.transform, gazeDetector, waypoints, allowSyringe, requireSyringe, rooftopKeyObj,
                MonsterState.Patrolling, elevatorCabin: cabin);
            ai.OnPlayerCaught += HandlePlayerCaught;
            ai.OnPlayerInjured += HandlePlayerInjured;
            ai.OnMonsterDefeated += HandleMonsterDefeated;
            return ai;
        }

        private Keycard SpawnRuntimeKeycard(string objectName, Vector3 worldPos, int id, KeycardRole role, Color baseColor, Color emissionColor)
        {
            GameObject cardObj = role == KeycardRole.Rooftop_EscapeKey
                ? ScotomaPropFactory.CreateMechanicalKeyObject(objectName, worldPos, true, runtimePropDisposables)
                : ScotomaPropFactory.CreateSecurityKeycardObject(objectName, worldPos, role, runtimePropDisposables);
            runtimeObjects.Add(cardObj);

            Keycard keycard = cardObj.AddComponent<Keycard>();
            keycard.Configure(id, role, 0.0f);
            return keycard;
        }

        private void BindOrSpawnNecrosisSyringe(string existingObjectName, Vector3 fallbackPosition)
        {
            GameObject existingObj = !string.IsNullOrEmpty(existingObjectName) ? FloorSceneMarkerRegistry.ResolveObject(existingObjectName) : null;
            Vector3 syringePos = existingObj != null ? existingObj.transform.position : fallbackPosition;

            GameObject pickupObj = ScotomaPropFactory.CreateClinicalSyringeObject(
                "Runtime_Necrosis_Syringe_Pickup",
                syringePos,
                existingObj,
                runtimePropDisposables,
                out Light bioGlow);
            runtimeObjects.Add(pickupObj);

            runtimeSyringePickup = pickupObj.AddComponent<NecrosisSyringePickup>();
            runtimeSyringePickup.Configure(bioGlow, 0.0f);
            runtimeSyringePickup.OnSyringeCollected += HandleSyringeCollected;
        }

        private Transform[] CreatePatrolWaypoints(Vector3[] points)
        {
            Transform[] result = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                GameObject wpObj = new GameObject("Runtime_PatrolWP_" + i);
                wpObj.transform.SetParent(transform, false);
                wpObj.transform.position = new Vector3(points[i].x, 0.0f, points[i].z);
                result[i] = wpObj.transform;
            }
            return result;
        }

        private void CreateVisualPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Collider col = part.GetComponent<Collider>();
            if (col != null) Destroy(col);

            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = localRot;
            part.transform.localScale = localScale;

            if (mat != null && part.TryGetComponent<Renderer>(out Renderer r))
            {
                r.sharedMaterial = mat;
            }
        }

        private Material CreateRuntimeLitMaterial(string matName, Color baseColor, Color emissionColor, float smoothness)
        {
            Material mat = new Material(ScotomaPropFactory.ResolveLitShader())
            {
                name = matName
            };
            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emissionColor.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            runtimeMaterials.Add(mat);
            return mat;
        }

        private Light CreateDiegeticLed(string ledName, Vector3 position, Color initialColor)
        {
            GameObject ledObj = new GameObject(ledName);
            ledObj.transform.SetParent(transform, false);
            ledObj.transform.position = position;

            Light led = ledObj.AddComponent<Light>();
            led.type = LightType.Point;
            led.range = 1.15f;
            led.intensity = 1.0f;
            led.color = initialColor;
            led.shadows = LightShadows.None;
            return led;
        }

        private static Vector3 FindMarkerPosition(string objectName, Vector3 fallback)
        {
            return FloorSceneMarkerRegistry.ResolvePosition(objectName, fallback);
        }

        private static Transform FindFirstMarkerTransform(params string[] candidateNames)
        {
            return FloorSceneMarkerRegistry.ResolveFirstTransform(candidateNames);
        }

        private static Keycard FindExistingKeycardByRole(KeycardRole role)
        {
            Keycard[] existing = FindObjectsByType<Keycard>(FindObjectsInactive.Exclude);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].Role == role)
                {
                    return existing[i];
                }
            }
            return null;
        }

        private void TeleportPlayerTo(Vector3 pos, Quaternion rot)
        {
            if (player == null) return;

            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            player.transform.position = pos;
            player.transform.rotation = rot;
            player.SetLookPitch(0.0f);
            player.ResetVerticalVelocity();

            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        private bool IsAimingAtTarget(Vector3 camPos, Vector3 camFwd, Vector3 targetPos, float maxDist, float hitRadius, float minDot)
        {
            Vector3 toTarget = targetPos - camPos;
            float distSqr = toTarget.sqrMagnitude;
            if (distSqr > maxDist * maxDist || distSqr < 0.0025f) return false;

            float alongRay = Vector3.Dot(camFwd, toTarget);
            if (alongRay <= 0.05f || alongRay > maxDist) return false;

            float dist = Mathf.Sqrt(distSqr);
            if (alongRay < dist * minDot) return false;

            float perpDistSqr = distSqr - alongRay * alongRay;
            if (perpDistSqr > hitRadius * hitRadius) return false;

            float occlusionCheckDist = alongRay - hitRadius - 0.15f;
            if (occlusionCheckDist > 0.08f)
            {
                Vector3 rayOrigin = camPos + camFwd * 0.15f;
                if (Physics.Raycast(rayOrigin, camFwd, out RaycastHit hit, occlusionCheckDist, ~0, QueryTriggerInteraction.Ignore))
                {
                    Transform hitTransform = hit.transform;
                    if (player == null || (hitTransform != player.transform && !hitTransform.IsChildOf(player.transform)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        #endregion
    }
}
