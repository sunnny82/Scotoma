using UnityEngine;
using Scotoma.Interaction;

namespace Scotoma.Gaze
{
    /// <summary>
    /// 레거시 호환용 플레이어 시선 상태 열거형
    /// </summary>
    public enum GazeState
    {
        Focus,      // 정면 초점
        Peripheral, // 주변 시야
        Lost        // 시야 이탈
    }

    /// <summary>
    /// 괴물(양옆으로 벌어진 눈 변이체) 기준 시야 사각지대 및 측면 감지 구역 열거형
    /// </summary>
    public enum MonsterVisionZone
    {
        Occluded = 0,       // 벽이나 기둥 등 장애물에 의해 시야가 완전히 차폐됨 (안전)
        FrontBlindSpot = 1, // 괴물 정면 중앙 맹점 (0° ~ ±20°, Scotoma 사각지대: 근접 접촉 전까지 미감지)
        SideVision = 2,     // 괴물 좌우 측면 초광각 감지 구역 (±20° ~ ±160°: 즉시 노출 및 추격 위험)
        RearBlindSpot = 3   // 괴물 후방 사각지대 (> ±160°: 근접 접촉 전까지 미감지)
    }

    /// <summary>
    /// 괴물의 측면 편향 시야(정면 ±20° 맹점 / 좌우 20°~160° 측면 시야 / 근접 접촉 감지) 및 플레이어-괴물 상대 각도 판정 컴포넌트.
    /// MonsterAI와 HUD/오디오가 공유하는 시야 차폐(LOS)·사각지대 단일 진실 공급원(Single Source of Truth)으로 동작합니다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GazeDetector : MonoBehaviour
    {
        // 레거시 호환 상수
        public const float DOT_FOCUS_THRESHOLD = 0.88f;
        public const float DOT_PERIPHERAL_THRESHOLD = 0.31f;

        // 신규 괴물 시야 기준 기본 상수 (cos(20°) ≈ 0.93969, cos(160°) ≈ -0.93969)
        public const float DEFAULT_FRONT_BLIND_HALF_ANGLE = 20.0f;
        public const float DEFAULT_REAR_BLIND_START_ANGLE = 160.0f;

        [Header("References")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform monsterTarget;
        [SerializeField] private bool checkLineOfSight = true;

        [Header("Monster Lateral Vision & Blind Spot (Scotoma) Settings")]
        [SerializeField] private float frontBlindHalfAngle = DEFAULT_FRONT_BLIND_HALF_ANGLE; // 정면 맹점 반각 (기본 20도)
        [SerializeField] private float rearBlindStartAngle = DEFAULT_REAR_BLIND_START_ANGLE; // 후방 맹점 시작각 (기본 160도)
        [SerializeField] private float maxSideVisionRange = 11.0f;                           // 좌우 측면 시야 최대 감지 거리(m)
        [SerializeField] private float proximityDetectRadius = 1.25f;                        // 사각지대 무관 근접 접촉 감지 거리(m)
        [SerializeField] private float eyeHeightOffset = 1.45f;                              // 시선 Raycast 높이 보정

        [Header("Monster Vision Status (Read-Only)")]
        [SerializeField] private MonsterVisionZone currentMonsterZone = MonsterVisionZone.Occluded;
        [SerializeField] private float monsterToPlayerAngle = 180.0f;
        [SerializeField] private float monsterToPlayerDot = -1.0f;
        [SerializeField] private float monsterCrossY = 0.0f;
        [SerializeField] private float distanceToMonster = 999.0f;
        [SerializeField] private bool isWithinProximityRadius = false;
        [SerializeField] private float sideExposureDanger = 0.0f;

        [Header("Player Gaze Status (Read-Only / Legacy Compatible)")]
        [SerializeField] private GazeState currentState = GazeState.Lost;
        [SerializeField] private float currentDot = 0.0f;
        [SerializeField] private float crossY = 0.0f;
        [SerializeField] private bool isOccluded = false;

        private readonly RaycastHit[] losHitBuffer = new RaycastHit[12];
        private Transform cachedPlayerRoot;
        private Scotoma.Monster.MonsterAI trackedMonster;
        private int lastEvaluatedFrame = -1;
        private float listenerStereoCrossY;

        // 신규 프로퍼티 (괴물 기준 시야 및 근접 판정)
        public MonsterVisionZone CurrentMonsterZone => currentMonsterZone;
        public float MonsterToPlayerAngle => monsterToPlayerAngle;
        public float MonsterToPlayerDot => monsterToPlayerDot;
        public float MonsterCrossY => monsterCrossY;
        public float DistanceToMonster => distanceToMonster;
        public bool IsWithinProximityRadius => isWithinProximityRadius;
        public float SideExposureDanger => sideExposureDanger;
        public float FrontBlindHalfAngle => frontBlindHalfAngle;
        public float RearBlindStartAngle => rearBlindStartAngle;
        public float MaxSideVisionRange => maxSideVisionRange;
        public float ProximityDetectRadius => proximityDetectRadius;

        /// <summary>
        /// 플레이어가 괴물의 측면 시야에 노출되었거나 근접 접촉 범위 내에 들어와 감지되는지 여부 (청각은 반응하지 않음)
        /// </summary>
        public bool IsDetectedByMonster =>
            !isOccluded && (isWithinProximityRadius ||
            (currentMonsterZone == MonsterVisionZone.SideVision && distanceToMonster <= maxSideVisionRange));

        /// <summary>
        /// 플레이어가 괴물의 정면 사각지대(맹점, ±20° 이내) 안에 위치하는지 여부 (4F 클라이맥스 주사기 처치 조건 등에 활용)
        /// </summary>
        public bool IsPlayerInMonsterFrontBlindSpot =>
            !isOccluded && currentMonsterZone == MonsterVisionZone.FrontBlindSpot;

        // 기존 호환 프로퍼티
        public GazeState CurrentState => currentState;
        public float CurrentDot => currentDot;
        public float CrossY => crossY;
        // Listener 기준 좌우: 괴물 자신의 시야 방향(MonsterCrossY)과는 구별한다.
        public float ListenerStereoCrossY => listenerStereoCrossY;
        public bool IsOccluded => isOccluded;

        public bool CheckLineOfSight
        {
            get => checkLineOfSight;
            set => checkLineOfSight = value;
        }

        public Transform MonsterTarget
        {
            get => monsterTarget;
            set
            {
                monsterTarget = value;
                trackedMonster = monsterTarget != null ? monsterTarget.GetComponent<Scotoma.Monster.MonsterAI>() : null;
                lastEvaluatedFrame = -1;
            }
        }

        public Camera PlayerCamera
        {
            get => playerCamera;
            set => playerCamera = value;
        }

        private void Awake()
        {
            cachedPlayerRoot = transform.root;
            MonsterTarget = monsterTarget;
            if (playerCamera == null)
            {
                playerCamera = Camera.main;
                if (playerCamera == null)
                {
                    playerCamera = GetComponentInChildren<Camera>();
                }
            }
        }

        private void Update()
        {
            EnsureEvaluatedThisFrame();
        }

        /// <summary>
        /// MonsterAI와 시야 각도·범위·근접 반경 파라미터를 동기화하여 판정 이원화를 차단합니다.
        /// </summary>
        public void ConfigureMonsterVision(
            Transform targetMonster,
            float frontBlindAngle,
            float rearBlindAngle,
            float sideVisionRange,
            float proximityRadius)
        {
            MonsterTarget = targetMonster;
            frontBlindHalfAngle = Mathf.Clamp(frontBlindAngle, 1.0f, 89.0f);
            rearBlindStartAngle = Mathf.Clamp(rearBlindAngle, frontBlindHalfAngle + 5.0f, 179.0f);
            maxSideVisionRange = Mathf.Max(1.0f, sideVisionRange);
            proximityDetectRadius = Mathf.Max(0.2f, proximityRadius);
            lastEvaluatedFrame = -1;
        }

        /// <summary>
        /// 손전등 점등/소등 및 2차 정전 은신 보정에 따른 측면 시야 최대 감지 거리를 GC 0바이트로 동적 갱신합니다.
        /// </summary>
        public void SetDynamicSideVisionRange(float range)
        {
            float clamped = Mathf.Max(1.0f, range);
            if (Mathf.Abs(maxSideVisionRange - clamped) < 0.01f) return;
            maxSideVisionRange = clamped;
            lastEvaluatedFrame = -1;
        }

        public void SetDynamicProximityRadius(float radius)
        {
            float clamped = Mathf.Max(0.2f, radius);
            if (Mathf.Abs(proximityDetectRadius - clamped) < 0.01f) return;
            proximityDetectRadius = clamped;
            lastEvaluatedFrame = -1;
        }

        /// <summary>
        /// 동일 프레임 중복 Raycast 없이 최신 시선·차폐 판정 결과를 보장합니다.
        /// </summary>
        public void EnsureEvaluatedThisFrame()
        {
            if (lastEvaluatedFrame == Time.frameCount) return;
            EvaluateGaze();
        }

        /// <summary>
        /// 플레이어-괴물 간 차폐(LOS), 괴물 기준 정면 맹점(Scotoma) / 좌우 측면 시야 / 근접 접촉 여부를 매 프레임 판정합니다.
        /// </summary>
        public void EvaluateGaze()
        {
            lastEvaluatedFrame = Time.frameCount;
            if (playerCamera == null || monsterTarget == null || !monsterTarget.gameObject.activeInHierarchy ||
                (trackedMonster != null && trackedMonster.IsDefeated))
            {
                currentState = GazeState.Lost;
                currentMonsterZone = MonsterVisionZone.Occluded;
                currentDot = -1.0f;
                crossY = 0.0f;
                listenerStereoCrossY = 0.0f;
                monsterToPlayerDot = -1.0f;
                monsterToPlayerAngle = 180.0f;
                monsterCrossY = 0.0f;
                distanceToMonster = 999.0f;
                isWithinProximityRadius = false;
                sideExposureDanger = 0.0f;
                isOccluded = true;
                return;
            }

            Vector3 cameraPos = playerCamera.transform.position;
            Vector3 monsterEyePos = monsterTarget.position + Vector3.up * eyeHeightOffset;

            // 수평면(XZ) 기준 거리 및 방향 계산 (시야각 왜곡 방지)
            Vector3 toMonsterFlat = monsterTarget.position - transform.position;
            toMonsterFlat.y = 0.0f;
            float flatDistSqr = toMonsterFlat.sqrMagnitude;
            distanceToMonster = Mathf.Sqrt(flatDistSqr);
            listenerStereoCrossY = CalculateListenerStereoCrossY(playerCamera.transform.forward, monsterTarget.position - cameraPos);

            Vector3 toMonster3D = monsterEyePos - cameraPos;
            float dist3DSqr = toMonster3D.sqrMagnitude;
            if (dist3DSqr < 0.0001f)
            {
                currentState = GazeState.Focus;
                currentMonsterZone = MonsterVisionZone.FrontBlindSpot;
                distanceToMonster = 0.0f;
                isWithinProximityRadius = true;
                sideExposureDanger = 1.0f;
                return;
            }

            float dist3D = Mathf.Sqrt(dist3DSqr);
            Vector3 dirPlayerToMonster3D = toMonster3D / dist3D;

            // 1. 플레이어 카메라 기준 내적/외적 (첫 조우 연출 및 레거시 호환용)
            Vector3 playerForward = playerCamera.transform.forward;
            currentDot = Vector3.Dot(playerForward, dirPlayerToMonster3D);
            crossY = Vector3.Cross(playerForward, dirPlayerToMonster3D).y;

            // 2. 벽면/기둥/책상 시야 차폐(Line-of-Sight) 판정 (플레이어 실제 카메라 눈 높이 기준 → 웅크리기 엄폐 100% 반영)
            // RaycastNonAlloc으로 전체 충돌체를 검사해 키카드/주사기/자기 콜라이더가 벽 차폐를 가리는 오탐 차단
            isOccluded = false;
            if (checkLineOfSight && dist3D > 0.3f)
            {
                Vector3 rayOrigin = cameraPos + dirPlayerToMonster3D * 0.15f;
                float rayDist = dist3D - 0.15f;
                Transform playerRoot = cachedPlayerRoot != null ? cachedPlayerRoot : transform.root;
                int hitCount = Physics.RaycastNonAlloc(rayOrigin, dirPlayerToMonster3D, losHitBuffer, rayDist, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hitCount; i++)
                {
                    Transform hitTransform = losHitBuffer[i].transform;
                    if (hitTransform == null) continue;
                    if (hitTransform == monsterTarget || hitTransform.IsChildOf(monsterTarget)) continue;
                    if (hitTransform == playerRoot || hitTransform.IsChildOf(playerRoot)) continue;
                    if (hitTransform.TryGetComponent<Keycard>(out _) || hitTransform.TryGetComponent<NecrosisSyringePickup>(out _)) continue;

                    isOccluded = true;
                    break;
                }
            }

            // 3. 괴물 기준 정면 맹점(±20°) / 좌우 측면 시야(20°~160°) / 후방 사각지대(>160°) 판정
            Vector3 monsterForwardFlat = monsterTarget.forward;
            monsterForwardFlat.y = 0.0f;
            if (monsterForwardFlat.sqrMagnitude < 0.0001f)
            {
                monsterForwardFlat = Vector3.forward;
            }
            monsterForwardFlat.Normalize();

            Vector3 dirMonsterToPlayerFlat = distanceToMonster > 0.0001f
                ? (-toMonsterFlat / distanceToMonster)
                : monsterForwardFlat;

            monsterToPlayerDot = Mathf.Clamp(Vector3.Dot(monsterForwardFlat, dirMonsterToPlayerFlat), -1.0f, 1.0f);
            monsterToPlayerAngle = Mathf.Acos(monsterToPlayerDot) * Mathf.Rad2Deg;
            monsterCrossY = Vector3.Cross(monsterForwardFlat, dirMonsterToPlayerFlat).y;

            // 근접 접촉 감지 (사각지대에 있더라도 일정 거리 이내면 반응)
            isWithinProximityRadius = !isOccluded && (distanceToMonster <= proximityDetectRadius);

            if (isOccluded)
            {
                currentMonsterZone = MonsterVisionZone.Occluded;
                currentState = GazeState.Lost;
                sideExposureDanger = 0.0f;
                return;
            }

            if (monsterToPlayerAngle <= frontBlindHalfAngle)
            {
                currentMonsterZone = MonsterVisionZone.FrontBlindSpot;
            }
            else if (monsterToPlayerAngle <= rearBlindStartAngle)
            {
                currentMonsterZone = MonsterVisionZone.SideVision;
            }
            else
            {
                currentMonsterZone = MonsterVisionZone.RearBlindSpot;
            }

            // 4. 몰입형(No-HUD) 측면 시야 노출 위험도(0 ~ 1) 계산
            CalculateSideExposureDanger();

            // 5. 플레이어 시선 상태 갱신
            if (currentDot > DOT_FOCUS_THRESHOLD)
            {
                currentState = GazeState.Focus;
            }
            else if (currentDot >= DOT_PERIPHERAL_THRESHOLD)
            {
                currentState = GazeState.Peripheral;
            }
            else
            {
                currentState = GazeState.Lost;
            }
        }

        /// <summary>높이와 카메라 피치에 관계없이 청취자의 수평 좌우 방향을 반환한다.</summary>
        public static float CalculateListenerStereoCrossY(Vector3 forward, Vector3 targetOffset)
        {
            forward.y = 0.0f;
            targetOffset.y = 0.0f;
            if (forward.sqrMagnitude < 0.0001f || targetOffset.sqrMagnitude < 0.0001f) return 0.0f;
            return Mathf.Clamp(Vector3.Cross(forward.normalized, targetOffset.normalized).y, -1.0f, 1.0f);
        }

        private void CalculateSideExposureDanger()
        {
            if (isOccluded || distanceToMonster > maxSideVisionRange * 1.15f)
            {
                sideExposureDanger = 0.0f;
                return;
            }

            if (isWithinProximityRadius)
            {
                sideExposureDanger = 1.0f;
                return;
            }

            float distFactor = 1.0f - Mathf.Clamp01(distanceToMonster / maxSideVisionRange);

            if (currentMonsterZone == MonsterVisionZone.SideVision)
            {
                // 측면 시야 내부: 거리에 비례하여 강한 노출 경고
                sideExposureDanger = Mathf.Clamp01(0.45f + distFactor * 0.55f);
            }
            else if (currentMonsterZone == MonsterVisionZone.FrontBlindSpot)
            {
                // 정면 사각지대(맹점) 내부지만 측면 경계(20도)에 가까워질수록 미세한 긴장감 경고 부여
                float edgeRatio = frontBlindHalfAngle > 1.0f
                    ? Mathf.Clamp01((monsterToPlayerAngle - (frontBlindHalfAngle * 0.55f)) / (frontBlindHalfAngle * 0.45f))
                    : 0.0f;
                sideExposureDanger = edgeRatio * distFactor * 0.38f;
            }
            else
            {
                sideExposureDanger = 0.0f;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (monsterTarget != null)
            {
                Vector3 mOrigin = monsterTarget.position + Vector3.up * 1.0f;
                Vector3 mFwd = monsterTarget.forward;
                mFwd.y = 0.0f;
                if (mFwd.sqrMagnitude < 0.001f) mFwd = Vector3.forward;
                mFwd.Normalize();

                // 1. 괴물 정면 사각지대(맹점: ±20°) 경계선 (시안색: 생존 사각지대)
                Gizmos.color = Color.cyan;
                Vector3 frontRight = Quaternion.Euler(0.0f, frontBlindHalfAngle, 0.0f) * mFwd;
                Vector3 frontLeft = Quaternion.Euler(0.0f, -frontBlindHalfAngle, 0.0f) * mFwd;
                Gizmos.DrawRay(mOrigin, frontRight * maxSideVisionRange);
                Gizmos.DrawRay(mOrigin, frontLeft * maxSideVisionRange);

                // 2. 괴물 좌우 측면 시야 끝 경계선 (±160°, 적색: 측면 초광각 감지 구역)
                Gizmos.color = Color.red;
                Vector3 rearRight = Quaternion.Euler(0.0f, rearBlindStartAngle, 0.0f) * mFwd;
                Vector3 rearLeft = Quaternion.Euler(0.0f, -rearBlindStartAngle, 0.0f) * mFwd;
                Gizmos.DrawRay(mOrigin, rearRight * maxSideVisionRange);
                Gizmos.DrawRay(mOrigin, rearLeft * maxSideVisionRange);

                // 3. 근접 접촉 감지 반경 (마젠타색)
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(monsterTarget.position, proximityDetectRadius);
            }

            Camera cam = playerCamera != null ? playerCamera : Camera.main;
            if (cam != null && monsterTarget != null)
            {
                Gizmos.color = IsDetectedByMonster ? Color.red : (IsPlayerInMonsterFrontBlindSpot ? Color.cyan : Color.yellow);
                Gizmos.DrawLine(cam.transform.position, monsterTarget.position + Vector3.up * 1.0f);
            }
        }
    }
}
