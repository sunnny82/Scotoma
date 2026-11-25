using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Monster;
using Scotoma.UI;

namespace Scotoma.Tests.PlayMode
{
    public sealed class ScotomaPlayModeSmokeTests
    {
        private static readonly string[] ExpectedMixerParams = { "MasterVol", "AmbienceVol", "SfxVol", "UiVol", "BioVol" };

        private static IEnumerator LoadSceneAndWaitFrames(string sceneName, int frames = 3)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.IsNotNull(op, $"Failed to start loading scene: {sceneName}");
            while (!op.isDone)
            {
                yield return null;
            }
            for (int i = 0; i < frames; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator MainTitleScene_BootsCleanly_ZeroButtonOverlap_InputSystemUI_AndPlayModeMixer()
        {
            yield return LoadSceneAndWaitFrames("Main", 4);

            // 1. EventSystem uses InputSystemUIInputModule (no legacy StandaloneInputModule)
            EventSystem es = Object.FindAnyObjectByType<EventSystem>();
            Assert.IsNotNull(es, "Main scene must have an EventSystem");
            Assert.IsNull(es.GetComponent<StandaloneInputModule>(), "StandaloneInputModule must not exist");
            Assert.IsNotNull(es.GetComponent<InputSystemUIInputModule>(), "InputSystemUIInputModule must be active");

            // 2. ScotomaInput initialized
            ScotomaInput.EnsureInitialized();
            Assert.IsTrue(ScotomaInput.IsInitialized);
            Assert.IsNotNull(ScotomaInput.ActionAsset);

            // 3. MainNavigation active buttons have zero vertical overlap
            TitleMenuController title = Object.FindAnyObjectByType<TitleMenuController>();
            Assert.IsNotNull(title, "TitleMenuController must exist in Main scene");
            GameObject navObj = GameObject.Find("MainNavigation");
            Assert.IsNotNull(navObj, "MainNavigation must exist in Main scene");

            Button[] buttons = navObj.GetComponentsInChildren<Button>(false);
            List<Rect> screenRects = new List<Rect>();
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < buttons.Length; i++)
            {
                RectTransform rt = buttons[i].GetComponent<RectTransform>();
                if (rt == null || !buttons[i].gameObject.activeInHierarchy) continue;
                rt.GetWorldCorners(corners);
                float minX = corners[0].x;
                float minY = corners[0].y;
                float width = corners[2].x - corners[0].x;
                float height = corners[2].y - corners[0].y;
                if (width > 1.0f && height > 1.0f)
                {
                    screenRects.Add(new Rect(minX, minY, width, height));
                }
            }
            Assert.GreaterOrEqual(screenRects.Count, 3, "MainNavigation must display at least 3 active buttons");
            for (int i = 0; i < screenRects.Count; i++)
            {
                for (int j = i + 1; j < screenRects.Count; j++)
                {
                    // Shrink by 1px tolerance so flush borders don't false-positive
                    Rect a = new Rect(screenRects[i].x + 1f, screenRects[i].y + 1f, screenRects[i].width - 2f, screenRects[i].height - 2f);
                    Rect b = new Rect(screenRects[j].x + 1f, screenRects[j].y + 1f, screenRects[j].width - 2f, screenRects[j].height - 2f);
                    Assert.IsFalse(a.Overlaps(b), $"MainNavigation buttons {i} and {j} overlap: {screenRects[i]} vs {screenRects[j]}");
                }
            }

            // 4. AudioMixer PlayMode GetFloat & SetFloat work on all 5 parameters
            ScotomaAudioManager audio = ScotomaAudioManager.Instance ?? Object.FindAnyObjectByType<ScotomaAudioManager>();
            Assert.IsNotNull(audio, "ScotomaAudioManager must bootstrap");
            Assert.IsNotNull(audio.ActiveAudioMixer, "ActiveAudioMixer must be loaded");
            Assert.IsTrue(audio.IsMixerParametersBound, "AudioMixer parameters must be bound");
            foreach (string param in ExpectedMixerParams)
            {
                Assert.IsTrue(audio.ActiveAudioMixer.GetFloat(param, out float val), $"GetFloat failed for {param}");
                Assert.IsTrue(audio.ActiveAudioMixer.SetFloat(param, val), $"SetFloat failed for {param}");
            }
        }

