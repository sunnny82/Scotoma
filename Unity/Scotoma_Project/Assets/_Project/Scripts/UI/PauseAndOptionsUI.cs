using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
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
    public sealed class PauseAndOptionsUI : MonoBehaviour
    {
        private enum OverlayMode
        {
            Closed = 0,
            PauseMain = 1,
            Options = 2,
            Archive = 3,
            VictoryEnding = 4,
            GameOver = 5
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
        private Font bodyFont;

        private GameObject backdropRoot;
        private GameObject pauseMainPanel;
        private GameObject optionsPanel;
        private GameObject archivePanel;
        private GameObject victoryPanel;
        private GameObject gameOverPanel;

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

        private Text victoryStatsText;
        private Text gameOverReasonText;
        private Text gameOverStatsText;
        private Action onGameOverRetryCallback;

        public bool IsGameOver => mode == OverlayMode.GameOver;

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
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SubscribeTransitionEvents();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.OnRooftopEscapeEndingTriggered -= HandleRooftopEscapeEnding;
            }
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
            if (DocumentReaderUI.IsReading) return;
            if (FloorTransitionManager.Instance != null && FloorTransitionManager.Instance.IsTransitioning) return;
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

            if (titleFont != null)
            {
                Destroy(titleFont);
                titleFont = null;
            }

            if (bodyFont != null)
            {
                Destroy(bodyFont);
                bodyFont = null;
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
            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame ||
                BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame)
            {
                return;
            }

            if (FloorTransitionManager.Instance != null && FloorTransitionManager.Instance.IsTransitioning)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (mode == OverlayMode.VictoryEnding || mode == OverlayMode.GameOver)
                {
                    return;
                }

                if (mode == OverlayMode.Options || mode == OverlayMode.Archive)
                {
                    ScotomaUserSettings.Save();
                    SetOverlayMode(OverlayMode.PauseMain);
                    PlayUiClick(0.95f);
                    return;
                }

                if (mode == OverlayMode.PauseMain)
                {
                    ResumeGame();
                    return;
                }

                if (IsGameplayScene())
                {
                    OpenPauseMenu();
                }
            }
        }

        public void TogglePause()
        {
            if (DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen || mode == OverlayMode.VictoryEnding || mode == OverlayMode.GameOver) return;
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
            if (mode == OverlayMode.VictoryEnding || mode == OverlayMode.GameOver) return;

            EnsureEventSystemExists();

            if (!isOpen)
            {
                previousTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1.0f;
                Time.timeScale = 0.0f;
            }

            isOpen = true;
            ApplyPlayerAndCursorForMenu(true);
            RefreshPauseStatusSummary();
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

            RefreshOptionControlsFromSettings();
            SetOverlayMode(OverlayMode.Options);
            PlayUiClick(1.04f);
        }

        public void OpenArchiveTab()
        {
            if (!isOpen)
            {
                OpenPauseMenu();
            }

            RebuildArchiveList();
            SetOverlayMode(OverlayMode.Archive);
            PlayUiClick(1.04f);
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
            EnsureEventSystemExists();
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            BreakerPuzzleUI.Instance?.ForceCloseImmediate(false);

            onGameOverRetryCallback = null;
            isOpen = true;
            previousTimeScale = 1.0f;
            Time.timeScale = 0.0f;
            ApplyPlayerAndCursorForMenu(true);
            RefreshVictorySummary();
            SetOverlayMode(OverlayMode.VictoryEnding);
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
            if (isOpen)
            {
                isOpen = false;
                lastClosedFrame = Time.frameCount;
                Time.timeScale = 1.0f;
            }

            mode = OverlayMode.Closed;
            onGameOverRetryCallback = null;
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
            ShowEscapeEnding();
        }

        private void SetOverlayMode(OverlayMode nextMode)
        {
            mode = nextMode;
            bool visible = nextMode != OverlayMode.Closed;
            if (backdropRoot != null) backdropRoot.SetActive(visible);
            if (pauseMainPanel != null) pauseMainPanel.SetActive(nextMode == OverlayMode.PauseMain);
            if (optionsPanel != null) optionsPanel.SetActive(nextMode == OverlayMode.Options);
            if (archivePanel != null) archivePanel.SetActive(nextMode == OverlayMode.Archive);
            if (victoryPanel != null) victoryPanel.SetActive(nextMode == OverlayMode.VictoryEnding);
            if (gameOverPanel != null) gameOverPanel.SetActive(nextMode == OverlayMode.GameOver);
        }

        private void ApplyPlayerAndCursorForMenu(bool menuOpened)
        {
            MapWalkthroughControls walkthrough = FindAnyObjectByType<MapWalkthroughControls>();
            if (walkthrough != null)
            {
                walkthrough.SetCapturedExternal(!menuOpened);
            }
            else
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
        }

        private static void EnsureEventSystemExists()
        {
            EventSystem es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("Runtime_UI_EventSystem");
                es = esObj.AddComponent<EventSystem>();
            }
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null) Destroy(legacy);
            if (es.GetComponent<InputSystemUIInputModule>() == null) es.gameObject.AddComponent<InputSystemUIInputModule>();
