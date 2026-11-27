using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.Tests.PlayMode
{
    // Unity Test Framework starts an empty temporary scene before loading the real test scene.
    // Give only that temporary scene a listener, never a story scene or persistent object.
    internal static class TestBootstrapAudioListener
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureTemporarySceneListener()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.path.StartsWith("Assets/InitTestScene", StringComparison.Ordinal) ||
                !scene.path.EndsWith(".unity", StringComparison.Ordinal)) return;
            foreach (AudioListener listener in UnityEngine.Object.FindObjectsByType<AudioListener>())
                if (listener.isActiveAndEnabled) return;

            var host = new GameObject("TestBootstrap_AudioListener");
            SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<AudioListener>();
        }
    }
}
