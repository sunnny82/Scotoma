using System;
using System.Collections.Generic;
using UnityEngine;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Gaze;
using Scotoma.Interaction;
using Scotoma.Player;
using Scotoma.UI;

namespace Scotoma.Monster
{
    /// <summary>
    /// 괴물(선행 변이 피실험자) AI 상태 열거형
    /// </summary>
    public enum MonsterState
    {
        Idle = 0,        // 대기 (비활성/준비 상태)
        Patrolling = 1,  // 순찰 배회 (정면 ±20° 맹점 / 좌우 20°~160° 측면 시야 탐색)
        Chasing = 2,     // 추격 (측면 시야 발각 또는 근접 접촉 반응)
        Searching = 3,   // 수색 (시야 상실 후 마지막 목격 지점에서 좌우 측면 스캔)
        Defeated = 4,    // 처치/무력화 완료 (4F 클라이맥스: 정면 사각지대 괴사 약물 주사 후 옥상 열쇠 드롭)
        Frozen = 5,      // 레거시 호환 상태
        Teleporting = 6  // 레거시 호환 상태
    }

    /// <summary>
    /// 양옆으로 벌어진 눈(좌우 측면 시야 집중 / 정면 ±20° 맹점 Scotoma) 및 근접 접촉 감지(청각 무반응) 기반 괴물 AI 컴포넌트.
    /// 후반부 4층에서 정면 사각지대로 접근해 '변이 세포 괴사 약물 주사기'로 처치할 수 있는 상호작용(IInteractable)을 지원합니다.
    /// </summary>
    public class MonsterAI : MonoBehaviour, IInteractable
    {
        [Header("References")]
        [SerializeField] private GazeDetector gazeDetector;
        [SerializeField] private Transform playerTarget;
        [SerializeField] private Animator monsterAnimator;
        [SerializeField] private AudioSource spatialVoiceSource;

        [Header("Lateral Vision & Blind Spot (Scotoma) Settings")]
        [SerializeField] private float frontBlindHalfAngle = 20.0f;      // 정면 중앙 맹점 반각 (±20° 이내 미감지)
        [SerializeField] private float rearBlindStartAngle = 160.0f;     // 후방 사각지대 시작각 (>160° 미감지)
        [SerializeField] private float maxSideVisionRange = 11.0f;       // 좌우 측면 시야 최대 감지 거리(m)
        [SerializeField] private float proximityContactRadius = 1.25f;   // 사각지대 무관 근접 접촉 감지 반경(m)
        [SerializeField] private float detectionReactionDelay = 0.20f;   // 측면 시야 노출 후 추격 전환 반응 시간(초)
        [SerializeField] private bool reactsToSound = false;             // 청각 반응 여부 (기획 확정: false, 소음에 무반응)

        [Header("Movement & Patrol Settings")]
        [SerializeField] private float patrolSpeed = 1.65f;               // 평상시 순찰 이동 속도
        [SerializeField] private float baseChaseSpeed = 4.95f;           // 기본 추격 속도 (로비 이동 3.0m/s, 질주 4.65m/s 기준 긴박감·공정성 밸런스)
        [SerializeField] private float speedIncreasePerKeycard = 0.25f;  // 진행 단계별 속도 증가량
        [SerializeField] private float attackDistance = 1.35f;           // 플레이어 피격 판정 거리
        [SerializeField] private float chaseMemoryDuration = 1.6f;       // 시야 상실/맹점 진입 후 추격 유지 기억 시간(초)
        [SerializeField] private float searchDuration = 2.6f;            // 추격 종료 후 좌우 두리번거림 수색 시간(초)
        [SerializeField] private float rotationSpeed = 6.5f;             // 회전 보간 속도
        [SerializeField] private Transform[] patrolWaypoints;            // 지정 순찰 웨이포인트 (비어 있으면 초기 위치 기준 왕복)
        [SerializeField] private float defaultPatrolRadius = 5.0f;

        [Header("4F Climax: Necrosis Syringe & Rooftop Key")]
        [SerializeField] private bool canBeInjectedWithSyringe = true;   // 괴사 약물 주사 처치 허용 여부
        [SerializeField] private bool requirePlayerHasSyringeFlag = false;
        [SerializeField] private float syringeInjectRange = 2.85f;       // 정면 맹점에서 주사 가능한 최대 거리 (난이도 프리셋 연동)
        [SerializeField] private float syringeHoldDuration = 0.0f;       // 단발 [E] 즉발 주사 (기존 0.25s 홀드 중 즉사 버그 해소)
        [SerializeField] private GameObject rooftopKeyObject;            // 처치 시 활성화/드롭할 옥상 열쇠 오브젝트
        [SerializeField] private bool hasDroppedRooftopKey = false;

        [Header("Legacy Settings (Compatibility)")]
        [SerializeField] private float baseFocusTeleportDelay = 1.2f;
        [SerializeField] private float focusDelayDecreasePerKeycard = 0.15f;
        [SerializeField] private float minFocusTeleportDelay = 0.6f;
        [SerializeField] private float teleportBehindDistance = 3.0f;

        [Header("Status (Read-Only)")]
        [SerializeField] private MonsterState currentState = MonsterState.Patrolling;
        [SerializeField] private MonsterVisionZone currentVisionZone = MonsterVisionZone.Occluded;
        [SerializeField] private float currentAngleToPlayer = 180.0f;
        [SerializeField] private float currentDistanceToPlayer = 999.0f;
        [SerializeField] private float sideExposureTimer = 0.0f;
        [SerializeField] private float chaseMemoryTimer = 0.0f;
        [SerializeField] private float searchTimer = 0.0f;
        [SerializeField] private float chaseSpeed = 5.6f;
        [SerializeField] private float focusTeleportDelay = 1.2f;
        [SerializeField] private int currentEscalationLevel = 0;
        [SerializeField] private float currentFocusTimer = 0.0f;
        [SerializeField] private bool playerHasNecrosisSyringe = true;

        private Vector3 initialSpawnPosition;
        private Vector3? navCenterOverride;
        private float scriptedPursuitRemaining;
        private float scriptedPursuitSpeedLimit = -1.0f;
        private float scriptedPursuitRampTimer = 0.0f;
        private float scriptedPursuitRampDuration = 0.0f;
        private Quaternion initialSpawnRotation;
        private Vector3 lastKnownPlayerPosition;
        private int currentWaypointIndex = 0;
        private float patrolDirection = 1.0f;
        private float searchBaseYaw = 0.0f;
        private float catchCooldownTimer = 0.0f;
        private float walkCyclePhase = 0.0f;
        private float currentMoveSpeed = 0.0f;
        private float patrolMovementGrace = 0.0f;
        private Transform patrolSpine;
        private Transform patrolHead;
        private Quaternion animatedSpineRotation;
        private Quaternion animatedHeadRotation;
        private float patrolPoseWeight;
        private float patrolPhase;
        private bool patrolPoseApplied;
        private const float FirstEncounterHeadTurnSeconds = 0.58f;
        private const float FirstEncounterHeadRelaxSeconds = 0.52f;
        private const float FirstEncounterWalkSpeed = 1.75f;
        private float firstEncounterElapsed = -1f;
        private float firstEncounterHeadYaw;
        private float firstEncounterLookDirection;
        private Vector3 firstEncounterWestExit;
        private bool firstEncounterWalkingWest;
        private int firstEncounterResumeWaypoint;
        private float footstepAudioTimer = 0.0f;
        private float breathAudioTimer = 1.4f;
        private PlayerController playerController;

        private static readonly int AnimStateHash = Animator.StringToHash("State");
        private static readonly int AnimSpeedHash = Animator.StringToHash("Speed");
        private static readonly int AnimPatrolSpeedHash = Animator.StringToHash("PatrolSpeed");
        private static readonly int PatrolStateHash = Animator.StringToHash("Base Layer.Patrol");
        private static readonly int AnimFirstEncounterHash = Animator.StringToHash("TriggerFirstEncounter");
        private static readonly int AnimSyringeHitHash = Animator.StringToHash("TriggerSyringeHit");
        private static readonly int AnimDeathHash = Animator.StringToHash("TriggerDeath");
        private Camera cachedPlayerCamera;
        private bool playingCapture;
        private static readonly int CaptureStateHash = Animator.StringToHash("Base Layer.PlayerCaught");
        private bool lastCatchWasProximity = false;
        private bool lastCatchWasAudio = false;
        private float syringeFrontBlindProximityRadius = 0.80f;
        private float patrolWaypointPauseSeconds = 1.25f;
        private float patrolPauseTimer = 0.0f;
        private float recoilStunTimer = 0.0f;
        private float sprintHearingRange = 0.0f;
        private float baseMaxSideVisionRange = 11.0f;
        private float baseDetectionReactionDelay = 0.24f;
        private string cachedSyringeReadyPrompt = "[E] 괴사 약물 주사";
        private string cachedSyringeAngleHintPrompt = "정면 사각지대에서 [E] 괴사 약물 주사";

        // 런타임 물리 기반 A* 그리드 내비게이션(G1-02) 및 0-GC 차폐 폴백 버퍼
        private RuntimeFloorNavGrid navGrid;
        private Bounds? protectedCabin;
        private Bounds? blockedCabinApproach;
        private readonly List<Vector3> activeNavPath = new List<Vector3>(32);
        private readonly RaycastHit[] fallbackLosHits = new RaycastHit[12];
        private int activeNavNodeIndex = 0;
        private Vector3 lastNavGoalPosition;
        private MonsterState lastNavigationPlanState;
        private float repathTimer = 0.0f;
        private Vector3 stuckCheckAnchorPos;
        private float stuckCheckTimer = 0.0f;
        private int consecutiveStuckCount = 0;

