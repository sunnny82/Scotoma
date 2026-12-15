using System.Collections;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Player;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    public sealed class Floor2ObservationGate : MonoBehaviour, IInteractable, ILockedInteractableFeedback
    {
        private enum DoorState { Locked, Moving, Open, Jammed }

        [SerializeField] private Transform leftPanel;
        [SerializeField] private Transform rightPanel;
        [SerializeField] private BoxCollider blockingCollider;
        [SerializeField] private BoxCollider rackPassageBarrier;
        [SerializeField] private Renderer statusIndicator;
        [SerializeField] private Material lockedMaterial;
        [SerializeField] private Material unlockedMaterial;
        [SerializeField] private Keycard accessCard;

        private const float PanelTravel = 1.30f;
        private const float StuckGapPerPanel = 0.08f;
        private const float EntryDepth = 1.20f;

        private FloorTransitionManager flow;
        private PlayerController player;
        private Vector3 leftClosed;
        private Vector3 rightClosed;
        private DoorState state;
        private bool showedExitCardHint;

        public float HoldDuration => 0f;

        private void Start()
        {
            leftClosed = leftPanel.localPosition;
            rightClosed = rightPanel.localPosition;
            blockingCollider.enabled = true;
            if (rackPassageBarrier != null) rackPassageBarrier.enabled = true;
            statusIndicator.sharedMaterial = lockedMaterial;
            player = FindAnyObjectByType<PlayerController>();
            flow = FloorTransitionManager.Instance;
            if (flow == null) return;
            flow.OnProgressChanged += SynchronizeProgress;
            SynchronizeProgress(flow.Progress);
        }

        private void OnDestroy()
        {
            if (flow != null) flow.OnProgressChanged -= SynchronizeProgress;
        }

        private void SynchronizeProgress(RunProgressState progress)
        {
            if (progress.HasFloor2ObservationKeycard)
            {
                accessCard.gameObject.SetActive(false);
            }
            else if (!accessCard.gameObject.activeSelf)
            {
                accessCard.ResetInteractable();
            }
            UpdateRackBarrier(progress.HasFloor2To3FKeycard);
        }

        private void UpdateRackBarrier(bool hasExitCard)
        {
            if (rackPassageBarrier != null)
                rackPassageBarrier.enabled = state != DoorState.Jammed || !hasExitCard;
        }

        private void Update()
        {
            if (state != DoorState.Jammed || showedExitCardHint || rackPassageBarrier == null ||
                !rackPassageBarrier.enabled || player == null || !player.CanMove || player.IsForcedLookActive ||
                flow == null || flow.IsTransitioning || HUDController.Instance == null)
                return;

            Bounds approach = rackPassageBarrier.bounds;
            Vector3 position = player.transform.position;
            if (position.x < approach.min.x || position.x > approach.max.x ||
                position.z < approach.center.z || position.z > approach.max.z + 4f)
                return;

            HUDController.Instance.ShowMonologue(L("blocked_passage", "통로가 막혀 있어... 관찰실 안쪽에 놓친 게 있나."), 3.4f);
            showedExitCardHint = true;
        }

        private bool CanUseReader() => flow != null && !flow.IsTransitioning && player != null &&
            blockingCollider.transform.InverseTransformPoint(player.transform.position).z > 0f &&
            !PauseAndOptionsUI.IsOpen && !DocumentReaderUI.IsReading && !InventoryUI.IsOpen && !BreakerPuzzleUI.IsOpen;

        public bool CanInteract() => state == DoorState.Locked && CanUseReader() &&
            flow.Progress.HasFloor2ObservationKeycard && Floor2EastInterlock.IsAuthorized(flow.Progress);

        public string GetInteractPrompt()
        {
            if (!CanUseReader()) return string.Empty;
            return state switch
            {
                DoorState.Locked when !Floor2EastInterlock.IsAuthorized(flow.Progress) =>
                    Floor2EastInterlock.L("east_interlock.reader_pending", "북쪽 출입 권한 없음 · A4 발전실에서 승인 필요"),
                DoorState.Locked when flow.Progress.HasFloor2ObservationKeycard => L("scan", "[E] 관찰실 키카드 찍기"),
                DoorState.Locked => L("card_required", "관찰실 키카드 필요"),
                DoorState.Jammed => L("jammed", "문 구동부 고장"),
                _ => string.Empty
            };
        }

        public void OnInteractComplete()
        {
            if (CanInteract()) StartCoroutine(OpenThenJam());
        }

        public void OnLockedInteractAttempt()
        {
            if (CanUseReader() && (state == DoorState.Locked || state == DoorState.Jammed))
                ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, transform.position, 0.55f, 8f);
        }

        public void ResetInteractable() { }

        private IEnumerator OpenThenJam()
        {
            state = DoorState.Moving;
            statusIndicator.sharedMaterial = unlockedMaterial;
            var audio = ScotomaAudioManager.Instance;
            Vector3 doorway = blockingCollider.transform.position + Vector3.up;
            audio?.PlaySfx3D(ScotomaSfxId.TerminalGranted, transform.position, 0.55f, 8f);
            audio?.PlaySfx3D(ScotomaSfxId.DoorSlide, doorway, 0.8f, 14f);
            yield return Slide(0f, PanelTravel, 0.65f);

            blockingCollider.enabled = false;
            state = DoorState.Open;
            while (player != null && !HasCrossed()) yield return null;
            if (player == null) yield break;

            state = DoorState.Moving;
            blockingCollider.enabled = true;
            statusIndicator.sharedMaterial = lockedMaterial;
            audio?.PlaySfx3D(ScotomaSfxId.DoorSlide, doorway, 0.85f, 14f, 1.08f, 1.14f);
            yield return Slide(PanelTravel, StuckGapPerPanel, 0.23f);
            audio?.PlaySfx3D(ScotomaSfxId.BumpMetal, doorway, 0.9f, 13f);
            state = DoorState.Jammed;
            UpdateRackBarrier(flow != null && flow.Progress.HasFloor2To3FKeycard);
            HUDController.Instance?.ShowMonologue(L("fault_line", "문이 걸렸어. 이쪽에서는 열리지 않아."), 3f);
        }

        private bool HasCrossed()
        {
            Vector3 local = blockingCollider.transform.InverseTransformPoint(player.transform.position);
            return local.z <= -EntryDepth && Mathf.Abs(local.x) < blockingCollider.size.x * 0.5f;
        }

        private IEnumerator Slide(float from, float to, float duration)
        {
            float time = 0f;
            while (time < duration)
            {
                MovePanels(Mathf.SmoothStep(from, to, time / duration));
                time += Time.deltaTime;
                yield return null;
            }
            MovePanels(to);
        }

        private void MovePanels(float offset)
        {
            leftPanel.localPosition = leftClosed + Vector3.left * offset;
            rightPanel.localPosition = rightClosed + Vector3.right * offset;
        }

        internal static string L(string key, string fallback) => ScotomaLocalization.Get("observation_gate." + key, fallback);
        internal static string ExitCardHint => L("exit_card_required", "상층 보안 카드 미확인");
    }
}
