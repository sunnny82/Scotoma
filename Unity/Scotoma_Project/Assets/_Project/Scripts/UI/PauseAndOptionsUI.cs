using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Player;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem.UI;
#endif

namespace Scotoma.UI
{
    /// <summary>
    /// 인게임 ESC 일시정지, 환경 설정(음량 3종·마우스 감도·FOV·Y축 반전), 수집 단서 아카이브 재열람 및
    /// 4층 옥상 탈출 클리어 엔딩 화면을 통합 제공하는 런타임 오버레이 UI.
    /// 원본 씬(.unity) 수정 없이 DontDestroyOnLoad로 전 층에 걸쳐 일관되게 동작합니다.
    /// </summary>
    [DefaultExecutionOrder(-180)]
    public sealed partial class PauseAndOptionsUI : MonoBehaviour
    {
        private enum OverlayMode
        {
            Closed = 0,
            PauseMain = 1,
            Options = 2,
            Archive = 3,
            VictoryEnding = 4,
            GameOver = 5,
            Credits = 6,
            ConfirmModal = 7,
            EndingCredits = 8
        }

        private const int TotalClueCount = ClueDocumentBinder.TotalClueCount;

        private static PauseAndOptionsUI instance;
        public static PauseAndOptionsUI Instance => instance;

        private static bool isOpen = false;
        private static int lastClosedFrame = -1;

        public static bool IsOpen => isOpen;
        public static int LastClosedFrame => lastClosedFrame;

        private OverlayMode mode = OverlayMode.Closed;
        private float previousTimeScale = 1.0f;
        private bool suppressSliderCallbacks = false;

        private Font titleFont;
        private Font serifTitleFont;
        private Font bodyFont;

        private GameObject backdropRoot;
        private UnityEngine.UI.Image backdropImage;
        private CanvasGroup backdropCanvasGroup;
        private float backdropFadeAlpha = 1.0f;
        private GameObject pauseMainPanel;
        private GameObject optionsPanel;
        private GameObject archivePanel;
        private GameObject victoryPanel;
        private GameObject gameOverPanel;
        private GameObject creditsPanel;
        private GameObject confirmModalPanel;
        private ScrollRect creditsScrollRect;
        private ScrollRect optionsScrollRect;

        private OverlayMode confirmReturnMode = OverlayMode.PauseMain;
        private Action pendingConfirmAction;
        private Text confirmTitleText;
        private Text confirmBodyText;
        private Text confirmAcceptLabel;
        private Button confirmAcceptButton;
        private Button confirmCancelButton;

        private Button pauseResumeButton;
        private Button optionsFirstControlButton;
        private Button archiveBackButton;
        private Button creditsBackButton;
        private Button victoryPrimaryButton;
        private Button gameOverPrimaryButton;

        private const int OptionsTabCount = 6;
        private ScotomaSettingsCategory activeOptionsTab = ScotomaSettingsCategory.GameplayLanguageDiagnostics;
        private readonly Button[] optionsTabButtons = new Button[OptionsTabCount];
        private readonly Text[] optionsTabLabels = new Text[OptionsTabCount];
        private readonly ScotomaUiInteractiveRow[] optionsTabRows = new ScotomaUiInteractiveRow[OptionsTabCount];
        private readonly GameObject[] optionsTabPanels = new GameObject[OptionsTabCount];
        private readonly GameObject[] optionsTabFirstFocusTargets = new GameObject[OptionsTabCount];
        private ScotomaSettingsSnapshot optionsSavedSnapshot;
        private bool hasOptionsSnapshot = false;
        private Text optionsFeedbackText;
        private float optionsFeedbackTimer = 0.0f;
        private Text optionsSaveLabel;
        private Button optionsSaveButton;
        private Button optionsResetButton;
        private Button optionsBackButton;
        private Button pauseRestartFloorButton;

        private bool standaloneFromTitle = false;
        private Action onStandaloneClosedCallback;

        // 전역 감마/밝기 보정용 경량 런타임 Volume (G3-02, 기본 0 EV 시 비활성화)
        private GameObject brightnessVolumeObj;
        private Volume brightnessVolume;
        private VolumeProfile brightnessProfile;
        private ColorAdjustments brightnessColorAdjustments;

        private Text pauseStatusText;
        private Text archiveButtonLabel;
        private Text archiveEmptyText;
        private Transform archiveListContainer;
        private readonly List<GameObject> archiveRowObjects = new List<GameObject>(12);

        private Slider masterVolumeSlider;
        private Text masterVolumeValueText;
        private Slider sfxVolumeSlider;
        private Text sfxVolumeValueText;
        private Slider ambienceVolumeSlider;
        private Text ambienceVolumeValueText;
        private Slider sensitivitySlider;
        private Text sensitivityValueText;
        private Slider fovSlider;
        private Text fovValueText;
        private Text invertYButtonText;
        private Text displayButtonText;
        private Text resolutionButtonText;
        private Text windowModeButtonText;
        private Text vsyncButtonText;
        private Text fpsCapButtonText;
        private Text qualityButtonText;
        private Slider brightnessSlider;
        private Text brightnessValueText;
        private Text difficultyButtonText;
        private Text difficultySummaryText;
        private Text reduceMotionButtonText;
        private Text colorblindButtonText;
        private Text closedCaptionsButtonText;
        private Text contextPromptsButtonText;
        private Text onboardingHintsButtonText;
        private Text minimalHudButtonText;
        private Text languageButtonText;
        private Text crashDiagnosticsButtonText;
        private Text pauseTitleText;
        private Text pauseResumeLabel;
        private Text pauseOptionsLabel;
        private Text pauseCreditsLabel;
        private Text pauseRestartFloorLabel;
        private Text pauseRestartLobbyLabel;
        private Text pauseReturnTitleLabel;
        private Text pauseQuitLabel;
        private Text optionsTitleText;
        private Text optionsResetLabel;
        private Text optionsBackLabel;
        private readonly Text[] rebindButtonTexts = new Text[6];
        private int activeRebindIndex = -1;

        private Text victoryStampText;
        private Text victoryTitleText;
        private Text victoryNarrativeText;
        private Text victoryRankText;
        private Text victoryStatsText;
        private Text speedrunTimerButtonText;
        private Text gameOverReasonText;
        private Text gameOverStatsText;
        private Action onGameOverRetryCallback;

        public bool IsGameOver => mode == OverlayMode.GameOver;
        public bool IsCreditsOpen => mode == OverlayMode.Credits;
        public bool IsOptionsOpen => mode == OverlayMode.Options;
        public bool IsConfirmModalOpen => mode == OverlayMode.ConfirmModal;
        public ScotomaSettingsCategory ActiveOptionsTab => activeOptionsTab;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BootstrapBeforeSceneLoad()
        {
            EnsureInstance();
        }

        public static PauseAndOptionsUI EnsureInstance()
        {
            if (instance != null) return instance;

            PauseAndOptionsUI existing = FindAnyObjectByType<PauseAndOptionsUI>();
            if (existing != null)
            {
                instance = existing;
                return instance;
            }

            GameObject host = new GameObject("Scotoma_PauseAndOptionsUI");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<PauseAndOptionsUI>();
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            BuildOverlayCanvas();
            ApplyLocalizedLabels();
            InitializeRuntimeBrightnessVolume();
            ApplyBrightnessExposure();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            ScotomaUserSettings.OnSettingsChanged += ApplyBrightnessExposure;
            ScotomaLocalization.OnLanguageChanged += HandleLanguageChanged;
            SubscribeTransitionEvents();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ScotomaUserSettings.OnSettingsChanged -= ApplyBrightnessExposure;
            ScotomaLocalization.OnLanguageChanged -= HandleLanguageChanged;
            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.OnRooftopEscapeEndingTriggered -= HandleRooftopEscapeEnding;
            }
        }

        private void HandleLanguageChanged(ScotomaLanguage _)
        {
            RefreshOverlayFontsForCurrentLanguage();
            ApplyLocalizedLabels();
            RefreshOptionControlsFromSettings();
            if (isOpen && mode == OverlayMode.PauseMain)
            {
                RefreshPauseStatusSummary();
            }
            else if (isOpen && mode == OverlayMode.VictoryEnding)
            {
                RefreshVictorySummary();
            }
        }

