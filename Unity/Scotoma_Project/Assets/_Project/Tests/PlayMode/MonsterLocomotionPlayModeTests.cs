using NUnit.Framework;
using UnityEngine;

namespace Scotoma.Tests.PlayMode
{
    public sealed class MonsterLocomotionPlayModeTests
    {
        [Test]
        public void MonsterLocomotion_Animator_PatrolAndChase_DoNotWarpOnLoop()
        {
            var prefab = Resources.Load<GameObject>("Prefabs/ScotomaMonster");
            Assert.IsNotNull(prefab);
            Animator source = prefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(source);
            GameObject visual = Object.Instantiate(source.gameObject);
            visual.transform.position = new Vector3(500f, 100f, 500f);
            try
            {
                Animator animator = visual.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Assert.IsFalse(animator.applyRootMotion);
                Transform hips = animator.transform.Find("Armature/Hips");
                Assert.IsNotNull(hips);
                CheckLoop(animator, hips, "Patrol", 1, 1.65f);
                CheckLoop(animator, hips, "Chase", 2, 4.75f);
            }
            finally
            {
                Object.DestroyImmediate(visual);
            }
        }

        private static void CheckLoop(Animator animator, Transform hips, string state, int stateCode, float speed)
        {
            animator.SetInteger("State", stateCode);
            animator.SetFloat("Speed", speed);
            animator.Play("Base Layer." + state, 0, 0f);
            animator.Update(0f);
            Vector3 rootStart = animator.transform.position;
            Vector3 previous = hips.position - rootStart;
            int lastLoop = 0, wraps = 0;
            float maxWrap = 0f, maxStep = 0f;
            for (int i = 0; i < 420; i++)
            {
                animator.Update(1f / 60f);
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                Assert.IsTrue(info.IsName("Base Layer." + state), state);
                Vector3 pose = hips.position - animator.transform.position;
                float step = Vector3.Distance(previous, pose);
                maxStep = Mathf.Max(maxStep, step);
                int loop = Mathf.FloorToInt(info.normalizedTime);
                if (loop > lastLoop)
                {
                    maxWrap = Mathf.Max(maxWrap, step);
                    wraps++;
                }
                previous = pose;
                lastLoop = loop;
            }
            Assert.GreaterOrEqual(wraps, 2, state + " did not repeat");
            Assert.Less(maxWrap, 0.15f, state + " hip jump at loop");
            Assert.Less(maxStep, 0.2f, state + " hip jump between frames");
            Assert.Less(Vector3.Distance(rootStart, animator.transform.position), 0.01f, state + " animator moved root");
            Debug.Log("[MonsterLocomotion] " + state + ": " + wraps + " loops, max seam step " + maxWrap.ToString("F4") + "m, max pose step " + maxStep.ToString("F4") + "m.");
        }
    }
}