        // 4F 전 병동 다이내믹 순찰 AI 상태 (비반복 링버퍼 · 교차로 정지 스캔 · 소프트 압박 가중치, 0-GC)
        private bool enableDynamicRoam = false;
        private float safeZoneMaxZ = 5.5f;
        private int lastVisitedWaypointA = -1;
        private int lastVisitedWaypointB = -1;
        private int forcedNextWaypointIndex = -1;
        private float timeSincePlayerSpotted = 0.0f;
        private bool patrolScanActive = false;
        private float patrolScanYawBase = 0.0f;
        private float patrolScanDuration = 1.25f;

        public event Action OnMonsterDefeated;
        public event Action OnFirstEncounterTriggered;
        public event Action OnPlayerInjured;
        public event Action OnPlayerCaught;

        public MonsterState CurrentState => currentState;
        public MonsterVisionZone CurrentVisionZone => currentVisionZone;
        public float CurrentAngleToPlayer => currentAngleToPlayer;
        public float CurrentDistanceToPlayer => currentDistanceToPlayer;
        public bool ReactsToSound => reactsToSound;
        public bool IsDefeated => currentState == MonsterState.Defeated;
        public bool HasDroppedRooftopKey => hasDroppedRooftopKey;
        public float ChaseSpeed => chaseSpeed;
        public float FocusTeleportDelay => focusTeleportDelay;
        public float TeleportBehindDistance => teleportBehindDistance;
        public int EscalationLevel => currentEscalationLevel;
        public float FocusNormalized => focusTeleportDelay > 0.001f ? Mathf.Clamp01(currentFocusTimer / focusTeleportDelay) : 0.0f;
        public RuntimeFloorNavGrid NavGrid => navGrid;
        public int ActivePathCount => activeNavPath.Count;
        public bool LastCatchWasProximity => lastCatchWasProximity;
        public bool LastCatchWasAudio => lastCatchWasAudio;
        public float ActiveFrontBlindHalfAngle => frontBlindHalfAngle;
        public float EffectiveSideVisionRange => maxSideVisionRange;
        public float EffectiveSyringeInjectRange => syringeInjectRange;
        public bool IsPlayerFlashlightExposing => PlayerFlashlightController.IsAnyFlashlightOn;
        public bool IsRecoiling => recoilStunTimer > 0.0f;
        public bool IsPatrolPaused => patrolPauseTimer > 0.0f;
        public bool IsDynamicRoamEnabled => enableDynamicRoam;
        public int PatrolWaypointCount => patrolWaypoints != null ? patrolWaypoints.Length : 0;
        public Transform[] PatrolWaypoints => patrolWaypoints;

        public bool PlayerHasNecrosisSyringe
        {
            get => playerHasNecrosisSyringe;
            set => playerHasNecrosisSyringe = value;
        }

        public GazeDetector GazeDetector
        {
            get => gazeDetector;
            set => gazeDetector = value;
        }

        public Transform PlayerTarget
        {
            get => playerTarget;
            set => playerTarget = value;
        }

        // IInteractable 구현: 4F 클라이맥스 정면 사각지대(맹점) 괴사 약물 주사 처치
        public float HoldDuration => syringeHoldDuration;

        public string GetInteractPrompt()
        {
            if (playingCapture || currentState == MonsterState.Defeated || !canBeInjectedWithSyringe)
            {
                return string.Empty;
            }
            if (requirePlayerHasSyringeFlag && !playerHasNecrosisSyringe)
            {
                return string.Empty;
            }
            return CanInteract() ? cachedSyringeReadyPrompt : cachedSyringeAngleHintPrompt;
        }

        public bool CanInteract()
        {
            if (playingCapture || currentState == MonsterState.Defeated || !canBeInjectedWithSyringe || playerTarget == null)
            {
                return false;
            }

            if (requirePlayerHasSyringeFlag && !playerHasNecrosisSyringe)
            {
                return false;
            }

            // 반드시 괴물의 정면 사각지대(난이도별 ±18°~±28°)에서 주사 가능 거리 이내로 접근했을 때 즉발 처치 가능
            return currentVisionZone == MonsterVisionZone.FrontBlindSpot &&
                   currentDistanceToPlayer <= syringeInjectRange;
        }

        public void OnInteractComplete()
        {
            TryInjectNecrosisSyringe();
        }

        public void ResetInteractable()
        {
            ResetMonster(initialSpawnPosition, initialSpawnRotation);
        }

        /// <summary>
        /// 3F/4F 런타임 시나리오 컨트롤러에서 씬 수정 없이 괴물 순찰 경로·주사기 처치 조건·옥상 열쇠 드롭 대상을 구성합니다.
        /// </summary>
        public void ConfigureRuntime(
            Transform targetPlayer,
            GazeDetector detector,
            Transform[] waypoints,
            bool allowSyringe,
            bool requireSyringe,
            GameObject rooftopKey,
            MonsterState initialState = MonsterState.Patrolling,
            Vector3? navCenter = null,
            RuntimeFloorNavGrid preparedGrid = null,
            Bounds? elevatorCabin = null)
        {
            playerTarget = targetPlayer;
            gazeDetector = detector;
            playerController = targetPlayer != null ? targetPlayer.GetComponent<PlayerController>() : null;
            cachedPlayerCamera = targetPlayer != null ? targetPlayer.GetComponentInChildren<Camera>() : Camera.main;
            patrolWaypoints = waypoints;
            canBeInjectedWithSyringe = allowSyringe;
            requirePlayerHasSyringeFlag = requireSyringe;
            rooftopKeyObject = rooftopKey;
            initialSpawnPosition = transform.position;
            initialSpawnRotation = transform.rotation;
            navCenterOverride = navCenter;
            protectedCabin = elevatorCabin;
            blockedCabinApproach = null;
            if (elevatorCabin is Bounds cabin)
            {
                // Keep the collision capsule and leaning animation short of the cabin doorway.
                cabin.Expand(new Vector3(1.10f, 0f, 1.10f));
                blockedCabinApproach = cabin;
            }
            scriptedPursuitRemaining = 0f;
            scriptedPursuitSpeedLimit = -1.0f;
            scriptedPursuitRampTimer = 0.0f;
            scriptedPursuitRampDuration = 0.0f;
            lastKnownPlayerPosition = transform.position;
            stuckCheckAnchorPos = transform.position;
            stuckCheckTimer = 0.0f;
            consecutiveStuckCount = 0;
            currentWaypointIndex = 0;
            currentState = initialState;
            catchCooldownTimer = 0.0f;
            patrolPauseTimer = 0.0f;
            recoilStunTimer = 0.0f;
            lastCatchWasAudio = false;
            lastVisitedWaypointA = -1;
            lastVisitedWaypointB = -1;
            forcedNextWaypointIndex = -1;
            timeSincePlayerSpotted = 0.0f;
            patrolScanActive = false;
            activeNavPath.Clear();
            activeNavNodeIndex = 0;
            repathTimer = 0.0f;

            ApplyDifficultyProfile(ScotomaUserSettings.CurrentDifficultyProfile);
            if (preparedGrid != null && preparedGrid.IsBuilt)
            {
                navGrid = preparedGrid;
                SnapPatrolWaypointsToWalkableGrid();
            }
            else
            {
                RebuildRuntimeNavGrid();
            }
        }

        internal void BeginScriptedPursuit(float duration, float speedLimit = -1.0f, float rampUpSeconds = 0.0f)
        {
            if (playerTarget == null || currentState == MonsterState.Defeated) return;
            scriptedPursuitRemaining = duration;
            scriptedPursuitSpeedLimit = speedLimit;
            scriptedPursuitRampDuration = Mathf.Max(0.0f, rampUpSeconds);
            scriptedPursuitRampTimer = scriptedPursuitRampDuration;
            lastKnownPlayerPosition = playerTarget.position;
            currentState = MonsterState.Chasing;
            chaseMemoryTimer = chaseMemoryDuration;
            repathTimer = 0f;
        }

        /// <summary>
        /// 4층 등 다중 권역 미로 병동에서 고정 구역 학습을 방지하는 다이내믹 순찰 AI를 활성화합니다.
        /// (최근 2지점 재방문 차단 · 교차로 경계 스캔 · 장시간 미조우 시 인접 복도 교차로 소프트 가중치)
        /// </summary>
        public void ConfigureDynamicRoam(bool enabled, float spawnSafeMaxZ = 5.5f)
        {
            enableDynamicRoam = enabled;
            safeZoneMaxZ = Mathf.Max(0.0f, spawnSafeMaxZ);
            timeSincePlayerSpotted = 0.0f;
        }

        /// <summary>
        /// 스토리 이벤트(예: 마스터 패스 회수, 3F 통제실 단말 해제) 직후 순찰 중일 때
        /// 지정 좌표와 가장 가까운 웨이포인트로 자연스럽게 순찰 경로를 유도합니다(순간이동 없음).
        /// </summary>
        public void DirectPatrolTowardPoint(Vector3 worldPoint)
        {
            if (currentState == MonsterState.Defeated || patrolWaypoints == null || patrolWaypoints.Length == 0) return;

            int bestIdx = -1;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < patrolWaypoints.Length; i++)
            {
                if (patrolWaypoints[i] == null) continue;
                Vector3 d = patrolWaypoints[i].position - worldPoint;
                d.y = 0.0f;
                float sq = d.sqrMagnitude;
                if (sq < bestDistSq)
                {
                    bestDistSq = sq;
                    bestIdx = i;
                }
            }

            if (bestIdx < 0) return;
            forcedNextWaypointIndex = bestIdx;
            if (currentState == MonsterState.Patrolling)
            {
                currentWaypointIndex = bestIdx;
                forcedNextWaypointIndex = -1;
                patrolPauseTimer = 0.0f;
                patrolScanActive = false;
                repathTimer = 0.0f;
            }
        }

