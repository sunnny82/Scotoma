using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Scotoma.Audio;
using Scotoma.Interaction;
using Scotoma.Player;
using Scotoma.UI;

namespace Scotoma.Core
{
    /// <summary>
    /// 연구소 건물 전력 및 보안 상태 머신 열거형
    /// </summary>
    public enum FacilityPowerState
    {
        InitialBlackout = 0,         // 시작 상태: 1차 정전 (엘리베이터 불능 / 직원 게이트는 전원 차단으로 개방 상태)
        PowerRestored = 1,           // 지하 발전기 가동 후: 전력 복구 (엘리베이터 가능 / 직원 게이트 보안 잠금 작동)
        SecondBlackout_Emergency = 2 // 4F 정문 출입증으로 1F 정문 개방 시도 시: 2차 정전 및 비상 대피 프로토콜(비상계단 잠금 해제)
    }

    /// <summary>
    /// 1층 로비 및 지하 발전기실 퍼즐·이벤트 통합 제어 컨트롤러.
    /// 원본 맵(.unity 씬 파일)을 전혀 수정하지 않고 런타임에 기존 맵 오브젝트를 탐색·연결하여 동작하며,
    /// 우측 비상계단 문은 배치하지 않고 상태 플래그 및 이벤트만 관리합니다.
    /// </summary>
    public sealed class LobbyPowerAndPuzzleController : MonoBehaviour
    {
        private static readonly Quaternion BasementDoorOpenRotation = Quaternion.Euler(0.0f, 95.0f, 0.0f);

        private static LobbyPowerAndPuzzleController instance;
        public static LobbyPowerAndPuzzleController Instance => instance;

        [Header("Power & Puzzle State (Read-Only)")]
        [SerializeField] private FacilityPowerState currentPowerState = FacilityPowerState.InitialBlackout;
        [SerializeField] private bool isBasementDoorUnlocked = false;
        [SerializeField] private bool hasBasementStairCollapsed = false;
        [SerializeField] private bool isStaffGateLocked = false;
        [SerializeField] private bool isEmergencyStairwellUnlocked = false;
        [SerializeField] private int currentFloor = 1;

        [Header("Keycard & Pass Inventory (Read-Only)")]
        [SerializeField] private bool hasBasementDoorKey = false;     // 1F 상점에서 획득: 지하실 입구 물리 열쇠
        [SerializeField] private bool hasLobby1FKeycard = false;     // 1F 키카드: 직원 게이트 통과 + 2F 엘리베이터 겸용
        [SerializeField] private bool hasFloor2To3FKeycard = false;  // 2F 획득: 3F행 키카드
        [SerializeField] private bool hasFloor3To4FKeycard = false;  // 3F 획득: 4F행 키카드
        [SerializeField] private bool hasMainEntrancePass = false;   // 4F 획득: 1F 정문 출입증
        [SerializeField] private bool hasRooftopEscapeKey = false;   // 4F 괴물 처치 후 획득: 옥상 열쇠

        [Header("Interaction Distances & Coordinates")]
        [SerializeField] private Vector3 receptionKeycardPosition = new Vector3(0.0f, 1.125f, 6.90f);
        [SerializeField] private Vector3 basementDoorKeyPosition = new Vector3(11.75f, 0.96f, 0.95f);
        [SerializeField] private Vector3 basementDoorCenter = new Vector3(-10.15f, 1.15f, 13.90f);
        [SerializeField] private Vector3 staffGateCenter = new Vector3(5.6f, 1.0f, 10.0f);
        [SerializeField] private Vector3 mainEntranceCenter = new Vector3(0.0f, 1.0f, -3.8f);
        [SerializeField] private Vector3 mainEntrancePadCenter = new Vector3(1.92f, 1.24f, -3.65f);
        [SerializeField] private Vector3 generatorRoomCenter = new Vector3(-22.3f, -2.5f, 14.65f);
        [SerializeField] private Vector3 eastEmergencyStairCenter = new Vector3(9.45f, 1.25f, 15.6f);

        private enum LobbyLookTarget
        {
            None = 0,
            BasementEntranceDoor,
            BasementGenerator,
            BasementBreakerPanel,
            StaffGate,
            ElevatorCallButton,
            ElevatorCabinDeparture,
            MainEntrance,
            RearLadderBottom,
            RearLadderTop,
            ReturnVentHatch
        }

        private PlayerController player;
        private Camera cachedPlayerCamera;
        private BasementMapTraversal basementTraversal;
        private NextAreaElevator lobbyElevator;
        private BoxCollider stairLowerRamp;
        private BasementStairCollapseEffect stairCollapseEffect;
        private float basementFloorTopY = -3.45f;
        private bool wasPastStairLanding;
        private Transform emergencyStairEntryHinge;
        private Quaternion emergencyStairEntryClosedRotation;
        private Transform emergencyStairExit;

        private Transform staffGateLeaf;
        private Vector3 staffGateLeafOpenPos;
        private Quaternion staffGateLeafOpenRot;
        private Vector3 staffGateLeafClosedPos;
        private Quaternion staffGateLeafClosedRot;

        private BoxCollider runtimeGateBlocker;
        private Transform runtimeGateBarrierVisual;
        private Material runtimeGateBarrierMaterial;
        private BoxCollider runtimeStairCollapseBlocker;
        private Keycard runtimeLobbyKeycard;
        private Keycard runtimeBasementDoorKey;
        private Transform basementDoorPivot;
        private BoxCollider basementDoorCollider;
        private bool basementDoorAnimating = false;
        private Light mainEntrancePadLedLight;
        private Material mainEntrancePadScreenMat;
        private readonly List<UnityEngine.Object> runtimePropDisposables = new List<UnityEngine.Object>(32);
        private bool gateLeafAnimating = false;
        private Light gateReaderLedLight;
        private Light elevatorCallLedLight;
        private Light generatorStatusLedLight;
        private Light breakerPanelLedLight;
        private Light breakerSparkFlashLight;
        private Light emergencyStairLedLight;
        private Light blackoutReceptionWashLight;
        private Light blackoutBasementGuideLight;
        private Vector3 mainBreakerPanelCenter = new Vector3(-24.47f, -1.85f, 11.11f);
        private float gateLedPulseTimer = 0.0f;
        private float elevatorLedPulseTimer = 0.0f;
        private float breakerGuidePulseTimer = 0.0f;
        private float breakerSparkTimer = 0.0f;
        private float powerRestoreFlickerTimer = 0.0f;
        private bool gateLedLastSuccess = false;
        private bool elevatorLedLastSuccess = false;

        private const string LobbyEntryMonologueLine = "불이 다 꺼졌어... 정문 셔터까지 내려와 있네.";
        private float entryMonologueDelayTimer = -1.0f;
        private bool hasShownEntryMonologue = false;
        private readonly List<Vector3> cachedGeneratorAimCenters = new List<Vector3>(6);

        private readonly List<Light> managedFacilityLights = new List<Light>();
        private readonly List<float> originalLightIntensities = new List<float>();
        private readonly List<Light> emergencyWallLights = new List<Light>();
        private readonly List<Color> originalEmergencyColors = new List<Color>();
        private readonly List<float> originalEmergencyIntensities = new List<float>();
        private readonly List<Light> ductSafetyLights = new List<Light>();
        private readonly List<float> originalDuctIntensities = new List<float>();
        private Light exteriorDuskLight;
        private float originalExteriorDuskIntensity = 0.3f;

        private bool hasSavedRenderSettings = false;
        private Color origAmbientSky;
        private Color origAmbientEquator;
        private Color origAmbientGround;
        private float origAmbientIntensity = 1.0f;
        private float origReflectionIntensity = 1.0f;
        private Color origFogColor;
        private float origFogDensity = 0.018f;

        private const float RestoredLightBoost = 1.18f;

        public int ManagedFacilityLightCount => managedFacilityLights.Count;

        public event Action<FacilityPowerState> OnPowerStateChanged;
        public event Action OnBasementStairCollapsed;
        public event Action OnStaffGateUnlocked;
        public event Action<int> OnFloorChanged;
        public event Action OnEmergencyEvacuationProtocolActivated;

        public FacilityPowerState CurrentPowerState => currentPowerState;
        public bool IsBasementDoorUnlocked => isBasementDoorUnlocked;
        public bool HasBasementDoorKey => hasBasementDoorKey;
        public bool HasBasementStairCollapsed => hasBasementStairCollapsed;
        public bool IsStaffGateLocked => isStaffGateLocked;
        public bool IsEmergencyStairwellUnlocked => isEmergencyStairwellUnlocked;
        public int CurrentFloor => currentFloor;
        public bool HasLobby1FKeycard => hasLobby1FKeycard;
        public bool HasFloor2To3FKeycard => hasFloor2To3FKeycard;
        public bool HasFloor3To4FKeycard => hasFloor3To4FKeycard;
        public bool HasMainEntrancePass => hasMainEntrancePass;
        public bool HasRooftopEscapeKey => hasRooftopEscapeKey;

        /// <summary>
        /// 원본 씬 파일(.unity)을 수정하지 않고, Entrance_Lobby 플레이 시 자동으로 퍼즐 컨트롤러를 부트스트랩합니다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapIfLobbyScene()
        {
            EnsureForActiveScene();
        }

        /// <summary>
        /// 씬 전환으로 Entrance_Lobby에 재진입할 때도 퍼즐 컨트롤러를 자동 부트스트랩합니다.
        /// </summary>
        public static void EnsureForActiveScene()
        {
            if (instance != null) return;
            Scene activeScene = SceneManager.GetActiveScene();

            bool isLobbyStructurePresent = activeScene.name == "Entrance_Lobby" ||
                                           FloorSceneMarkerRegistry.ResolveObject("Lobby_Staff_Checkpoint") != null ||
                                           FloorSceneMarkerRegistry.ResolveObject("Electrical_Hub_16x14m") != null;

            if (!isLobbyStructurePresent) return;

            // The controller and its runtime colliders must unload with the lobby scene.
            GameObject host = new GameObject("Lobby_PowerAndPuzzle_RuntimeController");
            host.AddComponent<LobbyPowerAndPuzzleController>();
        }

        private void Awake()
        {
            if (instance != null && instance != this && instance.gameObject.scene == gameObject.scene)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;

            BindSceneReferences();
            CreateRuntimeHelpersAndKeycard();
            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.OnFloorTransitionCompleted += HandleFloorTransitionCompleted;
            }
            SyncFromFloorTransitionManager();
        }

