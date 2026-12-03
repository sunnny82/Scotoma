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
        [SerializeField] private Transform[] hinges = new Transform[4];
        [SerializeField] private BoxCollider[] seals = new BoxCollider[4];

        private FloorTransitionManager flow;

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
            flow.OnProgressChanged += ApplyProgress;
            ApplyProgress(flow.Progress);
        }

        private void OnDestroy()
        {
            if (flow != null) flow.OnProgressChanged -= ApplyProgress;
        }

        private void ApplyProgress(RunProgressState _)
        {
            SetDoor(0, false, Quaternion.Euler(0f, -7f, 0f));
            SetDoor(1, true, Quaternion.identity);
            bool open = IsResearchOpen;
            SetDoor(2, open, Quaternion.identity);
            SetDoor(3, open, Quaternion.identity);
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
            if (action == Floor2WestAction.PreparationDoor) return L("prep_fault", "준비실 문 · 구동부 고장");
            if (IsResearchOpen) return string.Empty;
            return action == Floor2WestAction.DiagnosticTerminal
                ? L("operate", "[E] A1 출입 회로 점검")
                : L("remote_lock", "연구실 문 · A3 기록실 원격 제어");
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
