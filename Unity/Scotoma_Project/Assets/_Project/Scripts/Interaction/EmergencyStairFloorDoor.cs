using UnityEngine;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Player;
using Scotoma.UI;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 비상계단 각 층 참(1F · 2F · 3F · 4F · 옥상 RF)에 고정 배치되는 층 진입 방화문 컴포넌트.
    /// 2차 정전 이후 옥상(열쇠 필요)을 제외한 1F~4F 전 층을 자유롭게 오르내릴 수 있습니다.
    /// </summary>
    public sealed class EmergencyStairFloorDoor : MonoBehaviour, IInteractable, ILockedInteractableFeedback
    {
        [SerializeField] private FacilityFloor targetFloor = FacilityFloor.Lobby1F;
        [SerializeField] private bool requiresRooftopKey = false;
        [SerializeField] private Light statusLed;
        private bool subscribedToFlow = false;

        public FacilityFloor TargetFloor => targetFloor;
        public bool RequiresRooftopKey => requiresRooftopKey;
        public float HoldDuration => 0.0f;

        public void Configure(FacilityFloor floor, bool needsRooftopKey, Light led = null)
        {
            targetFloor = floor;
            requiresRooftopKey = needsRooftopKey;
            statusLed = led;
            RefreshLedVisual();
        }

        private void OnEnable()
        {
            TrySubscribeToFlow();
            RefreshLedVisual();
        }

        private void Start()
        {
            TrySubscribeToFlow();
            RefreshLedVisual();
        }

        private void OnDisable()
        {
            if (subscribedToFlow && FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.OnProgressChanged -= HandleProgressChanged;
            }
            subscribedToFlow = false;
        }

        private void TrySubscribeToFlow()
        {
            if (subscribedToFlow || FloorTransitionManager.Instance == null) return;
            FloorTransitionManager.Instance.OnProgressChanged += HandleProgressChanged;
            subscribedToFlow = true;
        }

        private void HandleProgressChanged(RunProgressState _)
        {
            RefreshLedVisual();
        }

        public void RefreshLedVisual()
        {
            if (statusLed == null) return;
            bool unlocked = CanInteract();
            statusLed.color = unlocked ? new Color(0.15f, 1.0f, 0.35f) : new Color(1.0f, 0.16f, 0.12f);
            statusLed.intensity = unlocked ? 1.35f : 0.85f;
        }

        public string GetInteractPrompt()
        {
            if (RooftopEscapeController.IsEscapeSequenceRunning)
            {
                return string.Empty;
            }

            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm != null && ftm.IsTransitioning)
            {
                return string.Empty;
            }

            if (ftm != null && !ftm.Progress.IsEmergencyStairwellUnlocked)
            {
                return "비상계단 방화문 (잠겨 있음)";
            }

            if (requiresRooftopKey)
            {
                bool hasKey = ftm != null && ftm.Progress.HasRooftopEscapeKey;
                return hasKey ? "[E] 옥상 헬기장으로 나가기" : "옥상 방화문 (잠겨 있음)";
            }

            switch (targetFloor)
            {
                case FacilityFloor.Lobby1F:
                    return "[E] 1층 로비로 진입";
                case FacilityFloor.ResearchLab2F:
                    return "[E] 2층 연구실로 진입";
                case FacilityFloor.ExperimentLab3F:
                    return "[E] 3층 실험실로 진입";
                case FacilityFloor.PatientWard4F:
                    return "[E] 4층 병동으로 진입";
                case FacilityFloor.RooftopHelipad:
                    return "[E] 옥상 헬기장으로 나가기";
                default:
                    return "[E] 방화문 열기";
            }
        }

        public bool CanInteract()
        {
            if (RooftopEscapeController.IsEscapeSequenceRunning) return false;
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null || ftm.IsTransitioning) return false;
            if (!ftm.Progress.IsEmergencyStairwellUnlocked) return false;
            if (requiresRooftopKey && !ftm.Progress.HasRooftopEscapeKey) return false;
            return ftm.CanTravelByEmergencyStairwell(targetFloor);
        }

        public void OnInteractComplete()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null || ftm.IsTransitioning) return;

            if (!CanInteract())
            {
                OnLockedInteractAttempt();
                return;
            }

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, transform.position, 0.85f, 16.0f, 0.98f, 1.02f);
            if (requiresRooftopKey)
            {
                PlayerViewmodelController.ActiveInstance?.PlayKeyUnlockAnimation(true);
            }
            ftm.TryTravelByEmergencyStairwell(targetFloor);
        }

        public void OnLockedInteractAttempt()
        {
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, transform.position, 0.85f, 16.0f, 0.96f, 1.02f);
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (requiresRooftopKey)
            {
                ftm?.RecordCheckedLockedRooftopDoor();
                HUDController.Instance?.ShowMonologue("두꺼운 자물쇠가 걸려 있어... 바깥 바람 소리만 새어 들어와.", 3.8f);
            }
            else
            {
                HUDController.Instance?.ShowMonologue("방화문이 꿈쩍도 안 해.", 3.2f);
            }
        }

        public void ResetInteractable()
        {
            RefreshLedVisual();
        }
    }
}
