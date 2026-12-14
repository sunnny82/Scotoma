using Scotoma.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Scotoma.UI
{
    public sealed partial class PauseAndOptionsUI
    {
        private const float EndingCreditsOpeningHold = 3f;
        private const float EndingCreditsScrollSpeed = 72f;

        private GameObject endingCreditsPanel;
        private ScrollRect endingCreditsScroll;
        private TMP_Text endingCreditsTitle;
        private TMP_Text endingCreditsCreators;
        private TMP_Text endingCreditsAssetsHeading;
        private TMP_Text endingCreditsAssets;
        private TMP_Text endingCreditsAudioHeading;
        private TMP_Text endingCreditsAudio;
        private Button endingCreditsSkipButton;
        private Text endingCreditsSkipLabel;
        private Text endingCreditsDetailsLabel;
        private Text victoryCreditsLabel;
        private OverlayMode creditsReturnMode = OverlayMode.PauseMain;
        private int endingCreditsOpenedFrame;
        private float endingCreditsHoldRemaining;

        internal void ShowEndingCredits()
        {
            if (mode == OverlayMode.EndingCredits || mode == OverlayMode.VictoryEnding) return;

            PrepareEndingOverlay();
            RefreshEndingCreditsLabels();
            SetOverlayMode(OverlayMode.EndingCredits);
            endingCreditsOpenedFrame = Time.frameCount;
            endingCreditsHoldRemaining = EndingCreditsOpeningHold;

            bool reduceMotion = ScotomaUserSettings.ReduceMotionSickness;
            endingCreditsScroll.vertical = reduceMotion;
            endingCreditsScroll.movementType = reduceMotion ? ScrollRect.MovementType.Clamped : ScrollRect.MovementType.Unrestricted;
            endingCreditsScroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(endingCreditsScroll.content);
            float start = reduceMotion ? 0f : -endingCreditsScroll.viewport.rect.height * .26f;
            endingCreditsScroll.content.anchoredPosition = new Vector2(0f, start);
        }

        private void UpdateEndingCredits()
        {
            if (Time.frameCount <= endingCreditsOpenedFrame) return;
            if (ScotomaInput.UiCancelPressedThisFrame())
            {
                FinishEndingCredits();
                return;
            }

            if (endingCreditsScroll.vertical) return;
            if (endingCreditsHoldRemaining > 0f)
            {
                endingCreditsHoldRemaining -= Time.unscaledDeltaTime;
                return;
            }

            RectTransform content = endingCreditsScroll.content;
            Vector2 position = content.anchoredPosition;
            position.y += EndingCreditsScrollSpeed * Time.unscaledDeltaTime;
            content.anchoredPosition = position;
            if (position.y >= content.rect.height) FinishEndingCredits();
        }

        private void FinishEndingCredits()
        {
            if (mode == OverlayMode.EndingCredits) ShowEscapeEnding();
        }

        private void RefreshEndingCreditsLabels()
        {
            if (endingCreditsTitle == null) return;

            endingCreditsTitle.text = ScotomaLocalization.Get("ending_credits.title", "스코토마: 사각지대");
            endingCreditsCreators.text = ScotomaLocalization.Get("ending_credits.created_by", "제작") + "\n" +
                ScotomaCreditsCatalog.TeamNames;
            endingCreditsDetailsLabel.text = ScotomaLocalization.Get("ending_credits.details", "상세 크레딧");
            endingCreditsAssetsHeading.text = ScotomaLocalization.Get("ending_credits.assets_title", "3D 모델 · 환경");
            endingCreditsAssets.text = ScotomaLocalization.Get("ending_credits.assets_lines",
                "EC 135 · GRIP420\n환경 모델·재질 · Poly Haven, ambientCG\n병원·시설 · DNK_DEV, RetroStyle Games") +
                "\n\nlionclaw0612 · Naked Singularity Studio · stfuaahil\nGunnar Correa · HippoStance · Tytan · Mik Santos\n" +
                "lhaegy.fu · Just8 · Dumokan Art · franciscomedina77";
            endingCreditsAudioHeading.text = ScotomaLocalization.Get("ending_credits.audio_title", "음악 · 효과음 · 글꼴");
            endingCreditsAudio.text = ScotomaLocalization.Get("ending_credits.audio_lines",
                "배경음악 · AI 생성 BGM 3곡\n효과음 · Freesound, OpenGameArt 제작자\nNoto Sans, IBM Plex Sans KR, Gowun Batang");
            endingCreditsSkipLabel.text = ScotomaLocalization.Get("ending_credits.skip", "결과 화면으로  [Esc]");
        }

        private GameObject BuildEndingCreditsPanel(Transform parent)
        {
            var root = new GameObject("EndingCredits", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Color background = ScotomaUiTheme.VoidUmberBlack;
            background.a = 1f;
            root.GetComponent<Image>().color = background;

            var viewport = new GameObject("EndingCreditsViewport", typeof(RectTransform), typeof(Image),
                typeof(RectMask2D), typeof(ScrollRect));
            viewport.transform.SetParent(rect, false);
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.anchorMin = new Vector2(.18f, .15f);
            viewportRect.anchorMax = new Vector2(.82f, .90f);
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = Color.clear;
            viewport.GetComponent<RectMask2D>().softness = new Vector2Int(0, 36);

            var page = new GameObject("EndingCreditsRoll", typeof(RectTransform), typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            page.transform.SetParent(viewportRect, false);
            var pageRect = (RectTransform)page.transform;
            pageRect.anchorMin = new Vector2(0f, 1f);
            pageRect.anchorMax = new Vector2(1f, 1f);
            pageRect.pivot = new Vector2(.5f, 1f);
            pageRect.sizeDelta = Vector2.zero;
            var layout = page.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 22, 65);
            layout.spacing = 22f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            page.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            endingCreditsScroll = viewport.GetComponent<ScrollRect>();
            endingCreditsScroll.viewport = viewportRect;
            endingCreditsScroll.content = pageRect;
            endingCreditsScroll.horizontal = false;
            endingCreditsScroll.inertia = false;
            endingCreditsScroll.scrollSensitivity = 42f;

            endingCreditsTitle = CreateEndingCreditsText(page.transform, "CreditTitle", 52f, ScotomaUiTheme.BoneIvory);
            endingCreditsTitle.characterSpacing = 3f;
            CreateDivider(page.transform, ScotomaUiTheme.HairlineRuleStrong);
            endingCreditsCreators = CreateEndingCreditsText(page.transform, "CreditNames", 32f, ScotomaUiTheme.PaleTungsten);
            Button details = CreateEditorialButton(page.transform, "EndingCreditsDetails", "상세 크레딧", 46f, 21,
                TextAnchor.MiddleLeft, false, false, OpenCreditsTab, out endingCreditsDetailsLabel);
            CreateDivider(page.transform, ScotomaUiTheme.HairlineRule);
            endingCreditsAssetsHeading = CreateEndingCreditsText(page.transform, "CreditAssetsTitle", 33f, ScotomaUiTheme.BoneIvory);
            endingCreditsAssets = CreateEndingCreditsText(page.transform, "CreditAssets", 25f, ScotomaUiTheme.PaleTungsten);
            endingCreditsAudioHeading = CreateEndingCreditsText(page.transform, "CreditAudioTitle", 33f, ScotomaUiTheme.BoneIvory);
            endingCreditsAudio = CreateEndingCreditsText(page.transform, "CreditAudio", 25f, ScotomaUiTheme.PaleTungsten);

            endingCreditsSkipButton = CreateEditorialButton(rect, "EndingCreditsSkip", "결과 화면으로  [Esc]", 44f, 19,
                TextAnchor.MiddleRight, false, false, FinishEndingCredits, out endingCreditsSkipLabel);
            var skipRect = (RectTransform)endingCreditsSkipButton.transform;
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(.94f, .085f);
            skipRect.pivot = new Vector2(1f, .5f);
            skipRect.sizeDelta = new Vector2(330f, 44f);
            skipRect.anchoredPosition = Vector2.zero;
            endingCreditsSkipButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = details };
            details.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = endingCreditsSkipButton };

            root.SetActive(false);
            return root;
        }

        private static TMP_Text CreateEndingCreditsText(Transform parent, string name, float fontSize, Color color)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(parent, false);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = ScotomaUiTheme.GetTmpTerminalFont();
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.lineSpacing = 12f;
            text.color = color;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }
    }
}
