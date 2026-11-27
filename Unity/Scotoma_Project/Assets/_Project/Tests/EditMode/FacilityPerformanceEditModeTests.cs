using System.Reflection;
using NUnit.Framework;
using Scotoma.EditorScripts;
using Scotoma.Monster;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.Tests.EditMode
{
    public sealed class FacilityPerformanceEditModeTests
    {
        [TestCase("Entrance_Lobby")]
        [TestCase("Floor2_ResearchLab")]
        [TestCase("Floor3_ExperimentLab")]
        [TestCase("Floor4_PatientWard")]
        public void FacilityPerformance_FixedDetailOptimizationIsIdempotent(string name)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/" + name + ".unity");
            try
            {
                Assert.IsTrue(scene.IsValid());
                var result = FacilityRenderOptimizationTools.OptimizeScene(scene);
                Assert.Zero(result.ShadowsDisabled);
                Assert.Zero(result.BatchingEnabled);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void FacilityPerformance_NavigationRetryHonorsCooldownAndRespondsToGoalAndState()
        {
            MethodInfo method = typeof(MonsterAI).GetMethod("ShouldRecalculateNavigation",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method);
            bool ShouldReplan(float cooldown, float goalShift, MonsterState state) =>
                (bool)method.Invoke(null, new object[] { cooldown, goalShift, MonsterState.Patrolling, state });

            Assert.IsFalse(ShouldReplan(0.35f, 0f, MonsterState.Patrolling));
            Assert.IsFalse(ShouldReplan(0.1f, 0.36f, MonsterState.Patrolling));
            Assert.IsTrue(ShouldReplan(0f, 0f, MonsterState.Patrolling));
            Assert.IsTrue(ShouldReplan(0.2f, 0.361f, MonsterState.Patrolling));
            Assert.IsTrue(ShouldReplan(0.2f, 0f, MonsterState.Chasing));
        }

        [Test]
        public void FacilityPerformance_MonsterTexturesUseStreamingMipmaps()
        {
            var prefab = Resources.Load<GameObject>("Prefabs/ScotomaMonster");
            Assert.IsNotNull(prefab);
            var paths = new System.Collections.Generic.HashSet<string>();
            foreach (var renderer in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null) continue;
                foreach (string property in material.GetTexturePropertyNames())
                {
                    string path = AssetDatabase.GetAssetPath(material.GetTexture(property));
                    if (!path.StartsWith("Assets/_Project/Models/Patient207/") || !paths.Add(path)) continue;
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    Assert.IsNotNull(importer, path);
                    Assert.IsTrue(importer.mipmapEnabled && importer.streamingMipmaps, path);
                    Assert.IsFalse(importer.isReadable, path);
                }
            }
            Assert.GreaterOrEqual(paths.Count, 3);
        }
    }
}
