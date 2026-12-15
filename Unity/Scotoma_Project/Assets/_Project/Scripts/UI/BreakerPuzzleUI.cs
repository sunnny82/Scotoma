using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Player;

namespace Scotoma.UI
{
    /// <summary>
    /// 분전함 개별 차단기 스위치 사양 (데이터 기반 확장 지원)
    /// </summary>
    public struct BreakerSwitchSpec
    {
        public string Code;
        public string Label;
        public int LoadKw;
        public bool IsRequired;
    }

    /// <summary>
    /// 분전함 퍼즐 구성 프리셋 (추후 상위 층·보조 분전함 재사용 가능)
    /// </summary>
    public struct BreakerPuzzleConfig
    {
        public string HeaderStamp;
        public string PanelTitle;
        public string Subtitle;
        public int TargetLoadKw;
        public int MaxSafeLoadKw;
        public int GaugeMaxKw;
        public BreakerSwitchSpec[] Switches;

        /// <summary>
        /// 지하 1층 비상 주분전반(Electrical_Main_Distribution) 5스위치 정격 부하 밸런싱 기본 프리셋.
        /// 목표 60 kW + 필수 회로(SW-01 비상 조명 +15kW, SW-03 중앙 승강기 +25kW) 동시 충족 시 유일해: SW-01 + SW-02(+20kW) + SW-03 = 60kW.
        /// </summary>
        public static BreakerPuzzleConfig CreateBasementMainPreset()
        {
            return new BreakerPuzzleConfig
            {
                HeaderStamp = "B1 MAIN DISTRIBUTION // 비상 주분전반",
                PanelTitle = "비상 전력 배전 제어반",
                Subtitle = "목표 정격 60 kW를 맞추고 [필수] 회로를 모두 투입하십시오. (60 kW 초과 시 과부하 차단)",
                TargetLoadKw = 60,
                MaxSafeLoadKw = 60,
                GaugeMaxKw = 90,
                Switches = new[]
                {
                    new BreakerSwitchSpec { Code = "SW-01", Label = "비상 조명", LoadKw = 15, IsRequired = true },
                    new BreakerSwitchSpec { Code = "SW-02", Label = "보안 게이트", LoadKw = 20, IsRequired = false },
                    new BreakerSwitchSpec { Code = "SW-03", Label = "중앙 승강기", LoadKw = 25, IsRequired = true },
                    new BreakerSwitchSpec { Code = "SW-04", Label = "배기 환풍기", LoadKw = 10, IsRequired = false },
                    new BreakerSwitchSpec { Code = "SW-05", Label = "냉각수 펌프", LoadKw = 35, IsRequired = false }
                }
            };
        }
    }

    /// <summary>
    /// 1차 정전 지하실 주분전반의 5스위치 정격 부하 밸런싱 퍼즐 UI 오버레이.
    /// 원본 씬(.unity) 수정 없이 런타임 캔버스(sortingOrder 600)로 구성되며,
    /// DocumentReaderUI / PauseAndOptionsUI와 동일한 IsOpen·LastClosedFrame 입력 가드 규약을 준수합니다.
    /// </summary>
    [DefaultExecutionOrder(-190)]
    public sealed partial class BreakerPuzzleUI : MonoBehaviour
    {
        private const int MaxSwitchSlots = 5;
        private const float OverloadTripDuration = 0.85f;
        private const float SolvedConfirmHoldDuration = 0.70f;

        private static BreakerPuzzleUI instance;
        public static BreakerPuzzleUI Instance => instance;

        private static bool isOpen = false;
        private static int lastClosedFrame = -1;

        public static bool IsOpen => isOpen;
        public static int LastClosedFrame => lastClosedFrame;

        private struct SwitchWidget
        {
            public GameObject Root;
            public Button Button;
            public Image CardBackground;
            public Image TopLed;
            public Text StateBadgeText;
            public Text KeyHintText;
            public Text CodeText;
            public Text LabelText;
            public GameObject RequiredBadge;
            public Image LeverTrack;
            public RectTransform LeverHandle;
            public Image LeverHandleImage;
            public Text LoadText;
        }

        private CanvasGroup rootCanvasGroup;
        private GameObject backdropRoot;
        private RectTransform outerFrameRect;
        private UnityEngine.UI.Image panelBorderImage;
        private Text stampText;
        private Text titleText;
        private Text subtitleText;
        private UnityEngine.UI.Image statusLampImage;
        private Text statusLampText;
        private Text loadReadoutText;
        private RectTransform overloadDangerZoneRect;
        private RectTransform gaugeFillRect;
        private UnityEngine.UI.Image gaugeFillImage;
        private RectTransform gaugeTargetMarkerRect;
        private RectTransform scaleTargetTickRect;
        private Text scaleTargetLabel;
        private Text scaleMaxLabel;
        private Text requiredChecklistText;
        private UnityEngine.UI.Image statusBannerBg;
        private Text statusBannerText;
        private Button resetButton;
        private Button closeButton;

        private readonly SwitchWidget[] switchWidgets = new SwitchWidget[MaxSwitchSlots];
        private readonly bool[] switchStates = new bool[MaxSwitchSlots];

        private Font runtimeTitleFont;
        private Font runtimeBodyFont;

        private BreakerPuzzleConfig activeConfig;
        private bool hasConfiguredPreset = false;
        private int activeSwitchCount = 0;
        private int currentLoadKw = 0;
        private bool isSolved = false;
        private bool isOverloadTripping = false;
        private bool isCompletingSolve = false;
        private float overloadTimer = 0.0f;
        private float solveConfirmTimer = 0.0f;
        private float targetAlpha = 0.0f;
        private int openedFrame = -1;

        private Vector3 worldPanelAnchor = new Vector3(-24.85f, -1.85f, 15.05f);
        private PlayerController cachedPlayer;
        private bool restorePlayerMoveOnClose = true;

        private Action<int, bool> onStateChangedCallback;
        private Action<int> onOverloadTrippedCallback;
        private Action onSolvedCallback;

        public bool IsSolved => isSolved;
        public bool IsOverloadTripping => isOverloadTripping;
        public int CurrentLoadKw => currentLoadKw;
        public int ActiveSwitchCount => activeSwitchCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BootstrapBeforeSceneLoad()
        {
            EnsureInstance();
        }

        public static BreakerPuzzleUI EnsureInstance()
        {
            if (instance != null) return instance;

            BreakerPuzzleUI existing = FindAnyObjectByType<BreakerPuzzleUI>();
            if (existing != null)
            {
                instance = existing;
                return instance;
            }

            GameObject host = new GameObject("Scotoma_BreakerPuzzleUI");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<BreakerPuzzleUI>();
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
            BuildRuntimeCanvas();
            ConfigurePreset(BreakerPuzzleConfig.CreateBasementMainPreset());
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            ScotomaUserSettings.OnSettingsChanged += HandleSettingsChanged;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ScotomaUserSettings.OnSettingsChanged -= HandleSettingsChanged;
        }

        private void HandleSettingsChanged()
        {
            if (isOpen && hasConfiguredPreset && !keypadMode && !morseMode && !cctvMode && !signalMode)
            {
                EvaluateAndRefresh(false);
            }
        }

        private void OnDestroy()
        {
            if (isOpen)
            {
                isOpen = false;
            }

            if (instance == this)
            {
                instance = null;
            }

            runtimeTitleFont = null;
            runtimeBodyFont = null;
            if (morseToneClip != null) Destroy(morseToneClip);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode loadMode)
        {
            if (isOpen)
            {
                ForceCloseImmediate(false);
            }
        }

