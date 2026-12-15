using Scotoma.Audio;
using Scotoma.Core;
using UnityEngine;

namespace Scotoma.Interaction
{
    public sealed class Floor2IsolationControl : MonoBehaviour, IInteractable, ILockedInteractableFeedback
    {
        [SerializeField] private Floor2IsolationEncounter owner;
        [SerializeField] private Floor2IsolationAction action;

        public float HoldDuration => 0f;
        public bool CanInteract() => owner != null && owner.IsAvailable(action);
        public string GetInteractPrompt()
        {
            if (owner == null) return string.Empty;
            if (action == Floor2IsolationAction.AccessReader) return owner.SouthAccessPrompt();
            if (!CanInteract()) return string.Empty;
            return action == Floor2IsolationAction.ReadLog
                ? ScotomaLocalization.Get("a7_isolation.read", "[E] A7 이송 기록 읽기")
                : ScotomaLocalization.Get("a7_isolation.monitor", "[E] 감시 영상 확인");
        }

        public void OnLockedInteractAttempt()
        {
            if (action == Floor2IsolationAction.AccessReader && !CanInteract() && !string.IsNullOrEmpty(GetInteractPrompt()))
                ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, transform.position, 0.58f, 10f);
        }
        public void OnInteractComplete() => owner?.Interact(action);
        public void ResetInteractable() { }
    }
}
