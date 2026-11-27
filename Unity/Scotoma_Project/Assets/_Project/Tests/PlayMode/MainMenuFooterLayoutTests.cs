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
        public IEnumerator MainMenuFooterLayout_AllSevenButtonsStayBetweenSubtitleAndFooter()
        {
            string tempSave = System.IO.Path.Combine(Application.temporaryCachePath,
                "MainMenuLayoutTest_" + System.Guid.NewGuid().ToString("N"));
            ScotomaSaveSystem.SetCustomDirectoryForTesting(tempSave);
            try
            {
                yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
                for (int i = 0; i < 4; i++) yield return null;
                TitleMenuController title = Object.FindAnyObjectByType<TitleMenuController>();
                Assert.IsNotNull(title);
                RectTransform nav = GameObject.Find("MainNavigation").GetComponent<RectTransform>();
                RectTransform root = nav.parent as RectTransform;
                Assert.IsNotNull(root);
                var buttons = new List<Button>();
                for (int i = 0; i < nav.childCount; i++)
                {
                    var btn = nav.GetChild(i).GetComponent<Button>();
                    if (btn != null) buttons.Add(btn);
                }
                Assert.AreEqual(7, buttons.Count);
                MethodInfo relayout = typeof(TitleMenuController).GetMethod("RelayoutNavigationButtons",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(relayout);

                // Continue 버튼과 저장 슬롯/크레딧이 모두 보이는 경우부터 네 항목까지 검증한다.
                for (int count = 7; count >= 4; count--)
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
                }
            }
            finally
            {
                ScotomaSaveSystem.SetCustomDirectoryForTesting(null);
            }
        }
    }
}
