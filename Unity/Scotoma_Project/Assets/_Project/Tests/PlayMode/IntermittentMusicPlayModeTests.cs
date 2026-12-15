using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Scotoma.Tests.PlayMode
{
    public sealed class IntermittentMusicPlayModeTests
    {
        [UnityTest]
        public IEnumerator IntermittentMusic_LobbyCueFadesAndWaitsWithoutRepeatsOrDangerPlayback()
        {
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "IntermittentMusicTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            AudioSource source = null;
            ScotomaIntermittentMusic music = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("Entrance_Lobby", LoadSceneMode.Single);
                for (int i = 0; i < 5; i++) yield return null;
                var manager = ScotomaAudioManager.Instance;
                Assert.IsNotNull(manager);
                source = manager.transform.Find("Audio_BGM_Intermittent").GetComponent<AudioSource>();
                Assert.IsNotNull(source);
                Assert.AreEqual(manager.AmbienceMixerGroup, source.outputAudioMixerGroup);
                Assert.AreEqual(0f, source.spatialBlend);
                Assert.IsFalse(source.loop);
                Assert.IsFalse(source.ignoreListenerPause);
                music = (ScotomaIntermittentMusic) typeof(ScotomaAudioManager)
                    .GetField("intermittentMusic", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(manager);
                Assert.IsNotNull(music);
                // Test the real imported clip even if editor window focus pauses world audio.
                source.ignoreListenerPause = true;
                music.SetScene("Entrance_Lobby");
                Assert.That(music.SilenceRemaining, Is.InRange(12f, 20f));
                float firstWait = music.SilenceRemaining;
                music.Tick(120f, false, true, false, 1f);
                Assert.AreEqual(firstWait, music.SilenceRemaining);
                music.Tick(120f, false, false, true, 1f);
                Assert.AreEqual(firstWait, music.SilenceRemaining);
                Assert.IsNull(source.clip);

                music.Tick(120f, false, false, false, 1f);
                Assert.AreEqual("BGM_Take_01", source.clip.name);
                Assert.AreEqual(0f, source.volume);
                for (int i = 0; i < 3; i++) yield return null;
                Assert.IsTrue(source.isPlaying, "Imported clip should play");
                music.Tick(3f, false, false, false, 1f);
                Assert.Greater(source.volume, 0.95f);
                music.Tick(1.1f, false, false, true, 1f);
                Assert.Less(source.volume, 0.25f);
                music.Tick(1.1f, false, false, false, 1f);
                Assert.Greater(source.volume, 0.9f);
                // 단서 열람 중에는 이미 재생 중인 BGM이 끊기지 않고 유지된다.
                music.Tick(1.0f, false, true, false, 1f, documentReading: true);
                Assert.IsNotNull(source.clip, "Playing BGM must stay active while reading a clue document");
                Assert.Greater(source.volume, 0.9f);
                music.Tick(0.5f, false, true, false, 1f);
                Assert.IsNull(source.clip);
                Assert.That(music.SilenceRemaining, Is.InRange(60f, 120f));
                // 무음 구간에서 단서를 열람해도 새 BGM이 시작되지 않아야 한다.
                float waitBeforeDoc = music.SilenceRemaining;
                music.Tick(120f, false, false, false, 1f, documentReading: true);
                Assert.AreEqual(waitBeforeDoc, music.SilenceRemaining);
                Assert.IsNull(source.clip, "Reading a clue document during silence must not start a new BGM cue");

                music.Tick(120f, false, false, false, 1f);
                Assert.AreEqual("BGM_Take_02", source.clip.name, "Never play the same take twice in a row");
                for (int i = 0; i < 3; i++) yield return null;
                music.Tick(27.5f, false, false, false, 1f);
                Assert.That(source.volume, Is.InRange(0.35f, 0.55f), "Five-second end fade");
                music.Tick(3f, false, false, false, 1f);
                Assert.IsNull(source.clip);
                Assert.That(music.SilenceRemaining, Is.InRange(60f, 120f));
                music.SetScene("Main");
                music.Tick(120f, false, false, false, 1f);
                Assert.IsNull(source.clip);
            }
            finally
            {
                music?.SetScene("Main");
                if (source != null) source.ignoreListenerPause = false;
                PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
                Time.timeScale = 1f;
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }
    }
}
