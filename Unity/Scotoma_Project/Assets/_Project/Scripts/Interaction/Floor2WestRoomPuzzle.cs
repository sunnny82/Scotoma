using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    public enum Floor2WestAccessStage
    {
        CartBlocking,
        PreparationOpen,
        ArchivePassTaken,
        ArchiveOpen,
        ResearchOpen
    }

    internal enum Floor2WestAction
    {
        DiagnosticTerminal = 2,
        PreparationDoor = 8,
        ResearchDoor = 10
    }

    public sealed class Floor2WestRoomPuzzle : MonoBehaviour
    {
        private static readonly Quaternion OpenHinge = Quaternion.Euler(0f, -94f, 0f);
        private const float PreparationClosedAngle = -7f;
        private const float PreparationBreachedAngle = 96f;
        [SerializeField] private Transform[] hinges = new Transform[4];
        [SerializeField] private BoxCollider[] seals = new BoxCollider[4];
        [SerializeField] private Transform preparationCart;

        private FloorTransitionManager flow;
        private Vector3 cartStart;
        private Quaternion cartRotation;
        private bool preparationOpen;

        internal Vector3 PreparationDoorPosition => seals[0].transform.position;
        internal Vector3 PreparationDoorInsideFace => seals[0].transform.TransformPoint(
            seals[0].center + Vector3.forward * (seals[0].size.z * 0.5f));
        internal Vector3 PreparationDoorExterior => PreparationDoorPosition - seals[0].transform.forward * 1.12f +
            Vector3.up * 0.045f;
        internal Vector3 PreparationDoorViewpoint => PreparationDoorPosition + seals[0].transform.TransformDirection(
            new Vector3(1.20f, 1.58f, -2.42f));

        private bool IsResearchOpen
        {
            get
            {
                var progress = flow.Progress;
                return progress.WestRoomAccess == Floor2WestAccessStage.ResearchOpen ||
                    progress.HasUnlockedFloor2EastUtilitiesGate || progress.HasFloor2To3FKeycard;
            }
        }

        private void Start()
        {
            flow = FloorTransitionManager.Instance;
            if (flow == null) return;
            if (preparationCart != null)
            {
                cartStart = preparationCart.position;
                cartRotation = preparationCart.rotation;
            }
            RestorePreparationDoor(flow.Progress.HasBreachedFloor2PreparationRoom);
            flow.OnProgressChanged += ApplyProgress;
            ApplyProgress(flow.Progress);
        }

        private void OnDestroy()
        {
            if (flow != null) flow.OnProgressChanged -= ApplyProgress;
        }

        private void ApplyProgress(RunProgressState progress)
        {
            if (preparationOpen != progress.HasBreachedFloor2PreparationRoom)
                RestorePreparationDoor(progress.HasBreachedFloor2PreparationRoom);
            SetDoor(1, true, Quaternion.identity);
            bool open = IsResearchOpen;
            SetDoor(2, open, Quaternion.identity);
            SetDoor(3, open, Quaternion.identity);
        }

        internal void RestorePreparationDoor(bool open)
        {
            preparationOpen = open;
            seals[0].enabled = !open;
            SetPreparationImpact(0f, open ? 1f : 0f);
        }

        internal void SetPreparationImpact(float shake, float openFraction)
        {
            float angle = Mathf.Lerp(PreparationClosedAngle, PreparationBreachedAngle, openFraction) + shake;
            hinges[0].localRotation = Quaternion.Euler(0f, angle, 0f);
            if (preparationCart == null) return;

            preparationCart.SetPositionAndRotation(
                cartStart + new Vector3(1.67f, 0f, -0.20f) * openFraction,
                Quaternion.Euler(0f, 38f * openFraction, 0f) * cartRotation);
        }

        private void SetDoor(int index, bool open, Quaternion lockedAngle)
        {
            hinges[index].localRotation = open ? OpenHinge : lockedAngle;
            seals[index].enabled = !open;
        }

        private bool CanUseControls => flow != null && !flow.IsTransitioning && !PauseAndOptionsUI.IsOpen &&
            !DocumentReaderUI.IsReading && !InventoryUI.IsOpen && !BreakerPuzzleUI.IsOpen;

        internal bool Available(Floor2WestAction action) =>
            action == Floor2WestAction.DiagnosticTerminal && CanUseControls && !IsResearchOpen;

        internal string Prompt(Floor2WestAction action)
        {
            if (!CanUseControls) return string.Empty;
            if (action == Floor2WestAction.PreparationDoor)
                return preparationOpen ? string.Empty : ScotomaLocalization.Get("west_signal.prep_fault", "준비실 문 · 구동부 고장");
            if (IsResearchOpen) return string.Empty;
            return action == Floor2WestAction.DiagnosticTerminal
                ? ScotomaLocalization.Get("west_signal.operate", "[E] A1 출입 회로 점검")
                : ScotomaLocalization.Get("west_signal.remote_lock", "연구실 문 · A3 기록실 원격 제어");
        }

        internal void Interact(Floor2WestAction action, Vector3 position)
        {
            if (!Available(action)) return;
            BreakerPuzzleUI.EnsureInstance()?.OpenResearchSignal(position, flow.RecordFloor2ResearchRoomUnlocked);
        }

        internal void LockedFeedback(Floor2WestAction action, Vector3 position)
        {
            if (string.IsNullOrEmpty(Prompt(action))) return;
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, position, 0.55f, 9f);
        }

        internal static string L(string key, string fallback) => ScotomaLocalization.Get("west_signal." + key, fallback);
    }
}
