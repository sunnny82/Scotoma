using System.Collections.Generic;
using Scotoma.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Scotoma.UI
{
    public sealed partial class PauseAndOptionsUI
    {
        private const float EndingCreditsOpeningHold = 2.6f;
        private const float EndingCreditsScrollSpeed = 54f;

        private GameObject endingCreditsPanel;
        private ScrollRect endingCreditsScroll;
        private Text endingCreditsEyebrow;
        private Text endingCreditsTitle;
        private Text endingCreditsSubtitle;
        private Text endingCreditsCreatorsHeading;
        private Text endingCreditsCreators;
        private Text endingCreditsAssetsHeading;
        private Text endingCreditsAssets;
        private Text endingCreditsContributors;
        private Text endingCreditsAudioHeading;
        private Text endingCreditsAudio;
        private Text endingCreditsThanks;
        private Text endingCreditsClosingStamp;
        private Button endingCreditsDetailsButton;
        private Button endingCreditsSkipButton;
        private Text endingCreditsSkipLabel;
        private Text endingCreditsDetailsLabel;
        private Text victoryCreditsLabel;
        private OverlayMode creditsReturnMode = OverlayMode.PauseMain;
        private int endingCreditsOpenedFrame;
        private float endingCreditsHoldRemaining;

        // 메인화면 / 일시정지 / 엔딩 상세 크레딧 패널 참조
        private Text creditsEyebrowText;
        private Text creditsHeaderTitleText;
        private Text creditsHeroTitleText;
        private Text creditsHeroSubtitleText;
        private Text creditsHeroRoleText;
        private Text creditsHeroTeamText;
        private Text creditsFooterNoticeText;
        private Text creditsBackButtonLabel;
        private readonly List<Text> creditsSerifBoldTexts = new List<Text>(16);
        private readonly List<Text> creditsSerifRegularTexts = new List<Text>(32);
        private readonly List<Text> creditsSansTexts = new List<Text>(48);

        internal void ShowEndingCredits()
        {
            if (mode == OverlayMode.EndingCredits || mode == OverlayMode.VictoryEnding) return;

            PrepareEndingOverlay();
            RefreshCreditsTypographyAndLabels();
            SetOverlayMode(OverlayMode.EndingCredits);
            endingCreditsOpenedFrame = Time.frameCount;
            endingCreditsHoldRemaining = EndingCreditsOpeningHold;

            bool reduceMotion = ScotomaUserSettings.ReduceMotionSickness;
            endingCreditsScroll.vertical = reduceMotion;
            endingCreditsScroll.movementType = reduceMotion ? ScrollRect.MovementType.Clamped : ScrollRect.MovementType.Unrestricted;
            endingCreditsScroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(endingCreditsScroll.content);
            float start = reduceMotion ? 0f : -endingCreditsScroll.viewport.rect.height * .16f;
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
            if (position.y >= content.rect.height + 64f) FinishEndingCredits();
        }

        private void FinishEndingCredits()
        {
            if (mode == OverlayMode.EndingCredits) ShowEscapeEnding();
        }

        private void RefreshCreditsTypographyAndLabels()
        {
            Font serifBold = ScotomaUiTheme.GetDocumentFont(true);
            Font serifRegular = ScotomaUiTheme.GetDocumentFont(false);
            Font sansFont = ScotomaUiTheme.GetTerminalFont(false);

            ApplyCreditsFontList(creditsSerifBoldTexts, serifBold);
            ApplyCreditsFontList(creditsSerifRegularTexts, serifRegular);
            ApplyCreditsFontList(creditsSansTexts, sansFont);

            if (creditsEyebrowText != null)
            {
                creditsEyebrowText.text = ScotomaLocalization.Get("credits.eyebrow", "SCOTOMA  ·  ARCHIVE & ATTRIBUTION");
            }
            if (creditsHeaderTitleText != null)
            {
                creditsHeaderTitleText.text = ScotomaLocalization.Get("credits.title", "크레딧 및 라이선스");
            }
            if (creditsHeroTitleText != null)
            {
                creditsHeroTitleText.text = ScotomaLocalization.Get("ending_credits.title", "스코토마: 사각지대");
            }
            if (creditsHeroSubtitleText != null)
            {
                creditsHeroSubtitleText.text = ScotomaLocalization.Get("credits.subtitle", "3D 1인칭 시선 역학 심리 공포");
            }
            if (creditsHeroRoleText != null)
            {
                creditsHeroRoleText.text = ScotomaLocalization.Get("ending_credits.created_by", "제작  ·  DEVELOPMENT");
            }
            if (creditsHeroTeamText != null)
            {
                creditsHeroTeamText.text = ScotomaCreditsCatalog.TeamNames;
            }
            if (creditsFooterNoticeText != null)
            {
                creditsFooterNoticeText.text = ScotomaLocalization.Get("credits.notice_footer", "전체 라이선스 원문: THIRD_PARTY_NOTICES.txt");
            }
            if (creditsBackButtonLabel != null)
            {
                creditsBackButtonLabel.text = ScotomaLocalization.Get("credits.back", "돌아가기  [ESC]");
            }

            RefreshEndingCreditsLabels();
        }

        private void RefreshEndingCreditsLabels()
        {
            if (endingCreditsTitle == null) return;

            if (endingCreditsEyebrow != null)
            {
                endingCreditsEyebrow.text = ScotomaLocalization.Get("ending_credits.eyebrow", "CASE ARCHIVE  ·  SCOTOMA");
            }
            endingCreditsTitle.text = ScotomaLocalization.Get("ending_credits.title", "스코토마: 사각지대");
            if (endingCreditsSubtitle != null)
            {
                endingCreditsSubtitle.text = ScotomaLocalization.Get("ending_credits.subtitle", "BLIND ANGLE");
            }
            if (endingCreditsCreatorsHeading != null)
            {
                endingCreditsCreatorsHeading.text = ScotomaLocalization.Get("ending_credits.created_by", "제작  ·  DEVELOPMENT");
            }
            endingCreditsCreators.text = ScotomaCreditsCatalog.TeamNames;
            endingCreditsAssetsHeading.text = ScotomaLocalization.Get("ending_credits.assets_title", "3D 모델 · 환경");
            endingCreditsAssets.text = ScotomaLocalization.Get("ending_credits.assets_lines",
                "EC 135  —  GRIP420\n환경 · 재질  —  Poly Haven · ambientCG\n병원 · 시설  —  DNK_DEV · RetroStyle Games");
            if (endingCreditsContributors != null)
            {
                endingCreditsContributors.text = ScotomaCreditsCatalog.EndingContributorsLine;
            }
            endingCreditsAudioHeading.text = ScotomaLocalization.Get("ending_credits.audio_title", "음악 · 효과음 · 글꼴");
            endingCreditsAudio.text = ScotomaLocalization.Get("ending_credits.audio_lines",
                "배경음악  —  AI 생성 오리지널 BGM 3곡\n효과음  —  Freesound · OpenGameArt 제작자\n글꼴  —  Gowun Batang · IBM Plex Sans KR · Noto Sans");
            if (endingCreditsThanks != null)
            {
                endingCreditsThanks.text = ScotomaLocalization.Get("ending_credits.thanks", "플레이해 주셔서 감사합니다");
            }
            if (endingCreditsClosingStamp != null)
            {
                endingCreditsClosingStamp.text = ScotomaLocalization.Get("ending_credits.closing_stamp", "—  RECORD ARCHIVED  —");
            }
            if (endingCreditsDetailsLabel != null)
            {
                endingCreditsDetailsLabel.text = ScotomaLocalization.Get("ending_credits.details", "상세 크레딧 · 라이선스");
            }
            if (endingCreditsSkipLabel != null)
            {
                endingCreditsSkipLabel.text = ScotomaLocalization.Get("ending_credits.skip", "결과 화면으로  [Esc]");
            }
        }

        private GameObject BuildCreditsPanel(Transform parent, Font useDisplay, Font useBody)
        {
            GameObject sheet = CreateDarkroomSheet(parent, "CreditsCard", 920.0f, 760.0f, ScotomaUiTheme.PaleTungsten, 48, 48, 34, 26, true);

            // 상단 임상 아카이브 헤더
            creditsEyebrowText = CreateCreditsText(
                sheet.transform, "CredEyebrow", "SCOTOMA  ·  ARCHIVE & ATTRIBUTION",
                12, ScotomaUiTheme.AshInk, TextAnchor.MiddleLeft, false, false, 1.15f);
            creditsHeaderTitleText = CreateCreditsText(
                sheet.transform, "CredTitle", "크레딧 및 라이선스",
                32, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, true, true, 1.18f);
            CreateDivider(sheet.transform, ScotomaUiTheme.HairlineRuleStrong);

            // 스크롤 본문: 고운바탕 세리프(제목·작품명) + 임상 산세리프(메타·URL·라이선스) 페어링
            Transform scrollContent = CreateScrollableContainer(sheet.transform, "CreditsScroll", 536.0f, out creditsScrollRect);
            if (creditsScrollRect != null)
            {
                creditsScrollRect.scrollSensitivity = 38.0f;
                RectMask2D softMask = creditsScrollRect.viewport != null
                    ? creditsScrollRect.viewport.GetComponent<RectMask2D>()
                    : null;
                if (softMask != null)
                {
                    softMask.softness = new Vector2Int(0, 18);
                }
            }
            VerticalLayoutGroup contentLayout = scrollContent.GetComponent<VerticalLayoutGroup>();
            if (contentLayout != null)
            {
                contentLayout.padding = new RectOffset(6, 18, 12, 24);
                contentLayout.spacing = 6.0f;
            }

            // 1. 작품 & 제작진 하이라이트 블록
            creditsHeroTitleText = CreateCreditsText(
                scrollContent, "CreditsHeroTitle", "스코토마: 사각지대",
                26, ScotomaUiTheme.BoneIvory, TextAnchor.UpperLeft, true, true, 1.25f);
            creditsHeroSubtitleText = CreateCreditsText(
                scrollContent, "CreditsHeroSubtitle", "3D 1인칭 시선 역학 심리 공포",
                14, ScotomaUiTheme.AshInk, TextAnchor.UpperLeft, false, false, 1.25f);
            CreateSpacer(scrollContent, 8.0f);
            creditsHeroRoleText = CreateCreditsText(
                scrollContent, "CreditsHeroRole", "제작  ·  DEVELOPMENT",
                12, ScotomaUiTheme.AshInk, TextAnchor.UpperLeft, false, false, 1.15f);
            creditsHeroTeamText = CreateCreditsText(
                scrollContent, "CreditsHeroTeam", ScotomaCreditsCatalog.TeamNames,
                22, ScotomaUiTheme.PaleTungsten, TextAnchor.UpperLeft, true, true, 1.25f);

            // 2. 구조화된 라이선스·출처 섹션 (CC BY 4.0 / CC0·EULA / Audio / SIL OFL 1.1)
            ScotomaCreditsCatalog.CreditSection[] sections = ScotomaCreditsCatalog.Sections;
            for (int s = 0; s < sections.Length; s++)
            {
                ScotomaCreditsCatalog.CreditSection section = sections[s];
                CreateSpacer(scrollContent, 14.0f);
                CreateDivider(scrollContent, ScotomaUiTheme.HairlineRule);
                CreateSpacer(scrollContent, 8.0f);

                CreateCreditsText(
                    scrollContent, "CreditsSecTag_" + section.IndexTag,
                    section.IndexTag + "   //   " + section.Subtitle,
                    12, ScotomaUiTheme.CrimsonText, TextAnchor.UpperLeft, false, false, 1.2f);
                CreateCreditsText(
                    scrollContent, "CreditsSecTitle_" + section.IndexTag,
                    section.Heading,
                    19, ScotomaUiTheme.PaleTungsten, TextAnchor.UpperLeft, true, true, 1.25f);
                CreateSpacer(scrollContent, 4.0f);

                for (int i = 0; i < section.Entries.Length; i++)
                {
                    ScotomaCreditsCatalog.CreditEntry entry = section.Entries[i];
                    CreateCreditsText(
                        scrollContent, "CreditsEntryPrimary_" + section.IndexTag + "_" + i,
                        entry.Primary,
                        15, ScotomaUiTheme.BoneIvory, TextAnchor.UpperLeft, true, false, 1.32f);

                    if (!string.IsNullOrEmpty(entry.Secondary))
                    {
                        CreateIndentedCreditsText(
                            scrollContent, "CreditsEntryDetail_" + section.IndexTag + "_" + i,
                            entry.Secondary,
                            13, ScotomaUiTheme.AshInk, 14, 6, 1.38f);
                    }
                }

                if (!string.IsNullOrEmpty(section.LegalFootnote))
                {
                    CreateSpacer(scrollContent, 6.0f);
                    CreateIndentedCreditsText(
                        scrollContent, "CreditsLegal_" + section.IndexTag,
                        section.LegalFootnote,
                        12, ScotomaUiTheme.FadedInk, 10, 4, 1.38f);
                }
            }

            CreateDivider(sheet.transform, ScotomaUiTheme.HairlineRule);

            // 하단 푸터: 좌측 안내 문구 + 우측 돌아가기 버튼
            GameObject footerRow = CreateHorizontalRow(sheet.transform, "CreditsFooterRow", 44.0f);
            creditsFooterNoticeText = CreateCreditsText(
                footerRow.transform, "CreditsFooterNotice", "전체 라이선스 원문: THIRD_PARTY_NOTICES.txt",
                13, ScotomaUiTheme.AshInk, TextAnchor.MiddleLeft, false, false, 1.15f);
            LayoutElement noticeLe = creditsFooterNoticeText.gameObject.AddComponent<LayoutElement>();
            noticeLe.flexibleWidth = 1.0f;
            noticeLe.preferredHeight = 44.0f;

            creditsBackButton = CreateEditorialButton(
                footerRow.transform, "Btn_BackFromCredits", "돌아가기  [ESC]",
                44.0f, 17, TextAnchor.MiddleRight, false, true, CloseSubPanel, out creditsBackButtonLabel);
            LayoutElement backLe = creditsBackButton.GetComponent<LayoutElement>();
            if (backLe != null)
            {
                backLe.minWidth = 200.0f;
                backLe.preferredWidth = 220.0f;
                backLe.flexibleWidth = 0.0f;
            }

            return sheet;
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
            viewportRect.anchorMin = new Vector2(.14f, .14f);
            viewportRect.anchorMax = new Vector2(.86f, .90f);
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = Color.clear;
            viewport.GetComponent<RectMask2D>().softness = new Vector2Int(0, 72);

            var page = new GameObject("EndingCreditsRoll", typeof(RectTransform), typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            page.transform.SetParent(viewportRect, false);
            var pageRect = (RectTransform)page.transform;
            pageRect.anchorMin = new Vector2(0f, 1f);
            pageRect.anchorMax = new Vector2(1f, 1f);
            pageRect.pivot = new Vector2(.5f, 1f);
            pageRect.sizeDelta = Vector2.zero;
            var layout = page.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 36, 96);
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.UpperCenter;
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

            // 1. 시네마틱 오프닝 타이틀 블록 (중앙 정렬 고운바탕 세리프)
            endingCreditsEyebrow = CreateCreditsText(
                page.transform, "CreditEyebrow", "CASE ARCHIVE  ·  SCOTOMA",
                13, ScotomaUiTheme.AshInk, TextAnchor.MiddleCenter, false, false, 1.2f);
            endingCreditsTitle = CreateCreditsText(
                page.transform, "CreditTitle", "스코토마: 사각지대",
                52, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, true, true, 1.2f);
            endingCreditsSubtitle = CreateCreditsText(
                page.transform, "CreditSubtitle", "BLIND ANGLE",
                18, ScotomaUiTheme.PaleTungsten, TextAnchor.MiddleCenter, true, false, 1.2f);
            CreateSpacer(page.transform, 10f);
            CreateCenteredRule(page.transform, 160f, ScotomaUiTheme.ArterialCrimson);
            CreateSpacer(page.transform, 24f);

            // 2. 제작진
            endingCreditsCreatorsHeading = CreateCreditsText(
                page.transform, "CreditCreatorsHeading", "제작  ·  DEVELOPMENT",
                14, ScotomaUiTheme.AshInk, TextAnchor.MiddleCenter, false, false, 1.2f);
            endingCreditsCreators = CreateCreditsText(
                page.transform, "CreditNames", ScotomaCreditsCatalog.TeamNames,
                32, ScotomaUiTheme.PaleTungsten, TextAnchor.MiddleCenter, true, true, 1.3f);
            CreateSpacer(page.transform, 32f);
            CreateCenteredRule(page.transform, 110f, ScotomaUiTheme.HairlineRuleStrong);
            CreateSpacer(page.transform, 28f);

            // 3. 3D 모델 & 환경
            endingCreditsAssetsHeading = CreateCreditsText(
                page.transform, "CreditAssetsTitle", "3D 모델 · 환경",
                14, ScotomaUiTheme.AshInk, TextAnchor.MiddleCenter, false, false, 1.2f);
            endingCreditsAssets = CreateCreditsText(
                page.transform, "CreditAssets", "",
                21, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, true, false, 1.55f);
            CreateSpacer(page.transform, 10f);
            endingCreditsContributors = CreateCreditsText(
                page.transform, "CreditContributors", ScotomaCreditsCatalog.EndingContributorsLine,
                16, ScotomaUiTheme.AshInk, TextAnchor.MiddleCenter, false, false, 1.48f);
            CreateSpacer(page.transform, 32f);
            CreateCenteredRule(page.transform, 110f, ScotomaUiTheme.HairlineRule);
            CreateSpacer(page.transform, 28f);

            // 4. 음악 · 효과음 · 글꼴
            endingCreditsAudioHeading = CreateCreditsText(
                page.transform, "CreditAudioTitle", "음악 · 효과음 · 글꼴",
                14, ScotomaUiTheme.AshInk, TextAnchor.MiddleCenter, false, false, 1.2f);
            endingCreditsAudio = CreateCreditsText(
                page.transform, "CreditAudio", "",
                21, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, true, false, 1.55f);
            CreateSpacer(page.transform, 44f);

            // 5. 엔딩 여운 종결 블록
            CreateCenteredRule(page.transform, 120f, ScotomaUiTheme.HairlineRuleStrong);
            CreateSpacer(page.transform, 22f);
            endingCreditsThanks = CreateCreditsText(
                page.transform, "CreditThanks", "플레이해 주셔서 감사합니다",
                22, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, true, false, 1.35f);
            endingCreditsClosingStamp = CreateCreditsText(
                page.transform, "CreditClosingStamp", "—  RECORD ARCHIVED  —",
                13, ScotomaUiTheme.CrimsonText, TextAnchor.MiddleCenter, false, false, 1.2f);

            // 하단 고정 컨트롤 바 (스크롤 롤과 명확히 분리)
            GameObject bottomRuleObj = new GameObject("EndingCreditsFooterRule", typeof(RectTransform), typeof(Image));
            bottomRuleObj.transform.SetParent(rect, false);
            RectTransform bottomRuleRt = (RectTransform)bottomRuleObj.transform;
            bottomRuleRt.anchorMin = new Vector2(.08f, .115f);
            bottomRuleRt.anchorMax = new Vector2(.92f, .115f);
            bottomRuleRt.pivot = new Vector2(.5f, .5f);
            bottomRuleRt.sizeDelta = new Vector2(0f, 1f);
            Image bottomRuleImg = bottomRuleObj.GetComponent<Image>();
            bottomRuleImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            bottomRuleImg.color = ScotomaUiTheme.HairlineRule;
            bottomRuleImg.raycastTarget = false;

            endingCreditsDetailsButton = CreateEditorialButton(rect, "EndingCreditsDetails", "상세 크레딧 · 라이선스", 44f, 17,
                TextAnchor.MiddleLeft, false, true, OpenCreditsTab, out endingCreditsDetailsLabel);
            var detailsRect = (RectTransform)endingCreditsDetailsButton.transform;
            detailsRect.anchorMin = detailsRect.anchorMax = new Vector2(.08f, .065f);
            detailsRect.pivot = new Vector2(0f, .5f);
            detailsRect.sizeDelta = new Vector2(310f, 44f);
            detailsRect.anchoredPosition = Vector2.zero;

            endingCreditsSkipButton = CreateEditorialButton(rect, "EndingCreditsSkip", "결과 화면으로  [Esc]", 44f, 18,
                TextAnchor.MiddleRight, false, true, FinishEndingCredits, out endingCreditsSkipLabel);
            var skipRect = (RectTransform)endingCreditsSkipButton.transform;
            skipRect.anchorMin = skipRect.anchorMax = new Vector2(.92f, .065f);
            skipRect.pivot = new Vector2(1f, .5f);
            skipRect.sizeDelta = new Vector2(310f, 44f);
            skipRect.anchoredPosition = Vector2.zero;

            endingCreditsDetailsButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnRight = endingCreditsSkipButton,
                selectOnDown = endingCreditsSkipButton
            };
            endingCreditsSkipButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = endingCreditsDetailsButton,
                selectOnUp = endingCreditsDetailsButton
            };

            root.SetActive(false);
            return root;
        }

        private Text CreateCreditsText(
            Transform parent,
            string name,
            string value,
            int fontSize,
            Color color,
            TextAnchor alignment,
            bool useSerif,
            bool bold,
            float lineSpacing)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = useSerif ? ScotomaUiTheme.GetDocumentFont(bold) : ScotomaUiTheme.GetTerminalFont(bold);
            text.fontSize = fontSize;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.text = value;
            text.alignment = alignment;
            text.lineSpacing = lineSpacing;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;

            if (useSerif)
            {
                if (bold) creditsSerifBoldTexts.Add(text);
                else creditsSerifRegularTexts.Add(text);
            }
            else
            {
                creditsSansTexts.Add(text);
            }

            return text;
        }

        private void CreateIndentedCreditsText(
            Transform parent,
            string name,
            string value,
            int fontSize,
            Color color,
            int leftIndent,
            int bottomPad,
            float lineSpacing)
        {
            GameObject wrap = new GameObject(name + "_Wrap", typeof(RectTransform));
            wrap.transform.SetParent(parent, false);
            VerticalLayoutGroup vlg = wrap.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(leftIndent, 4, 0, bottomPad);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            CreateCreditsText(wrap.transform, name, value, fontSize, color, TextAnchor.UpperLeft, false, false, lineSpacing);
        }

        private static void CreateCenteredRule(Transform parent, float width, Color color)
        {
            GameObject wrap = new GameObject("CenteredRuleWrap", typeof(RectTransform));
            wrap.transform.SetParent(parent, false);
            LayoutElement le = wrap.AddComponent<LayoutElement>();
            le.minHeight = 2f;
            le.preferredHeight = 2f;
            le.flexibleHeight = 0f;

            GameObject rule = new GameObject("CenteredRule", typeof(RectTransform), typeof(Image));
            rule.transform.SetParent(wrap.transform, false);
            RectTransform rt = (RectTransform)rule.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, 1f);
            rt.anchoredPosition = Vector2.zero;

            Image img = rule.GetComponent<Image>();
            img.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            img.color = color;
            img.raycastTarget = false;
        }

        private static void ApplyCreditsFontList(List<Text> list, Font font)
        {
            if (font == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) list[i].font = font;
            }
        }
    }
}
