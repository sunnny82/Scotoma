using System.Collections;
using System.Linq;
using NUnit.Framework;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Player;
using Scotoma.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Scotoma.Tests.PlayMode
{
    public sealed class Floor2PasswordPuzzlePlayModeTests
    {
        [UnityTest]
        public IEnumerator Floor2PasswordPuzzle_MemoWrongCodeCorrectCodeAndSavedGateState()
        {
            string saves = System.IO.Path.Combine(Application.temporaryCachePath,
                "Floor2PasswordTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(saves);
            try
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                yield return SceneManager.LoadSceneAsync("Floor2_ResearchLab", LoadSceneMode.Single);
                for (int i = 0; i < 5; i++) yield return null;

                Floor2PasswordNote note = Object.FindAnyObjectByType<Floor2PasswordNote>();
                Floor2PasswordKeypad keypad = Object.FindAnyObjectByType<Floor2PasswordKeypad>();
                Floor2ProgressionGate west = Object.FindObjectsByType<Floor2ProgressionGate>()
                    .Single(g => g.Wing == Floor2ResearchWing.WestResearch);
                PlayerController player = Object.FindAnyObjectByType<PlayerController>();
                Assert.IsNotNull(note);
                Assert.IsNotNull(keypad);
                Assert.IsNotNull(player);
                Assert.IsTrue(west.IsLocked);
                Assert.IsTrue(note.CanInteract());

                var reader = DocumentReaderUI.EnsureInstance();
                int previouslyRead = reader.ReadDocumentCount;
                note.OnInteractComplete();
                Assert.IsTrue(DocumentReaderUI.IsReading);
                Assert.IsTrue(reader.GetComponentsInChildren<Text>(true)
                    .Any(t => t.text.Contains(Floor2ResearchPassword.Code)), "Memo must show the keypad code");
                Assert.AreEqual(previouslyRead, reader.ReadDocumentCount, "Memo is not a story clue");
                reader.CloseDocument();
                yield return null;
                Assert.IsFalse(DocumentReaderUI.IsReading);

                keypad.OnInteractComplete();
                var puzzle = BreakerPuzzleUI.Instance;
                Assert.IsTrue(puzzle.IsResearchKeypadOpen);
                Assert.IsFalse(player.CanMove);
                for (int i = 0; i < 4; i++) Click("KeypadDigit_0");
                Click("KeypadSubmit");
                Assert.IsTrue(west.IsLocked, "Wrong code must never open the gate");
                Assert.IsTrue(puzzle.IsResearchKeypadOpen, "Wrong code must allow retry");
                foreach (char digit in Floor2ResearchPassword.Code) Click("KeypadDigit_" + digit);
                Click("KeypadSubmit");
                Assert.IsFalse(puzzle.IsResearchKeypadOpen);
                Assert.IsFalse(west.IsLocked);
                Assert.IsFalse(west.BlockingCollider.enabled);
                Assert.IsTrue(player.CanMove);
                Assert.IsFalse(keypad.CanInteract(), "Already solved");
                Assert.IsTrue(FloorTransitionManager.Instance.Progress.HasUnlockedFloor2WestResearchGate);
                Assert.IsTrue(ScotomaSaveSystem.TryLoadCheckpoint(out CheckpointSaveData saved));
                Assert.IsTrue(saved.Progress.HasUnlockedFloor2WestResearchGate);
                Assert.IsTrue(Object.FindObjectsByType<Floor2ProgressionGate>()
                    .Where(g => g.Wing != Floor2ResearchWing.WestResearch).All(g => g.IsLocked));

                yield return SceneManager.LoadSceneAsync("Floor2_ResearchLab", LoadSceneMode.Single);
                for (int i = 0; i < 5; i++) yield return null;
                west = Object.FindObjectsByType<Floor2ProgressionGate>()
                    .Single(g => g.Wing == Floor2ResearchWing.WestResearch);
                Assert.IsFalse(west.IsLocked, "Completed gate stays unlocked on return to Floor 2");
            }
            finally
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                BreakerPuzzleUI.Instance?.ForceCloseImmediate(true);
                DocumentReaderUI.Instance?.ForceCloseImmediate();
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