        /// <summary>
        /// 현재 난이도 프리셋(탐색/표준/악몽)의 시야 각도·속도·근접 유예·순찰 정지·청각 감지 파라미터를 일원화 적용합니다.
        /// </summary>
        public void ApplyDifficultyProfile(ScotomaDifficultyProfile profile)
        {
            frontBlindHalfAngle = profile.FrontBlindHalfAngle;
            rearBlindStartAngle = profile.RearBlindStartAngle;
            baseMaxSideVisionRange = profile.MaxSideVisionRange;
            maxSideVisionRange = baseMaxSideVisionRange;
            proximityContactRadius = profile.ProximityContactRadius;
            syringeFrontBlindProximityRadius = profile.SyringeFrontBlindProximityRadius;
            syringeInjectRange = profile.SyringeInjectRange;
            baseDetectionReactionDelay = profile.DetectionReactionDelay;
            detectionReactionDelay = baseDetectionReactionDelay;
            patrolSpeed = profile.PatrolSpeed;
            baseChaseSpeed = profile.BaseChaseSpeed;
            patrolWaypointPauseSeconds = profile.PatrolWaypointPauseSeconds;
            chaseMemoryDuration = profile.ChaseMemoryDuration;
            searchDuration = profile.SearchDuration;
            reactsToSound = profile.ReactsToSprintAudio;
            sprintHearingRange = profile.SprintHearingRange;
            syringeHoldDuration = 0.0f;
            RefreshLocalizedMonsterPrompts();

            if (gazeDetector != null)
            {
                gazeDetector.ConfigureMonsterVision(
                    transform,
                    frontBlindHalfAngle,
                    rearBlindStartAngle,
                    maxSideVisionRange,
                    proximityContactRadius);
            }

            ApplyEscalation(currentEscalationLevel);
        }

        private void HandleUserSettingsChanged()
        {
            ApplyDifficultyProfile(ScotomaUserSettings.CurrentDifficultyProfile);
        }

        private void HandleLanguageChanged(ScotomaLanguage _)
        {
            RefreshLocalizedMonsterPrompts();
        }

        private void RefreshLocalizedMonsterPrompts()
        {
            cachedSyringeReadyPrompt = ScotomaLocalization.Get("monster.syringe_ready", "[E] 괴사 약물 주사");
            cachedSyringeAngleHintPrompt = ScotomaLocalization.Get("monster.syringe_hint", "정면 사각지대에서 [E] 괴사 약물 주사");
        }

        private void Awake()
        {
            initialSpawnPosition = transform.position;
            initialSpawnRotation = transform.rotation;
            lastKnownPlayerPosition = transform.position;
            stuckCheckAnchorPos = transform.position;

            if (playerTarget == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    playerTarget = playerObj.transform;
                }
                else
                {
                    PlayerController foundPlayer = FindAnyObjectByType<PlayerController>();
                    if (foundPlayer != null)
                    {
                        playerTarget = foundPlayer.transform;
                    }
                }
            }

            if (playerTarget != null)
            {
                if (gazeDetector == null)
                {
                    gazeDetector = playerTarget.GetComponentInChildren<GazeDetector>();
                }
                playerController = playerTarget.GetComponent<PlayerController>();
                cachedPlayerCamera = playerTarget.GetComponentInChildren<Camera>();
            }
            if (cachedPlayerCamera == null)
            {
                cachedPlayerCamera = Camera.main;
            }
            if (monsterAnimator == null)
            {
                monsterAnimator = GetComponentInChildren<Animator>(true);
            }
            // 화면 밖에서는 뼈 Transform 업데이트만 생략하고 Animator 상태 진행은 유지한다.
            if (monsterAnimator != null)
            {
                monsterAnimator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                patrolSpine = monsterAnimator.transform.Find("Armature/Hips/Spine");
                if (patrolSpine != null)
                    patrolHead = patrolSpine.Find("Chest/UpperChest/Neck/Head");
            }
            if (spatialVoiceSource == null)
            {
                spatialVoiceSource = GetComponent<AudioSource>();
            }

