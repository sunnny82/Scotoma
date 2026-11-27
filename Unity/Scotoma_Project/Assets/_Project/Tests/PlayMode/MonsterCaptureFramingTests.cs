using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Scotoma.Core;
using Scotoma.Monster;
using Scotoma.Player;
using Scotoma.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Scotoma.Tests.PlayMode
{
    public sealed class MonsterCaptureFramingTests
    {
        [Test]
        public void MonsterCaptureFraming_FollowsAnimatedHead_AndRestoresOriginalCamera()
        {
            var prefab = Resources.Load<GameObject>("Prefabs/ScotomaMonster");
            var source = prefab.GetComponentInChildren<Animator>(true);
            var root = new GameObject("CaptureTestMonsterRoot");
            root.transform.SetPositionAndRotation(new Vector3(100f, 10f, 100f), Quaternion.Euler(0f, 38f, 0f));
            var visual = Object.Instantiate(source.gameObject, root.transform, false);
            var anim = visual.GetComponent<Animator>();
            var cameraParent = new GameObject("CaptureTestCameraParent");
            cameraParent.transform.SetPositionAndRotation(root.transform.position + root.transform.forward * 1.2f, Quaternion.Euler(0f, 15f, 0f));
            var cameraObject = new GameObject("CaptureTestCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.SetParent(cameraParent.transform, false);
            camera.transform.localPosition = new Vector3(0.1f, 1.65f, 0f);
            camera.transform.localRotation = Quaternion.Euler(10f, 150f, 0f);
            camera.fieldOfView = 75f;
            camera.nearClipPlane = 0.08f;
            camera.aspect = 16f / 9f;
            Vector3 originalPos = camera.transform.localPosition;
            Quaternion originalRot = camera.transform.localRotation;
            int originalMask = camera.cullingMask;
            MonsterCaptureFraming framing = null;
            try
            {
                AnimationClip clip = null;
                foreach (var candidate in anim.runtimeAnimatorController.animationClips)
                    if (candidate.name == "PlayerCaught") clip = candidate;
                Assert.IsNotNull(clip);
                framing = new MonsterCaptureFraming(camera, root.transform, clip.length, false);
                int viewmodel = LayerMask.NameToLayer("Viewmodel");
                if (viewmodel >= 0) Assert.AreEqual(0, camera.cullingMask & (1 << viewmodel));
                Vector3 firstFace = Vector3.zero;
                float maxMovement = 0f;
                for (int i = 0; i <= 24; i++)
                {
                    float elapsed = clip.length * i / 24f;
                    clip.SampleAnimation(visual, elapsed);
                    Assert.IsTrue(framing.TryGetFacePose(out Vector3 face, out Vector3 front, out float scale));
                    if (i == 0) firstFace = face;
                    maxMovement = Mathf.Max(maxMovement, Vector3.Distance(firstFace, face));
                    framing.Apply(elapsed);
                    if (elapsed < 0.5f) continue;
                    Vector3 projected = camera.WorldToViewportPoint(face);
                    Assert.AreEqual(0.5f, projected.x, 0.005f);
                    Assert.AreEqual(0.5f, projected.y, 0.005f);
                    Assert.AreEqual(MonsterCaptureFraming.CloseDistance * scale, projected.z, 0.005f);
                    Assert.Greater(Vector3.Dot(camera.transform.forward, -front), 0.999f);
                    Assert.AreEqual(MonsterCaptureFraming.CloseFieldOfView, camera.fieldOfView, 0.01f);
                }
                Assert.Greater(maxMovement, 0.20f, "Must follow real animated head, not a static root offset");
                framing.Restore();
                Assert.Less(Vector3.Distance(camera.transform.localPosition, originalPos), 0.001f);
                Assert.Less(Quaternion.Angle(camera.transform.localRotation, originalRot), 0.01f);
                Assert.AreEqual(75f, camera.fieldOfView, 0.01f);
                Assert.AreEqual(0.08f, camera.nearClipPlane, 0.001f);
                Assert.AreEqual(originalMask, camera.cullingMask);
            }
            finally
            {
                framing?.Restore();
                Object.DestroyImmediate(cameraParent);
                Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator MonsterCaptureFraming_ActualFloor3DeathFlow_RestoresCameraAndShowsGameOver()
        {
            // 테스트 중 실제 사용자 체크포인트/수집 기록에는 접근하지 않는다.
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath, "CaptureFramingTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            try
            {
                yield return SceneManager.LoadSceneAsync("Floor3_ExperimentLab", LoadSceneMode.Single);
                for (int i = 0; i < 6; i++) yield return null;
                FloorScenarioController scenario = FloorScenarioController.Instance;
                Assert.IsNotNull(scenario);
                PlayerController player = Object.FindAnyObjectByType<PlayerController>();
                Assert.IsNotNull(player);
                Camera camera = player.GetComponentInChildren<Camera>();
                Assert.IsNotNull(camera);
                MonsterAI monster = scenario.ActiveMonster;
                Assert.IsNotNull(monster);
                monster.gameObject.SetActive(true);
                Animator animator = monster.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(animator);
                Assert.AreEqual(AnimatorCullingMode.CullUpdateTransforms, animator.cullingMode);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                // 실제 포획 이벤트 전의 첫 조우 대기 상태만 해제한다.
                typeof(FloorScenarioController).GetField("waitingForFirstEncounter", flags).SetValue(scenario, false);
                float originalFov = camera.fieldOfView;
                float originalNear = camera.nearClipPlane;
                int originalMask = camera.cullingMask;
                var flashlight = player.GetComponent<PlayerFlashlightController>();
                bool flashlightBefore = flashlight != null && flashlight.IsOn;
                typeof(FloorScenarioController).GetMethod("HandlePlayerCaught", flags).Invoke(scenario, null);
                Assert.IsTrue(scenario.IsCaptureFramingActive);
                Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, animator.cullingMode);
                Assert.IsFalse(player.enabled);
                Assert.IsFalse(player.CanMove);
                float end = Time.realtimeSinceStartup + 8f;
                bool sawCloseup = false;
                while (scenario.IsCaptureFramingActive && Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    if (scenario.IsCaptureFramingActive && Mathf.Abs(camera.fieldOfView - MonsterCaptureFraming.CloseFieldOfView) < 0.1f)
                    {
                        var framing = (MonsterCaptureFraming)typeof(FloorScenarioController).GetField("captureFraming", flags).GetValue(scenario);
                        if (framing != null && framing.TryGetFacePose(out Vector3 face, out _, out _))
                        {
                            Vector3 projected = camera.WorldToViewportPoint(face);
                            if (Mathf.Abs(projected.x - 0.5f) < 0.06f && Mathf.Abs(projected.y - 0.5f) < 0.06f)
                                sawCloseup = true;
                        }
                    }
                }
                Assert.IsTrue(sawCloseup);
                Assert.IsFalse(scenario.IsCaptureFramingActive);
                Assert.IsTrue(PauseAndOptionsUI.IsOpen, "Expected GameOver overlay after capture");
                Assert.IsTrue(player.enabled);
                Assert.AreEqual(originalFov, camera.fieldOfView, 0.2f);
                Assert.AreEqual(originalNear, camera.nearClipPlane, 0.001f);
                Assert.AreEqual(originalMask, camera.cullingMask);
                if (flashlight != null) Assert.AreEqual(flashlightBefore, flashlight.IsOn);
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
