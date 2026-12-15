using System.Collections;
using System.Collections.Generic;
using System.Text;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem.UI;
#endif

namespace Scotoma.UI
{
    public sealed class TitleMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject navigation;
        [SerializeField] private GameObject dialog;
        [SerializeField] private GameObject volumeControls;
        [SerializeField] private Button quitConfirmation;
        [SerializeField] private Button firstButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Text dialogTitle;
        [SerializeField] private Text dialogBody;
        [SerializeField] private Text volumeValue;
        [SerializeField] private Graphic recordLamp;
        [SerializeField] private CanvasGroup blackout;

        private GameObject previousSelection;
        private Button runtimeContinueButton;
        private Button runtimeCreditsButton;
        private GameObject runtimeCreditsSeparator;
        private Button runtimeConfirmButton;
        private System.Action pendingDialogConfirmAction;
        private ScrollRect runtimeDialogScrollRect;
        private CanvasGroup dialogCanvasGroup;
        private UnityEngine.UI.Image dialogAccentRule;
        private float dialogFadeAlpha;
        private bool hasCachedNavLayoutMetrics;
        private float cachedNavBaseX;
        private float cachedNavBaseY;
        private float cachedNavRowStep = 55.0f;
        private float cachedNavOriginalHeight;
        private float cachedNavOriginalTopOffset;
        private float cachedNavPreferredRowHeight = 54f;
        private float cachedNavSpacing = 10f;
        private Vector2 lastNavRootSize;
        private bool navLayoutRefreshPending;
        private bool loading;

        public bool HasRuntimeContinueButton => runtimeContinueButton != null && runtimeContinueButton.gameObject.activeSelf;
        public bool HasRuntimeCreditsButton => runtimeCreditsButton != null && runtimeCreditsButton.gameObject.activeSelf;
        public Button RuntimeCreditsButton => runtimeCreditsButton;
        public bool IsNewGameConfirmOpen => dialog != null && dialog.activeSelf && pendingDialogConfirmAction != null;

        private void OnEnable()
        {
            ScotomaLocalization.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDisable()
        {
            ScotomaLocalization.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(ScotomaLanguage _)
        {
            Font bodyFont = ScotomaUiTheme.GetTerminalFont(false);
            if (navigation != null && bodyFont != null)
            {
                Text[] navTexts = navigation.GetComponentsInChildren<Text>(true);
                for (int i = 0; i < navTexts.Length; i++)
                {
                    if (navTexts[i] != null) navTexts[i].font = bodyFont;
                }
            }
            if (dialogTitle != null && bodyFont != null) dialogTitle.font = ScotomaUiTheme.GetDocumentFont(true);
            if (dialogBody != null && bodyFont != null) dialogBody.font = bodyFont;
            SyncPrimaryNavigationLabels();
            RefreshContinueButtonVisibility();
            if (runtimeCreditsButton != null)
            {
                Text creditTxt = runtimeCreditsButton.GetComponentInChildren<Text>(true);
                if (creditTxt != null && bodyFont != null) creditTxt.font = bodyFont;
                SetButtonLabelText(runtimeCreditsButton.gameObject, ScotomaLocalization.Get("title.credits", "크레딧"));
                PositionCreditsNextToControls();
            }
        }

        private void Start()
        {
            Time.timeScale = 1.0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureCompatibleEventSystemInputModule();
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
            BreakerPuzzleUI.Instance?.ForceCloseImmediate(false);
            InventoryUI.Instance?.ForceCloseImmediate(false);
            ScotomaAudioManager.Instance?.ResetAudioState();
            ScotomaSteamManager.Instance?.UpdateRichPresenceForFloor((FacilityFloor)(-1), false);

            EnsureScrollableDialogBody();
            CacheNavigationLayoutMetrics();
            SyncPrimaryNavigationLabels();
            SetupContinueButtonIfCheckpointExists();
            SetupCreditsButton();
            ApplyDarkroomThemeRuntime();
            RelayoutNavigationButtons();

            if (runtimeContinueButton != null && runtimeContinueButton.gameObject.activeSelf)
            {
                runtimeContinueButton.Select();
            }
            else if (firstButton != null)
            {
                firstButton.Select();
            }
        }

        private void Update()
        {
            if (recordLamp != null && recordLamp.canvasRenderer != null)
            {
                float lampAlpha = ScotomaUserSettings.ReduceMotionSickness
                    ? 0.85f
                    : 0.38f + 0.62f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.1f), 2.2f);
                recordLamp.canvasRenderer.SetAlpha(lampAlpha);
            }
            if (dialogCanvasGroup != null && dialog != null && dialog.activeSelf && dialogFadeAlpha < 0.999f)
            {
                if (ScotomaUserSettings.ReduceMotionSickness)
                {
                    dialogFadeAlpha = 1.0f;
                }
                else
                {
                    dialogFadeAlpha = Mathf.MoveTowards(dialogFadeAlpha, 1.0f, Time.unscaledDeltaTime * 7.5f);
                }
                dialogCanvasGroup.alpha = dialogFadeAlpha;
            }
            if (!loading && dialog != null && dialog.activeSelf && ScotomaInput.UiCancelPressedThisFrame())
            {
                CloseDialog();
            }
        }

        public void ContinueGame()
        {
            if (loading) return;
            if (!ScotomaSaveSystem.HasValidCheckpoint())
            {
                RefreshContinueButtonVisibility();
                return;
            }

            loading = true;
            ScotomaUserSettings.Save();
            if (blackout != null) blackout.blocksRaycasts = true;
            SetMainMenuControlsVisible(false);

            if (FloorTransitionManager.Instance != null && FloorTransitionManager.Instance.ContinueFromSavedCheckpoint())
            {
                return;
            }

            loading = false;
            if (blackout != null) blackout.blocksRaycasts = false;
            SetMainMenuControlsVisible(true);
        }

