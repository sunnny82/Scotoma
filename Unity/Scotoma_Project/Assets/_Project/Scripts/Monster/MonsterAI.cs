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

        [Header("Lateral Vision & Blind Spot (Scotoma) Settings")]
        [SerializeField] private float frontBlindHalfAngle = 20.0f;      // 정면 중앙 맹점 반각 (±20° 이내 미감지)
        [SerializeField] private float rearBlindStartAngle = 160.0f;     // 후방 사각지대 시작각 (>160° 미감지)
        [SerializeField] private float maxSideVisionRange = 18.0f;       // 좌우 측면 시야 최대 감지 거리(m)
        [SerializeField] private float proximityContactRadius = 1.5f;    // 사각지대 무관 근접 접촉 감지 반경(m)
        [SerializeField] private float detectionReactionDelay = 0.20f;   // 측면 시야 노출 후 추격 전환 반응 시간(초)
        [SerializeField] private bool reactsToSound = false;             // 청각 반응 여부 (기획 확정: false, 소음에 무반응)

        [Header("Movement & Patrol Settings")]
        [SerializeField] private float patrolSpeed = 2.4f;               // 평상시 순찰 이동 속도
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
        [SerializeField] private float syringeInjectRange = 2.65f;       // 정면 맹점에서 주사 가능한 최대 거리 (PlayerInteractor 2.35m + 반경 0.38m 정합)
        [SerializeField] private float syringeHoldDuration = 0.25f;      // 주사기 주입 홀드 시간 (접근 중 부당한 즉사 방지 밸런스)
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
        private Quaternion initialSpawnRotation;
        private Vector3 lastKnownPlayerPosition;
        private int currentWaypointIndex = 0;
        private float patrolDirection = 1.0f;
        private float searchBaseYaw = 0.0f;
        private float catchCooldownTimer = 0.0f;
        private float walkCyclePhase = 0.0f;
        private PlayerController playerController;
        private Camera cachedPlayerCamera;
        private bool lastCatchWasProximity = false;

        // 런타임 물리 기반 A* 그리드 내비게이션(G1-02) 및 0-GC 차폐 폴백 버퍼
        private RuntimeFloorNavGrid navGrid;
        private readonly List<Vector3> activeNavPath = new List<Vector3>(32);
        private readonly RaycastHit[] fallbackLosHits = new RaycastHit[12];
        private int activeNavNodeIndex = 0;
        private Vector3 lastNavGoalPosition;
        private float repathTimer = 0.0f;
        private Vector3 stuckCheckAnchorPos;
        private float stuckCheckTimer = 0.0f;
        private int consecutiveStuckCount = 0;

        public event Action OnMonsterDefeated;
        public event Action OnFirstEncounterTriggered;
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
            if (currentState == MonsterState.Defeated)
            {
                return string.Empty;
            }
            return "[E] 정면 사각지대 기습: 변이 세포 괴사 약물 주사";
        }

        public bool CanInteract()
        {
            if (currentState == MonsterState.Defeated || !canBeInjectedWithSyringe || playerTarget == null)
            {
                return false;
            }

            if (requirePlayerHasSyringeFlag && !playerHasNecrosisSyringe)
            {
                return false;
            }

            // 반드시 괴물의 정면 사각지대(맹점: ±20° 이내)에서 주사 거리(2.45m) 이내로 접근했을 때만 처치 가능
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
            MonsterState initialState = MonsterState.Patrolling)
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
            lastKnownPlayerPosition = transform.position;
            stuckCheckAnchorPos = transform.position;
            stuckCheckTimer = 0.0f;
            consecutiveStuckCount = 0;
            currentWaypointIndex = 0;
            currentState = initialState;
            catchCooldownTimer = 0.0f;
            activeNavPath.Clear();
            activeNavNodeIndex = 0;
            repathTimer = 0.0f;

            if (gazeDetector != null)
            {
                gazeDetector.ConfigureMonsterVision(
                    transform,
                    frontBlindHalfAngle,
                    rearBlindStartAngle,
                    maxSideVisionRange,
                    proximityContactRadius);
            }

            RebuildRuntimeNavGrid();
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

            if (gazeDetector != null)
            {
                gazeDetector.ConfigureMonsterVision(
                    transform,
                    frontBlindHalfAngle,
                    rearBlindStartAngle,
                    maxSideVisionRange,
                    proximityContactRadius);
            }

            ApplyEscalation(0);
        }

        private void Start()
        {
            if (navGrid == null || !navGrid.IsBuilt)
            {
                RebuildRuntimeNavGrid();
            }
        }

        public void RebuildRuntimeNavGrid()
        {
            navGrid = new RuntimeFloorNavGrid(initialSpawnPosition, 28.0f, 28.0f, 0.42f, 0.30f);
            navGrid.BuildFromPhysics(transform, playerTarget);
            activeNavPath.Clear();
            activeNavNodeIndex = 0;
            repathTimer = 0.0f;
        }

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnKeycardCountChanged += ApplyEscalation;
                ApplyEscalation(GameManager.Instance.CollectedKeycards);
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnKeycardCountChanged -= ApplyEscalation;
            }
        }

        public void ApplyEscalation(int keycardCount)
        {
            currentEscalationLevel = Mathf.Max(0, keycardCount);
            chaseSpeed = baseChaseSpeed + (currentEscalationLevel * speedIncreasePerKeycard);
            focusTeleportDelay = Mathf.Max(minFocusTeleportDelay, baseFocusTeleportDelay - (currentEscalationLevel * focusDelayDecreasePerKeycard));
        }

        private void Update()
        {
            if (PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen)
            {
                return;
            }

            if (catchCooldownTimer > 0.0f)
            {
                catchCooldownTimer = Mathf.Max(0.0f, catchCooldownTimer - Time.deltaTime);
            }

            if (repathTimer > 0.0f)
            {
                repathTimer = Mathf.Max(0.0f, repathTimer - Time.deltaTime);
            }

            if (currentState == MonsterState.Defeated)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (playerTarget == null) return;

            EvaluateLateralVisionAndProximity();
            UpdateAIStateMachine();
            ExecuteAIBehavior();
        }

        /// <summary>
        /// 괴물 기준 정면 맹점(±20°), 좌우 측면 시야(20°~160°), 후방 사각지대(>160°) 및 근접 접촉(1.5m) 여부를 판정합니다.
        /// GazeDetector를 단일 진실 공급원(Single Source of Truth)으로 참조하여 웅크리기 엄폐 시 LOS 불일치를 차단합니다.
        /// 청각(발소리 등 소음)에는 일절 반응하지 않습니다.
        /// </summary>
        private void EvaluateLateralVisionAndProximity()
        {
            if (gazeDetector != null && gazeDetector.MonsterTarget == transform)
            {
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
            bool isProximityTriggered = (currentVisionZone != MonsterVisionZone.Occluded) &&
                                        (currentDistanceToPlayer <= proximityContactRadius);

            bool isSideVisionExposed = (currentVisionZone == MonsterVisionZone.SideVision) &&
                                       (currentDistanceToPlayer <= maxSideVisionRange);

            if (isProximityTriggered)
            {
                // 사각지대 여부와 무관하게 일정 거리(1.5m) 이내 근접 접촉 시 즉시 반응 및 추격
                lastKnownPlayerPosition = playerTarget.position;
                chaseMemoryTimer = chaseMemoryDuration;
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
                    currentState = MonsterState.Chasing;
                    return;
                }
            }
            else
            {
                sideExposureTimer = Mathf.Max(0.0f, sideExposureTimer - Time.deltaTime * 2.0f);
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

        private void ExecutePatrol()
        {
            Vector3 targetPoint;

            if (patrolWaypoints != null && patrolWaypoints.Length > 0 && patrolWaypoints[currentWaypointIndex] != null)
            {
                targetPoint = patrolWaypoints[currentWaypointIndex].position;
                targetPoint.y = transform.position.y;

                if ((transform.position - targetPoint).sqrMagnitude < 0.1225f)
                {
                    currentWaypointIndex = (currentWaypointIndex + 1) % patrolWaypoints.Length;
                    targetPoint = patrolWaypoints[currentWaypointIndex].position;
                    targetPoint.y = transform.position.y;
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
                    targetPoint = initialSpawnPosition + fwd * (defaultPatrolRadius * patrolDirection);
                    targetPoint.y = transform.position.y;
                }
            }

            Vector3 navTarget = GetNavigationTarget(transform.position, targetPoint);
            navTarget.y = transform.position.y;
            MoveAndRotateTowards(navTarget, patrolSpeed);
        }

        private void ExecuteChase()
        {
            // 측면 시야에 노출 중이면 실시간 위치를, 정면 맹점/차폐에 들어갔다면 마지막 목격 위치를 추적
            if (currentVisionZone == MonsterVisionZone.SideVision || currentDistanceToPlayer <= proximityContactRadius)
            {
                lastKnownPlayerPosition = playerTarget.position;
            }

            Vector3 navTarget = GetNavigationTarget(transform.position, lastKnownPlayerPosition);
            navTarget.y = transform.position.y;

            MoveAndRotateTowards(navTarget, chaseSpeed);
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
                float stepDist = Mathf.Min(dist, speed * Time.deltaTime);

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
                    // 기괴한 보행 흔들림(Procedural Gait Sway)으로 정적인 캡슐 느낌 해소
                    walkCyclePhase += Time.deltaTime * (speed * 2.6f);
                    float gaitRoll = Mathf.Sin(walkCyclePhase) * 3.4f;
                    float gaitPitch = Mathf.Abs(Mathf.Cos(walkCyclePhase)) * 2.2f;
                    Quaternion lookRot = Quaternion.LookRotation(dir, Vector3.up);
                    Quaternion targetRot = lookRot * Quaternion.Euler(gaitPitch, 0.0f, gaitRoll);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotationSpeed);

                    Vector3 nextPos = currentPos + dir * stepDist;
                    nextPos.y = initialSpawnPosition.y;
                    transform.position = nextPos;
                }
            }
        }

        /// <summary>
        /// 3층 도착 시 복도 끝 정면 시야에서 괴물과 첫 조우하는 연출을 트리거합니다.
        /// </summary>
        public void TriggerFirstEncounter()
        {
            if (currentState == MonsterState.Defeated) return;
            currentState = MonsterState.Patrolling;
            if (playerController != null)
            {
                playerController.TriggerFirstEncounterZoom();
            }
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.FirstEncounterStinger, 0.95f, 0.98f, 1.02f);
            FloorTransitionManager.Instance?.RecordFirstEncounterSeen();
            OnFirstEncounterTriggered?.Invoke();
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
            hasDroppedRooftopKey = true;

            // 처치 시 괴물 본체를 바닥으로 쓰러뜨리고 콜라이더를 비활성화해 드롭된 옥상 열쇠 회수를 방해하지 않도록 처리
            transform.rotation = Quaternion.Euler(86.0f, transform.eulerAngles.y, 0.0f);
            transform.position = new Vector3(transform.position.x, 0.25f, transform.position.z);
            Collider monsterCol = GetComponent<Collider>();
            if (monsterCol != null)
            {
                monsterCol.enabled = false;
            }

            if (rooftopKeyObject != null)
            {
                rooftopKeyObject.transform.position = new Vector3(transform.position.x, 0.24f, transform.position.z) + transform.up * 0.55f;
                rooftopKeyObject.SetActive(true);
            }

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.SyringeInjectDefeat, transform.position, 0.95f, 18.0f, 0.96f, 1.04f);
            FloorTransitionManager.Instance?.RecordMonsterDefeated();
            OnMonsterDefeated?.Invoke();
            return true;
        }

        private Vector3 GetNavigationTarget(Vector3 currentPos, Vector3 desiredGoal)
        {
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
                            currentWaypointIndex = (currentWaypointIndex + 1) % patrolWaypoints.Length;
                            desiredGoal = patrolWaypoints[currentWaypointIndex].position;
                            desiredGoal.y = currentPos.y;
                            consecutiveStuckCount = 0;
                        }
                    }
                    else
                    {
                        consecutiveStuckCount = 0;
                    }
                }

                float goalShiftSq = (desiredGoal - lastNavGoalPosition).sqrMagnitude;
                bool needsRepath = activeNavPath.Count == 0 ||
                                   activeNavNodeIndex >= activeNavPath.Count ||
                                   repathTimer <= 0.0f ||
                                   goalShiftSq > 0.36f;

                if (needsRepath)
                {
                    if (navGrid.ComputePath(currentPos, desiredGoal, activeNavPath))
                    {
                        activeNavNodeIndex = 0;
                        lastNavGoalPosition = desiredGoal;
                        repathTimer = currentState == MonsterState.Chasing ? 0.22f : 0.60f;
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
            if (currentState == MonsterState.Defeated) return;

            Vector3 monsterPos = transform.position;
            Vector3 playerPos = playerTarget.position;
            monsterPos.y = 0.0f;
            playerPos.y = 0.0f;

            float dx = monsterPos.x - playerPos.x;
            float dz = monsterPos.z - playerPos.z;
            if ((dx * dx + dz * dz) <= (attackDistance * attackDistance))
            {
                if (catchCooldownTimer > 0.0f) return;
                catchCooldownTimer = 1.5f;

                lastCatchWasProximity = (currentVisionZone != MonsterVisionZone.SideVision) ||
                                        (currentDistanceToPlayer <= proximityContactRadius && sideExposureTimer < detectionReactionDelay);

                // 단일 사망 상태 머신 보장: 시나리오 컨트롤러(OnPlayerCaught 구독자)가 있으면
                // 레거시 GameManager.TriggerGameOver()를 중복 호출하지 않아 이중 상태 충돌을 차단
                if (OnPlayerCaught != null)
                {
                    OnPlayerCaught.Invoke();
                }
                else if (GameManager.Instance != null)
                {
                    GameManager.Instance.TriggerGameOver();
                }
                else
                {
                    PauseAndOptionsUI.EnsureInstance()?.ShowGameOver(
                        lastCatchWasProximity
                            ? "변이체와 너무 가까이 접촉(1.5m 이내)해 포착되었습니다.\n사각지대 안에서도 적정 거리를 유지하세요."
                            : "변이체의 측면 시야(±20°~160°)에 노출되어 포착되었습니다.\n정면 중앙 맹점(±20°)이나 엄폐물 뒤 웅크리기를 활용하세요.",
                        null);
                }
            }
        }

        /// <summary>
        /// 씬 무재로드 즉시 재시작 연동 초기화
        /// </summary>
        public void ResetMonster(Vector3 spawnPosition, Quaternion spawnRotation)
        {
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
            patrolDirection = 1.0f;
            catchCooldownTimer = 0.0f;
            hasDroppedRooftopKey = false;
            lastCatchWasProximity = false;

            Collider monsterCol = GetComponent<Collider>();
            if (monsterCol != null)
            {
                monsterCol.enabled = true;
            }

            if (rooftopKeyObject != null)
            {
                rooftopKeyObject.SetActive(false);
            }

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
