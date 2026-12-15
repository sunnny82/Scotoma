using System;
using UnityEngine;
using Scotoma.UI;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 단서 문서 내부에 함께 표시할 임상 도식 유형 열거형
    /// </summary>
    public enum ClueDiagramType
    {
        None = 0,
        ScotomaVisionDiagram = 1 // 괴물 양옆 돌출 안구(측면 ±20°~160° 위험) 및 정면 사각지대(±20° 안전) 도식
    }

    /// <summary>
    /// 단서 문서 데이터 페이로드 (제목, 분류 스탬프, 메타데이터, 본문, 부가 도식)
    /// </summary>
    [Serializable]
    public struct ClueDocumentData
    {
        public string DocumentId;
        public string ClassificationStamp;
        public string Title;
        public string MetadataLine;
        public string BodyText;
        public string DiagramCaption;
        public ClueDiagramType DiagramType;
    }

    /// <summary>
    /// 찢어진 단서 종이 조각 데이터 페이로드 (부분 열람 및 전 조각 수집 시 완전판 복원 지원)
    /// </summary>
    [Serializable]
    public struct ClueFragmentData
    {
        public string FragmentId;
        public string ParentDocumentId;
        public int FragmentIndex;
        public int TotalFragments;
        public string FragmentExcerpt;
        public ClueDocumentData ParentDocument;
    }

    /// <summary>
    /// 책상·기록판·서류 소품에 부착되어 E키 상호작용으로 몰입형 단서 문서 뷰어를 여는 컴포넌트.
    /// 단일 문서 또는 찢어진 단서 조각(Fragment)을 모두 지원합니다.
    /// </summary>
    public class ClueDocument : MonoBehaviour, IInteractable
    {
        [SerializeField] private ClueDocumentData data;
        [SerializeField] private ClueFragmentData fragmentData;
        [SerializeField] private bool isFragment = false;
        [SerializeField] private bool hasBeenRead = false;

        private Light unreadGlintLight;
        private string cachedPrompt;

        public event Action<ClueDocument> OnDocumentRead;

        public ClueDocumentData Data => isFragment ? fragmentData.ParentDocument : data;
        public ClueFragmentData FragmentData => fragmentData;
        public bool IsFragment => isFragment;
        public bool HasBeenRead => hasBeenRead;
        public float HoldDuration => 0.0f;

        public void Configure(ClueDocumentData documentData, Light optionalUnreadGlint = null)
        {
            isFragment = false;
            data = documentData;
            unreadGlintLight = optionalUnreadGlint;
            cachedPrompt = string.IsNullOrEmpty(documentData.Title)
                ? "[E] 단서 문서 열람"
                : "[E] 열람: " + documentData.Title;
        }

        public void ConfigureFragment(ClueFragmentData fragment, Light optionalUnreadGlint = null)
        {
            isFragment = true;
            fragmentData = fragment;
            data = fragment.ParentDocument;
            unreadGlintLight = optionalUnreadGlint;
            string title = string.IsNullOrEmpty(fragment.ParentDocument.Title) ? "찢어진 문서" : fragment.ParentDocument.Title;
            cachedPrompt = $"[E] 단서 조각 회수: {title} ({fragment.FragmentIndex}/{fragment.TotalFragments})";
        }

        public bool CanInteract()
        {
            if (isFragment && hasBeenRead) return false;
            return !DocumentReaderUI.IsReading && !BreakerPuzzleUI.IsOpen && !InventoryUI.IsOpen;
        }

        public string GetInteractPrompt()
        {
            if (string.IsNullOrEmpty(cachedPrompt))
            {
                cachedPrompt = isFragment ? "[E] 단서 조각 회수" : "[E] 단서 문서 열람";
            }
            return cachedPrompt;
        }

        public void OnInteractComplete()
        {
            if (DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen || InventoryUI.IsOpen) return;

            DocumentReaderUI reader = DocumentReaderUI.EnsureInstance();
            if (reader == null) return;

            hasBeenRead = true;
            if (unreadGlintLight != null)
            {
                unreadGlintLight.intensity = 0.0f;
                unreadGlintLight.enabled = false;
            }

            if (isFragment)
            {
                reader.CollectFragment(fragmentData);
                gameObject.SetActive(false);
            }
            else
            {
                reader.OpenDocument(data);
            }
            OnDocumentRead?.Invoke(this);
        }

        public void ResetInteractable()
        {
            if (isFragment)
            {
                DocumentReaderUI reader = DocumentReaderUI.Instance;
                bool alreadyDone = reader != null &&
                    (reader.HasReadDocument(fragmentData.ParentDocumentId) || reader.HasCollectedFragment(fragmentData.FragmentId));
                hasBeenRead = alreadyDone;
                gameObject.SetActive(!alreadyDone);
                if (unreadGlintLight != null)
                {
                    unreadGlintLight.enabled = !alreadyDone;
                    unreadGlintLight.intensity = alreadyDone ? 0.0f : 0.45f;
                }
                return;
            }

            bool alreadyRead = DocumentReaderUI.Instance != null && DocumentReaderUI.Instance.HasReadDocument(data.DocumentId);
            hasBeenRead = alreadyRead;
            if (unreadGlintLight != null)
            {
                unreadGlintLight.enabled = !alreadyRead;
                unreadGlintLight.intensity = alreadyRead ? 0.0f : 0.45f;
            }
        }
    }
}
