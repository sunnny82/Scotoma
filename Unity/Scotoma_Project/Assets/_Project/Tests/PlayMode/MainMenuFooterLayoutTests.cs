using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Scotoma.Core;
using Scotoma.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Scotoma.Tests.PlayMode
{
    public sealed class MainMenuFooterLayoutTests
    {
        [UnityTest]
        public IEnumerator MainMenuFooterLayout_PrimaryTabsAndBottomLeftCreditsStayNonOverlapping()
        {
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "MainMenuLayoutTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            try
            {
                // 1. 체크포인트 미존재 최초 상태: MainNavigation에 정확히 4개 활성 탭(새 게임·격리 기록·환경 설정·종료)
                yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
                for (int i = 0; i < 4; i++) yield return null;
                TitleMenuController title = Object.FindAnyObjectByType<TitleMenuController>();
                Assert.IsNotNull(title);
                Assert.IsFalse(title.HasRuntimeContinueButton, "최초 상태에서는 이어하기 탭이 비활성이어야 합니다.");
                Assert.IsTrue(title.HasRuntimeCreditsButton, "최하단 좌측 크레딧 버튼이 존재해야 합니다.");

                RectTransform nav = GameObject.Find("MainNavigation").GetComponent<RectTransform>();
                RectTransform root = nav.parent as RectTransform;
                Assert.IsNotNull(root);

                Button[] activeInitial = nav.GetComponentsInChildren<Button>(false);
                Assert.AreEqual(4, activeInitial.Length, "최초 메인 탭은 새 게임/격리 기록/환경 설정/종료 4개여야 합니다.");

                Transform creditsTf = root.Find("Btn_Credits_Runtime");
                Assert.IsNotNull(creditsTf, "Btn_Credits_Runtime은 MainNavigation 외부(TitleScreen 루트) 좌하단에 배치되어야 합니다.");
                Assert.IsNull(nav.Find("Btn_Credits_Runtime"), "크레딧 버튼은 MainNavigation 내부에 있으면 안 됩니다.");

                // 2. 체크포인트 존재 상태: 최상단에 이어하기 포함 5개 활성 탭
                RunProgressState saved = RunProgressState.CreateInitial();
                saved.CurrentFloor = FacilityFloor.ResearchLab2F;
                Assert.IsTrue(ScotomaSaveSystem.SaveCheckpoint(saved, 42.0f, false, null));

                yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
                for (int i = 0; i < 4; i++) yield return null;
                title = Object.FindAnyObjectByType<TitleMenuController>();
                nav = GameObject.Find("MainNavigation").GetComponent<RectTransform>();
                root = nav.parent as RectTransform;
                creditsTf = root.Find("Btn_Credits_Runtime");
                Assert.IsNotNull(title);
                Assert.IsTrue(title.HasRuntimeContinueButton, "진행 기록이 있으면 이어하기가 표시되어야 합니다.");

                var buttons = new List<Button>();
                for (int i = 0; i < nav.childCount; i++)
                {
                    var btn = nav.GetChild(i).GetComponent<Button>();
                    if (btn != null) buttons.Add(btn);
                }
                Assert.AreEqual(5, buttons.Count, "체크포인트 존재 시 MainNavigation은 이어하기 포함 5개 버튼이어야 합니다.");
                Assert.AreEqual("Btn_ContinueGame_Runtime", buttons[0].name, "이어하기 버튼은 최상단(인덱스 0)에 위치해야 합니다.");

                MethodInfo relayout = typeof(TitleMenuController).GetMethod("RelayoutNavigationButtons",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(relayout);

                // 5개(이어하기 포함) 및 4개(최초 상태) 모두 Subtitle·FooterRule·Controls·좌하단 크레딧과 겹치지 않음 검증
                for (int count = 5; count >= 4; count--)
                {
                    for (int i = 0; i < buttons.Count; i++) buttons[i].gameObject.SetActive(i < count);
                    relayout.Invoke(title, null);
                    Canvas.ForceUpdateCanvases();
                    yield return null;
                    Canvas.ForceUpdateCanvases();

                    float footerTop = Mathf.Max(
                        RectTransformUtility.CalculateRelativeRectTransformBounds(root, root.Find("FooterRule")).max.y,
                        RectTransformUtility.CalculateRelativeRectTransformBounds(root, root.Find("Controls")).max.y);
                    float subtitleBottom = RectTransformUtility.CalculateRelativeRectTransformBounds(root, root.Find("Subtitle")).min.y;
                    float previousBottom = float.PositiveInfinity;
                    for (int i = 0; i < count; i++)
                    {
                        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, buttons[i].transform);
                        Assert.Greater(bounds.min.y - footerTop, 8f, count + " buttons: footer overlap at " + buttons[i].name);
                        Assert.Greater(subtitleBottom - bounds.max.y, 6f, count + " buttons: subtitle overlap");
                        Assert.GreaterOrEqual(previousBottom - bounds.max.y, -0.5f, "Buttons overlap");
                        previousBottom = bounds.min.y;
                    }

                    // 크레딧 버튼이 Controls('이동', '선택') 텍스트와 동일 선상이며 우측에 겹침 없이 배치되는지 검증
                    Bounds creditsBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, creditsTf);
                    Bounds controlsBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, root.Find("Controls"));
                    Assert.GreaterOrEqual(creditsBounds.min.x, controlsBounds.max.x + 6.0f,
                        "크레딧 버튼은 Controls('이동', '선택') 텍스트 우측에 겹침 없이 배치되어야 합니다.");
                    Assert.LessOrEqual(Mathf.Abs(creditsBounds.center.y - controlsBounds.center.y), 1.5f,
                        "크레딧 버튼은 Controls('이동', '선택') 텍스트와 동일 수평 선상에 배치되어야 합니다.");
                }
            }
            finally
            {
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }
    }
}
