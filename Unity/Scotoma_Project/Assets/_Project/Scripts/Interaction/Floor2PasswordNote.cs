using Scotoma.Core;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    // One source of truth for both the memo and the keypad.
    public static class Floor2ResearchPassword
    {
        public const string Code = "7391";
    }

    public sealed class Floor2PasswordNote : MonoBehaviour, IInteractable
    {
        public float HoldDuration => 0f;
        public bool CanInteract() => !PauseAndOptionsUI.IsOpen && !DocumentReaderUI.IsReading &&
            !BreakerPuzzleUI.IsOpen && !InventoryUI.IsOpen;

        public string GetInteractPrompt() => ScotomaLocalization.Get("research_keypad.note_prompt", "[E] 직원 메모 읽기");

        public void OnInteractComplete()
        {
            if (!CanInteract()) return;
            var data = new ClueDocumentData
            {
                DocumentId = "2F_Staff_Research_Access_Memo",
                ClassificationStamp = "STAFF ONLY // 2F",
                Title = ScotomaLocalization.Get("research_keypad.note_title", "직원 인수인계 메모"),
                MetadataLine = ScotomaLocalization.Get("research_keypad.note_meta", "연구실 출입 관리"),
                BodyText = string.Format(ScotomaLocalization.Get("research_keypad.note_body",
                    "서쪽 연구실 차단문의 임시 출입 비밀번호를 변경했다.\n\n비밀번호: {0}\n\n교대 근무자는 번호를 확인한 뒤 이 메모를 폐기할 것."), Floor2ResearchPassword.Code),
                DiagramType = ClueDiagramType.None
            };
            DocumentReaderUI.EnsureInstance()?.OpenTemporaryNote(data);
        }

        public void ResetInteractable() { }
    }
}