            ApplyDifficultyProfile(ScotomaUserSettings.CurrentDifficultyProfile);
            ApplyEscalation(0);
        }

        private void Start()
        {
            if (navGrid == null || !navGrid.IsBuilt)
            {
                RebuildRuntimeNavGrid();
            }
            BindSpatialAudioBus();
            SyncAnimatorParameters(0.0f);
        }

        private void BindSpatialAudioBus()
        {
            if (spatialVoiceSource != null && ScotomaAudioManager.Instance != null && ScotomaAudioManager.Instance.SfxMixerGroup != null)
            {
                spatialVoiceSource.outputAudioMixerGroup = ScotomaAudioManager.Instance.SfxMixerGroup;
            }
        }

        private void SyncAnimatorParameters(float moveSpeed)
        {
            if (monsterAnimator == null || !monsterAnimator.isActiveAndEnabled || monsterAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            int stateCode;
            switch (currentState)
            {
                case MonsterState.Idle: stateCode = 0; break;
                case MonsterState.Patrolling:
                    // 멈춤/회전 중 걷기 자세가 얼어붙지 않도록 짧은 유예 후 Idle로 전환한다.
                    patrolMovementGrace = moveSpeed > 0.10f ? 0.12f : Mathf.Max(0f, patrolMovementGrace - Time.deltaTime);
                    stateCode = patrolPauseTimer > 0f || patrolMovementGrace <= 0f ? 0 : 1;
                    break;
                case MonsterState.Chasing: stateCode = 2; break;
                case MonsterState.Searching: stateCode = 3; break;
                case MonsterState.Defeated: stateCode = 4; break;
                default: stateCode = 0; break;
            }

            if (currentState != MonsterState.Patrolling) patrolMovementGrace = 0f;
            monsterAnimator.SetInteger(AnimStateHash, stateCode);
            // 실제 이동 속도를 부드럽게 전달해 걷기/달리기 재생 템포를 맞춘다.
            float animationSpeed = Mathf.Max(0f, moveSpeed);
            monsterAnimator.SetFloat(AnimSpeedHash, animationSpeed, 0.08f, Time.deltaTime);
            // Keep the outgoing walk at walking cadence while the chase clip is blending in.
            float walkSpeed = currentState == MonsterState.Patrolling ? animationSpeed : Mathf.Min(animationSpeed, patrolSpeed);
            monsterAnimator.SetFloat(AnimPatrolSpeedHash, walkSpeed, 0.08f, Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (patrolSpine == null || !monsterAnimator.isActiveAndEnabled ||
                monsterAnimator.runtimeAnimatorController == null || playingCapture || currentState == MonsterState.Defeated)
                return;

            AnimatorStateInfo walk = monsterAnimator.GetCurrentAnimatorStateInfo(0);
            if (walk.fullPathHash != PatrolStateHash && monsterAnimator.IsInTransition(0))
                walk = monsterAnimator.GetNextAnimatorStateInfo(0);
            bool walking = walk.fullPathHash == PatrolStateHash && currentState == MonsterState.Patrolling;
            if (walking) patrolPhase = walk.normalizedTime * Mathf.PI * 2f;
            float target = walking && currentMoveSpeed > .10f
                ? Mathf.Clamp01(currentMoveSpeed / Mathf.Max(.10f, patrolSpeed)) : 0f;
            patrolPoseWeight = Mathf.MoveTowards(patrolPoseWeight, target, Time.deltaTime * 4.5f);
            if (patrolPoseWeight <= 0f && Mathf.Abs(firstEncounterHeadYaw) < .01f) return;

            // Use A7's forward lean and uneven sway above the hips, keeping the animated foot placement.
            float stride = Mathf.Sin(patrolPhase);
            animatedSpineRotation = patrolSpine.localRotation;
            Quaternion rigToParent = Quaternion.Inverse(patrolSpine.parent.rotation) * monsterAnimator.transform.rotation;
            Quaternion lean = Quaternion.Euler((8f + 3f * stride) * patrolPoseWeight, 0f, (7f * stride - 3f) * patrolPoseWeight);
            patrolSpine.localRotation = rigToParent * lean * Quaternion.Inverse(rigToParent) * animatedSpineRotation;
            if (patrolHead != null)
            {
                animatedHeadRotation = patrolHead.localRotation;
                Quaternion tilt = Quaternion.Euler(4f, -12f + 6f * Mathf.Cos(patrolPhase), 14f - 5f * stride);
                patrolHead.localRotation = animatedHeadRotation *
                    Quaternion.Slerp(Quaternion.identity, tilt, patrolPoseWeight) *
                    Quaternion.Euler(0f, firstEncounterHeadYaw, 0f);
            }
            patrolPoseApplied = true;
        }

        private void RestoreAnimatedPatrolPose()
        {
            if (!patrolPoseApplied) return;
            // Undo our last pose before the Animator evaluates again, including when it is culled.
            if (patrolSpine != null) patrolSpine.localRotation = animatedSpineRotation;
            if (patrolHead != null) patrolHead.localRotation = animatedHeadRotation;
            patrolPoseApplied = false;
        }

        private void UpdateMonsterSpatialAudio(float moveSpeed)
        {
            if (currentState == MonsterState.Defeated || ScotomaAudioManager.Instance == null) return;

            if (moveSpeed > 0.25f)
            {
                footstepAudioTimer -= Time.deltaTime;
                if (footstepAudioTimer <= 0.0f)
                {
                    bool chasing = currentState == MonsterState.Chasing;
                    footstepAudioTimer = chasing ? 0.30f : Mathf.Clamp(0.73f / Mathf.Max(moveSpeed, 0.25f), 0.38f, 0.82f);
                    ScotomaAudioManager.Instance.PlaySfx3D(
                        ScotomaSfxId.MonsterFootstep,
                        transform.position,
                        chasing ? 0.85f : 0.52f,
                        chasing ? 24.0f : 16.0f,
                        chasing ? 0.92f : 0.84f,
                        chasing ? 1.08f : 0.96f);
                }
            }

            breathAudioTimer -= Time.deltaTime;
            if (breathAudioTimer <= 0.0f)
            {
                breathAudioTimer = currentState == MonsterState.Chasing ? 1.85f : 2.8f;
                float breathVol = currentState == MonsterState.Chasing ? 0.72f : 0.60f;
                AudioClip breathClip = ScotomaAudioManager.Instance.GetSfxClip(ScotomaSfxId.MonsterBreath);
                if (spatialVoiceSource != null && breathClip != null && !ScotomaAudioManager.Instance.IsWorldAudioPaused)
                {
                    BindSpatialAudioBus();
                    float scaledVol = Mathf.Clamp01(breathVol * ScotomaAudioManager.Instance.EffectiveSfxBusGain);
                    if (scaledVol > 0.001f)
                    {
                        spatialVoiceSource.volume = 1.0f;
                        spatialVoiceSource.pitch = UnityEngine.Random.Range(0.90f, 1.08f);
                        spatialVoiceSource.PlayOneShot(breathClip, scaledVol);
                    }
                }
                else
                {
                    ScotomaAudioManager.Instance.PlaySfx3D(
                        ScotomaSfxId.MonsterBreath,
                        transform.position + Vector3.up * 1.65f,
                        breathVol,
                        18.0f,
                        0.90f,
                        1.08f);
                }
            }
        }

        public void RebuildRuntimeNavGrid()
        {
            navGrid = new RuntimeFloorNavGrid(navCenterOverride ?? initialSpawnPosition, 28.0f, 28.0f, 0.42f, 0.30f);
            navGrid.BuildFromPhysics(transform, playerTarget, blockedCabinApproach);
            SnapPatrolWaypointsToWalkableGrid();
            activeNavPath.Clear();
            activeNavNodeIndex = 0;
            repathTimer = 0.0f;
        }

        private void SnapPatrolWaypointsToWalkableGrid()
        {
            if (navGrid == null || !navGrid.IsBuilt || patrolWaypoints == null) return;
            for (int i = 0; i < patrolWaypoints.Length; i++)
            {
                Transform wp = patrolWaypoints[i];
                if (wp == null) continue;
                if (navGrid.TrySnapToNearestWalkable(wp.position, out Vector3 snapped, 12))
                {
                    wp.position = new Vector3(snapped.x, wp.position.y, snapped.z);
                }
            }
        }

        private void OnEnable()
        {
            ScotomaUserSettings.OnSettingsChanged += HandleUserSettingsChanged;
            ScotomaLocalization.OnLanguageChanged += HandleLanguageChanged;
            RefreshLocalizedMonsterPrompts();
        }

        private void OnDisable()
        {
            RestoreAnimatedPatrolPose();
            patrolPoseWeight = 0f;
            ScotomaUserSettings.OnSettingsChanged -= HandleUserSettingsChanged;
            ScotomaLocalization.OnLanguageChanged -= HandleLanguageChanged;
        }

        public void ApplyEscalation(int keycardCount)
        {
            currentEscalationLevel = Mathf.Max(0, keycardCount);
            chaseSpeed = baseChaseSpeed + (currentEscalationLevel * speedIncreasePerKeycard);
            focusTeleportDelay = Mathf.Max(minFocusTeleportDelay, baseFocusTeleportDelay - (currentEscalationLevel * focusDelayDecreasePerKeycard));
        }

        public float BeginCapture()
        {
            RestoreAnimatedPatrolPose();
            patrolPoseWeight = 0f;
            playingCapture = true;
            Vector3 towardPlayer = playerTarget.position - transform.position;
            towardPlayer.y = 0f;
            if (towardPlayer.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(towardPlayer);
            if (!monsterAnimator || !monsterAnimator.isActiveAndEnabled ||
                !monsterAnimator.runtimeAnimatorController || !monsterAnimator.HasState(0, CaptureStateHash))
                return 0f;

            // 포획 카메라는 머리뼈 위치를 읽으므로 화면 밖에서 시작해도 즉시 전체 자세를 평가한다.
            monsterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            monsterAnimator.Play(CaptureStateHash, 0, 0f);
            monsterAnimator.Update(0f);
            return monsterAnimator.GetCurrentAnimatorStateInfo(0).length;
        }

        private void Update()
        {
            RestoreAnimatedPatrolPose();
            if (playingCapture) return;
            if (PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen ||
                InventoryUI.IsOpen || Time.frameCount == InventoryUI.LastClosedFrame)
            {
                return;
            }

            if (firstEncounterElapsed >= 0f)
            {
                UpdateFirstEncounterWalk();
                return;
            }

            if (catchCooldownTimer > 0.0f)
            {
                catchCooldownTimer = Mathf.Max(0.0f, catchCooldownTimer - Time.deltaTime);
            }

            if (recoilStunTimer > 0.0f)
            {
                recoilStunTimer = Mathf.Max(0.0f, recoilStunTimer - Time.deltaTime);
            }

            if (repathTimer > 0.0f)
            {
                repathTimer = Mathf.Max(0.0f, repathTimer - Time.deltaTime);
            }

            if (currentState == MonsterState.Defeated)
            {
                return;
            }

            if (playerTarget == null) return;

            currentMoveSpeed = 0.0f;
            MonsterState previousState = currentState;
            bool wasScanning = patrolScanActive;
            EvaluateLateralVisionAndProximity();
            UpdateAIStateMachine();
            ExecuteAIBehavior();
            if (playingCapture) return;

            var audio = ScotomaAudioManager.Instance;
            if (currentState == MonsterState.Chasing && previousState != MonsterState.Chasing &&
                currentVisionZone == MonsterVisionZone.SideVision && !lastCatchWasAudio)
            {
                audio?.PlaySfx3D(ScotomaSfxId.MonsterAlertInhale, transform.position + Vector3.up * 1.45f, 0.76f, 18f);
                breathAudioTimer = Mathf.Max(breathAudioTimer, 0.75f);
            }
            else if ((currentState == MonsterState.Searching && previousState == MonsterState.Chasing && recoilStunTimer <= 0f) ||
                     (patrolScanActive && !wasScanning))
            {
                audio?.PlaySfx3D(ScotomaSfxId.MonsterSearchScuff, transform.position + Vector3.up * 0.09f, 0.53f, 11f);
            }
            SyncAnimatorParameters(currentMoveSpeed);
            UpdateMonsterSpatialAudio(currentMoveSpeed);
        }

        /// <summary>
        /// 괴물 기준 정면 맹점(±20°), 좌우 측면 시야(20°~160°), 후방 사각지대(>160°) 및 근접 접촉(1.5m) 여부를 판정합니다.
        /// GazeDetector를 단일 진실 공급원(Single Source of Truth)으로 참조하여 웅크리기 엄폐 시 LOS 불일치를 차단합니다.
        /// 청각(발소리 등 소음)에는 일절 반응하지 않습니다.
        /// </summary>
        private void EvaluateLateralVisionAndProximity()
        {
            // 손전등 점등/소등 및 2차 정전 어둠 은신 보정(GC 0바이트)
            bool flashlightOn = PlayerFlashlightController.IsAnyFlashlightOn;
            bool isSecondBlackout = FloorTransitionManager.Instance != null &&
                                    FloorTransitionManager.Instance.Progress.PowerState == FacilityPowerState.SecondBlackout_Emergency;
            float visionScale = flashlightOn ? 1.25f : (isSecondBlackout ? 0.72f : 1.0f);
            maxSideVisionRange = baseMaxSideVisionRange * visionScale;
            detectionReactionDelay = flashlightOn ? (baseDetectionReactionDelay * 0.78f) : baseDetectionReactionDelay;

            if (gazeDetector != null && gazeDetector.MonsterTarget == transform)
            {
                bool syringeGrace = canBeInjectedWithSyringe &&
                                    (!requirePlayerHasSyringeFlag || playerHasNecrosisSyringe) &&
                                    currentVisionZone == MonsterVisionZone.FrontBlindSpot &&
                                    currentState != MonsterState.Chasing;
                gazeDetector.SetDynamicSideVisionRange(maxSideVisionRange);
                gazeDetector.SetDynamicProximityRadius(syringeGrace ? syringeFrontBlindProximityRadius : proximityContactRadius);
                gazeDetector.EnsureEvaluatedThisFrame();
                currentDistanceToPlayer = gazeDetector.DistanceToMonster;
                currentAngleToPlayer = gazeDetector.MonsterToPlayerAngle;
                currentVisionZone = gazeDetector.CurrentMonsterZone;
                return;
            }

            // 폴백 경로 (GazeDetector 미연결 단위 테스트용): 실제 플레이어 카메라 눈 높이 기준으로 웅크리기 엄폐 정합 유지
            Vector3 monsterPosFlat = transform.position;
            Vector3 playerPosFlat = playerTarget.position;
            monsterPosFlat.y = 0.0f;
            playerPosFlat.y = 0.0f;

            Vector3 toPlayerFlat = playerPosFlat - monsterPosFlat;
            currentDistanceToPlayer = toPlayerFlat.magnitude;

            Vector3 monsterForward = transform.forward;
            monsterForward.y = 0.0f;
            if (monsterForward.sqrMagnitude < 0.0001f)
            {
                monsterForward = Vector3.forward;
            }
            monsterForward.Normalize();

            Vector3 dirToPlayer = currentDistanceToPlayer > 0.0001f
                ? (toPlayerFlat / currentDistanceToPlayer)
                : monsterForward;

            float dot = Mathf.Clamp(Vector3.Dot(monsterForward, dirToPlayer), -1.0f, 1.0f);
            currentAngleToPlayer = Mathf.Acos(dot) * Mathf.Rad2Deg;

            bool occluded = false;
            Vector3 eyeOrigin = transform.position + Vector3.up * 1.45f;
            Vector3 targetEye = cachedPlayerCamera != null
                ? cachedPlayerCamera.transform.position
                : (playerTarget.position + Vector3.up * 1.55f);
            Vector3 rayVec = targetEye - eyeOrigin;
            float rayDist = rayVec.magnitude;

            if (rayDist > 0.25f)
            {
                Vector3 rayDir = rayVec / rayDist;
                int hitCount = Physics.RaycastNonAlloc(eyeOrigin + rayDir * 0.15f, rayDir, fallbackLosHits, rayDist - 0.15f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hitCount; i++)
                {
                    Transform hitTransform = fallbackLosHits[i].transform;
                    if (hitTransform == null) continue;
                    if (hitTransform == playerTarget || hitTransform.IsChildOf(playerTarget)) continue;
                    if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
                    if (hitTransform.TryGetComponent<Keycard>(out _) || hitTransform.TryGetComponent<NecrosisSyringePickup>(out _)) continue;

                    occluded = true;
                    break;
                }
            }

            if (occluded)
            {
                currentVisionZone = MonsterVisionZone.Occluded;
                return;
            }

            if (currentAngleToPlayer <= frontBlindHalfAngle)
            {
                currentVisionZone = MonsterVisionZone.FrontBlindSpot;
            }
            else if (currentAngleToPlayer <= rearBlindStartAngle)
            {
                currentVisionZone = MonsterVisionZone.SideVision;
            }
            else
            {
                currentVisionZone = MonsterVisionZone.RearBlindSpot;
            }
        }

        private void UpdateAIStateMachine()
        {
            // 1회 피격 부상 유예 직후 괴물 경직 구간에는 재추격/연속 피격을 차단해 회피 기회를 보장
            if (recoilStunTimer > 0.0f)
            {
                currentState = MonsterState.Searching;
                sideExposureTimer = 0.0f;
                return;
            }

            if (scriptedPursuitRemaining > 0f)
            {
                scriptedPursuitRemaining -= Time.deltaTime;
                if (scriptedPursuitRemaining <= 0f)
                {
                    scriptedPursuitRemaining = 0f;
                    scriptedPursuitSpeedLimit = -1.0f;
                    scriptedPursuitRampTimer = 0.0f;
                    scriptedPursuitRampDuration = 0.0f;
                }
                lastKnownPlayerPosition = playerTarget.position;
                chaseMemoryTimer = chaseMemoryDuration;
                currentState = MonsterState.Chasing;
                return;
            }

            // 4F에서 괴사 주사기를 보유하고 정면 맹점 내로 접근 중일 때는 근접 즉사 반경을 유예해 공정한 주사 창을 확보
            bool syringeApproachGrace = canBeInjectedWithSyringe &&
                                        (!requirePlayerHasSyringeFlag || playerHasNecrosisSyringe) &&
                                        currentVisionZone == MonsterVisionZone.FrontBlindSpot &&
                                        currentState != MonsterState.Chasing;
            float effectiveProximityRadius = syringeApproachGrace ? syringeFrontBlindProximityRadius : proximityContactRadius;

            bool isProximityTriggered = (currentVisionZone != MonsterVisionZone.Occluded) &&
                                        (currentDistanceToPlayer <= effectiveProximityRadius);

            bool isSideVisionExposed = (currentVisionZone == MonsterVisionZone.SideVision) &&
                                       (currentDistanceToPlayer <= maxSideVisionRange);

            bool isSprintAudioHeard = reactsToSound &&
                                      sprintHearingRange > 0.1f &&
                                      playerController != null &&
                                      playerController.IsSprinting &&
                                      currentDistanceToPlayer <= sprintHearingRange;

            if (isProximityTriggered)
            {
                // 근접 접촉 반경 이내 접근 시 즉시 반응 및 추격
                lastKnownPlayerPosition = playerTarget.position;
                chaseMemoryTimer = chaseMemoryDuration;
                patrolPauseTimer = 0.0f;
                lastCatchWasAudio = false;
                currentState = MonsterState.Chasing;
                return;
            }

            if (isSideVisionExposed)
            {
                sideExposureTimer += Time.deltaTime;
                lastKnownPlayerPosition = playerTarget.position;

                if (sideExposureTimer >= detectionReactionDelay || currentState == MonsterState.Chasing)
                {
                    chaseMemoryTimer = chaseMemoryDuration;
                    patrolPauseTimer = 0.0f;
                    lastCatchWasAudio = false;
                    currentState = MonsterState.Chasing;
                    return;
                }
            }
            else
            {
                sideExposureTimer = Mathf.Max(0.0f, sideExposureTimer - Time.deltaTime * 2.0f);
            }

            if (isSprintAudioHeard)
            {
                // 악몽 난이도 전용: 달리기 발소리를 감지해 마지막 위치로 추격
                lastKnownPlayerPosition = playerTarget.position;
                chaseMemoryTimer = chaseMemoryDuration;
                patrolPauseTimer = 0.0f;
                lastCatchWasAudio = true;
                currentState = MonsterState.Chasing;
                return;
            }

            if (currentState == MonsterState.Chasing)
            {
                // 플레이어가 정면 사각지대(±20°)로 파고들었거나 장애물 뒤로 숨으면 기억 타이머 감소
                chaseMemoryTimer -= Time.deltaTime;
                if (chaseMemoryTimer <= 0.0f)
                {
                    currentState = MonsterState.Searching;
                    searchTimer = searchDuration;
                    searchBaseYaw = transform.eulerAngles.y;
                }
            }
            else if (currentState == MonsterState.Searching)
            {
                searchTimer -= Time.deltaTime;
                if (searchTimer <= 0.0f)
                {
                    currentState = MonsterState.Patrolling;
                }
            }
            else if (currentState == MonsterState.Idle)
            {
                currentState = MonsterState.Patrolling;
            }
        }

        private void ExecuteAIBehavior()
        {
            switch (currentState)
            {
                case MonsterState.Patrolling:
                    ExecutePatrol();
                    break;

                case MonsterState.Chasing:
                    ExecuteChase();
                    CheckPlayerContact();
                    break;

                case MonsterState.Searching:
                    ExecuteSearch();
                    CheckPlayerContact();
                    break;
            }
        }

        private bool ChooseNextPatrolWaypoint()
        {
            if (patrolWaypoints == null || patrolWaypoints.Length == 0) return false;

            if (forcedNextWaypointIndex >= 0 && forcedNextWaypointIndex < patrolWaypoints.Length && patrolWaypoints[forcedNextWaypointIndex] != null)
            {
                lastVisitedWaypointB = lastVisitedWaypointA;
                lastVisitedWaypointA = currentWaypointIndex;
                currentWaypointIndex = forcedNextWaypointIndex;
                forcedNextWaypointIndex = -1;
                return true;
            }

            bool applySoftDirectorBias = enableDynamicRoam &&
                                         timeSincePlayerSpotted >= 18.0f &&
                                         playerTarget != null &&
                                         playerTarget.position.z >= safeZoneMaxZ &&
                                         (playerController == null || !playerController.IsInjured);

            bool excludeRecent = patrolWaypoints.Length >= 4;
            int chosen = PickWeightedPatrolWaypoint(excludeRecent, applySoftDirectorBias);
            if (chosen < 0 && excludeRecent)
            {
                chosen = PickWeightedPatrolWaypoint(false, applySoftDirectorBias);
            }

            if (chosen < 0) return false;
            lastVisitedWaypointB = lastVisitedWaypointA;
            lastVisitedWaypointA = currentWaypointIndex;
            currentWaypointIndex = chosen;
            return true;
        }

        private int PickWeightedPatrolWaypoint(bool excludeRecent, bool applySoftDirectorBias)
        {
            float totalWeight = 0.0f;
            int chosen = -1;
            Vector3 selfPos = transform.position;
            Vector3 playerPos = playerTarget != null ? playerTarget.position : Vector3.zero;

            for (int i = 0; i < patrolWaypoints.Length; i++)
            {
                Transform waypoint = patrolWaypoints[i];
                if (i == currentWaypointIndex || waypoint == null) continue;
                if (excludeRecent && (i == lastVisitedWaypointA || i == lastVisitedWaypointB)) continue;

                Vector3 wpPos = waypoint.position;
                Vector3 offset = wpPos - selfPos;
                offset.y = 0.0f;
                float distSq = offset.sqrMagnitude;
                if (distSq < 0.1225f) continue;

                float weight = 1.0f;
                if (enableDynamicRoam)
                {
                    // 권역 간 장거리 순찰을 장려해 단일 방/코너 맴돌기 방지
                    if (distSq >= 100.0f) weight *= 1.45f;
                    if (wpPos.z < safeZoneMaxZ) weight *= 0.10f;

                    if (applySoftDirectorBias)
                    {
                        float dx = wpPos.x - playerPos.x;
                        float dz = wpPos.z - playerPos.z;
                        float pDistSq = dx * dx + dz * dz;
                        // 플레이어 위치 자체가 아닌 7.5~19m 인접 복도 교차로에 소프트 가중치 부여 (공정 조우 유도)
                        if (pDistSq >= 56.25f && pDistSq <= 361.0f)
                        {
                            weight *= 2.65f;
                        }
                    }
                }

                totalWeight += weight;
                if (UnityEngine.Random.Range(0.0f, totalWeight) <= weight)
                {
                    chosen = i;
                }
            }

            return chosen;
        }

        private void ExecutePatrol()
        {
            if (currentVisionZone == MonsterVisionZone.SideVision)
            {
                timeSincePlayerSpotted = 0.0f;
            }
            else
            {
                timeSincePlayerSpotted += Time.deltaTime;
            }

            // 웨이포인트 도달 후 난이도별 짧은 정지/대기 리듬을 주어 정면 맹점 판독 및 4F 주사 타이밍을 제공
            if (patrolPauseTimer > 0.0f)
            {
                patrolPauseTimer = Mathf.Max(0.0f, patrolPauseTimer - Time.deltaTime);
                if (patrolScanActive && patrolScanDuration > 0.05f)
                {
                    float scanT = 1.0f - (patrolPauseTimer / patrolScanDuration);
                    float scanYaw = Mathf.Sin(scanT * Mathf.PI * 2.0f) * 34.0f;
                    Quaternion scanRot = Quaternion.Euler(0.0f, patrolScanYawBase + scanYaw, 0.0f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, scanRot, Time.deltaTime * (rotationSpeed * 0.65f));
                }
                if (patrolPauseTimer <= 0.0f)
                {
                    patrolScanActive = false;
                }
                return;
            }

            Vector3 targetPoint;

            if (patrolWaypoints != null && patrolWaypoints.Length > 0 && patrolWaypoints[currentWaypointIndex] != null)
            {
                targetPoint = patrolWaypoints[currentWaypointIndex].position;
                targetPoint.y = transform.position.y;

                if ((transform.position - targetPoint).sqrMagnitude < 0.25f)
                {
                    ChooseNextPatrolWaypoint();
                    float pause = patrolWaypointPauseSeconds * UnityEngine.Random.Range(0.65f, 1.35f);
                    patrolPauseTimer = pause;
                    patrolScanActive = enableDynamicRoam && UnityEngine.Random.value < 0.45f;
                    patrolScanYawBase = transform.eulerAngles.y;
                    patrolScanDuration = Mathf.Max(0.25f, pause);
                    return;
                }
            }
            else
            {
                // 웨이포인트 미지정 시 초기 스폰 위치 전후방 왕복 순찰
                Vector3 fwd = initialSpawnRotation * Vector3.forward;
                fwd.y = 0.0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();

                targetPoint = initialSpawnPosition + fwd * (defaultPatrolRadius * patrolDirection);
                targetPoint.y = transform.position.y;

                if ((transform.position - targetPoint).sqrMagnitude < 0.1225f)
                {
                    patrolDirection *= -1.0f;
                    patrolPauseTimer = patrolWaypointPauseSeconds;
                    return;
                }
            }

            Vector3 navTarget = GetNavigationTarget(transform.position, targetPoint);
            navTarget.y = transform.position.y;
            MoveAndRotateTowards(navTarget, patrolSpeed);
        }

        private void ExecuteChase()
        {
            timeSincePlayerSpotted = 0.0f;
            patrolScanActive = false;
            // 측면 시야에 노출 중이면 실시간 위치를, 정면 맹점/차폐에 들어갔다면 마지막 목격 위치를 추적
            if (currentVisionZone == MonsterVisionZone.SideVision || currentDistanceToPlayer <= proximityContactRadius)
            {
                lastKnownPlayerPosition = playerTarget.position;
            }

            Vector3 navTarget = GetNavigationTarget(transform.position, lastKnownPlayerPosition);
            navTarget.y = transform.position.y;

            float effectiveChaseSpeed = chaseSpeed;
            if (scriptedPursuitRemaining > 0f)
            {
                if (scriptedPursuitSpeedLimit > 0.1f)
                {
                    effectiveChaseSpeed = Mathf.Min(effectiveChaseSpeed, scriptedPursuitSpeedLimit);
                }
                if (scriptedPursuitRampDuration > 0.01f && scriptedPursuitRampTimer > 0.0f)
                {
                    scriptedPursuitRampTimer = Mathf.Max(0.0f, scriptedPursuitRampTimer - Time.deltaTime);
                    float rampT = 1.0f - (scriptedPursuitRampTimer / scriptedPursuitRampDuration);
                    effectiveChaseSpeed *= Mathf.Lerp(0.65f, 1.0f, Mathf.SmoothStep(0.0f, 1.0f, rampT));
                }
            }

            MoveAndRotateTowards(navTarget, effectiveChaseSpeed);
        }

        private void ExecuteSearch()
        {
            // 마지막 목격 방향에서 좌우로 고개를 저으며 측면 시야로 주변을 훑음
            float normalizedSearch = searchDuration > 0.01f ? (1.0f - (searchTimer / searchDuration)) : 0.0f;
            float scanYawOffset = Mathf.Sin(normalizedSearch * Mathf.PI * 2.0f) * 38.0f;
            Quaternion targetRot = Quaternion.Euler(0.0f, searchBaseYaw + scanYawOffset, 0.0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotationSpeed);
        }

        private void MoveAndRotateTowards(Vector3 targetPos, float speed)
        {
            Vector3 currentPos = transform.position;
            Vector3 diff = targetPos - currentPos;
            diff.y = 0.0f;
            float dist = diff.magnitude;

            if (dist > 0.045f)
            {
                Vector3 dir = diff / dist;
                float strideCadence = currentState == MonsterState.Patrolling
                    ? 1f + .14f * Mathf.Sin(patrolPhase) * patrolPoseWeight : 1f;
                float stepDist = Mathf.Min(dist, speed * strideCadence * Time.deltaTime);

                // 이동 직전 벽/기둥 충돌을 사전에 차단하고 접촉면 따라 슬라이딩 (순찰·추격 공통 벽 관통 방지)
                Vector3 probeOrigin = currentPos + Vector3.up * 0.95f;
                if (Physics.SphereCast(probeOrigin, 0.36f, dir, out RaycastHit hit, stepDist + 0.20f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Transform ht = hit.transform;
                    if (ht != transform && !ht.IsChildOf(transform) &&
                        (playerTarget == null || (ht != playerTarget && !ht.IsChildOf(playerTarget))) &&
                        !ht.TryGetComponent<Keycard>(out _))
                    {
                        Vector3 slide = Vector3.ProjectOnPlane(dir, hit.normal);
                        slide.y = 0.0f;
                        if (slide.sqrMagnitude > 0.01f)
                        {
                            dir = slide.normalized;
                            stepDist *= 0.85f;
                        }
                        else
                        {
                            stepDist = 0.0f;
                        }
                    }
                }

                if (stepDist > 0.0001f)
                {
                    Quaternion lookRot = Quaternion.LookRotation(dir, Vector3.up);
                    bool hasAnimator = monsterAnimator != null && monsterAnimator.runtimeAnimatorController != null;
                    if (hasAnimator)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, Time.deltaTime * rotationSpeed);
                    }
                    else
                    {
                        walkCyclePhase += Time.deltaTime * (speed * 2.6f);
                        float gaitRoll = Mathf.Sin(walkCyclePhase) * 3.4f;
                        float gaitPitch = Mathf.Abs(Mathf.Cos(walkCyclePhase)) * 2.2f;
                        Quaternion targetRot = lookRot * Quaternion.Euler(gaitPitch, 0.0f, gaitRoll);
                        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotationSpeed);
                    }

                    if (currentState == MonsterState.Patrolling)
                    {
                        // 새 순찰 지점이 옆/뒤쪽이면 먼저 돌고 난 뒤 진행한다. 추격 이동에는 적용하지 않는다.
                        float facing = Vector3.Dot(transform.forward, dir);
                        float alignment = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, facing));
                        stepDist *= alignment;
                    }

                    Vector3 nextPos = currentPos + dir * stepDist;
                    if (blockedCabinApproach is Bounds cabin)
                    {
                        nextPos = ClampPositionOutsideCabinXZ(currentPos, nextPos, cabin);
                        stepDist = Vector2.Distance(new Vector2(currentPos.x, currentPos.z), new Vector2(nextPos.x, nextPos.z));
                    }

                    currentMoveSpeed = Time.deltaTime > 0.0001f ? (stepDist / Time.deltaTime) : 0f;
                    nextPos.y = initialSpawnPosition.y;
                    transform.position = nextPos;
                }
            }
        }

        private static bool ContainsXZ(Bounds bounds, Vector3 point)
        {
            return point.x >= bounds.min.x && point.x <= bounds.max.x &&
                   point.z >= bounds.min.z && point.z <= bounds.max.z;
        }

        private static Vector3 ClampPositionOutsideCabinXZ(Vector3 currentPos, Vector3 candidatePos, Bounds cabin)
        {
            const float margin = 0.03f;
            bool currentInside = ContainsXZ(cabin, currentPos);
            bool candidateInside = ContainsXZ(cabin, candidatePos);

            if (!currentInside && !candidateInside)
            {
                Vector3 delta = candidatePos - currentPos;
                delta.y = 0.0f;
                float dist = delta.magnitude;
                if (dist > 0.0001f)
                {
                    Vector3 rayOrigin = new Vector3(currentPos.x, cabin.center.y, currentPos.z);
                    if (cabin.IntersectRay(new Ray(rayOrigin, delta / dist), out float entryDistance) && entryDistance <= dist)
                    {
                        float safeDist = Mathf.Max(0.0f, entryDistance - margin);
                        return currentPos + (delta / dist) * safeDist;
                    }
                }
                return candidatePos;
            }

            // 경계 내부 진입 시도 또는 이미 경계에 걸친 경우 가장 가까운 외부 면으로 강제 제한
            Vector3 refPoint = candidateInside ? candidatePos : currentPos;
            float distLeft = Mathf.Abs(refPoint.x - cabin.min.x);
            float distRight = Mathf.Abs(cabin.max.x - refPoint.x);
            float distBack = Mathf.Abs(refPoint.z - cabin.min.z);
            float distFront = Mathf.Abs(cabin.max.z - refPoint.z);

            float minDist = distLeft;
            Vector3 clamped = new Vector3(cabin.min.x - margin, refPoint.y, refPoint.z);
            if (distRight < minDist)
            {
                minDist = distRight;
                clamped = new Vector3(cabin.max.x + margin, refPoint.y, refPoint.z);
            }
            if (distBack < minDist)
            {
                minDist = distBack;
                clamped = new Vector3(refPoint.x, refPoint.y, cabin.min.z - margin);
            }
            if (distFront < minDist)
            {
                clamped = new Vector3(refPoint.x, refPoint.y, cabin.max.z + margin);
            }

            if (!currentInside)
            {
                Vector3 rayOrigin = new Vector3(currentPos.x, cabin.center.y, currentPos.z);
                Vector3 delta = candidatePos - currentPos;
                delta.y = 0.0f;
                float dist = delta.magnitude;
                if (dist > 0.0001f && cabin.IntersectRay(new Ray(rayOrigin, delta / dist), out float entryDistance))
                {
                    float safeDist = Mathf.Clamp(entryDistance - margin, 0.0f, dist);
                    return currentPos + (delta / dist) * safeDist;
                }
                return currentPos;
            }

            return clamped;
        }

        /// <summary>
        /// 3층 도착 시 복도 끝 정면 시야에서 괴물과 첫 조우하는 연출을 트리거합니다.
        /// </summary>
        internal void TriggerFirstEncounter(Vector3 junction, Vector3 westExit, int resumeWaypoint)
        {
            if (currentState == MonsterState.Defeated) return;
            firstEncounterWestExit = westExit;
            firstEncounterResumeWaypoint = resumeWaypoint;
            firstEncounterWalkingWest = false;
            firstEncounterHeadYaw = 0f;
            firstEncounterLookDirection = Mathf.Sign(Vector3.Dot(transform.right, westExit - junction));
            if (PlanFirstEncounterLeg(junction))
            {
                firstEncounterElapsed = 0f;
                currentState = MonsterState.Idle;
                currentMoveSpeed = 0f;
                SyncAnimatorParameters(0f);
            }
            else
            {
                FinishFirstEncounterWalk();
            }
            playerController?.TriggerFirstEncounterZoom(0.95f, 0.22f);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.MonsterBreath, transform.position + Vector3.up * 1.55f,
                0.72f, 24f, 0.78f, 0.88f);
            FloorTransitionManager.Instance?.RecordFirstEncounterSeen();
            OnFirstEncounterTriggered?.Invoke();
        }

        private bool PlanFirstEncounterLeg(Vector3 destination)
        {
            activeNavNodeIndex = 0;
            return navGrid != null && navGrid.ComputePath(transform.position, destination, activeNavPath) &&
                (activeNavPath[activeNavPath.Count - 1] - destination).sqrMagnitude <= 0.64f;
        }

        private void UpdateFirstEncounterWalk()
        {
            firstEncounterElapsed += Time.deltaTime;
            if (firstEncounterElapsed < FirstEncounterHeadTurnSeconds)
            {
                firstEncounterHeadYaw = Mathf.SmoothStep(0f, 32f, firstEncounterElapsed / FirstEncounterHeadTurnSeconds) *
                    firstEncounterLookDirection;
                return;
            }

            float walkingTime = firstEncounterElapsed - FirstEncounterHeadTurnSeconds;
            firstEncounterHeadYaw = Mathf.SmoothStep(32f, 0f, Mathf.Clamp01(walkingTime / FirstEncounterHeadRelaxSeconds)) *
                firstEncounterLookDirection;
            currentState = MonsterState.Patrolling;
            currentMoveSpeed = 0f;
            if (walkingTime > 12f || activeNavNodeIndex >= activeNavPath.Count)
            {
                FinishFirstEncounterWalk();
                return;
            }

            Vector3 currentPos = transform.position;
            if ((activeNavPath[activeNavNodeIndex] - currentPos).sqrMagnitude <= 0.0144f)
            {
                activeNavNodeIndex++;
                if (activeNavNodeIndex >= activeNavPath.Count)
                {
                    if (firstEncounterWalkingWest || !PlanFirstEncounterLeg(firstEncounterWestExit))
                    {
                        FinishFirstEncounterWalk();
                        return;
                    }
                    firstEncounterWalkingWest = true;
                }
            }

            float speed = FirstEncounterWalkSpeed * Mathf.Lerp(.48f, 1f, Mathf.Clamp01(walkingTime / .42f));
            MoveAndRotateTowards(activeNavPath[activeNavNodeIndex], speed);
            SyncAnimatorParameters(currentMoveSpeed);
            UpdateMonsterSpatialAudio(currentMoveSpeed);
        }

        private void FinishFirstEncounterWalk()
        {
            firstEncounterElapsed = -1f;
            firstEncounterHeadYaw = 0f;
            currentState = MonsterState.Patrolling;
            if (patrolWaypoints != null && firstEncounterResumeWaypoint < patrolWaypoints.Length)
                currentWaypointIndex = firstEncounterResumeWaypoint;
            activeNavPath.Clear();
            activeNavNodeIndex = 0;
            repathTimer = 0f;
            stuckCheckAnchorPos = transform.position;
            stuckCheckTimer = 0f;
        }

        /// <summary>
        /// 후반부 4층에서 플레이어가 괴물의 정면 사각지대(맹점, ±20° 이내)로 접근해 변이 세포 괴사 약물 주사기를 주입합니다.
        /// 성공 시 괴물이 처치(Defeated)되고 옥상 열쇠가 활성화/드롭됩니다.
        /// </summary>
        public bool TryInjectNecrosisSyringe()
        {
            if (!CanInteract())
            {
                return false;
            }

            currentState = MonsterState.Defeated;
            currentVisionZone = MonsterVisionZone.Occluded;
            currentDistanceToPlayer = 999.0f;
            currentAngleToPlayer = 180.0f;
            sideExposureTimer = 0.0f;
            chaseMemoryTimer = 0.0f;
            currentFocusTimer = 0.0f;
            currentMoveSpeed = 0.0f;
            activeNavPath.Clear();
            if (gazeDetector != null && gazeDetector.MonsterTarget == transform)
            {
                gazeDetector.EvaluateGaze();
            }
            hasDroppedRooftopKey = true;

            bool hasAnimator = monsterAnimator != null && monsterAnimator.runtimeAnimatorController != null;
            if (hasAnimator)
            {
                monsterAnimator.SetInteger(AnimStateHash, 4);
                monsterAnimator.SetFloat(AnimSpeedHash, 0.0f);
                monsterAnimator.SetTrigger(AnimSyringeHitHash);
            }
            else
            {
                transform.rotation = Quaternion.Euler(86.0f, transform.eulerAngles.y, 0.0f);
                transform.position = new Vector3(transform.position.x, 0.25f, transform.position.z);
            }

            Collider monsterCol = GetComponent<Collider>();
            if (monsterCol != null)
            {
                monsterCol.enabled = false;
            }

            if (rooftopKeyObject != null)
            {
                Vector3 dropPos = new Vector3(transform.position.x, 0.24f, transform.position.z) + transform.forward * 0.60f + transform.right * 0.45f;
                if (navGrid != null && navGrid.IsBuilt && navGrid.TrySnapToNearestWalkable(dropPos, out Vector3 safeDrop, 6))
                {
                    dropPos = new Vector3(safeDrop.x, 0.24f, safeDrop.z);
                }
                rooftopKeyObject.transform.position = dropPos;
                rooftopKeyObject.SetActive(true);
            }

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.SyringeInjectDefeat, transform.position, 0.95f, 18.0f, 0.96f, 1.04f);
            PlayerViewmodelController.ActiveInstance?.PlaySyringeInjectCutscene(transform);
            FloorTransitionManager.Instance?.RecordMonsterDefeated();
            OnMonsterDefeated?.Invoke();
            return true;
        }

        private static bool ShouldRecalculateNavigation(float timeRemaining, float goalShiftSquared,
            MonsterState plannedState, MonsterState activeState)
        {
            return timeRemaining <= 0f || goalShiftSquared > 0.36f || plannedState != activeState;
        }

        private Vector3 GetNavigationTarget(Vector3 currentPos, Vector3 desiredGoal)
        {
            if (blockedCabinApproach is Bounds blockedGoalCabin && ContainsXZ(blockedGoalCabin, desiredGoal))
            {
                desiredGoal = ClampPositionOutsideCabinXZ(currentPos, desiredGoal, blockedGoalCabin);
            }

            // 1. 런타임 물리 샘플링 A* 내비게이션 그리드 경로 탐색 (U자형 장애물·문틀·코너 우회)
            if (navGrid != null && navGrid.IsBuilt && navGrid.WalkableCellCount > 0)
            {
                // 끼임 감지(Stuck Recovery): 0.75초간 0.16m 미만 이동 시 강제 경로 재탐색 및 순찰 웨이포인트 전환
                stuckCheckTimer += Time.deltaTime;
                if (stuckCheckTimer >= 0.75f)
                {
                    float movedSq = (currentPos - stuckCheckAnchorPos).sqrMagnitude;
                    stuckCheckAnchorPos = currentPos;
                    stuckCheckTimer = 0.0f;

                    if (movedSq < 0.0256f)
                    {
                        consecutiveStuckCount++;
                        repathTimer = 0.0f;
                        activeNavPath.Clear();

                        if (currentState == MonsterState.Patrolling && consecutiveStuckCount >= 2 &&
                            patrolWaypoints != null && patrolWaypoints.Length > 1)
                        {
                            if (ChooseNextPatrolWaypoint())
                            {
                                desiredGoal = patrolWaypoints[currentWaypointIndex].position;
                                desiredGoal.y = currentPos.y;
                            }
                            consecutiveStuckCount = 0;
                        }
                        else if (currentState == MonsterState.Chasing && consecutiveStuckCount >= 2)
                        {
                            // 추격 중 문틀·코너에 끼인 경우 가장 가까운 보행 가능 셀로 미세 이탈 후 즉시 재탐색
                            if (navGrid.TrySnapToNearestWalkable(currentPos, out Vector3 snapped, 6))
                            {
                                Vector3 escapePos = new Vector3(snapped.x, currentPos.y, snapped.z);
                                if (!(blockedCabinApproach is Bounds blockedCabin && ContainsXZ(blockedCabin, escapePos)))
                                {
                                    transform.position = Vector3.MoveTowards(currentPos, escapePos, 0.35f);
                                    currentPos = transform.position;
                                }
                            }
                            consecutiveStuckCount = 0;
                        }
                    }
                    else
                    {
                        consecutiveStuckCount = 0;
                    }
                }

                float goalShiftSq = (desiredGoal - lastNavGoalPosition).sqrMagnitude;
                // 실패한 경로의 빈 목록 때문에 매 프레임 A*를 재호출하던 문제를 방지한다.
                // 목적지/상태가 바뀌거나 끼임 감지로 타이머가 초기화되면 즉시 재탐색한다.
                if (ShouldRecalculateNavigation(repathTimer, goalShiftSq, lastNavigationPlanState, currentState))
                {
                    lastNavGoalPosition = desiredGoal;
                    lastNavigationPlanState = currentState;
                    activeNavNodeIndex = 0;
                    if (navGrid.ComputePath(currentPos, desiredGoal, activeNavPath))
                    {
                        // 고정 순찰 목적지는 오래 재사용한다. 추격 반응성과 끼임 감지는 기존 그대로.
                        repathTimer = currentState == MonsterState.Chasing ? 0.22f : 1.50f;
                    }
                    else
                    {
                        repathTimer = 0.35f;
                    }
                }

                while (activeNavNodeIndex < activeNavPath.Count)
                {
                    Vector3 waypoint = activeNavPath[activeNavNodeIndex];
                    float dx = waypoint.x - currentPos.x;
                    float dz = waypoint.z - currentPos.z;
                    if ((dx * dx + dz * dz) <= 0.1444f && activeNavNodeIndex < activeNavPath.Count - 1)
                    {
                        activeNavNodeIndex++;
                        continue;
                    }
                    return waypoint;
                }
            }

            // 2. 폴백: 그리드 미구축·경로 불가 시 전방 SphereCast 장애물 회피 슬라이딩
            Vector3 toGoal = desiredGoal - currentPos;
            float dist = toGoal.magnitude;
            if (dist < 0.01f) return desiredGoal;

            if (dist > 1.2f)
            {
                Vector3 dir = toGoal / dist;
                if (Physics.SphereCast(currentPos + Vector3.up * 0.8f + dir * 0.55f, 0.35f, dir, out RaycastHit hit, dist - 1.1f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Transform hitTransform = hit.transform;
                    if (hitTransform != playerTarget && !hitTransform.IsChildOf(playerTarget) &&
                        hitTransform != transform && !hitTransform.IsChildOf(transform) &&
                        !hitTransform.TryGetComponent<Keycard>(out _))
                    {
                        Vector3 slideDir = Vector3.ProjectOnPlane(dir, hit.normal);
                        if (slideDir.sqrMagnitude > 0.001f)
                        {
                            slideDir.Normalize();
                        }
                        else
                        {
                            slideDir = new Vector3(-dir.z, 0.0f, dir.x);
                        }
                        return currentPos + slideDir * 2.5f;
                    }
                }
            }

            return desiredGoal;
        }

        private void CheckPlayerContact()
        {
            if (currentState == MonsterState.Defeated || recoilStunTimer > 0.0f) return;

            Vector3 monsterPos = transform.position;
            Vector3 playerPos = playerTarget.position;
            if (protectedCabin is Bounds safeCabin && ContainsXZ(safeCabin, playerPos)) return;
            monsterPos.y = 0.0f;
            playerPos.y = 0.0f;

            float dx = monsterPos.x - playerPos.x;
            float dz = monsterPos.z - playerPos.z;
            if ((dx * dx + dz * dz) <= (attackDistance * attackDistance))
            {
                if (catchCooldownTimer > 0.0f) return;

                // 탐색/표준 난이도: 1회 접촉 시 즉사 대신 부상 유예 + 괴물 경직으로 반격/이탈 기회 부여
                ScotomaDifficultyProfile diff = ScotomaUserSettings.CurrentDifficultyProfile;
                if (diff.MaxPlayerHitsBeforeDeath >= 2 &&
                    playerController != null &&
                    playerController.TrySurviveMonsterHit(transform.position, diff.InjuryRecoverySeconds))
                {
                    float grace = Mathf.Max(1.5f, diff.InjuryStaggerGraceSeconds);
                    catchCooldownTimer = grace;
                    recoilStunTimer = grace;
                    scriptedPursuitRemaining = 0f;
                    scriptedPursuitSpeedLimit = -1.0f;
                    scriptedPursuitRampTimer = 0.0f;
                    scriptedPursuitRampDuration = 0.0f;
                    chaseMemoryTimer = 0.0f;
                    currentState = MonsterState.Searching;
                    searchTimer = searchDuration;
                    searchBaseYaw = transform.eulerAngles.y;
                    OnPlayerInjured?.Invoke();
                    return;
                }

                catchCooldownTimer = 1.5f;

                lastCatchWasProximity = !lastCatchWasAudio &&
                                        ((currentVisionZone != MonsterVisionZone.SideVision) ||
                                        (currentDistanceToPlayer <= proximityContactRadius && sideExposureTimer < detectionReactionDelay));

                // 단일 사망 상태 머신: 시나리오 컨트롤러(OnPlayerCaught 구독자) 우선, 단독 테스트 시 PauseAndOptionsUI GameOver
                if (OnPlayerCaught != null)
                {
                    OnPlayerCaught.Invoke();
                }
                else
                {
                    PauseAndOptionsUI.EnsureInstance()?.ShowGameOver(
                        lastCatchWasAudio
                            ? ScotomaLocalization.Get("gameover.caught_audio", "달리는 발소리가 변이체에게 들켰습니다.\n가까울 때는 걷거나 몸을 낮춰 이동하세요.")
                            : lastCatchWasProximity
                                ? ScotomaLocalization.Get("gameover.caught_proximity", "변이체와 너무 가까이 부딪혀 발각되었습니다.\n거리를 두고 움직이세요.")
                                : ScotomaLocalization.Get("gameover.caught_vision", "변이체의 시야에 노출되었습니다.\n엄폐물과 사각지대를 활용해 피하세요."),
                        null);
                }
            }
        }

        /// <summary>
        /// 씬 무재로드 즉시 재시작 연동 초기화
        /// </summary>
        public void ResetMonster(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            RestoreAnimatedPatrolPose();
            patrolPoseWeight = 0f;
            patrolPhase = 0f;
            firstEncounterElapsed = -1f;
            firstEncounterHeadYaw = 0f;
            playingCapture = false;
            scriptedPursuitRemaining = 0f;
            scriptedPursuitSpeedLimit = -1.0f;
            scriptedPursuitRampTimer = 0.0f;
            scriptedPursuitRampDuration = 0.0f;
            patrolMovementGrace = 0f;
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            lastKnownPlayerPosition = spawnPosition;
            stuckCheckAnchorPos = spawnPosition;
            stuckCheckTimer = 0.0f;
            consecutiveStuckCount = 0;
            activeNavPath.Clear();
            activeNavNodeIndex = 0;
            repathTimer = 0.0f;
            currentState = MonsterState.Patrolling;
            currentVisionZone = MonsterVisionZone.Occluded;
            sideExposureTimer = 0.0f;
            chaseMemoryTimer = 0.0f;
            searchTimer = 0.0f;
            currentFocusTimer = 0.0f;
            currentWaypointIndex = 0;
            lastVisitedWaypointA = -1;
            lastVisitedWaypointB = -1;
            forcedNextWaypointIndex = -1;
            timeSincePlayerSpotted = 0.0f;
            patrolScanActive = false;
            patrolDirection = 1.0f;
            patrolPauseTimer = 0.0f;
            recoilStunTimer = 0.0f;
            catchCooldownTimer = 0.0f;
            hasDroppedRooftopKey = false;
            lastCatchWasProximity = false;
            lastCatchWasAudio = false;

            Collider monsterCol = GetComponent<Collider>();
            if (monsterCol != null)
            {
                monsterCol.enabled = true;
            }

            if (rooftopKeyObject != null)
            {
                rooftopKeyObject.SetActive(false);
            }

            if (monsterAnimator != null && monsterAnimator.runtimeAnimatorController != null)
            {
                monsterAnimator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                monsterAnimator.ResetTrigger(AnimFirstEncounterHash);
                monsterAnimator.ResetTrigger(AnimSyringeHitHash);
                monsterAnimator.ResetTrigger(AnimDeathHash);
                monsterAnimator.SetInteger(AnimStateHash, 1);
                monsterAnimator.SetFloat(AnimSpeedHash, 0.0f);
                monsterAnimator.SetFloat(AnimPatrolSpeedHash, 0.0f);
                monsterAnimator.Play("Patrol", 0, 0.0f);
            }

            ApplyDifficultyProfile(ScotomaUserSettings.CurrentDifficultyProfile);
            ApplyEscalation(0);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            Vector3 fwd = transform.forward;
            fwd.y = 0.0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            // 1. 정면 사각지대(맹점 Scotoma: ±20°) 경계 시각화 (시안색)
            Gizmos.color = Color.cyan;
            Vector3 blindRight = Quaternion.Euler(0.0f, frontBlindHalfAngle, 0.0f) * fwd;
            Vector3 blindLeft = Quaternion.Euler(0.0f, -frontBlindHalfAngle, 0.0f) * fwd;
            Gizmos.DrawRay(origin, blindRight * maxSideVisionRange);
            Gizmos.DrawRay(origin, blindLeft * maxSideVisionRange);

            // 2. 좌우 측면 초광각 감지 구역(±20° ~ ±160°) 경계 시각화 (적색)
            Gizmos.color = Color.red;
            Vector3 sideRightEnd = Quaternion.Euler(0.0f, rearBlindStartAngle, 0.0f) * fwd;
            Vector3 sideLeftEnd = Quaternion.Euler(0.0f, -rearBlindStartAngle, 0.0f) * fwd;
            Gizmos.DrawRay(origin, sideRightEnd * maxSideVisionRange);
            Gizmos.DrawRay(origin, sideLeftEnd * maxSideVisionRange);

            // 3. 근접 접촉 감지 반경 (1.5m, 마젠타색)
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(transform.position, proximityContactRadius);

            // 4. 4F 클라이맥스 정면 사각지대 괴사 약물 주사 가능 거리 (2.45m, 녹색)
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, syringeInjectRange);

            // 5. 활성 A* 내비게이션 경로 시각화 (황색)
            if (activeNavPath != null && activeNavPath.Count > 0)
            {
                Gizmos.color = Color.yellow;
                Vector3 prev = transform.position + Vector3.up * 0.25f;
                for (int i = activeNavNodeIndex; i < activeNavPath.Count; i++)
                {
                    Vector3 nodePos = activeNavPath[i] + Vector3.up * 0.25f;
                    Gizmos.DrawLine(prev, nodePos);
                    Gizmos.DrawWireSphere(nodePos, 0.14f);
                    prev = nodePos;
                }
            }
        }
    }
}