        private void SyncFromFloorTransitionManager()
        {
            if (FloorTransitionManager.Instance == null)
            {
                ApplyPowerStateToEnvironment(FacilityPowerState.InitialBlackout, true);
                ScotomaAudioManager.Instance?.ResetAudioState();
                ScheduleLobbyEntryMonologue();
                return;
            }

            RunProgressState saved = FloorTransitionManager.Instance.Progress;
            currentFloor = (int)saved.CurrentFloor;
            hasBasementDoorKey = saved.HasBasementDoorKey;
            isBasementDoorUnlocked = saved.IsBasementDoorUnlocked ||
                                     saved.HasBasementStairCollapsed ||
                                     saved.PowerState != FacilityPowerState.InitialBlackout;
            hasLobby1FKeycard = saved.HasLobby1FKeycard;
            hasFloor2To3FKeycard = saved.HasFloor2To3FKeycard;
            hasFloor3To4FKeycard = saved.HasFloor3To4FKeycard;
            hasMainEntrancePass = saved.HasMainEntrancePass;
            hasRooftopEscapeKey = saved.HasRooftopEscapeKey;
            isEmergencyStairwellUnlocked = saved.IsEmergencyStairwellUnlocked;
            SyncEmergencyStairEntry();
            SetBasementDoorOpen(isBasementDoorUnlocked, true);

            if (hasBasementDoorKey && runtimeBasementDoorKey != null)
            {
                runtimeBasementDoorKey.gameObject.SetActive(false);
            }

            if (hasLobby1FKeycard && runtimeLobbyKeycard != null)
            {
                runtimeLobbyKeycard.gameObject.SetActive(false);
            }

            if (saved.HasBasementStairCollapsed)
            {
                ApplyStairCollapse(false);
            }

            ApplyPowerStateToEnvironment(saved.PowerState, true);
            SyncMainEntranceReaderVisuals();

            if (saved.PowerState == FacilityPowerState.PowerRestored && !saved.IsStaffGateUnlockedAfterPower)
            {
                SetStaffGateLocked(true);
            }
            else
            {
                SetStaffGateLocked(false);
            }

            if (emergencyStairLedLight != null)
            {
                emergencyStairLedLight.color = isEmergencyStairwellUnlocked ? new Color(0.15f, 1.0f, 0.35f) : Color.clear;
                emergencyStairLedLight.intensity = isEmergencyStairwellUnlocked ? 1.65f : 0.0f;
            }

            if (ScotomaAudioManager.Instance != null)
            {
                ScotomaAudioManager.Instance.SetFacilityPowerAudioState(
                    saved.PowerState == FacilityPowerState.PowerRestored,
                    saved.PowerState == FacilityPowerState.SecondBlackout_Emergency);
            }

            bool arrivedViaStairwell = FloorTransitionManager.Instance.LastArrivalViaStairwell;
            if (arrivedViaStairwell && player != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(9.15f, 0.05f, 15.60f);
                player.transform.rotation = Quaternion.Euler(0.0f, -90.0f, 0.0f);
                player.SetLookPitch(0.0f);
                player.ResetVerticalVelocity();
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();

                hasShownEntryMonologue = true;
                entryMonologueDelayTimer = -1.0f;
                HUDController.Instance?.ShowMonologue("다시 1층 로비야... 공기가 더 차가워졌어.", 3.4f);
            }
            // 4층에서 정문 출입증을 챙겨 엘리베이터로 1층 로비에 복귀한 경우: 우측 엘리베이터 앞에 배치하고 복귀 독백 출력
            else if (saved.HasMainEntrancePass && player != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(2.0f, 0.05f, 15.0f);
                player.transform.rotation = Quaternion.Euler(0.0f, 180.0f, 0.0f);
                player.SetLookPitch(0.0f);
                player.ResetVerticalVelocity();
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();

                hasShownEntryMonologue = true;
                entryMonologueDelayTimer = -1.0f;
                string returnLine = isEmergencyStairwellUnlocked
                    ? "저쪽 방화문에서 잠금이 풀리는 소리가 났어."
                    : "겨우 1층까지 내려왔어...";
                HUDController.Instance?.ShowMonologue(returnLine, 3.8f);
            }
            else if (saved.HasBasementStairCollapsed && saved.PowerState == FacilityPowerState.InitialBlackout && player != null)
            {
                // B1 진입 후 계단 붕괴 상태로 저장·재접속한 경우 1F 로비 갇힘(Softlock)을 막기 위해 B1 전기실 내부로 안전 스폰
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(-16.2f, basementFloorTopY + 0.08f, 12.1f);
                player.transform.rotation = Quaternion.Euler(0.0f, -90.0f, 0.0f);
                player.SetLookPitch(0.0f);
                player.ResetVerticalVelocity();
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();
                wasPastStairLanding = true;

                hasShownEntryMonologue = true;
                entryMonologueDelayTimer = -1.0f;
            }
            else if (saved.CurrentFloor == FacilityFloor.Lobby1F && saved.PowerState == FacilityPowerState.InitialBlackout)
            {
                ScheduleLobbyEntryMonologue();
            }
        }

        private void ScheduleLobbyEntryMonologue()
        {
            hasShownEntryMonologue = false;
            entryMonologueDelayTimer = 0.75f;
        }

        private void UpdateEntryMonologueTimer()
        {
            if (hasShownEntryMonologue || entryMonologueDelayTimer < 0.0f) return;

            entryMonologueDelayTimer -= Time.unscaledDeltaTime;
            if (entryMonologueDelayTimer <= 0.0f)
            {
                hasShownEntryMonologue = true;
                entryMonologueDelayTimer = -1.0f;
                HUDController.Instance?.ShowMonologue(LobbyEntryMonologueLine, 4.4f);
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.OnFloorTransitionCompleted -= HandleFloorTransitionCompleted;
            }
            for (int i = 0; i < runtimePropDisposables.Count; i++)
            {
                if (runtimePropDisposables[i] != null)
                {
                    Destroy(runtimePropDisposables[i]);
                }
            }
            runtimePropDisposables.Clear();
            runtimeGateBarrierMaterial = null;
            mainEntrancePadScreenMat = null;
            BreakerPuzzleUI.Instance?.ForceCloseAndReset();
            RestoreOriginalSceneState();
        }

        private void Update()
        {
            if (player == null) return;

            UpdateEntryMonologueTimer();
            UpdateGateLeafAnimation();
            UpdateBasementDoorAnimation();
            UpdateDiegeticLedIndicators();
            UpdatePowerRestoreFlicker();

            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame) return;
            if (PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame) return;
            if (BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame) return;
            if (InventoryUI.IsOpen || Time.frameCount == InventoryUI.LastClosedFrame) return;

            if (ScotomaInput.DebugResetPressedThisFrame())
            {
                ResetPuzzleState();
                return;
            }

            CheckBasementStairCollapseTrigger();

