using Scotoma.Core;
using TMPro;
using UnityEngine;

namespace Scotoma.Interaction
{
    public sealed class Floor2EastInterlockControl : MonoBehaviour, IInteractable
    {
        [SerializeField] private Floor2EastInterlock owner;
        [SerializeField] private Floor2EastControlAction action;
        [SerializeField] private Transform handle;
        [SerializeField] private TMP_Text label;

        private string prompt;

        public float HoldDuration => 0f;
        public bool CanInteract() => owner != null && owner.CanInteract(action);
        public string GetInteractPrompt() => CanInteract() ? prompt : string.Empty;
        public void OnInteractComplete() => owner?.Interact(action, transform.position);
        public void ResetInteractable() { }

        private void OnEnable() => ScotomaLocalization.OnLanguageChanged += ApplyLanguage;
        private void OnDisable() => ScotomaLocalization.OnLanguageChanged -= ApplyLanguage;
        private void ApplyLanguage(ScotomaLanguage _) => Refresh();

        internal void Refresh()
        {
            if (owner == null) return;
            var status = owner.Status(action);
            var actionLabel = action switch
            {
                Floor2EastControlAction.Workshop => Floor2EastInterlock.L("east_interlock.workshop", "[E] 이송 레버"),
                Floor2EastControlAction.Transfer => Floor2EastInterlock.L("east_interlock.transfer", "[E] 분기 모드 변경"),
                Floor2EastControlAction.Parts => Floor2EastInterlock.L("east_interlock.parts", "[E] 복귀 접점 조작"),
                Floor2EastControlAction.Approve => Floor2EastInterlock.L("east_interlock.approve", "[E] 북쪽 출입 승인"),
                _ => Floor2EastInterlock.L("east_interlock.notes", "[E] 정비표 읽기")
            };
            prompt = action >= Floor2EastControlAction.WorkshopNotes ? actionLabel : actionLabel + " · " + status;
            if (label != null) label.text = status;
            if (handle != null) handle.localRotation = Quaternion.Euler(0f, 0f, owner.HandleAngle(action));
        }
    }
}
