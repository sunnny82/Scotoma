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
            Vector3 targetPos = playerTarget.position;
            targetPos.y = transform.position.y;

            transform.position = Vector3.MoveTowards(transform.position, targetPos, chaseSpeed * Time.deltaTime);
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
        /// 정면 주시 시 플레이어 등 뒤로 순간이동 기습
        /// </summary>
        private void TeleportBehindPlayer()
        {
            // 플레이어의 반대 방향(등 뒤) 벡터 계산
            Vector3 behindVector = -playerTarget.forward * teleportBehindDistance;
            Vector3 newPosition = playerTarget.position + behindVector;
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