        private void Update()
        {
            if (morseMode) { UpdateRescueMorse(); return; }
            if (cctvMode) { UpdateIsolationCctv(); return; }
            if (signalMode) { UpdateResearchSignal(); return; }
            if (keypadMode) { UpdateResearchKeypad(); return; }
            if (rootCanvasGroup == null) return;

            float dt = Time.unscaledDeltaTime;
            if (Mathf.Abs(rootCanvasGroup.alpha - targetAlpha) > 0.005f)
            {
                rootCanvasGroup.alpha = Mathf.MoveTowards(rootCanvasGroup.alpha, targetAlpha, dt * 10.0f);
            }
            else
            {
                rootCanvasGroup.alpha = targetAlpha;
                if (!isOpen && backdropRoot != null && backdropRoot.activeSelf && targetAlpha <= 0.001f)
                {
                    backdropRoot.SetActive(false);
                }
            }

            if (!isOpen) return;

            if (isOverloadTripping)
            {
                overloadTimer -= dt;
                float flash = Mathf.PingPong(Time.unscaledTime * 14.0f, 1.0f);
                if (panelBorderImage != null)
                {
                    panelBorderImage.color = Color.Lerp(ScotomaUiTheme.ArterialCrimson * 0.65f, ScotomaUiTheme.CrimsonText, flash);
                }
                if (statusLampImage != null)
                {
                    statusLampImage.color = flash > 0.5f ? ScotomaUiTheme.CrimsonText : ScotomaUiTheme.ArterialCrimson * 0.45f;
                }
                if (outerFrameRect != null && !ScotomaUserSettings.ReduceMotionSickness)
                {
                    float decay = Mathf.Clamp01(overloadTimer / OverloadTripDuration);
                    float shakeX = Mathf.Sin(Time.unscaledTime * 72.0f) * 4.5f * decay;
                    outerFrameRect.anchoredPosition = new Vector2(shakeX, 0.0f);
                }

                if (overloadTimer <= 0.0f)
                {
                    CompleteOverloadTripReset();
                }
            }

            if (isCompletingSolve)
            {
                solveConfirmTimer -= dt;
                if (solveConfirmTimer <= 0.0f)
                {
                    FinishSolvedSequence();
                }
                return;
            }

            if (Time.frameCount <= openedFrame) return;
            if (DocumentReaderUI.IsReading || PauseAndOptionsUI.IsOpen) return;

            if (ScotomaInput.SecondaryCancelPressedThisFrame())
            {
                ClosePuzzle();
                return;
            }

            if (isOverloadTripping) return;

            if (ScotomaInput.QuickResetPressedThisFrame())
            {
                ResetSwitches(true);
                return;
            }

            int slotPressed = ScotomaInput.ReadBreakerSlotPressedThisFrame(activeSwitchCount);
            if (slotPressed >= 0)
            {
                ToggleSwitch(slotPressed);
            }
        }

        public void ConfigurePreset(BreakerPuzzleConfig config)
        {
            activeConfig = config;
            hasConfiguredPreset = true;
            activeSwitchCount = config.Switches != null ? Mathf.Min(config.Switches.Length, MaxSwitchSlots) : 0;

            for (int i = 0; i < MaxSwitchSlots; i++)
            {
                switchStates[i] = false;
                bool active = i < activeSwitchCount;
                if (switchWidgets[i].Root != null)
                {
                    switchWidgets[i].Root.SetActive(active);
                }

                if (active)
                {
                    BreakerSwitchSpec spec = config.Switches[i];
                    if (switchWidgets[i].KeyHintText != null) switchWidgets[i].KeyHintText.text = "[" + (i + 1) + "]";
                    if (switchWidgets[i].CodeText != null) switchWidgets[i].CodeText.text = spec.Code ?? ("SW-0" + (i + 1));
                    if (switchWidgets[i].LabelText != null) switchWidgets[i].LabelText.text = spec.Label ?? string.Empty;
                    if (switchWidgets[i].RequiredBadge != null) switchWidgets[i].RequiredBadge.SetActive(spec.IsRequired);
                    if (switchWidgets[i].LoadText != null) switchWidgets[i].LoadText.text = "+" + spec.LoadKw + " kW";
                }
            }

            if (stampText != null) stampText.text = config.HeaderStamp ?? "MAIN DISTRIBUTION";
            if (titleText != null) titleText.text = config.PanelTitle ?? "비상 전력 배전 제어반";
            if (subtitleText != null) subtitleText.text = config.Subtitle ?? string.Empty;

            if (config.GaugeMaxKw > 0)
            {
                float ratio = Mathf.Clamp01(config.TargetLoadKw / (float)config.GaugeMaxKw);
                if (gaugeTargetMarkerRect != null)
                {
                    gaugeTargetMarkerRect.anchorMin = new Vector2(ratio, 0.0f);
                    gaugeTargetMarkerRect.anchorMax = new Vector2(ratio, 1.0f);
                    gaugeTargetMarkerRect.anchoredPosition = Vector2.zero;
                }
                if (overloadDangerZoneRect != null)
                {
                    overloadDangerZoneRect.anchorMin = new Vector2(ratio, 0.0f);
                    overloadDangerZoneRect.anchorMax = Vector2.one;
                    overloadDangerZoneRect.offsetMin = Vector2.zero;
                    overloadDangerZoneRect.offsetMax = Vector2.zero;
                }
                if (scaleTargetTickRect != null)
                {
                    scaleTargetTickRect.anchorMin = new Vector2(ratio, 0.0f);
                    scaleTargetTickRect.anchorMax = new Vector2(ratio, 1.0f);
                    scaleTargetTickRect.anchoredPosition = Vector2.zero;
                }
                if (scaleTargetLabel != null)
                {
                    scaleTargetLabel.text = "▲ 정격 " + config.TargetLoadKw + " kW";
                }
                if (scaleMaxLabel != null)
                {
                    scaleMaxLabel.text = config.GaugeMaxKw + " kW (과부하)";
                }
            }

            isSolved = false;
            isOverloadTripping = false;
            isCompletingSolve = false;
            currentLoadKw = 0;
            RefreshVisualState("목표 정격 60 kW에 맞춰 [필수] 회로를 모두 투입하십시오.", false, false);
        }

        public void OpenPuzzle(
            BreakerPuzzleConfig config,
            Vector3 panelWorldPosition,
            Action<int, bool> onStateChanged,
            Action<int> onOverloadTripped,
            Action onSolved)
        {
            if (isOpen) return;
            if (DocumentReaderUI.IsReading || PauseAndOptionsUI.IsOpen) return;

            if (backdropRoot == null)
            {
                BuildRuntimeCanvas();
            }

            EnsureEventSystemExists();

            if (!hasConfiguredPreset || activeConfig.PanelTitle != config.PanelTitle || activeSwitchCount != (config.Switches != null ? Mathf.Min(config.Switches.Length, MaxSwitchSlots) : 0))
            {
                ConfigurePreset(config);
            }

            worldPanelAnchor = panelWorldPosition;
            onStateChangedCallback = onStateChanged;
            onOverloadTrippedCallback = onOverloadTripped;
            onSolvedCallback = onSolved;

            cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer != null)
            {
                restorePlayerMoveOnClose = cachedPlayer.CanMove;
                cachedPlayer.CanMove = false;
            }
            else
            {
                restorePlayerMoveOnClose = true;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            isOpen = true;
            openedFrame = Time.frameCount;
            backdropRoot.SetActive(true);
            rootCanvasGroup.blocksRaycasts = true;
            rootCanvasGroup.interactable = true;
            targetAlpha = 1.0f;
            rootCanvasGroup.alpha = 0.08f;

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.BreakerToggle, worldPanelAnchor, 0.55f, 14.0f, 0.86f, 0.94f);
            EvaluateAndRefresh(false);
            ConfigureGamepadFocusAndNavigation();
        }

