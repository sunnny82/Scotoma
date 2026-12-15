using System;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Player;
using TMPro;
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
        private TMP_Text keypadClearLabel;
        private TMP_Text keypadBackLabel;
        private GameObject keypadBackdrop;
        private CanvasGroup keypadCanvasGroup;
        private TMP_Text keypadHeader;
        private TMP_Text keypadStatus;
        private TMP_Text keypadSubmitLabel;
        private TMP_Text keypadCloseLabel;
        private readonly TMP_Text[] keypadDigits = new TMP_Text[4];
        private readonly Image[] keypadDigitRules = new Image[4];
        private Image keypadPilot;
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
            keypadCloseLabel.text = ScotomaLocalization.Get("research_keypad.close", "닫기");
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
            keypadCanvasGroup.alpha = ScotomaUserSettings.ReduceMotionSickness ? 1f : 0f;
            keypadBackdrop.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(keypadFirstButton.gameObject);
        }

        private void UpdateResearchKeypad()
        {
            if (keypadCanvasGroup.alpha < 1f)
                keypadCanvasGroup.alpha = ScotomaUserSettings.ReduceMotionSickness ? 1f :
                    Mathf.MoveTowards(keypadCanvasGroup.alpha, 1f, Time.unscaledDeltaTime * 8f);

            if (!isOpen || Time.frameCount <= openedFrame || PauseAndOptionsUI.IsOpen ||
                DocumentReaderUI.IsReading) return;
            if (ScotomaInput.SecondaryCancelPressedThisFrame())
            {
                CloseResearchKeypad(true);
                return;
            }
            int digit = ScotomaInput.ReadAccessKeypadDigitPressedThisFrame();
            if (digit >= 0)
            {
                EventSystem.current?.SetSelectedGameObject(null);
                EnterKeypadDigit(digit);
            }
            if (ScotomaInput.AccessKeypadBackspacePressedThisFrame())
            {
                EventSystem.current?.SetSelectedGameObject(null);
                EraseKeypadDigit();
            }
            EventSystem eventSystem = EventSystem.current;
            if (ScotomaInput.AccessKeypadSubmitPressedThisFrame())
            {
                GameObject selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
                bool selectedNonSubmitButton = selected != null &&
                    (keypadSubmitLabel == null || !selected.transform.IsChildOf(keypadSubmitLabel.transform.parent));
                if (!selectedNonSubmitButton)
                {
                    eventSystem?.SetSelectedGameObject(null);
                    SubmitResearchKeypad();
                }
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
                keypadStatus.color = ScotomaUiTheme.CrimsonText;
                keypadPilot.color = ScotomaUiTheme.CrimsonText;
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
                ? string.Empty
                : ScotomaLocalization.Get("research_keypad.hint", "4자리 비밀번호 입력");
            keypadStatus.color = ScotomaUiTheme.BoneIvory;
            keypadPilot.color = ScotomaUiTheme.ClinicalOchre;
        }

        private void RefreshResearchKeypadDisplay()
        {
            for (int i = 0; i < keypadDigits.Length; i++)
            {
                TMP_Text digit = keypadDigits[i];
                if (i < keypadInput.Length) digit.SetText("{0}", keypadInput[i] - '0');
                else digit.text = string.Empty;

                keypadDigitRules[i].color = i == keypadInput.Length
                    ? ScotomaUiTheme.PaleTungsten
                    : ScotomaUiTheme.HairlineRuleStrong;
            }
        }

        private void BuildResearchKeypad()
        {
            RectTransform backdrop = KeypadRect(transform, "ResearchKeypad_Backdrop", Vector2.zero, Vector2.zero);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = Vector2.zero;
            backdrop.offsetMax = Vector2.zero;
            Image scrim = backdrop.gameObject.AddComponent<Image>();
            scrim.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
            scrim.color = ScotomaUiTheme.VoidUmberBlack;
            keypadCanvasGroup = backdrop.gameObject.AddComponent<CanvasGroup>();
            keypadBackdrop = backdrop.gameObject;

            keypadEnclosure = KeypadRect(backdrop, "ResearchKeypad_Enclosure", Vector2.zero, new Vector2(440, 620));
            RectTransform panel = keypadEnclosure;
            Image surface = panel.gameObject.AddComponent<Image>();
            surface.sprite = ScotomaUiTheme.GetIndustrialPanelSprite();
            surface.type = Image.Type.Sliced;
            surface.raycastTarget = false;

            keypadHeader = KeypadText(panel, "KeypadTitle", "", 29, ScotomaUiTheme.BoneIvory,
                new Vector2(0, 255), new Vector2(352, 44), TextAlignmentOptions.MidlineLeft);
            keypadHeader.characterSpacing = 6f;
            KeypadMark(panel, "NameplateRule", new Vector2(0, 223), new Vector2(352, 1), ScotomaUiTheme.HairlineRuleStrong);
            keypadPilot = KeypadMark(panel, "StatusLamp", new Vector2(-170, 194), new Vector2(8, 8), ScotomaUiTheme.ClinicalOchre);
            keypadStatus = KeypadText(panel, "KeypadStatus", "", 21, ScotomaUiTheme.BoneIvory,
                new Vector2(12, 194), new Vector2(328, 36), TextAlignmentOptions.MidlineLeft);

            RectTransform display = KeypadRect(panel, "KeypadDisplay", new Vector2(0, 132), new Vector2(352, 76));
            Image glass = display.gameObject.AddComponent<Image>();
            glass.color = ScotomaUiTheme.VoidUmberBlack;
            glass.raycastTarget = false;
            for (int i = 0; i < keypadDigits.Length; i++)
            {
                float x = (i - 1.5f) * 72f;
                keypadDigits[i] = KeypadText(display, "Digit_" + i, "", 40, ScotomaUiTheme.PaleTungsten,
                    new Vector2(x, 5), new Vector2(58, 48));
                keypadDigitRules[i] = KeypadMark(display, "DigitRule_" + i, new Vector2(x, -24),
                    new Vector2(40, 2), ScotomaUiTheme.HairlineRuleStrong);
            }

            var keySize = new Vector2(116, 52);
            for (int i = 0; i < 9; i++)
            {
                int number = i + 1;
                var button = KeypadButton(panel, "KeypadDigit_" + number, number.ToString(),
                    new Vector2((i % 3 - 1) * keySize.x, 56f - i / 3 * keySize.y), keySize,
                    () => EnterKeypadDigit(number), 30);
                if (i == 0) keypadFirstButton = button;
            }
            keypadClearLabel = KeypadButton(panel, "KeypadClear", "", new Vector2(-116, -100), keySize,
                ClearKeypad, 19).GetComponentInChildren<TMP_Text>(true);
            keypadClearLabel.enableAutoSizing = true;
            keypadClearLabel.fontSizeMin = 13f;
            keypadClearLabel.fontSizeMax = 19f;
            KeypadButton(panel, "KeypadDigit_0", "0", new Vector2(0, -100), keySize, () => EnterKeypadDigit(0), 30);
            keypadBackLabel = KeypadButton(panel, "KeypadBack", "", new Vector2(116, -100), keySize,
                EraseKeypadDigit, 19).GetComponentInChildren<TMP_Text>(true);
            keypadBackLabel.enableAutoSizing = true;
            keypadBackLabel.fontSizeMin = 13f;
            keypadBackLabel.fontSizeMax = 19f;

            for (int i = 0; i <= 4; i++)
                KeypadMark(panel, "KeyRowRule_" + i, new Vector2(0, 82f - i * keySize.y),
                    new Vector2(348, 1), ScotomaUiTheme.HairlineRule);
            for (int i = 0; i < 2; i++)
                KeypadMark(panel, "KeyColumnRule_" + i, new Vector2((i - 0.5f) * keySize.x, -22),
                    new Vector2(1, 208), ScotomaUiTheme.HairlineRule);

            keypadSubmitLabel = KeypadButton(panel, "KeypadSubmit", "", new Vector2(0, -180), new Vector2(348, 48),
                SubmitResearchKeypad, 24, primary: true).GetComponentInChildren<TMP_Text>(true);
            keypadCloseLabel = KeypadButton(panel, "KeypadClose", "", new Vector2(0, -248), new Vector2(220, 40),
                () => CloseResearchKeypad(true), 20).GetComponentInChildren<TMP_Text>(true);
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

        private static TMP_Text KeypadText(Transform parent, string name, string value, float fontSize,
            Color color, Vector2 position, Vector2 size, TextAlignmentOptions alignment = TextAlignmentOptions.Midline)
        {
            var rect = KeypadRect(parent, name, position, size);
            var textComponent = rect.gameObject.AddComponent<TextMeshProUGUI>();
            textComponent.font = ScotomaUiTheme.GetTmpTerminalFont();
            textComponent.fontSize = fontSize;
            textComponent.text = value;
            textComponent.alignment = alignment;
            textComponent.color = color;
            textComponent.textWrappingMode = TextWrappingModes.NoWrap;
            textComponent.richText = false;
            textComponent.raycastTarget = false;
            return textComponent;
        }

        private static Image KeypadMark(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var mark = KeypadRect(parent, name, position, size).gameObject.AddComponent<Image>();
            mark.color = color;
            mark.raycastTarget = false;
            return mark;
        }

        private static Button KeypadButton(Transform parent, string name, string label,
            Vector2 position, Vector2 size, Action pressed, float fontSize, bool primary = false)
        {
            var rect = KeypadRect(parent, name, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = primary ? ScotomaUiTheme.DarkroomSurface : Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var wash = KeypadMark(rect, "FocusWash", Vector2.zero, size, Color.clear);
            Color ink = primary ? ScotomaUiTheme.PaleTungsten : ScotomaUiTheme.BoneIvory;
            var text = KeypadText(rect, "Label", label, fontSize, ink, Vector2.zero, size);
            var underline = KeypadMark(rect, "FocusRule", new Vector2(0, -size.y * 0.5f + 3),
                new Vector2(size.x - 14, 2), Color.clear);
            rect.gameObject.AddComponent<ScotomaUiInteractiveRow>().Configure(text, underline, wash, ink,
                ScotomaUiTheme.PaleTungsten, ScotomaUiTheme.PaleTungsten, ScotomaUiTheme.PaleTungstenWash, 0f);
            button.onClick.AddListener(() => pressed());
            return button;
        }
    }
}
