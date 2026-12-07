using System;
using System.Collections;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    internal enum Floor2EastControlAction
    {
        Workshop, Transfer, Parts, Approve, WorkshopNotes, PowerNotes, PartsNotes
    }

    public sealed class Floor2EastInterlock : MonoBehaviour
    {
        private enum Transfer { Service, Test, Return }

        [Flags]
        private enum Routes
        {
            HallToWorkshop = 1, WorkshopToPower = 2, PowerToParts = 4, PartsToHall = 8
        }

        [Serializable]
        private sealed class Shutter
        {
            [SerializeField] private BoxCollider blocker;
            [SerializeField] private Transform panels;
            [SerializeField] private Renderer indicator;

            private Vector3 closed;
            private float travel;
            private float fraction;

            public void Setup()
            {
                closed = panels.localPosition;
                travel = blocker.size.y + 0.16f;
            }

            public void SetIndicator(Material material) => indicator.sharedMaterial = material;

            public bool Move(bool open, float step)
            {
                float target = open ? 1f : 0f;
                fraction = Mathf.MoveTowards(fraction, target, step);
                blocker.enabled = !open || fraction < 1f;
                panels.localPosition = closed + Vector3.up * (travel * fraction);
                panels.gameObject.SetActive(fraction < 1f);
                return fraction == target;
            }

            public Vector3 Position => blocker.transform.position + Vector3.up;
        }

        [SerializeField] private Shutter[] shutters = new Shutter[4];
        [SerializeField] private Material lockedMaterial;
        [SerializeField] private Material openMaterial;

        private Floor2EastInterlockControl[] controls;
        private FloorTransitionManager flow;
        private Coroutine movingShutters;
        private Transfer transfer;
        private Routes routes;
        private bool workshopBypass;
        private bool partsLatch;
        private bool authorized;

        public static bool IsAuthorized(RunProgressState progress) =>
            progress.HasAuthorizedFloor2ObservationInterlock || progress.HasFloor2To3FKeycard;

        private void Start()
        {
            flow = FloorTransitionManager.Instance;
            controls = GetComponentsInChildren<Floor2EastInterlockControl>(true);
            foreach (var shutter in shutters) shutter.Setup();
            if (flow != null)
            {
                flow.OnProgressChanged += ApplyProgress;
                authorized = IsAuthorized(flow.Progress);
            }

            if (authorized) ApplyApprovedConfiguration();
            Refresh(true);
        }

        private void OnDestroy()
        {
            if (flow != null) flow.OnProgressChanged -= ApplyProgress;
        }

        private void ApplyProgress(RunProgressState progress)
        {
            bool next = IsAuthorized(progress);
            if (next == authorized) return;
            authorized = next;
            if (authorized) ApplyApprovedConfiguration();
            else
            {
                transfer = Transfer.Service;
                workshopBypass = false;
                partsLatch = false;
            }
            Refresh(false);
        }

        private void ApplyApprovedConfiguration()
        {
            workshopBypass = true;
            transfer = Transfer.Return;
            partsLatch = true;
        }

        private static Routes ComputeRoutes(bool workshop, Transfer mode, bool parts, bool approved)
        {
            Routes result = 0;
            if (!workshop) result |= Routes.HallToWorkshop;
            if (workshop && mode != Transfer.Test) result |= Routes.WorkshopToPower;
            if (mode == Transfer.Test || (mode == Transfer.Return && parts)) result |= Routes.PowerToParts;
            if ((mode == Transfer.Service && !parts) || approved) result |= Routes.PartsToHall;
            return result;
        }

        private bool CanUseControls => flow != null && !flow.IsTransitioning && !PauseAndOptionsUI.IsOpen &&
            !DocumentReaderUI.IsReading && !InventoryUI.IsOpen && !BreakerPuzzleUI.IsOpen;

        internal bool CanInteract(Floor2EastControlAction action) =>
            CanUseControls && (!authorized || action >= Floor2EastControlAction.WorkshopNotes);

        internal string Status(Floor2EastControlAction action) => action switch
        {
            Floor2EastControlAction.Workshop => workshopBypass
                ? L("east_interlock.w_bypass", "우회") : L("east_interlock.w_service", "정비"),
            Floor2EastControlAction.Transfer => transfer switch
            {
                Transfer.Test => L("east_interlock.mode_test", "시험"),
                Transfer.Return => L("east_interlock.mode_return", "복귀"),
                _ => L("east_interlock.mode_service", "정비")
            },
            Floor2EastControlAction.Parts => partsLatch
                ? L("east_interlock.p_locked", "고정") : L("east_interlock.p_free", "해제"),
            Floor2EastControlAction.Approve => authorized
                ? L("east_interlock.approved", "승인 완료") : L("east_interlock.pending", "승인 대기"),
            _ => L("east_interlock.instructions_label", "정비 절차")
        };

        internal float HandleAngle(Floor2EastControlAction action) => action switch
        {
            Floor2EastControlAction.Workshop => workshopBypass ? -35f : 35f,
            Floor2EastControlAction.Transfer => ((int)transfer - 1) * -42f,
            Floor2EastControlAction.Parts => partsLatch ? -35f : 35f,
            _ => 0f
        };

        internal void Interact(Floor2EastControlAction action, Vector3 position)
        {
            if (!CanInteract(action)) return;
            switch (action)
            {
                case Floor2EastControlAction.Workshop:
                    workshopBypass = !workshopBypass;
                    break;
                case Floor2EastControlAction.Transfer:
                    transfer = (Transfer)(((int)transfer + 1) % 3);
                    break;
                case Floor2EastControlAction.Parts:
                    partsLatch = !partsLatch;
                    break;
                case Floor2EastControlAction.Approve:
                    Verify(position);
                    return;
                default:
                    OpenServiceNote(action);
                    return;
            }

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.BreakerToggle, position, 0.55f, 10f);
            Refresh(false);
        }

        private void Verify(Vector3 position)
        {
            if (workshopBypass && partsLatch && transfer == Transfer.Return)
            {
                flow.RecordFloor2ObservationInterlockAuthorized();
                ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, position, 0.7f, 12f);
                HUDController.Instance?.ShowMonologue(L("east_interlock.granted", "북쪽 출입이 승인됐어. 부품실을 지나 복도로 돌아가자."), 4f);
                return;
            }

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, position, 0.6f, 10f);
            string reason = transfer != Transfer.Return
                ? L("east_interlock.deny_mode", "승인 거부 · 복귀 모드 필요")
                : !workshopBypass
                    ? L("east_interlock.deny_workshop", "승인 거부 · A5 우회 접점 열림")
                    : L("east_interlock.deny_parts", "승인 거부 · A6 복귀 접점 열림");
            HUDController.Instance?.ShowMonologue(reason, 3f);
        }

        private void OpenServiceNote(Floor2EastControlAction action)
        {
            string room = action == Floor2EastControlAction.WorkshopNotes ? "A5" :
                action == Floor2EastControlAction.PartsNotes ? "A6" : "A4";
            string body = action switch
            {
                Floor2EastControlAction.WorkshopNotes => L("east_interlock.note_workshop",
                    "정비는 복도 쪽 셔터를 열고, 우회는 발전실 쪽 셔터를 연다. 두 셔터는 동시에 열리지 않는다. 발전실 시험 중에는 우회문도 차단된다."),
                Floor2EastControlAction.PartsNotes => L("east_interlock.note_parts",
                    "복귀 접점을 고정하면 복도 쪽 문이 닫힌다. 시험 중에는 발전실 쪽으로 이동할 수 있다. 발전실 승인 뒤에만 고정 상태로 복도에 나갈 수 있다."),
                _ => L("east_interlock.note_power",
                    "시험은 설비실과 복도를 분리하고 부품실 쪽만 연다. 복귀 모드에서 부품실의 고정 신호를 받아야 그 길이 유지된다. 북쪽 승인 조건은 A5 우회, A6 접점 고정, A4 복귀 모드다.")
            };
            DocumentReaderUI.EnsureInstance()?.OpenTemporaryNote(new ClueDocumentData
            {
                DocumentId = "2F_East_Interlock_" + room,
                ClassificationStamp = room,
                Title = L("east_interlock.instructions_label", "정비 절차"),
                MetadataLine = room,
                BodyText = body,
                DiagramType = ClueDiagramType.None
            });
        }

        private void Refresh(bool immediate)
        {
            Routes previous = routes;
            routes = ComputeRoutes(workshopBypass, transfer, partsLatch, authorized);
            foreach (var control in controls) control.Refresh();
            for (int i = 0; i < shutters.Length; ++i)
            {
                Routes route = (Routes)(1 << i);
                bool open = (routes & route) != 0;
                var shutter = shutters[i];
                shutter.SetIndicator(open ? openMaterial : lockedMaterial);
                if (immediate) shutter.Move(open, 1f);
                else if (((previous ^ routes) & route) != 0)
                    ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.DoorSlide, shutter.Position, 0.62f, 16f);
            }

            if (!immediate && previous != routes && movingShutters == null)
                movingShutters = StartCoroutine(MoveShutters());
        }

        private IEnumerator MoveShutters()
        {
            // First yield keeps the coroutine handle valid even when a reset leaves every panel in place.
            yield return null;
            bool settled;
            do
            {
                settled = true;
                for (int i = 0; i < shutters.Length; ++i)
                    settled &= shutters[i].Move((routes & (Routes)(1 << i)) != 0, Time.deltaTime * 2.6f);
                if (!settled) yield return null;
            }
            while (!settled);
            movingShutters = null;
        }

        internal static string L(string key, string fallback) => ScotomaLocalization.Get(key, fallback);
    }
}
