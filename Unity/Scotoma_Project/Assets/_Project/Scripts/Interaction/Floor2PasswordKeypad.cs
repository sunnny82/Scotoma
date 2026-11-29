using Scotoma.Core;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    public sealed class Floor2PasswordKeypad : MonoBehaviour, IInteractable
    {
        [SerializeField] private Floor2ProgressionGate gate;

        public float HoldDuration => 0f;
        public bool CanInteract() => gate != null && gate.IsLocked &&
            !PauseAndOptionsUI.IsOpen && !DocumentReaderUI.IsReading && !BreakerPuzzleUI.IsOpen && !InventoryUI.IsOpen;

        public string GetInteractPrompt() => gate != null && !gate.IsLocked
            ? ScotomaLocalization.Get("research_keypad.unlocked", "출입 허용")
            : ScotomaLocalization.Get("research_keypad.prompt", "[E] 연구실 키패드");

        public void OnInteractComplete()
        {
            if (!CanInteract()) return;
            BreakerPuzzleUI.EnsureInstance()?.OpenResearchKeypad(Floor2ResearchPassword.Code, transform.position, CompletePuzzle);
        }

        private void CompletePuzzle()
        {
            if (gate == null || !gate.IsLocked) return;
            FloorTransitionManager.Instance?.RecordFloor2WestResearchGateUnlocked();
            gate.Unlock();
        }

        public void ResetInteractable() { }
    }
}