        /// <summary>
        /// 키보드/게임패드 전용 포커스 순회 및 초기 선택 보장 (G3-08).
        /// </summary>
        private void ConfigureGamepadFocusAndNavigation()
        {
            for (int i = 0; i < activeSwitchCount; i++)
            {
                Button btn = switchWidgets[i].Button;
                if (btn == null) continue;
                Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
                if (i > 0) nav.selectOnLeft = switchWidgets[i - 1].Button;
                if (i + 1 < activeSwitchCount) nav.selectOnRight = switchWidgets[i + 1].Button;
                nav.selectOnDown = (i < activeSwitchCount - 1) ? resetButton : closeButton;
                btn.navigation = nav;
            }

            if (resetButton != null)
            {
                Navigation rNav = new Navigation { mode = Navigation.Mode.Explicit };
                rNav.selectOnUp = activeSwitchCount > 0 ? switchWidgets[0].Button : null;
                rNav.selectOnRight = closeButton;
                resetButton.navigation = rNav;
            }

            if (closeButton != null)
            {
                Navigation cNav = new Navigation { mode = Navigation.Mode.Explicit };
                cNav.selectOnUp = activeSwitchCount > 0 ? switchWidgets[activeSwitchCount - 1].Button : null;
                cNav.selectOnLeft = resetButton;
                closeButton.navigation = cNav;
            }

            if (EventSystem.current != null && activeSwitchCount > 0 && switchWidgets[0].Button != null)
            {
                EventSystem.current.SetSelectedGameObject(switchWidgets[0].Button.gameObject);
            }
        }

        public void ClosePuzzle()
        {
            if (morseMode) { CloseRescueMorse(true); return; }
            if (cctvMode) { CloseIsolationCctv(true); return; }
            if (signalMode) { CloseResearchSignal(true); return; }
            if (keypadMode) { CloseResearchKeypad(true); return; }
            if (!isOpen) return;

            isOpen = false;
            lastClosedFrame = Time.frameCount;
            targetAlpha = 0.0f;

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
            }

            if (isOverloadTripping)
            {
                CompleteOverloadTripReset();
            }

