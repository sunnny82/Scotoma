using System;
using Scotoma.Core;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    public static class Floor2PatternPassword
    {
        public const string Layout = "123456789*0#";
        public const string Seed = "5869";
        public const string Directions = "DLUURDLU";
        public static string ArrowSequence => string.Join("  ", System.Array.ConvertAll(
            Directions.ToCharArray(), move => move == 'U' ? "↑" : move == 'D' ? "↓" : move == 'L' ? "←" : "→"));

        public static string ExpectedCode
        {
            get
            {
                if (!TryTransform(Seed, Directions, out string answer))
                    throw new InvalidOperationException("Invalid research access puzzle.");
                return answer;
            }
        }

        // No wraparound. '*' and '#' are valid intermediate squares, but answers are numeric.
        public static bool TryTransform(string seed, string directions, out string result)
        {
            result = null;
            if (string.IsNullOrEmpty(seed) || seed.Length != 4 || string.IsNullOrEmpty(directions))
                return false;

            var output = new char[seed.Length];
            for (int i = 0; i < seed.Length; i++)
            {
                if (seed[i] < '0' || seed[i] > '9') return false;
                int index = Layout.IndexOf(seed[i]);
                int row = index / 3, col = index % 3;
                foreach (char move in directions)
                {
                    switch (move)
                    {
                        case 'U': row--; break;
                        case 'D': row++; break;
                        case 'L': col--; break;
                        case 'R': col++; break;
                        default: return false;
                    }

                    if (row < 0 || row >= 4 || col < 0 || col >= 3) return false;
                }

                char key = Layout[row * 3 + col];
                if (key < '0' || key > '9') return false;
                output[i] = key;
            }

            result = new string(output);
            return true;
        }
    }

    public sealed class Floor2PatternTerminal : MonoBehaviour, IInteractable
    {
        private const string DisplayResourcePath = "Materials/ResearchCrt/";
        private static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");

        [SerializeField] private Floor2ProgressionGate eastGate;

        private MeshRenderer displayRenderer;
        private MaterialPropertyBlock displayProperties;
        private FloorTransitionManager displayProgress;
        private int displayedFrame = -1;

        public float HoldDuration => 0f;

        private void OnEnable()
        {
            Transform crt = transform.Find("Research_Access_CRT");
            if (crt == null) return;

            displayRenderer = crt.GetComponentInChildren<MeshRenderer>(true);
            if (displayRenderer == null) return;
            var material = Resources.Load<Material>(DisplayResourcePath + "M_Research_Access_CRT");
            if (material == null) return;

            displayRenderer.sharedMaterial = material;
            displayProperties ??= new MaterialPropertyBlock();
            displayedFrame = -1;
            displayProgress = FloorTransitionManager.Instance;
            if (displayProgress != null) displayProgress.OnProgressChanged += RefreshDisplay;
            ScotomaLocalization.OnLanguageChanged += RefreshDisplayLanguage;
            RefreshDisplayLanguage(ScotomaLocalization.CurrentLanguage);
        }

        private void OnDisable()
        {
            if (displayProgress != null) displayProgress.OnProgressChanged -= RefreshDisplay;
            displayProgress = null;
            ScotomaLocalization.OnLanguageChanged -= RefreshDisplayLanguage;
        }

        private void RefreshDisplayLanguage(ScotomaLanguage _) =>
            RefreshDisplay(displayProgress != null ? displayProgress.Progress : default);

        private void RefreshDisplay(RunProgressState progress)
        {
            // Use the progress flags shared by the east gate, including saves restored beyond 2F.
            bool approved = progress.HasUnlockedFloor2EastUtilitiesGate || progress.HasFloor2To3FKeycard;
            ScotomaLanguage language = ScotomaLocalization.CurrentLanguage;
            int frame = (int)language * 2 + (approved ? 1 : 0);
            if (displayRenderer == null || frame == displayedFrame) return;

            string locale = language switch
            {
                ScotomaLanguage.English => "en",
                ScotomaLanguage.Japanese => "ja",
                ScotomaLanguage.SimplifiedChinese => "zh",
                _ => "ko"
            };
            string state = approved ? "_Approved" : "_Standby";
            var texture = Resources.Load<Texture2D>(DisplayResourcePath + locale + state);
            if (texture == null) return;

            displayRenderer.GetPropertyBlock(displayProperties);
            displayProperties.SetTexture(EmissionMap, texture);
            displayRenderer.SetPropertyBlock(displayProperties);
            displayedFrame = frame;
        }

        public bool CanInteract()
        {
            var progress = FloorTransitionManager.Instance;
            bool westOpen = progress != null &&
                (progress.Progress.HasUnlockedFloor2WestResearchGate || progress.Progress.HasFloor2To3FKeycard);
            return westOpen && eastGate != null && eastGate.IsLocked &&
                !PauseAndOptionsUI.IsOpen && !DocumentReaderUI.IsReading && !BreakerPuzzleUI.IsOpen && !InventoryUI.IsOpen;
        }

        public string GetInteractPrompt() => eastGate != null && !eastGate.IsLocked
            ? ScotomaLocalization.Get("research_pattern.unlocked", "설비실 접근 승인")
            : ScotomaLocalization.Get("research_pattern.prompt", "[E] 연구 단말 인증");

        public void OnInteractComplete()
        {
            if (!CanInteract()) return;
            BreakerPuzzleUI.EnsureInstance()?.OpenResearchPatternKeypad(transform.position, CompletePuzzle);
        }

        private void CompletePuzzle()
        {
            if (eastGate == null || !eastGate.IsLocked) return;
            FloorTransitionManager.Instance?.RecordFloor2EastUtilitiesGateUnlocked();
            eastGate.Unlock();
        }

        public void ResetInteractable() { }
    }
}
