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
        [SerializeField] private float interactRange = 2.3f;
        [SerializeField] private float proximityProbeRange = 2.5f;
        [SerializeField] private LayerMask interactLayerMask = ~0;
        [SerializeField] private KeyCode interactKey = KeyCode.E;

        [Header("Status (Read-Only)")]
        [SerializeField] private float currentHoldTimer = 0.0f;
        [SerializeField] private bool isHolding = false;

        private Transform playerRoot;
        private IInteractable currentTarget;
        private Collider lastHitCollider;
        private IInteractable lastHitInteractable;
        private bool hasForwardSurfaceHit = false;
        private float forwardSurfaceDistance = float.MaxValue;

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

            // 기존 씬에 직렬화된 과도하게 긴 구버전 상호작용 거리(3.5m 등)를 씬 수정 없이 자연스러운 팔 뻗는 거리(2.3m)로 자동 보정
            if (interactRange > 2.6f)
            {
                interactRange = 2.3f;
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
            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame ||
                PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame ||
                BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame)
            {
                ClearTarget();
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                ClearTarget();
                hasForwardSurfaceHit = false;
                forwardSurfaceDistance = float.MaxValue;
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
            Vector3 origin = camTransform.position + camTransform.forward * 0.15f;
            float probeDistance = Mathf.Max(interactRange, proximityProbeRange);
            float maxRayDist = Mathf.Max(0.1f, probeDistance - 0.15f);

            if (Physics.Raycast(origin, camTransform.forward, out RaycastHit hit, maxRayDist, interactLayerMask, QueryTriggerInteraction.Collide))
            {
                Collider hitCollider = hit.collider;
                bool isSelf = hitCollider.transform == playerRoot || hitCollider.transform.IsChildOf(playerRoot);
                float hitDistanceFromEye = hit.distance + 0.15f;

                if (!isSelf && !hitCollider.isTrigger)
                {
                    hasForwardSurfaceHit = true;
                    forwardSurfaceDistance = hitDistanceFromEye;
                }
                else
                {
                    hasForwardSurfaceHit = false;
                    forwardSurfaceDistance = float.MaxValue;
                }

                if (hitDistanceFromEye <= interactRange)
                {
                    // 동일 콜라이더를 연속 조준 중이면 GetComponentInParent 호출 생략 (프레임당 탐색 비용 절감)
                    if (!ReferenceEquals(hitCollider, lastHitCollider))
                    {
                        lastHitCollider = hitCollider;
                        lastHitInteractable = isSelf ? null : hitCollider.GetComponentInParent<IInteractable>();
                    }

                    if (lastHitInteractable != null)
                    {
                        if (!ReferenceEquals(currentTarget, lastHitInteractable))
                        {
                            currentTarget = lastHitInteractable;
                            CancelHold();
                        }
                        return;
                    }
                }
            }
            else
            {
                hasForwardSurfaceHit = false;
                forwardSurfaceDistance = float.MaxValue;
                lastHitCollider = null;
                lastHitInteractable = null;
            }

            ClearTarget();
        }

        private void ProcessHoldInput()
        {
            if (currentTarget == null || !currentTarget.CanInteract())
            {
                CancelHold();
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                CancelHold();
                return;
            }

            // 즉발형 상호작용(HoldDuration <= 0, 단서 문서·키카드·주사기)은 GetKeyDown으로 처리하여
            // 문서 닫기 직후 키를 잠깐 누르고 있어도 다음 프레임에 재열림되는 현상을 방지
            if (currentTarget.HoldDuration <= 0.0f)
            {
                if (Input.GetKeyDown(interactKey))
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

            if (Input.GetKey(interactKey))
            {
                isHolding = true;
                currentHoldTimer += Time.deltaTime;

                if (currentHoldTimer >= currentTarget.HoldDuration)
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