        public void NewGame()
        {
            if (loading) return;
            if (ScotomaSaveSystem.HasValidCheckpoint())
            {
                ShowConfirmDialog(
                    "새 게임 시작",
                    "저장된 체크포인트 진행 기록이 있습니다.\n새 게임을 시작하면 기존 체크포인트가 삭제되고 1층 로비부터 시작합니다.\n\n덮어쓰시겠습니까?",
                    "새로 시작",
                    StartNewGameConfirmed);
                return;
            }
            StartNewGameConfirmed();
        }

        public void ConfirmPendingDialog()
        {
            System.Action action = pendingDialogConfirmAction;
            pendingDialogConfirmAction = null;
            if (dialog != null) dialog.SetActive(false);
            action?.Invoke();
        }

        private void StartNewGameConfirmed()
        {
            if (loading) return;
            loading = true;
            StartCoroutine(EnterLobby());
        }

        private IEnumerator EnterLobby()
        {
            ScotomaUserSettings.Save();
            ScotomaSaveSystem.DeleteCheckpoint();
            if (blackout != null) blackout.blocksRaycasts = true;
            SetMainMenuControlsVisible(false);
            FloorTransitionManager.Instance?.ResetFullRun();
            while (blackout != null && blackout.alpha < 1f)
            {
                blackout.alpha = Mathf.MoveTowards(blackout.alpha, 1f, Time.unscaledDeltaTime * 2.5f);
                yield return null;
            }
            yield return SceneManager.LoadSceneAsync("Entrance_Lobby");
        }

        public void OpenArchive()
        {
            List<ClueDocumentData> archiveClues = CollectMergedArchiveClues();
            bool hasCareer = ScotomaSaveSystem.TryLoadCareerRecords(out CareerRecordsData career) && career != null && career.TotalClears > 0;
            if (archiveClues.Count > 0 || hasCareer)
            {
                StringBuilder sb = new StringBuilder();
                if (hasCareer)
                {
                    int bestSec = Mathf.Max(0, Mathf.FloorToInt(career.BestClearTimeSeconds));
                    string bestStr = $"{bestSec / 60:00}:{bestSec % 60:00}";
                    int endingsCount = (career.UnlockedStandardEnding ? 1 : 0) +
                                       (career.UnlockedTrueEnding ? 1 : 0) +
                                       (career.UnlockedNightmareEnding ? 1 : 0);
                    sb.AppendLine($"[생존 기록]  총 탈출 {career.TotalClears}회  |  최고 랭크 {ScotomaRunRanking.GetRankBadgeText(career.HighestRank)}  |  최단 {bestStr}");
                    sb.AppendLine($"[해금 엔딩]  {endingsCount} / 3  (일반: {(career.UnlockedStandardEnding ? "해금" : "미달성")} · 진엔딩: {(career.UnlockedTrueEnding ? "해금" : "미달성")} · 악몽: {(career.UnlockedNightmareEnding ? "해금" : "미달성")})\n");
                }

                sb.AppendLine($"수집된 연구소 단서  ({archiveClues.Count} / {ClueDocumentBinder.TotalClueCount})\n");
                for (int i = 0; i < archiveClues.Count; i++)
                {
                    sb.AppendLine($"{i + 1:00}. {archiveClues[i].Title}");
                }

                if (hasCareer && career.UnlockedTrueEnding)
                {
                    sb.AppendLine();
                    sb.AppendLine(ScotomaRunRanking.GetTrueEndingClassifiedEpilogue());
                }

                ShowDialog(ScotomaLocalization.Get("title.archive", "격리 기록"), sb.ToString().TrimEnd(), false, false);
                return;
            }

            ShowDialog(ScotomaLocalization.Get("title.archive", "격리 기록"), "열람 예시   /   사건 기록 01\n\n정전 직후, 연구동의 모든 출입문이 잠겼다.\n복도 끝 관찰실에서 아직 빛이 새어 나온다.", false, false);
        }

        private static List<ClueDocumentData> CollectMergedArchiveClues()
        {
            List<ClueDocumentData> result = new List<ClueDocumentData>(16);
            HashSet<string> seen = new HashSet<string>();

            if (ScotomaSaveSystem.TryLoadGlobalClueArchive(result))
            {
                for (int i = 0; i < result.Count; i++)
                {
                    if (!string.IsNullOrEmpty(result[i].DocumentId))
                    {
                        seen.Add(result[i].DocumentId);
                    }
                }
            }

            DocumentReaderUI reader = DocumentReaderUI.Instance;
            if (reader != null && reader.CollectedClues != null)
            {
                for (int i = 0; i < reader.CollectedClues.Count; i++)
                {
                    ClueDocumentData clue = reader.CollectedClues[i];
                    if (string.IsNullOrEmpty(clue.DocumentId)) continue;
                    if (seen.Add(clue.DocumentId))
                    {
                        result.Add(clue);
                    }
                }
            }

            return result;
        }

        private void SetupContinueButtonIfCheckpointExists()
        {
            if (firstButton == null || firstButton.transform.parent == null) return;

            if (runtimeContinueButton == null)
            {
                GameObject cloneObj = Instantiate(firstButton.gameObject, firstButton.transform.parent);
                cloneObj.name = "Btn_ContinueGame_Runtime";
                cloneObj.transform.SetSiblingIndex(0);

                runtimeContinueButton = cloneObj.GetComponent<Button>();
                if (runtimeContinueButton != null)
                {
                    runtimeContinueButton.onClick = new Button.ButtonClickedEvent();
                    runtimeContinueButton.onClick.AddListener(ContinueGame);
                }
            }

            RefreshContinueButtonVisibility();
        }

