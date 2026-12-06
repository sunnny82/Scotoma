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

            if (keypadPilot != null) keypadPilot.enabled = !active;
        }

        private void BuildPatternHintPanel()
        {
            RectTransform sheet = KeypadRect(keypadBackdrop.transform, "PatternHint_Enclosure",
                new Vector2(-232f, -8f), new Vector2(534f, 294f));
            Image paper = sheet.gameObject.AddComponent<Image>();
            paper.sprite = ScotomaUiTheme.GetAgedDossierPaperSprite();
            paper.raycastTarget = false;
            patternHintPanel = sheet.gameObject;

            Color ink = ScotomaUiTheme.PaperWarmInk;
            TMP_Text seed = KeypadText(sheet, "PatternSeed", Floor2PatternPassword.Seed, 43, ink,
                new Vector2(6, 40), new Vector2(426, 64));
            seed.characterSpacing = 12f;
            TMP_Text arrows = KeypadText(sheet, "PatternArrows", Floor2PatternPassword.ArrowSequence, 34, ink,
                new Vector2(6, -41), new Vector2(426, 56));
            arrows.characterSpacing = 4f;
            patternHintPanel.SetActive(false);
        }
    }
}
