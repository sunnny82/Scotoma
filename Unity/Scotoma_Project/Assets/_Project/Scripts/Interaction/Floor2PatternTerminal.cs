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
        [SerializeField] private Floor2ProgressionGate eastGate;

        public float HoldDuration => 0f;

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
