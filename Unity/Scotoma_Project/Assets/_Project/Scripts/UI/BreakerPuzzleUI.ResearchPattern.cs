using System;
using Scotoma.Core;
using Scotoma.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace Scotoma.UI
{
    public sealed partial class BreakerPuzzleUI
    {
        private Text patternTitle;
        private Text patternInstructions;
        private Text patternSeedLabel;
        private Text patternLayoutLabel;
        private Text patternFooter;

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
                keypadEnclosure.anchoredPosition = active ? new Vector2(320f, 0f) : Vector2.zero;
            if (keypadClearLabel != null) keypadClearLabel.text = active ? "* CLR" : "CLR";
            if (keypadBackLabel != null) keypadBackLabel.text = active ? "# DEL" : "DEL";

            if (!active) return;
            patternTitle.text = ScotomaLocalization.Get("research_pattern.title", "키패드 이동 인증");
            patternInstructions.text = ScotomaLocalization.Get("research_pattern.instructions",
                "기준 번호의 각 숫자에서 시작해 동일한 화살표를 왼쪽부터 차례로 따라가십시오.");
            patternSeedLabel.text = ScotomaLocalization.Get("research_pattern.seed", "기준 번호") + "  " + Floor2PatternPassword.Seed;
            patternLayoutLabel.text = ScotomaLocalization.Get("research_pattern.layout", "키패드 배열");
            patternFooter.text = ScotomaLocalization.Get("research_pattern.footer",
                "중간에 *와 #을 지나갈 수 있습니다.\n마지막에 도착한 숫자 4개를 순서대로 입력하십시오.");
        }

        private void BuildPatternHintPanel()
        {
            Font bold = ScotomaUiTheme.GetTerminalFont(true);
            Font body = ScotomaUiTheme.GetTerminalFont(false);
            RectTransform surround = KeypadRect(keypadBackdrop.transform, "PatternHint_Enclosure",
                new Vector2(-300f, 0f), new Vector2(646f, 690f));
            surround.gameObject.AddComponent<Image>().color = new Color(.29f,.33f,.34f,1f);
            RectTransform panel = KeypadRect(surround, "PatternHint_Panel", Vector2.zero, new Vector2(634f,678f));
            panel.gameObject.AddComponent<Image>().color = new Color(.08f,.10f,.11f,1f);
            patternHintPanel = surround.gameObject;
            patternTitle = KeypadText(panel, "PatternTitle", "", bold, 31, ScotomaUiTheme.BoneWhiteText,
                new Vector2(0,297), new Vector2(590,51));
            patternInstructions = KeypadText(panel, "PatternInstructions", "", body, 20, ScotomaUiTheme.MutedAshText,
                new Vector2(0,230), new Vector2(580,75));
            patternSeedLabel = KeypadText(panel, "PatternSeed", "", bold, 37, ScotomaUiTheme.OxidizedTeal,
                new Vector2(0,155), new Vector2(570,53));
            var arrowFrame = KeypadRect(panel, "PatternArrowFrame", new Vector2(0,91), new Vector2(574,62));
            arrowFrame.gameObject.AddComponent<Image>().color = new Color(.015f,.045f,.041f,1f);
            KeypadText(arrowFrame, "PatternArrows", Floor2PatternPassword.ArrowSequence, bold, 33,
                ScotomaUiTheme.OxidizedTeal, Vector2.zero, new Vector2(558,58));
            patternLayoutLabel = KeypadText(panel, "PatternLayoutTitle", "", body, 20, ScotomaUiTheme.MutedAshText,
                new Vector2(0,31), new Vector2(520,34));

            for (int i = 0; i < Floor2PatternPassword.Layout.Length; i++)
            {
                var square = KeypadRect(panel, "PatternReference_" + i, new Vector2((i%3-1)*84f,-24f-i/3*57f),
                    new Vector2(76f,51f));
                square.gameObject.AddComponent<Image>().color = new Color(.17f,.20f,.21f,1f);
                KeypadText(square, "Key", Floor2PatternPassword.Layout[i].ToString(), bold, 29,
                    ScotomaUiTheme.BoneWhiteText, Vector2.zero, new Vector2(72,49));
            }
            patternFooter = KeypadText(panel, "PatternFooter", "", body, 18, ScotomaUiTheme.MutedAshText,
                new Vector2(0,-274), new Vector2(590,82));
            patternHintPanel.SetActive(false);
        }
    }
}
