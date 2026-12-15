using System.Globalization;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Scotoma.UI
{
    public sealed partial class BreakerPuzzleUI
    {
        private readonly int[] cctvMarks = { -1, -1 };
        private GameObject cctvBackdrop;
        private CanvasGroup cctvFade;
        private RawImage cctvPicture;
        private RectTransform cctvControls;
        private Button cctvFirst;
        private TMP_Text cctvTitle;
        private TMP_Text cctvFeedLabel;
        private TMP_Text cctvClock;
        private TMP_Text cctvSelected;
        private TMP_Text cctvStatus;
        private TMP_Text cctvFooter;
        private TMP_Text cctvBedButton;
        private TMP_Text cctvEastButton;
        private TMP_Text cctvReplayButton;
        private TMP_Text cctvSyncButton;
        private Floor2IsolationEncounter cctvEncounter;
        private float cctvTime;
        private float cctvRevealTime;
        private int cctvFeed;
        private int cctvShownTick;
        private bool cctvMode;
        private bool cctvPlaying;
        private bool cctvSolved;

        internal void OpenIsolationCctv(Floor2IsolationEncounter encounter)
        {
            if (isOpen || encounter == null || PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || InventoryUI.IsOpen) return;
            EnsureEventSystemExists();
            if (cctvBackdrop == null) BuildIsolationCctv();
            if (backdropRoot != null) backdropRoot.SetActive(false);
            targetAlpha = 0f;

            cctvEncounter = encounter;
            cctvMarks[0] = cctvMarks[1] = -1;
            cctvSolved = false;
            cctvRevealTime = 0f;
            cctvTitle.text = Floor2IsolationEncounter.L("cctv_title", "A9 감시 기록");
            cctvBedButton.text = Floor2IsolationEncounter.L("bed", "A7 침상");
            cctvEastButton.text = Floor2IsolationEncounter.L("east", "동쪽 복도");
            cctvReplayButton.text = Floor2IsolationEncounter.L("replay", "다시 보기");
            cctvSyncButton.text = Floor2IsolationEncounter.L("sync", "동기화 승인");
            cctvFooter.text = Floor2IsolationEncounter.L("cctv_controls", "클릭 또는 방향키로 조작    Esc / B로 닫기");
            cctvControls.gameObject.SetActive(true);
            SelectCctvFeed(0);

            cachedPlayer = FindAnyObjectByType<PlayerController>();
            restorePlayerMoveOnClose = cachedPlayer == null || cachedPlayer.CanMove;
            if (cachedPlayer != null) cachedPlayer.CanMove = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cctvMode = true;
            isOpen = true;
            openedFrame = Time.frameCount;
            cctvFade.alpha = ScotomaUserSettings.ReduceMotionSickness ? 1f : 0f;
            cctvBackdrop.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(cctvFirst.gameObject);
        }

        private void UpdateIsolationCctv()
        {
            if (Time.frameCount <= openedFrame) return;
            if (ScotomaInput.UiCancelPressedThisFrame() || ScotomaInput.SecondaryCancelPressedThisFrame())
            {
                CloseIsolationCctv(true);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            cctvFade.alpha = ScotomaUserSettings.ReduceMotionSickness ? 1f : Mathf.MoveTowards(cctvFade.alpha, 1f, 8f * dt);
            if (cctvSolved)
            {
                cctvRevealTime += dt;
                if (cctvRevealTime >= 1.35f)
                {
                    CloseIsolationCctv(true);
                    return;
                }
                if (cctvRevealTime >= 0.94f && cctvPicture.texture == Texture2D.blackTexture)
                {
                    cctvPicture.texture = cctvEncounter.CCTVFrame(1, 0f, true);
                    cctvFeedLabel.text = cctvEastButton.text;
                    cctvStatus.text = Floor2IsolationEncounter.L("cctv_open", "동쪽 셔터 개방");
                    cctvStatus.color = ScotomaUiTheme.PaleTungsten;
                }
                return;
            }

            if (!cctvPlaying) return;
            cctvTime = Mathf.Repeat(cctvTime + dt, Floor2IsolationEncounter.RecordingDuration);
            ShowCctvFrame();
        }

        private void SelectCctvFeed(int feed)
        {
            cctvFeed = feed;
            cctvFeedLabel.text = feed == 0 ? cctvBedButton.text : cctvEastButton.text;
            if (cctvFirst != null && cctvFirst.TryGetComponent<ScotomaUiInteractiveRow>(out var bedRow))
                bedRow.SetActiveState(feed == 0);
            if (cctvEastButton != null && cctvEastButton.transform.parent != null &&
                cctvEastButton.transform.parent.TryGetComponent<ScotomaUiInteractiveRow>(out var eastRow))
                eastRow.SetActiveState(feed == 1);
            int mark = cctvMarks[feed];
            cctvTime = mark >= 0 ? Floor2IsolationEncounter.MarkerTime(feed, mark) : 0f;
            cctvPlaying = mark < 0;
            RefreshCctvSelection();
        }

        private void ReplayCctv()
        {
            cctvMarks[cctvFeed] = -1;
            cctvTime = 0;
            cctvPlaying = true;
            RefreshCctvSelection();
        }

        private void StepCctv(int direction)
        {
            int mark = cctvMarks[cctvFeed];
            if (mark < 0) mark = direction > 0 ? 0 : Floor2IsolationEncounter.MarkerCount - 1;
            else mark = (mark + direction + Floor2IsolationEncounter.MarkerCount) % Floor2IsolationEncounter.MarkerCount;
            cctvMarks[cctvFeed] = mark;
            cctvTime = Floor2IsolationEncounter.MarkerTime(cctvFeed, mark);
            cctvPlaying = false;
            RefreshCctvSelection();
        }

        private void RefreshCctvSelection()
        {
            string Selection(int feed) => cctvMarks[feed] < 0 ? "—" :
                FormatCctvTime(Floor2IsolationEncounter.MarkerTime(feed, cctvMarks[feed]));
            cctvSelected.text = cctvBedButton.text + "  " + Selection(0) + "     /     " + cctvEastButton.text + "  " + Selection(1);
            cctvStatus.color = ScotomaUiTheme.BoneIvory;
            cctvStatus.text = cctvPlaying
                ? Floor2IsolationEncounter.L("cctv_playing", "재생 중 · 화살표로 정지 지점 선택")
                : Floor2IsolationEncounter.L("cctv_marked", "정지 지점 선택됨");
            cctvShownTick = -1;
            ShowCctvFrame();
        }

        private static string FormatCctvTime(float seconds) => "00:" + seconds.ToString("00.00", CultureInfo.InvariantCulture);

        private void ShowCctvFrame()
        {
            Texture frame = cctvEncounter.CCTVFrame(cctvFeed, cctvTime);
            if (cctvPicture.texture != frame) cctvPicture.texture = frame;

            int tick = Mathf.FloorToInt(cctvTime * 10f);
            if (tick == cctvShownTick) return;
            cctvShownTick = tick;
            cctvClock.text = FormatCctvTime(cctvPlaying ? tick * 0.1f : cctvTime);
        }

        private void SubmitCctv()
        {
            if (cctvSolved) return;
            if (!cctvEncounter.HasExitKeycard)
            {
                cctvStatus.color = ScotomaUiTheme.ClinicalOchre;
                cctvStatus.text = Floor2ObservationGate.ExitCardHint;
                ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalDenied, 0.58f);
                return;
            }
            if (cctvMarks[0] < 0 || cctvMarks[1] < 0)
            {
                cctvStatus.color = ScotomaUiTheme.ClinicalOchre;
                cctvStatus.text = Floor2IsolationEncounter.L("cctv_need_both", "두 영상에서 정지 지점을 하나씩 선택하세요.");
                return;
            }
            if (!cctvEncounter.TrySynchronize(cctvMarks[0], cctvMarks[1]))
            {
                cctvStatus.color = ScotomaUiTheme.CrimsonText;
                cctvStatus.text = Floor2IsolationEncounter.L("cctv_mismatch", "동기화 실패 · 선택한 정지 지점을 다시 확인하세요.");
                ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalDenied, 0.58f);
                return;
            }

            cctvSolved = true;
            cctvPlaying = false;
            cctvRevealTime = 0f;
            cctvControls.gameObject.SetActive(false);
            cctvPicture.texture = Texture2D.blackTexture;
            cctvClock.text = "––:––";
            cctvStatus.text = Floor2IsolationEncounter.L("cctv_signal_lost", "신호 끊김");
            cctvStatus.color = ScotomaUiTheme.CrimsonText;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void CloseIsolationCctv(bool restoreGameplay)
        {
            cctvMode = false;
            cctvPlaying = false;
            isOpen = false;
            lastClosedFrame = Time.frameCount;
            cctvEncounter = null;
            cctvPicture.texture = null;
            cctvBackdrop.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(null);
            if (restoreGameplay) RestoreGameplayControl();
        }

        private void BuildIsolationCctv()
        {
            RectTransform backdrop = KeypadRect(transform, "A9_Cctv_Backdrop", Vector2.zero, Vector2.zero);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            var scrim = backdrop.gameObject.AddComponent<Image>();
            scrim.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
            scrim.color = ScotomaUiTheme.VoidUmberBlack;
            cctvBackdrop = backdrop.gameObject;
            cctvFade = backdrop.gameObject.AddComponent<CanvasGroup>();
            var baseRect = KeypadRect(backdrop, "Cctv", Vector2.zero, new Vector2(872f, 794f));
            baseRect.gameObject.AddComponent<Image>().color = ScotomaUiTheme.DarkroomCharcoal;

            cctvTitle = KeypadText(baseRect, "Title", "", 34f, ScotomaUiTheme.BoneIvory,
                new Vector2(0, 322), new Vector2(800, 46), TextAlignmentOptions.MidlineLeft);
            cctvSelected = KeypadText(baseRect, "SelectedFrames", "", 17f, ScotomaUiTheme.PaleTungsten,
                new Vector2(163, 264), new Vector2(470, 29), TextAlignmentOptions.MidlineRight);
            var picture = KeypadRect(baseRect, "RecordedPicture", new Vector2(0, -6), new Vector2(768, 480));
            cctvPicture = picture.gameObject.AddComponent<RawImage>();
            cctvPicture.raycastTarget = false;
            KeypadMark(picture, "TimeStrip", new Vector2(0, 215), new Vector2(768, 36), new Color(0.027f, 0.031f, 0.027f, 0.84f));
            cctvFeedLabel = KeypadText(picture, "FeedLabel", "", 20f, ScotomaUiTheme.BoneIvory,
                new Vector2(-207, 215), new Vector2(300, 34), TextAlignmentOptions.MidlineLeft);
            cctvClock = KeypadText(picture, "Timecode", "", 20f, ScotomaUiTheme.BoneIvory,
                new Vector2(288, 215), new Vector2(138, 34), TextAlignmentOptions.MidlineRight);

            cctvControls = KeypadRect(baseRect, "TapeControls", Vector2.zero, Vector2.zero);
            Button ButtonFor(string id, string text, Vector2 position, float width, System.Action callback, bool primary = false) =>
                KeypadButton(cctvControls, id, text, position, new Vector2(width, 38), callback, 18f, primary);
            cctvFirst = ButtonFor("BedCamera", "", new Vector2(-315, 264), 160f, () => SelectCctvFeed(0));
            cctvBedButton = cctvFirst.GetComponentInChildren<TMP_Text>();
            cctvEastButton = ButtonFor("EastCamera", "", new Vector2(-155, 264), 160f, () => SelectCctvFeed(1)).GetComponentInChildren<TMP_Text>();
            ButtonFor("PreviousFrame", "‹", new Vector2(-351, -276), 74f, () => StepCctv(-1));
            cctvReplayButton = ButtonFor("Replay", "", new Vector2(-239, -276), 144f, ReplayCctv).GetComponentInChildren<TMP_Text>();
            ButtonFor("NextFrame", "›", new Vector2(-125, -276), 74f, () => StepCctv(1));
            cctvSyncButton = ButtonFor("Synchronize", "", new Vector2(276, -276), 205f, SubmitCctv, true).GetComponentInChildren<TMP_Text>();
            KeypadMark(baseRect, "LowerRule", new Vector2(0, -306), new Vector2(800, 1), ScotomaUiTheme.HairlineRuleStrong);
            cctvStatus = KeypadText(baseRect, "Status", "", 21f, ScotomaUiTheme.BoneIvory,
                new Vector2(0, -330), new Vector2(800, 38), TextAlignmentOptions.MidlineLeft);
            cctvStatus.enableAutoSizing = true;
            cctvStatus.fontSizeMin = 14f;
            cctvStatus.fontSizeMax = 21f;
            cctvFooter = KeypadText(baseRect, "Controls", "", 16f, ScotomaUiTheme.AshInk,
                new Vector2(0, -370), new Vector2(800, 27), TextAlignmentOptions.MidlineLeft);
            cctvBackdrop.SetActive(false);
        }
    }
}
