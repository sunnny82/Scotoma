using UnityEngine;
using UnityEngine.EventSystems;
using Scotoma.Core;
using Scotoma.Player;
using Scotoma.UI;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 플레이어 시선 중심 단일 Raycast 기반 상호작용 및 전방 표면 거리 캐싱 컴포넌트 (GC/중복 Raycast 최소화)
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private PlayerController playerController;

        [Header("Interaction Settings")]
        [SerializeField] private float interactRange = 2.65f;
        [SerializeField] private float proximityProbeRange = 2.85f;
        [SerializeField] private LayerMask interactLayerMask = ~0;

        [Header("Status (Read-Only)")]
        [SerializeField] private float currentHoldTimer = 0.0f;
        [SerializeField] private bool isHolding = false;

        private Transform playerRoot;
        private IInteractable currentTarget;
        private Collider lastHitCollider;
        private IInteractable lastHitInteractable;
        private bool hasForwardSurfaceHit = false;
        private float forwardSurfaceDistance = float.MaxValue;
        private readonly RaycastHit[] rayHitBuffer = new RaycastHit[16];

        public IInteractable CurrentTarget => currentTarget;
        public bool IsHolding => isHolding;
        public float InteractRange => interactRange;
        public bool HasForwardSurfaceHit => hasForwardSurfaceHit;
        public float ForwardSurfaceDistance => forwardSurfaceDistance;
        public Camera PlayerCamera => playerCamera;

        public float HoldProgress
        {
            get
            {
                if (currentTarget == null || !currentTarget.CanInteract()) return 0.0f;
                float duration = currentTarget.HoldDuration;
                if (duration <= 0.0f) return 1.0f;
                return Mathf.Clamp01(currentHoldTimer / duration);
            }
        }

        private void Awake()
        {
            playerRoot = transform.root;

            // 기존 씬에 직렬화된 과도하게 긴 구버전 상호작용 거리(3.5m 등)를 씬 수정 없이 자연스러운 거리(2.65m)로 자동 보정
            if (interactRange > 3.2f)
            {
                interactRange = 2.65f;
            }

            if (playerController == null)
            {
                playerController = GetComponent<PlayerController>();
            }

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
                if (playerCamera == null)
                {
                    playerCamera = Camera.main;
                }
            }
        }

        private void Update()
        {
            if ((playerController != null && playerController.IsForcedLookActive) ||
                DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame ||
                PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame ||
                BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame ||
                InventoryUI.IsOpen || Time.frameCount == InventoryUI.LastClosedFrame)
            {
                ClearTarget();
                return;
            }

            if (playerController != null && playerController.IsBlinking)
            {
                CancelHold();
                return;
            }

            DetectInteractable();
            ProcessHoldInput();
        }

        private void DetectInteractable()
        {
            if (playerCamera == null)
            {
                ClearTarget();
                hasForwardSurfaceHit = false;
                forwardSurfaceDistance = float.MaxValue;
                return;
            }

            Transform camTransform = playerCamera.transform;
            Vector3 origin = camTransform.position + camTransform.forward * 0.10f;
            float probeDistance = Mathf.Max(interactRange, proximityProbeRange);
            float maxRayDist = Mathf.Max(0.1f, probeDistance - 0.10f);

            int hitCount = Physics.RaycastNonAlloc(origin, camTransform.forward, rayHitBuffer, maxRayDist, interactLayerMask, QueryTriggerInteraction.Collide);
            if (hitCount <= 0)
            {
                hasForwardSurfaceHit = false;
                forwardSurfaceDistance = float.MaxValue;
                lastHitCollider = null;
                lastHitInteractable = null;
                ClearTarget();
                return;
            }

            // 거리순 삽입 정렬(GC 0바이트)로 가장 가까운 비-자기 콜라이더와 벽 차폐를 정확히 판정
            for (int i = 1; i < hitCount; i++)
            {
                RaycastHit key = rayHitBuffer[i];
                int j = i - 1;
                while (j >= 0 && rayHitBuffer[j].distance > key.distance)
                {
                    rayHitBuffer[j + 1] = rayHitBuffer[j];
                    j--;
                }
                rayHitBuffer[j + 1] = key;
            }

            hasForwardSurfaceHit = false;
            forwardSurfaceDistance = float.MaxValue;

            Collider chosenCollider = null;
            IInteractable chosenInteractable = null;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = rayHitBuffer[i].collider;
                if (col == null) continue;
                bool isSelf = col.transform == playerRoot || col.transform.IsChildOf(playerRoot);
                if (isSelf) continue;

                float hitDistFromEye = rayHitBuffer[i].distance + 0.10f;

                if (!col.isTrigger && !hasForwardSurfaceHit)
                {
                    hasForwardSurfaceHit = true;
                    forwardSurfaceDistance = hitDistFromEye;
                }

                if (hitDistFromEye <= interactRange)
                {
                    IInteractable candidate = ReferenceEquals(col, lastHitCollider)
                        ? lastHitInteractable
                        : col.GetComponentInParent<IInteractable>();

                    if (candidate != null)
                    {
                        chosenCollider = col;
                        chosenInteractable = candidate;
                        break;
                    }
                }

                // 불투명 물리 벽·가구를 만나면 그 뒤쪽 상호작용 물체는 차폐로 차단
                if (!col.isTrigger)
                {
                    break;
                }
            }

            lastHitCollider = chosenCollider;
            lastHitInteractable = chosenInteractable;

            if (chosenInteractable != null)
            {
                if (!ReferenceEquals(currentTarget, chosenInteractable))
                {
                    currentTarget = chosenInteractable;
                    CancelHold();
                }
                return;
            }

            ClearTarget();
        }

        private void ProcessHoldInput()
        {
            if (currentTarget == null)
            {
                CancelHold();
                return;
            }

            bool pressed = ScotomaInput.InteractPressedThisFrame();
            bool held = ScotomaInput.InteractHeld();
            EventSystem eventSystem = EventSystem.current;
            if ((!pressed && !held) || (eventSystem != null && eventSystem.IsPointerOverGameObject()))
            {
                CancelHold();
                return;
            }

            if (!currentTarget.CanInteract())
            {
                CancelHold();
                if (pressed && currentTarget is ILockedInteractableFeedback lockedFeedback)
                {
                    lockedFeedback.OnLockedInteractAttempt();
                }
                return;
            }

            // 즉발형 상호작용(HoldDuration <= 0, 단서 문서·키카드·주사기)은 PressedThisFrame으로 처리하여
            // 문서 닫기 직후 키를 잠깐 누르고 있어도 다음 프레임에 재열림되는 현상을 방지
            float holdDuration = currentTarget.HoldDuration;
            if (holdDuration <= 0.0f)
            {
                if (pressed)
                {
                    IInteractable completedTarget = currentTarget;
                    CancelHold();
                    completedTarget.OnInteractComplete();
                }
                else
                {
                    CancelHold();
                }
                return;
            }

            if (held)
            {
                isHolding = true;
                currentHoldTimer += Time.deltaTime;

                if (currentHoldTimer >= holdDuration)
                {
                    IInteractable completedTarget = currentTarget;
                    CancelHold();
                    completedTarget.OnInteractComplete();
                }
            }
            else
            {
                CancelHold();
            }
        }

        public void CancelHold()
        {
            currentHoldTimer = 0.0f;
            isHolding = false;
        }

        private void ClearTarget()
        {
            currentTarget = null;
            CancelHold();
        }

        private void OnDrawGizmosSelected()
        {
            Camera cam = playerCamera != null ? playerCamera : Camera.main;
            if (cam == null) return;

            Gizmos.color = currentTarget != null ? Color.green : Color.white;
            Gizmos.DrawRay(cam.transform.position, cam.transform.forward * interactRange);
        }
    }
}
