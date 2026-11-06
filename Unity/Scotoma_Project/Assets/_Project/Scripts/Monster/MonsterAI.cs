using UnityEngine;
using Scotoma.Core;
using Scotoma.Gaze;
using Scotoma.Player;

namespace Scotoma.Monster
{
    /// <summary>
    /// 괴물 AI 상태 열거형
    /// </summary>
    public enum MonsterState
    {
        Idle,        // 대기 (비활성/준비 상태)
        Frozen,      // 석화 정지 (주변 시야 억제 상태: 생존 구역)
        Chasing,     // 초고속 돌진 추격 (시야 완전 이탈 상태: 사망 위험)
        Teleporting  // 등 뒤 기습 순간이동 (정면 초점 주시 지속 상태)
    }

    /// <summary>
    /// 시선 역학(GazeDetector) 기반 괴물 AI 제어 컴포넌트
    /// </summary>
    public class MonsterAI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GazeDetector gazeDetector;
        [SerializeField] private Transform playerTarget;

        [Header("Movement Settings")]
        [SerializeField] private float baseChaseSpeed = 9.0f;          // 기본 초고속 돌진 속도
        [SerializeField] private float speedIncreasePerKeycard = 1.5f; // 키카드 1개당 속도 증가량
        [SerializeField] private float attackDistance = 1.5f;          // 플레이어 타격 판정 거리
        [SerializeField] private float baseFocusTeleportDelay = 1.2f;  // 기본 정면 주시 순간이동 지연 시간
        [SerializeField] private float focusDelayDecreasePerKeycard = 0.15f; // 키카드 1개당 기습 대기시간 단축량
        [SerializeField] private float minFocusTeleportDelay = 0.6f;   // 최소 기습 대기시간 하한선
        [SerializeField] private float teleportBehindDistance = 3.0f;  // 플레이어 등 뒤 출현 거리

        [Header("Status (Read-Only)")]
        [SerializeField] private MonsterState currentState = MonsterState.Idle;
        [SerializeField] private float currentFocusTimer = 0.0f;
        [SerializeField] private float chaseSpeed = 9.0f;
        [SerializeField] private float focusTeleportDelay = 1.2f;
        [SerializeField] private int currentEscalationLevel = 0;

        private Vector3 initialSpawnPosition;
        private Quaternion initialSpawnRotation;
        private PlayerController playerController;

        public MonsterState CurrentState => currentState;
        public float ChaseSpeed => chaseSpeed;
        public float FocusTeleportDelay => focusTeleportDelay;
        public int EscalationLevel => currentEscalationLevel;
        public float FocusNormalized => focusTeleportDelay > 0.001f ? Mathf.Clamp01(currentFocusTimer / focusTeleportDelay) : 0.0f;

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

        private void Awake()
        {
            initialSpawnPosition = transform.position;
            initialSpawnRotation = transform.rotation;

            if (playerTarget == null)
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                {
                    playerTarget = playerObj.transform;
                }
            }

            if (playerTarget != null)
            {
                if (gazeDetector == null)
                {
                    gazeDetector = playerTarget.GetComponentInChildren<GazeDetector>();
                }
                playerController = playerTarget.GetComponent<PlayerController>();
            }

            ApplyEscalation(0);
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

        /// <summary>
        /// 회수된 키카드 개수에 비례하여 괴물의 돌진 속도와 기습 순간이동 반응 속도를 강화(Escalation)합니다.
        /// </summary>
        public void ApplyEscalation(int keycardCount)
        {
            currentEscalationLevel = Mathf.Max(0, keycardCount);
            chaseSpeed = baseChaseSpeed + (currentEscalationLevel * speedIncreasePerKeycard);
            focusTeleportDelay = Mathf.Max(minFocusTeleportDelay, baseFocusTeleportDelay - (currentEscalationLevel * focusDelayDecreasePerKeycard));
        }

        private void Update()
        {
            // 게임 진행 중(Playing)이 아니면 행동 중단
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                currentState = MonsterState.Idle;
                return;
            }

            if (playerTarget == null || gazeDetector == null) return;

