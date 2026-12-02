using System;
using UnityEngine;
using Scotoma.Audio;
using Scotoma.Core;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 3층 약물 준비실(또는 4층 비상 백업 위치)에서 회수하는 '변이 세포 괴사 약물 주사기' 상호작용 컴포넌트.
    /// 회수 시 4층 클라이맥스에서 괴물의 정면 사각지대(±20°) 기습 처치가 활성화됩니다.
    /// </summary>
    public class NecrosisSyringePickup : MonoBehaviour, IInteractable
    {
        [Header("Syringe Settings")]
        [SerializeField] private float holdDuration = 0.0f;
        [SerializeField] private bool isCollected = false;
        [SerializeField] private bool isLockedInColdStorage = false;

        private const string PromptText = "[E] 변이 세포 괴사 약물 주사기 회수";
        private const string LockedPromptText = "[잠김] 저온 보관함 — 3층 관찰·통제실 단말 해제 필요";
        private Light indicatorLight;

        public event Action<NecrosisSyringePickup> OnSyringeCollected;

        public float HoldDuration => holdDuration;
        public bool IsCollected => isCollected;
        public bool IsLockedInColdStorage => isLockedInColdStorage;

        public void Configure(Light optionalGlowLight, float duration = 0.0f)
        {
            indicatorLight = optionalGlowLight;
            holdDuration = duration;
            RefreshIndicatorVisual();
        }

        public void SetColdStorageLocked(bool locked)
        {
            isLockedInColdStorage = locked;
            RefreshIndicatorVisual();
        }

        private void RefreshIndicatorVisual()
        {
            if (indicatorLight == null) return;
            indicatorLight.enabled = !isCollected;
            indicatorLight.color = isLockedInColdStorage
                ? new Color(0.88f, 0.36f, 0.16f)
                : new Color(0.22f, 0.92f, 0.56f);
        }

        public bool CanInteract()
        {
            return !isCollected && !isLockedInColdStorage;
        }

        public string GetInteractPrompt()
        {
            if (isCollected) return string.Empty;
            return isLockedInColdStorage ? LockedPromptText : PromptText;
        }

        public void OnInteractComplete()
        {
            if (isCollected || isLockedInColdStorage) return;

            isCollected = true;
            if (indicatorLight != null)
            {
                indicatorLight.enabled = false;
            }
            gameObject.SetActive(false);

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.KeycardPickup, 0.85f, 0.84f, 0.92f);
            FloorTransitionManager.Instance?.RecordNecrosisSyringeCollected();
            OnSyringeCollected?.Invoke(this);
        }

        public void ResetInteractable()
        {
            isCollected = false;
            gameObject.SetActive(true);
            if (indicatorLight != null)
            {
                indicatorLight.enabled = true;
            }
        }
    }
}
