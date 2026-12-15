using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Scotoma.UI
{
    public sealed partial class BreakerPuzzleUI
    {
        private const string RescueCode = "...---...";
        private const float MorseDashThreshold = 0.30f;
        private const float MorseHoldBarSpan = 0.60f;

        private bool morseMode;
        private bool morseWaitForRelease;
        private bool morsePointerHeld;
        private float morsePressedAt;
        private float morseSuccessUntil;
        private int morseIndex;
        private GameObject morseBackdrop;
        private TMP_Text morseTitle;
        private TMP_Text morseInstructions;
        private TMP_Text morseStatus;
        private readonly Image[] morseMarks = new Image[RescueCode.Length];
        private Image morseHoldBar;
        private AudioSource morseTone;
        private AudioClip morseToneClip;

        internal void OpenRescueMorse()
        {
            if (isOpen || PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || InventoryUI.IsOpen) return;
            if (morseBackdrop == null) BuildRescueMorse();
            if (backdropRoot != null) backdropRoot.SetActive(false);
            targetAlpha = 0f;

            morseTitle.text = ScotomaLocalization.Get("rescue.radio_prompt", "비상 무전기");
            morseInstructions.text = ScotomaLocalization.Get("rescue.morse_controls",
                "스페이스바를 짧게 누르면 점, 길게 누르면 선  ·  Esc 닫기");
            morseIndex = 0;
            morsePressedAt = -1f;
            morseSuccessUntil = 0f;
            morsePointerHeld = false;
            morseWaitForRelease = ScotomaInput.IsRescueRadioKeyHeld();
            morseHoldBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 0f);
            SetMorseReadyStatus();
            RefreshMorseMarks();

            cachedPlayer = FindAnyObjectByType<PlayerController>();
            restorePlayerMoveOnClose = cachedPlayer != null && cachedPlayer.CanMove;
            if (cachedPlayer != null) cachedPlayer.CanMove = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EventSystem.current?.SetSelectedGameObject(null);
            morseMode = true;
            isOpen = true;
            openedFrame = Time.frameCount;
            morseBackdrop.SetActive(true);
        }

        private void UpdateRescueMorse()
        {
            if (Time.frameCount <= openedFrame) return;

            float now = Time.unscaledTime;
            if (ScotomaInput.SecondaryCancelPressedThisFrame() ||
                (morseSuccessUntil > 0f && now >= morseSuccessUntil))
            {
                CloseRescueMorse(true);
                return;
            }
            if (morseSuccessUntil > 0f) return;

            bool held = ScotomaInput.IsRescueRadioKeyHeld() || morsePointerHeld;
            if (!Application.isFocused || PauseAndOptionsUI.IsOpen || ScotomaInput.IsRebinding)
            {
                morseWaitForRelease = true;
                morsePressedAt = -1f;
                morseHoldBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 0f);
                SetMorseTone(false);
                return;
            }
            if (morseWaitForRelease)
            {
                if (!held) morseWaitForRelease = false;
                return;
            }

            if (held)
            {
                if (morsePressedAt < 0f) morsePressedAt = now;
                float length = now - morsePressedAt;
                morseHoldBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    360f * Mathf.Clamp01(length / MorseHoldBarSpan));
                morseHoldBar.color = length >= MorseDashThreshold ? ScotomaUiTheme.PaleTungsten : ScotomaUiTheme.ClinicalOchre;
            }
            else if (morsePressedAt >= 0f)
            {
                float length = now - morsePressedAt;
                morsePressedAt = -1f;
                morseHoldBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 0f);
                if (length >= 0.02f) EnterRescueMorsePulse(length >= MorseDashThreshold);
            }

            if (morseMode && morseSuccessUntil <= 0f) SetMorseTone(held);
        }

        private void EnterRescueMorsePulse(bool dash)
        {
            if (morseIndex >= RescueCode.Length) return;
            if (RescueCode[morseIndex] != (dash ? '-' : '.'))
            {
                // Repeat only the current letter so a slip does not discard earlier letters.
                morseIndex -= morseIndex % 3;
                morseStatus.text = ScotomaLocalization.Get("rescue.morse_retry", "신호 불일치 · 이 글자부터 다시");
                morseStatus.color = ScotomaUiTheme.ClinicalOchre;
                ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalDenied, 0.45f);
                RefreshMorseMarks();
                return;
            }

            morseIndex++;
            RefreshMorseMarks();
            SetMorseReadyStatus();
            if (morseIndex < RescueCode.Length) return;

            if (FloorTransitionManager.Instance?.TryRecordHelicopterRescueRequest() != true)
            {
                CloseRescueMorse(true);
                return;
            }

            morseSuccessUntil = Time.unscaledTime + 0.75f;
            morseTone.Stop();
            morseStatus.text = ScotomaLocalization.Get("rescue.morse_sent", "SOS 송신 완료");
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalGranted, 0.75f);
        }

        private void SetMorseReadyStatus()
        {
            morseStatus.text = ScotomaLocalization.Get("rescue.morse_ready", "구조 신호 입력 대기");
            morseStatus.color = ScotomaUiTheme.BoneIvory;
        }

        private void RefreshMorseMarks()
        {
            for (int i = 0; i < morseMarks.Length; i++)
                morseMarks[i].color = i < morseIndex ? ScotomaUiTheme.PaleTungsten :
                    i == morseIndex ? ScotomaUiTheme.ClinicalOchre : ScotomaUiTheme.HairlineRuleStrong;
        }

        private void SetMorseTone(bool held)
        {
            if (held && !morseTone.isPlaying)
            {
                morseTone.outputAudioMixerGroup = ScotomaAudioManager.Instance?.SfxMixerGroup;
                morseTone.volume = 0f;
                morseTone.Play();
            }
            float gain = ScotomaAudioManager.Instance != null ? ScotomaAudioManager.Instance.EffectiveSfxBusGain : 1f;
            morseTone.volume = Mathf.MoveTowards(morseTone.volume, held ? 0.12f * gain : 0f, Time.unscaledDeltaTime * 12f);
            if (!held && morseTone.volume <= 0f && morseTone.isPlaying) morseTone.Stop();
        }

        private void CloseRescueMorse(bool restoreGameplay)
        {
            bool sent = morseSuccessUntil > 0f;
            morseMode = false;
            morsePointerHeld = false;
            isOpen = false;
            lastClosedFrame = Time.frameCount;
            morseTone.Stop();
            morseBackdrop.SetActive(false);
            if (!restoreGameplay) return;
            RestoreGameplayControl();
            if (!sent) return;

            HUDController.Instance?.ShowMonologue(ScotomaLocalization.Get("rescue.call_sent",
                "치직거리는 잡음 너머로 응답이 왔어... 제발 닿았기를."), 4.2f);
        }

        private void BuildRescueMorse()
        {
            RectTransform backdrop = KeypadRect(transform, "RescueRadio_Backdrop", Vector2.zero, Vector2.zero);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            Image scrim = backdrop.gameObject.AddComponent<Image>();
            scrim.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
            scrim.color = ScotomaUiTheme.VoidUmberBlack;
            morseBackdrop = backdrop.gameObject;

            RectTransform panel = KeypadRect(backdrop, "RescueRadio_Panel", Vector2.zero, new Vector2(560, 352));
            Image surface = panel.gameObject.AddComponent<Image>();
            surface.sprite = ScotomaUiTheme.GetIndustrialPanelSprite();
            surface.type = Image.Type.Sliced;
            morseTitle = KeypadText(panel, "Title", "", 27, ScotomaUiTheme.BoneIvory,
                new Vector2(0, 129), new Vector2(470, 38), TextAlignmentOptions.MidlineLeft);
            KeypadMark(panel, "TitleRule", new Vector2(0, 103), new Vector2(470, 1), ScotomaUiTheme.HairlineRuleStrong);
            for (int i = 0; i < 3; i++)
                KeypadText(panel, "Letter_" + i, i == 1 ? "O" : "S", 28, ScotomaUiTheme.BoneIvory,
                    new Vector2((i - 1) * 140f, 64), new Vector2(96, 36));

            for (int i = 0; i < morseMarks.Length; i++)
            {
                float x = (i / 3 - 1) * 140f + (i % 3 - 1) * 28f;
                morseMarks[i] = KeypadMark(panel, "Morse_" + i, new Vector2(x, 28),
                    new Vector2(RescueCode[i] == '-' ? 21 : 7, 6), ScotomaUiTheme.HairlineRuleStrong);
            }

            KeypadMark(panel, "HoldTrack", new Vector2(0, -20), new Vector2(360, 4), ScotomaUiTheme.HairlineRuleStrong);
            morseHoldBar = KeypadMark(panel, "HoldDuration", new Vector2(-180, -20), new Vector2(0, 4), ScotomaUiTheme.ClinicalOchre);
            morseHoldBar.rectTransform.pivot = new Vector2(0, 0.5f);
            KeypadMark(panel, "DashThreshold", new Vector2(0, -20), new Vector2(1, 12), ScotomaUiTheme.PaleTungsten);
            RectTransform keyBtnRt = KeypadRect(panel, "MorseKeyButton", new Vector2(0, -92), new Vector2(216, 36));
            Image keyBtnImg = keyBtnRt.gameObject.AddComponent<Image>();
            keyBtnImg.color = ScotomaUiTheme.DarkroomSurface;
            EventTrigger keyTrigger = keyBtnRt.gameObject.AddComponent<EventTrigger>();
            var downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            downEntry.callback.AddListener(_ => { morsePointerHeld = true; });
            var upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            upEntry.callback.AddListener(_ => { morsePointerHeld = false; });
            var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ => { morsePointerHeld = false; });
            keyTrigger.triggers.Add(downEntry);
            keyTrigger.triggers.Add(upEntry);
            keyTrigger.triggers.Add(exitEntry);
            KeypadText(keyBtnRt, "Label", ScotomaLocalization.Get("rescue.morse_key_button", "송신 키 길게/짧게 누르기"), 15, ScotomaUiTheme.BoneIvory,
                Vector2.zero, new Vector2(204, 30));

            morseStatus = KeypadText(panel, "Status", "", 21, ScotomaUiTheme.BoneIvory,
                new Vector2(0, -54), new Vector2(480, 32));
            morseInstructions = KeypadText(panel, "Instructions", "", 15, ScotomaUiTheme.BoneIvory,
                new Vector2(0, -138), new Vector2(500, 32));

            morseTone = backdrop.gameObject.AddComponent<AudioSource>();
            morseTone.playOnAwake = false;
            morseTone.loop = true;
            morseToneClip = AudioClip.Create("RescueRadio_Morse", 1200, 1, 24000, false);
            var samples = new float[1200];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Sin(2f * Mathf.PI * 31f * i / samples.Length);
            morseToneClip.SetData(samples, 0);
            morseTone.clip = morseToneClip;
        }
    }
}