            RestoreGameplayControl();
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.BreakerToggle, worldPanelAnchor, 0.45f, 14.0f, 0.78f, 0.86f);
        }

        public void ForceCloseImmediate(bool restoreGameplayCursor)
        {
            if (morseMode) { CloseRescueMorse(restoreGameplayCursor); return; }
            if (cctvMode) { CloseIsolationCctv(restoreGameplayCursor); return; }
            if (signalMode) { CloseResearchSignal(restoreGameplayCursor); return; }
            if (keypadMode) { CloseResearchKeypad(restoreGameplayCursor); return; }
            if (isOpen)
            {
                isOpen = false;
                lastClosedFrame = Time.frameCount;
            }

            isOverloadTripping = false;
            isCompletingSolve = false;
            overloadTimer = 0.0f;
            solveConfirmTimer = 0.0f;
            targetAlpha = 0.0f;
            if (outerFrameRect != null) outerFrameRect.anchoredPosition = Vector2.zero;

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.alpha = 0.0f;
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
            }

            if (backdropRoot != null)
            {
                backdropRoot.SetActive(false);
            }

            if (restoreGameplayCursor)
            {
                RestoreGameplayControl();
            }
        }

        public void ForceCloseAndReset()
        {
            ForceCloseImmediate(false);
            isSolved = false;
            ResetSwitches(false);
        }

        public bool GetSwitchState(int index)
        {
            if (index < 0 || index >= activeSwitchCount) return false;
            return switchStates[index];
        }

        public void ToggleSwitch(int index)
        {
            if (index < 0 || index >= activeSwitchCount) return;
            if (isSolved || isCompletingSolve || isOverloadTripping) return;

            switchStates[index] = !switchStates[index];
            bool turnedOn = switchStates[index];

            ScotomaAudioManager.Instance?.PlaySfx3D(
                ScotomaSfxId.BreakerToggle,
                worldPanelAnchor,
                0.88f,
                16.0f,
                turnedOn ? 1.02f : 0.86f,
                turnedOn ? 1.09f : 0.93f);

            EvaluateAndRefresh(true);
        }

        public void ResetSwitches(bool playSound)
        {
            if (isCompletingSolve) return;

            bool hadAnyOn = false;
            for (int i = 0; i < activeSwitchCount; i++)
            {
                if (switchStates[i])
                {
                    hadAnyOn = true;
                    switchStates[i] = false;
                }
            }

            isOverloadTripping = false;
            overloadTimer = 0.0f;
            currentLoadKw = 0;

            if (playSound && hadAnyOn)
            {
                ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.BreakerToggle, worldPanelAnchor, 0.72f, 16.0f, 0.78f, 0.84f);
            }

            EvaluateAndRefresh(false);
        }

        private void EvaluateAndRefresh(bool triggeredByUser)
        {
            int totalLoad = 0;
            bool allRequiredOn = true;
            string missingRequiredName = null;

            for (int i = 0; i < activeSwitchCount; i++)
            {
                BreakerSwitchSpec spec = activeConfig.Switches[i];
                if (switchStates[i])
                {
                    totalLoad += spec.LoadKw;
                }
                else if (spec.IsRequired)
                {
                    allRequiredOn = false;
                    if (missingRequiredName == null)
                    {
                        missingRequiredName = spec.Label;
                    }
                }
            }

            currentLoadKw = totalLoad;
            bool overloaded = totalLoad > activeConfig.MaxSafeLoadKw;
            onStateChangedCallback?.Invoke(currentLoadKw, overloaded);

            if (overloaded)
            {
                isOverloadTripping = true;
                overloadTimer = OverloadTripDuration;
                RefreshVisualState(
                    "과부하 감지 (" + currentLoadKw + " / " + activeConfig.MaxSafeLoadKw + " kW) — 주 차단기 자동 트립!",
                    true,
                    false);

                if (triggeredByUser)
                {
                    ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.BreakerTrip, worldPanelAnchor, 0.95f, 20.0f, 0.96f, 1.04f);
                    ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.ElectricSpark, worldPanelAnchor, 0.85f, 18.0f, 0.94f, 1.08f);
                    onOverloadTrippedCallback?.Invoke(currentLoadKw);
                }
                return;
            }

            if (currentLoadKw == activeConfig.TargetLoadKw && allRequiredOn)
            {
                isSolved = true;
                isCompletingSolve = true;
                solveConfirmTimer = SolvedConfirmHoldDuration;
                RefreshVisualState(
                    "정격 전력 동기화 완료 (" + currentLoadKw + " / " + activeConfig.TargetLoadKw + " kW) — 비상 발전기 기동 중...",
                    false,
                    true);

                if (triggeredByUser)
                {
                    ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, worldPanelAnchor, 0.92f, 20.0f, 0.98f, 1.03f);
                }
                return;
            }

            if (currentLoadKw == activeConfig.TargetLoadKw && !allRequiredOn)
            {
                string warn = string.IsNullOrEmpty(missingRequiredName)
                    ? "정격 출력 도달 — [필수] 회로를 모두 투입해야 기동됩니다."
                    : "정격 출력 도달 — 필수 회로 [" + missingRequiredName + "]가 꺼져 있습니다.";
                RefreshVisualState(warn, false, false);
                if (triggeredByUser)
                {
                    ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, worldPanelAnchor, 0.70f, 16.0f, 0.96f, 1.02f);
                }
                return;
            }

            int remaining = activeConfig.TargetLoadKw - currentLoadKw;
            string guide = currentLoadKw == 0
                ? "목표 정격 " + activeConfig.TargetLoadKw + " kW에 맞춰 [필수] 회로를 투입하십시오."
                : "현재 부하 " + currentLoadKw + " kW — 정격까지 +" + remaining + " kW 필요";
            RefreshVisualState(guide, false, false);
        }

        private void CompleteOverloadTripReset()
        {
            isOverloadTripping = false;
            overloadTimer = 0.0f;
            if (outerFrameRect != null) outerFrameRect.anchoredPosition = Vector2.zero;

            for (int i = 0; i < activeSwitchCount; i++)
            {
                switchStates[i] = false;
            }

            currentLoadKw = 0;
            onStateChangedCallback?.Invoke(0, false);
            RefreshVisualState("과부하 보호로 모든 차단기가 내려갔습니다. 60 kW 이하로 다시 조합하십시오.", false, false);
        }

        private void FinishSolvedSequence()
        {
            isCompletingSolve = false;
            solveConfirmTimer = 0.0f;

            Action callback = onSolvedCallback;
            ForceCloseImmediate(true);
            callback?.Invoke();
        }

        private void RestoreGameplayControl()
        {
            if (PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading) return;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (cachedPlayer != null && restorePlayerMoveOnClose)
            {
                cachedPlayer.CanMove = true;
            }
        }

        private void RefreshVisualState(string statusMessage, bool overloaded, bool solvedNow)
        {
            bool useSymbols = ScotomaUserSettings.ColorblindMode != ScotomaColorblindMode.Off;
            ScotomaUserSettings.GetAccessibleSemanticColors(out Color accOk, out Color accWarn, out Color accDanger);
            Color okColor = useSymbols ? accOk : new Color(0.68f, 0.78f, 0.56f, 1.0f);       // 절제된 임상 황동-세이지
            Color warnColor = useSymbols ? accWarn : ScotomaUiTheme.ClinicalOchre;           // 호박색 텅스텐
            Color dangerColor = useSymbols ? accDanger : ScotomaUiTheme.CrimsonText;         // 마른 혈흔 적색

            if (panelBorderImage != null)
            {
                panelBorderImage.color = solvedNow
                    ? okColor * 0.78f
                    : overloaded
                        ? ScotomaUiTheme.ArterialCrimson
                        : new Color(0.16f, 0.16f, 0.14f, 1.0f);
            }

            if (statusLampImage != null)
            {
                statusLampImage.color = solvedNow
                    ? okColor
                    : overloaded
                        ? dangerColor
                        : currentLoadKw > 0
                            ? warnColor
                            : ScotomaUiTheme.ArterialCrimson * 0.65f;
            }

            if (statusLampText != null)
            {
                statusLampText.text = solvedNow
                    ? (useSymbols ? "✓ ONLINE" : "ONLINE")
                    : overloaded
                        ? (useSymbols ? "▲ OVERLOAD" : "OVERLOAD")
                        : currentLoadKw > 0
                            ? (useSymbols ? "◆ STANDBY" : "STANDBY")
                            : (useSymbols ? "✕ OFFLINE" : "OFFLINE");
                statusLampText.color = solvedNow
                    ? okColor
                    : overloaded
                        ? dangerColor
                        : currentLoadKw > 0
                            ? warnColor
                            : ScotomaUiTheme.AshInk;
            }

            if (loadReadoutText != null)
            {
                loadReadoutText.text = "현재 부하   " + currentLoadKw + " / " + activeConfig.TargetLoadKw + " kW";
                loadReadoutText.color = solvedNow
                    ? okColor
                    : overloaded
                        ? dangerColor
                        : currentLoadKw == activeConfig.TargetLoadKw
                            ? warnColor
                            : ScotomaUiTheme.BoneIvory;
            }

            if (gaugeFillRect != null && gaugeFillImage != null && activeConfig.GaugeMaxKw > 0)
            {
                float fillRatio = Mathf.Clamp01(currentLoadKw / (float)activeConfig.GaugeMaxKw);
                gaugeFillRect.anchorMin = Vector2.zero;
                gaugeFillRect.anchorMax = new Vector2(fillRatio, 1.0f);
                gaugeFillRect.offsetMin = Vector2.zero;
                gaugeFillRect.offsetMax = Vector2.zero;

                gaugeFillImage.color = solvedNow
                    ? okColor
                    : overloaded
                        ? ScotomaUiTheme.ArterialCrimson
                        : currentLoadKw == activeConfig.TargetLoadKw
                            ? ScotomaUiTheme.PaleTungsten
                            : warnColor;
            }

            if (requiredChecklistText != null && activeConfig.Switches != null)
            {
                string reqSummary = "필수 회로:  ";
                bool first = true;
                for (int i = 0; i < activeSwitchCount; i++)
                {
                    if (!activeConfig.Switches[i].IsRequired) continue;
                    if (!first) reqSummary += "   ·   ";
                    first = false;
                    reqSummary += activeConfig.Switches[i].Label + " [" + (switchStates[i] ? "ON" : "OFF") + "]";
                }
                requiredChecklistText.text = reqSummary;
                requiredChecklistText.color = solvedNow ? okColor : ScotomaUiTheme.AshInk;
            }

            if (statusBannerText != null)
            {
                statusBannerText.text = statusMessage;
                statusBannerText.color = solvedNow
                    ? okColor
                    : overloaded
                        ? dangerColor
                        : ScotomaUiTheme.BoneIvory;
            }

            if (statusBannerBg != null)
            {
                statusBannerBg.color = solvedNow
                    ? new Color(0.11f, 0.14f, 0.10f, 0.94f)
                    : overloaded
                        ? new Color(0.20f, 0.06f, 0.06f, 0.95f)
                        : new Color(0.055f, 0.058f, 0.052f, 0.95f);
            }

            for (int i = 0; i < activeSwitchCount; i++)
            {
                UpdateSwitchWidgetVisual(i, switchStates[i], overloaded, solvedNow);
            }

            if (resetButton != null)
            {
                resetButton.interactable = !isOverloadTripping && !isCompletingSolve;
            }
            if (closeButton != null)
            {
                closeButton.interactable = !isCompletingSolve;
            }
        }

        private void UpdateSwitchWidgetVisual(int index, bool isOn, bool overloaded, bool solvedNow)
        {
            SwitchWidget w = switchWidgets[index];
            if (w.Root == null) return;

            if (w.Button != null)
            {
                w.Button.interactable = !isOverloadTripping && !isCompletingSolve;
            }

            if (w.CardBackground != null)
            {
                w.CardBackground.color = isOn
                    ? (overloaded
                        ? new Color(0.20f, 0.08f, 0.07f, 0.98f)
                        : solvedNow
                            ? new Color(0.12f, 0.14f, 0.10f, 0.98f)
                            : new Color(0.13f, 0.12f, 0.095f, 0.98f))
                    : new Color(0.075f, 0.078f, 0.070f, 0.96f);
            }

            bool useSymbols = ScotomaUserSettings.ColorblindMode != ScotomaColorblindMode.Off;
            ScotomaUserSettings.GetAccessibleSemanticColors(out Color accOk, out Color accWarn, out Color accDanger);
            Color onLedColor = useSymbols ? accOk : (solvedNow ? new Color(0.68f, 0.78f, 0.56f, 1.0f) : ScotomaUiTheme.ClinicalOchre);
            Color dangerLedColor = useSymbols ? accDanger : ScotomaUiTheme.CrimsonText;
            Color leverOnColor = useSymbols ? accWarn : (solvedNow ? new Color(0.68f, 0.78f, 0.56f, 1.0f) : ScotomaUiTheme.PaleTungsten);

            if (w.TopLed != null)
            {
                w.TopLed.color = isOn
                    ? (overloaded ? dangerLedColor : onLedColor)
                    : new Color(0.22f, 0.11f, 0.10f, 1.0f);
            }

            if (w.StateBadgeText != null)
            {
                w.StateBadgeText.text = isOn ? (useSymbols ? "● ON" : "ON") : (useSymbols ? "○ OFF" : "OFF");
                w.StateBadgeText.color = isOn
                    ? (overloaded ? dangerLedColor : onLedColor)
                    : ScotomaUiTheme.FadedInk;
            }

            if (w.LeverTrack != null)
            {
                w.LeverTrack.color = isOn
                    ? (overloaded ? new Color(0.28f, 0.08f, 0.07f, 1.0f) : new Color(0.14f, 0.12f, 0.08f, 1.0f))
                    : new Color(0.04f, 0.045f, 0.04f, 1.0f);
            }

            if (w.LeverHandle != null)
            {
                w.LeverHandle.anchoredPosition = isOn ? new Vector2(0.0f, 24.0f) : new Vector2(0.0f, -24.0f);
            }

            if (w.LeverHandleImage != null)
            {
                w.LeverHandleImage.color = isOn
                    ? (overloaded ? ScotomaUiTheme.CrimsonText : leverOnColor)
                    : new Color(0.34f, 0.33f, 0.30f, 1.0f);
            }
        }

        private static void EnsureEventSystemExists()
        {
            ScotomaInput.EnsureEventSystemInputModule();
        }

        private void BuildRuntimeCanvas()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            gameObject.AddComponent<GraphicRaycaster>();

            runtimeTitleFont = ScotomaUiTheme.GetTerminalFont(true);
            runtimeBodyFont = ScotomaUiTheme.GetTerminalFont(false);
            Font titleFont = runtimeTitleFont;
            Font bodyFont = runtimeBodyFont;

            backdropRoot = new GameObject("BreakerPuzzle_Backdrop");
            backdropRoot.transform.SetParent(transform, false);
            RectTransform bgRt = backdropRoot.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            rootCanvasGroup = backdropRoot.AddComponent<CanvasGroup>();
            rootCanvasGroup.alpha = 0.0f;
            rootCanvasGroup.blocksRaycasts = false;
            rootCanvasGroup.interactable = false;

            Image dimImg = backdropRoot.AddComponent<Image>();
            dimImg.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
            dimImg.color = Color.white;

            // 산업용 부식 철판 외함 프레임
            GameObject outerFrame = new GameObject("BreakerEnclosure_Outer");
            outerFrame.transform.SetParent(backdropRoot.transform, false);
            outerFrameRect = outerFrame.AddComponent<RectTransform>();
            outerFrameRect.anchorMin = new Vector2(0.5f, 0.5f);
            outerFrameRect.anchorMax = new Vector2(0.5f, 0.5f);
            outerFrameRect.pivot = new Vector2(0.5f, 0.5f);
            outerFrameRect.sizeDelta = new Vector2(980.0f, 700.0f);
            panelBorderImage = outerFrame.AddComponent<UnityEngine.UI.Image>();
            panelBorderImage.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            panelBorderImage.color = new Color(0.16f, 0.16f, 0.14f, 1.0f);

            GameObject innerPanel = new GameObject("BreakerEnclosure_Inner");
            innerPanel.transform.SetParent(outerFrame.transform, false);
            RectTransform innerRt = innerPanel.AddComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(3.0f, 3.0f);
            innerRt.offsetMax = new Vector2(-3.0f, -3.0f);
            UnityEngine.UI.Image innerBg = innerPanel.AddComponent<UnityEngine.UI.Image>();
            innerBg.sprite = ScotomaUiTheme.GetIndustrialPanelSprite();
            innerBg.type = UnityEngine.UI.Image.Type.Sliced;
            innerBg.color = Color.white;

            VerticalLayoutGroup mainLayout = innerPanel.AddComponent<VerticalLayoutGroup>();
            mainLayout.padding = new RectOffset(38, 38, 28, 24);
            mainLayout.spacing = 14.0f;
            mainLayout.childControlWidth = true;
            mainLayout.childControlHeight = true;
            mainLayout.childForceExpandWidth = true;
            mainLayout.childForceExpandHeight = false;

            // 1. 상단 음각 명판 헤더 (설비 코드 + 제어반 제목 + 우측 파일럿 램프)
            GameObject headerRow = new GameObject("HeaderRow");
            headerRow.transform.SetParent(innerPanel.transform, false);
            HorizontalLayoutGroup headerLayout = headerRow.AddComponent<HorizontalLayoutGroup>();
            headerLayout.spacing = 16.0f;
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            headerLayout.childControlWidth = true;
            headerLayout.childControlHeight = true;
            headerLayout.childForceExpandWidth = false;
            headerLayout.childForceExpandHeight = false;
            LayoutElement headerLe = headerRow.AddComponent<LayoutElement>();
            headerLe.preferredHeight = 72.0f;

            GameObject titleCol = new GameObject("TitleCol");
            titleCol.transform.SetParent(headerRow.transform, false);
            VerticalLayoutGroup titleColLayout = titleCol.AddComponent<VerticalLayoutGroup>();
            titleColLayout.spacing = 3.0f;
            titleColLayout.childControlWidth = true;
            titleColLayout.childControlHeight = true;
            titleColLayout.childForceExpandWidth = true;
            titleColLayout.childForceExpandHeight = false;
            LayoutElement titleColLe = titleCol.AddComponent<LayoutElement>();
            titleColLe.flexibleWidth = 1.0f;

            Font displayFont = ScotomaUiTheme.GetDocumentFont(true);
            stampText = CreateText(titleCol.transform, "StampText", bodyFont, 13, FontStyle.Bold, ScotomaUiTheme.ClinicalOchre, TextAnchor.MiddleLeft, 20.0f);
            titleText = CreateText(titleCol.transform, "TitleText", displayFont != null ? displayFont : titleFont, 29, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, 38.0f);

            // 우측 음각 파일럿 램프 계기 박스
            GameObject lampBox = new GameObject("StatusLampBox");
            lampBox.transform.SetParent(headerRow.transform, false);
            UnityEngine.UI.Image lampBoxBg = lampBox.AddComponent<UnityEngine.UI.Image>();
            lampBoxBg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            lampBoxBg.color = new Color(0.045f, 0.048f, 0.042f, 0.96f);
            Outline lampBoxLine = lampBox.AddComponent<Outline>();
            lampBoxLine.effectColor = ScotomaUiTheme.HairlineRuleStrong;
            lampBoxLine.effectDistance = new Vector2(1.0f, -1.0f);
            HorizontalLayoutGroup lampLayout = lampBox.AddComponent<HorizontalLayoutGroup>();
            lampLayout.padding = new RectOffset(14, 14, 10, 10);
            lampLayout.spacing = 10.0f;
            lampLayout.childAlignment = TextAnchor.MiddleCenter;
            lampLayout.childControlWidth = false;
            lampLayout.childControlHeight = false;
            LayoutElement lampBoxLe = lampBox.AddComponent<LayoutElement>();
            lampBoxLe.preferredWidth = 176.0f;
            lampBoxLe.preferredHeight = 46.0f;

            GameObject lampBezel = new GameObject("LampBezel");
            lampBezel.transform.SetParent(lampBox.transform, false);
            RectTransform bezelRt = lampBezel.AddComponent<RectTransform>();
            bezelRt.sizeDelta = new Vector2(18.0f, 18.0f);
            UnityEngine.UI.Image bezelImg = lampBezel.AddComponent<UnityEngine.UI.Image>();
            bezelImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            bezelImg.color = new Color(0.18f, 0.17f, 0.15f, 1.0f);
            bezelImg.raycastTarget = false;

            GameObject lampDot = new GameObject("LampDot");
            lampDot.transform.SetParent(lampBezel.transform, false);
            RectTransform lampDotRt = lampDot.AddComponent<RectTransform>();
            lampDotRt.anchorMin = Vector2.zero;
            lampDotRt.anchorMax = Vector2.one;
            lampDotRt.offsetMin = new Vector2(3.0f, 3.0f);
            lampDotRt.offsetMax = new Vector2(-3.0f, -3.0f);
            statusLampImage = lampDot.AddComponent<UnityEngine.UI.Image>();
            statusLampImage.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            statusLampImage.color = ScotomaUiTheme.ArterialCrimson;
            statusLampImage.raycastTarget = false;

            GameObject lampTextObj = new GameObject("LampLabel");
            lampTextObj.transform.SetParent(lampBox.transform, false);
            RectTransform lampTextRt = lampTextObj.AddComponent<RectTransform>();
            lampTextRt.sizeDelta = new Vector2(114.0f, 28.0f);
            statusLampText = lampTextObj.AddComponent<Text>();
            statusLampText.font = titleFont;
            statusLampText.fontSize = 16;
            statusLampText.fontStyle = FontStyle.Bold;
            statusLampText.alignment = TextAnchor.MiddleCenter;
            statusLampText.color = ScotomaUiTheme.AshInk;
            statusLampText.text = "OFFLINE";

            subtitleText = CreateText(innerPanel.transform, "SubtitleText", bodyFont, 15, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.MiddleLeft, 22.0f);

            // 2. 아날로그 눈금식 전력 부하 계기판 섹션
            GameObject meterBox = new GameObject("LoadMeterSection");
            meterBox.transform.SetParent(innerPanel.transform, false);
            UnityEngine.UI.Image meterBg = meterBox.AddComponent<UnityEngine.UI.Image>();
            meterBg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            meterBg.color = new Color(0.045f, 0.048f, 0.042f, 0.96f);
            Outline meterLine = meterBox.AddComponent<Outline>();
            meterLine.effectColor = ScotomaUiTheme.HairlineRule;
            meterLine.effectDistance = new Vector2(1.0f, -1.0f);
            VerticalLayoutGroup meterLayout = meterBox.AddComponent<VerticalLayoutGroup>();
            meterLayout.padding = new RectOffset(20, 20, 14, 12);
            meterLayout.spacing = 10.0f;
            meterLayout.childControlWidth = true;
            meterLayout.childControlHeight = true;
            meterLayout.childForceExpandWidth = true;
            meterLayout.childForceExpandHeight = false;
            LayoutElement meterLe = meterBox.AddComponent<LayoutElement>();
            meterLe.preferredHeight = 120.0f;

            GameObject meterTopRow = new GameObject("MeterTopRow");
            meterTopRow.transform.SetParent(meterBox.transform, false);
            HorizontalLayoutGroup meterTopLayout = meterTopRow.AddComponent<HorizontalLayoutGroup>();
            meterTopLayout.childControlWidth = true;
            meterTopLayout.childControlHeight = true;
            meterTopLayout.childForceExpandWidth = true;
            meterTopLayout.childForceExpandHeight = false;
            LayoutElement meterTopLe = meterTopRow.AddComponent<LayoutElement>();
            meterTopLe.preferredHeight = 30.0f;

            loadReadoutText = CreateText(meterTopRow.transform, "LoadReadout", titleFont, 21, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleLeft, 30.0f);
            requiredChecklistText = CreateText(meterTopRow.transform, "RequiredChecklist", bodyFont, 15, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.MiddleRight, 30.0f);

            // 계기판 게이지 트랙 + 과부하 레드존 + 호박색 부하 바 + 정격 핀 마커
            GameObject gaugeTrack = new GameObject("GaugeTrack");
            gaugeTrack.transform.SetParent(meterBox.transform, false);
            UnityEngine.UI.Image gaugeTrackImg = gaugeTrack.AddComponent<UnityEngine.UI.Image>();
            gaugeTrackImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            gaugeTrackImg.color = new Color(0.095f, 0.10f, 0.090f, 1.0f);
            LayoutElement gaugeLe = gaugeTrack.AddComponent<LayoutElement>();
            gaugeLe.preferredHeight = 26.0f;

            GameObject dangerZone = new GameObject("OverloadDangerZone");
            dangerZone.transform.SetParent(gaugeTrack.transform, false);
            overloadDangerZoneRect = dangerZone.AddComponent<RectTransform>();
            overloadDangerZoneRect.anchorMin = new Vector2(0.6667f, 0.0f);
            overloadDangerZoneRect.anchorMax = Vector2.one;
            overloadDangerZoneRect.offsetMin = Vector2.zero;
            overloadDangerZoneRect.offsetMax = Vector2.zero;
            UnityEngine.UI.Image dangerImg = dangerZone.AddComponent<UnityEngine.UI.Image>();
            dangerImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            dangerImg.color = new Color(0.42f, 0.10f, 0.09f, 0.48f);

            GameObject fillObj = new GameObject("GaugeFill");
            fillObj.transform.SetParent(gaugeTrack.transform, false);
            gaugeFillRect = fillObj.AddComponent<RectTransform>();
            gaugeFillRect.anchorMin = Vector2.zero;
            gaugeFillRect.anchorMax = new Vector2(0.0f, 1.0f);
            gaugeFillRect.offsetMin = Vector2.zero;
            gaugeFillRect.offsetMax = Vector2.zero;
            gaugeFillImage = fillObj.AddComponent<UnityEngine.UI.Image>();
            gaugeFillImage.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            gaugeFillImage.color = ScotomaUiTheme.ClinicalOchre;

            GameObject targetMarker = new GameObject("TargetLoadMarker");
            targetMarker.transform.SetParent(gaugeTrack.transform, false);
            gaugeTargetMarkerRect = targetMarker.AddComponent<RectTransform>();
            gaugeTargetMarkerRect.anchorMin = new Vector2(0.6667f, 0.0f);
            gaugeTargetMarkerRect.anchorMax = new Vector2(0.6667f, 1.0f);
            gaugeTargetMarkerRect.sizeDelta = new Vector2(3.0f, 8.0f);
            UnityEngine.UI.Image markerImg = targetMarker.AddComponent<UnityEngine.UI.Image>();
            markerImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            markerImg.color = ScotomaUiTheme.BoneIvory;

            // 좌표 고정 눈금 축 (공백 문자열 제거 — 모든 해상도/프리셋에서 정밀 정렬)
            GameObject scaleAxis = new GameObject("GaugeScaleAxis");
            scaleAxis.transform.SetParent(meterBox.transform, false);
            LayoutElement scaleLe = scaleAxis.AddComponent<LayoutElement>();
            scaleLe.preferredHeight = 22.0f;

            CreateAnchoredScaleLabel(scaleAxis.transform, "Tick_Zero", "0 kW", bodyFont, 0.0f, TextAnchor.MiddleLeft, ScotomaUiTheme.AshInk, 90.0f);
            CreateAnchoredScaleLabel(scaleAxis.transform, "Tick_Mid", "30 kW", bodyFont, 0.3333f, TextAnchor.MiddleCenter, ScotomaUiTheme.FadedInk, 90.0f);
            scaleTargetLabel = CreateAnchoredScaleLabel(scaleAxis.transform, "Tick_Target", "▲ 정격 60 kW", bodyFont, 0.6667f, TextAnchor.MiddleCenter, ScotomaUiTheme.PaleTungsten, 140.0f);
            scaleTargetTickRect = scaleTargetLabel.rectTransform;
            scaleMaxLabel = CreateAnchoredScaleLabel(scaleAxis.transform, "Tick_Max", "90 kW (과부하)", bodyFont, 1.0f, TextAnchor.MiddleRight, ScotomaUiTheme.CrimsonText, 140.0f);

            // 3. 5개 차단기 스위치 베이 행
            GameObject switchRow = new GameObject("BreakerSwitchRow");
            switchRow.transform.SetParent(innerPanel.transform, false);
            HorizontalLayoutGroup switchLayout = switchRow.AddComponent<HorizontalLayoutGroup>();
            switchLayout.spacing = 12.0f;
            switchLayout.childControlWidth = true;
            switchLayout.childControlHeight = true;
            switchLayout.childForceExpandWidth = true;
            switchLayout.childForceExpandHeight = true;
            LayoutElement switchRowLe = switchRow.AddComponent<LayoutElement>();
            switchRowLe.preferredHeight = 282.0f;

            for (int i = 0; i < MaxSwitchSlots; i++)
            {
                switchWidgets[i] = BuildSwitchWidget(switchRow.transform, i, titleFont, bodyFont);
            }

            // 4. 상태 안내 표시줄
            GameObject bannerObj = new GameObject("StatusBanner");
            bannerObj.transform.SetParent(innerPanel.transform, false);
            statusBannerBg = bannerObj.AddComponent<UnityEngine.UI.Image>();
            statusBannerBg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            statusBannerBg.color = new Color(0.055f, 0.058f, 0.052f, 0.95f);
            Outline bannerLine = bannerObj.AddComponent<Outline>();
            bannerLine.effectColor = ScotomaUiTheme.HairlineRule;
            bannerLine.effectDistance = new Vector2(1.0f, -1.0f);
            LayoutElement bannerLe = bannerObj.AddComponent<LayoutElement>();
            bannerLe.preferredHeight = 42.0f;

            statusBannerText = CreateText(bannerObj.transform, "StatusBannerText", bodyFont, 16, FontStyle.Normal, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, 42.0f);
            RectTransform btRt = statusBannerText.rectTransform;
            btRt.anchorMin = Vector2.zero;
            btRt.anchorMax = Vector2.one;
            btRt.offsetMin = new Vector2(14.0f, 0.0f);
            btRt.offsetMax = new Vector2(-14.0f, 0.0f);

            // 5. 하단 조작 행 (초기화 / 닫기)
            GameObject footerRow = new GameObject("FooterRow");
            footerRow.transform.SetParent(innerPanel.transform, false);
            HorizontalLayoutGroup footerLayout = footerRow.AddComponent<HorizontalLayoutGroup>();
            footerLayout.spacing = 16.0f;
            footerLayout.childAlignment = TextAnchor.MiddleRight;
            footerLayout.childControlWidth = true;
            footerLayout.childControlHeight = true;
            footerLayout.childForceExpandWidth = false;
            footerLayout.childForceExpandHeight = false;
            LayoutElement footerLe = footerRow.AddComponent<LayoutElement>();
            footerLe.preferredHeight = 42.0f;

            Text hintFooter = CreateText(footerRow.transform, "ControlsHint", bodyFont, 14, FontStyle.Normal, ScotomaUiTheme.AshInk, TextAnchor.MiddleLeft, 40.0f);
            hintFooter.text = "조작: 클릭 또는 숫자키 [1~5] 차단기 레버 전환";
            LayoutElement hintLe = hintFooter.GetComponent<LayoutElement>();
            hintLe.flexibleWidth = 1.0f;

            resetButton = CreateActionButton(footerRow.transform, "ResetBreakersButton", "[R] 차단기 초기화", bodyFont, true, 180.0f, () => ResetSwitches(true));
            closeButton = CreateActionButton(footerRow.transform, "ClosePanelButton", "[ESC] 패널 닫기", bodyFont, false, 168.0f, ClosePuzzle);

            backdropRoot.SetActive(false);
        }

        private static Text CreateAnchoredScaleLabel(Transform parent, string name, string text, Font font, float anchorX, TextAnchor alignment, Color color, float width)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(anchorX, 0.0f);
            rt.anchorMax = new Vector2(anchorX, 1.0f);
            float pivotX = alignment == TextAnchor.MiddleLeft ? 0.0f : (alignment == TextAnchor.MiddleRight ? 1.0f : 0.5f);
            rt.pivot = new Vector2(pivotX, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, 0.0f);

            Text t = obj.AddComponent<Text>();
            t.font = font;
            t.fontSize = 13;
            t.fontStyle = FontStyle.Normal;
            t.color = color;
            t.alignment = alignment;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        private SwitchWidget BuildSwitchWidget(Transform parent, int index, Font titleFont, Font bodyFont)
        {
            SwitchWidget widget = new SwitchWidget();

            GameObject cardObj = new GameObject("BreakerModule_" + (index + 1));
            cardObj.transform.SetParent(parent, false);
            widget.Root = cardObj;
            widget.CardBackground = cardObj.AddComponent<UnityEngine.UI.Image>();
            widget.CardBackground.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            widget.CardBackground.color = new Color(0.075f, 0.078f, 0.070f, 0.96f);

            Outline hairline = cardObj.AddComponent<Outline>();
            hairline.effectColor = ScotomaUiTheme.HairlineRuleStrong;
            hairline.effectDistance = new Vector2(1.0f, -1.0f);

            widget.Button = cardObj.AddComponent<Button>();
            ColorBlock cb = widget.Button.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.16f, 1.13f, 1.06f, 1.0f);
            cb.selectedColor = new Color(1.22f, 1.18f, 1.08f, 1.0f);
            cb.pressedColor = new Color(0.86f, 0.85f, 0.82f, 1.0f);
            cb.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.85f);
            widget.Button.colors = cb;
            int capturedIndex = index;
            widget.Button.onClick.AddListener(() => ToggleSwitch(capturedIndex));

            VerticalLayoutGroup col = cardObj.AddComponent<VerticalLayoutGroup>();
            col.padding = new RectOffset(10, 10, 12, 12);
            col.spacing = 6.0f;
            col.childAlignment = TextAnchor.UpperCenter;
            col.childControlWidth = true;
            col.childControlHeight = true;
            col.childForceExpandWidth = true;
            col.childForceExpandHeight = false;

            // 상단 베젤 파일럿 LED + ON/OFF + 숫자키
            GameObject topBar = new GameObject("TopBar");
            topBar.transform.SetParent(cardObj.transform, false);
            HorizontalLayoutGroup topLayout = topBar.AddComponent<HorizontalLayoutGroup>();
            topLayout.spacing = 6.0f;
            topLayout.childAlignment = TextAnchor.MiddleCenter;
            topLayout.childControlWidth = false;
            topLayout.childControlHeight = false;
            LayoutElement topLe = topBar.AddComponent<LayoutElement>();
            topLe.preferredHeight = 24.0f;

            GameObject ledBezel = new GameObject("LedBezel");
            ledBezel.transform.SetParent(topBar.transform, false);
            RectTransform ledBezelRt = ledBezel.AddComponent<RectTransform>();
            ledBezelRt.sizeDelta = new Vector2(14.0f, 14.0f);
            UnityEngine.UI.Image ledBezelImg = ledBezel.AddComponent<UnityEngine.UI.Image>();
            ledBezelImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            ledBezelImg.color = new Color(0.18f, 0.17f, 0.15f, 1.0f);
            ledBezelImg.raycastTarget = false;

            GameObject ledObj = new GameObject("LED");
            ledObj.transform.SetParent(ledBezel.transform, false);
            RectTransform ledRt = ledObj.AddComponent<RectTransform>();
            ledRt.anchorMin = Vector2.zero;
            ledRt.anchorMax = Vector2.one;
            ledRt.offsetMin = new Vector2(2.0f, 2.0f);
            ledRt.offsetMax = new Vector2(-2.0f, -2.0f);
            widget.TopLed = ledObj.AddComponent<UnityEngine.UI.Image>();
            widget.TopLed.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            widget.TopLed.color = new Color(0.22f, 0.11f, 0.10f, 1.0f);
            widget.TopLed.raycastTarget = false;

            GameObject stateObj = new GameObject("StateText");
            stateObj.transform.SetParent(topBar.transform, false);
            RectTransform stateRt = stateObj.AddComponent<RectTransform>();
            stateRt.sizeDelta = new Vector2(52.0f, 22.0f);
            widget.StateBadgeText = stateObj.AddComponent<Text>();
            widget.StateBadgeText.font = titleFont;
            widget.StateBadgeText.fontSize = 14;
            widget.StateBadgeText.fontStyle = FontStyle.Bold;
            widget.StateBadgeText.alignment = TextAnchor.MiddleLeft;
            widget.StateBadgeText.text = "OFF";
            widget.StateBadgeText.raycastTarget = false;

            GameObject keyObj = new GameObject("KeyHint");
            keyObj.transform.SetParent(topBar.transform, false);
            RectTransform keyRt = keyObj.AddComponent<RectTransform>();
            keyRt.sizeDelta = new Vector2(34.0f, 22.0f);
            widget.KeyHintText = keyObj.AddComponent<Text>();
            widget.KeyHintText.font = bodyFont;
            widget.KeyHintText.fontSize = 13;
            widget.KeyHintText.alignment = TextAnchor.MiddleRight;
            widget.KeyHintText.color = ScotomaUiTheme.FadedInk;
            widget.KeyHintText.text = "[" + (index + 1) + "]";
            widget.KeyHintText.raycastTarget = false;

            // 음각 금속 명판 (회로 코드 및 명칭)
            widget.CodeText = CreateText(cardObj.transform, "CodeText", bodyFont, 13, FontStyle.Bold, ScotomaUiTheme.AshInk, TextAnchor.MiddleCenter, 18.0f);
            widget.LabelText = CreateText(cardObj.transform, "LabelText", titleFont, 18, FontStyle.Bold, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, 26.0f);

            // 필수 회로 음각 표식 (슬림 1px 황동 헤어라인 스탬프)
            GameObject reqSlot = new GameObject("RequiredSlot");
            reqSlot.transform.SetParent(cardObj.transform, false);
            LayoutElement reqSlotLe = reqSlot.AddComponent<LayoutElement>();
            reqSlotLe.preferredHeight = 22.0f;

            GameObject reqBadge = new GameObject("RequiredBadge");
            reqBadge.transform.SetParent(reqSlot.transform, false);
            RectTransform reqRt = reqBadge.AddComponent<RectTransform>();
            reqRt.anchorMin = new Vector2(0.5f, 0.5f);
            reqRt.anchorMax = new Vector2(0.5f, 0.5f);
            reqRt.sizeDelta = new Vector2(76.0f, 20.0f);
            UnityEngine.UI.Image reqBg = reqBadge.AddComponent<UnityEngine.UI.Image>();
            reqBg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            reqBg.color = new Color(0.769f, 0.545f, 0.247f, 0.14f);
            reqBg.raycastTarget = false;
            Outline reqOutline = reqBadge.AddComponent<Outline>();
            reqOutline.effectColor = ScotomaUiTheme.ClinicalOchre;
            reqOutline.effectDistance = new Vector2(1.0f, -1.0f);

            Text reqText = CreateText(reqBadge.transform, "ReqLabel", bodyFont, 12, FontStyle.Bold, ScotomaUiTheme.ClinicalOchre, TextAnchor.MiddleCenter, 20.0f);
            reqText.text = "필수 회로";
            RectTransform reqTextRt = reqText.rectTransform;
            reqTextRt.anchorMin = Vector2.zero;
            reqTextRt.anchorMax = Vector2.one;
            reqTextRt.offsetMin = Vector2.zero;
            reqTextRt.offsetMax = Vector2.zero;
            widget.RequiredBadge = reqBadge;

            // 음각 기계식 차단기 레버 채널 + 중앙 슬롯 + 입체 금속 핸들
            GameObject leverArea = new GameObject("LeverArea");
            leverArea.transform.SetParent(cardObj.transform, false);
            LayoutElement leverAreaLe = leverArea.AddComponent<LayoutElement>();
            leverAreaLe.preferredHeight = 96.0f;

            GameObject trackObj = new GameObject("LeverTrack");
            trackObj.transform.SetParent(leverArea.transform, false);
            RectTransform trackRt = trackObj.AddComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0.5f, 0.5f);
            trackRt.anchorMax = new Vector2(0.5f, 0.5f);
            trackRt.sizeDelta = new Vector2(54.0f, 84.0f);
            widget.LeverTrack = trackObj.AddComponent<UnityEngine.UI.Image>();
            widget.LeverTrack.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            widget.LeverTrack.color = new Color(0.04f, 0.045f, 0.04f, 1.0f);
            widget.LeverTrack.raycastTarget = false;
            Outline trackLine = trackObj.AddComponent<Outline>();
            trackLine.effectColor = ScotomaUiTheme.HairlineRule;
            trackLine.effectDistance = new Vector2(1.0f, -1.0f);

            // 중앙 기계식 슬롯 홈
            GameObject slotGroove = new GameObject("LeverSlotGroove");
            slotGroove.transform.SetParent(trackObj.transform, false);
            RectTransform grooveRt = slotGroove.AddComponent<RectTransform>();
            grooveRt.anchorMin = new Vector2(0.5f, 0.12f);
            grooveRt.anchorMax = new Vector2(0.5f, 0.88f);
            grooveRt.sizeDelta = new Vector2(6.0f, 0.0f);
            UnityEngine.UI.Image grooveImg = slotGroove.AddComponent<UnityEngine.UI.Image>();
            grooveImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            grooveImg.color = new Color(0.015f, 0.018f, 0.015f, 1.0f);
            grooveImg.raycastTarget = false;

            GameObject handleObj = new GameObject("LeverHandle");
            handleObj.transform.SetParent(trackObj.transform, false);
            widget.LeverHandle = handleObj.AddComponent<RectTransform>();
            widget.LeverHandle.anchorMin = new Vector2(0.5f, 0.5f);
            widget.LeverHandle.anchorMax = new Vector2(0.5f, 0.5f);
            widget.LeverHandle.sizeDelta = new Vector2(46.0f, 26.0f);
            widget.LeverHandle.anchoredPosition = new Vector2(0.0f, -24.0f);
            widget.LeverHandleImage = handleObj.AddComponent<UnityEngine.UI.Image>();
            widget.LeverHandleImage.sprite = ScotomaUiTheme.GetHorrorButtonSprite();
            widget.LeverHandleImage.type = UnityEngine.UI.Image.Type.Sliced;
            widget.LeverHandleImage.color = new Color(0.34f, 0.33f, 0.30f, 1.0f);
            widget.LeverHandleImage.raycastTarget = false;

            // 핸들 상단 금속 경사 하이라이트 립
            GameObject handleLip = new GameObject("HandleLip");
            handleLip.transform.SetParent(handleObj.transform, false);
            RectTransform lipRt = handleLip.AddComponent<RectTransform>();
            lipRt.anchorMin = new Vector2(0.08f, 1.0f);
            lipRt.anchorMax = new Vector2(0.92f, 1.0f);
            lipRt.pivot = new Vector2(0.5f, 1.0f);
            lipRt.anchoredPosition = new Vector2(0.0f, -2.0f);
            lipRt.sizeDelta = new Vector2(0.0f, 2.0f);
            UnityEngine.UI.Image lipImg = handleLip.AddComponent<UnityEngine.UI.Image>();
            lipImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            lipImg.color = new Color(1.0f, 0.96f, 0.88f, 0.32f);
            lipImg.raycastTarget = false;

            // 하단 kW 정격 수치
            widget.LoadText = CreateText(cardObj.transform, "LoadText", titleFont, 20, FontStyle.Bold, ScotomaUiTheme.PaleTungsten, TextAnchor.MiddleCenter, 28.0f);

            return widget;
        }

        private static Text CreateText(Transform parent, string name, Font font, int fontSize, FontStyle style, Color color, TextAnchor alignment, float preferredHeight)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            Text txt = obj.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.raycastTarget = false;

            LayoutElement le = obj.AddComponent<LayoutElement>();
            le.minHeight = preferredHeight;
            le.preferredHeight = preferredHeight;
            return txt;
        }

        private static Button CreateActionButton(Transform parent, string name, string label, Font font, bool warningAccent, float width, Action onClick)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            UnityEngine.UI.Image wash = obj.AddComponent<UnityEngine.UI.Image>();
            wash.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            wash.color = Color.clear;
            wash.raycastTarget = true;

            LayoutElement le = obj.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 40.0f;

            Button btn = obj.AddComponent<Button>();
            btn.targetGraphic = wash;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject underline = new GameObject("Underline");
            underline.transform.SetParent(obj.transform, false);
            RectTransform uRt = underline.AddComponent<RectTransform>();
            uRt.anchorMin = new Vector2(0.0f, 0.0f);
            uRt.anchorMax = new Vector2(1.0f, 0.0f);
            uRt.pivot = new Vector2(0.5f, 0.0f);
            uRt.anchoredPosition = Vector2.zero;
            uRt.sizeDelta = new Vector2(0.0f, 1.5f);
            UnityEngine.UI.Image uImg = underline.AddComponent<UnityEngine.UI.Image>();
            uImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            uImg.raycastTarget = false;

            Text txt = CreateText(obj.transform, "Label", font, 15, FontStyle.Normal, ScotomaUiTheme.BoneIvory, TextAnchor.MiddleCenter, 40.0f);
            txt.text = label;
            RectTransform rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            ScotomaUiInteractiveRow row = obj.AddComponent<ScotomaUiInteractiveRow>();
            Color focusColor = warningAccent ? ScotomaUiTheme.ClinicalOchre : ScotomaUiTheme.PaleTungsten;
            row.Configure(txt, uImg, wash, ScotomaUiTheme.AshInk, focusColor, focusColor, ScotomaUiTheme.PaleTungstenWash, 0.0f);

            return btn;
        }
    }
}
