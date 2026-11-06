using UnityEngine;

namespace Scotoma.Gaze
{
    /// <summary>
    /// 시선 3단계 상태 열거형
    /// </summary>
    public enum GazeState
    {
        Focus,      // 0° ~ 28° (Dot > 0.88f) : 정면 주시, 괴물 순간이동 및 기습 위험
        Peripheral, // 28° ~ 72° (0.31f <= Dot <= 0.88f) : 주변 시야 억제 및 안구 피로도 누적 구역
        Lost        // > 72° (Dot < 0.31f) : 시야 완전 이탈, 괴물 초고속 돌진 위험
    }

    /// <summary>
    /// 카메라 시선과 괴물 간의 3D Vector 내적(Dot) 및 외적(Cross) 시선 판정 컴포넌트
    /// </summary>
    public class GazeDetector : MonoBehaviour
    {
        public const float DOT_FOCUS_THRESHOLD = 0.88f;       // cos(28°) ≈ 0.8829
        public const float DOT_PERIPHERAL_THRESHOLD = 0.31f;  // cos(72°) ≈ 0.3090

        [Header("References")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform monsterTarget;
        [SerializeField] private bool checkLineOfSight = true;

        [Header("Debug Status (Read-Only)")]
        [SerializeField] private GazeState currentState = GazeState.Lost;
        [SerializeField] private float currentDot = 0f;
        [SerializeField] private float crossY = 0f;
        [SerializeField] private bool isOccluded = false;

        public GazeState CurrentState => currentState;
        public float CurrentDot => currentDot;
        public float CrossY => crossY;
        public bool IsOccluded => isOccluded;
        public bool CheckLineOfSight
        {
            get => checkLineOfSight;
            set => checkLineOfSight = value;
        }

        public Transform MonsterTarget
        {
            get => monsterTarget;
            set => monsterTarget = value;
        }

        public Camera PlayerCamera
        {
            get => playerCamera;
            set => playerCamera = value;
        }

        private void Awake()
        {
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
            EvaluateGaze();
        }

        /// <summary>
        /// 시선 판정 계산 (Dot 및 Cross 연산)
        /// </summary>
        public void EvaluateGaze()
        {
            if (playerCamera == null || monsterTarget == null)
            {
                currentState = GazeState.Lost;
                currentDot = -1f;
                crossY = 0f;
                return;
            }

            Vector3 cameraPos = playerCamera.transform.position;
            Vector3 toMonster = monsterTarget.position - cameraPos;
            float distanceSqr = toMonster.sqrMagnitude;

            if (distanceSqr < 0.0001f)
            {
                currentState = GazeState.Focus;
                currentDot = 1f;
                crossY = 0f;
                return;
            }

            Vector3 forward = playerCamera.transform.forward;
            float distance = Mathf.Sqrt(distanceSqr);
            Vector3 direction = toMonster / distance;

            // 3D Vector3.Dot (내적) 계산: cos(θ)
            currentDot = Vector3.Dot(forward, direction);

            // 3D Vector3.Cross (외적) 계산: Y성분 부호로 좌/우 판정 (양수: 화면 우측, 음수: 화면 좌측)
            Vector3 cross = Vector3.Cross(forward, direction);
            crossY = cross.y;

            // 벽면/기둥 시야 차폐(Line-of-Sight) 판정
            isOccluded = false;
            if (checkLineOfSight && distance > 0.3f)
            {
                Vector3 rayOrigin = cameraPos + direction * 0.15f;
                float rayDist = distance - 0.15f;
                if (Physics.Raycast(rayOrigin, direction, out RaycastHit hit, rayDist, ~0, QueryTriggerInteraction.Ignore))
                {
                    Transform hitTransform = hit.transform;
                    if (hitTransform != monsterTarget && !hitTransform.IsChildOf(monsterTarget) &&
                        hitTransform != transform.root && !hitTransform.IsChildOf(transform.root) &&
                        !hitTransform.name.StartsWith("Keycard"))
                    {
                        isOccluded = true;
                    }
                }
            }

            if (isOccluded)
            {
                // 벽이나 기둥에 의해 괴물이 가려지면 시야 이탈(Lost) 상태로 전환
                currentState = GazeState.Lost;
                return;
            }

            // 3단계 시선 판정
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

        private void OnDrawGizmosSelected()
        {
            Camera cam = playerCamera != null ? playerCamera : Camera.main;
            if (cam == null) return;

            Vector3 origin = cam.transform.position;
            Vector3 fwd = cam.transform.forward;
            Vector3 up = cam.transform.up;
            Vector3 right = cam.transform.right;

            // 28도 (Focus 경계)
            Gizmos.color = Color.red;
            DrawConeLines(origin, fwd, right, up, 28f, 15f);

            // 72도 (Peripheral 경계)
            Gizmos.color = Color.yellow;
            DrawConeLines(origin, fwd, right, up, 72f, 15f);

            // 괴물과의 연결선
            if (monsterTarget != null)
            {
                switch (currentState)
                {
                    case GazeState.Focus:
                        Gizmos.color = Color.red;
                        break;
                    case GazeState.Peripheral:
                        Gizmos.color = Color.green;
                        break;
                    case GazeState.Lost:
                        Gizmos.color = Color.black;
                        break;
                }
                Gizmos.DrawLine(origin, monsterTarget.position);
            }
        }

        private void DrawConeLines(Vector3 origin, Vector3 forward, Vector3 right, Vector3 up, float angle, float distance)
        {
            float rad = angle * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);

            Vector3 dirRight = (forward * cos + right * sin).normalized * distance;
            Vector3 dirLeft = (forward * cos - right * sin).normalized * distance;
            Vector3 dirUp = (forward * cos + up * sin).normalized * distance;
            Vector3 dirDown = (forward * cos - up * sin).normalized * distance;

            Gizmos.DrawLine(origin, origin + dirRight);
            Gizmos.DrawLine(origin, origin + dirLeft);
            Gizmos.DrawLine(origin, origin + dirUp);
            Gizmos.DrawLine(origin, origin + dirDown);
        }
    }
}
