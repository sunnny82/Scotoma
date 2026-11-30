using System;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Scotoma.UI
{
    // Reuse the breaker puzzle's modal ownership: movement, pause, interaction,
    // inventory and BGM guards already honor BreakerPuzzleUI.IsOpen.
    public sealed partial class BreakerPuzzleUI
    {
        private bool keypadMode;
        private bool patternMode;
        private RectTransform keypadEnclosure;
        private GameObject patternHintPanel;
        private Text keypadClearLabel;
        private Text keypadBackLabel;
        private GameObject keypadBackdrop;
        private Text keypadHeader;
        private Text keypadStatus;
        private Text keypadDisplay;
        private Text keypadSubmitLabel;
        private Button keypadFirstButton;
        private string keypadInput = string.Empty;
        private string keypadExpected;
        private Action keypadAccepted;
        private Vector3 keypadWorldPosition;

        public bool IsResearchKeypadOpen => keypadMode && isOpen;

        public void OpenResearchKeypad(string expectedCode, Vector3 worldPosition, Action accepted)
        {
            if (isOpen || string.IsNullOrEmpty(expectedCode) || expectedCode.Length != 4 ||
                PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || InventoryUI.IsOpen) return;

            EnsureEventSystemExists();
            if (keypadBackdrop == null) BuildResearchKeypad();
            if (backdropRoot != null) backdropRoot.SetActive(false);
            targetAlpha = 0f;

            ConfigurePatternView(false);
            keypadExpected = expectedCode;
            keypadAccepted = accepted;
            keypadWorldPosition = worldPosition;
            keypadInput = string.Empty;
            keypadHeader.text = ScotomaLocalization.Get("research_keypad.title", "연구실 출입 키패드");
            keypadSubmitLabel.text = ScotomaLocalization.Get("research_keypad.submit", "확인");
            ResetKeypadStatus();
            RefreshResearchKeypadDisplay();

            cachedPlayer = FindAnyObjectByType<PlayerController>();
            restorePlayerMoveOnClose = cachedPlayer == null || cachedPlayer.CanMove;
            if (cachedPlayer != null) cachedPlayer.CanMove = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            keypadMode = true;
            isOpen = true;
            openedFrame = Time.frameCount;
            keypadBackdrop.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(keypadFirstButton.gameObject);
        }

        private void UpdateResearchKeypad()
        {
            if (!isOpen || Time.frameCount <= openedFrame || PauseAndOptionsUI.IsOpen ||
                DocumentReaderUI.IsReading) return;
            if (ScotomaInput.SecondaryCancelPressedThisFrame())
            {
                CloseResearchKeypad(true);
                return;
            }
            int digit = ScotomaInput.ReadAccessKeypadDigitPressedThisFrame();
            if (digit >= 0) EnterKeypadDigit(digit);
            if (ScotomaInput.AccessKeypadBackspacePressedThisFrame()) EraseKeypadDigit();
            if (ScotomaInput.AccessKeypadSubmitPressedThisFrame())
            {
                // Prevent the UI module from also submitting the currently focused digit.
                EventSystem.current?.SetSelectedGameObject(null);
                SubmitResearchKeypad();
            }
        }

        private void EnterKeypadDigit(int digit)
        {
            if (!IsResearchKeypadOpen || keypadInput.Length >= keypadExpected.Length) return;
            keypadInput += (char)('0' + digit);
            ResetKeypadStatus();
            RefreshResearchKeypadDisplay();
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.BreakerToggle, 0.35f);
        }

        private void EraseKeypadDigit()
        {
            if (!IsResearchKeypadOpen || keypadInput.Length == 0) return;
            keypadInput = keypadInput.Substring(0, keypadInput.Length - 1);
            ResetKeypadStatus();
            RefreshResearchKeypadDisplay();
        }

        private void ClearKeypad()
        {
            if (!IsResearchKeypadOpen) return;
            keypadInput = string.Empty;
            ResetKeypadStatus();
            RefreshResearchKeypadDisplay();
        }

        private void SubmitResearchKeypad()
        {
            if (!IsResearchKeypadOpen) return;
            if (!string.Equals(keypadInput, keypadExpected, StringComparison.Ordinal))
            {
                keypadInput = string.Empty;
                RefreshResearchKeypadDisplay();
                keypadStatus.text = ScotomaLocalization.Get("research_keypad.denied", "접근 거부 — 비밀번호 불일치");
                keypadStatus.color = ScotomaUiTheme.DriedCrimson;
                ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, keypadWorldPosition, 0.65f, 12f);
                return;
            }

            Action accepted = keypadAccepted;
            CloseResearchKeypad(true);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, keypadWorldPosition, 0.75f, 12f);
            accepted?.Invoke();
        }

        private void CloseResearchKeypad(bool restoreGameplay)
        {
            ConfigurePatternView(false);
            keypadMode = false;
            isOpen = false;
            lastClosedFrame = Time.frameCount;
            keypadAccepted = null;
            keypadExpected = null;
            keypadInput = string.Empty;
            if (keypadBackdrop != null) keypadBackdrop.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(null);
            if (restoreGameplay) RestoreGameplayControl();
        }

        private void ResetKeypadStatus()
        {
            keypadStatus.text = patternMode
                ? ScotomaLocalization.Get("research_pattern.hint", "이동 결과 4자리 입력")
                : ScotomaLocalization.Get("research_keypad.hint", "4자리 비밀번호 입력");
            keypadStatus.color = ScotomaUiTheme.MutedAshText;
        }

        private void RefreshResearchKeypadDisplay()
        {
            keypadDisplay.text = keypadInput.PadRight(4, '_');
        }

        private void BuildResearchKeypad()
        {
            Font titleFont = ScotomaUiTheme.GetTerminalFont(true);
            Font bodyFont = ScotomaUiTheme.GetTerminalFont(false);
            Color panelColor = new Color(.08f, .10f, .11f, 1f);
            Color buttonColor = new Color(.17f, .20f, .21f, 1f);

            RectTransform backdrop = KeypadRect(transform, "ResearchKeypad_Backdrop", Vector2.zero, Vector2.zero);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = Vector2.zero;
            backdrop.offsetMax = Vector2.zero;
            backdrop.gameObject.AddComponent<Image>().color = ScotomaUiTheme.VoidBackdrop;
            keypadBackdrop = backdrop.gameObject;

            RectTransform bezel = KeypadRect(backdrop, "ResearchKeypad_Enclosure", Vector2.zero, new Vector2(548f, 690f));
            keypadEnclosure = bezel;
            bezel.gameObject.AddComponent<Image>().color = new Color(.29f, .33f, .34f, 1f);
            RectTransform panel = KeypadRect(bezel, "ResearchKeypad_Panel", Vector2.zero, new Vector2(536f, 678f));
            panel.gameObject.AddComponent<Image>().color = panelColor;

            KeypadText(panel, "AccessStamp", "SCOTOMA // 2F-A1", titleFont, 18, ScotomaUiTheme.OxidizedTeal,
                new Vector2(0, 301), new Vector2(480, 32));
            keypadHeader = KeypadText(panel, "KeypadTitle", "", titleFont, 30, ScotomaUiTheme.BoneWhiteText,
                new Vector2(0, 264), new Vector2(490, 45));
            keypadStatus = KeypadText(panel, "KeypadStatus", "", bodyFont, 19, ScotomaUiTheme.MutedAshText,
                new Vector2(0, 218), new Vector2(490, 42));

            var screen = KeypadRect(panel, "KeypadDisplayFrame", new Vector2(0, 163), new Vector2(440, 68));
            screen.gameObject.AddComponent<Image>().color = new Color(.015f, .045f, .041f, 1f);
            keypadDisplay = KeypadText(screen, "KeypadDisplay", "", titleFont, 41, ScotomaUiTheme.OxidizedTeal,
                Vector2.zero, new Vector2(420, 64));

            for (int i = 0; i < 9; i++)
            {
                int number = i + 1;
                var button = KeypadButton(panel, "KeypadDigit_" + number, number.ToString(), bodyFont,
                    buttonColor, new Vector2((i % 3 - 1) * 146f, 76f - i / 3 * 78f),
                    new Vector2(132f, 66f), () => EnterKeypadDigit(number));
                if (i == 0) keypadFirstButton = button;
            }
            keypadClearLabel = KeypadButton(panel, "KeypadClear", "CLR", bodyFont, buttonColor, new Vector2(-146, -158),
                new Vector2(132, 66), ClearKeypad).GetComponentInChildren<Text>(true);
            KeypadButton(panel, "KeypadDigit_0", "0", bodyFont, buttonColor, new Vector2(0, -158),
                new Vector2(132, 66), () => EnterKeypadDigit(0));
            keypadBackLabel = KeypadButton(panel, "KeypadBack", "DEL", bodyFont, buttonColor, new Vector2(146, -158),
                new Vector2(132, 66), EraseKeypadDigit).GetComponentInChildren<Text>(true);

            var submit = KeypadButton(panel, "KeypadSubmit", "", titleFont, new Color(.19f, .36f, .32f, 1f),
                new Vector2(0, -241), new Vector2(424, 61), SubmitResearchKeypad);
            keypadSubmitLabel = submit.GetComponentInChildren<Text>(true);
            KeypadButton(panel, "KeypadClose", "[ESC]", bodyFont, buttonColor,
                new Vector2(0, -303), new Vector2(220, 39), () => CloseResearchKeypad(true));
            keypadBackdrop.SetActive(false);
        }

        private static RectTransform KeypadRect(Transform parent, string name, Vector2 anchoredPosition, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            return rect;
        }

        private static Text KeypadText(Transform parent, string name, string value, Font font, int fontSize,
            Color color, Vector2 position, Vector2 size)
        {
            var rect = KeypadRect(parent, name, position, size);
            var textComponent = rect.gameObject.AddComponent<Text>();
            textComponent.font = font;
            textComponent.fontSize = fontSize;
            textComponent.text = value;
            textComponent.alignment = TextAnchor.MiddleCenter;
            textComponent.color = color;
            textComponent.raycastTarget = false;
            return textComponent;
        }

        private static Button KeypadButton(Transform parent, string name, string label, Font font, Color color,
            Vector2 position, Vector2 size, Action pressed)
        {
            var rect = KeypadRect(parent, name, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var palette = button.colors;
            palette.highlightedColor = new Color(.8f,.9f,.89f,1f);
            palette.selectedColor = new Color(.65f,.82f,.8f,1f);
            palette.pressedColor = new Color(.55f,.68f,.66f,1f);
            button.colors = palette;
            KeypadText(rect, "Label", label, font, 27, ScotomaUiTheme.BoneWhiteText, Vector2.zero, size);
            button.onClick.AddListener(() => pressed());
            return button;
        }
    }
}