        private void RefreshOverlayFontsForCurrentLanguage()
        {
            titleFont = ScotomaUiTheme.GetTerminalFont(true);
            serifTitleFont = ScotomaUiTheme.GetDocumentFont(true);
            bodyFont = ScotomaUiTheme.GetTerminalFont(false);
            if (backdropRoot == null) return;
            Text[] texts = backdropRoot.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                Text t = texts[i];
                if (t == null) continue;
                if (t.fontSize >= 28 && serifTitleFont != null)
                {
                    t.font = serifTitleFont;
                }
                else
                {
                    t.font = t.fontSize >= 24 ? titleFont : bodyFont;
                }
            }
        }

        private void ApplyLocalizedLabels()
        {
            if (pauseTitleText != null) pauseTitleText.text = ScotomaLocalization.Get("pause.title", "일시정지");
            if (pauseResumeLabel != null) pauseResumeLabel.text = ScotomaLocalization.Get("pause.resume", "계속하기  [ESC]");
            if (pauseOptionsLabel != null) pauseOptionsLabel.text = ScotomaLocalization.Get("pause.options", "환경 설정  (화면 · 접근성 · 음량 · 조작)");
            if (pauseCreditsLabel != null) pauseCreditsLabel.text = ScotomaLocalization.Get("pause.credits", "크레딧 및 라이선스 고지");
            if (pauseRestartFloorLabel != null) pauseRestartFloorLabel.text = ScotomaLocalization.Get("pause.restart_floor", "현재 층 체크포인트 재시작");
            if (pauseRestartLobbyLabel != null) pauseRestartLobbyLabel.text = ScotomaLocalization.Get("pause.restart_lobby", "처음부터 다시 시작 (1층 로비)");
            if (pauseReturnTitleLabel != null) pauseReturnTitleLabel.text = ScotomaLocalization.Get("pause.return_title", "타이틀 메뉴로 돌아가기");
            if (pauseQuitLabel != null) pauseQuitLabel.text = ScotomaLocalization.Get("pause.quit", "게임 종료");
            if (victoryCreditsLabel != null) victoryCreditsLabel.text = ScotomaLocalization.Get("ending_credits.details", "상세 크레딧");
            RefreshEndingCreditsLabels();
            if (optionsTitleText != null) optionsTitleText.text = ScotomaLocalization.Get("options.title", "환경 설정");
            if (optionsSaveLabel != null) optionsSaveLabel.text = ScotomaLocalization.Get("options.save", "저장하기");
            if (optionsResetLabel != null) optionsResetLabel.text = ScotomaLocalization.Get("options.reset", "기본값 복원");
            if (optionsBackLabel != null) optionsBackLabel.text = ScotomaLocalization.Get("options.back", "돌아가기  [ESC]");
            ApplyLocalizedOptionsTabLabels();
        }

        private void ApplyLocalizedOptionsTabLabels()
        {
            if (optionsTabLabels[0] != null) optionsTabLabels[0].text = ScotomaLocalization.Get("options.tab_gameplay", "게임플레이 · 언어");
            if (optionsTabLabels[1] != null) optionsTabLabels[1].text = ScotomaLocalization.Get("options.tab_accessibility", "접근성 · 자막");
            if (optionsTabLabels[2] != null) optionsTabLabels[2].text = ScotomaLocalization.Get("options.tab_display", "디스플레이 · 그래픽");
            if (optionsTabLabels[3] != null) optionsTabLabels[3].text = ScotomaLocalization.Get("options.tab_audio", "오디오");
            if (optionsTabLabels[4] != null) optionsTabLabels[4].text = ScotomaLocalization.Get("options.tab_controls", "조작 · 시야");
            if (optionsTabLabels[5] != null) optionsTabLabels[5].text = ScotomaLocalization.Get("options.tab_bindings", "키 바인딩 · 게임패드");
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                HandleApplicationFocusLost();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                HandleApplicationFocusLost();
            }
        }

        /// <summary>
        /// Alt-Tab, OS 알림, 오버레이 등으로 애플리케이션 포커스를 잃었을 때
        /// 인게임 플레이 중이라면 자동으로 일시정지(Time.timeScale = 0)를 걸어 비활성 중 피격을 차단합니다.
        /// </summary>
        public void HandleApplicationFocusLost()
        {
            if (!Application.isPlaying) return;
            if (isOpen) return;
            if (DocumentReaderUI.IsReading || InventoryUI.IsOpen) return;
            if (FloorTransitionManager.Instance != null && FloorTransitionManager.Instance.IsTransitioning) return;
            if (RooftopEscapeController.IsEscapeSequenceRunning) return;
            if (!IsGameplayScene()) return;

            if (BreakerPuzzleUI.IsOpen)
            {
                BreakerPuzzleUI.Instance?.ForceCloseImmediate(false);
            }

            OpenPauseMenuInternal(false);
        }

        private void OnDestroy()
        {
            if (isOpen)
            {
                Time.timeScale = 1.0f;
                isOpen = false;
            }

            if (instance == this)
            {
                instance = null;
            }

            titleFont = null;
            bodyFont = null;

            if (brightnessProfile != null)
            {
                Destroy(brightnessProfile);
                brightnessProfile = null;
            }
            if (brightnessVolumeObj != null)
            {
                Destroy(brightnessVolumeObj);
                brightnessVolumeObj = null;
                brightnessVolume = null;
            }
        }

        private void SubscribeTransitionEvents()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm != null)
            {
                ftm.OnRooftopEscapeEndingTriggered -= HandleRooftopEscapeEnding;
                ftm.OnRooftopEscapeEndingTriggered += HandleRooftopEscapeEnding;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode loadMode)
        {
            SubscribeTransitionEvents();

            // 타이틀 씬(Main) 진입 시 모든 인게임 일시정지/엔딩 오버레이를 즉시 정리
            if (IsTitleScene(scene.name))
            {
                ForceCloseImmediate(false);
                return;
            }

            // 씬 전환 직후 일시정지/엔딩 오버레이가 열려 있다면 안전 해제
            if (mode != OverlayMode.VictoryEnding)
            {
                ForceCloseImmediate(false);
            }
        }

        private static bool IsTitleScene(string sceneName)
        {
            return sceneName == "Main" && FindAnyObjectByType<TitleMenuController>() != null;
        }

        private bool IsGameplayScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (IsTitleScene(active.name)) return false;
            return FindAnyObjectByType<PlayerController>() != null;
        }

        private void Update()
        {
            if (backdropCanvasGroup != null && backdropRoot != null && backdropRoot.activeSelf && backdropFadeAlpha < 0.999f)
            {
                if (ScotomaUserSettings.ReduceMotionSickness)
                {
                    backdropFadeAlpha = 1.0f;
                }
                else
                {
                    backdropFadeAlpha = Mathf.MoveTowards(backdropFadeAlpha, 1.0f, Time.unscaledDeltaTime * 7.5f);
                }
                backdropCanvasGroup.alpha = backdropFadeAlpha;
            }

            if (optionsFeedbackTimer > 0.0f)
            {
                optionsFeedbackTimer = Mathf.Max(0.0f, optionsFeedbackTimer - Time.unscaledDeltaTime);
                if (optionsFeedbackTimer <= 0.0f && optionsFeedbackText != null)
                {
                    optionsFeedbackText.text = string.Empty;
                }
            }

            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame ||
                BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame ||
                InventoryUI.IsOpen || Time.frameCount == InventoryUI.LastClosedFrame)
            {
                return;
            }

            if (FloorTransitionManager.Instance != null && FloorTransitionManager.Instance.IsTransitioning)
            {
                return;
            }

            if (FloorScenarioController.Instance != null && FloorScenarioController.Instance.IsDeathOrRespawnActive)
            {
                return;
            }

            if (RooftopEscapeController.IsEscapeSequenceRunning)
            {
                return;
            }

            if (mode == OverlayMode.EndingCredits)
            {
                UpdateEndingCredits();
                return;
            }

            bool pausePressed = ScotomaInput.PausePressedThisFrame();
            bool cancelPressed = isOpen && ScotomaInput.SecondaryCancelPressedThisFrame();
            if (pausePressed || cancelPressed)
            {
                if (mode == OverlayMode.ConfirmModal)
                {
                    CancelConfirmModal();
                    return;
                }

                if (mode == OverlayMode.VictoryEnding || mode == OverlayMode.GameOver)
                {
                    return;
                }

                if (mode == OverlayMode.Options || mode == OverlayMode.Archive || mode == OverlayMode.Credits)
                {
                    CloseSubPanel();
                    return;
                }

                if (mode == OverlayMode.PauseMain)
                {
                    ResumeGame();
                    return;
                }

                if (pausePressed && IsGameplayScene())
                {
                    OpenPauseMenu();
                }
            }
        }

        public void TogglePause()
        {
            if (DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen || mode == OverlayMode.VictoryEnding ||
                mode == OverlayMode.EndingCredits || mode == OverlayMode.GameOver) return;
            if (isOpen)
            {
                ResumeGame();
            }
            else if (IsGameplayScene())
            {
                OpenPauseMenu();
            }
        }

        public void OpenPauseMenu()
        {
            OpenPauseMenuInternal(true);
        }

        private void OpenPauseMenuInternal(bool playClickSound)
        {
            if (!IsGameplayScene()) return;
            if (mode == OverlayMode.VictoryEnding || mode == OverlayMode.EndingCredits || mode == OverlayMode.GameOver) return;

            EnsureEventSystemExists();

            if (!isOpen)
            {
                previousTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1.0f;
                Time.timeScale = 0.0f;
            }

            isOpen = true;
            ApplyPlayerAndCursorForMenu(true);
            RefreshPauseStatusSummary();
            if (pauseRestartFloorButton != null)
            {
                bool supportsFloorRestart = SceneManager.GetActiveScene().name != "Rooftop_Helipad";
                pauseRestartFloorButton.gameObject.SetActive(supportsFloorRestart);
            }
            SetOverlayMode(OverlayMode.PauseMain);
            if (playClickSound)
            {
                PlayUiClick(1.0f);
            }
        }

        public void OpenOptionsTab()
        {
            if (!isOpen)
            {
                OpenPauseMenu();
            }

            optionsSavedSnapshot = ScotomaUserSettings.CaptureSnapshot();
            hasOptionsSnapshot = true;
            ClearOptionsFeedback();
            RefreshOptionControlsFromSettings();
            SetOverlayMode(OverlayMode.Options);
            SelectOptionsTab(ScotomaSettingsCategory.GameplayLanguageDiagnostics, false);
            PlayUiClick(1.04f);
        }

        public void OpenArchiveTab()
        {
            if (!isOpen)
            {
                OpenPauseMenu();
            }

            InventoryUI inv = InventoryUI.EnsureInstance();
            if (inv != null)
            {
                if (pauseMainPanel != null) pauseMainPanel.SetActive(false);
                inv.OpenFromPauseMenu(InventoryUI.InventoryTab.CompletedClues, () =>
                {
                    if (isOpen && mode == OverlayMode.PauseMain && pauseMainPanel != null)
                    {
                        pauseMainPanel.SetActive(true);
                        SelectDefaultFocusForMode(OverlayMode.PauseMain);
                    }
                });
                PlayUiClick(1.04f);
                return;
            }

            RebuildArchiveList();
            SetOverlayMode(OverlayMode.Archive);
            PlayUiClick(1.04f);
        }

        public void OpenCreditsTab()
        {
            creditsReturnMode = mode == OverlayMode.VictoryEnding || mode == OverlayMode.EndingCredits
                ? mode : OverlayMode.PauseMain;
            if (!isOpen)
            {
                OpenPauseMenu();
            }

            SetOverlayMode(OverlayMode.Credits);
            if (creditsScrollRect != null) creditsScrollRect.verticalNormalizedPosition = 1.0f;
            PlayUiClick(1.04f);
        }

        /// <summary>
        /// 타이틀 메뉴(Main.unity)에서 게임 시작 전 전체 PC 디스플레이·그래픽·음량·조작 옵션을 열람할 때 사용합니다(G3-02).
        /// </summary>
        public void OpenStandaloneOptions(Action onClosed)
        {
            EnsureEventSystemExists();
            standaloneFromTitle = true;
            onStandaloneClosedCallback = onClosed;
            isOpen = true;
            optionsSavedSnapshot = ScotomaUserSettings.CaptureSnapshot();
            hasOptionsSnapshot = true;
            ClearOptionsFeedback();
            RefreshOptionControlsFromSettings();
            SetOverlayMode(OverlayMode.Options);
            SelectOptionsTab(ScotomaSettingsCategory.GameplayLanguageDiagnostics, false);
            PlayUiClick(1.04f);
        }

        /// <summary>
        /// 타이틀 메뉴(Main.unity)에서 CC BY 4.0 / SIL OFL 1.1 크레딧 및 라이선스 고지 화면을 열람할 때 사용합니다(G6-02).
        /// </summary>
        public void OpenStandaloneCredits(Action onClosed)
        {
            EnsureEventSystemExists();
            creditsReturnMode = OverlayMode.PauseMain;
            standaloneFromTitle = true;
            onStandaloneClosedCallback = onClosed;
            isOpen = true;
            SetOverlayMode(OverlayMode.Credits);
            if (creditsScrollRect != null) creditsScrollRect.verticalNormalizedPosition = 1.0f;
            PlayUiClick(1.04f);
        }

        private void CloseSubPanel()
        {
            if (mode == OverlayMode.Options)
            {
                if (ScotomaInput.IsRebinding || activeRebindIndex >= 0)
                {
                    ScotomaInput.CancelInteractiveRebind();
                    activeRebindIndex = -1;
                }

                if (hasOptionsSnapshot)
                {
                    ScotomaUserSettings.RestoreSnapshot(in optionsSavedSnapshot, true);
                    hasOptionsSnapshot = false;
                    RefreshOverlayFontsForCurrentLanguage();
                    ApplyLocalizedLabels();
                    RefreshOptionControlsFromSettings();
                }

                ClearOptionsFeedback();
            }

            PlayUiClick(0.95f);

            if (standaloneFromTitle)
            {
                Action cb = onStandaloneClosedCallback;
                standaloneFromTitle = false;
                onStandaloneClosedCallback = null;
                isOpen = false;
                lastClosedFrame = Time.frameCount;
                SetOverlayMode(OverlayMode.Closed);
                cb?.Invoke();
                return;
            }

            SetOverlayMode(mode == OverlayMode.Credits ? creditsReturnMode : OverlayMode.PauseMain);
        }

        public void SelectOptionsTab(ScotomaSettingsCategory tab, bool playClick = true)
        {
            if (ScotomaInput.IsRebinding || activeRebindIndex >= 0)
            {
                ScotomaInput.CancelInteractiveRebind();
                activeRebindIndex = -1;
                RefreshRebindButtonLabels();
            }

            activeOptionsTab = tab;
            int activeIdx = (int)tab;

            for (int i = 0; i < OptionsTabCount; i++)
            {
                if (optionsTabPanels[i] != null)
                {
                    optionsTabPanels[i].SetActive(i == activeIdx);
                }
                if (optionsTabRows[i] != null)
                {
                    optionsTabRows[i].SetActiveState(i == activeIdx);
                }
            }

            if (optionsScrollRect != null)
            {
                if (optionsScrollRect.content != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(optionsScrollRect.content);
                }
                optionsScrollRect.verticalNormalizedPosition = 1.0f;
            }

            if (mode == OverlayMode.Options && EventSystem.current != null)
            {
                GameObject focusTarget = (activeIdx >= 0 && activeIdx < OptionsTabCount && optionsTabFirstFocusTargets[activeIdx] != null && optionsTabFirstFocusTargets[activeIdx].activeInHierarchy)
                    ? optionsTabFirstFocusTargets[activeIdx]
                    : (activeIdx >= 0 && activeIdx < OptionsTabCount && optionsTabButtons[activeIdx] != null ? optionsTabButtons[activeIdx].gameObject : null);
                if (focusTarget != null && focusTarget.activeInHierarchy)
                {
                    EventSystem.current.SetSelectedGameObject(focusTarget);
                }
            }

            if (playClick)
            {
                PlayUiClick(1.03f);
            }
        }

        public void TriggerSaveOptions() => OnSaveOptionsClicked();
        public void TriggerResetActiveOptionsTab() => OnResetOptionsClicked();
        public void TriggerBackFromOptions() => CloseSubPanel();

        private void ClearOptionsFeedback()
        {
            optionsFeedbackTimer = 0.0f;
            if (optionsFeedbackText != null)
            {
                optionsFeedbackText.text = string.Empty;
            }
        }

        private void ShowOptionsFeedback(string message, float durationSeconds = 2.4f)
        {
            if (optionsFeedbackText != null)
            {
                optionsFeedbackText.text = message ?? string.Empty;
            }
            optionsFeedbackTimer = durationSeconds;
        }

        public void ResumeGame()
        {
            if (!isOpen) return;

            ScotomaUserSettings.Save();
            isOpen = false;
            lastClosedFrame = Time.frameCount;
            mode = OverlayMode.Closed;

            if (backdropRoot != null)
            {
                backdropRoot.SetActive(false);
            }

            Time.timeScale = previousTimeScale > 0.001f ? previousTimeScale : 1.0f;
            ApplyPlayerAndCursorForMenu(false);
            PlayUiClick(0.92f);
        }

        public void ShowEscapeEnding()
        {
            PrepareEndingOverlay();
            RefreshVictorySummary();
            SetOverlayMode(OverlayMode.VictoryEnding);
        }

        private void PrepareEndingOverlay()
        {
            EnsureEventSystemExists();
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            BreakerPuzzleUI.Instance?.ForceCloseImmediate(false);
            InventoryUI.Instance?.ForceCloseImmediate(false);

            onGameOverRetryCallback = null;
            isOpen = true;
            previousTimeScale = 1.0f;
            Time.timeScale = 0.0f;
            ApplyPlayerAndCursorForMenu(true);
        }

        /// <summary>
        /// 괴물에게 포착되어 사망했을 때 전용 GameOver 오버레이를 표시하고
        /// 사망 사유와 체크포인트 재도전 / 타이틀 복귀 선택지를 제공합니다.
        /// </summary>
        public void ShowGameOver(string causeOfDeath, Action onRetryCheckpoint)
        {
            EnsureEventSystemExists();
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            BreakerPuzzleUI.Instance?.ForceCloseImmediate(false);
            InventoryUI.Instance?.ForceCloseImmediate(false);

            onGameOverRetryCallback = onRetryCheckpoint;
            isOpen = true;
            previousTimeScale = 1.0f;
            Time.timeScale = 0.0f;
            ApplyPlayerAndCursorForMenu(true);
            RefreshGameOverSummary(causeOfDeath);
            SetOverlayMode(OverlayMode.GameOver);
        }

        public void TriggerGameOverRetry()
        {
            OnGameOverRetryClicked();
        }

        public void ForceCloseImmediate(bool relockCursor = false)
        {
            if (ScotomaInput.IsRebinding || activeRebindIndex >= 0)
            {
                ScotomaInput.CancelInteractiveRebind();
                activeRebindIndex = -1;
            }
            if (isOpen)
            {
                isOpen = false;
                lastClosedFrame = Time.frameCount;
                Time.timeScale = 1.0f;
            }

            mode = OverlayMode.Closed;
            standaloneFromTitle = false;
            onStandaloneClosedCallback = null;
            onGameOverRetryCallback = null;
            pendingConfirmAction = null;
            hasOptionsSnapshot = false;
            ClearOptionsFeedback();
            if (backdropRoot != null)
            {
                backdropRoot.SetActive(false);
            }

            if (relockCursor)
            {
                ApplyPlayerAndCursorForMenu(false);
            }
        }

        private void HandleRooftopEscapeEnding()
        {
            ShowEndingCredits();
        }

        private void SetOverlayMode(OverlayMode nextMode)
        {
            OverlayMode previousMode = mode;
            if (nextMode != OverlayMode.Options && (ScotomaInput.IsRebinding || activeRebindIndex >= 0))
            {
                ScotomaInput.CancelInteractiveRebind();
                activeRebindIndex = -1;
            }
            mode = nextMode;
            bool visible = nextMode != OverlayMode.Closed;
            if (backdropImage != null && visible)
            {
                backdropImage.sprite = nextMode == OverlayMode.PauseMain
                    ? ScotomaUiTheme.GetLeftDarkroomScrimSprite()
                    : ScotomaUiTheme.GetVignetteBackdropSprite();
                backdropImage.color = Color.white;
            }
            if (backdropRoot != null)
            {
                backdropRoot.SetActive(visible);
                if (visible && previousMode == OverlayMode.Closed && backdropCanvasGroup != null)
                {
                    backdropFadeAlpha = ScotomaUserSettings.ReduceMotionSickness ? 1.0f : 0.0f;
                    backdropCanvasGroup.alpha = backdropFadeAlpha;
                }
            }
            if (pauseMainPanel != null) pauseMainPanel.SetActive(nextMode == OverlayMode.PauseMain);
            if (optionsPanel != null) optionsPanel.SetActive(nextMode == OverlayMode.Options);
            if (archivePanel != null) archivePanel.SetActive(nextMode == OverlayMode.Archive);
            if (victoryPanel != null) victoryPanel.SetActive(nextMode == OverlayMode.VictoryEnding);
            if (gameOverPanel != null) gameOverPanel.SetActive(nextMode == OverlayMode.GameOver);
            if (creditsPanel != null) creditsPanel.SetActive(nextMode == OverlayMode.Credits);
            if (confirmModalPanel != null) confirmModalPanel.SetActive(nextMode == OverlayMode.ConfirmModal);
            if (endingCreditsPanel != null) endingCreditsPanel.SetActive(nextMode == OverlayMode.EndingCredits);

            SelectDefaultFocusForMode(nextMode);
        }

        private void SelectDefaultFocusForMode(OverlayMode targetMode)
        {
            if (EventSystem.current == null || targetMode == OverlayMode.Closed) return;

            GameObject target = null;
            switch (targetMode)
            {
                case OverlayMode.PauseMain:
                    target = pauseResumeButton != null ? pauseResumeButton.gameObject : null;
                    break;
                case OverlayMode.Options:
                    int activeTabIdx = (int)activeOptionsTab;
                    target = (activeTabIdx >= 0 && activeTabIdx < OptionsTabCount && optionsTabFirstFocusTargets[activeTabIdx] != null && optionsTabFirstFocusTargets[activeTabIdx].activeInHierarchy)
                        ? optionsTabFirstFocusTargets[activeTabIdx]
                        : (optionsFirstControlButton != null ? optionsFirstControlButton.gameObject : null);
                    break;
                case OverlayMode.Archive:
                    target = (archiveRowObjects.Count > 0 && archiveRowObjects[0] != null)
                        ? archiveRowObjects[0]
                        : (archiveBackButton != null ? archiveBackButton.gameObject : null);
                    break;
                case OverlayMode.Credits:
                    target = creditsBackButton != null ? creditsBackButton.gameObject : null;
                    break;
                case OverlayMode.VictoryEnding:
                    target = victoryPrimaryButton != null ? victoryPrimaryButton.gameObject : null;
                    break;
                case OverlayMode.EndingCredits:
                    target = endingCreditsSkipButton != null ? endingCreditsSkipButton.gameObject : null;
                    break;
                case OverlayMode.GameOver:
                    target = gameOverPrimaryButton != null ? gameOverPrimaryButton.gameObject : null;
                    break;
                case OverlayMode.ConfirmModal:
                    target = confirmCancelButton != null ? confirmCancelButton.gameObject : null;
                    break;
            }

            if (target != null && target.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(target);
            }
        }

        public void OpenConfirmModal(string title, string body, string acceptLabel, Action onConfirm)
        {
            if (mode == OverlayMode.Closed) return;
            confirmReturnMode = mode == OverlayMode.ConfirmModal ? confirmReturnMode : mode;
            pendingConfirmAction = onConfirm;
            if (confirmTitleText != null) confirmTitleText.text = title;
            if (confirmBodyText != null) confirmBodyText.text = body;
            if (confirmAcceptLabel != null) confirmAcceptLabel.text = string.IsNullOrEmpty(acceptLabel) ? "확인" : acceptLabel;
            SetOverlayMode(OverlayMode.ConfirmModal);
            PlayUiClick(0.98f);
        }

        public void CancelConfirmModal()
        {
            if (mode != OverlayMode.ConfirmModal) return;
            pendingConfirmAction = null;
            OverlayMode backMode = confirmReturnMode == OverlayMode.ConfirmModal ? OverlayMode.PauseMain : confirmReturnMode;
            SetOverlayMode(backMode);
            PlayUiClick(0.94f);
        }

        public void AcceptConfirmModal()
        {
            if (mode != OverlayMode.ConfirmModal) return;
            Action action = pendingConfirmAction;
            pendingConfirmAction = null;
            action?.Invoke();
        }

        private void ApplyPlayerAndCursorForMenu(bool menuOpened)
        {
            Cursor.lockState = menuOpened ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = menuOpened;
            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                BasementMapTraversal traversal = player.GetComponent<BasementMapTraversal>();
                player.CanMove = !menuOpened && (traversal == null || !traversal.IsBusy);
            }
        }

        private static void EnsureEventSystemExists()
        {
            ScotomaInput.EnsureEventSystemInputModule();
        }

        private void RefreshPauseStatusSummary()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            int readCount = DocumentReaderUI.Instance != null ? DocumentReaderUI.Instance.ReadDocumentCount : 0;

            string floorLabel = ResolveCurrentFloorLabel();
            string timeLabel = FormatTime(ftm != null ? ftm.RunElapsedSeconds : Time.timeSinceLevelLoad);

            string items = BuildInventorySummary(ftm);
            string diffTag = ScotomaUserSettings.CurrentDifficultyProfile.ShortTag;
            if (pauseStatusText != null)
            {
                pauseStatusText.text = $"{floorLabel}  |  난이도: {diffTag}  |  경과 {timeLabel}  |  단서 {readCount}/{TotalClueCount}\n보유 장비: {items}";
            }

            if (archiveButtonLabel != null)
            {
                archiveButtonLabel.text = $"수집 단서 기록 ({readCount} / {TotalClueCount})";
            }
        }

        private void RefreshVictorySummary()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            int readCount = DocumentReaderUI.Instance != null ? DocumentReaderUI.Instance.ReadDocumentCount : 0;
            float elapsed = ftm != null ? ftm.RunElapsedSeconds : Time.timeSinceLevelLoad;
            bool monsterDefeated = ftm != null && ftm.Progress.IsMonsterDefeated;
            int deaths = ftm != null ? ftm.DeathCountThisRun : 0;

            ScotomaRunClearRecord record = (ftm != null && ftm.HasLastClearRecord)
                ? ftm.LastClearRecord
                : ScotomaRunRanking.Evaluate(
                    elapsed,
                    ScotomaUserSettings.Difficulty,
                    readCount,
                    TotalClueCount,
                    deaths,
                    monsterDefeated);

            string timeLabel = FormatTime(record.ClearElapsedSeconds);
            string diffName = ScotomaDifficulty.GetProfile(record.Difficulty).DisplayName;
            string bestLabel = string.Empty;
            if (ScotomaSaveSystem.TryLoadCareerRecords(out CareerRecordsData career) && career != null && career.BestClearTimeSeconds > 0.0f)
            {
                bestLabel = $"   |   개인 최고:  {FormatTime(career.BestClearTimeSeconds)}";
            }

            if (victoryStampText != null)
            {
                victoryStampText.text = record.EndingType == ScotomaEndingType.TrueEnding_FullArchive
                    ? "TRUE ENDING // PROJECT SCOTOMA EXPOSED"
                    : record.EndingType == ScotomaEndingType.NightmareSurvivor
                        ? "NIGHTMARE SURVIVOR // CONTAINMENT BREACHED"
                        : "ESCAPE CONFIRMED // ROOFTOP HELIPAD";
            }

            if (victoryTitleText != null)
            {
                victoryTitleText.text = ScotomaRunRanking.GetEndingTitle(record.EndingType);
            }

            if (victoryNarrativeText != null)
            {
                victoryNarrativeText.text = ScotomaRunRanking.GetEndingNarrative(record.EndingType);
            }

            if (victoryRankText != null)
            {
                victoryRankText.text = $"{ScotomaRunRanking.GetRankBadgeText(record.Rank)}   ·   {(record.IsZeroDeath ? "NO-DEATH CLEAR" : $"사망 {record.DeathCount}회")}";
                victoryRankText.color = ScotomaRunRanking.GetRankAccentColor(record.Rank);
            }

            if (victoryStatsText != null)
            {
                string rewardLine = record.IsTrueEnding
                    ? "해금 보상:  기밀 부록 #09 (타이틀 → 격리 기록 열람 가능) · 타임어택 모드"
                    : "해금 힌트:  단서 8/8 수집 + 변이체 처치 시 진엔딩 및 기밀 부록 해금";
                victoryStatsText.text =
                    $"난이도:  {diffName}   |   탈출 시간:  {timeLabel}{bestLabel}\n" +
                    $"수집 단서:  {record.CollectedClueCount} / {record.TotalClueCount}   |   변이체 처치:  {(record.MonsterDefeated ? "완료 (NC-7)" : "우회")}\n" +
                    rewardLine;
            }
        }

        private void RefreshGameOverSummary(string causeOfDeath)
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            int readCount = DocumentReaderUI.Instance != null ? DocumentReaderUI.Instance.ReadDocumentCount : 0;
            string floorLabel = ResolveCurrentFloorLabel();
            string timeLabel = FormatTime(ftm != null ? ftm.RunElapsedSeconds : Time.timeSinceLevelLoad);

            if (gameOverReasonText != null)
            {
                gameOverReasonText.text = string.IsNullOrEmpty(causeOfDeath)
                    ? "변이체의 시야에 포착되었습니다.\n정면 사각지대(±20°)와 엄폐물을 활용해 다시 도전하세요."
                    : causeOfDeath;
            }

            if (gameOverStatsText != null)
            {
                string diffTag = ScotomaUserSettings.CurrentDifficultyProfile.ShortTag;
                gameOverStatsText.text =
                    $"위치:  {floorLabel}   |   난이도:  {diffTag}\n" +
                    $"경과 시간:  {timeLabel}   |   수집 단서:  {readCount} / {TotalClueCount}\n" +
                    "※ 체크포인트 재도전 시 이 층에서 얻은 아이템과 미완성 조각은 초기화됩니다. (완성 단서는 유지)";
            }
        }

        private static string ResolveCurrentFloorLabel()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            switch (sceneName)
            {
                case "Entrance_Lobby": return "1F 메인 로비 / B1 전기실";
                case "Floor2_ResearchLab": return "2F 연구원 업무실";
                case "Floor3_ExperimentLab": return "3F 약물 임상 실험실";
                case "Floor4_PatientWard": return "4F 피실험자 병동";
                case "Rooftop_Helipad": return "RF 옥상 헬기장";
                default: return sceneName;
            }
        }

        private static string BuildInventorySummary(FloorTransitionManager ftm)
        {
            if (ftm == null) return "없음";
            RunProgressState p = ftm.Progress;
            List<string> list = new List<string>(7);
            if (p.HasBasementDoorKey) list.Add("지하실 열쇠");
            if (p.HasLobby1FKeycard) list.Add("1F 키카드");
            if (p.HasFloor2To3FKeycard) list.Add("3F 키카드");
            if (p.HasFloor3To4FKeycard) list.Add("4F 키카드");
            if (p.HasNecrosisSyringe) list.Add("괴사 주사기");
            if (p.HasMainEntrancePass) list.Add("정문 마스터 패스");
            if (p.HasRooftopEscapeKey) list.Add("옥상 열쇠");
            return list.Count > 0 ? string.Join(", ", list) : "없음";
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }

        #region Menu Actions

        private void OnGameOverRetryClicked()
        {
            PlayUiClick(0.98f);
            Action retryCallback = onGameOverRetryCallback;
            onGameOverRetryCallback = null;

            ForceCloseImmediate(true);

            if (retryCallback != null)
            {
                retryCallback.Invoke();
                return;
            }

            if (FloorScenarioController.Instance != null)
            {
                FloorScenarioController.Instance.RestartCurrentFloorCheckpoint();
                return;
            }
        }

        public void RequestRestartCurrentFloor()
        {
            OpenConfirmModal(
                "체크포인트 재시작",
                "현재 층의 진행 상태가 체크포인트로 초기화됩니다.\n재시작할까요?",
                "재시작",
                ExecuteRestartCurrentFloor);
        }

        public void RequestRestartFromLobby()
        {
            OpenConfirmModal(
                "처음부터 다시 시작",
                "현재 진행 상황과 체크포인트가 초기화되고 1층 로비부터 시작합니다.\n계속할까요?",
                "처음부터 시작",
                ExecuteRestartFromLobby);
        }

        public void RequestReturnToTitle()
        {
            OpenConfirmModal(
                "타이틀 메뉴로 돌아가기",
                "저장되지 않은 현재 구간 진행 내용이 손실될 수 있습니다.\n타이틀 메뉴로 돌아갈까요?",
                "타이틀로 이동",
                ExecuteReturnToTitle);
        }

        public void RequestQuitGame()
        {
            OpenConfirmModal(
                "게임 종료",
                "연구시설을 떠나 게임을 종료할까요?",
                "게임 종료",
                ExecuteQuitGame);
        }

        private void ExecuteRestartCurrentFloor()
        {
            PlayUiClick(0.96f);
            ResumeGame();

            if (FloorScenarioController.Instance != null)
            {
                FloorScenarioController.Instance.RestartCurrentFloorCheckpoint();
                return;
            }

            if (LobbyPowerAndPuzzleController.Instance != null)
            {
                LobbyPowerAndPuzzleController.Instance.RestartCurrentFloorFromSnapshot();
                return;
            }
        }

        private void ExecuteRestartFromLobby()
        {
            PlayUiClick(0.95f);
            ScotomaUserSettings.Save();
            ForceCloseImmediate(false);

            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.RestartFromLobby1F();
            }
            else
            {
                Time.timeScale = 1.0f;
                SceneManager.LoadScene("Entrance_Lobby");
            }
        }

        private void ExecuteReturnToTitle()
        {
            bool wasGameOver = mode == OverlayMode.GameOver;
            PlayUiClick(0.92f);
            ScotomaUserSettings.Save();
            ForceCloseImmediate(false);

            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.ReturnToTitleMenu(!wasGameOver);
            }
            else
            {
                Time.timeScale = 1.0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("Main");
            }
        }

        private void ExecuteQuitGame()
        {
            if (mode != OverlayMode.GameOver && mode != OverlayMode.VictoryEnding && mode != OverlayMode.EndingCredits &&
                SceneManager.GetActiveScene().name != "Main")
            {
                FloorTransitionManager.Instance?.SaveCurrentCheckpoint();
            }
            ScotomaUserSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnSaveOptionsClicked()
        {
            if (ScotomaInput.IsRebinding || activeRebindIndex >= 0)
            {
                ScotomaInput.CancelInteractiveRebind();
                activeRebindIndex = -1;
                RefreshRebindButtonLabels();
            }

            ScotomaUserSettings.Save();
            optionsSavedSnapshot = ScotomaUserSettings.CaptureSnapshot();
            hasOptionsSnapshot = true;
            ShowOptionsFeedback(ScotomaLocalization.Get("options.saved_feedback", "설정이 저장되었습니다."));
            PlayUiClick(1.10f);
        }

        private void OnResetOptionsClicked()
        {
            if (activeOptionsTab == ScotomaSettingsCategory.KeyBindings)
            {
                ScotomaInput.ResetAllBindings();
                activeRebindIndex = -1;
            }
            else
            {
                ScotomaUserSettings.ResetCategoryToDefaults(activeOptionsTab, false);
                if (activeOptionsTab == ScotomaSettingsCategory.GameplayLanguageDiagnostics)
                {
                    RefreshOverlayFontsForCurrentLanguage();
                    ApplyLocalizedLabels();
                }
            }

            RefreshOptionControlsFromSettings();
            ClearOptionsFeedback();
            PlayUiClick(1.06f);
        }

        private void OnRebindActionClicked(int index)
        {
            if (index < 0 || index >= rebindButtonTexts.Length) return;
            ScotomaRebindableAction target = (ScotomaRebindableAction)index;
            activeRebindIndex = index;
            RefreshRebindButtonLabels();
            PlayUiClick(1.02f);

            ScotomaInput.StartInteractiveRebind(target, (succeeded, display) =>
            {
                activeRebindIndex = -1;
                RefreshRebindButtonLabels();
                PlayUiClick(succeeded ? 1.12f : 0.88f);
            });
        }

        private void OnResetKeyBindingsClicked()
        {
            ScotomaInput.ResetAllBindings();
            activeRebindIndex = -1;
            RefreshRebindButtonLabels();
            PlayUiClick(1.06f);
        }

        private void RefreshRebindButtonLabels()
        {
            for (int i = 0; i < rebindButtonTexts.Length; i++)
            {
                Text label = rebindButtonTexts[i];
                if (label == null) continue;
                if (activeRebindIndex == i)
                {
                    label.text = "키 입력 대기 중...  [ESC 취소]";
                }
                else
                {
                    label.text = "[" + ScotomaInput.GetBindingDisplayName((ScotomaRebindableAction)i) + "]";
                }
            }
        }

        private void OnToggleInvertYClicked()
        {
            ScotomaUserSettings.InvertY = !ScotomaUserSettings.InvertY;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void OnCycleDisplayClicked()
        {
            int count = ScotomaUserSettings.GetAvailableDisplayCount();
            if (count <= 1)
            {
                PlayUiClick(0.92f);
                return;
            }
            ScotomaUserSettings.TargetDisplayIndex = (ScotomaUserSettings.TargetDisplayIndex + 1) % count;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.04f);
        }

        private void OnCycleResolutionClicked()
        {
            Vector2Int[] list = ScotomaUserSettings.GetAvailableResolutions();
            if (list == null || list.Length == 0) return;

            int curIdx = 0;
            int curW = ScotomaUserSettings.ResolutionWidth;
            int curH = ScotomaUserSettings.ResolutionHeight;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].x == curW && list[i].y == curH)
                {
                    curIdx = i;
                    break;
                }
            }

            Vector2Int next = list[(curIdx + 1) % list.Length];
            ScotomaUserSettings.SetResolution(next.x, next.y);
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.04f);
        }

        private void OnCycleWindowModeClicked()
        {
            FullScreenMode cur = ScotomaUserSettings.WindowMode;
            FullScreenMode next = cur == FullScreenMode.ExclusiveFullScreen
                ? FullScreenMode.FullScreenWindow
                : cur == FullScreenMode.FullScreenWindow
                    ? FullScreenMode.Windowed
                    : FullScreenMode.ExclusiveFullScreen;
            ScotomaUserSettings.WindowMode = next;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.04f);
        }

        private void OnToggleVSyncClicked()
        {
            ScotomaUserSettings.VSyncEnabled = !ScotomaUserSettings.VSyncEnabled;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void OnCycleFpsCapClicked()
        {
            int[] presets = ScotomaUserSettings.FpsCapPresets;
            int curIdx = Array.IndexOf(presets, ScotomaUserSettings.TargetFpsCap);
            if (curIdx < 0) curIdx = 0;
            ScotomaUserSettings.TargetFpsCap = presets[(curIdx + 1) % presets.Length];
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.04f);
        }

        private void OnCycleQualityLevelClicked()
        {
            string[] names = QualitySettings.names;
            if (names == null || names.Length == 0) return;
            ScotomaUserSettings.QualityLevel = (ScotomaUserSettings.QualityLevel + 1) % names.Length;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.04f);
        }

        private void OnCycleDifficultyClicked()
        {
            ScotomaUserSettings.Difficulty = ScotomaDifficulty.Next(ScotomaUserSettings.Difficulty);
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.04f);
        }

        private void OnToggleReduceMotionClicked()
        {
            ScotomaUserSettings.ReduceMotionSickness = !ScotomaUserSettings.ReduceMotionSickness;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void OnCycleColorblindModeClicked()
        {
            ScotomaUserSettings.ColorblindMode = ScotomaUserSettings.NextColorblindMode(ScotomaUserSettings.ColorblindMode);
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.04f);
        }

        private void OnToggleClosedCaptionsClicked()
        {
            ScotomaUserSettings.ClosedCaptionsEnabled = !ScotomaUserSettings.ClosedCaptionsEnabled;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void OnToggleContextPromptsClicked()
        {
            ScotomaUserSettings.ShowContextPrompts = !ScotomaUserSettings.ShowContextPrompts;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void OnToggleOnboardingHintsClicked()
        {
            ScotomaUserSettings.OnboardingHintsEnabled = !ScotomaUserSettings.OnboardingHintsEnabled;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void OnToggleMinimalHudClicked()
        {
            ScotomaUserSettings.ShowMinimalHud = !ScotomaUserSettings.ShowMinimalHud;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void OnCycleLanguageClicked()
        {
            ScotomaUserSettings.Language = ScotomaLocalization.NextLanguage(ScotomaUserSettings.Language);
            RefreshOverlayFontsForCurrentLanguage();
            ApplyLocalizedLabels();
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.04f);
        }

        private void OnToggleCrashDiagnosticsClicked()
        {
            ScotomaUserSettings.CrashDiagnosticsEnabled = !ScotomaUserSettings.CrashDiagnosticsEnabled;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void OnToggleSpeedrunTimerClicked()
        {
            ScotomaUserSettings.ShowSpeedrunTimer = !ScotomaUserSettings.ShowSpeedrunTimer;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
        }

        private void InitializeRuntimeBrightnessVolume()
        {
            if (brightnessVolumeObj != null) return;

            brightnessVolumeObj = new GameObject("Scotoma_RuntimeBrightnessVolume");
            brightnessVolumeObj.transform.SetParent(transform, false);
            brightnessVolume = brightnessVolumeObj.AddComponent<Volume>();
            brightnessVolume.isGlobal = true;
            brightnessVolume.priority = 110.0f;
            brightnessVolume.weight = 1.0f;

            brightnessProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            brightnessProfile.name = "Runtime_UserBrightness_Profile";
            brightnessColorAdjustments = brightnessProfile.Add<ColorAdjustments>(true);
            brightnessColorAdjustments.postExposure.Override(0.0f);
            brightnessVolume.sharedProfile = brightnessProfile;
            brightnessVolume.enabled = false;
        }

        private void ApplyBrightnessExposure()
        {
            if (brightnessVolume == null || brightnessColorAdjustments == null) return;

            float ev = ScotomaUserSettings.BrightnessExposure;
            bool active = Mathf.Abs(ev) >= 0.01f;
            brightnessVolume.enabled = active;
            if (active)
            {
                brightnessColorAdjustments.postExposure.value = ev;
            }
        }

        private void RefreshOptionControlsFromSettings()
        {
            suppressSliderCallbacks = true;

            float master = ScotomaUserSettings.MasterVolume;
            float sfx = ScotomaUserSettings.SfxVolume;
            float amb = ScotomaUserSettings.AmbienceVolume;
            float sens = ScotomaUserSettings.MouseSensitivity;
            float fov = ScotomaUserSettings.FieldOfView;
            bool invY = ScotomaUserSettings.InvertY;
            float brightness = ScotomaUserSettings.BrightnessExposure;

            if (masterVolumeSlider != null) masterVolumeSlider.value = master;
            if (masterVolumeValueText != null) masterVolumeValueText.text = Mathf.RoundToInt(master * 100.0f) + "%";

            if (sfxVolumeSlider != null) sfxVolumeSlider.value = sfx;
            if (sfxVolumeValueText != null) sfxVolumeValueText.text = Mathf.RoundToInt(sfx * 100.0f) + "%";

            if (ambienceVolumeSlider != null) ambienceVolumeSlider.value = amb;
            if (ambienceVolumeValueText != null) ambienceVolumeValueText.text = Mathf.RoundToInt(amb * 100.0f) + "%";

            if (sensitivitySlider != null) sensitivitySlider.value = sens;
            if (sensitivityValueText != null) sensitivityValueText.text = sens.ToString("F1");

            if (fovSlider != null) fovSlider.value = fov;
            if (fovValueText != null) fovValueText.text = Mathf.RoundToInt(fov) + "°";

            if (invertYButtonText != null) invertYButtonText.text = invY ? "켜짐 (ON)" : "꺼짐 (OFF)";

            if (displayButtonText != null)
            {
                displayButtonText.text = ScotomaUserSettings.GetDisplayLabel(ScotomaUserSettings.TargetDisplayIndex);
            }
            if (resolutionButtonText != null)
            {
                resolutionButtonText.text = $"{ScotomaUserSettings.ResolutionWidth} × {ScotomaUserSettings.ResolutionHeight}";
            }
            if (windowModeButtonText != null)
            {
                windowModeButtonText.text = ScotomaUserSettings.GetWindowModeLabel(ScotomaUserSettings.WindowMode);
            }
            if (vsyncButtonText != null)
            {
                vsyncButtonText.text = ScotomaUserSettings.VSyncEnabled ? "켜짐 (VSync ON)" : "꺼짐 (VSync OFF)";
            }
            if (fpsCapButtonText != null)
            {
                fpsCapButtonText.text = ScotomaUserSettings.GetFpsCapLabel(ScotomaUserSettings.TargetFpsCap);
            }
            if (qualityButtonText != null)
            {
                string[] qNames = QualitySettings.names;
                int qIdx = Mathf.Clamp(ScotomaUserSettings.QualityLevel, 0, Mathf.Max(0, qNames.Length - 1));
                qualityButtonText.text = qNames.Length > 0 ? qNames[qIdx] : "기본";
            }
            if (brightnessSlider != null) brightnessSlider.value = brightness;
            if (brightnessValueText != null) brightnessValueText.text = (brightness >= 0.0f ? "+" : "") + brightness.ToString("F2") + " EV";

            ScotomaDifficultyProfile diff = ScotomaUserSettings.CurrentDifficultyProfile;
            if (difficultyButtonText != null) difficultyButtonText.text = diff.DisplayName;
            if (difficultySummaryText != null) difficultySummaryText.text = diff.SummaryText;

            if (reduceMotionButtonText != null) reduceMotionButtonText.text = ScotomaUserSettings.ReduceMotionSickness ? "켜짐 (흔들림/왜곡 감소)" : "꺼짐 (기본)";
            if (colorblindButtonText != null) colorblindButtonText.text = ScotomaUserSettings.GetColorblindModeLabel(ScotomaUserSettings.ColorblindMode);
            if (closedCaptionsButtonText != null) closedCaptionsButtonText.text = ScotomaUserSettings.ClosedCaptionsEnabled ? "켜짐 (환경음 자막 ON)" : "꺼짐 (OFF)";
            if (contextPromptsButtonText != null) contextPromptsButtonText.text = ScotomaUserSettings.ShowContextPrompts ? "켜짐 ([E] 프롬프트 표시)" : "꺼짐 (순수 조준점)";
            if (onboardingHintsButtonText != null) onboardingHintsButtonText.text = ScotomaUserSettings.OnboardingHintsEnabled ? "켜짐 (초반 가이드 표시)" : "꺼짐 (OFF)";
            if (minimalHudButtonText != null) minimalHudButtonText.text = ScotomaUserSettings.ShowMinimalHud ? "켜짐 (층 · 상태 · 소지품 표시)" : "꺼짐 (순수 No-HUD)";
            if (languageButtonText != null) languageButtonText.text = ScotomaLocalization.GetLanguageDisplayName(ScotomaUserSettings.Language);
            if (crashDiagnosticsButtonText != null) crashDiagnosticsButtonText.text = ScotomaUserSettings.CrashDiagnosticsEnabled ? "켜짐 (로컬 크래시 로그 기록)" : "꺼짐 (OFF — 기본값)";
            if (speedrunTimerButtonText != null) speedrunTimerButtonText.text = ScotomaUserSettings.ShowSpeedrunTimer ? "켜짐 (우상단 타임어택 표시)" : "꺼짐 (No-HUD 기본)";

            RefreshRebindButtonLabels();

            suppressSliderCallbacks = false;
        }

        private void RebuildArchiveList()
        {
            for (int i = 0; i < archiveRowObjects.Count; i++)
            {
                if (archiveRowObjects[i] != null)
                {
                    Destroy(archiveRowObjects[i]);
                }
            }
            archiveRowObjects.Clear();

            DocumentReaderUI reader = DocumentReaderUI.Instance;
            IReadOnlyList<ClueDocumentData> clues = reader != null ? reader.CollectedClues : null;
            bool hasAny = clues != null && clues.Count > 0;

            if (archiveEmptyText != null)
            {
                archiveEmptyText.gameObject.SetActive(!hasAny);
            }

            if (!hasAny || archiveListContainer == null) return;

            for (int i = 0; i < clues.Count; i++)
            {
                ClueDocumentData captured = clues[i];
                string badge = captured.DiagramType == ClueDiagramType.ScotomaVisionDiagram ? "  ·  시야검사 도식" : string.Empty;
                string label = $"{i + 1:00}.   {captured.Title}{badge}";
                Button rowBtn = CreateEditorialButton(
                    archiveListContainer,
                    "ArchiveRow_" + i,
                    label,
                    44.0f,
                    17,
                    TextAnchor.MiddleLeft,
                    false,
                    true,
                    () =>
                    {
                        PlayUiClick(1.06f);
                        DocumentReaderUI.EnsureInstance().OpenDocument(captured);
                    },
                    out _);
                archiveRowObjects.Add(rowBtn.gameObject);
            }
        }

        private static void PlayUiClick(float pitch)
        {
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalGranted, 0.22f, pitch, pitch + 0.02f);
        }

        #endregion

        #region Runtime UI Construction

        private void BuildOverlayCanvas()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 550;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            gameObject.AddComponent<GraphicRaycaster>();

            titleFont = ScotomaUiTheme.GetTerminalFont(true);
            serifTitleFont = ScotomaUiTheme.GetDocumentFont(true);
            bodyFont = ScotomaUiTheme.GetTerminalFont(false);
            Font useDisplay = serifTitleFont != null ? serifTitleFont : titleFont;
            Font useBody = bodyFont;

            backdropRoot = new GameObject("PauseAndOptions_Backdrop");
            backdropRoot.transform.SetParent(transform, false);
            RectTransform backdropRt = backdropRoot.AddComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;

            backdropCanvasGroup = backdropRoot.AddComponent<CanvasGroup>();
            backdropCanvasGroup.alpha = 1.0f;

            backdropImage = backdropRoot.AddComponent<UnityEngine.UI.Image>();
            backdropImage.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
            backdropImage.color = Color.white;

            pauseMainPanel = BuildPauseMainPanel(backdropRoot.transform, useDisplay, useBody);
            optionsPanel = BuildOptionsPanel(backdropRoot.transform, useDisplay, useBody);
            archivePanel = BuildArchivePanel(backdropRoot.transform, useDisplay, useBody);
            victoryPanel = BuildVictoryPanel(backdropRoot.transform, useDisplay, useBody);
            gameOverPanel = BuildGameOverPanel(backdropRoot.transform, useDisplay, useBody);
            creditsPanel = BuildCreditsPanel(backdropRoot.transform, useDisplay, useBody);
            confirmModalPanel = BuildConfirmModalPanel(backdropRoot.transform, useDisplay, useBody);
            endingCreditsPanel = BuildEndingCreditsPanel(backdropRoot.transform);

            backdropRoot.SetActive(false);
        }

        private GameObject BuildPauseMainPanel(Transform parent, Font useDisplay, Font useBody)
        {
            // Darkroom Frameless: 중앙 카드 박스 완전 제거, 좌측 비대칭 무테 에디토리얼 컬럼
            GameObject root = new GameObject("PauseMainCard");
            root.transform.SetParent(parent, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.06f, 0.08f);
            rt.anchorMax = new Vector2(0.42f, 0.92f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            VerticalLayoutGroup layout = root.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 24, 48, 32);
            layout.spacing = 10.0f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            pauseTitleText = CreateLabel(root.transform, "PauseTitle", "일시정지", useDisplay, 40, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, 52.0f);
            pauseStatusText = CreateLabel(root.transform, "PauseStatus", "", useBody, 15, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.UpperLeft, 48.0f);
            pauseStatusText.lineSpacing = 1.32f;

            CreateSpacer(root.transform, 6.0f);
            CreateDivider(root.transform, ScotomaUiTheme.HairlineRuleStrong);
            CreateSpacer(root.transform, 10.0f);

            pauseResumeButton = CreateEditorialButton(root.transform, "Btn_Resume", "계속하기  [ESC]", 48.0f, 21, TextAnchor.MiddleLeft, false, false, ResumeGame, out pauseResumeLabel);
            CreateEditorialButton(root.transform, "Btn_Options", "환경 설정  (화면 · 접근성 · 음량 · 조작)", 44.0f, 18, TextAnchor.MiddleLeft, false, false, OpenOptionsTab, out pauseOptionsLabel);
            CreateEditorialButton(root.transform, "Btn_Archive", $"수집 단서 기록 (0 / {TotalClueCount})", 44.0f, 18, TextAnchor.MiddleLeft, false, false, OpenArchiveTab, out archiveButtonLabel);
            CreateEditorialButton(root.transform, "Btn_Credits", "크레딧 및 라이선스 고지", 42.0f, 17, TextAnchor.MiddleLeft, false, false, OpenCreditsTab, out pauseCreditsLabel);

            CreateSpacer(root.transform, 14.0f);
            CreateDivider(root.transform, ScotomaUiTheme.HairlineRule);
            CreateSpacer(root.transform, 10.0f);

            pauseRestartFloorButton = CreateEditorialButton(root.transform, "Btn_RestartFloor", "현재 층 체크포인트 재시작", 40.0f, 16, TextAnchor.MiddleLeft, true, false, RequestRestartCurrentFloor, out pauseRestartFloorLabel);
            CreateEditorialButton(root.transform, "Btn_RestartLobby", "처음부터 다시 시작 (1층 로비)", 40.0f, 16, TextAnchor.MiddleLeft, true, false, RequestRestartFromLobby, out pauseRestartLobbyLabel);
            CreateEditorialButton(root.transform, "Btn_ReturnTitle", "타이틀 메뉴로 돌아가기", 40.0f, 16, TextAnchor.MiddleLeft, true, false, RequestReturnToTitle, out pauseReturnTitleLabel);
            CreateEditorialButton(root.transform, "Btn_Quit", "게임 종료", 40.0f, 16, TextAnchor.MiddleLeft, true, false, RequestQuitGame, out pauseQuitLabel);

            root.SetActive(false);
            return root;
        }

        private GameObject BuildOptionsPanel(Transform parent, Font useDisplay, Font useBody)
        {
            // 2컬럼 암실 워크스페이스: OptionsScroll_Viewport와 OptionsFooterRow를 OptionsCard 직계 자식으로 유지해 기존 테스트 계약 100% 보존
            GameObject sheet = new GameObject("OptionsCard");
            sheet.transform.SetParent(parent, false);
            RectTransform sheetRt = sheet.AddComponent<RectTransform>();
            sheetRt.anchorMin = new Vector2(0.5f, 0.5f);
            sheetRt.anchorMax = new Vector2(0.5f, 0.5f);
            sheetRt.pivot = new Vector2(0.5f, 0.5f);
            sheetRt.anchoredPosition = Vector2.zero;
            sheetRt.sizeDelta = new Vector2(1140.0f, 740.0f);

            UnityEngine.UI.Image sheetBg = sheet.AddComponent<UnityEngine.UI.Image>();
            sheetBg.sprite = ScotomaUiTheme.GetTerminalPanelSprite();
            sheetBg.type = UnityEngine.UI.Image.Type.Sliced;
            sheetBg.color = Color.white;

            // 상단 헤더
            GameObject titleRow = CreateHorizontalRow(sheet.transform, "OptHeaderRow", 44.0f);
            RectTransform titleRt = titleRow.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.0f, 1.0f);
            titleRt.anchorMax = new Vector2(1.0f, 1.0f);
            titleRt.offsetMin = new Vector2(44.0f, -78.0f);
            titleRt.offsetMax = new Vector2(-44.0f, -34.0f);

            optionsTitleText = CreateLabel(titleRow.transform, "OptTitle", "환경 설정", useDisplay, 32, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, 44.0f);
            optionsTitleText.GetComponent<LayoutElement>().flexibleWidth = 1.0f;

            optionsFeedbackText = CreateLabel(titleRow.transform, "OptSaveFeedback", string.Empty, useBody, 16, FontStyle.Normal, ScotomaUiTheme.PaleTungsten, TextAnchor.MiddleRight, 32.0f);
            LayoutElement fbLe = optionsFeedbackText.GetComponent<LayoutElement>();
            fbLe.minWidth = 220.0f;
            fbLe.preferredWidth = 280.0f;

            // 상단 1px 헤어라인
            UnityEngine.UI.Image topLine = ScotomaUiTheme.CreateHairline(sheet.transform, ScotomaUiTheme.HairlineRuleStrong, 1.0f, "OptionsTopHairline");
            RectTransform topLineRt = topLine.rectTransform;
            topLineRt.anchorMin = new Vector2(0.0f, 1.0f);
            topLineRt.anchorMax = new Vector2(1.0f, 1.0f);
            topLineRt.offsetMin = new Vector2(44.0f, -90.0f);
            topLineRt.offsetMax = new Vector2(-44.0f, -89.0f);

            // 좌측 수직 카테고리 레일 (236px)
            GameObject tabRail = new GameObject("OptionsTabRow");
            tabRail.transform.SetParent(sheet.transform, false);
            RectTransform railRt = tabRail.AddComponent<RectTransform>();
            railRt.anchorMin = new Vector2(0.0f, 0.0f);
            railRt.anchorMax = new Vector2(0.0f, 1.0f);
            railRt.offsetMin = new Vector2(44.0f, 96.0f);
            railRt.offsetMax = new Vector2(280.0f, -104.0f);

            VerticalLayoutGroup railVlg = tabRail.AddComponent<VerticalLayoutGroup>();
            railVlg.padding = new RectOffset(0, 0, 8, 8);
            railVlg.spacing = 6.0f;
            railVlg.childControlWidth = true;
            railVlg.childControlHeight = true;
            railVlg.childForceExpandWidth = true;
            railVlg.childForceExpandHeight = false;

            string[] defaultTabTexts =
            {
                "게임플레이 · 언어",
                "접근성 · 자막",
                "디스플레이 · 그래픽",
                "오디오",
                "조작 · 시야",
                "키 바인딩 · 게임패드"
            };
            for (int i = 0; i < OptionsTabCount; i++)
            {
                ScotomaSettingsCategory capturedTab = (ScotomaSettingsCategory)i;
                Button tabBtn = CreateEditorialButton(
                    tabRail.transform,
                    "Btn_OptTab_" + capturedTab,
                    defaultTabTexts[i],
                    46.0f,
                    16,
                    TextAnchor.MiddleLeft,
                    false,
                    false,
                    () => SelectOptionsTab(capturedTab, true),
                    out Text tabTxt);
                optionsTabButtons[i] = tabBtn;
                optionsTabLabels[i] = tabTxt;
                optionsTabRows[i] = tabBtn.GetComponent<ScotomaUiInteractiveRow>();
            }

            // 수직 1px 헤어라인 구분선
            GameObject vDiv = new GameObject("VerticalHairline");
            vDiv.transform.SetParent(sheet.transform, false);
            RectTransform vDivRt = vDiv.AddComponent<RectTransform>();
            vDivRt.anchorMin = new Vector2(0.0f, 0.0f);
            vDivRt.anchorMax = new Vector2(0.0f, 1.0f);
            vDivRt.offsetMin = new Vector2(296.0f, 96.0f);
            vDivRt.offsetMax = new Vector2(297.0f, -104.0f);
            UnityEngine.UI.Image vDivImg = vDiv.AddComponent<UnityEngine.UI.Image>();
            vDivImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            vDivImg.color = ScotomaUiTheme.HairlineRule;
            vDivImg.raycastTarget = false;

            // 우측 스크롤 설정 영역 (OptionsCard 직계 자식 OptionsScroll_Viewport)
            Transform scrollContent = CreateScrollableContainer(sheet.transform, "OptionsScroll", 540.0f, out optionsScrollRect);
            RectTransform scrollVpRt = optionsScrollRect.GetComponent<RectTransform>();
            scrollVpRt.anchorMin = new Vector2(0.0f, 0.0f);
            scrollVpRt.anchorMax = new Vector2(1.0f, 1.0f);
            scrollVpRt.offsetMin = new Vector2(316.0f, 96.0f);
            scrollVpRt.offsetMax = new Vector2(-44.0f, -104.0f);

            // 0. 게임플레이 · 난이도 · 언어 섹션
            Transform tab0 = CreateOptionsTabContainer(scrollContent, "TabPanel_Gameplay", 0);
            optionsFirstControlButton = CreateCycleRow(tab0, "난이도 프리셋", useBody, "표준 (권장)", out difficultyButtonText, OnCycleDifficultyClicked);
            optionsTabFirstFocusTargets[0] = optionsFirstControlButton.gameObject;
            difficultySummaryText = CreateLabel(tab0, "DifficultySummary", ScotomaUserSettings.CurrentDifficultyProfile.SummaryText, useBody, 14, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.MiddleLeft, 24.0f);
            CreateDivider(tab0, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab0, "언어 (Language)", useBody, "한국어 (KO)", out languageButtonText, OnCycleLanguageClicked);
            CreateDivider(tab0, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab0, "타임어택 타이머 HUD", useBody, "꺼짐 (No-HUD 기본)", out speedrunTimerButtonText, OnToggleSpeedrunTimerClicked);
            CreateDivider(tab0, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab0, "크래시 진단 로그 (옵트인)", useBody, "꺼짐 (OFF — 기본값)", out crashDiagnosticsButtonText, OnToggleCrashDiagnosticsClicked);

            // 1. 접근성 · 자막 · 온보딩 섹션
            Transform tab1 = CreateOptionsTabContainer(scrollContent, "TabPanel_Accessibility", 1);
            Button firstAccessibilityBtn = CreateCycleRow(tab1, "현기증 흔들림/왜곡 감소", useBody, "꺼짐 (기본)", out reduceMotionButtonText, OnToggleReduceMotionClicked);
            optionsTabFirstFocusTargets[1] = firstAccessibilityBtn.gameObject;
            CreateDivider(tab1, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab1, "색각 보정 팔레트 · 기호", useBody, "꺼짐 (기본)", out colorblindButtonText, OnCycleColorblindModeClicked);
            CreateDivider(tab1, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab1, "환경음 · 괴물 자막 (CC)", useBody, "꺼짐 (OFF)", out closedCaptionsButtonText, OnToggleClosedCaptionsClicked);
            CreateDivider(tab1, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab1, "상호작용 키 프롬프트", useBody, "켜짐 ([E] 프롬프트 표시)", out contextPromptsButtonText, OnToggleContextPromptsClicked);
            CreateDivider(tab1, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab1, "초반 조작 온보딩 가이드", useBody, "켜짐 (초반 가이드 표시)", out onboardingHintsButtonText, OnToggleOnboardingHintsClicked);
            CreateDivider(tab1, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab1, "최소 인게임 HUD", useBody, "켜짐 (층 · 상태 · 소지품 표시)", out minimalHudButtonText, OnToggleMinimalHudClicked);

            // 2. 디스플레이 · 그래픽 섹션
            Transform tab2 = CreateOptionsTabContainer(scrollContent, "TabPanel_DisplayGraphics", 2);
            Button firstDisplayBtn = CreateCycleRow(tab2, "출력 모니터", useBody, "모니터 1", out displayButtonText, OnCycleDisplayClicked);
            optionsTabFirstFocusTargets[2] = firstDisplayBtn.gameObject;
            CreateDivider(tab2, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab2, "해상도", useBody, "1920 × 1080", out resolutionButtonText, OnCycleResolutionClicked);
            CreateDivider(tab2, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab2, "화면 모드", useBody, "테두리 없는 창", out windowModeButtonText, OnCycleWindowModeClicked);
            CreateDivider(tab2, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab2, "수직 동기화 (VSync)", useBody, "켜짐 (VSync ON)", out vsyncButtonText, OnToggleVSyncClicked);
            CreateDivider(tab2, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab2, "최대 프레임 제한", useBody, "무제한", out fpsCapButtonText, OnCycleFpsCapClicked);
            CreateDivider(tab2, ScotomaUiTheme.HairlineRule);
            CreateCycleRow(tab2, "그래픽 품질 프리셋", useBody, "Ultra", out qualityButtonText, OnCycleQualityLevelClicked);
            CreateDivider(tab2, ScotomaUiTheme.HairlineRule);

            CreateSliderRow(tab2, "감마 / 밝기 보정", ScotomaUserSettings.MinBrightnessExposure, ScotomaUserSettings.MaxBrightnessExposure, useBody, out brightnessSlider, out brightnessValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.BrightnessExposure = v;
                brightnessValueText.text = (v >= 0.0f ? "+" : "") + v.ToString("F2") + " EV";
            });

            // 3. 오디오 섹션
            Transform tab3 = CreateOptionsTabContainer(scrollContent, "TabPanel_Audio", 3);
            CreateSliderRow(tab3, "전체 음량", 0.0f, 1.0f, useBody, out masterVolumeSlider, out masterVolumeValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.MasterVolume = v;
                masterVolumeValueText.text = Mathf.RoundToInt(v * 100.0f) + "%";
            });
            optionsTabFirstFocusTargets[3] = masterVolumeSlider.gameObject;
            CreateDivider(tab3, ScotomaUiTheme.HairlineRule);

            CreateSliderRow(tab3, "효과음 (SFX)", 0.0f, 1.0f, useBody, out sfxVolumeSlider, out sfxVolumeValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.SfxVolume = v;
                sfxVolumeValueText.text = Mathf.RoundToInt(v * 100.0f) + "%";
            });
            CreateDivider(tab3, ScotomaUiTheme.HairlineRule);

            CreateSliderRow(tab3, "환경음 · 생체음", 0.0f, 1.0f, useBody, out ambienceVolumeSlider, out ambienceVolumeValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.AmbienceVolume = v;
                ambienceVolumeValueText.text = Mathf.RoundToInt(v * 100.0f) + "%";
            });

            // 4. 조작 섹션
            Transform tab4 = CreateOptionsTabContainer(scrollContent, "TabPanel_Controls", 4);
            CreateSliderRow(tab4, "마우스 감도", ScotomaUserSettings.MinMouseSensitivity, ScotomaUserSettings.MaxMouseSensitivity, useBody, out sensitivitySlider, out sensitivityValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.MouseSensitivity = v;
                sensitivityValueText.text = v.ToString("F1");
            });
            optionsTabFirstFocusTargets[4] = sensitivitySlider.gameObject;
            CreateDivider(tab4, ScotomaUiTheme.HairlineRule);

            CreateSliderRow(tab4, "시야각 (FOV)", ScotomaUserSettings.MinFieldOfView, ScotomaUserSettings.MaxFieldOfView, useBody, out fovSlider, out fovValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.FieldOfView = v;
                fovValueText.text = Mathf.RoundToInt(v) + "°";
            });
            CreateDivider(tab4, ScotomaUiTheme.HairlineRule);

            CreateCycleRow(tab4, "Y축 시점 반전", useBody, "꺼짐 (OFF)", out invertYButtonText, OnToggleInvertYClicked);

            // 5. 키 바인딩 · 게임패드 섹션
            Transform tab5 = CreateOptionsTabContainer(scrollContent, "TabPanel_KeyBindings", 5);
            for (int i = 0; i < rebindButtonTexts.Length; i++)
            {
                int capturedIndex = i;
                ScotomaRebindableAction act = (ScotomaRebindableAction)i;
                Button bindBtn = CreateCycleRow(
                    tab5,
                    ScotomaInput.GetRebindableActionLabel(act),
                    useBody,
                    "[" + ScotomaInput.GetBindingDisplayName(act) + "]",
                    out rebindButtonTexts[i],
                    () => OnRebindActionClicked(capturedIndex));
                if (i == 0) optionsTabFirstFocusTargets[5] = bindBtn.gameObject;
                CreateDivider(tab5, ScotomaUiTheme.HairlineRule);
            }
            CreateCycleRow(tab5, "키 바인딩 초기화", useBody, "기본 키로 복원", out _, OnResetKeyBindingsClicked);
            CreateSpacer(tab5, 6.0f);
            CreateLabel(
                tab5,
                "GamepadHint",
                "게임패드: 좌스틱 이동 · 우스틱 시점 · X 상호작용 · A 점프 · B 웅크리기 · Y 손전등 · Start 일시정지",
                useBody,
                14,
                FontStyle.Normal,
                ScotomaUiTheme.AshInk,
                TextAnchor.MiddleLeft,
                26.0f);

            // 하단 1px 헤어라인
            UnityEngine.UI.Image bottomLine = ScotomaUiTheme.CreateHairline(sheet.transform, ScotomaUiTheme.HairlineRuleStrong, 1.0f, "OptionsBottomHairline");
            RectTransform bottomLineRt = bottomLine.rectTransform;
            bottomLineRt.anchorMin = new Vector2(0.0f, 0.0f);
            bottomLineRt.anchorMax = new Vector2(1.0f, 0.0f);
            bottomLineRt.offsetMin = new Vector2(44.0f, 82.0f);
            bottomLineRt.offsetMax = new Vector2(-44.0f, 83.0f);

            // 하단 3버튼: 왼쪽부터 '저장하기', '기본값 복원', '돌아가기' (OptionsCard 직계 자식)
            GameObject actionRow = CreateHorizontalRow(sheet.transform, "OptionsFooterRow", 44.0f);
            RectTransform footerRt = actionRow.GetComponent<RectTransform>();
            footerRt.anchorMin = new Vector2(0.0f, 0.0f);
            footerRt.anchorMax = new Vector2(1.0f, 0.0f);
            footerRt.offsetMin = new Vector2(44.0f, 28.0f);
            footerRt.offsetMax = new Vector2(-44.0f, 72.0f);

            optionsSaveButton = CreateEditorialButton(actionRow.transform, "Btn_SaveOpt", "저장하기", 44.0f, 17, TextAnchor.MiddleCenter, false, true, OnSaveOptionsClicked, out optionsSaveLabel);
            optionsSaveButton.GetComponent<LayoutElement>().flexibleWidth = 1.0f;

            optionsResetButton = CreateEditorialButton(actionRow.transform, "Btn_ResetOpt", "기본값 복원", 44.0f, 16, TextAnchor.MiddleCenter, true, true, OnResetOptionsClicked, out optionsResetLabel);
            optionsResetButton.GetComponent<LayoutElement>().flexibleWidth = 1.0f;

            optionsBackButton = CreateEditorialButton(actionRow.transform, "Btn_BackFromOpt", "돌아가기  [ESC]", 44.0f, 16, TextAnchor.MiddleCenter, false, true, CloseSubPanel, out optionsBackLabel);
            optionsBackButton.GetComponent<LayoutElement>().flexibleWidth = 1.0f;

            SelectOptionsTab(ScotomaSettingsCategory.GameplayLanguageDiagnostics, false);
            sheet.SetActive(false);
            return sheet;
        }

        private Transform CreateOptionsTabContainer(Transform parent, string name, int tabIndex)
        {
            GameObject panel = new GameObject(name);
            panel.transform.SetParent(parent, false);
            VerticalLayoutGroup vlg = panel.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8.0f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = panel.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            optionsTabPanels[tabIndex] = panel;
            panel.SetActive(tabIndex == 0);
            return panel.transform;
        }

        private GameObject BuildCreditsPanel(Transform parent, Font useDisplay, Font useBody)
        {
            GameObject sheet = CreateDarkroomSheet(parent, "CreditsCard", 860.0f, 740.0f, ScotomaUiTheme.HairlineRuleStrong, 46, 46, 36, 28);
            CreateLabel(sheet.transform, "CredTitle", "크레딧 및 오픈소스 · 에셋 라이선스 고지", useDisplay, 30, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, 44.0f);
            CreateDivider(sheet.transform, ScotomaUiTheme.HairlineRuleStrong);

            Transform scrollContent = CreateScrollableContainer(sheet.transform, "CreditsScroll", 530.0f, out creditsScrollRect);
            GameObject txtObj = new GameObject("CreditsFullText");
            txtObj.transform.SetParent(scrollContent, false);
            Text credText = txtObj.AddComponent<Text>();
            credText.font = useBody;
            credText.fontSize = 15;
            credText.color = ScotomaUiTheme.BoneIvory;
            credText.alignment = TextAnchor.UpperLeft;
            credText.horizontalOverflow = HorizontalWrapMode.Wrap;
            credText.verticalOverflow = VerticalWrapMode.Overflow;
            credText.lineSpacing = 1.38f;
            credText.raycastTarget = false;
            credText.text = ScotomaCreditsCatalog.BuildFullCreditsText();

            ContentSizeFitter textFitter = txtObj.AddComponent<ContentSizeFitter>();
            textFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            textFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateDivider(sheet.transform, ScotomaUiTheme.HairlineRule);
            creditsBackButton = CreateEditorialButton(sheet.transform, "Btn_BackFromCredits", "돌아가기  [ESC]", 44.0f, 17, TextAnchor.MiddleLeft, false, false, CloseSubPanel, out _);

            return sheet;
        }

        private GameObject BuildConfirmModalPanel(Transform parent, Font useDisplay, Font useBody)
        {
            GameObject sheet = CreateDarkroomSheet(parent, "ConfirmModalCard", 560.0f, 300.0f, ScotomaUiTheme.ArterialCrimson, 42, 42, 32, 26, true);
            confirmTitleText = CreateLabel(sheet.transform, "ConfirmTitle", "확인", useDisplay, 28, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, 40.0f);
            CreateDivider(sheet.transform, ScotomaUiTheme.HairlineRule);
            confirmBodyText = CreateLabel(sheet.transform, "ConfirmBody", "", useBody, 17, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.MiddleLeft, 92.0f);
            confirmBodyText.lineSpacing = 1.36f;

            CreateDivider(sheet.transform, ScotomaUiTheme.HairlineRule);
            GameObject actionRow = CreateHorizontalRow(sheet.transform, "ConfirmFooterRow", 44.0f);
            confirmCancelButton = CreateEditorialButton(actionRow.transform, "Btn_ConfirmCancel", "취소  [ESC]", 44.0f, 17, TextAnchor.MiddleCenter, false, true, CancelConfirmModal, out _);
            confirmCancelButton.GetComponent<LayoutElement>().flexibleWidth = 1.0f;

            confirmAcceptButton = CreateEditorialButton(actionRow.transform, "Btn_ConfirmAccept", "확인", 44.0f, 17, TextAnchor.MiddleCenter, true, true, AcceptConfirmModal, out confirmAcceptLabel);
            confirmAcceptButton.GetComponent<LayoutElement>().flexibleWidth = 1.0f;

            return sheet;
        }

        private Button CreateCycleRow(Transform parent, string label, Font useBody, string initialValue, out Text valueButtonText, UnityEngine.Events.UnityAction onClick)
        {
            GameObject row = CreateHorizontalRow(parent, "CycleRow_" + label, 42.0f);
            CreateRowLabel(row.transform, label, useBody, 250.0f);
            Button btn = CreateInlineOptionButton(row.transform, "Btn_" + label, initialValue, 38.0f, 16, onClick, out valueButtonText);
            btn.GetComponent<LayoutElement>().flexibleWidth = 1.0f;
            return btn;
        }

        private static Transform CreateScrollableContainer(Transform parent, string name, float height, out ScrollRect outScrollRect)
        {
            GameObject viewportObj = new GameObject(name + "_Viewport");
            viewportObj.transform.SetParent(parent, false);
            RectTransform vpRt = viewportObj.AddComponent<RectTransform>();
            viewportObj.AddComponent<RectMask2D>();
            UnityEngine.UI.Image vpBg = viewportObj.AddComponent<UnityEngine.UI.Image>();
            vpBg.color = new Color(0.0f, 0.0f, 0.0f, 0.001f);
            vpBg.raycastTarget = true;

            LayoutElement vpLe = viewportObj.AddComponent<LayoutElement>();
            vpLe.minHeight = height * 0.7f;
            vpLe.preferredHeight = height;
            vpLe.flexibleHeight = 1.0f;

            GameObject contentObj = new GameObject(name + "_Content");
            contentObj.transform.SetParent(viewportObj.transform, false);
            RectTransform contentRt = contentObj.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.0f, 1.0f);
            contentRt.anchorMax = new Vector2(1.0f, 1.0f);
            contentRt.pivot = new Vector2(0.5f, 1.0f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0.0f, height);

            VerticalLayoutGroup vlg = contentObj.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 12, 8, 12);
            vlg.spacing = 8.0f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentObj.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            outScrollRect = viewportObj.AddComponent<ScrollRect>();
            outScrollRect.viewport = vpRt;
            outScrollRect.content = contentRt;
            outScrollRect.horizontal = false;
            outScrollRect.vertical = true;
            outScrollRect.movementType = ScrollRect.MovementType.Clamped;
            outScrollRect.scrollSensitivity = 32.0f;

            return contentObj.transform;
        }

        private GameObject BuildArchivePanel(Transform parent, Font useDisplay, Font useBody)
        {
            GameObject sheet = CreateDarkroomSheet(parent, "ArchiveCard", 820.0f, 700.0f, ScotomaUiTheme.HairlineRuleStrong, 46, 46, 36, 28);
            CreateLabel(sheet.transform, "ArchTitle", "수집 단서 기록", useDisplay, 32, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, 44.0f);
            CreateDivider(sheet.transform, ScotomaUiTheme.HairlineRuleStrong);

            archiveEmptyText = CreateLabel(sheet.transform, "ArchiveEmpty", "아직 열람한 연구소 단서 문서가 없습니다.\n각 층 책상과 기록판의 서류를 [E] 키로 확인하면 여기에 저장됩니다.", useBody, 17, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.MiddleCenter, 100.0f);
            archiveEmptyText.lineSpacing = 1.38f;

            GameObject listObj = new GameObject("ArchiveListContainer");
            listObj.transform.SetParent(sheet.transform, false);
            VerticalLayoutGroup listLayout = listObj.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 6.0f;
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;
            LayoutElement listLe = listObj.AddComponent<LayoutElement>();
            listLe.flexibleHeight = 1.0f;
            archiveListContainer = listObj.transform;

            CreateDivider(sheet.transform, ScotomaUiTheme.HairlineRule);
            archiveBackButton = CreateEditorialButton(sheet.transform, "Btn_BackFromArchive", "돌아가기  [ESC]", 44.0f, 17, TextAnchor.MiddleLeft, false, false, () =>
            {
                SetOverlayMode(OverlayMode.PauseMain);
                PlayUiClick(0.95f);
            }, out _);

            return sheet;
        }

        private GameObject BuildVictoryPanel(Transform parent, Font useDisplay, Font useBody)
        {
            // 2컬럼 임상 탈출 최종 보고서: 좌측 서사·선택지 + 우측 인주 도장 기록표 (청록 박스 제거)
            GameObject root = new GameObject("VictoryCard");
            root.transform.SetParent(parent, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1080.0f, 580.0f);

            HorizontalLayoutGroup split = root.AddComponent<HorizontalLayoutGroup>();
            split.padding = new RectOffset(20, 20, 20, 20);
            split.spacing = 44.0f;
            split.childAlignment = TextAnchor.MiddleLeft;
            split.childControlWidth = true;
            split.childControlHeight = true;
            split.childForceExpandWidth = false;
            split.childForceExpandHeight = true;

            // 좌측: 엔딩 대제목, 서사 및 결과 메뉴
            GameObject leftCol = new GameObject("VictoryNarrativeColumn");
            leftCol.transform.SetParent(root.transform, false);
            VerticalLayoutGroup leftVlg = leftCol.AddComponent<VerticalLayoutGroup>();
            leftVlg.spacing = 14.0f;
            leftVlg.childAlignment = TextAnchor.MiddleLeft;
            leftVlg.childControlWidth = true;
            leftVlg.childControlHeight = true;
            leftVlg.childForceExpandWidth = true;
            leftVlg.childForceExpandHeight = false;
            LayoutElement leftLe = leftCol.AddComponent<LayoutElement>();
            leftLe.flexibleWidth = 1.15f;

            victoryTitleText = CreateLabel(leftCol.transform, "VicTitle", "연구소 탈출 성공", useDisplay, 40, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, 54.0f);
            CreateDivider(leftCol.transform, ScotomaUiTheme.PaleTungsten);
            victoryNarrativeText = CreateLabel(leftCol.transform, "VicNarrative", "옥상 헬기장 방화문을 열고 유전자 조작 연구소에서 벗어났습니다.\n변이체의 시야 사각지대를 뚫고 살아남은 기록이 보존됩니다.", useBody, 17, FontStyle.Normal, ScotomaUiTheme.BoneIvory, TextAnchor.UpperLeft, 92.0f);
            victoryNarrativeText.lineSpacing = 1.45f;

            CreateSpacer(leftCol.transform, 18.0f);
            victoryPrimaryButton = CreateEditorialButton(leftCol.transform, "Btn_VicRestart", "처음부터 다시 도전하기 (1층 로비)", 46.0f, 19, TextAnchor.MiddleLeft, false, false, RequestRestartFromLobby, out _);
            CreateEditorialButton(leftCol.transform, "Btn_VicCredits", "상세 크레딧", 42.0f, 17, TextAnchor.MiddleLeft, false, false, OpenCreditsTab, out victoryCreditsLabel);
            CreateEditorialButton(leftCol.transform, "Btn_VicTitle", "타이틀 메뉴로 돌아가기", 42.0f, 17, TextAnchor.MiddleLeft, false, false, RequestReturnToTitle, out _);
            CreateEditorialButton(leftCol.transform, "Btn_VicQuit", "게임 종료", 40.0f, 16, TextAnchor.MiddleLeft, true, false, RequestQuitGame, out _);

            CreateVerticalDivider(root.transform, ScotomaUiTheme.HairlineRuleStrong);

            // 우측: 임상 최종 기록표 (인주 도장 + 랭크 + 통계)
            GameObject rightCol = new GameObject("VictoryDossierColumn");
            rightCol.transform.SetParent(root.transform, false);
            VerticalLayoutGroup rightVlg = rightCol.AddComponent<VerticalLayoutGroup>();
            rightVlg.padding = new RectOffset(8, 8, 28, 28);
            rightVlg.spacing = 16.0f;
            rightVlg.childAlignment = TextAnchor.UpperLeft;
            rightVlg.childControlWidth = true;
            rightVlg.childControlHeight = true;
            rightVlg.childForceExpandWidth = true;
            rightVlg.childForceExpandHeight = false;
            LayoutElement rightLe = rightCol.AddComponent<LayoutElement>();
            rightLe.minWidth = 400.0f;
            rightLe.preferredWidth = 420.0f;

            // 기밀 분류 도장 (1px 크림슨 헤어라인)
            GameObject stampWrap = new GameObject("VicStampFrame");
            stampWrap.transform.SetParent(rightCol.transform, false);
            UnityEngine.UI.Image stampBg = stampWrap.AddComponent<UnityEngine.UI.Image>();
            stampBg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            stampBg.color = ScotomaUiTheme.CrimsonWash;
            stampBg.raycastTarget = false;
            Outline stampLine = stampWrap.AddComponent<Outline>();
            stampLine.effectColor = ScotomaUiTheme.ArterialCrimson;
            stampLine.effectDistance = new Vector2(1.0f, -1.0f);
            HorizontalLayoutGroup stampHl = stampWrap.AddComponent<HorizontalLayoutGroup>();
            stampHl.padding = new RectOffset(12, 12, 6, 6);
            stampHl.childControlWidth = true;
            stampHl.childControlHeight = true;
            stampHl.childForceExpandWidth = true;
            LayoutElement stampLe = stampWrap.AddComponent<LayoutElement>();
            stampLe.preferredHeight = 32.0f;

            victoryStampText = CreateLabel(stampWrap.transform, "VicStamp", "ESCAPE CONFIRMED // ROOFTOP HELIPAD", useBody, 13, FontStyle.Bold, ScotomaUiTheme.CrimsonText, TextAnchor.MiddleLeft, 20.0f);
            victoryRankText = CreateLabel(rightCol.transform, "VicRank", "RANK A", useDisplay, 30, FontStyle.Bold, ScotomaUiTheme.PaleTungsten, TextAnchor.MiddleLeft, 42.0f);
            CreateDivider(rightCol.transform, ScotomaUiTheme.HairlineRule);
            victoryStatsText = CreateLabel(rightCol.transform, "VicStats", "", useBody, 15, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.UpperLeft, 136.0f);
            victoryStatsText.lineSpacing = 1.50f;

            root.SetActive(false);
            return root;
        }

        private GameObject BuildGameOverPanel(Transform parent, Font useDisplay, Font useBody)
        {
            // Experience 모드: 박스/테두리 완전 제거, 깊은 암전 위 중앙 미니멀 세리프 + 1px 적색선
            GameObject root = new GameObject("GameOverCard");
            root.transform.SetParent(parent, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(720.0f, 520.0f);

            VerticalLayoutGroup layout = root.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 24, 24);
            layout.spacing = 14.0f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateLabel(root.transform, "GoTitle", "변이체에게 포착됨", useDisplay, 46, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, 62.0f);

            // 중앙 260px × 1px 마른 혈흔 적색 규칙선
            GameObject ruleWrap = new GameObject("GoCrimsonRuleWrap");
            ruleWrap.transform.SetParent(root.transform, false);
            LayoutElement ruleWrapLe = ruleWrap.AddComponent<LayoutElement>();
            ruleWrapLe.minHeight = 6.0f;
            ruleWrapLe.preferredHeight = 6.0f;

            GameObject ruleObj = new GameObject("GoCrimsonRule");
            ruleObj.transform.SetParent(ruleWrap.transform, false);
            RectTransform ruleRt = ruleObj.AddComponent<RectTransform>();
            ruleRt.anchorMin = new Vector2(0.5f, 0.5f);
            ruleRt.anchorMax = new Vector2(0.5f, 0.5f);
            ruleRt.pivot = new Vector2(0.5f, 0.5f);
            ruleRt.sizeDelta = new Vector2(260.0f, 1.5f);
            UnityEngine.UI.Image ruleImg = ruleObj.AddComponent<UnityEngine.UI.Image>();
            ruleImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            ruleImg.color = ScotomaUiTheme.ArterialCrimson;
            ruleImg.raycastTarget = false;

            CreateSpacer(root.transform, 4.0f);
            gameOverReasonText = CreateLabel(root.transform, "GoReason", "", useBody, 19, FontStyle.Normal, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, 70.0f);
            gameOverReasonText.lineSpacing = 1.40f;
            gameOverStatsText = CreateLabel(root.transform, "GoStats", "", useBody, 15, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.MiddleCenter, 82.0f);
            gameOverStatsText.lineSpacing = 1.42f;

            CreateSpacer(root.transform, 18.0f);

            GameObject btnCol = new GameObject("GoActions");
            btnCol.transform.SetParent(root.transform, false);
            VerticalLayoutGroup btnVlg = btnCol.AddComponent<VerticalLayoutGroup>();
            btnVlg.padding = new RectOffset(140, 140, 0, 0);
            btnVlg.spacing = 8.0f;
            btnVlg.childControlWidth = true;
            btnVlg.childControlHeight = true;
            btnVlg.childForceExpandWidth = true;
            btnVlg.childForceExpandHeight = false;

            gameOverPrimaryButton = CreateEditorialButton(btnCol.transform, "Btn_GoRetry", "현재 층 체크포인트에서 재도전", 48.0f, 20, TextAnchor.MiddleCenter, true, true, OnGameOverRetryClicked, out _);
            CreateEditorialButton(btnCol.transform, "Btn_GoTitle", "타이틀 메뉴로 돌아가기", 42.0f, 17, TextAnchor.MiddleCenter, false, true, RequestReturnToTitle, out _);
            CreateEditorialButton(btnCol.transform, "Btn_GoQuit", "게임 종료", 40.0f, 16, TextAnchor.MiddleCenter, true, true, RequestQuitGame, out _);

            root.SetActive(false);
            return root;
        }

        private GameObject CreateDarkroomSheet(Transform parent, string name, float width, float height, Color topRuleColor, int padL, int padR, int padT, int padB, bool showTopAccentRule = false)
        {
            GameObject sheet = new GameObject(name);
            sheet.transform.SetParent(parent, false);
            RectTransform rt = sheet.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);

            UnityEngine.UI.Image bg = sheet.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = ScotomaUiTheme.GetTerminalPanelSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = Color.white;

            if (showTopAccentRule)
            {
                GameObject topRule = new GameObject("TopAccentRule");
                topRule.transform.SetParent(sheet.transform, false);
                RectTransform trt = topRule.AddComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.0f, 1.0f);
                trt.anchorMax = new Vector2(1.0f, 1.0f);
                trt.pivot = new Vector2(0.5f, 1.0f);
                trt.anchoredPosition = Vector2.zero;
                trt.sizeDelta = new Vector2(0.0f, 2.0f);
                UnityEngine.UI.Image trImg = topRule.AddComponent<UnityEngine.UI.Image>();
                trImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
                trImg.color = topRuleColor;
                trImg.raycastTarget = false;
                LayoutElement trLe = topRule.AddComponent<LayoutElement>();
                trLe.ignoreLayout = true;
            }

            VerticalLayoutGroup layout = sheet.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padL, padR, padT, padB);
            layout.spacing = 14.0f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            sheet.SetActive(false);
            return sheet;
        }

        private static Text CreateLabel(Transform parent, string name, string text, Font font, int size, FontStyle style, Color color, TextAnchor align, float height)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minHeight = height * 0.7f;
            le.preferredHeight = height;
            return t;
        }

        private static void CreateDivider(Transform parent, Color color)
        {
            ScotomaUiTheme.CreateHairline(parent, color, 1.0f, "HairlineDivider");
        }

        private static void CreateVerticalDivider(Transform parent, Color color)
        {
            GameObject div = new GameObject("VerticalHairline");
            div.transform.SetParent(parent, false);
            UnityEngine.UI.Image img = div.AddComponent<UnityEngine.UI.Image>();
            img.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            img.color = color;
            img.raycastTarget = false;
            LayoutElement le = div.AddComponent<LayoutElement>();
            le.minWidth = 1.0f;
            le.preferredWidth = 1.0f;
            le.flexibleWidth = 0.0f;
            le.flexibleHeight = 1.0f;
        }

        private static void CreateSpacer(Transform parent, float height)
        {
            GameObject spacer = new GameObject("Spacer");
            spacer.transform.SetParent(parent, false);
            LayoutElement le = spacer.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0.0f;
        }

        private static GameObject CreateHorizontalRow(Transform parent, string name, float height)
        {
            GameObject row = new GameObject(name);
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 16.0f;
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            return row;
        }

        private static Text CreateRowLabel(Transform parent, string label, Font font, float width)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.text = label;
            t.font = font;
            t.fontSize = 17;
            t.color = ScotomaUiTheme.BoneIvory;
            t.alignment = TextAnchor.MiddleLeft;
            t.raycastTarget = false;
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minWidth = width;
            le.preferredWidth = width;
            le.preferredHeight = 36.0f;
            return t;
        }

        private void CreateSliderRow(Transform parent, string label, float min, float max, Font font, out Slider slider, out Text valueText, UnityEngine.Events.UnityAction<float> onChanged)
        {
            GameObject row = CreateHorizontalRow(parent, "Row_" + label, 44.0f);
            CreateRowLabel(row.transform, label, font, 210.0f);

            GameObject sliderObj = new GameObject("Slider");
            sliderObj.transform.SetParent(row.transform, false);
            LayoutElement sLe = sliderObj.AddComponent<LayoutElement>();
            sLe.flexibleWidth = 1.0f;
            sLe.preferredHeight = 30.0f;

            // 얇은 2px 헤어라인 트랙
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRt = bgObj.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0.0f, 0.5f);
            bgRt.anchorMax = new Vector2(1.0f, 0.5f);
            bgRt.pivot = new Vector2(0.5f, 0.5f);
            bgRt.sizeDelta = new Vector2(0.0f, 2.0f);
            UnityEngine.UI.Image bgImg = bgObj.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            bgImg.color = ScotomaUiTheme.HairlineRuleStrong;

            // Fill area (2px 텅스텐 채움)
            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0.0f, 0.5f);
            faRt.anchorMax = new Vector2(1.0f, 0.5f);
            faRt.pivot = new Vector2(0.5f, 0.5f);
            faRt.sizeDelta = new Vector2(0.0f, 2.0f);

            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillArea.transform, false);
            RectTransform fRt = fillObj.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image fillImg = fillObj.AddComponent<UnityEngine.UI.Image>();
            fillImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            fillImg.color = ScotomaUiTheme.PaleTungsten;

            // 정밀 눈금 핀 핸들 (4×20px)
            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderObj.transform, false);
            RectTransform haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(4.0f, 0.0f);
            haRt.offsetMax = new Vector2(-4.0f, 0.0f);

            GameObject handleObj = new GameObject("Handle");
            handleObj.transform.SetParent(handleArea.transform, false);
            RectTransform hRt = handleObj.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(6.0f, 20.0f);
            UnityEngine.UI.Image handleImg = handleObj.AddComponent<UnityEngine.UI.Image>();
            handleImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            handleImg.color = ScotomaUiTheme.BoneIvory;

            slider = sliderObj.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            ColorBlock scb = slider.colors;
            scb.normalColor = ScotomaUiTheme.BoneIvory;
            scb.highlightedColor = ScotomaUiTheme.PaleTungsten;
            scb.selectedColor = ScotomaUiTheme.PaleTungsten;
            scb.pressedColor = ScotomaUiTheme.ClinicalOchre;
            slider.colors = scb;
            slider.onValueChanged.AddListener(onChanged);

            GameObject valObj = new GameObject("ValueText");
            valObj.transform.SetParent(row.transform, false);
            valueText = valObj.AddComponent<Text>();
            valueText.font = font;
            valueText.fontSize = 16;
            valueText.fontStyle = FontStyle.Normal;
            valueText.color = ScotomaUiTheme.PaleTungsten;
            valueText.alignment = TextAnchor.MiddleRight;
            valueText.raycastTarget = false;
            LayoutElement vLe = valObj.AddComponent<LayoutElement>();
            vLe.minWidth = 76.0f;
            vLe.preferredWidth = 76.0f;
            vLe.preferredHeight = 36.0f;
        }

        private Button CreateEditorialButton(
            Transform parent,
            string name,
            string label,
            float height,
            int fontSize,
            TextAnchor alignment,
            bool destructive,
            bool bottomUnderlineMarker,
            UnityEngine.Events.UnityAction onClick,
            out Text labelText)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);

            UnityEngine.UI.Image wash = btnObj.AddComponent<UnityEngine.UI.Image>();
            wash.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            wash.color = Color.clear;
            wash.raycastTarget = true;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = wash;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);

            LayoutElement le = btnObj.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            GameObject markerObj = new GameObject("FocusMarker");
            markerObj.transform.SetParent(btnObj.transform, false);
            RectTransform mRt = markerObj.AddComponent<RectTransform>();
            if (bottomUnderlineMarker)
            {
                mRt.anchorMin = new Vector2(0.0f, 0.0f);
                mRt.anchorMax = new Vector2(1.0f, 0.0f);
                mRt.pivot = new Vector2(0.5f, 0.0f);
                mRt.anchoredPosition = Vector2.zero;
                mRt.sizeDelta = new Vector2(0.0f, 1.5f);
            }
            else
            {
                mRt.anchorMin = new Vector2(0.0f, 0.5f);
                mRt.anchorMax = new Vector2(0.0f, 0.5f);
                mRt.pivot = new Vector2(0.0f, 0.5f);
                mRt.anchoredPosition = Vector2.zero;
                mRt.sizeDelta = new Vector2(2.0f, Mathf.Min(22.0f, height * 0.52f));
            }
            UnityEngine.UI.Image markerImg = markerObj.AddComponent<UnityEngine.UI.Image>();
            markerImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            markerImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            float leftPad = alignment == TextAnchor.MiddleLeft ? 14.0f : 12.0f;
            trt.offsetMin = new Vector2(leftPad, 0.0f);
            trt.offsetMax = new Vector2(-12.0f, 0.0f);

            Text txt = txtObj.AddComponent<Text>();
            txt.text = label;
            txt.font = bodyFont != null ? bodyFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Normal;
            txt.alignment = alignment;
            txt.raycastTarget = false;
            labelText = txt;

            ScotomaUiInteractiveRow row = btnObj.AddComponent<ScotomaUiInteractiveRow>();
            Color normalColor = destructive ? ScotomaUiTheme.AshInk : ScotomaUiTheme.BoneIvory;
            Color focusColor = destructive ? ScotomaUiTheme.CrimsonText : ScotomaUiTheme.PaleTungsten;
            Color markerColor = destructive ? ScotomaUiTheme.ArterialCrimson : ScotomaUiTheme.PaleTungsten;
            Color washColor = destructive ? ScotomaUiTheme.CrimsonWash : ScotomaUiTheme.PaleTungstenWash;
            float slidePx = alignment == TextAnchor.MiddleLeft ? 6.0f : 0.0f;
            row.Configure(txt, markerImg, wash, normalColor, focusColor, markerColor, washColor, slidePx);

            return btn;
        }

        private Button CreateInlineOptionButton(Transform parent, string name, string initialValue, float height, int fontSize, UnityEngine.Events.UnityAction onClick, out Text valueText)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);

            UnityEngine.UI.Image wash = btnObj.AddComponent<UnityEngine.UI.Image>();
            wash.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            wash.color = Color.clear;
            wash.raycastTarget = true;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = wash;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);

            LayoutElement le = btnObj.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            GameObject underline = new GameObject("ValueUnderline");
            underline.transform.SetParent(btnObj.transform, false);
            RectTransform uRt = underline.AddComponent<RectTransform>();
            uRt.anchorMin = new Vector2(0.0f, 0.0f);
            uRt.anchorMax = new Vector2(1.0f, 0.0f);
            uRt.pivot = new Vector2(0.5f, 0.0f);
            uRt.anchoredPosition = Vector2.zero;
            uRt.sizeDelta = new Vector2(0.0f, 1.5f);
            UnityEngine.UI.Image uImg = underline.AddComponent<UnityEngine.UI.Image>();
            uImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            uImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(12.0f, 0.0f);
            trt.offsetMax = new Vector2(-12.0f, 0.0f);

            Text txt = txtObj.AddComponent<Text>();
            txt.text = initialValue;
            txt.font = bodyFont != null ? bodyFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Normal;
            txt.alignment = TextAnchor.MiddleRight;
            txt.raycastTarget = false;
            valueText = txt;

            ScotomaUiInteractiveRow row = btnObj.AddComponent<ScotomaUiInteractiveRow>();
            row.Configure(txt, uImg, wash, ScotomaUiTheme.BoneIvory, ScotomaUiTheme.PaleTungsten, ScotomaUiTheme.PaleTungsten, ScotomaUiTheme.PaleTungstenWash, 0.0f);

            return btn;
        }

        #endregion
    }
}
