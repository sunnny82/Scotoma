using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Scotoma.Tests.EditMode
{
    public sealed class IntermittentMusicAssetTests
    {
        [TestCase("01")]
        [TestCase("02")]
        [TestCase("03")]
        public void IntermittentMusic_ClipIsStereoStreamingAndThirtySeconds(string number)
        {
            string path = "Assets/_Project/Resources/Audio/BGM/BGM_Take_" + number + ".wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.IsNotNull(clip);
            Assert.AreEqual(2, clip.channels);
            Assert.AreEqual(44100, clip.frequency);
            Assert.AreEqual(30f, clip.length, 0.1f);
            Assert.AreEqual(AudioClipLoadType.Streaming, clip.loadType);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.IsFalse(importer.forceToMono);
            Assert.IsFalse(importer.defaultSampleSettings.preloadAudioData);
        }
    }
}
