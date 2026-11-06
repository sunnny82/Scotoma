using UnityEngine;
using UnityEngine.EventSystems;
using Scotoma.Core;
using Scotoma.Player;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 플레이어 시선 중심 Raycast 기반 홀드형(Channeled) 상호작용 제어 컴포넌트
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private PlayerController playerController;

        [Header("Interaction Settings")]
        [SerializeField] private float interactRange = 3.5f;
        [SerializeField] private LayerMask interactLayerMask = ~0;
        [SerializeField] private KeyCode interactKey = KeyCode.E;

        [Header("Status (Read-Only)")]
        [SerializeField] private float currentHoldTimer = 0.0f;
        [SerializeField] private bool isHolding = false;

        private IInteractable currentTarget;

        public IInteractable CurrentTarget => currentTarget;
        public bool IsHolding => isHolding;
        public float InteractRange => interactRange;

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
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                ClearTarget();
                return;
            }

            // 눈을 깜빡이는 중에는 시야가 차단되므로 홀드 진행이 즉시 취소됨 (시선-상호작용 딜레마)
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
                return;
            }

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, interactRange, interactLayerMask, QueryTriggerInteraction.Collide))
            {
                IInteractable detected = hit.collider.GetComponentInParent<IInteractable>();
                if (detected != null)
                {
                    if (!ReferenceEquals(currentTarget, detected))
                    {
                        currentTarget = detected;
                        CancelHold();
                    }
                    return;
                }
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

            // UI 클릭 간섭 차단 (AGENTS.md 4.4 불변 규칙)
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                CancelHold();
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
