using UnityEngine;

namespace Scotoma.Interaction
{
    public sealed class Floor2WestRoomControl : MonoBehaviour, IInteractable, ILockedInteractableFeedback
    {
        [SerializeField] private Floor2WestRoomPuzzle owner;
        [SerializeField] private Floor2WestAction action;

        public float HoldDuration => 0f;
        public bool CanInteract() => owner != null && owner.Available(action);
        public string GetInteractPrompt() => owner == null ? string.Empty : owner.Prompt(action);
        public void OnInteractComplete() => owner?.Interact(action, transform.position);
        public void OnLockedInteractAttempt() => owner?.LockedFeedback(action, transform.position);
        public void ResetInteractable() { }
    }
}
