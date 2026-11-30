using UnityEngine;
using Scotoma.Core;

namespace Scotoma.Interaction
{
    public enum Floor2ResearchWing
    {
        WestResearch,
        EastUtilities,
        NorthObservation
    }

    /// <summary>
    /// A physical, independently unlockable security gate. Puzzle logic will own calls to Unlock;
    /// the gate itself never grants access simply by using an interaction key.
    /// </summary>
    public sealed class Floor2ProgressionGate : MonoBehaviour
    {
        [SerializeField] private Floor2ResearchWing wing;
        [SerializeField] private GameObject closedPanels;
        [SerializeField] private BoxCollider blockingCollider;
        [SerializeField] private Renderer statusIndicator;
        [SerializeField] private Material lockedMaterial;
        [SerializeField] private Material unlockedMaterial;

        public Floor2ResearchWing Wing => wing;
        public bool IsLocked { get; private set; } = true;
        public BoxCollider BlockingCollider => blockingCollider;

        private void Awake()
        {
            ApplyLockedState(true);
        }

        private FloorTransitionManager progressManager;

        private void Start()
        {
            if (wing == Floor2ResearchWing.NorthObservation) return;
            progressManager = FloorTransitionManager.Instance;
            if (progressManager == null) return;
            progressManager.OnProgressChanged += ApplyResearchProgress;
            ApplyResearchProgress(progressManager.Progress);
        }

        private void OnDestroy()
        {
            if (progressManager != null) progressManager.OnProgressChanged -= ApplyResearchProgress;
        }

        private void ApplyResearchProgress(RunProgressState progress)
        {
            bool unlocked = wing == Floor2ResearchWing.WestResearch
                ? progress.HasUnlockedFloor2WestResearchGate
                : progress.HasUnlockedFloor2EastUtilitiesGate;
            ApplyLockedState(!unlocked && !progress.HasFloor2To3FKeycard);
        }

        public void Unlock()
        {
            if (!IsLocked) return;
            ApplyLockedState(false);
        }

        private void ApplyLockedState(bool locked)
        {
            IsLocked = locked;
            if (blockingCollider != null) blockingCollider.enabled = locked;
            if (closedPanels != null) closedPanels.SetActive(locked);
            if (statusIndicator != null)
            {
                Material material = locked ? lockedMaterial : unlockedMaterial;
                if (material != null) statusIndicator.sharedMaterial = material;
            }
        }

#if UNITY_EDITOR
        // Preview access while puzzle progression is being authored. Not a player interaction.
        [ContextMenu("Preview/Unlock Gate In Play Mode")]
        private void PreviewUnlock()
        {
            if (Application.isPlaying) Unlock();
        }
#endif
    }
}
