using UnityEngine;
using Scotoma.Core;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 홀드형 스캔 상호작용으로 회수하는 보안 키카드 컴포넌트
    /// </summary>
    public class Keycard : MonoBehaviour, IInteractable
    {
        [Header("Keycard Settings")]
        [SerializeField] private int keycardId = 1;
        [SerializeField] private float holdDuration = 1.5f;
        [SerializeField] private float rotateSpeed = 50.0f;

        [Header("State (Read-Only)")]
        [SerializeField] private bool isCollected = false;

        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private string cachedPrompt;

        public float HoldDuration => holdDuration;
        public bool IsCollected => isCollected;
        public int KeycardId => keycardId;

        private void Awake()
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            BuildPromptCache();
        }

        private void OnValidate()
        {
            BuildPromptCache();
        }

        private void BuildPromptCache()
        {
            cachedPrompt = $"[E] 홀드 ({holdDuration:F1}초) : 보안 키카드 #{keycardId} 스캔 및 회수";
        }

        private void Update()
        {
            if (isCollected) return;

            // 시각적 식별을 위한 제자리 회전 연출
            transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
        }

        public bool CanInteract()
        {
            return !isCollected;
        }

        public string GetInteractPrompt()
        {
            if (string.IsNullOrEmpty(cachedPrompt))
            {
                BuildPromptCache();
            }
            return cachedPrompt;
        }

        public void OnInteractComplete()
        {
            if (isCollected) return;

            isCollected = true;
            gameObject.SetActive(false);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddKeycard();
            }
        }

        public void ResetInteractable()
        {
            isCollected = false;
            transform.position = initialPosition;
            transform.rotation = initialRotation;
            gameObject.SetActive(true);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, 0.75f);
        }
    }
}
