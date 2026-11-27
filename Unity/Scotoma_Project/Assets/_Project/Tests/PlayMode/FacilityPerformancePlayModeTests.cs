using System.Collections;
using NUnit.Framework;
using Scotoma.Core;
using Scotoma.Player;
using Scotoma.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Scotoma.Tests.PlayMode
{
    public sealed class FacilityPerformancePlayModeTests
    {
        [UnityTest]
        public IEnumerator FacilityPerformance_AllStoryScenesLoadWithExpectedControllers()
        {
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "FacilityPerformanceTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            try
            {
                string[] scenes = { "Main", "Entrance_Lobby", "Floor2_ResearchLab",
                    "Floor3_ExperimentLab", "Floor4_PatientWard", "Rooftop_Helipad" };
                foreach (string name in scenes)
                {
                    PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
                    Time.timeScale = 1f;
                    var operation = SceneManager.LoadSceneAsync(name, LoadSceneMode.Single);
                    Assert.IsNotNull(operation, name);
                    yield return operation;
                    for (int i = 0; i < 6; i++) yield return null;
                    Assert.AreEqual(name, SceneManager.GetActiveScene().name);
                    if (name == "Main")
                        Assert.IsNotNull(Object.FindAnyObjectByType<TitleMenuController>());
                    else
                    {
                        Assert.IsNotNull(Object.FindAnyObjectByType<PlayerController>(), name);
                        if (name == "Entrance_Lobby")
                            Assert.IsNotNull(Object.FindAnyObjectByType<LobbyPowerAndPuzzleController>());
                        else if (name == "Rooftop_Helipad")
                            Assert.IsNotNull(Object.FindAnyObjectByType<RooftopEscapeController>());
                        else
                            Assert.IsNotNull(Object.FindAnyObjectByType<FloorScenarioController>(), name);
                    }
                }
            }
            finally
            {
                PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
                Time.timeScale = 1f;
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }
    }
}
