using System.Collections;
using NUnit.Framework;
using Scotoma.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Scotoma.Tests.PlayMode
{
    public sealed class SecurityKeyCabinetPlacementTests
    {
        [UnityTest]
        public IEnumerator SecurityKeyCabinetPlacement_ActualFloor2_DoesNotOverlapDoorOrPartition()
        {
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "CabinetPlacementTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            try
            {
                yield return SceneManager.LoadSceneAsync("Floor2_ResearchLab", LoadSceneMode.Single);
                for (int i = 0; i < 4; i++) yield return null;
                GameObject cabinet = GameObject.Find("Security_Key_Cabinet");
                GameObject back = GameObject.Find("Key_Cabinet_Back");
                GameObject wall = GameObject.Find("A10_Security_Vestibule_Partition");
                Assert.IsNotNull(cabinet);
                Assert.IsNotNull(back);
                Assert.IsNotNull(wall);
                Assert.AreEqual(45, cabinet.transform.childCount);
                Assert.AreEqual(cabinet.transform, back.transform.parent);
                Assert.Greater(Vector3.Dot(back.transform.forward, Vector3.forward), 0.999f);
                var wallBounds = wall.GetComponent<Renderer>().bounds;
                var backBounds = back.GetComponent<Renderer>().bounds;
                float gap = backBounds.min.z - wallBounds.max.z;
                Assert.GreaterOrEqual(gap, 0f);
                Assert.Less(gap, 0.025f);
                Assert.Greater(backBounds.min.x, wallBounds.min.x);
                Assert.Less(backBounds.max.x, wallBounds.max.x);

                Renderer[] renderers = cabinet.GetComponentsInChildren<Renderer>(false);
                Bounds cabinetBounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers) cabinetBounds.Encapsulate(renderer.bounds);
                foreach (Collider col in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
                {
                    if (!col.enabled || col.isTrigger || col.transform.IsChildOf(cabinet.transform)) continue;
                    Assert.IsFalse(col.bounds.Intersects(cabinetBounds), "Cabinet overlaps " + col.name);
                }
            }
            finally
            {
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }
    }
}
