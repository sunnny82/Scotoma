using System.Collections;
using System.Linq;
using NUnit.Framework;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Player;
using Scotoma.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Scotoma.Tests.PlayMode
{
    public sealed class Floor2PatternPuzzlePlayModeTests
    {
        [UnityTest]
        public IEnumerator Floor2PatternPuzzle_ReusesKeypad_UnlocksEastOnlyAndPersists()
        {
            Assert.AreEqual("1425", Floor2PatternPassword.ExpectedCode);
            Assert.IsFalse(Floor2PatternPassword.TryTransform("1234", "U", out _));
            Assert.IsFalse(Floor2PatternPassword.TryTransform("5789", "D", out _));
            string save = System.IO.Path.Combine(Application.temporaryCachePath,
                "PatternPuzzleTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(save);
            try
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                yield return SceneManager.LoadSceneAsync("Floor2_ResearchLab", LoadSceneMode.Single);
                for (int i = 0; i < 5; i++) yield return null;
                var terminal = Object.FindAnyObjectByType<Floor2PatternTerminal>();
                Assert.IsNotNull(terminal);
                Assert.IsFalse(terminal.CanInteract(), "The staff memo puzzle must be completed first");
                FloorTransitionManager.Instance.RecordFloor2WestResearchGateUnlocked();

                var gates = Object.FindObjectsByType<Floor2ProgressionGate>();
                var west = gates.Single(g => g.Wing == Floor2ResearchWing.WestResearch);
                var east = gates.Single(g => g.Wing == Floor2ResearchWing.EastUtilities);
                var observationGate = Object.FindAnyObjectByType<Floor2ObservationGate>();
                Assert.IsNotNull(observationGate);
                Assert.IsFalse(west.IsLocked);
                Assert.IsTrue(east.IsLocked);
                Assert.IsFalse(observationGate.CanInteract());
                Assert.IsTrue(terminal.CanInteract());

                terminal.OnInteractComplete();
                var puzzle = BreakerPuzzleUI.Instance;
                var player = Object.FindAnyObjectByType<PlayerController>();
                Assert.IsTrue(puzzle.IsResearchKeypadOpen);
                Assert.IsFalse(player.CanMove);
                Assert.AreEqual(Floor2PatternPassword.Seed, GameObject.Find("PatternSeed").GetComponent<TMP_Text>().text);
                var arrows = GameObject.Find("PatternArrows").GetComponent<TMP_Text>();
                Assert.AreEqual(Floor2PatternPassword.ArrowSequence, arrows.text);
                arrows.ForceMeshUpdate();
                Assert.AreEqual(arrows.text.Length, arrows.textInfo.characterCount);
                for (int i = 0; i < arrows.textInfo.characterCount; i++)
                    Assert.AreEqual(arrows.text[i], arrows.textInfo.characterInfo[i].character, "The hint must render every arrow.");
                Assert.IsNotNull(GameObject.Find("PatternHint_Enclosure"));
                Assert.IsTrue(GameObject.Find("KeypadClear").GetComponentInChildren<TMP_Text>(true).text.Contains("*"));
                Assert.IsTrue(GameObject.Find("KeypadBack").GetComponentInChildren<TMP_Text>(true).text.Contains("#"));

                foreach (char digit in Floor2PatternPassword.Seed) Click("KeypadDigit_" + digit);
                Click("KeypadSubmit");
                Assert.IsTrue(east.IsLocked);
                Assert.IsTrue(puzzle.IsResearchKeypadOpen);
                foreach (char digit in Floor2PatternPassword.ExpectedCode) Click("KeypadDigit_" + digit);
                Click("KeypadSubmit");
                Assert.IsFalse(puzzle.IsResearchKeypadOpen);
                Assert.IsFalse(east.IsLocked);
                Assert.IsFalse(observationGate.CanInteract());
                Assert.IsFalse(west.IsLocked);
                Assert.IsTrue(player.CanMove);
                Assert.IsTrue(FloorTransitionManager.Instance.Progress.HasUnlockedFloor2EastUtilitiesGate);
                Assert.IsTrue(ScotomaSaveSystem.TryLoadCheckpoint(out CheckpointSaveData saved));
                Assert.IsTrue(saved.Progress.HasUnlockedFloor2EastUtilitiesGate);

                // The first, ordinary four-digit keypad must not inherit a pattern hint or offset.
                puzzle.OpenResearchKeypad("7391", Vector3.zero, null);
                Assert.IsTrue(puzzle.IsResearchKeypadOpen);
                Assert.IsNull(GameObject.Find("PatternHint_Enclosure"));
                Assert.AreEqual(Vector2.zero, GameObject.Find("ResearchKeypad_Enclosure")
                    .GetComponent<RectTransform>().anchoredPosition);
                Click("KeypadClose");

                yield return SceneManager.LoadSceneAsync("Floor2_ResearchLab", LoadSceneMode.Single);
                for (int i = 0; i < 5; i++) yield return null;
                east = Object.FindObjectsByType<Floor2ProgressionGate>()
                    .Single(g => g.Wing == Floor2ResearchWing.EastUtilities);
                Assert.IsFalse(east.IsLocked);
            }
            finally
            {
                BreakerPuzzleUI.Instance?.ForceCloseImmediate(true);
                PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
                Time.timeScale = 1f;
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }

        private static void Click(string name)
        {
            var button = GameObject.Find(name)?.GetComponent<Button>();
            Assert.IsNotNull(button, name);
            button.onClick.Invoke();
        }
    }
}
