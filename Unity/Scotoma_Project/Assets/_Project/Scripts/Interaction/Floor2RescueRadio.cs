using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    internal sealed class Floor2RescueRadio : MonoBehaviour, IInteractable, ILockedInteractableFeedback
    {
        public float HoldDuration => 0f;

        internal static void Bind(Transform station)
        {
            if (station == null || station.TryGetComponent<Floor2RescueRadio>(out _)) return;

            var renderers = station.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return;

            Bounds hitBounds = new Bounds(station.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            foreach (MeshRenderer renderer in renderers)
            {
                Bounds bounds = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    hitBounds.Encapsulate(station.InverseTransformPoint(point));
                }
            }

            station.gameObject.AddComponent<Floor2RescueRadio>();
            var interactionVolume = station.gameObject.AddComponent<BoxCollider>();
            interactionVolume.center = hitBounds.center;
            interactionVolume.size = hitBounds.size + Vector3.one * 0.025f;
            interactionVolume.isTrigger = true;
        }

        public bool CanInteract()
        {
            var manager = FloorTransitionManager.Instance;
            return manager != null && !manager.IsTransitioning &&
                manager.Progress.CurrentFloor == FacilityFloor.ResearchLab2F &&
                manager.Progress.PowerState == FacilityPowerState.SecondBlackout_Emergency &&
                !manager.Progress.HasHelicopterRescueRequest;
        }

        public string GetInteractPrompt()
        {
            if (CanInteract())
            {
                return "[E] " + ScotomaLocalization.Get("rescue.radio_prompt", "비상 무전기");
            }
            return ScotomaLocalization.Get("rescue.radio_prompt", "비상 무전기");
        }

        public void OnInteractComplete()
        {
            if (CanInteract()) BreakerPuzzleUI.EnsureInstance().OpenRescueMorse();
        }

        public void OnLockedInteractAttempt()
        {
            if (FloorTransitionManager.Instance?.Progress.HasHelicopterRescueRequest == true)
            {
                HUDController.Instance?.ShowMonologue(ScotomaLocalization.Get("rescue.already_sent",
                    "구조 요청은 보냈어."), 2.5f);
                return;
            }

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, transform.position, 0.45f, 8f);
            HUDController.Instance?.ShowMonologue(ScotomaLocalization.Get("rescue.radio_unavailable",
                "비상 호출 채널이 잠겨 있어."), 2.5f);
        }

        public void ResetInteractable() { }
    }
}