        public void RefreshContinueButtonVisibility()
        {
            if (runtimeContinueButton == null) return;

            if (ScotomaSaveSystem.TryLoadCheckpoint(out CheckpointSaveData saved))
            {
                runtimeContinueButton.gameObject.SetActive(true);
                string contPrefix = ScotomaLocalization.Get("title.continue", "이어하기");
                SetButtonLabelText(runtimeContinueButton.gameObject, contPrefix + "  (" + ScotomaSaveSystem.FormatCheckpointSummary(saved) + ")");
            }
            else
            {
                runtimeContinueButton.gameObject.SetActive(false);
            }

            RelayoutNavigationButtons();
        }

        private void SyncPrimaryNavigationLabels()
        {
            if (navigation == null) return;
            Transform navTf = navigation.transform;
            Transform newGameTf = navTf.Find("NewGame");
            Transform archiveTf = navTf.Find("Archive");
            Transform settingsTf = navTf.Find("Settings");
            Transform quitTf = navTf.Find("Quit");

            if (newGameTf != null) SetButtonLabelText(newGameTf.gameObject, ScotomaLocalization.Get("title.new_game", "새 게임"));
            if (archiveTf != null) SetButtonLabelText(archiveTf.gameObject, ScotomaLocalization.Get("title.archive", "격리 기록"));
            if (settingsTf != null) SetButtonLabelText(settingsTf.gameObject, ScotomaLocalization.Get("title.settings", "환경 설정"));
            if (quitTf != null) SetButtonLabelText(quitTf.gameObject, ScotomaLocalization.Get("title.quit", "종료"));
        }

        private void SetMainMenuControlsVisible(bool visible)
        {
            if (navigation != null) navigation.SetActive(visible);
            if (runtimeCreditsButton != null) runtimeCreditsButton.gameObject.SetActive(visible);
            if (runtimeCreditsSeparator != null) runtimeCreditsSeparator.SetActive(visible);
        }

        private void EnsureScrollableDialogBody()
        {
            if (dialogBody == null || runtimeDialogScrollRect != null) return;

            RectTransform bodyRt = dialogBody.rectTransform;
            Transform originalParent = bodyRt.parent;
            if (originalParent == null) return;

            int siblingIdx = bodyRt.GetSiblingIndex();

            GameObject viewportObj = new GameObject("DialogBody_ScrollViewport");
            viewportObj.transform.SetParent(originalParent, false);
            viewportObj.transform.SetSiblingIndex(siblingIdx);

            RectTransform vpRt = viewportObj.AddComponent<RectTransform>();
            vpRt.anchorMin = bodyRt.anchorMin;
            vpRt.anchorMax = bodyRt.anchorMax;
            vpRt.pivot = bodyRt.pivot;
            vpRt.anchoredPosition = bodyRt.anchoredPosition;
            vpRt.sizeDelta = bodyRt.sizeDelta;

            viewportObj.AddComponent<RectMask2D>();
            Image vpImg = viewportObj.AddComponent<Image>();
            vpImg.color = new Color(0.0f, 0.0f, 0.0f, 0.001f);
            vpImg.raycastTarget = true;

            bodyRt.SetParent(viewportObj.transform, false);
            bodyRt.anchorMin = new Vector2(0.0f, 1.0f);
            bodyRt.anchorMax = new Vector2(1.0f, 1.0f);
            bodyRt.pivot = new Vector2(0.5f, 1.0f);
            bodyRt.anchoredPosition = Vector2.zero;
            bodyRt.sizeDelta = new Vector2(0.0f, vpRt.sizeDelta.y);

            dialogBody.verticalOverflow = VerticalWrapMode.Overflow;
            ContentSizeFitter fitter = dialogBody.gameObject.GetComponent<ContentSizeFitter>();
            if (fitter == null)
            {
                fitter = dialogBody.gameObject.AddComponent<ContentSizeFitter>();
            }
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            runtimeDialogScrollRect = viewportObj.AddComponent<ScrollRect>();
            runtimeDialogScrollRect.viewport = vpRt;
            runtimeDialogScrollRect.content = bodyRt;
            runtimeDialogScrollRect.horizontal = false;
            runtimeDialogScrollRect.vertical = true;
            runtimeDialogScrollRect.movementType = ScrollRect.MovementType.Clamped;
            runtimeDialogScrollRect.scrollSensitivity = 24.0f;
        }

        private static void EnsureCompatibleEventSystemInputModule()
        {
            ScotomaInput.EnsureEventSystemInputModule();
        }

        public void OpenSettings()
        {
            if (loading) return;
            PauseAndOptionsUI overlay = PauseAndOptionsUI.EnsureInstance();
            if (overlay != null)
            {
                previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                SetMainMenuControlsVisible(false);
                overlay.OpenStandaloneOptions(RestoreNavigationAfterStandaloneOverlay);
                return;
            }

            ShowDialog("환경 설정", "전체 음량  (인게임 ESC에서 감도 · 시야각 · 세부 음량 설정 가능)", true, false);
            UpdateVolumeLabel();
        }

        public void OpenCredits()
        {
            if (loading) return;
            PauseAndOptionsUI overlay = PauseAndOptionsUI.EnsureInstance();
            if (overlay != null)
            {
                previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                SetMainMenuControlsVisible(false);
                overlay.OpenStandaloneCredits(RestoreNavigationAfterStandaloneOverlay);
                return;
            }

            ShowDialog("크레딧 및 라이선스", ScotomaCreditsCatalog.BuildFullCreditsText(), false, false);
        }

        private void RestoreNavigationAfterStandaloneOverlay()
        {
            SetMainMenuControlsVisible(true);
            if (EventSystem.current != null)
            {
                GameObject target = previousSelection != null ? previousSelection : (firstButton != null ? firstButton.gameObject : null);
                EventSystem.current.SetSelectedGameObject(target);
            }
        }