            if (!player.CanMove || Cursor.lockState != CursorLockMode.Locked) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            if (ScotomaInput.InteractPressedThisFrame())
            {
                HandlePuzzleInteractions();
            }
        }

        private void BindSceneReferences()
        {
            GameObject lobbyExplorer = FloorSceneMarkerRegistry.ResolveObject("Lobby_Explorer");
            if (lobbyExplorer != null)
            {
                player = lobbyExplorer.GetComponent<PlayerController>();
            }
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }
            if (player != null)
            {
                cachedPlayerCamera = player.GetComponentInChildren<Camera>();
                basementTraversal = player.GetComponent<BasementMapTraversal>();
            }
            if (cachedPlayerCamera == null)
            {
                cachedPlayerCamera = Camera.main;
            }

            lobbyElevator = FindAnyObjectByType<NextAreaElevator>();
            if (lobbyElevator != null)
            {
                if (string.IsNullOrWhiteSpace(lobbyElevator.NextAreaId))
                {
                    lobbyElevator.NextAreaId = "Floor_2_ResearchLab";
                }
                lobbyElevator.BindAccessControl(CanUseElevatorForNextFloor, OnElevatorAccessAttempted);
                lobbyElevator.OnElevatorDeparted += HandleElevatorDeparted;
            }

            // 0. 접수대 상판(Reception_Counter_Top) 실제 경계 기반 1층 키카드 배치 좌표 자동 정합
            GameObject receptionTop = FloorSceneMarkerRegistry.ResolveObject("Reception_Counter_Top");
            if (receptionTop != null && receptionTop.TryGetComponent<Renderer>(out Renderer topRend))
            {
                Bounds b = topRend.bounds;
                receptionKeycardPosition = new Vector3(b.center.x, b.max.y + 0.012f, b.center.z);
            }

            // 0-0. 로비 동쪽 상점 지하실 열쇠 앵커 또는 카운터(Shop_Checkout_Counter) 경계 기반 좌표 자동 정합 (#10)
            GameObject shopKeyAnchor = FloorSceneMarkerRegistry.ResolveObject("Shop_BasementKey_Anchor");
            if (shopKeyAnchor != null)
            {
                basementDoorKeyPosition = shopKeyAnchor.transform.position;
            }
            else
            {
                GameObject shopCounter = FloorSceneMarkerRegistry.ResolveObject("Shop_Checkout_Counter");
                if (shopCounter != null)
                {
                    Renderer[] counterRends = shopCounter.GetComponentsInChildren<Renderer>(true);
                    bool hasCounterBounds = false;
                    Bounds cb = new Bounds();
                    for (int i = 0; i < counterRends.Length; i++)
                    {
                        if (counterRends[i] == null) continue;
                        if (!hasCounterBounds)
                        {
                            cb = counterRends[i].bounds;
                            hasCounterBounds = true;
                        }
                        else
                        {
                            cb.Encapsulate(counterRends[i].bounds);
                        }
                    }
                    if (hasCounterBounds)
                    {
                        float keyX = Mathf.Lerp(cb.min.x, cb.max.x, 0.45f);
                        float keyZ = Mathf.Clamp(cb.center.z + 0.45f, cb.min.z + 0.18f, cb.max.z - 0.18f);

                        GameObject cashRegister = FloorSceneMarkerRegistry.ResolveObject("Shop_Cash_Register");
                        if (cashRegister != null)
                        {
                            Renderer regRend = cashRegister.GetComponentInChildren<Renderer>(true);
                            if (regRend != null)
                            {
                                Vector3 regCenter = regRend.bounds.center;
                                float dx = keyX - regCenter.x;
                                float dz = keyZ - regCenter.z;
                                if (dx * dx + dz * dz < 0.16f)
                                {
                                    keyZ = Mathf.Clamp(cb.center.z - 0.48f, cb.min.z + 0.18f, cb.max.z - 0.18f);
                                }
                            }
                        }

                        basementDoorKeyPosition = new Vector3(keyX, cb.max.y + 0.008f, keyZ);
                    }
                }
            }

            // 0-1. 지하 주분전반(Electrical_Main_Distribution) 및 비상 발전기 실제 경계 기반 중심 좌표 자동 정합
            GameObject mainBreakerObj = FloorSceneMarkerRegistry.ResolveObject("Electrical_Main_Distribution");
            if (mainBreakerObj != null)
            {
                Renderer[] panelRends = mainBreakerObj.GetComponentsInChildren<Renderer>(true);
                bool hasBounds = false;
                Bounds combined = new Bounds();
                for (int i = 0; i < panelRends.Length; i++)
                {
                    if (panelRends[i] == null) continue;
                    if (!hasBounds)
                    {
                        combined = panelRends[i].bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(panelRends[i].bounds);
                    }
                }
                if (hasBounds)
                {
                    mainBreakerPanelCenter = combined.center;
                }
            }

            cachedGeneratorAimCenters.Clear();
            GameObject electricalHub = FloorSceneMarkerRegistry.ResolveObject("Electrical_Hub_16x14m");
            if (electricalHub != null)
            {
                Transform hubTf = electricalHub.transform;
                for (int i = 0; i < hubTf.childCount; i++)
                {
                    Transform child = hubTf.GetChild(i);
                    if (child == null || !child.gameObject.activeInHierarchy) continue;
                    string cn = child.name;
                    if (cn.IndexOf("Generator", StringComparison.OrdinalIgnoreCase) < 0 &&
                        cn.IndexOf("EN2500", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    Renderer[] rends = child.GetComponentsInChildren<Renderer>(false);
                    if (rends != null && rends.Length > 0)
                    {
                        Bounds gb = rends[0].bounds;
                        for (int r = 1; r < rends.Length; r++)
                        {
                            if (rends[r] != null) gb.Encapsulate(rends[r].bounds);
                        }
                        cachedGeneratorAimCenters.Add(gb.center);
                    }
                }
            }

            GameObject emergencyStairwell = FloorSceneMarkerRegistry.ResolveObject("Lobby_Emergency_Stairwell");
            if (emergencyStairwell != null)
            {
                emergencyStairEntryHinge = emergencyStairwell.transform.Find("Entry_Door_Hinge");
                if (emergencyStairEntryHinge != null)
                    emergencyStairEntryClosedRotation = emergencyStairEntryHinge.localRotation;

                emergencyStairExit = emergencyStairwell.transform.Find("Upper_Stair_Exit_Interact");
                if (emergencyStairExit != null)
                    eastEmergencyStairCenter = emergencyStairExit.position;
            }

            // 1. 지하 철계단 하부의 이동 경사로와 붕괴 연출 연결
            GameObject stairsRoot = FloorSceneMarkerRegistry.ResolveObject("Lobby_Basement_Stairs");
            if (stairsRoot != null)
            {
                Transform stairs = stairsRoot.transform;
                Transform flight = stairs.Find("Steel_Stair_Lower_Flight");
                stairLowerRamp = stairs.Find("Stair_Lower_Walk_Ramp")?.GetComponent<BoxCollider>();
                Collider floor = stairs.Find("Stairwell_Basement_Floor")?.GetComponent<Collider>();
                if (floor != null)
                {
                    basementFloorTopY = floor.bounds.max.y;
                }
                if (flight != null && stairLowerRamp != null && floor != null)
                {
                    stairCollapseEffect = gameObject.AddComponent<BasementStairCollapseEffect>();
                    stairCollapseEffect.Initialize(flight, stairLowerRamp, stairs, floor.bounds.max.y);
                }
            }

            // 2. 직원 출입 게이트 문짝 캐싱
            GameObject checkpointRoot = FloorSceneMarkerRegistry.ResolveObject("Lobby_Staff_Checkpoint");
            if (checkpointRoot != null)
            {
                staffGateLeaf = checkpointRoot.transform.Find("Gate_Leaf_Open");
                if (staffGateLeaf != null)
                {
                    staffGateLeafOpenPos = staffGateLeaf.position;
                    staffGateLeafOpenRot = staffGateLeaf.rotation;

                    // 닫힌 상태: 통로(X=5.6, Z=10)를 가로막도록 회전 및 위치 계산
                    staffGateLeafClosedPos = new Vector3(5.6f, staffGateLeafOpenPos.y, 10.0f);
                    staffGateLeafClosedRot = staffGateLeafOpenRot * Quaternion.Euler(0.0f, -90.0f, 0.0f);
                }
            }

            // 3. 정전/전력 복구 연출 대상 조명 및 전역 환경광(RenderSettings) 전수 캐싱
            if (!hasSavedRenderSettings)
            {
                origAmbientSky = RenderSettings.ambientSkyColor;
                origAmbientEquator = RenderSettings.ambientEquatorColor;
                origAmbientGround = RenderSettings.ambientGroundColor;
                origAmbientIntensity = RenderSettings.ambientIntensity;
                origReflectionIntensity = RenderSettings.reflectionIntensity;
                origFogColor = RenderSettings.fogColor;
                origFogDensity = RenderSettings.fogDensity;
                hasSavedRenderSettings = true;
            }

            managedFacilityLights.Clear();
            originalLightIntensities.Clear();
            emergencyWallLights.Clear();
            originalEmergencyColors.Clear();
            originalEmergencyIntensities.Clear();
            ductSafetyLights.Clear();
            originalDuctIntensities.Clear();
            exteriorDuskLight = null;

            Light[] allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l == null) continue;
                string n = l.name;

                if (l.type == LightType.Directional)
                {
                    if (exteriorDuskLight == null)
                    {
                        exteriorDuskLight = l;
                        originalExteriorDuskIntensity = l.intensity;
                    }
                    continue;
                }

                // 런타임 생성 LED·단서 반짝임·손전등·고장 스파크는 시설 일반 조명 제어에서 제외
                if (n.StartsWith("Runtime_", StringComparison.Ordinal) ||
                    n.StartsWith("Flashlight_", StringComparison.Ordinal) ||
                    n == "Unread_Clue_Glint" ||
                    n == "Prop_SubtleGlint" ||
                    n == "MainEntrance_Reader_LED" ||
                    n.Contains("Electrical_Fault"))
                {
                    continue;
                }

                // 대기실 벽부 비상등: 정전 시 어두운 적주황 비상등으로 전환
                if (n == "Waiting_Wall_Light")
                {
                    emergencyWallLights.Add(l);
                    originalEmergencyColors.Add(l.color);
                    originalEmergencyIntensities.Add(l.intensity);
                    continue;
                }

                // 천장 복귀 환풍구 내부 미세 안전등: 정전 시 극저조도로 유지
                if (n.StartsWith("Return_Duct_", StringComparison.Ordinal) ||
                    n.StartsWith("Rear_Duct_", StringComparison.Ordinal))
                {
                    ductSafetyLights.Add(l);
                    originalDuctIntensities.Add(l.intensity);
                    continue;
                }

                // 나머지 모든 로비·상점·계단·지하 미로·전기실·승강기·비상계단 광원 전수 제어 (기존 누락 35개 포함)
                managedFacilityLights.Add(l);
                originalLightIntensities.Add(l.intensity);
            }
        }

        private Vector3 ResolveBasementKeySpawnPosition()
        {
            const int candidateCount = 5;
            FloorTransitionManager manager = FloorTransitionManager.Instance;
            int selected = manager != null
                ? manager.ResolveBasementKeySpawnIndex(candidateCount)
                : UnityEngine.Random.Range(0, candidateCount);
            if (selected <= 0) return basementDoorKeyPosition;

            GameObject marker = FloorSceneMarkerRegistry.ResolveObject($"Shop_BasementKey_Anchor_{selected + 1:00}");
            return marker != null ? marker.transform.position : basementDoorKeyPosition;
        }

        private void CreateRuntimeHelpersAndKeycard()
        {
            // 1. 직원 게이트 잠금 시 통로(X=5.6, Z=10, 폭 1.2m)를 물리적·시각적으로 막는 런타임 보안 차단바
            // (원본 Gate_Leaf_Open은 Static Batching 플래그가 켜져 있어 런타임 이동 시 시각 메시가 고정되므로,
            //  씬 파일을 수정하지 않고 별도 동적 차단바를 생성해 투명 벽 현상을 방지)
            GameObject gateBlockerObj = new GameObject("Runtime_StaffGate_LockCollider");
            gateBlockerObj.transform.SetParent(transform, false);
            gateBlockerObj.transform.position = new Vector3(5.6f, 1.1f, 10.0f);
            runtimeGateBlocker = gateBlockerObj.AddComponent<BoxCollider>();
            runtimeGateBlocker.size = new Vector3(1.25f, 2.2f, 0.32f);
            runtimeGateBlocker.enabled = false;

            runtimeGateBarrierVisual = ScotomaPropFactory.CreateIndustrialGateBarrier(
                transform,
                new Vector3(5.6f, 0.92f, 10.0f),
                runtimePropDisposables,
                out runtimeGateBarrierMaterial);

            // 2. 지하 계단 붕괴 시 계단 역진입을 막는 런타임 콜라이더
            GameObject stairBlockerObj = new GameObject("Runtime_CollapsedStair_Collider");
            stairBlockerObj.transform.SetParent(transform, false);
            stairBlockerObj.transform.position = new Vector3(-13.25f, -2.1f, 12.1f);
            runtimeStairCollapseBlocker = stairBlockerObj.AddComponent<BoxCollider>();
            runtimeStairCollapseBlocker.size = new Vector3(1.8f, 2.4f, 2.4f);
            runtimeStairCollapseBlocker.enabled = false;

            // 2-1. 1층 정문 우측 생체·카드 출입 패드 스탠드 바인딩 (씬 영구 배치 프리팹 우선, 미배치 시 런타임 폴백, #5)
            GameObject sceneReaderPad = FloorSceneMarkerRegistry.ResolveObject("MainEntrance_CardReaderPad");
            if (sceneReaderPad != null)
            {
                mainEntrancePadLedLight = sceneReaderPad.GetComponentInChildren<Light>(true);
                Transform screenTf = sceneReaderPad.transform.Find("BiometricScreen");
                Transform ledBarTf = sceneReaderPad.transform.Find("StatusLedBar");
                if (screenTf != null && screenTf.TryGetComponent<Renderer>(out Renderer screenRend) && screenRend.sharedMaterial != null)
                {
                    mainEntrancePadScreenMat = new Material(screenRend.sharedMaterial);
                    runtimePropDisposables.Add(mainEntrancePadScreenMat);
                    screenRend.sharedMaterial = mainEntrancePadScreenMat;
                    if (ledBarTf != null && ledBarTf.TryGetComponent<Renderer>(out Renderer barRend))
                    {
                        barRend.sharedMaterial = mainEntrancePadScreenMat;
                    }
                }
                mainEntrancePadCenter = sceneReaderPad.transform.position + new Vector3(0.0f, 1.24f, 0.07f);
            }
            else
            {
                ScotomaPropFactory.CreateMainEntranceReaderPad(
                    transform,
                    new Vector3(1.92f, 0.0f, -3.72f),
                    Quaternion.identity,
                    runtimePropDisposables,
                    out mainEntrancePadLedLight,
                    out mainEntrancePadScreenMat);
            }

            // 2-2. 로비 서쪽 지하실 입구 잠금 철문 바인딩 (씬 영구 배치 프리팹 우선, 미배치 시 런타임 폴백, #10)
            GameObject sceneBasementDoor = FloorSceneMarkerRegistry.ResolveObject("Basement_Entrance_Door");
            if (sceneBasementDoor != null)
            {
                basementDoorPivot = sceneBasementDoor.transform;
                Transform leafTf = sceneBasementDoor.transform.Find("SteelDoorLeaf");
                basementDoorCollider = leafTf != null
                    ? leafTf.GetComponent<BoxCollider>()
                    : sceneBasementDoor.GetComponentInChildren<BoxCollider>(true);
                if (leafTf != null && leafTf.TryGetComponent<Renderer>(out Renderer leafRend))
                {
                    basementDoorCenter = leafRend.bounds.center;
                }
            }
            else
            {
                ScotomaPropFactory.CreateBasementLockedDoor(
                    transform,
                    new Vector3(-10.15f, 0.0f, 13.32f),
                    runtimePropDisposables,
                    out basementDoorPivot,
                    out basementDoorCollider);
            }

            // 3. 다이에제틱 단말기 LED 표시등 및 1차 정전 시인성 유도등
            gateReaderLedLight = CreateDiegeticLed("Runtime_GateReader_LED", new Vector3(5.05f, 1.08f, 9.72f), Color.clear);
            Vector3 elevLedPos = lobbyElevator != null && lobbyElevator.CallButton != null
                ? lobbyElevator.CallButton.position + new Vector3(0.0f, 0.08f, -0.06f)
                : new Vector3(2.95f, 1.25f, 15.72f);
            elevatorCallLedLight = CreateDiegeticLed("Runtime_ElevatorCall_LED", elevLedPos, new Color(1.0f, 0.15f, 0.1f));
            generatorStatusLedLight = CreateDiegeticLed("Runtime_Generator_LED", new Vector3(-22.3f, -1.95f, 14.65f), new Color(1.0f, 0.2f, 0.1f));
            breakerPanelLedLight = CreateDiegeticLed("Runtime_BreakerPanel_LED", mainBreakerPanelCenter + new Vector3(0.32f, 0.18f, 0.0f), new Color(1.0f, 0.22f, 0.12f));
            breakerPanelLedLight.range = 1.65f;
            breakerPanelLedLight.intensity = 1.35f;
            breakerSparkFlashLight = CreateDiegeticLed("Runtime_BreakerPanel_SparkLight", mainBreakerPanelCenter + new Vector3(0.38f, 0.05f, 0.0f), Color.clear);
            breakerSparkFlashLight.range = 3.2f;
            breakerSparkFlashLight.intensity = 0.0f;
            Vector3 indicatorOffset = emergencyStairExit != null ? Vector3.right : Vector3.left;
            emergencyStairLedLight = CreateDiegeticLed("Runtime_EastEmergencyStair_LED", eastEmergencyStairCenter + (indicatorOffset + Vector3.up) * 0.15f, Color.clear);

            // 1차 정전 중 접수대 상판(1F 키카드·단서 메모)과 서쪽 지하 계단 방향을 은은하게 유도하는 비상 간접등
            blackoutReceptionWashLight = CreateDiegeticLed("Runtime_Blackout_ReceptionWash", new Vector3(-0.15f, 1.85f, 6.45f), new Color(0.85f, 0.90f, 0.95f));
            blackoutReceptionWashLight.range = 3.4f;
            blackoutReceptionWashLight.intensity = 0.65f;

            blackoutBasementGuideLight = CreateDiegeticLed("Runtime_Blackout_BasementGuide", new Vector3(-9.5f, 2.15f, 14.2f), new Color(1.0f, 0.42f, 0.14f));
            blackoutBasementGuideLight.range = 5.5f;
            blackoutBasementGuideLight.intensity = 1.15f;

            // 4. 1층 로비 키카드 (역할별 중복 검사로 이중 스폰 차단 — PlayerInteractor + Keycard 단일 감지 경로)
            Keycard existingLobbyKeycard = FindExistingKeycardByRole(KeycardRole.Lobby1F_GateAndElevator2F);
            if (existingLobbyKeycard == null)
            {
                GameObject cardObj = ScotomaPropFactory.CreateSecurityKeycardObject(
                    "Keycard_1F_LobbyAndElevator",
                    receptionKeycardPosition,
                    KeycardRole.Lobby1F_GateAndElevator2F,
                    runtimePropDisposables);
                cardObj.transform.SetParent(transform, true);

                runtimeLobbyKeycard = cardObj.AddComponent<Keycard>();
                runtimeLobbyKeycard.Configure(1, KeycardRole.Lobby1F_GateAndElevator2F, 0.0f);
            }
            else
            {
                runtimeLobbyKeycard = existingLobbyKeycard;
            }

            // 5. 로비 동쪽 편의점에서 선택된 위치에 지하실 물리 열쇠 배치 (역할별 중복 검사)
            Keycard existingBasementKey = FindExistingKeycardByRole(KeycardRole.Lobby1F_BasementDoorKey);
            if (existingBasementKey == null)
            {
                GameObject basementKeyObj = ScotomaPropFactory.CreateMechanicalKeyObject(
                    "Keycard_1F_BasementDoorKey",
                    ResolveBasementKeySpawnPosition(),
                    false,
                    runtimePropDisposables);
                basementKeyObj.transform.SetParent(transform, true);
                runtimeBasementDoorKey = basementKeyObj.AddComponent<Keycard>();
                runtimeBasementDoorKey.Configure(6, KeycardRole.Lobby1F_BasementDoorKey, 0.0f);
            }
            else
            {
                runtimeBasementDoorKey = existingBasementKey;
            }
        }

        private static Keycard FindExistingKeycardByRole(KeycardRole role)
        {
            Keycard[] existing = FindObjectsByType<Keycard>(FindObjectsInactive.Include);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].Role == role)
                {
                    return existing[i];
                }
            }
            return null;
        }

        private Light CreateDiegeticLed(string name, Vector3 position, Color initialColor)
        {
            GameObject ledObj = new GameObject(name);
            ledObj.transform.SetParent(transform, false);
            ledObj.transform.position = position;

            Light led = ledObj.AddComponent<Light>();
            led.type = LightType.Point;
            led.range = 0.85f;
            led.intensity = initialColor.a > 0.01f ? 1.2f : 0.0f;
            led.color = initialColor;
            led.shadows = LightShadows.None;
            return led;
        }

        /// <summary>
        /// 지하 철계단 하강 후 지하 발전기실 진입 시 계단이 붕괴되어 퇴로를 차단합니다.
        /// </summary>
        private void CheckBasementStairCollapseTrigger()
        {
            if (hasBasementStairCollapsed || player == null) return;

            Vector3 position = player.transform.position;
            stairCollapseEffect?.WarnOnDescent(position);
            bool passedLanding = HasClearedBasementStairs(position);
            if (passedLanding && !wasPastStairLanding) TriggerStairCollapse();
            wasPastStairLanding = passedLanding;
        }

        private static bool HasClearedBasementStairs(Vector3 position)
        {
            // 지하층 문틀 안쪽까지 지나야 경사로가 사라져도 플레이어가 끼지 않는다.
            return position.x <= -14.55f && position.y <= -2.8f;
        }

        public void TriggerStairCollapse()
        {
            ApplyStairCollapse(true);
        }

        private void ApplyStairCollapse(bool animate)
        {
            if (hasBasementStairCollapsed) return;
            hasBasementStairCollapsed = true;

            if (stairLowerRamp != null)
            {
                stairLowerRamp.gameObject.SetActive(false);
            }

            if (runtimeStairCollapseBlocker != null)
            {
                runtimeStairCollapseBlocker.enabled = true;
            }

            stairCollapseEffect?.Collapse(animate);
            if (!animate) return;

            HUDController.Instance?.ShowMonologue("계단이 주저앉았어...! 방금 내려온 길이 끊겼잖아.", 4.4f, true);
            FloorTransitionManager.Instance?.RecordBasementStairCollapsed();
            OnBasementStairCollapsed?.Invoke();
        }

        private Camera ResolvePlayerCamera()
        {
            if (cachedPlayerCamera != null) return cachedPlayerCamera;
            if (player != null)
            {
                cachedPlayerCamera = player.GetComponentInChildren<Camera>();
                basementTraversal = player.GetComponent<BasementMapTraversal>();
            }
            if (cachedPlayerCamera == null)
            {
                cachedPlayerCamera = Camera.main;
            }
            return cachedPlayerCamera;
        }

        private void HandlePuzzleInteractions()
        {
            // 조준점(Reticle)이 실제로 포착한 대상과 E키 상호작용 대상을 100% 일치시킴
            // (키카드·지하실 열쇠·비상계단 층 방화문은 PlayerInteractor + IInteractable 단일 경로로 처리)
            LobbyLookTarget target = EvaluateLookTargetInternal(ResolvePlayerCamera(), out _);
            switch (target)
            {
                case LobbyLookTarget.BasementEntranceDoor:
                    if (!isBasementDoorUnlocked)
                    {
                        TryUnlockBasementEntranceDoor();
                    }
                    break;

                case LobbyLookTarget.BasementGenerator:
                    if (currentPowerState == FacilityPowerState.InitialBlackout)
                    {
                        NotifyGeneratorRequiresBreakerPuzzle();
                    }
                    break;

                case LobbyLookTarget.BasementBreakerPanel:
                    if (currentPowerState == FacilityPowerState.InitialBlackout)
                    {
                        OpenBasementBreakerPuzzle();
                    }
                    break;

                case LobbyLookTarget.StaffGate:
                    if (isStaffGateLocked)
                    {
                        TryUnlockStaffGateWithKeycard();
                    }
                    break;

                case LobbyLookTarget.MainEntrance:
                    if (hasMainEntrancePass && currentPowerState != FacilityPowerState.SecondBlackout_Emergency)
                    {
                        TriggerSecondBlackoutAndEmergencyProtocol();
                    }
                    else if (currentPowerState == FacilityPowerState.SecondBlackout_Emergency)
                    {
                        ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, mainEntranceCenter, 0.85f, 16.0f, 0.94f, 1.00f);
                        HUDController.Instance?.ShowMonologue("완전히 봉쇄됐어... 셔터가 꿈쩍도 안 해.", 4.0f);
                    }
                    else
                    {
                        ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, mainEntranceCenter, 0.85f, 16.0f, 0.94f, 1.00f);
                        HUDController.Instance?.ShowMonologue("두꺼운 철제 셔터가 굳게 내려와 있어.", 4.0f);
                    }
                    break;
            }
        }

        /// <summary>
        /// 1차 정전 상태에서 발전기 본체를 직접 조작 시도할 때 주분전반 차단기 퍼즐로 자연스럽게 시선을 유도합니다.
        /// </summary>
        private void NotifyGeneratorRequiresBreakerPuzzle()
        {
            breakerGuidePulseTimer = 2.4f;
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, generatorRoomCenter, 0.78f, 18.0f, 0.94f, 1.02f);
            HUDController.Instance?.ShowMonologue("발전기가 미동도 안 해. 전류가 아예 안 흐르는 것 같아.", 3.8f);
        }

        /// <summary>
        /// 지하 1층 대형 주분전반(Electrical_Main_Distribution) 스위치 부하 밸런싱 퍼즐 UI를 엽니다.
        /// </summary>
        public void OpenBasementBreakerPuzzle()
        {
            if (currentPowerState != FacilityPowerState.InitialBlackout) return;

            BreakerPuzzleUI puzzleUi = BreakerPuzzleUI.EnsureInstance();
            if (puzzleUi == null) return;

            puzzleUi.OpenPuzzle(
                BreakerPuzzleConfig.CreateBasementMainPreset(),
                mainBreakerPanelCenter,
                HandleBreakerPuzzleStateChanged,
                HandleBreakerPuzzleOverloadTripped,
                HandleBreakerPuzzleSolved);
        }

        private void HandleBreakerPuzzleStateChanged(int currentLoadKw, bool isOverloaded)
        {
            if (breakerPanelLedLight == null) return;

            if (isOverloaded)
            {
                breakerPanelLedLight.color = new Color(1.0f, 0.14f, 0.10f);
                breakerPanelLedLight.intensity = 2.4f;
            }
            else if (currentLoadKw > 0)
            {
                breakerPanelLedLight.color = new Color(1.0f, 0.62f, 0.14f);
                breakerPanelLedLight.intensity = 1.65f;
            }
            else
            {
                breakerPanelLedLight.color = new Color(1.0f, 0.22f, 0.12f);
                breakerPanelLedLight.intensity = 1.35f;
            }
        }

        private void HandleBreakerPuzzleOverloadTripped(int peakLoadKw)
        {
            breakerSparkTimer = 0.65f;
            if (player != null)
            {
                player.TriggerFirstEncounterZoom(0.28f);
            }
            HUDController.Instance?.ShowMonologue("불꽃이 튀면서 떨어졌어... 부하를 못 버티는 모양이야.", 4.0f);
        }

        private void HandleBreakerPuzzleSolved()
        {
            if (currentPowerState != FacilityPowerState.InitialBlackout) return;

            RestoreBasementPower();
            powerRestoreFlickerTimer = 1.15f;
            HUDController.Instance?.ShowMonologue("전기가 돌아왔어. 형광등 소리가 귀에 거슬릴 정도네.", 4.0f);
        }

        /// <summary>
        /// 지하 발전기를 가동하여 건물 전력을 복구합니다.
        /// 엘리베이터가 작동 가능 상태로 전환되며, 동시에 1층 직원 게이트 보안 잠금이 작동합니다.
        /// </summary>
        public void RestoreBasementPower()
        {
            if (currentPowerState == FacilityPowerState.PowerRestored) return;

            ApplyPowerStateToEnvironment(FacilityPowerState.PowerRestored, false);
            FloorTransitionManager.Instance?.RecordPowerState(FacilityPowerState.PowerRestored);

            // 전력 복구 시 직원 게이트 보안 잠금이 가동되어 닫힘 (환풍구로 로비 앞쪽에 복귀한 뒤 1층 키카드로 열어야 함)
            SetStaffGateLocked(true);

            if (generatorStatusLedLight != null)
            {
                generatorStatusLedLight.color = new Color(0.15f, 1.0f, 0.3f);
                generatorStatusLedLight.intensity = 1.6f;
            }

            if (breakerPanelLedLight != null)
            {
                breakerPanelLedLight.color = new Color(0.15f, 1.0f, 0.35f);
                breakerPanelLedLight.intensity = 1.65f;
            }

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.GeneratorStartup, generatorRoomCenter, 1.0f, 28.0f, 0.98f, 1.02f);
            ScotomaAudioManager.Instance?.SetFacilityPowerAudioState(true, false);
        }

        /// <summary>
        /// 1층 키카드를 사용하여 잠긴 직원 출입 게이트를 통과 가능 상태로 해제합니다.
        /// </summary>
        public bool TryUnlockStaffGateWithKeycard()
        {
            if (!isStaffGateLocked) return true;

            if (!hasLobby1FKeycard)
            {
                // 키카드 미보유: 단말기 LED 붉은색 경고 점멸 및 경고음
                gateLedLastSuccess = false;
                gateLedPulseTimer = 1.2f;
                ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, staffGateCenter, 0.85f, 14.0f, 0.98f, 1.02f);
                HUDController.Instance?.ShowMonologue("전원이 들어오자마자 차단바가 내려왔어.", 3.8f);
                return false;
            }

            // 1층 키카드 보유: 단말기 LED 초록색 점등, 승인음 및 게이트 개방
            gateLedLastSuccess = true;
            gateLedPulseTimer = 1.8f;
            SetStaffGateLocked(false);
            FloorTransitionManager.Instance?.RecordStaffGateUnlocked();
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, staffGateCenter, 0.85f, 14.0f, 0.98f, 1.02f);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.DoorSlide, staffGateCenter, 0.72f, 16.0f, 0.96f, 1.04f);
            HUDController.Instance?.ShowMonologue("차단바가 풀렸어.", 3.0f);
            OnStaffGateUnlocked?.Invoke();
            return true;
        }

        private void SetStaffGateLocked(bool locked)
        {
            isStaffGateLocked = locked;
            gateLeafAnimating = true;
            if (runtimeGateBlocker != null)
            {
                runtimeGateBlocker.enabled = locked;
            }

            if (runtimeGateBarrierVisual != null)
            {
                if (locked)
                {
                    runtimeGateBarrierVisual.gameObject.SetActive(true);
                }
                if (runtimeGateBarrierMaterial != null)
                {
                    runtimeGateBarrierMaterial.SetColor("_EmissionColor", locked
                        ? new Color(0.95f, 0.12f, 0.08f)
                        : new Color(0.15f, 0.95f, 0.35f));
                }
            }

            if (gateReaderLedLight != null)
            {
                if (currentPowerState == FacilityPowerState.InitialBlackout)
                {
                    gateReaderLedLight.intensity = 0.0f;
                }
                else
                {
                    gateReaderLedLight.color = locked ? new Color(1.0f, 0.2f, 0.1f) : new Color(0.15f, 1.0f, 0.35f);
                    gateReaderLedLight.intensity = 1.35f;
                }
            }
        }

        private void UpdateGateLeafAnimation()
        {
            if (!gateLeafAnimating) return;

            bool barrierDone = true;
            if (runtimeGateBarrierVisual != null)
            {
                float targetWidth = isStaffGateLocked ? 1.22f : 0.01f;
                Vector3 curScale = runtimeGateBarrierVisual.localScale;
                float nextWidth = Mathf.Lerp(curScale.x, targetWidth, Time.deltaTime * 9.0f);
                if (Mathf.Abs(nextWidth - targetWidth) < 0.01f)
                {
                    runtimeGateBarrierVisual.localScale = new Vector3(targetWidth, curScale.y, curScale.z);
                    if (!isStaffGateLocked)
                    {
                        runtimeGateBarrierVisual.gameObject.SetActive(false);
                    }
                }
                else
                {
                    runtimeGateBarrierVisual.localScale = new Vector3(nextWidth, curScale.y, curScale.z);
                    barrierDone = false;
                }
            }

            bool leafDone = true;
            if (staffGateLeaf != null && !staffGateLeaf.gameObject.isStatic)
            {
                Vector3 targetPos = isStaffGateLocked ? staffGateLeafClosedPos : staffGateLeafOpenPos;
                Quaternion targetRot = isStaffGateLocked ? staffGateLeafClosedRot : staffGateLeafOpenRot;

                Vector3 nextPos = Vector3.Lerp(staffGateLeaf.position, targetPos, Time.deltaTime * 7.5f);
                Quaternion nextRot = Quaternion.Slerp(staffGateLeaf.rotation, targetRot, Time.deltaTime * 7.5f);

                if ((nextPos - targetPos).sqrMagnitude < 0.00001f && Quaternion.Angle(nextRot, targetRot) < 0.05f)
                {
                    staffGateLeaf.position = targetPos;
                    staffGateLeaf.rotation = targetRot;
                }
                else
                {
                    staffGateLeaf.position = nextPos;
                    staffGateLeaf.rotation = nextRot;
                    leafDone = false;
                }
            }

            if (barrierDone && leafDone)
            {
                gateLeafAnimating = false;
            }
        }

        public bool TryUnlockBasementEntranceDoor()
        {
            if (isBasementDoorUnlocked) return true;

            if (!hasBasementDoorKey)
            {
                ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, basementDoorCenter, 0.85f, 14.0f, 0.92f, 1.00f);
                HUDController.Instance?.ShowMonologue(
                    "굵은 자물쇠가 걸려 있어. 꼼짝도 안 하네.",
                    3.8f);
                return false;
            }

            isBasementDoorUnlocked = true;
            SetBasementDoorOpen(true, false);
            PlayerViewmodelController.ActiveInstance?.PlayKeyUnlockAnimation(false);
            FloorTransitionManager.Instance?.RecordBasementDoorUnlocked();
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, basementDoorCenter, 0.85f, 16.0f, 0.96f, 1.02f);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.DoorSlide, basementDoorCenter, 0.82f, 18.0f, 0.88f, 0.96f);
            HUDController.Instance?.ShowMonologue("녹슨 경첩 소리가... 꽤 깊어 보이는데.", 3.6f);
            return true;
        }

        private void SetBasementDoorOpen(bool open, bool immediate)
        {
            if (basementDoorPivot == null) return;

            if (immediate)
            {
                basementDoorPivot.localRotation = open ? BasementDoorOpenRotation : Quaternion.identity;
                basementDoorAnimating = false;
            }
            else
            {
                basementDoorAnimating = true;
            }

            // 문짝이 회전하는 동안에는 출입구에 서 있는 플레이어와 충돌하지 않게 한다.
            if (basementDoorCollider != null)
            {
                basementDoorCollider.enabled = immediate;
            }
        }

        private void UpdateBasementDoorAnimation()
        {
            if (!basementDoorAnimating || basementDoorPivot == null) return;

            Quaternion target = isBasementDoorUnlocked ? BasementDoorOpenRotation : Quaternion.identity;
            basementDoorPivot.localRotation = Quaternion.Slerp(basementDoorPivot.localRotation, target, Time.deltaTime * 6.5f);
            if (Quaternion.Angle(basementDoorPivot.localRotation, target) < 0.25f)
            {
                SetBasementDoorOpen(isBasementDoorUnlocked, true);
            }
        }

        private void SyncMainEntranceReaderVisuals()
        {
            if (mainEntrancePadLedLight == null && mainEntrancePadScreenMat == null) return;

            Color ledColor;
            Color screenEmission;
            float ledIntensity;

            if (currentPowerState == FacilityPowerState.SecondBlackout_Emergency)
            {
                ledColor = new Color(1.0f, 0.12f, 0.08f);
                screenEmission = new Color(0.85f, 0.08f, 0.06f);
                ledIntensity = 1.65f;
            }
            else if (hasMainEntrancePass)
            {
                ledColor = new Color(0.18f, 0.95f, 0.42f);
                screenEmission = new Color(0.10f, 0.55f, 0.26f);
                ledIntensity = 1.45f;
            }
            else if (currentPowerState == FacilityPowerState.PowerRestored)
            {
                ledColor = new Color(0.95f, 0.52f, 0.14f);
                screenEmission = new Color(0.55f, 0.28f, 0.08f);
                ledIntensity = 1.15f;
            }
            else
            {
                ledColor = new Color(0.85f, 0.16f, 0.12f);
                screenEmission = new Color(0.42f, 0.08f, 0.06f);
                ledIntensity = 0.85f;
            }

            if (mainEntrancePadLedLight != null)
            {
                mainEntrancePadLedLight.color = ledColor;
                mainEntrancePadLedLight.intensity = ledIntensity;
            }
            if (mainEntrancePadScreenMat != null)
            {
                mainEntrancePadScreenMat.SetColor("_EmissionColor", screenEmission);
            }
        }

        private void UpdateDiegeticLedIndicators()
        {
            if (gateLedPulseTimer > 0.0f)
            {
                gateLedPulseTimer = Mathf.Max(0.0f, gateLedPulseTimer - Time.deltaTime);
                if (gateReaderLedLight != null)
                {
                    if (gateLedLastSuccess)
                    {
                        gateReaderLedLight.color = new Color(0.15f, 1.0f, 0.35f);
                        gateReaderLedLight.intensity = 1.8f;
                    }
                    else
                    {
                        float blink = Mathf.PingPong(Time.time * 12.0f, 1.0f);
                        gateReaderLedLight.color = new Color(1.0f, 0.1f, 0.1f);
                        gateReaderLedLight.intensity = blink * 2.0f;
                    }
                }
            }

            if (elevatorLedPulseTimer > 0.0f)
            {
                elevatorLedPulseTimer = Mathf.Max(0.0f, elevatorLedPulseTimer - Time.deltaTime);
                if (elevatorCallLedLight != null)
                {
                    if (elevatorLedLastSuccess)
                    {
                        elevatorCallLedLight.color = new Color(0.15f, 1.0f, 0.35f);
                        elevatorCallLedLight.intensity = 1.8f;
                    }
                    else
                    {
                        float blink = Mathf.PingPong(Time.time * 12.0f, 1.0f);
                        elevatorCallLedLight.color = new Color(1.0f, 0.1f, 0.1f);
                        elevatorCallLedLight.intensity = blink * 2.0f;
                    }
                }
            }

            // 1차 정전 중 지하 주분전반 유도 LED 맥동 및 과부하 3D 스파크 플래시
            if (breakerPanelLedLight != null && currentPowerState == FacilityPowerState.InitialBlackout && !BreakerPuzzleUI.IsOpen)
            {
                if (breakerGuidePulseTimer > 0.0f)
                {
                    breakerGuidePulseTimer = Mathf.Max(0.0f, breakerGuidePulseTimer - Time.unscaledDeltaTime);
                    float fastPulse = 0.7f + Mathf.PingPong(Time.unscaledTime * 11.0f, 1.8f);
                    breakerPanelLedLight.color = new Color(1.0f, 0.28f, 0.12f);
                    breakerPanelLedLight.intensity = fastPulse;
                }
                else
                {
                    float slowBreath = 1.05f + 0.45f * Mathf.Sin(Time.unscaledTime * 2.6f);
                    breakerPanelLedLight.color = new Color(1.0f, 0.22f, 0.12f);
                    breakerPanelLedLight.intensity = slowBreath;
                }
            }

            if (breakerSparkFlashLight != null)
            {
                if (breakerSparkTimer > 0.0f)
                {
                    breakerSparkTimer = Mathf.Max(0.0f, breakerSparkTimer - Time.unscaledDeltaTime);
                    float jitter = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 68.0f)) * Mathf.Abs(Mathf.Cos(Time.unscaledTime * 43.0f));
                    breakerSparkFlashLight.color = new Color(0.68f, 0.88f, 1.0f);
                    breakerSparkFlashLight.intensity = jitter * 4.2f * (breakerSparkTimer / 0.65f);
                }
                else if (breakerSparkFlashLight.intensity > 0.001f)
                {
                    breakerSparkFlashLight.intensity = 0.0f;
                }
            }

            if (mainEntrancePadLedLight != null && currentPowerState == FacilityPowerState.SecondBlackout_Emergency)
            {
                float alarm = 0.45f + Mathf.PingPong(Time.unscaledTime * 5.2f, 1.45f);
                mainEntrancePadLedLight.color = new Color(1.0f, 0.10f, 0.08f);
                mainEntrancePadLedLight.intensity = alarm;
            }
        }

        private void UpdatePowerRestoreFlicker()
        {
            if (powerRestoreFlickerTimer <= 0.0f) return;

            powerRestoreFlickerTimer = Mathf.Max(0.0f, powerRestoreFlickerTimer - Time.unscaledDeltaTime);
            float factor = 1.0f;
            if (powerRestoreFlickerTimer > 0.0f)
            {
                float progress = 1.0f - (powerRestoreFlickerTimer / 1.15f);
                if (progress < 0.18f) factor = 0.25f;
                else if (progress < 0.30f) factor = 0.92f;
                else if (progress < 0.44f) factor = 0.18f;
                else if (progress < 0.62f) factor = 0.85f;
                else if (progress < 0.72f) factor = 0.42f;
                else factor = 1.0f;
            }

            for (int i = 0; i < managedFacilityLights.Count; i++)
            {
                Light l = managedFacilityLights[i];
                if (l != null)
                {
                    bool on = factor > 0.01f;
                    l.enabled = on;
                    l.intensity = originalLightIntensities[i] * RestoredLightBoost * factor;
                }
            }
            if (lobbyElevator != null) lobbyElevator.SyncCabinLightVisual();
        }

        /// <summary>
        /// 우측 정상 엘리베이터 작동 가능 여부 판정:
        /// 지하 전력이 복구되었고(PowerRestored), 현재 층에 맞는 키카드(1층에서는 1F 키카드)를 보유해야 합니다.
        /// </summary>
        public bool CanUseElevatorForNextFloor()
        {
            if (currentPowerState != FacilityPowerState.PowerRestored)
            {
                return false;
            }

            switch (currentFloor)
            {
                case 1:
                    return hasLobby1FKeycard;
                case 2:
                    return hasFloor2To3FKeycard;
                case 3:
                    return hasFloor3To4FKeycard;
                case 4:
                    return hasMainEntrancePass;
                default:
                    return hasLobby1FKeycard;
            }
        }

        private void OnElevatorAccessAttempted(bool success)
        {
            elevatorLedLastSuccess = success;
            elevatorLedPulseTimer = 1.4f;
            if (success)
            {
                PlayerViewmodelController.ActiveInstance?.PlayKeycardSwipeAnimation();
            }

            Vector3 ledPos = elevatorCallLedLight != null ? elevatorCallLedLight.transform.position : new Vector3(2.95f, 1.25f, 15.72f);
            ScotomaAudioManager.Instance?.PlaySfx3D(
                success ? ScotomaSfxId.TerminalGranted : ScotomaSfxId.TerminalDenied,
                ledPos,
                0.85f,
                16.0f,
                0.98f,
                1.02f);

            if (!success)
            {
                string denyLine = currentPowerState == FacilityPowerState.SecondBlackout_Emergency
                    ? "승강기가 완전히 먹통이야..."
                    : currentPowerState != FacilityPowerState.PowerRestored
                        ? "전기가 끊겨 반응이 없어."
                        : "빨간 불만 깜빡여. 접근이 막혀 있네.";
                HUDController.Instance?.ShowMonologue(denyLine, 3.8f);
            }
        }

        private void HandleElevatorDeparted()
        {
            if (FloorTransitionManager.Instance != null)
            {
                if (FloorTransitionManager.Instance.TryTravelToNextElevatorDestination())
                {
                    return;
                }
            }

            // FloorTransitionManager 미존재 시 폴백 층 이동 처리
            int nextFloor = currentFloor;
            if (currentFloor == 1) nextFloor = 2;
            else if (currentFloor == 2) nextFloor = 3;
            else if (currentFloor == 3) nextFloor = 4;
            else if (currentFloor == 4 && hasMainEntrancePass) nextFloor = 1;

            SetCurrentFloor(nextFloor);
        }

        private void HandleFloorTransitionCompleted(FacilityFloor previousFloor, FacilityFloor newFloor)
        {
            currentFloor = (int)newFloor;
            OnFloorChanged?.Invoke(currentFloor);
        }

        public void SetCurrentFloor(int floorNumber)
        {
            currentFloor = Mathf.Clamp(floorNumber, 0, 5);
            if (player != null)
            {
                player.SetMutationStageByFloor(currentFloor, true);
            }
            OnFloorChanged?.Invoke(currentFloor);
        }

        /// <summary>
        /// 후반부 4층에서 획득한 정문 출입증으로 1층 정문 개방 시도 시 2차 정전 및 비상 대피 프로토콜(비상계단 잠금 해제)을 발동합니다.
        /// </summary>
        public void TriggerSecondBlackoutAndEmergencyProtocol()
        {
            if (currentPowerState == FacilityPowerState.SecondBlackout_Emergency) return;

            isEmergencyStairwellUnlocked = true;
            PlayerViewmodelController.ActiveInstance?.PlayKeycardSwipeAnimation();
            SyncEmergencyStairEntry();
            ApplyPowerStateToEnvironment(FacilityPowerState.SecondBlackout_Emergency, false);
            FloorTransitionManager.Instance?.RecordPowerState(FacilityPowerState.SecondBlackout_Emergency);

            if (lobbyElevator != null)
            {
                lobbyElevator.ForceCloseDoors();
            }

            if (player != null)
            {
                player.TriggerFirstEncounterZoom(1.0f);
            }

            if (emergencyStairLedLight != null)
            {
                emergencyStairLedLight.color = new Color(0.15f, 1.0f, 0.35f);
                emergencyStairLedLight.intensity = 1.65f;
            }

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.PowerDownBlackout, 0.95f, 0.97f, 1.03f);
            ScotomaAudioManager.Instance?.SetFacilityPowerAudioState(false, true);
            HUDController.Instance?.ShowMonologue("생체 스캐너가... 내 몸에 반응했다고?!", 4.0f, true);
            HUDController.Instance?.ShowMonologue(ScotomaLocalization.Get("rescue.blackout",
                "또 꺼졌어... 저쪽 방화문 잠금이 풀리는 소리가 났는데."), 4.6f);

            OnEmergencyEvacuationProtocolActivated?.Invoke();
        }

        private void SyncEmergencyStairEntry()
        {
            if (emergencyStairEntryHinge == null) return;

            Quaternion swing = isEmergencyStairwellUnlocked ? Quaternion.Euler(0.0f, -94.0f, 0.0f) : Quaternion.identity;
            emergencyStairEntryHinge.localRotation = emergencyStairEntryClosedRotation * swing;
        }

        public void NotifyKeycardCollected(KeycardRole role)
        {
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.KeycardPickup, 0.85f, 0.98f, 1.04f);

            switch (role)
            {
                case KeycardRole.Lobby1F_BasementDoorKey:
                    hasBasementDoorKey = true;
                    HUDController.Instance?.ShowMonologue("차갑고 묵직한 열쇠야. 기름때가 잔뜩 묻어 있어.", 3.8f);
                    break;
                case KeycardRole.Lobby1F_GateAndElevator2F:
                    hasLobby1FKeycard = true;
                    HUDController.Instance?.ShowMonologue("1층 보안 카드네. 급하게 두고 간 모양이야.", 3.8f);
                    break;
                case KeycardRole.Floor2_ToElevator3F:
                    hasFloor2To3FKeycard = true;
                    break;
                case KeycardRole.Floor3_ToElevator4F:
                    hasFloor3To4FKeycard = true;
                    break;
                case KeycardRole.Floor4_MainEntrancePass:
                    hasMainEntrancePass = true;
                    SyncMainEntranceReaderVisuals();
                    break;
                case KeycardRole.Rooftop_EscapeKey:
                    hasRooftopEscapeKey = true;
                    break;
            }
        }

        /// <summary>
        /// 화면 중앙 조준점(Reticle)이 로비·지하실의 상호작용 설비(키카드, 발전기, 게이트 리더기, 승강기 버튼, 비상 사다리, 천장 환풍구)를
        /// 정확히 조준하고 있는지 판정하고, 즉시 작동 가능 여부(true: 가능/승인, false: 잠김/전원차단)를 반환합니다.
        /// </summary>
        public bool TryEvaluateLookTarget(Camera cam, out bool isAvailableToUse)
        {
            return EvaluateLookTargetInternal(cam, out isAvailableToUse) != LobbyLookTarget.None;
        }

        /// <summary>
        /// 현재 조준 중인 로비·지하실 설비에 대응하는 0-GC 컨텍스트 프롬프트를 반환합니다.
        /// </summary>
        public bool TryGetActiveLookPrompt(Camera cam, out string prompt, out bool isAvailable)
        {
            LobbyLookTarget target = EvaluateLookTargetInternal(cam, out isAvailable);
            switch (target)
            {
                case LobbyLookTarget.BasementEntranceDoor:
                    prompt = hasBasementDoorKey ? "[E] 지하실 철문 잠금 해제" : "[E] 잠긴 지하실 철문 (열쇠 필요)";
                    return true;
                case LobbyLookTarget.BasementBreakerPanel:
                    prompt = "[E] 주분전반 차단기 패널 조작";
                    return true;
                case LobbyLookTarget.BasementGenerator:
                    prompt = "[E] 비상 발전기 확인";
                    return true;
                case LobbyLookTarget.StaffGate:
                    prompt = hasLobby1FKeycard ? "[E] 직원 보안 게이트 인증" : "[E] 잠긴 보안 게이트 (보안 카드 필요)";
                    return true;
                case LobbyLookTarget.ElevatorCallButton:
                    prompt = isAvailable ? "[E] 승강기 호출" : "[E] 승강기 호출 버튼 확인";
                    return true;
                case LobbyLookTarget.ElevatorCabinDeparture:
                    if (lobbyElevator != null && !lobbyElevator.IsOpeningOrOpen)
                    {
                        prompt = isAvailable ? "[E] 승강기 문 열기" : "[E] 승강기 제어 패널 확인";
                    }
                    else
                    {
                        prompt = isAvailable ? "[E] 승강기 출발" : "[E] 승강기 제어 패널 확인";
                    }
                    return true;
                case LobbyLookTarget.MainEntrance:
                    prompt = currentPowerState == FacilityPowerState.SecondBlackout_Emergency
                        ? "[E] 정문 생체 출입 패드 (봉쇄됨)"
                        : hasMainEntrancePass
                            ? "[E] 정문 출입 패드 인증"
                            : "[E] 정문 생체 출입 패드 확인";
                    return true;
                case LobbyLookTarget.RearLadderBottom:
                case LobbyLookTarget.RearLadderTop:
                    prompt = "[E] 정비 사다리 이용";
                    return true;
                case LobbyLookTarget.ReturnVentHatch:
                    prompt = "[E] 천장 환풍구 덮개 부수기";
                    return true;
                default:
                    prompt = string.Empty;
                    return false;
            }
        }

        private LobbyLookTarget EvaluateLookTargetInternal(Camera cam, out bool isAvailableToUse)
        {
            isAvailableToUse = false;
            if (cam == null || player == null) return LobbyLookTarget.None;
            if (basementTraversal != null && basementTraversal.IsBusy) return LobbyLookTarget.None;

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
            Vector3 playerPos = player.transform.position;
            float playerY = playerPos.y;

            // 고도별 구역 조기 분기: 지하실 / 천장 덕트 / 1층 로비 판정 비용 최소화
            if (playerY < -1.8f)
            {
                if (currentPowerState == FacilityPowerState.InitialBlackout)
                {
                    // 1. 대형 주분전반(Electrical_Main_Distribution): 씬 실측 경계 중심 기준
                    if (IsAimingAtTarget(camPos, camFwd, mainBreakerPanelCenter, 2.55f, 0.56f, 0.90f))
                    {
                        isAvailableToUse = true;
                        return LobbyLookTarget.BasementBreakerPanel;
                    }

                    // 2. 지하 발전기: 실측 렌더러 중심 우선, 미검출 시 기본 좌표 폴백
                    if (cachedGeneratorAimCenters.Count > 0)
                    {
                        for (int i = 0; i < cachedGeneratorAimCenters.Count; i++)
                        {
                            if (IsAimingAtTarget(camPos, camFwd, cachedGeneratorAimCenters[i], 2.35f, 0.52f, 0.90f))
                            {
                                isAvailableToUse = false;
                                return LobbyLookTarget.BasementGenerator;
                            }
                        }
                    }
                    else if (IsAimingAtTarget(camPos, camFwd, new Vector3(-23.5f, -2.55f, 14.05f), 2.35f, 0.52f, 0.90f) ||
                             IsAimingAtTarget(camPos, camFwd, new Vector3(-21.1f, -2.55f, 14.05f), 2.35f, 0.52f, 0.90f) ||
                             IsAimingAtTarget(camPos, camFwd, new Vector3(-23.5f, -2.55f, 15.25f), 2.35f, 0.52f, 0.90f) ||
                             IsAimingAtTarget(camPos, camFwd, new Vector3(-21.1f, -2.55f, 15.25f), 2.35f, 0.52f, 0.90f) ||
                             IsAimingAtTarget(camPos, camFwd, new Vector3(-20.2f, -2.20f, 15.60f), 2.25f, 0.48f, 0.90f))
                    {
                        isAvailableToUse = false;
                        return LobbyLookTarget.BasementGenerator;
                    }
                }

                if (basementTraversal != null &&
                    basementTraversal.TryGetLadderAimPoint(playerPos, camPos.y, true, out Vector3 lowerLadderAim) &&
                    IsAimingAtTarget(camPos, camFwd, lowerLadderAim, 2.0f, 0.36f, 0.90f))
                {
                    isAvailableToUse = true;
                    return LobbyLookTarget.RearLadderBottom;
                }

                return LobbyLookTarget.None;
            }

            if (playerY > 4.2f)
            {
                // 환풍구 입구에서 정비 사다리로 내려갈 수 있다.
                if (basementTraversal != null &&
                    basementTraversal.TryGetLadderAimPoint(playerPos, camPos.y, false, out Vector3 upperLadderAim) &&
                    IsAimingAtTarget(camPos, camFwd, upperLadderAim, 2.0f, 0.38f, 0.90f))
                {
                    isAvailableToUse = true;
                    return LobbyLookTarget.RearLadderTop;
                }

                // 천장 환풍구 끝 덮개: BasementMapTraversal과 동일한 실측 중심 좌표 사용
                bool ventAlreadyBroken = basementTraversal != null && basementTraversal.ReturnExitOpened;
                if (!ventAlreadyBroken && basementTraversal != null)
                {
                    Vector3 hatchCenter = basementTraversal.GetHatchWorldCenter();
                    Vector2 flatDelta = new Vector2(playerPos.x - hatchCenter.x, playerPos.z - hatchCenter.z);
                    if (flatDelta.sqrMagnitude <= 1.75f * 1.75f &&
                        IsAimingAtTarget(camPos, camFwd, hatchCenter, 2.0f, 0.44f, 0.88f))
                    {
                        isAvailableToUse = true;
                        return LobbyLookTarget.ReturnVentHatch;
                    }
                }

                return LobbyLookTarget.None;
            }

            // 1층 로비 구역 설비 정밀 조준 확인 (키카드·지하실 열쇠·비상계단 문은 PlayerInteractor 단일 경로)
            // 1. 서쪽 지하실 입구 잠금 철문 (실제 문짝 콜라이더 중심 기준)
            if (!isBasementDoorUnlocked)
            {
                Vector3 doorAimPos = basementDoorCollider != null ? basementDoorCollider.bounds.center : basementDoorCenter;
                if (IsAimingAtTarget(camPos, camFwd, doorAimPos, 2.30f, 0.50f, 0.90f))
                {
                    isAvailableToUse = hasBasementDoorKey;
                    return LobbyLookTarget.BasementEntranceDoor;
                }
            }

            // 2. 직원 출입 게이트 리더기 및 차단 바
            if (isStaffGateLocked)
            {
                Vector3 barrierPos = runtimeGateBarrierVisual != null ? runtimeGateBarrierVisual.position : new Vector3(5.6f, 0.92f, 10.0f);
                if (IsAimingAtTarget(camPos, camFwd, new Vector3(5.05f, 1.08f, 10.0f), 2.0f, 0.28f, 0.93f) ||
                    IsAimingAtTarget(camPos, camFwd, barrierPos, 2.0f, 0.34f, 0.93f))
                {
                    isAvailableToUse = hasLobby1FKeycard;
                    return LobbyLookTarget.StaffGate;
                }
            }

            // 3. 우측 정상 엘리베이터 호출 버튼 또는 객실 내부(개방/개방 중/닫힘 포함) 상태 확인
            if (lobbyElevator != null)
            {
                if (lobbyElevator.IsPlayerInsideCabin)
                {
                    isAvailableToUse = CanUseElevatorForNextFloor();
                    return LobbyLookTarget.ElevatorCabinDeparture;
                }

                if (lobbyElevator.CallButton != null &&
                    IsAimingAtTarget(camPos, camFwd, lobbyElevator.CallButton.position, 2.25f, 0.32f, 0.90f))
                {
                    isAvailableToUse = CanUseElevatorForNextFloor();
                    return LobbyLookTarget.ElevatorCallButton;
                }
            }

            // 4. 1층 로비 정문 생체·카드 출입 패드 또는 정문 유리문
            if (IsAimingAtTarget(camPos, camFwd, mainEntrancePadCenter, 2.30f, 0.38f, 0.91f) ||
                IsAimingAtTarget(camPos, camFwd, mainEntranceCenter, 2.20f, 0.56f, 0.92f))
            {
                isAvailableToUse = hasMainEntrancePass && currentPowerState != FacilityPowerState.SecondBlackout_Emergency;
                return LobbyLookTarget.MainEntrance;
            }

            return LobbyLookTarget.None;
        }

        /// <summary>
        /// 시선 광선(Ray)과 목적물 중심 사이의 수직 거리(hitRadius), 정면 각도(minDot),
        /// 그리고 벽/기둥/카운터 차폐 여부를 함께 검사하여 목적물 밖 허공 오감지를 차단합니다.
        /// </summary>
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

        private void ApplyPowerStateToEnvironment(FacilityPowerState newState, bool immediate)
        {
            currentPowerState = newState;

            bool isPowered = newState == FacilityPowerState.PowerRestored;
            for (int i = 0; i < managedFacilityLights.Count; i++)
            {
                Light l = managedFacilityLights[i];
                if (l != null)
                {
                    l.enabled = isPowered;
                    l.intensity = isPowered ? (originalLightIntensities[i] * RestoredLightBoost) : 0.0f;
                }
            }
            if (lobbyElevator != null) lobbyElevator.SyncCabinLightVisual();

            for (int i = 0; i < emergencyWallLights.Count; i++)
            {
                Light l = emergencyWallLights[i];
                if (l == null) continue;
                l.enabled = true;
                if (isPowered)
                {
                    l.color = originalEmergencyColors[i];
                    l.intensity = originalEmergencyIntensities[i];
                }
                else
                {
                    l.color = newState == FacilityPowerState.SecondBlackout_Emergency
                        ? new Color(0.95f, 0.14f, 0.08f)
                        : new Color(0.92f, 0.30f, 0.12f);
                    l.intensity = 0.50f;
                }
            }

            for (int i = 0; i < ductSafetyLights.Count; i++)
            {
                Light l = ductSafetyLights[i];
                if (l == null) continue;
                l.enabled = true;
                l.intensity = isPowered ? (originalDuctIntensities[i] * 1.15f) : 0.06f;
            }

            if (exteriorDuskLight != null)
            {
                exteriorDuskLight.intensity = isPowered ? originalExteriorDuskIntensity : 0.04f;
            }

            if (hasSavedRenderSettings)
            {
                if (isPowered)
                {
                    RenderSettings.ambientSkyColor = origAmbientSky * 1.12f;
                    RenderSettings.ambientEquatorColor = origAmbientEquator * 1.12f;
                    RenderSettings.ambientGroundColor = origAmbientGround * 1.12f;
                    RenderSettings.ambientIntensity = Mathf.Max(1.0f, origAmbientIntensity);
                    RenderSettings.reflectionIntensity = origReflectionIntensity;
                    RenderSettings.fogColor = origFogColor;
                    RenderSettings.fogDensity = 0.012f;
                }
                else
                {
                    RenderSettings.ambientSkyColor = new Color(0.022f, 0.032f, 0.044f, 1.0f);
                    RenderSettings.ambientEquatorColor = new Color(0.015f, 0.022f, 0.029f, 1.0f);
                    RenderSettings.ambientGroundColor = new Color(0.007f, 0.009f, 0.012f, 1.0f);
                    RenderSettings.ambientIntensity = 0.22f;
                    RenderSettings.reflectionIntensity = 0.18f;
                    RenderSettings.fogColor = new Color(0.005f, 0.009f, 0.014f, 1.0f);
                    RenderSettings.fogDensity = 0.026f;
                }
            }

            if (blackoutReceptionWashLight != null)
            {
                bool showWash = newState == FacilityPowerState.InitialBlackout;
                blackoutReceptionWashLight.enabled = showWash;
                blackoutReceptionWashLight.intensity = showWash ? 0.28f : 0.0f;
            }
            if (blackoutBasementGuideLight != null)
            {
                bool showGuide = newState == FacilityPowerState.InitialBlackout;
                blackoutBasementGuideLight.enabled = showGuide;
                blackoutBasementGuideLight.intensity = showGuide ? 0.55f : 0.0f;
            }

            PlayerFlashlightController.ActiveInstance?.SyncForPowerState(newState, !isPowered);
            SyncMainEntranceReaderVisuals();

            if (elevatorCallLedLight != null)
            {
                if (isPowered)
                {
                    elevatorCallLedLight.color = hasLobby1FKeycard
                        ? new Color(0.15f, 1.0f, 0.35f)
                        : new Color(1.0f, 0.55f, 0.1f);
                    elevatorCallLedLight.intensity = 1.2f;
                }
                else
                {
                    elevatorCallLedLight.color = new Color(1.0f, 0.1f, 0.1f);
                    elevatorCallLedLight.intensity = 0.5f;
                }
            }

            if (!immediate)
            {
                OnPowerStateChanged?.Invoke(currentPowerState);
            }
        }

        /// <summary>
        /// Pause 메뉴 '현재 층 체크포인트 재시작' 전용: 전체 런을 삭제하지 않고 현재 1F 진입 스냅샷 기준으로만 안전 복원합니다.
        /// </summary>
        public void RestartCurrentFloorFromSnapshot()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null)
            {
                ResetPuzzleState();
                return;
            }

            ftm.RollbackCurrentFloorItemsAndIncompleteFragments(false);
            BreakerPuzzleUI.Instance?.ForceCloseAndReset();
            basementTraversal?.ResetTraversal();

            RunProgressState restored = ftm.Progress;
            hasBasementStairCollapsed = false;
            stairCollapseEffect?.ResetVisuals();
            if (stairLowerRamp != null) stairLowerRamp.gameObject.SetActive(true);
            if (runtimeStairCollapseBlocker != null) runtimeStairCollapseBlocker.enabled = false;
            if (runtimeBasementDoorKey != null && !restored.HasBasementDoorKey)
            {
                runtimeBasementDoorKey.ResetInteractable(ResolveBasementKeySpawnPosition());
            }
            if (runtimeLobbyKeycard != null && !restored.HasLobby1FKeycard)
            {
                runtimeLobbyKeycard.ResetInteractable();
            }

            SyncFromFloorTransitionManager();

            bool spawnedAtSpecialPoint = ftm.LastArrivalViaStairwell ||
                                         restored.HasMainEntrancePass ||
                                         (restored.HasBasementStairCollapsed && restored.PowerState == FacilityPowerState.InitialBlackout);
            if (!spawnedAtSpecialPoint && player != null)
            {
                player.ResetPlayer(new Vector3(0.0f, 0.05f, -1.2f), Quaternion.identity);
            }
            else if (player != null)
            {
                player.ClearTransientMovementStates();
            }

            ClueDocumentBinder.Instance?.ResetAllBoundDocuments();
        }

        /// <summary>
        /// R키 호출 시 계단 붕괴, 발전기 전력 상태, 직원 게이트, 1층 키카드를 메모리 상에서 초기 상태로 복원합니다.
        /// </summary>
        public void ResetPuzzleState()
        {
            FloorTransitionManager.Instance?.ResetFullRun();

            isBasementDoorUnlocked = false;
            hasBasementStairCollapsed = false;
            wasPastStairLanding = player != null && HasClearedBasementStairs(player.transform.position);
            isStaffGateLocked = false;
            gateLeafAnimating = false;
            isEmergencyStairwellUnlocked = false;
            SyncEmergencyStairEntry();
            SetBasementDoorOpen(false, true);
            currentFloor = 1;

            hasBasementDoorKey = false;
            hasLobby1FKeycard = false;
            hasFloor2To3FKeycard = false;
            hasFloor3To4FKeycard = false;
            hasMainEntrancePass = false;
            hasRooftopEscapeKey = false;

            gateLedPulseTimer = 0.0f;
            elevatorLedPulseTimer = 0.0f;
            breakerGuidePulseTimer = 0.0f;
            breakerSparkTimer = 0.0f;
            powerRestoreFlickerTimer = 0.0f;
            BreakerPuzzleUI.Instance?.ForceCloseAndReset();

            stairCollapseEffect?.ResetVisuals();

            if (stairLowerRamp != null)
            {
                stairLowerRamp.gameObject.SetActive(true);
            }

            if (runtimeStairCollapseBlocker != null)
            {
                runtimeStairCollapseBlocker.enabled = false;
            }

            if (staffGateLeaf != null)
            {
                staffGateLeaf.position = staffGateLeafOpenPos;
                staffGateLeaf.rotation = staffGateLeafOpenRot;
            }

            if (runtimeGateBlocker != null)
            {
                runtimeGateBlocker.enabled = false;
            }

            if (runtimeGateBarrierVisual != null)
            {
                runtimeGateBarrierVisual.localScale = new Vector3(0.01f, 1.0f, 1.0f);
                runtimeGateBarrierVisual.gameObject.SetActive(false);
            }

            if (runtimeLobbyKeycard != null)
            {
                runtimeLobbyKeycard.ResetInteractable();
            }

            if (runtimeBasementDoorKey != null)
            {
                runtimeBasementDoorKey.ResetInteractable(ResolveBasementKeySpawnPosition());
            }

            if (generatorStatusLedLight != null)
            {
                generatorStatusLedLight.color = new Color(1.0f, 0.2f, 0.1f);
                generatorStatusLedLight.intensity = 1.2f;
            }

            if (breakerPanelLedLight != null)
            {
                breakerPanelLedLight.color = new Color(1.0f, 0.22f, 0.12f);
                breakerPanelLedLight.intensity = 1.35f;
            }

            if (breakerSparkFlashLight != null)
            {
                breakerSparkFlashLight.intensity = 0.0f;
            }

            if (gateReaderLedLight != null)
            {
                gateReaderLedLight.intensity = 0.0f;
            }

            if (emergencyStairLedLight != null)
            {
                emergencyStairLedLight.intensity = 0.0f;
            }

            ApplyPowerStateToEnvironment(FacilityPowerState.InitialBlackout, true);
            ScotomaAudioManager.Instance?.ResetAudioState();
            HUDController.Instance?.ClearMonologue();
            ScheduleLobbyEntryMonologue();
        }

        private void RestoreOriginalSceneState()
        {
            if (emergencyStairEntryHinge != null)
                emergencyStairEntryHinge.localRotation = emergencyStairEntryClosedRotation;

            for (int i = 0; i < managedFacilityLights.Count; i++)
            {
                if (managedFacilityLights[i] != null)
                {
                    managedFacilityLights[i].enabled = true;
                    managedFacilityLights[i].intensity = originalLightIntensities[i];
                }
            }

            for (int i = 0; i < emergencyWallLights.Count; i++)
            {
                if (emergencyWallLights[i] != null)
                {
                    emergencyWallLights[i].enabled = true;
                    emergencyWallLights[i].color = originalEmergencyColors[i];
                    emergencyWallLights[i].intensity = originalEmergencyIntensities[i];
                }
            }

            for (int i = 0; i < ductSafetyLights.Count; i++)
            {
                if (ductSafetyLights[i] != null)
                {
                    ductSafetyLights[i].enabled = true;
                    ductSafetyLights[i].intensity = originalDuctIntensities[i];
                }
            }

            if (exteriorDuskLight != null)
            {
                exteriorDuskLight.intensity = originalExteriorDuskIntensity;
            }

            if (hasSavedRenderSettings)
            {
                RenderSettings.ambientSkyColor = origAmbientSky;
                RenderSettings.ambientEquatorColor = origAmbientEquator;
                RenderSettings.ambientGroundColor = origAmbientGround;
                RenderSettings.ambientIntensity = origAmbientIntensity;
                RenderSettings.reflectionIntensity = origReflectionIntensity;
                RenderSettings.fogColor = origFogColor;
                RenderSettings.fogDensity = origFogDensity;
            }

            if (stairLowerRamp != null)
            {
                stairLowerRamp.gameObject.SetActive(true);
            }

            if (staffGateLeaf != null)
            {
                staffGateLeaf.position = staffGateLeafOpenPos;
                staffGateLeaf.rotation = staffGateLeafOpenRot;
            }

            if (basementDoorPivot != null)
            {
                basementDoorPivot.localRotation = Quaternion.identity;
            }
            if (basementDoorCollider != null)
            {
                basementDoorCollider.enabled = true;
            }
        }
    }
}
