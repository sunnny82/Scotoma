using System.Collections;
using NUnit.Framework;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Scotoma.Tests.PlayMode
{
    public sealed class Floor2ProgressionGatePlayModeTests
    {
        [UnityTest]
        public IEnumerator Floor2ProgressionGates_AllLockedOnArrival_UnlockOnlySelectedWing()
        {
            string saves = System.IO.Path.Combine(Application.temporaryCachePath,
                "Floor2GateTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(saves);
            try
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                yield return SceneManager.LoadSceneAsync("Floor2_ResearchLab", LoadSceneMode.Single);
                for (int i = 0; i < 5; i++) yield return null;
                Assert.IsNotNull(Object.FindAnyObjectByType<PlayerController>());
                var gates = Object.FindObjectsByType<Floor2ProgressionGate>();
                Assert.AreEqual(2, gates.Length, "Floor 2 has West & East progression gates (North uses Floor2ObservationGate)");
                Assert.IsNotNull(Object.FindAnyObjectByType<Floor2ObservationGate>());
                var wings = new System.Collections.Generic.HashSet<Floor2ResearchWing>();
                foreach (var gate in gates)
                {
                    Assert.IsTrue(wings.Add(gate.Wing), "Gate wings must be distinct");
                    Assert.IsTrue(gate.IsLocked, gate.name);
                    Assert.IsTrue(gate.BlockingCollider.enabled, gate.name);
                    Assert.IsTrue(gate.transform.Find("Closed_Panels").gameObject.activeSelf, gate.name);
                    Vector3 origin = gate.transform.position + Vector3.up * 1.2f + gate.transform.forward * 1f;
                    Ray ray = new Ray(origin, -gate.transform.forward);
                    Assert.IsTrue(gate.BlockingCollider.Raycast(ray, out _, 2f), gate.name + " blocks the hallway");
                }

                Floor2ProgressionGate west = System.Array.Find(gates, g => g.Wing == Floor2ResearchWing.WestResearch);
                Assert.IsNotNull(west);
                west.Unlock();
                Assert.IsFalse(west.IsLocked);
                Assert.IsFalse(west.BlockingCollider.enabled);
                Assert.IsFalse(west.transform.Find("Closed_Panels").gameObject.activeSelf);
                foreach (var gate in gates)
                    if (gate != west) Assert.IsTrue(gate.IsLocked && gate.BlockingCollider.enabled, gate.name);
            }
            finally
            {
                FloorTransitionManager.Instance?.ResetFullRun();
                Scotoma.UI.PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
                Time.timeScale = 1f;
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }
    }
}
