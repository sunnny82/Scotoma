using System;
using Scotoma.Core;
using Scotoma.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Scotoma.UI
{
    public sealed partial class BreakerPuzzleUI
    {
        private TMP_Text patternTitle;
        private TMP_Text patternInstructions;
        private TMP_Text patternSeedLabel;
        private TMP_Text patternLayoutLabel;
        private TMP_Text patternFooter;

        public void OpenResearchPatternKeypad(Vector3 worldPosition, Action accepted)
        {
            if (isOpen) return;
            OpenResearchKeypad(Floor2PatternPassword.ExpectedCode, worldPosition, accepted);
            if (!IsResearchKeypadOpen) return;

            ConfigurePatternView(true);
            keypadHeader.text = ScotomaLocalization.Get("research_pattern.keypad_title", "설비실 인증");
            ResetKeypadStatus();
        }

        private void ConfigurePatternView(bool active)
        {
            patternMode = active;
            if (active && patternHintPanel == null) BuildPatternHintPanel();
            if (patternHintPanel != null) patternHintPanel.SetActive(active);
            if (keypadEnclosure != null)
                keypadEnclosure.anchoredPosition = active ? new Vector2(278f, 0f) : Vector2.zero;
            if (keypadClearLabel != null)
            {
                string clear = ScotomaLocalization.Get("research_keypad.clear", "지우기");
                string back = ScotomaLocalization.Get("research_keypad.back", "한 칸 삭제");
                keypadClearLabel.text = active ? "*  " + clear : clear;
                keypadBackLabel.text = active ? "#  " + back : back;
            }

            if (!active) return;
            patternTitle.text = ScotomaLocalization.Get("research_pattern.title", "키패드 이동 인증");
            patternInstructions.text = ScotomaLocalization.Get("research_pattern.instructions",
                "기준 번호의 각 숫자에서 시작해\n같은 화살표를 왼쪽부터 따라가세요.");
            patternSeedLabel.text = ScotomaLocalization.Get("research_pattern.seed", "기준 번호");
            patternLayoutLabel.text = ScotomaLocalization.Get("research_pattern.layout", "키패드 배열");
            patternFooter.text = ScotomaLocalization.Get("research_pattern.footer",
                "*와 #을 지나갈 수 있습니다.\n도착한 숫자 네 개를 순서대로 입력하세요.");
        }

        private void BuildPatternHintPanel()
        {
            RectTransform sheet = KeypadRect(keypadBackdrop.transform, "PatternHint_Enclosure",
                new Vector2(-232f, -8f), new Vector2(534f, 604f));
            Image paper = sheet.gameObject.AddComponent<Image>();
            paper.sprite = ScotomaUiTheme.GetAgedDossierPaperSprite();
            paper.raycastTarget = false;
            patternHintPanel = sheet.gameObject;

            Color ink = ScotomaUiTheme.PaperWarmInk;
            Color secondaryInk = ScotomaUiTheme.PaperMutedInk;
            Color rule = secondaryInk;
            rule.a = 0.45f;

            patternTitle = KeypadText(sheet, "PatternTitle", "", 29, ink,
                new Vector2(6, 246), new Vector2(426, 46), TextAlignmentOptions.MidlineLeft);
            patternTitle.characterSpacing = 6f;
            KeypadMark(sheet, "TitleRule", new Vector2(6, 214), new Vector2(426, 1), rule);
            patternSeedLabel = KeypadText(sheet, "PatternSeedLabel", "", 19, secondaryInk,
                new Vector2(-115, 183), new Vector2(184, 32), TextAlignmentOptions.MidlineLeft);
            TMP_Text seed = KeypadText(sheet, "PatternSeed", Floor2PatternPassword.Seed, 35, ink,
                new Vector2(109, 183), new Vector2(220, 56), TextAlignmentOptions.MidlineRight);
            seed.characterSpacing = 12f;
            TMP_Text arrows = KeypadText(sheet, "PatternArrows", Floor2PatternPassword.ArrowSequence, 33, ink,
                new Vector2(6, 127), new Vector2(426, 52), TextAlignmentOptions.MidlineLeft);
            arrows.characterSpacing = 4f;
            KeypadMark(sheet, "SequenceRule", new Vector2(6, 97), new Vector2(426, 1), rule);

            patternInstructions = KeypadText(sheet, "PatternInstructions", "", 21, ink,
                new Vector2(6, 55), new Vector2(426, 68), TextAlignmentOptions.MidlineLeft);
            patternLayoutLabel = KeypadText(sheet, "PatternLayoutTitle", "", 19, secondaryInk,
                new Vector2(6, -4), new Vector2(426, 30), TextAlignmentOptions.MidlineLeft);

            for (int i = 0; i < Floor2PatternPassword.Layout.Length; i++)
            {
                KeypadText(sheet, "PatternReference_" + i, Floor2PatternPassword.Layout[i].ToString(), 26, ink,
                    new Vector2((i % 3 - 1) * 82f + 6f, -52f - i / 3 * 43f), new Vector2(82, 43));
            }
            for (int i = 0; i <= 4; i++)
                KeypadMark(sheet, "LayoutRowRule_" + i, new Vector2(6, -30.5f - i * 43f), new Vector2(246, 1), rule);
            for (int i = 0; i < 2; i++)
                KeypadMark(sheet, "LayoutColumnRule_" + i, new Vector2((i - 0.5f) * 82f + 6f, -116.5f),
                    new Vector2(1, 172), rule);
            patternFooter = KeypadText(sheet, "PatternFooter", "", 19, ink,
                new Vector2(6, -247), new Vector2(426, 68), TextAlignmentOptions.MidlineLeft);
            patternHintPanel.SetActive(false);
        }
    }
}