        /// <summary>
        /// 크레딧 버튼을 메인 탭에서 분리해 하단 Controls('이동', '선택') 텍스트와 동일 선상 우측에 배치합니다.
        /// </summary>
        private void SetupCreditsButton()
        {
            if (firstButton == null || firstButton.transform.parent == null || runtimeCreditsButton != null) return;

            Transform navParent = firstButton.transform.parent;
            RectTransform titleRoot = navParent.parent as RectTransform;
            if (titleRoot == null) return;

            Transform dialogTf = dialog != null ? dialog.transform : null;

            GameObject sepObj = new GameObject("FooterCreditsSeparator", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            sepObj.transform.SetParent(titleRoot, false);
            if (dialogTf != null && dialogTf.parent == titleRoot)
            {
                sepObj.transform.SetSiblingIndex(dialogTf.GetSiblingIndex());
            }
            Image sepImg = sepObj.GetComponent<Image>();
            sepImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            sepImg.color = ScotomaUiTheme.HairlineRuleStrong;
            sepImg.raycastTarget = false;
            runtimeCreditsSeparator = sepObj;

            GameObject btnObj = new GameObject("Btn_Credits_Runtime", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(titleRoot, false);

            // Blackout 및 Dialog 아래로 깔리지 않도록 Dialog 바로 앞에 위치
            if (dialogTf != null && dialogTf.parent == titleRoot)
            {
                btnObj.transform.SetSiblingIndex(dialogTf.GetSiblingIndex());
            }

            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.0f, 0.0f);
            rt.anchorMax = new Vector2(0.0f, 0.0f);
            rt.pivot = new Vector2(0.0f, 0.0f);
            rt.anchoredPosition = new Vector2(360.0f, 39.0f);
            rt.sizeDelta = new Vector2(96.0f, 32.0f);

            Image bg = btnObj.GetComponent<Image>();
            bg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            bg.color = Color.clear;
            bg.raycastTarget = true;

            GameObject baselineObj = new GameObject("Baseline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            baselineObj.transform.SetParent(btnObj.transform, false);
            RectTransform baseRt = baselineObj.GetComponent<RectTransform>();
            baseRt.anchorMin = new Vector2(0.0f, 0.0f);
            baseRt.anchorMax = new Vector2(1.0f, 0.0f);
            baseRt.pivot = new Vector2(0.5f, 0.0f);
            baseRt.anchoredPosition = new Vector2(0.0f, 3.0f);
            baseRt.sizeDelta = new Vector2(0.0f, 1.0f);
            Image baseImg = baselineObj.GetComponent<Image>();
            baseImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            baseImg.color = ScotomaUiTheme.HairlineRuleStrong;
            baseImg.raycastTarget = false;

            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelObj.transform.SetParent(btnObj.transform, false);
            RectTransform labelRt = labelObj.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(6.0f, 0.0f);
            labelRt.offsetMax = new Vector2(-6.0f, 0.0f);

            Text label = labelObj.GetComponent<Text>();
            label.font = ScotomaUiTheme.GetTerminalFont(false);
            label.fontSize = 18;
            label.fontStyle = FontStyle.Normal;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = ScotomaUiTheme.AshInk;
            label.raycastTarget = false;
            label.text = ScotomaLocalization.Get("title.credits", "크레딧");

            runtimeCreditsButton = btnObj.GetComponent<Button>();
            runtimeCreditsButton.targetGraphic = bg;
            runtimeCreditsButton.transition = Selectable.Transition.None;
            runtimeCreditsButton.onClick = new Button.ButtonClickedEvent();
            runtimeCreditsButton.onClick.AddListener(OpenCredits);

            ScotomaUiInteractiveRow creditsRow = btnObj.AddComponent<ScotomaUiInteractiveRow>();
            creditsRow.Configure(
                label,
                baseImg,
                bg,
                ScotomaUiTheme.AshInk,
                ScotomaUiTheme.PaleTungsten,
                ScotomaUiTheme.PaleTungsten,
                ScotomaUiTheme.PaleTungstenWash,
                0.0f);

            PositionCreditsNextToControls();
        }

        /// <summary>
        /// 크레딧 버튼을 하단 Controls('이동', '선택') 텍스트와 정확히 동일 선상에 두고 '선택' 우측에 밀착 배치합니다.
        /// </summary>
        private void PositionCreditsNextToControls()
        {
            if (runtimeCreditsButton == null || firstButton == null || firstButton.transform.parent == null) return;
            RectTransform titleRoot = firstButton.transform.parent.parent as RectTransform;
            if (titleRoot == null) return;

            RectTransform creditsRt = runtimeCreditsButton.GetComponent<RectTransform>();
            RectTransform controlsRt = titleRoot.Find("Controls") as RectTransform;
            Text controlsText = controlsRt != null ? controlsRt.GetComponent<Text>() : null;
            Text creditsLabel = FindPrimaryLabel(runtimeCreditsButton.gameObject);

            float creditsWidth = 88.0f;
            if (creditsLabel != null)
            {
                creditsWidth = Mathf.Max(72.0f, Mathf.Ceil(creditsLabel.preferredWidth) + 16.0f);
            }

            if (controlsRt != null)
            {
                float controlsWidth = controlsRt.sizeDelta.x;
                if (controlsText != null)
                {
                    controlsWidth = Mathf.Max(120.0f, Mathf.Ceil(controlsText.preferredWidth) + 8.0f);
                    controlsRt.sizeDelta = new Vector2(controlsWidth, controlsRt.sizeDelta.y);
                }

                float rowY = controlsRt.anchoredPosition.y;
                float rowHeight = Mathf.Max(28.0f, controlsRt.sizeDelta.y);
                float separatorX = controlsRt.anchoredPosition.x + controlsWidth + 12.0f;
                float creditsX = separatorX + 14.0f;

                if (runtimeCreditsSeparator != null)
                {
                    RectTransform sepRt = runtimeCreditsSeparator.GetComponent<RectTransform>();
                    sepRt.anchorMin = controlsRt.anchorMin;
                    sepRt.anchorMax = controlsRt.anchorMax;
                    sepRt.pivot = controlsRt.pivot;
                    sepRt.sizeDelta = new Vector2(1.0f, 14.0f);
                    sepRt.anchoredPosition = new Vector2(separatorX, rowY + (rowHeight - 14.0f) * 0.5f);
                }

                creditsRt.anchorMin = controlsRt.anchorMin;
                creditsRt.anchorMax = controlsRt.anchorMax;
                creditsRt.pivot = controlsRt.pivot;
                creditsRt.sizeDelta = new Vector2(creditsWidth, rowHeight);
                creditsRt.anchoredPosition = new Vector2(creditsX, rowY);

                RectTransform footerRuleRt = titleRoot.Find("FooterRule") as RectTransform;
                if (footerRuleRt != null)
                {
                    float requiredWidth = Mathf.Max(360.0f, (creditsX + creditsWidth) - footerRuleRt.anchoredPosition.x);
                    footerRuleRt.sizeDelta = new Vector2(requiredWidth, footerRuleRt.sizeDelta.y);
                }
            }
        }

        private static void SetButtonLabelText(GameObject buttonObj, string label)
        {
            if (buttonObj == null) return;
            Text[] texts = buttonObj.GetComponentsInChildren<Text>(true);
            Text fallback = null;
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] == null) continue;
                if (fallback == null) fallback = texts[i];
                if (string.Equals(texts[i].name, "Label", System.StringComparison.OrdinalIgnoreCase))
                {
                    texts[i].text = label;
                    return;
                }
            }

