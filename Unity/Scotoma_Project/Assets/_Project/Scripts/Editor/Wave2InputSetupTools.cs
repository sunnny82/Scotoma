using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Scotoma.Core;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// Wave 2 (G4-02) Input System 자산 레지스트리 생성 및 Main.unity InputSystemUIInputModule 직렬화 전환 도구.
    /// </summary>
    public static class Wave2InputSetupTools
    {
        public const string ControlsAssetPath = "Assets/_Project/Settings/ScotomaControls.inputactions";
        public const string RegistryAssetPath = "Assets/_Project/Resources/Input/ScotomaInputRegistry.asset";
        public const string MainScenePath = "Assets/_Project/Scenes/Main.unity";

        [MenuItem("Scotoma/Setup/Apply Wave 2 Input System Setup (G4-02)", priority = 55)]
        public static void ApplyInputSystemSetup()
        {
            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsAssetPath);
            if (controls == null)
            {
                Debug.LogError($"[Wave2InputSetupTools] InputActionAsset을 찾을 수 없습니다: {ControlsAssetPath}");
                return;
            }

            // 1. Resources/Input/ScotomaInputRegistry.asset 생성 또는 갱신
            string resDir = Path.GetDirectoryName(RegistryAssetPath);
            if (!string.IsNullOrEmpty(resDir) && !Directory.Exists(resDir))
            {
                Directory.CreateDirectory(resDir);
            }

            ScotomaInputAssetRegistry registry = AssetDatabase.LoadAssetAtPath<ScotomaInputAssetRegistry>(RegistryAssetPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<ScotomaInputAssetRegistry>();
                registry.ControlsAsset = controls;
                AssetDatabase.CreateAsset(registry, RegistryAssetPath);
            }
            else
            {
                registry.ControlsAsset = controls;
                EditorUtility.SetDirty(registry);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Refresh 이후 최신 Asset 참조 재로드
            controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsAssetPath);
            string controlsName = controls != null ? controls.name : "ScotomaControls";

            // 2. Main.unity EventSystem의 StandaloneInputModule -> InputSystemUIInputModule 영구 직렬화 교체
            Scene mainScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            EventSystem es = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
            }

            StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null)
            {
                UnityEngine.Object.DestroyImmediate(legacy);
            }

            InputSystemUIInputModule uiModule = es.GetComponent<InputSystemUIInputModule>();
            if (uiModule == null)
            {
                uiModule = es.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            if (controls != null)
            {
                AssignUiActionReferences(uiModule, controls);
            }
            EditorUtility.SetDirty(es.gameObject);
            EditorUtility.SetDirty(uiModule);

            EditorSceneManager.MarkSceneDirty(mainScene);
            EditorSceneManager.SaveScene(mainScene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Wave2InputSetupTools] G4-02 적용 완료: Registry={RegistryAssetPath}, Main.unity EventSystem -> InputSystemUIInputModule (actionsAsset={controlsName})");
        }

        private static void AssignUiActionReferences(InputSystemUIInputModule module, InputActionAsset asset)
        {
            InputActionMap uiMap = asset.FindActionMap("UI", false);
            if (uiMap == null) return;

            SerializedObject so = new SerializedObject(module);
            SerializedProperty assetProp = so.FindProperty("m_ActionsAsset");
            if (assetProp != null)
            {
                assetProp.objectReferenceValue = asset;
            }
            SetActionRef(so, "m_MoveAction", asset, uiMap, "Navigate");
            SetActionRef(so, "m_SubmitAction", asset, uiMap, "Submit");
            SetActionRef(so, "m_CancelAction", asset, uiMap, "Cancel");
            SetActionRef(so, "m_PointAction", asset, uiMap, "Point");
            SetActionRef(so, "m_LeftClickAction", asset, uiMap, "Click");
            SetActionRef(so, "m_RightClickAction", asset, uiMap, "RightClick");
            SetActionRef(so, "m_MiddleClickAction", asset, uiMap, "MiddleClick");
            SetActionRef(so, "m_ScrollWheelAction", asset, uiMap, "ScrollWheel");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetActionRef(SerializedObject so, string propName, InputActionAsset asset, InputActionMap map, string actionName)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null) return;

            InputAction action = map.FindAction(actionName, false);
            if (action == null) return;

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(ControlsAssetPath);
            string targetSubName = map.name + "/" + action.name;
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is InputActionReference iar &&
                    (iar.name == targetSubName || (iar.action != null && iar.action.id == action.id)))
                {
                    prop.objectReferenceValue = iar;
                    return;
                }
            }

            Debug.LogWarning($"[Wave2InputSetupTools] Sub-asset InputActionReference not found for {targetSubName}");
        }
    }
}
