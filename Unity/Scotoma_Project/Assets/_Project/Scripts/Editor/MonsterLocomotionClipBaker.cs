using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    /// <summary>Patient207 원본 FBX를 보존하고 반복 이동 클립만 제자리 루프로 생성한다.</summary>
    public static class MonsterLocomotionClipBaker
    {
        private const string ModelFolder = "Assets/_Project/Models/Patient207";
        private const string OutputParent = "Assets/_Project/Animations/Monster";
        private const string OutputFolder = OutputParent + "/InPlace";
        private const string HipPath = "Armature/Hips";
        private static readonly string[] LoopNames = { "Idle", "Patrol", "Chase", "Search" };

        [MenuItem("Scotoma/Monster/Bake Patient207 In-Place Locomotion")]
        public static void Bake() => BakeClips(LoopNames);

        [MenuItem("Scotoma/Monster/Bake Patient207 Patrol Walk Only")]
        public static void BakePatrolOnly() => BakeClips(new[] { "Patrol" });

        private static string SourceClipName(string stateName) => stateName == "Patrol" ? "walk.001" : stateName;

        private static void BakeClips(string[] clipNames)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Prefabs/ScotomaMonster.prefab");
            Animator animator = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
            AnimatorController controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            Transform hips = animator != null ? animator.transform.Find(HipPath) : null;
            if (controller == null || hips == null) throw new InvalidOperationException("Patient207 rig/controller missing.");

            string modelPath = AssetDatabase.FindAssets("t:Model", new[] { ModelFolder })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrEmpty(modelPath)) throw new InvalidOperationException("Patient207 FBX missing.");
            var sources = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().ToDictionary(c => c.name);
            var states = controller.layers[0].stateMachine.states.ToDictionary(s => s.state.name, s => s.state);
            foreach (string state in clipNames)
            {
                if (!sources.ContainsKey(SourceClipName(state)) || !states.ContainsKey(state))
                    throw new InvalidOperationException("Missing source/state: " + state);
            }
            if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder(OutputParent, "InPlace");

            Vector3 upLocal = hips.parent.InverseTransformDirection(prefab.transform.up).normalized;
            foreach (string name in clipNames)
            {
                AnimationClip source = sources[SourceClipName(name)];
                AnimationClip copy = UnityEngine.Object.Instantiate(source);
                copy.name = name + "_InPlace";
                CorrectHipTranslation(source, copy, hips.localPosition, upLocal);
                BlendRotationSeam(source, copy);
                copy.EnsureQuaternionContinuity();
                var settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(copy, settings);

                string assetPath = OutputFolder + "/" + copy.name + ".anim";
                AnimationClip saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
                if (saved == null)
                {
                    AssetDatabase.CreateAsset(copy, assetPath);
                    saved = copy;
                }
                else
                {
                    EditorUtility.CopySerialized(copy, saved);
                    UnityEngine.Object.DestroyImmediate(copy);
                    EditorUtility.SetDirty(saved);
                }
                AssetDatabase.SaveAssetIfDirty(saved);
                AnimatorState state = states[name];
                state.motion = saved;
                // 기존 Speed 파라미터는 AI가 계산한 실제 이동 속도(m/s).
                // walk.001 접지 중 발의 후방 이동량 중앙값 1.235m/s를 반영한다. 추격 기준은 유지한다.
                if (name == "Patrol" || name == "Chase")
                {
                    state.speed = 1.0f / (name == "Patrol" ? 1.25f : 4.33f);
                    state.speedParameter = "Speed";
                    state.speedParameterActive = true;
                }
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
        }

        private static int ComponentIndex(string property)
        {
            char component = property[property.Length - 1];
            return component == 'x' ? 0 : component == 'y' ? 1 : component == 'z' ? 2 : 3;
        }

        private static void CorrectHipTranslation(AnimationClip source, AnimationClip copy, Vector3 rest, Vector3 upLocal)
        {
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(source)
                .Where(b => b.path == HipPath && b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal)).ToArray();
            if (bindings.Length != 3 || source.length <= 0f) throw new InvalidOperationException(source.name + ": invalid hip position curves.");
            Vector3 first = Vector3.zero, last = Vector3.zero;
            var curves = new AnimationCurve[3];
            foreach (EditorCurveBinding binding in bindings)
            {
                int axis = ComponentIndex(binding.propertyName);
                AnimationCurve curve = AnimationUtility.GetEditorCurve(source, binding);
                curves[axis] = curve;
                first[axis] = curve.Evaluate(0f);
                last[axis] = curve.Evaluate(source.length);
            }
            // 수평 위치를 공통 리깅 중심에 놓고, 실제 걸음 흔들림과 상하 동작은 유지한다.
            // 상하 방향도 시작/끝 미세 높이 차이만 선형 제거해 루프에서 몸이 튀지 않도록 한다.
            Vector3 horizontalOffset = Vector3.ProjectOnPlane(first - rest, upLocal);
            Vector3 slope = (last - first) / source.length;
            foreach (EditorCurveBinding binding in bindings)
            {
                int axis = ComponentIndex(binding.propertyName);
                AnimationCurve curve = curves[axis];
                Keyframe[] keys = curve.keys;
                for (int k = 0; k < keys.Length; k++)
                {
                    Keyframe key = keys[k];
                    key.value -= horizontalOffset[axis] + slope[axis] * key.time;
                    if (!float.IsInfinity(key.inTangent)) key.inTangent -= slope[axis];
                    if (!float.IsInfinity(key.outTangent)) key.outTangent -= slope[axis];
                    keys[k] = key;
                }
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(copy, binding, curve);
            }
        }

        private static void BlendRotationSeam(AnimationClip source, AnimationClip copy)
        {
            float duration = source.length;
            float seamWindow = Mathf.Min(0.18f, duration * 0.20f);
            int samples = Mathf.Max(2, Mathf.RoundToInt(duration * source.frameRate));
            foreach (var group in AnimationUtility.GetCurveBindings(source)
                .Where(b => b.propertyName.StartsWith("m_LocalRotation.", StringComparison.Ordinal)).GroupBy(b => b.path))
            {
                var bindings = group.OrderBy(b => ComponentIndex(b.propertyName)).ToArray();
                if (bindings.Length != 4) continue;
                var curves = bindings.Select(b => AnimationUtility.GetEditorCurve(source, b)).ToArray();
                Quaternion Read(float t) => new Quaternion(curves[0].Evaluate(t), curves[1].Evaluate(t),
                    curves[2].Evaluate(t), curves[3].Evaluate(t)).normalized;
                Quaternion first = Read(0f), last = Read(duration);
                // 작은 오차는 그대로 두고 눈에 띄는 자세 불연속만 완화한다.
                if (Quaternion.Angle(first, last) < 0.25f) continue;
                Quaternion seamPose = Quaternion.Slerp(first, last, 0.5f);
                var keys = new Keyframe[4][];
                for (int axis = 0; axis < 4; axis++) keys[axis] = new Keyframe[samples + 1];
                Quaternion previous = first;
                for (int i = 0; i <= samples; i++)
                {
                    float t = duration * i / samples;
                    Quaternion q = Read(t);
                    float seam = Mathf.Max(0f, 1f - Mathf.Min(t, duration - t) / seamWindow);
                    float weight = Mathf.SmoothStep(0f, 1f, seam);
                    q = Quaternion.Slerp(q, seamPose, weight);
                    if (Quaternion.Dot(previous, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    previous = q;
                    for (int axis = 0; axis < 4; axis++) keys[axis][i] = new Keyframe(t, q[axis]);
                }
                for (int axis = 0; axis < 4; axis++)
                {
                    var result = new AnimationCurve(keys[axis]);
                    for (int i = 0; i < result.length; i++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(result, i, AnimationUtility.TangentMode.Linear);
                        AnimationUtility.SetKeyRightTangentMode(result, i, AnimationUtility.TangentMode.Linear);
                    }
                    AnimationUtility.SetEditorCurve(copy, bindings[axis], result);
                }
            }
        }
    }
}
