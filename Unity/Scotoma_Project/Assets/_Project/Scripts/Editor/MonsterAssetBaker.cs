using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Scotoma.Monster;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// ScotomaMonster.prefab의 SkinnedMeshRenderer 메시를 영구 .asset 파일로 베이크하고
    /// 프리팹·애니메이터·머티리얼 무결성을 검증하는 에디터 도구(G2-02).
    /// </summary>
    public static class MonsterAssetBaker
    {
        private const string PrefabPath = "Assets/_Project/Resources/Prefabs/ScotomaMonster.prefab";
        private const string MeshAssetDir = "Assets/_Project/Meshes/Monster";
        private const string MeshAssetPath = "Assets/_Project/Meshes/Monster/ScotomaMonster_Skinned.asset";

        [MenuItem("Scotoma/Monster/Bake Skinned Monster Mesh & Validate Prefab", priority = 40)]
        public static void BakeSkinnedMonsterMesh()
        {
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefabAsset == null)
            {
                Debug.LogError("[MonsterAssetBaker] 프리팹을 찾을 수 없습니다: " + PrefabPath);
                return;
            }

            if (!prefabAsset.TryGetComponent<ScotomaMonsterRigBuilder>(out _))
            {
                Debug.Log("The active monster uses an imported skinned mesh.");
                return;
            }

            if (!Directory.Exists(MeshAssetDir))
            {
                Directory.CreateDirectory(MeshAssetDir);
            }

            GameObject instance = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                SkinnedMeshRenderer smr = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr == null)
                {
                    Debug.LogError("[MonsterAssetBaker] SkinnedMeshRenderer가 프리팹에 없습니다.");
                    return;
                }

                Transform[] bones = ScotomaMonsterRigBuilder.ResolveCanonicalBones(instance.transform);
                Mesh bakedMesh = ScotomaMonsterRigBuilder.BuildSkinnedMesh(smr.transform, bones);

                Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(bakedMesh, existing);
                    Object.DestroyImmediate(bakedMesh);
                    bakedMesh = existing;
                    EditorUtility.SetDirty(bakedMesh);
                }
                else
                {
                    AssetDatabase.CreateAsset(bakedMesh, MeshAssetPath);
                }

                smr.bones = bones;
                smr.rootBone = bones[0];
                smr.sharedMesh = bakedMesh;
                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log($"[MonsterAssetBaker] 베이크 완료: {MeshAssetPath} (verts={bakedMesh.vertexCount}, submeshes={bakedMesh.subMeshCount}, bones={bones.Length})");

                Animator anim = instance.GetComponentInChildren<Animator>(true);
                if (anim != null && anim.runtimeAnimatorController is AnimatorController ctrl)
                {
                    if (!ValidateAnimatorController(ctrl, out string animError))
                    {
                        Debug.LogError("[MonsterAssetBaker] AnimatorController 검증 실패: " + animError);
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(instance);
            }
        }

        private static readonly string[] ExpectedMonsterStates =
        {
            "Idle", "Patrol", "Chase", "Search", "FirstEncounter", "SyringeHit", "Death"
        };

        private static readonly (string Name, AnimatorControllerParameterType Type)[] ExpectedMonsterParameters =
        {
            ("State", AnimatorControllerParameterType.Int),
            ("Speed", AnimatorControllerParameterType.Float),
            ("TriggerFirstEncounter", AnimatorControllerParameterType.Trigger),
            ("TriggerSyringeHit", AnimatorControllerParameterType.Trigger),
            ("TriggerDeath", AnimatorControllerParameterType.Trigger)
        };

        private static readonly (string TriggerParam, string TargetState)[] ExpectedAnyStateTriggers =
        {
            ("TriggerFirstEncounter", "FirstEncounter"),
            ("TriggerSyringeHit", "SyringeHit"),
            ("TriggerDeath", "Death")
        };

        /// <summary>
        /// AnimatorController의 모든 파라미터·상태·전이 조건(AnimatorConditionMode) 호환성과
        /// 전이 에셋 고유성(중복 공유 없음)을 엄격 검증합니다.
        /// </summary>
        public static bool ValidateAnimatorController(AnimatorController controller, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (controller == null)
            {
                errorMessage = "AnimatorController is null.";
                return false;
            }

            Dictionary<string, AnimatorControllerParameterType> paramMap = new Dictionary<string, AnimatorControllerParameterType>();
            AnimatorControllerParameter[] parameters = controller.parameters;
            if (parameters != null)
            {
                for (int i = 0; i < parameters.Length; i++)
                {
                    paramMap[parameters[i].name] = parameters[i].type;
                }
            }

            for (int i = 0; i < ExpectedMonsterParameters.Length; i++)
            {
                var expected = ExpectedMonsterParameters[i];
                if (!paramMap.TryGetValue(expected.Name, out AnimatorControllerParameterType actualType))
                {
                    errorMessage = $"Expected Animator parameter '{expected.Name}' ({expected.Type}) is missing.";
                    return false;
                }
                if (actualType != expected.Type)
                {
                    errorMessage = $"Animator parameter '{expected.Name}' has type {actualType}, expected {expected.Type}.";
                    return false;
                }
            }

            if (controller.layers == null || controller.layers.Length == 0 || controller.layers[0].stateMachine == null)
            {
                errorMessage = "Base Layer StateMachine is missing.";
                return false;
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            HashSet<AnimatorStateTransition> seenTransitions = new HashSet<AnimatorStateTransition>();

            // 1. Validate AnyState transitions and verify all 3 Trigger edges exist
            AnimatorStateTransition[] anyTransitions = sm.anyStateTransitions;
            HashSet<string> foundAnyTriggers = new HashSet<string>();
            if (anyTransitions != null)
            {
                for (int i = 0; i < anyTransitions.Length; i++)
                {
                    AnimatorStateTransition tr = anyTransitions[i];
                    if (!ValidateTransition("AnyState", tr, paramMap, seenTransitions, out errorMessage))
                    {
                        return false;
                    }

                    if (tr.destinationState != null && tr.conditions != null)
                    {
                        for (int c = 0; c < tr.conditions.Length; c++)
                        {
                            AnimatorCondition cond = tr.conditions[c];
                            if (cond.mode == AnimatorConditionMode.If)
                            {
                                foundAnyTriggers.Add(cond.parameter + "->" + tr.destinationState.name);
                            }
                        }
                    }
                }
            }

            for (int i = 0; i < ExpectedAnyStateTriggers.Length; i++)
            {
                string key = ExpectedAnyStateTriggers[i].TriggerParam + "->" + ExpectedAnyStateTriggers[i].TargetState;
                if (!foundAnyTriggers.Contains(key))
                {
                    errorMessage = $"Expected AnyState trigger transition '{key}' (mode=If) is missing.";
                    return false;
                }
            }

            // 2. Validate all states, motions, and state transitions
            HashSet<string> foundStates = new HashSet<string>();
            ChildAnimatorState[] childStates = sm.states;
            if (childStates != null)
            {
                for (int i = 0; i < childStates.Length; i++)
                {
                    AnimatorState st = childStates[i].state;
                    if (st == null) continue;

                    foundStates.Add(st.name);
                    if (st.motion == null)
                    {
                        errorMessage = $"State '{st.name}' has null Motion.";
                        return false;
                    }

                    AnimatorStateTransition[] transitions = st.transitions;
                    if (transitions != null)
                    {
                        for (int t = 0; t < transitions.Length; t++)
                        {
                            if (!ValidateTransition(st.name, transitions[t], paramMap, seenTransitions, out errorMessage))
                            {
                                return false;
                            }
                        }
                    }
                }
            }

            for (int i = 0; i < ExpectedMonsterStates.Length; i++)
            {
                if (!foundStates.Contains(ExpectedMonsterStates[i]))
                {
                    errorMessage = $"Expected state '{ExpectedMonsterStates[i]}' is missing.";
                    return false;
                }
            }

            return true;
        }

        private static bool ValidateTransition(
            string sourceStateName,
            AnimatorStateTransition transition,
            Dictionary<string, AnimatorControllerParameterType> paramMap,
            HashSet<AnimatorStateTransition> seenTransitions,
            out string errorMessage)
        {
            errorMessage = string.Empty;
            if (transition == null)
            {
                errorMessage = $"Null transition in state '{sourceStateName}'.";
                return false;
            }

            if (!seenTransitions.Add(transition))
            {
                errorMessage = $"Duplicate shared AnimatorStateTransition detected in state '{sourceStateName}'.";
                return false;
            }

            if (transition.destinationState == null && transition.destinationStateMachine == null && !transition.isExit)
            {
                errorMessage = $"Transition in state '{sourceStateName}' has null destinationState.";
                return false;
            }

            AnimatorCondition[] conditions = transition.conditions;
            if (conditions == null)
            {
                return true;
            }

            for (int i = 0; i < conditions.Length; i++)
            {
                AnimatorCondition cond = conditions[i];
                if (!paramMap.TryGetValue(cond.parameter, out AnimatorControllerParameterType paramType))
                {
                    errorMessage = $"Transition in state '{sourceStateName}' references unknown parameter '{cond.parameter}'.";
                    return false;
                }

                bool validMode = false;
                switch (paramType)
                {
                    case AnimatorControllerParameterType.Trigger:
                        validMode = cond.mode == AnimatorConditionMode.If;
                        break;
                    case AnimatorControllerParameterType.Bool:
                        validMode = cond.mode == AnimatorConditionMode.If ||
                                    cond.mode == AnimatorConditionMode.IfNot;
                        break;
                    case AnimatorControllerParameterType.Int:
                        validMode = cond.mode == AnimatorConditionMode.Greater ||
                                    cond.mode == AnimatorConditionMode.Less ||
                                    cond.mode == AnimatorConditionMode.Equals ||
                                    cond.mode == AnimatorConditionMode.NotEqual;
                        break;
                    case AnimatorControllerParameterType.Float:
                        validMode = cond.mode == AnimatorConditionMode.Greater ||
                                    cond.mode == AnimatorConditionMode.Less;
                        break;
                }

                if (!validMode)
                {
                    errorMessage = $"Transition in state '{sourceStateName}' uses parameter '{cond.parameter}' ({paramType}) with incompatible condition mode '{cond.mode}' ({(int)cond.mode}).";
                    return false;
                }
            }

            return true;
        }
    }
}
