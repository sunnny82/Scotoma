using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Scotoma.Tests.EditMode
{
    public sealed class FacilityConsoleRegressionTests
    {
        [TestCase("Main")]
        [TestCase("Entrance_Lobby")]
        [TestCase("Floor2_ResearchLab")]
        [TestCase("Floor3_ExperimentLab")]
        [TestCase("Floor4_PatientWard")]
        [TestCase("Rooftop_Helipad")]
        public void FacilityConsole_StorySceneHasExactlyOneListenerAndFitsShadowAtlas(string sceneName)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/" + sceneName + ".unity");
            try
            {
                int listeners = 0;
                // Reserve four tiles for the runtime player's high-tier flashlight.
                // At each shadow-enabled quality tier, a medium tile is one quarter of a high tile.
                int shadowTiles = 4;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var listener in root.GetComponentsInChildren<AudioListener>(true))
                        if (listener.isActiveAndEnabled) listeners++;
                    foreach (var light in root.GetComponentsInChildren<Light>(true))
                    {
                        if (!light.isActiveAndEnabled || light.type == LightType.Directional || light.shadows == LightShadows.None) continue;
                        var data = light.GetComponent<UniversalAdditionalLightData>();
                        int tier = data != null ? data.additionalLightsShadowResolutionTier : 2;
                        int faces = light.type == LightType.Point ? 6 : 1;
                        shadowTiles += faces * (tier >= 2 ? 4 : 1);
                    }
                }
                Assert.AreEqual(1, listeners, sceneName);
                Assert.LessOrEqual(shadowTiles, 16, sceneName + " must leave room for the flashlight");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase("Assets/_Project/Settings/Quality/URP_3_High.asset")]
        [TestCase("Assets/_Project/Settings/Quality/URP_4_VeryHigh.asset")]
        [TestCase("Assets/_Project/Settings/UniversalRenderPipelineAsset.asset")]
        public void FacilityConsole_QualityShadowTiersFitAtlas(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            Assert.IsNotNull(asset);
            var config = new SerializedObject(asset);
            int atlas = config.FindProperty("m_AdditionalLightsShadowmapResolution").intValue;
            Assert.LessOrEqual(config.FindProperty("m_AdditionalLightsShadowResolutionTierMedium").intValue, atlas / 4);
            Assert.LessOrEqual(config.FindProperty("m_AdditionalLightsShadowResolutionTierHigh").intValue, atlas / 2);
        }
    }
}