            EvaluateAIState();
            ExecuteAIBehavior();
        }

        /// <summary>
        /// 시선 판정 상태에 따른 AI 상태 전이
        /// </summary>
        private void EvaluateAIState()
        {
            // 플레이어가 눈을 깜빡이는 동안에는 시선 억제가 풀려 돌진 추격
            if (playerController != null && playerController.IsBlinking)
            {
                currentState = MonsterState.Chasing;
                currentFocusTimer = 0.0f;
                return;
            }

            GazeState gaze = gazeDetector.CurrentState;

            switch (gaze)
            {
                case GazeState.Peripheral:
                    // 주변 시야 억제: 괴물 석화 정지
                    currentState = MonsterState.Frozen;
                    currentFocusTimer = 0.0f;
                    break;

                case GazeState.Lost:
                    // 시야 완전 이탈: 초고속 추격 개시
                    currentState = MonsterState.Chasing;
                    currentFocusTimer = 0.0f;
                    break;

                case GazeState.Focus:
                    // 정면 초점 주시: 기습 카운트다운
                    currentFocusTimer += Time.deltaTime;
                    if (currentFocusTimer >= focusTeleportDelay)
                    {
                        currentState = MonsterState.Teleporting;
                    }
                    else
                    {
                        currentState = MonsterState.Frozen; // 기습 직전까지는 정지
                    }
                    break;
            }
        }

        /// <summary>
        /// 현재 AI 상태에 따른 물리/위치 행동 수행
        /// </summary>
        private void ExecuteAIBehavior()
        {
            switch (currentState)
            {
                case MonsterState.Frozen:
                case MonsterState.Idle:
                    // 이동 없이 정지, 플레이어를 정면으로 바라봄
                    LookAtPlayer();
                    break;

                case MonsterState.Chasing:
                    // 플레이어를 향해 초고속 돌진
                    LookAtPlayer();
                    MoveTowardsPlayer();
                    CheckPlayerContact();
                    break;

                case MonsterState.Teleporting:
                    // 플레이어 등 뒤로 순간이동 후 카운트 리셋
                    TeleportBehindPlayer();
                    currentFocusTimer = 0.0f;
                    currentState = MonsterState.Frozen;
                    break;
            }
        }

        private void LookAtPlayer()
        {
            Vector3 targetPosition = playerTarget.position;
            targetPosition.y = transform.position.y; // Y축 수평 회전만 적용
            transform.LookAt(targetPosition);
        }

        private void MoveTowardsPlayer()
        {
            Vector3 currentPos = transform.position;
            Vector3 playerPos = playerTarget.position;
            playerPos.y = currentPos.y;

            Vector3 targetPos = GetNavigationTarget(currentPos, playerPos);
            transform.position = Vector3.MoveTowards(currentPos, targetPos, chaseSpeed * Time.deltaTime);
        }

        /// <summary>
        /// 4개 구역(중앙홀 및 동/서/북 연구실) 격벽과 기둥을 고려하여 우회 목표 지점을 계산합니다.
        /// </summary>
        private Vector3 GetNavigationTarget(Vector3 currentPos, Vector3 playerPos)
        {
            Vector3 toPlayer = playerPos - currentPos;
            float dist = toPlayer.magnitude;
            if (dist < 0.01f) return playerPos;

            // 1. 서쪽 연구실(Room A, x = -5.0 격벽, z ∈ [-0.5, 3.5] 출입구) 진입/진출 판정
            if (currentPos.x >= -5.0f && playerPos.x < -5.0f)
            {
                if (currentPos.z < 0.2f || currentPos.z > 2.8f)
                {
                    return new Vector3(-4.0f, currentPos.y, 1.5f); // 출입구 정면 정렬
                }
                if (currentPos.x > -5.6f && (playerPos.z < 0.0f || playerPos.z > 3.0f))
                {
                    return new Vector3(-6.0f, currentPos.y, 1.5f); // 출입구 통과
                }
            }
            else if (currentPos.x < -5.0f && playerPos.x >= -5.0f)
            {
                if (currentPos.z < 0.2f || currentPos.z > 2.8f)
                {
                    return new Vector3(-6.0f, currentPos.y, 1.5f); // 서쪽 방 내부 출입구 앞 정렬
                }
                if (currentPos.x < -4.4f && (playerPos.z < 0.0f || playerPos.z > 3.0f))
                {
                    return new Vector3(-4.0f, currentPos.y, 1.5f); // 중앙홀로 출입구 통과
                }
            }

            // 2. 동쪽 전력실(Room B, x = +5.0 격벽, z ∈ [-0.5, 3.5] 출입구) 진입/진출 판정
            if (currentPos.x <= 5.0f && playerPos.x > 5.0f)
            {
                if (currentPos.z < 0.2f || currentPos.z > 2.8f)
                {
                    return new Vector3(4.0f, currentPos.y, 1.5f);
                }
                if (currentPos.x < 5.6f && (playerPos.z < 0.0f || playerPos.z > 3.0f))
                {
                    return new Vector3(6.0f, currentPos.y, 1.5f);
                }
            }
            else if (currentPos.x > 5.0f && playerPos.x <= 5.0f)
            {
                if (currentPos.z < 0.2f || currentPos.z > 2.8f)
                {
                    return new Vector3(6.0f, currentPos.y, 1.5f);
                }
                if (currentPos.x > 4.4f && (playerPos.z < 0.0f || playerPos.z > 3.0f))
                {
                    return new Vector3(4.0f, currentPos.y, 1.5f);
                }
            }

            // 3. 북쪽 격리실(Room C, z = +6.5 격벽, x ∈ [-2.5, +2.5] 출입구) 진입/진출 판정
            if (currentPos.z <= 6.5f && playerPos.z > 6.5f)
            {
                if (currentPos.x < -1.8f || currentPos.x > 1.8f)
                {
                    return new Vector3(0.0f, currentPos.y, 5.5f);
                }
                if (currentPos.z < 7.1f && (playerPos.x < -2.0f || playerPos.x > 2.0f))
                {
                    return new Vector3(0.0f, currentPos.y, 7.5f);
                }
            }
            else if (currentPos.z > 6.5f && playerPos.z <= 6.5f)
            {
                if (currentPos.x < -1.8f || currentPos.x > 1.8f)
                {
                    return new Vector3(0.0f, currentPos.y, 7.5f);
                }
                if (currentPos.z > 5.9f && (playerPos.x < -2.0f || playerPos.x > 2.0f))
                {
                    return new Vector3(0.0f, currentPos.y, 5.5f);
                }
            }

            // 4. 중앙홀 기둥 등 부분 장애물 충돌 회피 슬라이딩
            if (dist > 1.2f)
            {
                Vector3 dir = toPlayer / dist;
                if (Physics.SphereCast(currentPos + dir * 0.55f, 0.35f, dir, out RaycastHit hit, dist - 1.1f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Transform hitTransform = hit.transform;
                    if (hitTransform != playerTarget && !hitTransform.IsChildOf(playerTarget) && !hitTransform.name.StartsWith("Keycard"))
                    {
                        Vector3 slideDir = Vector3.ProjectOnPlane(dir, hit.normal);
                        if (slideDir.sqrMagnitude > 0.001f)
                        {
                            slideDir.Normalize();
                        }
                        else
                        {
                            slideDir = new Vector3(-dir.z, 0f, dir.x);
                        }
                        return currentPos + slideDir * 2.5f;
                    }
                }
            }

            return playerPos;
        }

        private void CheckPlayerContact()
        {
            Vector3 monsterPos = transform.position;
            Vector3 playerPos = playerTarget.position;
            monsterPos.y = 0f;
            playerPos.y = 0f;

            if (Vector3.Distance(monsterPos, playerPos) <= attackDistance)
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.TriggerGameOver();
                }
            }
        }

        /// <summary>
        /// 정면 주시 시 플레이어 등 뒤로 순간이동 기습 (벽면 관통 및 맵 이탈 방지 포함)
        /// </summary>
        private void TeleportBehindPlayer()
        {
            Vector3 behindDir = -playerTarget.forward;
            behindDir.y = 0f;
            if (behindDir.sqrMagnitude < 0.001f)
            {
                behindDir = Vector3.back;
            }
            behindDir.Normalize();

            Vector3 rayOrigin = new Vector3(playerTarget.position.x, transform.position.y, playerTarget.position.z) + behindDir * 0.15f;
            float maxCheckDist = Mathf.Max(0.2f, teleportBehindDistance - 0.15f);
            Vector3 newPosition = playerTarget.position + behindDir * teleportBehindDistance;

            if (Physics.Raycast(rayOrigin, behindDir, out RaycastHit hit, maxCheckDist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != transform && !hit.transform.IsChildOf(transform) &&
                    hit.transform != playerTarget && !hit.transform.IsChildOf(playerTarget))
                {
                    newPosition = hit.point + hit.normal * 0.65f;
                }
            }

            newPosition.x = Mathf.Clamp(newPosition.x, -13.2f, 13.2f);
            newPosition.z = Mathf.Clamp(newPosition.z, -13.2f, 13.2f);
            newPosition.y = transform.position.y;

            transform.position = newPosition;
            LookAtPlayer();
        }

        /// <summary>
        /// 씬 무재로드 즉시 재시작 연동 초기화
        /// </summary>
        public void ResetMonster(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            currentState = MonsterState.Idle;
            currentFocusTimer = 0.0f;
            ApplyEscalation(0);
        }

        private void OnDrawGizmosSelected()
        {
            // 공격/피격 접촉 범위 기즈모
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(transform.position, attackDistance);

            // 순간이동 등 뒤 목표 방향 시각화
            if (playerTarget != null)
            {
                Gizmos.color = Color.cyan;
                Vector3 behindPos = playerTarget.position - playerTarget.forward * teleportBehindDistance;
                behindPos.y = transform.position.y;
                Gizmos.DrawLine(playerTarget.position, behindPos);
                Gizmos.DrawWireSphere(behindPos, 0.5f);
            }
        }
    }
}