#else
            if (es.GetComponent<BaseInputModule>() == null) es.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        private void RefreshPauseStatusSummary()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            int readCount = DocumentReaderUI.Instance != null ? DocumentReaderUI.Instance.ReadDocumentCount : 0;

            string floorLabel = ResolveCurrentFloorLabel();
            string timeLabel = FormatTime(ftm != null ? ftm.RunElapsedSeconds : Time.timeSinceLevelLoad);

            string items = BuildInventorySummary(ftm);
            if (pauseStatusText != null)
            {
                pauseStatusText.text = $"{floorLabel}  |  경과 {timeLabel}  |  단서 {readCount}/{TotalClueCount}\n보유 장비: {items}";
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
            string timeLabel = FormatTime(ftm != null ? ftm.RunElapsedSeconds : Time.timeSinceLevelLoad);
            bool monsterDefeated = ftm != null && ftm.Progress.IsMonsterDefeated;

            if (victoryStatsText != null)
            {
                victoryStatsText.text =
                    $"탈출 소요 시간:  {timeLabel}\n" +
                    $"수집한 연구 단서:  {readCount} / {TotalClueCount}\n" +
                    $"격리실 선행 변이체 처치:  {(monsterDefeated ? "완료 (NC-7 괴사 주사)" : "우회 탈출")}";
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
                gameOverStatsText.text =
                    $"위치:  {floorLabel}\n" +
                    $"경과 시간:  {timeLabel}   |   수집 단서:  {readCount} / {TotalClueCount}\n" +
                    "※ 체크포인트 재도전 시 획득한 키카드와 단서 기록은 유지됩니다.";
            }
        }

        private static string ResolveCurrentFloorLabel()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            switch (sceneName)
            {
                case "Entrance_Lobby": return "1F 메인 로비 / B1 전기실";
                case "Floor2_ResearchLab":
                case "Map_Blockout_A": return "2F 연구원 업무실";
                case "Floor3_ExperimentLab": return "3F 약물 임상 실험실";
                case "Floor4_PatientWard": return "4F 피실험자 병동";
                default: return sceneName;
            }
        }

        private static string BuildInventorySummary(FloorTransitionManager ftm)
        {
            if (ftm == null) return "없음";
            RunProgressState p = ftm.Progress;
            List<string> list = new List<string>(6);
            if (p.HasLobby1FKeycard) list.Add("1F 키카드");
            if (p.HasFloor2To3FKeycard) list.Add("3F 키카드");
            if (p.HasFloor3To4FKeycard) list.Add("4F 키카드");
            if (p.HasNecrosisSyringe) list.Add("괴사 주사기");
            if (p.HasMainEntrancePass) list.Add("정문 출입증");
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

            if (GameManager.Instance != null)
            {
                GameManager.Instance.ResetRun();
                GameManager.Instance.StartGame();
            }
        }

        private void OnRestartCurrentFloorClicked()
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
                LobbyPowerAndPuzzleController.Instance.ResetPuzzleState();
                PlayerController player = FindAnyObjectByType<PlayerController>();
                BasementMapTraversal traversal = player != null ? player.GetComponent<BasementMapTraversal>() : null;
                traversal?.ResetTraversal();
                if (player != null)
                {
                    player.ResetPlayer(new Vector3(0.0f, 0.05f, -1.2f), Quaternion.identity);
                }
                return;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.ResetRun();
                GameManager.Instance.StartGame();
            }
        }

        private void OnRestartFromLobbyClicked()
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

        private void OnReturnToTitleClicked()
        {
            PlayUiClick(0.92f);
            ScotomaUserSettings.Save();
            ForceCloseImmediate(false);

            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.ReturnToTitleMenu();
            }
            else
            {
                Time.timeScale = 1.0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("Main");
            }
        }

        private void OnQuitGameClicked()
        {
            ScotomaUserSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnResetOptionsClicked()
        {
            ScotomaUserSettings.ResetToDefaults();
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.06f);
        }

        private void OnToggleInvertYClicked()
        {
            ScotomaUserSettings.InvertY = !ScotomaUserSettings.InvertY;
            RefreshOptionControlsFromSettings();
            PlayUiClick(1.02f);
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
                string badge = captured.DiagramType == ClueDiagramType.ScotomaVisionDiagram ? "  [시야각 도식]" : string.Empty;
                string label = $"{i + 1:00}.  {captured.Title}{badge}";
                Button rowBtn = CreateMenuButton(
                    archiveListContainer,
                    "ArchiveRow_" + i,
                    label,
                    44.0f,
                    new Color(0.11f, 0.15f, 0.18f, 0.95f),
                    new Color(0.17f, 0.28f, 0.30f, 1.0f),
                    TextAnchor.MiddleLeft,
                    18,
                    () =>
                    {
                        PlayUiClick(1.06f);
                        DocumentReaderUI.EnsureInstance().OpenDocument(captured);
                    });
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
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            string[] fontCandidates = { "Malgun Gothic", "맑은 고딕", "AppleGothic", "NanumGothic", "Arial" };
            titleFont = Font.CreateDynamicFontFromOSFont(fontCandidates, 32);
            bodyFont = Font.CreateDynamicFontFromOSFont(fontCandidates, 20);
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font useTitle = titleFont != null ? titleFont : fallback;
            Font useBody = bodyFont != null ? bodyFont : fallback;

            backdropRoot = new GameObject("PauseAndOptions_Backdrop");
            backdropRoot.transform.SetParent(transform, false);
            RectTransform backdropRt = backdropRoot.AddComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;

            Image dim = backdropRoot.AddComponent<Image>();
            dim.color = new Color(0.03f, 0.04f, 0.06f, 0.80f);

            pauseMainPanel = BuildPauseMainPanel(backdropRoot.transform, useTitle, useBody);
            optionsPanel = BuildOptionsPanel(backdropRoot.transform, useTitle, useBody);
            archivePanel = BuildArchivePanel(backdropRoot.transform, useTitle, useBody);
            victoryPanel = BuildVictoryPanel(backdropRoot.transform, useTitle, useBody);
            gameOverPanel = BuildGameOverPanel(backdropRoot.transform, useTitle, useBody);

            backdropRoot.SetActive(false);
        }

        private GameObject BuildPauseMainPanel(Transform parent, Font useTitle, Font useBody)
        {
            GameObject card = CreateCardShell(parent, "PauseMainCard", 560.0f, 650.0f, new Color(0.22f, 0.62f, 0.60f, 0.85f));
            CreateLabel(card.transform, "PauseStamp", "SCOTOMA // SYSTEM PAUSED", useBody, 15, FontStyle.Bold, new Color(0.42f, 0.84f, 0.80f, 1.0f), TextAnchor.MiddleLeft, 22.0f);
            CreateLabel(card.transform, "PauseTitle", "일시정지", useTitle, 32, FontStyle.Bold, new Color(0.94f, 0.96f, 0.96f, 1.0f), TextAnchor.MiddleLeft, 44.0f);
            pauseStatusText = CreateLabel(card.transform, "PauseStatus", "", useBody, 16, FontStyle.Normal, new Color(0.70f, 0.76f, 0.78f, 1.0f), TextAnchor.UpperLeft, 48.0f);
            CreateDivider(card.transform, new Color(0.30f, 0.44f, 0.46f, 0.55f));

            CreateMenuButton(card.transform, "Btn_Resume", "계속하기  [ESC]", 52.0f, new Color(0.14f, 0.34f, 0.34f, 0.98f), new Color(0.20f, 0.48f, 0.48f, 1.0f), TextAnchor.MiddleCenter, 20, ResumeGame);
            CreateMenuButton(card.transform, "Btn_Options", "환경 설정  (음량 · 감도 · 시야각)", 48.0f, new Color(0.12f, 0.15f, 0.19f, 0.96f), new Color(0.19f, 0.26f, 0.31f, 1.0f), TextAnchor.MiddleCenter, 19, OpenOptionsTab);

            Button archiveBtn = CreateMenuButton(card.transform, "Btn_Archive", $"수집 단서 기록 (0 / {TotalClueCount})", 48.0f, new Color(0.12f, 0.15f, 0.19f, 0.96f), new Color(0.19f, 0.26f, 0.31f, 1.0f), TextAnchor.MiddleCenter, 19, OpenArchiveTab);
            archiveButtonLabel = archiveBtn.GetComponentInChildren<Text>();

            CreateMenuButton(card.transform, "Btn_RestartFloor", "현재 층 체크포인트 재시작", 46.0f, new Color(0.12f, 0.15f, 0.19f, 0.96f), new Color(0.22f, 0.25f, 0.30f, 1.0f), TextAnchor.MiddleCenter, 18, OnRestartCurrentFloorClicked);
            CreateMenuButton(card.transform, "Btn_RestartLobby", "처음부터 다시 시작 (1층 로비)", 46.0f, new Color(0.12f, 0.15f, 0.19f, 0.96f), new Color(0.22f, 0.25f, 0.30f, 1.0f), TextAnchor.MiddleCenter, 18, OnRestartFromLobbyClicked);
            CreateMenuButton(card.transform, "Btn_ReturnTitle", "타이틀 메뉴로 돌아가기", 46.0f, new Color(0.15f, 0.13f, 0.14f, 0.96f), new Color(0.32f, 0.20f, 0.20f, 1.0f), TextAnchor.MiddleCenter, 18, OnReturnToTitleClicked);
            CreateMenuButton(card.transform, "Btn_Quit", "게임 종료", 44.0f, new Color(0.20f, 0.10f, 0.10f, 0.96f), new Color(0.42f, 0.16f, 0.16f, 1.0f), TextAnchor.MiddleCenter, 18, OnQuitGameClicked);

            return card;
        }

        private GameObject BuildOptionsPanel(Transform parent, Font useTitle, Font useBody)
        {
            GameObject card = CreateCardShell(parent, "OptionsCard", 680.0f, 670.0f, new Color(0.22f, 0.62f, 0.60f, 0.85f));
            CreateLabel(card.transform, "OptStamp", "SCOTOMA // CONFIGURATION", useBody, 15, FontStyle.Bold, new Color(0.42f, 0.84f, 0.80f, 1.0f), TextAnchor.MiddleLeft, 22.0f);
            CreateLabel(card.transform, "OptTitle", "환경 설정", useTitle, 30, FontStyle.Bold, new Color(0.94f, 0.96f, 0.96f, 1.0f), TextAnchor.MiddleLeft, 42.0f);
            CreateDivider(card.transform, new Color(0.30f, 0.44f, 0.46f, 0.55f));

            CreateSliderRow(card.transform, "전체 음량", 0.0f, 1.0f, useBody, out masterVolumeSlider, out masterVolumeValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.MasterVolume = v;
                masterVolumeValueText.text = Mathf.RoundToInt(v * 100.0f) + "%";
            });

            CreateSliderRow(card.transform, "효과음 (SFX)", 0.0f, 1.0f, useBody, out sfxVolumeSlider, out sfxVolumeValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.SfxVolume = v;
                sfxVolumeValueText.text = Mathf.RoundToInt(v * 100.0f) + "%";
            });

            CreateSliderRow(card.transform, "환경음 · 생체음", 0.0f, 1.0f, useBody, out ambienceVolumeSlider, out ambienceVolumeValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.AmbienceVolume = v;
                ambienceVolumeValueText.text = Mathf.RoundToInt(v * 100.0f) + "%";
            });

            CreateDivider(card.transform, new Color(0.25f, 0.30f, 0.34f, 0.45f));

            CreateSliderRow(card.transform, "마우스 감도", ScotomaUserSettings.MinMouseSensitivity, ScotomaUserSettings.MaxMouseSensitivity, useBody, out sensitivitySlider, out sensitivityValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.MouseSensitivity = v;
                sensitivityValueText.text = v.ToString("F1");
            });

            CreateSliderRow(card.transform, "시야각 (FOV)", ScotomaUserSettings.MinFieldOfView, ScotomaUserSettings.MaxFieldOfView, useBody, out fovSlider, out fovValueText, v =>
            {
                if (suppressSliderCallbacks) return;
                ScotomaUserSettings.FieldOfView = v;
                fovValueText.text = Mathf.RoundToInt(v) + "°";
            });

            // Y축 반전 토글 행
            GameObject toggleRow = CreateHorizontalRow(card.transform, "InvertYRow", 44.0f);
            CreateRowLabel(toggleRow.transform, "Y축 시점 반전", useBody, 220.0f);
            Button invBtn = CreateMenuButton(toggleRow.transform, "Btn_InvertY", "꺼짐 (OFF)", 40.0f, new Color(0.14f, 0.18f, 0.22f, 0.96f), new Color(0.22f, 0.36f, 0.38f, 1.0f), TextAnchor.MiddleCenter, 18, OnToggleInvertYClicked);
            LayoutElement invLe = invBtn.GetComponent<LayoutElement>();
            invLe.flexibleWidth = 1.0f;
            invertYButtonText = invBtn.GetComponentInChildren<Text>();

            CreateDivider(card.transform, new Color(0.25f, 0.30f, 0.34f, 0.45f));

            GameObject actionRow = CreateHorizontalRow(card.transform, "OptionsFooterRow", 48.0f);
            Button resetBtn = CreateMenuButton(actionRow.transform, "Btn_ResetOpt", "기본값 복원", 46.0f, new Color(0.18f, 0.14f, 0.14f, 0.96f), new Color(0.34f, 0.20f, 0.20f, 1.0f), TextAnchor.MiddleCenter, 18, OnResetOptionsClicked);
            resetBtn.GetComponent<LayoutElement>().flexibleWidth = 1.0f;

            Button backBtn = CreateMenuButton(actionRow.transform, "Btn_BackFromOpt", "저장 후 돌아가기 [ESC]", 46.0f, new Color(0.14f, 0.34f, 0.34f, 0.98f), new Color(0.20f, 0.48f, 0.48f, 1.0f), TextAnchor.MiddleCenter, 18, () =>
            {
                ScotomaUserSettings.Save();
                SetOverlayMode(OverlayMode.PauseMain);
                PlayUiClick(0.95f);
            });
            backBtn.GetComponent<LayoutElement>().flexibleWidth = 1.3f;

            return card;
        }

        private GameObject BuildArchivePanel(Transform parent, Font useTitle, Font useBody)
        {
            GameObject card = CreateCardShell(parent, "ArchiveCard", 720.0f, 690.0f, new Color(0.75f, 0.64f, 0.34f, 0.85f));
            CreateLabel(card.transform, "ArchStamp", "SCOTOMA // COLLECTED CLUE LOG", useBody, 15, FontStyle.Bold, new Color(0.90f, 0.78f, 0.46f, 1.0f), TextAnchor.MiddleLeft, 22.0f);
            CreateLabel(card.transform, "ArchTitle", "수집 단서 기록", useTitle, 30, FontStyle.Bold, new Color(0.94f, 0.96f, 0.96f, 1.0f), TextAnchor.MiddleLeft, 42.0f);
            CreateDivider(card.transform, new Color(0.50f, 0.44f, 0.28f, 0.55f));

            archiveEmptyText = CreateLabel(card.transform, "ArchiveEmpty", "아직 열람한 연구소 단서 문서가 없습니다.\n각 층 책상과 기록판의 서류를 [E] 키로 확인하면 여기에 저장됩니다.", useBody, 18, FontStyle.Normal, new Color(0.68f, 0.72f, 0.75f, 1.0f), TextAnchor.MiddleCenter, 100.0f);

            GameObject listObj = new GameObject("ArchiveListContainer");
            listObj.transform.SetParent(card.transform, false);
            VerticalLayoutGroup listLayout = listObj.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 8.0f;
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;
            LayoutElement listLe = listObj.AddComponent<LayoutElement>();
            listLe.flexibleHeight = 1.0f;
            archiveListContainer = listObj.transform;

            CreateMenuButton(card.transform, "Btn_BackFromArchive", "돌아가기  [ESC]", 48.0f, new Color(0.14f, 0.34f, 0.34f, 0.98f), new Color(0.20f, 0.48f, 0.48f, 1.0f), TextAnchor.MiddleCenter, 19, () =>
            {
                SetOverlayMode(OverlayMode.PauseMain);
                PlayUiClick(0.95f);
            });

            return card;
        }

        private GameObject BuildVictoryPanel(Transform parent, Font useTitle, Font useBody)
        {
            GameObject card = CreateCardShell(parent, "VictoryCard", 640.0f, 540.0f, new Color(0.86f, 0.72f, 0.32f, 0.92f));
            CreateLabel(card.transform, "VicStamp", "ESCAPE CONFIRMED // ROOFTOP HELIPAD", useBody, 16, FontStyle.Bold, new Color(0.96f, 0.82f, 0.42f, 1.0f), TextAnchor.MiddleCenter, 24.0f);
            CreateLabel(card.transform, "VicTitle", "연구소 탈출 성공", useTitle, 38, FontStyle.Bold, new Color(0.98f, 0.98f, 0.96f, 1.0f), TextAnchor.MiddleCenter, 54.0f);
            CreateDivider(card.transform, new Color(0.75f, 0.64f, 0.34f, 0.65f));

            CreateLabel(card.transform, "VicNarrative", "옥상 헬기장 방화문을 열고 유전자 조작 연구소에서 벗어났습니다.\n변이체의 시야 사각지대를 뚫고 살아남은 기록이 보존됩니다.", useBody, 19, FontStyle.Normal, new Color(0.84f, 0.88f, 0.90f, 1.0f), TextAnchor.MiddleCenter, 66.0f);
            victoryStatsText = CreateLabel(card.transform, "VicStats", "", useBody, 19, FontStyle.Bold, new Color(0.58f, 0.92f, 0.88f, 1.0f), TextAnchor.MiddleCenter, 96.0f);

            CreateMenuButton(card.transform, "Btn_VicRestart", "처음부터 다시 도전하기 (1층 로비)", 50.0f, new Color(0.14f, 0.36f, 0.35f, 0.98f), new Color(0.20f, 0.52f, 0.50f, 1.0f), TextAnchor.MiddleCenter, 19, OnRestartFromLobbyClicked);
            CreateMenuButton(card.transform, "Btn_VicTitle", "타이틀 메뉴로 돌아가기", 48.0f, new Color(0.13f, 0.16f, 0.20f, 0.96f), new Color(0.22f, 0.28f, 0.34f, 1.0f), TextAnchor.MiddleCenter, 19, OnReturnToTitleClicked);
            CreateMenuButton(card.transform, "Btn_VicQuit", "게임 종료", 44.0f, new Color(0.20f, 0.10f, 0.10f, 0.96f), new Color(0.42f, 0.16f, 0.16f, 1.0f), TextAnchor.MiddleCenter, 18, OnQuitGameClicked);

            return card;
        }

        private GameObject BuildGameOverPanel(Transform parent, Font useTitle, Font useBody)
        {
            GameObject card = CreateCardShell(parent, "GameOverCard", 660.0f, 540.0f, new Color(0.86f, 0.20f, 0.18f, 0.94f));
            CreateLabel(card.transform, "GoStamp", "SIGNAL LOST // SUBJECT TERMINATED", useBody, 16, FontStyle.Bold, new Color(0.96f, 0.34f, 0.30f, 1.0f), TextAnchor.MiddleCenter, 24.0f);
            CreateLabel(card.transform, "GoTitle", "변이체에게 포착됨", useTitle, 38, FontStyle.Bold, new Color(0.98f, 0.94f, 0.94f, 1.0f), TextAnchor.MiddleCenter, 54.0f);
            CreateDivider(card.transform, new Color(0.76f, 0.22f, 0.20f, 0.68f));

            gameOverReasonText = CreateLabel(card.transform, "GoReason", "", useBody, 19, FontStyle.Normal, new Color(0.90f, 0.86f, 0.86f, 1.0f), TextAnchor.MiddleCenter, 72.0f);
            gameOverStatsText = CreateLabel(card.transform, "GoStats", "", useBody, 17, FontStyle.Bold, new Color(0.68f, 0.82f, 0.86f, 1.0f), TextAnchor.MiddleCenter, 88.0f);

            CreateMenuButton(card.transform, "Btn_GoRetry", "현재 층 체크포인트에서 재도전", 52.0f, new Color(0.46f, 0.14f, 0.14f, 0.98f), new Color(0.68f, 0.20f, 0.20f, 1.0f), TextAnchor.MiddleCenter, 20, OnGameOverRetryClicked);
            CreateMenuButton(card.transform, "Btn_GoTitle", "타이틀 메뉴로 돌아가기", 46.0f, new Color(0.13f, 0.16f, 0.20f, 0.96f), new Color(0.22f, 0.28f, 0.34f, 1.0f), TextAnchor.MiddleCenter, 19, OnReturnToTitleClicked);
            CreateMenuButton(card.transform, "Btn_GoQuit", "게임 종료", 44.0f, new Color(0.18f, 0.10f, 0.10f, 0.96f), new Color(0.36f, 0.14f, 0.14f, 1.0f), TextAnchor.MiddleCenter, 18, OnQuitGameClicked);

            return card;
        }

        private GameObject CreateCardShell(Transform parent, string name, float width, float height, Color borderColor)
        {
            GameObject card = new GameObject(name);
            card.transform.SetParent(parent, false);
            RectTransform rt = card.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);

            Image bg = card.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.10f, 0.95f);

            Outline outline = card.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2.0f, -2.0f);

            VerticalLayoutGroup layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(40, 40, 32, 30);
            layout.spacing = 12.0f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            card.SetActive(false);
            return card;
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
            GameObject div = new GameObject("Divider");
            div.transform.SetParent(parent, false);
            Image img = div.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            LayoutElement le = div.AddComponent<LayoutElement>();
            le.minHeight = 2.0f;
            le.preferredHeight = 2.0f;
        }

        private static GameObject CreateHorizontalRow(Transform parent, string name, float height)
        {
            GameObject row = new GameObject(name);
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 14.0f;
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
            t.fontSize = 18;
            t.color = new Color(0.86f, 0.90f, 0.92f, 1.0f);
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
            CreateRowLabel(row.transform, label, font, 175.0f);

            GameObject sliderObj = new GameObject("Slider");
            sliderObj.transform.SetParent(row.transform, false);
            LayoutElement sLe = sliderObj.AddComponent<LayoutElement>();
            sLe.flexibleWidth = 1.0f;
            sLe.preferredHeight = 32.0f;

            // Track background
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRt = bgObj.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0.0f, 0.35f);
            bgRt.anchorMax = new Vector2(1.0f, 0.65f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.16f, 0.20f, 0.24f, 1.0f);

            // Fill area
            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0.0f, 0.35f);
            faRt.anchorMax = new Vector2(1.0f, 0.65f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillArea.transform, false);
            RectTransform fRt = fillObj.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = new Color(0.28f, 0.78f, 0.74f, 1.0f);

            // Handle slide area
            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderObj.transform, false);
            RectTransform haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(8.0f, 0.0f);
            haRt.offsetMax = new Vector2(-8.0f, 0.0f);

            GameObject handleObj = new GameObject("Handle");
            handleObj.transform.SetParent(handleArea.transform, false);
            RectTransform hRt = handleObj.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(18.0f, 26.0f);
            Image handleImg = handleObj.AddComponent<Image>();
            handleImg.color = new Color(0.92f, 0.96f, 0.96f, 1.0f);

            slider = sliderObj.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.onValueChanged.AddListener(onChanged);

            GameObject valObj = new GameObject("ValueText");
            valObj.transform.SetParent(row.transform, false);
            valueText = valObj.AddComponent<Text>();
            valueText.font = font;
            valueText.fontSize = 18;
            valueText.fontStyle = FontStyle.Bold;
            valueText.color = new Color(0.58f, 0.92f, 0.88f, 1.0f);
            valueText.alignment = TextAnchor.MiddleRight;
            valueText.raycastTarget = false;
            LayoutElement vLe = valObj.AddComponent<LayoutElement>();
            vLe.minWidth = 72.0f;
            vLe.preferredWidth = 72.0f;
            vLe.preferredHeight = 36.0f;
        }

        private Button CreateMenuButton(Transform parent, string name, string label, float height, Color normalColor, Color highlightColor, TextAnchor alignment, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);

            Image bg = btnObj.AddComponent<Image>();
            bg.color = Color.white;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            ColorBlock colors = btn.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = highlightColor;
            colors.selectedColor = highlightColor;
            colors.pressedColor = highlightColor * 0.85f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            LayoutElement le = btnObj.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(18.0f, 0.0f);
            trt.offsetMax = new Vector2(-18.0f, 0.0f);

            Text txt = txtObj.AddComponent<Text>();
            txt.text = label;
            txt.font = bodyFont != null ? bodyFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.92f, 0.95f, 0.96f, 1.0f);
            txt.alignment = alignment;
            txt.raycastTarget = false;

            return btn;
        }

        #endregion
    }
}
