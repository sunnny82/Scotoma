using UnityEngine;
using Scotoma.Core;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 키카드 3개를 모두 회수한 뒤 홀드 상호작용으로 개방하여 탈출(Clear)하는 방폭 해치 컴포넌트
    /// </summary>
    public class BlastHatch : MonoBehaviour, IInteractable
    {
        [Header("Hatch Settings")]
        [SerializeField] private float holdDuration = 2.0f;

        [Header("State (Read-Only)")]
        [SerializeField] private bool isOpened = false;

        private const string UnlockedPrompt = "[E] 홀드 (2.0초) : 방폭 해치 개방 및 탈출!";
        private const string LockedPrompt = "[잠김] 보안 키카드 3개를 모두 회수해야 개방됩니다";

        public float HoldDuration => holdDuration;
        public bool IsOpened => isOpened;

        public bool CanInteract()
        {
            if (isOpened) return false;
            return GameManager.Instance != null && GameManager.Instance.HasAllKeycards;
        }

        public string GetInteractPrompt()
        {
            if (GameManager.Instance != null && GameManager.Instance.HasAllKeycards)
            {
                return UnlockedPrompt;
            }
            return LockedPrompt;
        }

        public void OnInteractComplete()
        {
            if (isOpened) return;
            if (!CanInteract()) return;

            isOpened = true;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.TriggerVictory();
            }
        }

        public void ResetInteractable()
        {
            isOpened = false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(transform.position, new Vector3(2.2f, 2.5f, 1.0f));
        }
    }
}
