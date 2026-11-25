using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Scotoma.EditorTools
{
    /// <summary>
    /// Wave P1-2 (G3-08) 씬 정규화 도구:
    /// Main.unity의 MainNavigation에 정식 VerticalLayoutGroup + ContentSizeFitter + 버튼별 LayoutElement를 직렬화 적용합니다.
    /// </summary>
    public static class WaveP1_2SceneTools
    {
        private const string MainScenePath = "Assets/_Project/Scenes/Main.unity";

        [MenuItem("Scotoma/Wave P1-2/Convert MainNavigation To VerticalLayoutGroup (G3-08)")]
        public static void ConvertMainNavigationToVerticalLayoutGroup()
        {
            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                throw new System.InvalidOperationException($"Failed to open {MainScenePath}");
            }

            GameObject navObj = GameObject.Find("MainNavigation");
            if (navObj == null)
            {
                throw new System.InvalidOperationException("MainNavigation GameObject not found in Main.unity");
            }

            RectTransform navRt = navObj.GetComponent<RectTransform>();
            if (navRt == null)
            {
                throw new System.InvalidOperationException("MainNavigation is missing RectTransform");
            }

            // 기존 첫 번째 버튼의 높이/간격 계측
            float buttonHeight = 46.0f;
            float spacing = 10.0f;
            Button[] existingButtons = navObj.GetComponentsInChildren<Button>(true);
            if (existingButtons.Length > 0)
            {
                RectTransform firstRt = existingButtons[0].GetComponent<RectTransform>();
                if (firstRt != null && firstRt.sizeDelta.y >= 32.0f)
                {
                    buttonHeight = firstRt.sizeDelta.y;
                }
                if (existingButtons.Length > 1)
                {
                    RectTransform secondRt = existingButtons[1].GetComponent<RectTransform>();
                    if (firstRt != null && secondRt != null)
                    {
                        float step = Mathf.Abs(firstRt.anchoredPosition.y - secondRt.anchoredPosition.y);
                        float derivedSpacing = step - buttonHeight;
                        if (derivedSpacing >= 4.0f && derivedSpacing <= 24.0f)
                        {
                            spacing = derivedSpacing;
                        }
                    }
                }
            }

            // 정식 VerticalLayoutGroup 구성
            VerticalLayoutGroup vlg = navObj.GetComponent<VerticalLayoutGroup>();
            if (vlg == null)
            {
                vlg = navObj.AddComponent<VerticalLayoutGroup>();
            }
            vlg.padding = new RectOffset(0, 0, 0, 0);
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childScaleWidth = false;
            vlg.childScaleHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 높이가 6개 버튼(이어하기+크레딧 포함)에도 자연스럽게 확장되도록 ContentSizeFitter 추가
            ContentSizeFitter csf = navObj.GetComponent<ContentSizeFitter>();
            if (csf == null)
            {
                csf = navObj.AddComponent<ContentSizeFitter>();
            }
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 각 버튼에 LayoutElement 명시 직렬화
            for (int i = 0; i < navObj.transform.childCount; i++)
            {
                Transform child = navObj.transform.GetChild(i);
                if (child == null || child.GetComponent<Button>() == null) continue;
                LayoutElement le = child.GetComponent<LayoutElement>();
                if (le == null)
                {
                    le = child.gameObject.AddComponent<LayoutElement>();
                }
                le.minHeight = Mathf.Max(40.0f, buttonHeight - 4.0f);
                le.preferredHeight = buttonHeight;
                le.flexibleHeight = 0.0f;
            }

            // 캔버스 스케일러가 다중 해상도(1280x720 ~ 3840x1080)에 안전한지 점검 (Expand)
            CanvasScaler scaler = navObj.GetComponentInParent<CanvasScaler>();
            if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                EditorUtility.SetDirty(scaler);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(navRt);
            EditorUtility.SetDirty(navObj);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[WaveP1_2SceneTools] MainNavigation converted to VerticalLayoutGroup (buttons={existingButtons.Length}, btnH={buttonHeight}, spacing={spacing}).");
        }
    }
}