        [UnityTest]
        public IEnumerator EntranceLobby_And_Floor2_BootCleanly()
        {
            yield return LoadSceneAndWaitFrames("Entrance_Lobby", 4);
            Assert.IsNotNull(Object.FindAnyObjectByType<LobbyPowerAndPuzzleController>(), "LobbyPowerAndPuzzleController required on 1F");
            Assert.IsNotNull(Object.FindAnyObjectByType<Scotoma.Player.PlayerController>(), "PlayerController required on 1F");

            yield return LoadSceneAndWaitFrames("Floor2_ResearchLab", 4);
            Assert.IsNotNull(Object.FindAnyObjectByType<Scotoma.Player.PlayerController>(), "PlayerController required on 2F");
            Assert.IsNotNull(Object.FindAnyObjectByType<FloorScenarioController>(), "FloorScenarioController required on 2F");
        }

        [UnityTest]
        public IEnumerator Floor3_ExperimentLab_HasIntactTrolleys_AndSkinnedMonsterRig()
        {
            yield return LoadSceneAndWaitFrames("Floor3_ExperimentLab", 4);

            int trolleyCount = 0;
            int brokenMeshes = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (!t.name.Contains("MedicalTrolley")) continue;
                trolleyCount++;
                foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) brokenMeshes++;
                }
            }
            Assert.GreaterOrEqual(trolleyCount, 3, "Floor3 must contain at least 3 MedicalTrolley instances");
            Assert.AreEqual(0, brokenMeshes, "MedicalTrolley must have zero null meshes");

            MonsterAI monster = Object.FindAnyObjectByType<MonsterAI>(FindObjectsInactive.Include);
            Assert.IsNotNull(monster, "MonsterAI must exist on Floor3");
            SkinnedMeshRenderer smr = monster.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Animator anim = monster.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(smr, "Monster must use SkinnedMeshRenderer");
            Assert.AreEqual(17, smr.bones.Length);
            Assert.IsNotNull(anim);
            Assert.AreEqual("ScotomaMonster", anim.runtimeAnimatorController.name);
        }

        [UnityTest]
        public IEnumerator Floor4_GameOverRespawn_And_RooftopHelipad_EscapeSequence()
        {
            yield return LoadSceneAndWaitFrames("Floor4_PatientWard", 4);

            // Verify GameOver overlay & retry lifecycle
            PauseAndOptionsUI pauseUi = PauseAndOptionsUI.EnsureInstance();
            Assert.IsNotNull(pauseUi);
            bool retryInvoked = false;
            pauseUi.ShowGameOver("자동화 테스트 사망 검증", () => retryInvoked = true);
            yield return null;
            Assert.IsTrue(pauseUi.IsGameOver);
            pauseUi.TriggerGameOverRetry();
            yield return null;
            Assert.IsTrue(retryInvoked, "GameOver retry callback must fire");
            Assert.IsFalse(pauseUi.IsGameOver);

            // Load Rooftop_Helipad & verify escape setup
            yield return LoadSceneAndWaitFrames("Rooftop_Helipad", 4);
            RooftopEscapeController escapeCtrl = RooftopEscapeController.Instance ?? Object.FindAnyObjectByType<RooftopEscapeController>();
            Assert.IsNotNull(escapeCtrl, "RooftopEscapeController required on Rooftop_Helipad");

            GameObject ramp = GameObject.Find("Helipad_AccessRamp");
            Assert.IsNotNull(ramp, "Helipad_AccessRamp required");
            float southY = ramp.transform.TransformPoint(new Vector3(0.0f, 0.0f, -0.5f)).y;
            float northY = ramp.transform.TransformPoint(new Vector3(0.0f, 0.0f, 0.5f)).y;
            Assert.Greater(northY, southY, "Helipad_AccessRamp must slope upward from south to north");

            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.RooftopHelipad);
            }
            escapeCtrl.OnInteractComplete();
            yield return null;
            Assert.IsTrue(RooftopEscapeController.IsEscapeSequenceRunning, "Rooftop helicopter escape sequence must start");
            pauseUi.ForceCloseImmediate(false);
        }
    }
}