            if (fallback != null)
            {
                fallback.text = label;
            }
        }

        private void CacheNavigationLayoutMetrics()
        {
            if (hasCachedNavLayoutMetrics || firstButton == null || firstButton.transform.parent == null) return;

            Transform parent = firstButton.transform.parent;
            RectTransform firstRt = firstButton.GetComponent<RectTransform>();
            if (firstRt != null)
            {
                cachedNavBaseX = firstRt.anchoredPosition.x;
                cachedNavBaseY = firstRt.anchoredPosition.y;
                cachedNavRowStep = Mathf.Max(40.0f, firstRt.sizeDelta.y + 1.0f);
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child == null || child == firstButton.transform) continue;
                RectTransform childRt = child.GetComponent<RectTransform>();
                if (childRt != null && firstRt != null)
                {
                    float deltaY = Mathf.Abs(firstRt.anchoredPosition.y - childRt.anchoredPosition.y);
                    if (deltaY >= 24.0f)
                    {
                        cachedNavRowStep = deltaY;
                        break;
                    }
                }
            }

            RectTransform parentRt = parent as RectTransform;
            if (parentRt != null)
            {
                cachedNavOriginalHeight = parentRt.sizeDelta.y;
                cachedNavOriginalTopOffset = parentRt.anchoredPosition.y;
            }

            LayoutElement firstLayout = firstButton.GetComponent<LayoutElement>();
            if (firstLayout != null && firstLayout.preferredHeight > 30f)
                cachedNavPreferredRowHeight = firstLayout.preferredHeight;
            VerticalLayoutGroup vertical = parent.GetComponent<VerticalLayoutGroup>();
            if (vertical != null) cachedNavSpacing = vertical.spacing;

            hasCachedNavLayoutMetrics = true;
        }

        /// <summary>
        /// MainNavigation의 정식 VerticalLayoutGroup 정렬을 갱신하고(미부착 씬 폴백 포함),
        /// 활성 버튼 간 명시적 수직 키보드/게임패드 포커스 순회를 구성합니다(G3-08).
        /// </summary>
        private void RelayoutNavigationButtons()
        {
            if (firstButton == null || firstButton.transform.parent == null) return;
            Transform parent = firstButton.transform.parent;
            RectTransform parentRt = parent as RectTransform;

            if (parent.GetComponent<LayoutGroup>() != null)
            {
                EnsureButtonLayoutElements(parent);
                if (parentRt != null)
                {
                    FitNavigationBetweenSubtitleAndFooter(parentRt);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(parentRt);
                }
            }
            else
            {
                CacheNavigationLayoutMetrics();

                int visibleIndex = 0;
                for (int i = 0; i < parent.childCount; i++)
                {
                    Transform child = parent.GetChild(i);
                    if (child == null || !child.gameObject.activeSelf) continue;
                    RectTransform rt = child.GetComponent<RectTransform>();
                    if (rt == null) continue;

                    rt.anchoredPosition = new Vector2(cachedNavBaseX, cachedNavBaseY - visibleIndex * cachedNavRowStep);
                    visibleIndex++;
                }

                if (parentRt != null && visibleIndex > 0)
                {
                    float neededHeight = Mathf.Max(cachedNavOriginalHeight, visibleIndex * cachedNavRowStep + 16.0f);
                    parentRt.sizeDelta = new Vector2(parentRt.sizeDelta.x, neededHeight);
                }
            }

            PositionCreditsNextToControls();
            ConfigureExplicitNavigationChain(parent, runtimeCreditsButton);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (hasCachedNavLayoutMetrics) navLayoutRefreshPending = true;
        }

        private void LateUpdate()
        {
            if (!hasCachedNavLayoutMetrics || firstButton == null) return;
            RectTransform navRect = firstButton.transform.parent as RectTransform;
            RectTransform titleRect = navRect != null ? navRect.parent as RectTransform : null;
            if (titleRect == null) return;
            if (!navLayoutRefreshPending && (titleRect.rect.size - lastNavRootSize).sqrMagnitude < 0.01f) return;
            navLayoutRefreshPending = false;
            RelayoutNavigationButtons();
        }

        private void FitNavigationBetweenSubtitleAndFooter(RectTransform navRect)
        {
            RectTransform titleRect = navRect.parent as RectTransform;
            VerticalLayoutGroup layout = navRect.GetComponent<VerticalLayoutGroup>();
            if (titleRect == null || layout == null) return;
            lastNavRootSize = titleRect.rect.size;
            if (lastNavRootSize.y <= 1f)
            {
                navLayoutRefreshPending = true;
                return;
            }

            // CanvasScaler Expand 기준 논리 좌표로 계산해 화면 해상도와 메뉴 개수에 대응한다.
            RectTransform subtitle = titleRect.Find("Subtitle") as RectTransform;
            RectTransform footer = titleRect.Find("FooterRule") as RectTransform;
            RectTransform controls = titleRect.Find("Controls") as RectTransform;
            if (subtitle == null || footer == null || controls == null) return;

            float safeTop = RectTransformUtility.CalculateRelativeRectTransformBounds(titleRect, subtitle).min.y - 12f;
            float safeBottom = Mathf.Max(
                RectTransformUtility.CalculateRelativeRectTransformBounds(titleRect, footer).max.y,
                RectTransformUtility.CalculateRelativeRectTransformBounds(titleRect, controls).max.y) + 14f;
            float anchorY = titleRect.rect.yMin + titleRect.rect.height * navRect.anchorMin.y;
            float designTop = anchorY + cachedNavOriginalTopOffset;
            float top = Mathf.Min(designTop, safeTop);
            int count = 0;
            for (int i = 0; i < navRect.childCount; i++)
            {
                Transform child = navRect.GetChild(i);
                if (child.gameObject.activeSelf && child.GetComponent<Button>() != null) count++;
            }
            if (count == 0) return;

            float row = cachedNavPreferredRowHeight;
            float gap = cachedNavSpacing;
            float padding = layout.padding.vertical;
            float needed = row * count + gap * Mathf.Max(0, count - 1) + padding;
            // 먼저 메뉴 시작점을 위로 옮기고, 그래도 부족할 때만 줄 간격과 버튼 높이를 줄인다.
            if (needed > top - safeBottom) top = safeTop;
            float room = Mathf.Max(1f, top - safeBottom - padding);
            if (row * count + gap * Mathf.Max(0, count - 1) > room)
            {
                gap = Mathf.Min(gap, 6f);
                row = Mathf.Min(row, Mathf.Max(1f, (room - gap * Mathf.Max(0, count - 1)) / count));
            }

            navRect.anchoredPosition = new Vector2(navRect.anchoredPosition.x, top - anchorY);
            layout.spacing = gap;
            for (int i = 0; i < navRect.childCount; i++)
            {
                Transform child = navRect.GetChild(i);
                if (child.GetComponent<Button>() == null) continue;
                LayoutElement element = child.GetComponent<LayoutElement>();
                if (element == null) continue;
                element.minHeight = row;
                element.preferredHeight = row;
                element.flexibleHeight = 0f;
            }
        }

        private void EnsureButtonLayoutElements(Transform parent)
        {
            float preferredHeight = 46.0f;
            if (firstButton != null)
            {
                LayoutElement firstLe = firstButton.GetComponent<LayoutElement>();
                if (firstLe != null && firstLe.preferredHeight > 20.0f)
                {
                    preferredHeight = firstLe.preferredHeight;
                }
                else
                {
                    RectTransform firstRt = firstButton.GetComponent<RectTransform>();
                    if (firstRt != null && firstRt.sizeDelta.y > 20.0f)
                    {
                        preferredHeight = firstRt.sizeDelta.y;
                    }
                }
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child == null || child.GetComponent<Button>() == null) continue;
                LayoutElement le = child.GetComponent<LayoutElement>();
                if (le == null)
                {
                    le = child.gameObject.AddComponent<LayoutElement>();
                }
                if (le.minHeight < 36.0f) le.minHeight = 40.0f;
                if (le.preferredHeight < 36.0f) le.preferredHeight = preferredHeight;
            }
        }

        private static void ConfigureExplicitNavigationChain(Transform parent, Button externalCreditsButton = null)
        {
            List<Button> activeButtons = new List<Button>(8);
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child == null || !child.gameObject.activeSelf) continue;
                Button btn = child.GetComponent<Button>();
                if (btn != null && btn.interactable)
                {
                    activeButtons.Add(btn);
                }
            }

            if (externalCreditsButton != null && externalCreditsButton.gameObject.activeSelf && externalCreditsButton.interactable)
            {
                activeButtons.Add(externalCreditsButton);
            }

            int count = activeButtons.Count;
            if (count <= 1) return;

            for (int i = 0; i < count; i++)
            {
                Navigation nav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = activeButtons[(i - 1 + count) % count],
                    selectOnDown = activeButtons[(i + 1) % count]
                };
                activeButtons[i].navigation = nav;
            }
        }

        public void OpenQuit()
        {
            ShowDialog("게임 종료", "연구시설을 떠나 게임을 종료할까요?", false, true);
        }

        private void ShowConfirmDialog(string heading, string body, string confirmLabel, System.Action onConfirm)
        {
            if (loading) return;
            pendingDialogConfirmAction = onConfirm;
            EnsureRuntimeConfirmButton();
            ShowDialog(heading, body, false, false);
            if (runtimeConfirmButton != null)
            {
                SetButtonLabelText(runtimeConfirmButton.gameObject, confirmLabel);
                runtimeConfirmButton.gameObject.SetActive(true);
            }
            if (backButton != null) backButton.Select();
        }

        private void EnsureRuntimeConfirmButton()
        {
            if (runtimeConfirmButton != null || quitConfirmation == null) return;
            GameObject clone = Instantiate(quitConfirmation.gameObject, quitConfirmation.transform.parent);
            clone.name = "Btn_ConfirmAction_Runtime";
            clone.transform.SetSiblingIndex(quitConfirmation.transform.GetSiblingIndex() + 1);
            runtimeConfirmButton = clone.GetComponent<Button>();
            if (runtimeConfirmButton != null)
            {
                runtimeConfirmButton.onClick = new Button.ButtonClickedEvent();
                runtimeConfirmButton.onClick.AddListener(ConfirmPendingDialog);
                StyleDarkroomMenuButton(runtimeConfirmButton, true, 4.0f);
            }
            clone.SetActive(false);
        }

        /// <summary>
        /// Main.unity 씬 원본 계층과 테스트 계약(MainNavigation, Subtitle, FooterRule, Controls 등)을 보존하면서,
        /// 기존 평면 박스 버튼을 '임상 암실 무테 에디토리얼' 스타일로 런타임 스킨 전환합니다.
        /// </summary>
        private void ApplyDarkroomThemeRuntime()
        {
            if (recordLamp != null)
            {
                recordLamp.color = ScotomaUiTheme.ArterialCrimson;
            }

            Transform titleRoot = navigation != null ? navigation.transform.parent : null;
            if (titleRoot != null)
            {
                UnityEngine.UI.Image footerRuleImg = titleRoot.Find("FooterRule")?.GetComponent<UnityEngine.UI.Image>();
                if (footerRuleImg != null)
                {
                    footerRuleImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
                    footerRuleImg.color = ScotomaUiTheme.HairlineRuleStrong;
                }

                Text controlsText = titleRoot.Find("Controls")?.GetComponent<Text>();
                if (controlsText != null)
                {
                    controlsText.font = ScotomaUiTheme.GetTerminalFont(false);
                    controlsText.color = ScotomaUiTheme.AshInk;
                }

                Text subtitleText = titleRoot.Find("Subtitle")?.GetComponent<Text>();
                if (subtitleText != null)
                {
                    subtitleText.font = ScotomaUiTheme.GetDocumentFont(false);
                    subtitleText.color = ScotomaUiTheme.AshInk;
                }
            }

            if (navigation != null)
            {
                Transform navTf = navigation.transform;
                for (int i = 0; i < navTf.childCount; i++)
                {
                    Transform child = navTf.GetChild(i);
                    Button btn = child != null ? child.GetComponent<Button>() : null;
                    if (btn == null) continue;
                    bool isDestructive = string.Equals(child.name, "Quit", System.StringComparison.OrdinalIgnoreCase);
                    StyleDarkroomMenuButton(btn, isDestructive, 6.0f);
                }
            }

            if (dialog != null)
            {
                dialogCanvasGroup = dialog.GetComponent<CanvasGroup>();
                if (dialogCanvasGroup == null)
                {
                    dialogCanvasGroup = dialog.AddComponent<CanvasGroup>();
                }

                UnityEngine.UI.Image dimImg = dialog.GetComponent<UnityEngine.UI.Image>();
                if (dimImg != null)
                {
                    dimImg.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
                    dimImg.color = Color.white;
                }

                if (dialog.transform.childCount > 0)
                {
                    Transform panelTf = dialog.transform.GetChild(0);
                    UnityEngine.UI.Image panelImg = panelTf.GetComponent<UnityEngine.UI.Image>();
                    if (panelImg != null)
                    {
                        panelImg.sprite = ScotomaUiTheme.GetTerminalPanelSprite();
                        panelImg.type = UnityEngine.UI.Image.Type.Sliced;
                        panelImg.color = Color.white;
                    }
                    Outline oldOutline = panelTf.GetComponent<Outline>();
                    if (oldOutline != null) oldOutline.enabled = false;

                    if (dialogAccentRule == null)
                    {
                        GameObject ruleObj = new GameObject("DarkroomAccentRule", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
                        ruleObj.transform.SetParent(panelTf, false);
                        RectTransform ruleRt = ruleObj.GetComponent<RectTransform>();
                        ruleRt.anchorMin = new Vector2(0.0f, 1.0f);
                        ruleRt.anchorMax = new Vector2(1.0f, 1.0f);
                        ruleRt.pivot = new Vector2(0.5f, 1.0f);
                        ruleRt.anchoredPosition = Vector2.zero;
                        ruleRt.sizeDelta = new Vector2(0.0f, 2.0f);
                        dialogAccentRule = ruleObj.GetComponent<UnityEngine.UI.Image>();
                        dialogAccentRule.sprite = ScotomaUiTheme.GetWhitePixelSprite();
                        dialogAccentRule.color = ScotomaUiTheme.PaleTungsten;
                        dialogAccentRule.raycastTarget = false;
                    }
                }

                if (dialogTitle != null)
                {
                    dialogTitle.font = ScotomaUiTheme.GetDocumentFont(true);
                    dialogTitle.color = ScotomaUiTheme.BoneIvory;
                }
                if (dialogBody != null)
                {
                    dialogBody.font = ScotomaUiTheme.GetTerminalFont(false);
                    dialogBody.color = ScotomaUiTheme.BoneIvory;
                    dialogBody.lineSpacing = 1.32f;
                }
                if (backButton != null) StyleDarkroomMenuButton(backButton, false, 4.0f);
                if (quitConfirmation != null) StyleDarkroomMenuButton(quitConfirmation, true, 4.0f);
            }
        }

        private static void StyleDarkroomMenuButton(Button btn, bool destructive, float slidePixels)
        {
            if (btn == null) return;

            Outline outline = btn.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
            Shadow shadow = btn.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = false;

            UnityEngine.UI.Image bg = btn.GetComponent<UnityEngine.UI.Image>();
            if (bg != null)
            {
                bg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
                bg.type = UnityEngine.UI.Image.Type.Simple;
                bg.color = Color.clear;
                bg.raycastTarget = true;
            }

            btn.transition = Selectable.Transition.None;

            // Main.unity 기존 버튼 내부의 레거시 장식(SignalBar, Indicator)은 숨기고 Baseline만 1px 헤어라인으로 정돈
            Transform legacySignalBar = btn.transform.Find("SignalBar");
            if (legacySignalBar != null) legacySignalBar.gameObject.SetActive(false);

            Transform legacyIndicator = btn.transform.Find("Indicator");
            if (legacyIndicator != null) legacyIndicator.gameObject.SetActive(false);

            Transform legacyBaseline = btn.transform.Find("Baseline");
            if (legacyBaseline != null)
            {
                UnityEngine.UI.Image baseImg = legacyBaseline.GetComponent<UnityEngine.UI.Image>();
                if (baseImg != null)
                {
                    baseImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
                    baseImg.color = ScotomaUiTheme.HairlineRule;
                    baseImg.raycastTarget = false;
                }
                RectTransform baseRt = legacyBaseline as RectTransform;
                if (baseRt != null && baseRt.sizeDelta.y > 1.5f)
                {
                    baseRt.sizeDelta = new Vector2(baseRt.sizeDelta.x, 1.0f);
                }
            }

            Transform markerTf = btn.transform.Find("DarkroomFocusMarker");
            UnityEngine.UI.Image markerImg;
            if (markerTf == null)
            {
                GameObject markerObj = new GameObject("DarkroomFocusMarker", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
                markerObj.transform.SetParent(btn.transform, false);
                RectTransform mRt = markerObj.GetComponent<RectTransform>();
                mRt.anchorMin = new Vector2(0.0f, 0.5f);
                mRt.anchorMax = new Vector2(0.0f, 0.5f);
                mRt.pivot = new Vector2(0.0f, 0.5f);
                mRt.anchoredPosition = new Vector2(0.0f, 0.0f);
                mRt.sizeDelta = new Vector2(2.0f, 20.0f);
                markerImg = markerObj.GetComponent<UnityEngine.UI.Image>();
                markerImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
                markerImg.raycastTarget = false;
            }
            else
            {
                markerImg = markerTf.GetComponent<UnityEngine.UI.Image>();
            }

            Text label = FindPrimaryLabel(btn.gameObject);
            if (label != null)
            {
                label.font = ScotomaUiTheme.GetTerminalFont(false);
                label.fontStyle = FontStyle.Normal;
            }

            ScotomaUiInteractiveRow row = btn.GetComponent<ScotomaUiInteractiveRow>();
            if (row == null)
            {
                row = btn.gameObject.AddComponent<ScotomaUiInteractiveRow>();
            }

            Color normalColor = destructive ? ScotomaUiTheme.AshInk : ScotomaUiTheme.BoneIvory;
            Color focusColor = destructive ? ScotomaUiTheme.CrimsonText : ScotomaUiTheme.PaleTungsten;
            Color markerColor = destructive ? ScotomaUiTheme.ArterialCrimson : ScotomaUiTheme.PaleTungsten;
            Color washColor = destructive ? ScotomaUiTheme.CrimsonWash : ScotomaUiTheme.PaleTungstenWash;

            row.Configure(label, markerImg, bg, normalColor, focusColor, markerColor, washColor, slidePixels);
        }

        private static Text FindPrimaryLabel(GameObject buttonObj)
        {
            if (buttonObj == null) return null;
            Text[] texts = buttonObj.GetComponentsInChildren<Text>(true);
            Text fallback = null;
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] == null) continue;
                if (fallback == null) fallback = texts[i];
                if (string.Equals(texts[i].name, "Label", System.StringComparison.OrdinalIgnoreCase))
                {
                    return texts[i];
                }
            }
            return fallback;
        }

        private void ShowDialog(string heading, string body, bool volume, bool quit)
        {
            if (loading) return;
            if (!quit && pendingDialogConfirmAction == null && runtimeConfirmButton != null)
            {
                runtimeConfirmButton.gameObject.SetActive(false);
            }
            if (quit)
            {
                pendingDialogConfirmAction = null;
                if (runtimeConfirmButton != null) runtimeConfirmButton.gameObject.SetActive(false);
            }
            if (dialogAccentRule != null)
            {
                bool destructiveDialog = quit || pendingDialogConfirmAction != null;
                dialogAccentRule.color = destructiveDialog ? ScotomaUiTheme.ArterialCrimson : ScotomaUiTheme.PaleTungsten;
            }
            previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (dialogTitle != null) dialogTitle.text = heading;
            if (dialogBody != null) dialogBody.text = body;
            if (volumeControls != null) volumeControls.SetActive(volume);
            if (quitConfirmation != null) quitConfirmation.gameObject.SetActive(quit);
            SetMainMenuControlsVisible(false);
            if (dialog != null)
            {
                dialog.SetActive(true);
                if (dialogCanvasGroup != null)
                {
                    dialogFadeAlpha = ScotomaUserSettings.ReduceMotionSickness ? 1.0f : 0.0f;
                    dialogCanvasGroup.alpha = dialogFadeAlpha;
                }
            }
            if (runtimeDialogScrollRect != null) runtimeDialogScrollRect.verticalNormalizedPosition = 1.0f;
            if (backButton != null) backButton.Select();
        }

        public void CloseDialog()
        {
            pendingDialogConfirmAction = null;
            if (runtimeConfirmButton != null) runtimeConfirmButton.gameObject.SetActive(false);
            if (dialog != null) dialog.SetActive(false);
            SetMainMenuControlsVisible(true);
            if (EventSystem.current != null)
            {
                GameObject target = previousSelection != null ? previousSelection : (firstButton != null ? firstButton.gameObject : null);
                EventSystem.current.SetSelectedGameObject(target);
            }
        }

        public void VolumeDown() => ChangeVolume(-0.05f);
        public void VolumeUp() => ChangeVolume(0.05f);

        private void ChangeVolume(float amount)
        {
            ScotomaUserSettings.MasterVolume = ScotomaUserSettings.MasterVolume + amount;
            ScotomaUserSettings.Save();
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalGranted, 0.2f);
            UpdateVolumeLabel();
        }

        private void UpdateVolumeLabel()
        {
            if (volumeValue != null)
            {
                volumeValue.text = Mathf.RoundToInt(ScotomaUserSettings.MasterVolume * 100f) + "%";
            }
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
