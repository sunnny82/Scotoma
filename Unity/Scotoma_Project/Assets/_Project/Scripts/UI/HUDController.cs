using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Player;
using Scotoma.Gaze;
using Scotoma.Interaction;

namespace Scotoma.UI
{
    /// <summary>
    /// 몰입형(No-HUD) 공포 연출을 위한 화면 중앙 반응형 조준점(Reticle) 상태 열거형
    /// </summary>
    public enum ReticleState
    {
        Idle = 0,                 // 평상시 탐색: 작고 반투명한 미세 원형 점 (시야 방해 최소화 및 멀미 방지)
        InteractableAvailable = 1,// 상호작용 가능 대상 조준: 점 선명화 + 청록/아이보리 외곽 링 확장
        InteractableLocked = 2    // 전원 차단 또는 키카드 미보유 대상 조준: 주황/적색 외곽 링으로 잠김 암시
    }

    /// <summary>
    /// 몰입형(No-HUD) UI 컨트롤러 및 반응형 중앙 조준점(Adaptive Center Reticle) 관리 컴포넌트.
    /// 기존 아케이드형 게이지 바(피로도 바, 키카드 카운터 등)는 숨김 처리하고,
    /// 원본 씬(.unity) 수정 없이도 런타임에 중앙 조준점과 외곽 상호작용 링을 자동 구성합니다.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        private static HUDController runtimeInstance;

        [Header("Entity References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private PlayerInteractor playerInteractor;

        [Header("Immersive No-HUD & Adaptive Reticle Settings")]
        [SerializeField] private bool useImmersiveNoHud = true;
        [SerializeField] private bool showTextPromptsInNoHud = false;
        [SerializeField] private Image reticleOuterRing;
        [SerializeField] private Color idleReticleColor = new Color(0.867f, 0.847f, 0.800f, 0.34f);
        [SerializeField] private Color availableReticleColor = new Color(0.831f, 0.745f, 0.580f, 0.90f);
        [SerializeField] private Color lockedReticleColor = new Color(0.816f, 0.314f, 0.286f, 0.88f);
        [SerializeField] private float idleDotSize = 7.0f;            // 1080p 기준 평상시 조준점 지름 (화면 높이 약 1.1%)
        [SerializeField] private float activeDotSize = 9.0f;          // 1080p 기준 상호작용 조준 시 지름 (화면 높이 약 1.5%)
        [SerializeField] private float outerRingSize = 28.0f;          // 1080p 기준 상호작용 외곽 링 지름 (화면 높이 약 4.1%)
        [SerializeField] private float reticleTransitionSpeed = 12.0f;
        [SerializeField] private float idleFarAlpha = 0.28f;           // 허공이나 먼 벽(>2.5m) 주시 시 은은한 투명도 (28%)
        [SerializeField] private float idleNearAlpha = 0.62f;          // 벽이나 사물 2.5m 이내 근접 시 또렷하게 떠오르는 투명도 (62%)
        [SerializeField] private float proximityFadeDistance = 2.5f;   // 거리 비례 투명도 반응 시작 거리 (2.5m)
        [SerializeField] private float minIdleScreenHeightRatio = 0.007f; // 화면 세로 높이 대비 조준점 기준 비율 (1.2%)

        [Header("Eye Strain UI (Legacy Compatible)")]
        [SerializeField] private Slider eyeStrainSlider;
        [SerializeField] private Image eyeStrainFill;
        [SerializeField] private Text eyeStrainText;
        [SerializeField] private Color normalStrainColor = new Color(0.2f, 0.8f, 1.0f);
        [SerializeField] private Color mediumStrainColor = new Color(1.0f, 0.7f, 0.1f);
        [SerializeField] private Color highStrainColor = new Color(1.0f, 0.2f, 0.2f);

        [Header("Gaze State & Crosshair UI")]
        [SerializeField] private Text gazeStateText;
        [SerializeField] private Image crosshairDot;
        [SerializeField] private Image leftEdgeIndicator;
        [SerializeField] private Image rightEdgeIndicator;

        [Header("Interaction UI")]
        [SerializeField] private Text interactPromptText;
        [SerializeField] private Slider interactProgressSlider;

        [Header("Keycard Objective UI (Legacy Compatible)")]
        [SerializeField] private Text keycardText;

        [Header("Blink Blackout Overlay")]
        [SerializeField] private CanvasGroup blinkOverlay;

        [Header("InGame HUD Root")]
        [SerializeField] private GameObject inGameHUD;

        [Header("State Panels")]
        [SerializeField] private GameObject readyPanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private GameObject clearPanel;

        [Header("Summary Texts")]
        [SerializeField] private Text gameOverReasonText;
        [SerializeField] private Text survivalTimeText;
        [SerializeField] private Text clearSurvivalTimeText;

        [Header("Status (Read-Only)")]
        [SerializeField] private ReticleState currentReticleState = ReticleState.Idle;

        private Camera cachedCamera;
        private CanvasScaler cachedCanvasScaler;
        private RectTransform dotRectTransform;
        private RectTransform ringRectTransform;
        private float currentDotDiameter = 12.0f;
        private float currentRingScale = 0.72f;
        private float currentRingAlpha = 0.0f;
        private float aspectReticleScale = 1.0f;
        private int lastScreenWidth = -1;
        private int lastScreenHeight = -1;
        private Sprite runtimeDotSprite;
        private Sprite runtimeRingSprite;

        // 시네마틱 독백 자막 큐 UI (No-HUD 몰입형, 덮어쓰기 차단 + 글자 수 비례 유지 시간 + 백플레이트)
        private struct MonologueEntry
        {
            public string Line;
            public float HoldDuration;
        }

        private GameObject runtimeMonologueContainer;
        private Image runtimeMonologueBackplate;
        private Sprite runtimeMonologueBackplateSprite;
        private Text runtimeMonologueText;
        private CanvasGroup runtimeMonologueGroup;
        private Font runtimeMonologueFont;
        private Text runtimeContextPromptText;
        private CanvasGroup runtimeContextPromptGroup;
        private string lastRuntimeContextPrompt = string.Empty;
        private string lastRawContextPrompt = string.Empty;
        private bool lastContextPromptAvailable;
        private ScotomaColorblindMode lastContextPromptColorblindMode = (ScotomaColorblindMode)(-1);
        private int cachedCueFrame = -1;
        private ReticleState cachedCueState = ReticleState.Idle;
        private string cachedCuePrompt = string.Empty;
        private bool cachedCueAvailable;
        private readonly System.Collections.Generic.Queue<MonologueEntry> monologueQueue = new System.Collections.Generic.Queue<MonologueEntry>(8);
        private string currentMonologueLine = string.Empty;
        private string lastQueuedMonologueLine = string.Empty;
        private float monologueElapsed = 0.0f;
        private float monologueHoldDuration = 4.8f;
        private bool monologueActive = false;
        private const int MaxQueuedMonologues = 5;
        private const float MonologueFadeInSeconds = 0.40f;
        private const float MonologueFadeOutSeconds = 0.70f;

        // G3-06 접근성 환경음 자막(CC) 고정 슬롯 (0-GC)
        private struct ClosedCaptionSlot
        {
            public string Text;
            public float ExpireUnscaledTime;
        }
        private const int MaxClosedCaptionSlots = 3;
        private readonly ClosedCaptionSlot[] closedCaptionSlots = new ClosedCaptionSlot[MaxClosedCaptionSlots];
        private readonly System.Text.StringBuilder closedCaptionBuilder = new System.Text.StringBuilder(160);
        private GameObject runtimeClosedCaptionContainer;
        private Text runtimeClosedCaptionText;
        private CanvasGroup runtimeClosedCaptionGroup;
        private string latestClosedCaptionText = string.Empty;
        private int activeClosedCaptionCount = 0;

        // G1-06 초반 3분 비침습 조작 온보딩 가이드 (1F 로비)
        private GameObject runtimeOnboardingContainer;
        private Text runtimeOnboardingTitleText;
        private Text runtimeOnboardingBodyText;
        private CanvasGroup runtimeOnboardingGroup;
        private int onboardingStepIndex = -1;
        private float onboardingStepElapsed = 0.0f;
        private Vector3 onboardingStartPos;
        private bool onboardingCompletedForSession = false;

        // G1-08 타임어택 스피드런 타이머 (0-GC, 옵션 활성화 시에만 우상단 표시)
        private GameObject runtimeSpeedrunContainer;
        private Text runtimeSpeedrunText;
        private int lastSpeedrunWholeSecond = -1;
        private readonly System.Text.StringBuilder speedrunBuilder = new System.Text.StringBuilder(32);

        public bool IsMonologueActive => monologueActive;
        public bool IsSpeedrunTimerVisible => runtimeSpeedrunContainer != null && runtimeSpeedrunContainer.activeSelf;
        public string CurrentMonologueText => currentMonologueLine;
        public int QueuedMonologueCount => monologueQueue.Count;
        public float CurrentMonologueHoldDuration => monologueHoldDuration;
        public int ActiveClosedCaptionCount => activeClosedCaptionCount;
        public string LatestClosedCaptionText => latestClosedCaptionText;
        public bool IsOnboardingActive => runtimeOnboardingContainer != null && runtimeOnboardingContainer.activeSelf && onboardingStepIndex >= 0 && onboardingStepIndex < 4;
        public int CurrentOnboardingStepIndex => onboardingStepIndex;
        public string CurrentOnboardingText => runtimeOnboardingBodyText != null ? runtimeOnboardingBodyText.text : string.Empty;

        // 레거시 GC 최적화 캐시 변수
        private int lastDisplayedStrain = -1;
        private GazeState lastGazeState = (GazeState)(-1);
        private bool lastOccludedState = false;
        private bool lastForcedStaggerState = false;
        private bool lastActiveBlinkState = false;
        private string lastInteractPrompt = null;
        private const string GazeFocusStr = "경고: 정면 초점 응시 (기습 위험!)";
        private const string GazePeripheralStr = "억제 중: 주변 시야 (안구 피로도 누적)";
        private const string GazeLostStr = "위험: 시야 완전 이탈 (초고속 돌진!)";
        private const string GazeOccludedStr = "위험: 시야 차폐 (장애물 너머 돌진 추격!)";
        private const string GazeActiveBlinkStr = "능동 눈 깜빡임: 안구 피로도 즉시 해소 (0.20초 단기 암전)";
        private const string GazeForcedBlinkStr = "패널티: 피로도 100% 강제 깜빡임! (0.45초 장기 암전 및 현기증)";

        public static HUDController Instance => runtimeInstance;
        public CanvasGroup BlinkOverlay => blinkOverlay;
        public ReticleState CurrentReticleState => currentReticleState;
        public float LeftEdgeAlpha => leftEdgeIndicator != null ? leftEdgeIndicator.color.a : 0.0f;
        public float RightEdgeAlpha => rightEdgeIndicator != null ? rightEdgeIndicator.color.a : 0.0f;

        /// <summary>
        /// 원본 씬(.unity)을 수정하지 않고, 플레이어 카메라가 있는 모든 씬에서 반응형 중앙 조준점(No-HUD Reticle)을 자동 생성합니다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeReticleHUD()
        {
            EnsureRuntimeReticleForActiveScene();
        }

        /// <summary>
        /// 씬 전환 직후에도 새 씬의 플레이어에게 반응형 중앙 조준점(HUDController)과 PlayerInteractor를 보장합니다.
        /// </summary>
        public static void EnsureRuntimeReticleForActiveScene()
        {
            UnityEngine.SceneManagement.Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (runtimeInstance != null && runtimeInstance.gameObject.scene == activeScene)
            {
                return;
            }

            HUDController existing = FindAnyObjectByType<HUDController>();
            if (existing != null && existing.gameObject.scene == activeScene)
            {
                runtimeInstance = existing;
                return;
            }

            PlayerController foundPlayer = FindAnyObjectByType<PlayerController>();
            if (foundPlayer == null) return;

            // PlayerInteractor가 없으면 런타임에 자동 부착하여 IInteractable Raycast 감지 활성화
            PlayerInteractor interactor = foundPlayer.GetComponent<PlayerInteractor>();
            if (interactor == null)
            {
                interactor = foundPlayer.gameObject.AddComponent<PlayerInteractor>();
            }

            GameObject canvasObj = new GameObject("Runtime_ImmersiveReticle_Canvas");

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.matchWidthOrHeight = 1.0f;

            runtimeInstance = canvasObj.AddComponent<HUDController>();
        }

        private void Awake()
        {
            runtimeInstance = this;

            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }

            if (playerInteractor == null && player != null)
            {
                playerInteractor = player.GetComponent<PlayerInteractor>();
                if (playerInteractor == null && Application.isPlaying)
                {
                    playerInteractor = player.gameObject.AddComponent<PlayerInteractor>();
                }
            }

            if (player != null && blinkOverlay != null)
            {
                player.BlinkOverlay = blinkOverlay;
            }

            // 기존 씬의 큰 조준점 수치도 작은 몰입형 UI 규격으로 맞춘다.
            idleDotSize = 7.0f;
            activeDotSize = 9.0f;
            outerRingSize = 28.0f;
            minIdleScreenHeightRatio = 0.007f;
            if (idleFarAlpha < 0.24f) idleFarAlpha = 0.28f;
            if (idleNearAlpha < 0.50f) idleNearAlpha = 0.62f;

            cachedCanvasScaler = GetComponentInParent<CanvasScaler>();
            ResolveCachedCamera();
            UpdateReticleScreenScaleIfNeeded();
            currentDotDiameter = idleDotSize * aspectReticleScale;
            InitializeAdaptiveReticleGraphics();
            InitializeRuntimeMonologueSubtitle();
            InitializeRuntimeContextPrompt();
            InitializeRuntimeClosedCaptions();
            InitializeRuntimeOnboardingGuide();
            InitializeRuntimeSpeedrunTimer();
            ApplyAccessibilitySettings();
            ApplyImmersiveNoHudVisibility();
        }

        private void OnEnable()
        {
            ScotomaUserSettings.OnSettingsChanged += ApplyAccessibilitySettings;
            ScotomaAudioManager.OnCaptionableSfxPlayed += NotifyAudioCaption;
            ScotomaLocalization.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDisable()
        {
            ScotomaUserSettings.OnSettingsChanged -= ApplyAccessibilitySettings;
            ScotomaAudioManager.OnCaptionableSfxPlayed -= NotifyAudioCaption;
            ScotomaLocalization.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(ScotomaLanguage _)
        {
            runtimeMonologueFont = ScotomaUiTheme.GetTerminalFont(false);
            if (runtimeMonologueText != null) runtimeMonologueText.font = runtimeMonologueFont;
            if (runtimeContextPromptText != null) runtimeContextPromptText.font = runtimeMonologueFont;
            if (runtimeClosedCaptionText != null) runtimeClosedCaptionText.font = runtimeMonologueFont;
            if (runtimeOnboardingTitleText != null) runtimeOnboardingTitleText.font = ScotomaUiTheme.GetTerminalFont(true);
            if (runtimeOnboardingBodyText != null) runtimeOnboardingBodyText.font = runtimeMonologueFont;
            if (runtimeSpeedrunText != null) runtimeSpeedrunText.font = runtimeMonologueFont;
            if (onboardingStepIndex >= 0 && onboardingStepIndex < 4)
            {
                RefreshOnboardingStepText();
            }
        }

        private void ApplyAccessibilitySettings()
        {
            ScotomaUserSettings.GetAccessibleSemanticColors(out Color avail, out _, out Color locked);
            if (ScotomaUserSettings.ColorblindMode == ScotomaColorblindMode.Off)
            {
                availableReticleColor = new Color(0.92f, 0.90f, 0.83f, 0.86f);
                lockedReticleColor = new Color(0.76f, 0.39f, 0.33f, 0.88f);
            }
            else
            {
                availableReticleColor = avail;
                lockedReticleColor = locked;
            }

            if (!ScotomaUserSettings.ClosedCaptionsEnabled && runtimeClosedCaptionContainer != null)
            {
                ClearClosedCaptions();
            }

            if (!ScotomaUserSettings.OnboardingHintsEnabled && runtimeOnboardingContainer != null)
            {
                runtimeOnboardingContainer.SetActive(false);
            }
            else if (onboardingStepIndex >= 0 && onboardingStepIndex < 4)
            {
                RefreshOnboardingStepText();
            }
        }

        private Camera ResolveCachedCamera()
        {
            if (cachedCamera != null) return cachedCamera;
            if (playerInteractor != null && playerInteractor.PlayerCamera != null)
            {
                cachedCamera = playerInteractor.PlayerCamera;
            }
            else
            {
                cachedCamera = Camera.main;
            }
            return cachedCamera;
        }

        private void OnDestroy()
        {
            if (runtimeInstance == this)
            {
                runtimeInstance = null;
            }

            if (runtimeDotSprite != null)
            {
                if (runtimeDotSprite.texture != null) Destroy(runtimeDotSprite.texture);
                Destroy(runtimeDotSprite);
            }

            if (runtimeRingSprite != null)
            {
                if (runtimeRingSprite.texture != null) Destroy(runtimeRingSprite.texture);
                Destroy(runtimeRingSprite);
            }

            if (runtimeMonologueBackplateSprite != null)
            {
                if (runtimeMonologueBackplateSprite.texture != null) Destroy(runtimeMonologueBackplateSprite.texture);
                Destroy(runtimeMonologueBackplateSprite);
            }

            runtimeMonologueFont = null;
        }

        private void Update()
        {
            if (player == null) return;

            UpdateAdaptiveCenterReticle();
            UpdateRuntimeContextPrompt();
            UpdateMonologueFade();
            UpdateClosedCaptions();
            UpdateOnboardingGuide();
            UpdateSpeedrunTimer();

            if (!useImmersiveNoHud)
            {
                UpdateEyeStrainUI();
                UpdateGazeStateUI();
                UpdateEdgeIndicators();
                UpdateInteractionUI();
            }
            else if (showTextPromptsInNoHud)
            {
                UpdateInteractionUI();
            }
        }

        /// <summary>
        /// 몰입형 No-HUD 모드 활성화 시 기존 게이지 바·텍스트 카운터·테두리 경고를 숨기고 조준점만 남깁니다.
        /// </summary>
        public void ApplyImmersiveNoHudVisibility()
        {
            if (!useImmersiveNoHud) return;

            if (eyeStrainSlider != null) eyeStrainSlider.gameObject.SetActive(false);
            if (eyeStrainText != null) eyeStrainText.gameObject.SetActive(false);
            if (gazeStateText != null) gazeStateText.gameObject.SetActive(false);
            if (keycardText != null) keycardText.gameObject.SetActive(false);
            if (leftEdgeIndicator != null) leftEdgeIndicator.gameObject.SetActive(false);
            if (rightEdgeIndicator != null) rightEdgeIndicator.gameObject.SetActive(false);
            if (interactProgressSlider != null) interactProgressSlider.gameObject.SetActive(false);

            if (!showTextPromptsInNoHud && interactPromptText != null)
            {
                interactPromptText.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 런타임에 안티앨리어싱 처리된 원형 점(Micro Dot)과 외곽 상호작용 링(Outer Ring) UI를 구성합니다.
        /// </summary>
        private void InitializeAdaptiveReticleGraphics()
        {
            if (!Application.isPlaying) return;

            // 어두운 배경과 밝은 배경 모두에서 또렷하도록 은은한 다크 테두리(Halo)가 포함된 고해상도 원형/링 스프라이트 생성
            runtimeDotSprite = CreateProceduralCircleSprite(64, 0.0f, 0.72f, true);
            runtimeRingSprite = CreateInteractionRingSprite(96);

            Transform parentTransform = inGameHUD != null ? inGameHUD.transform : transform;
            float scaledDot = idleDotSize * aspectReticleScale;
            float scaledRing = outerRingSize * aspectReticleScale;

            if (crosshairDot == null)
            {
                GameObject dotObj = new GameObject("Reticle_CenterDot");
                dotObj.transform.SetParent(parentTransform, false);
                dotRectTransform = dotObj.AddComponent<RectTransform>();
                dotRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                dotRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                dotRectTransform.pivot = new Vector2(0.5f, 0.5f);
                dotRectTransform.anchoredPosition = Vector2.zero;
                dotRectTransform.sizeDelta = new Vector2(scaledDot, scaledDot);

                crosshairDot = dotObj.AddComponent<Image>();
                crosshairDot.raycastTarget = false;
            }
            else
            {
                dotRectTransform = crosshairDot.rectTransform;
                dotRectTransform.sizeDelta = new Vector2(scaledDot, scaledDot);
                crosshairDot.raycastTarget = false;
            }

            crosshairDot.sprite = runtimeDotSprite;
            Color initDotColor = idleReticleColor;
            initDotColor.a = idleFarAlpha;
            crosshairDot.color = initDotColor;

            if (reticleOuterRing == null)
            {
                GameObject ringObj = new GameObject("Reticle_OuterInteractionRing");
                ringObj.transform.SetParent(crosshairDot.transform.parent, false);
                ringRectTransform = ringObj.AddComponent<RectTransform>();
                ringRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                ringRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                ringRectTransform.pivot = new Vector2(0.5f, 0.5f);
                ringRectTransform.anchoredPosition = Vector2.zero;
                ringRectTransform.sizeDelta = new Vector2(scaledRing, scaledRing);

                reticleOuterRing = ringObj.AddComponent<Image>();
                reticleOuterRing.raycastTarget = false;
            }
            else
            {
                ringRectTransform = reticleOuterRing.rectTransform;
                ringRectTransform.sizeDelta = new Vector2(scaledRing, scaledRing);
                reticleOuterRing.raycastTarget = false;
            }

            reticleOuterRing.sprite = runtimeRingSprite;
            Color initRingColor = availableReticleColor;
            initRingColor.a = 0.0f;
            reticleOuterRing.color = initRingColor;
        }

        /// <summary>
        /// 현재 화면 해상도 및 종횡비(16:9, 21:9, 4:3, 에디터 소형 뷰포트 등)에 맞춰
        /// 조준점이 화면 세로 비율에 일관되게 유지되도록 스케일 배율을 갱신합니다.
        /// </summary>
        private void UpdateReticleScreenScaleIfNeeded()
        {
            int w = Screen.width;
            int h = Screen.height;
            if (w <= 0 || h <= 0 || (w == lastScreenWidth && h == lastScreenHeight)) return;

            lastScreenWidth = w;
            lastScreenHeight = h;

            float canvasScaleFactor = 1.0f;

            if (cachedCanvasScaler != null)
            {
                if (cachedCanvasScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                {
                    float refHeight = Mathf.Max(1.0f, cachedCanvasScaler.referenceResolution.y);
                    float refWidth = Mathf.Max(1.0f, cachedCanvasScaler.referenceResolution.x);
                    float logWidth = Mathf.Log(w / refWidth, 2.0f);
                    float logHeight = Mathf.Log(h / refHeight, 2.0f);
                    canvasScaleFactor = Mathf.Pow(2.0f, Mathf.Lerp(logWidth, logHeight, cachedCanvasScaler.matchWidthOrHeight));
                }
                else
                {
                    canvasScaleFactor = Mathf.Max(0.1f, cachedCanvasScaler.scaleFactor);
                }
            }

            // 캔버스 스케일 모드(ScaleWithScreenSize / ConstantPixelSize)와 무관하게
            // 실제 화면 세로 높이 대비 일정 비율(minIdleScreenHeightRatio)을 유지하도록 보정
            float desiredCanvasDot = (h * minIdleScreenHeightRatio) / Mathf.Max(0.1f, canvasScaleFactor);
            // 아주 작은 에디터 창에서도 물리 픽셀 최소 8px 이상 시인성 확보
            float minReadableCanvasDot = 5.0f / Mathf.Max(0.1f, canvasScaleFactor);
            float targetBaseDot = Mathf.Max(desiredCanvasDot, minReadableCanvasDot);
            aspectReticleScale = Mathf.Clamp(targetBaseDot / Mathf.Max(1.0f, idleDotSize), 0.85f, 3.0f);

            if (ringRectTransform != null)
            {
                float scaledRing = outerRingSize * aspectReticleScale;
                ringRectTransform.sizeDelta = new Vector2(scaledRing, scaledRing);
            }
        }

        /// <summary>
        /// No-HUD 몰입감을 해치지 않으면서 밝은 바닥·조명 위에서도 선명하게 읽히는
        /// 소프트 그라데이션 백플레이트 기반 하단 영화 자막 컨테이너를 런타임 생성합니다.
        /// </summary>
        private void InitializeRuntimeMonologueSubtitle()
        {
            if (!Application.isPlaying || runtimeMonologueText != null) return;

            Transform parentTransform = inGameHUD != null ? inGameHUD.transform : transform;
            runtimeMonologueContainer = new GameObject("Runtime_Monologue_Subtitle");
            runtimeMonologueContainer.transform.SetParent(parentTransform, false);

            RectTransform rt = runtimeMonologueContainer.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.0f);
            rt.anchorMax = new Vector2(0.5f, 0.0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0.0f, 92.0f);
            rt.sizeDelta = new Vector2(1380.0f, 96.0f);

            runtimeMonologueGroup = runtimeMonologueContainer.AddComponent<CanvasGroup>();
            runtimeMonologueGroup.alpha = 0.0f;
            runtimeMonologueGroup.blocksRaycasts = false;
            runtimeMonologueGroup.interactable = false;

            // 좌우·상하 가장자리가 부드럽게 사라지는 소프트 그라데이션 백플레이트
            runtimeMonologueBackplateSprite = CreateSoftSubtitleBackplateSprite(128, 32);
            runtimeMonologueBackplate = runtimeMonologueContainer.AddComponent<Image>();
            runtimeMonologueBackplate.sprite = runtimeMonologueBackplateSprite;
            runtimeMonologueBackplate.color = Color.white;
            runtimeMonologueBackplate.raycastTarget = false;

            GameObject textObj = new GameObject("SubtitleText");
            textObj.transform.SetParent(runtimeMonologueContainer.transform, false);
            RectTransform textRt = textObj.AddComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(64.0f, 10.0f);
            textRt.offsetMax = new Vector2(-64.0f, -10.0f);

            runtimeMonologueText = textObj.AddComponent<Text>();
            runtimeMonologueText.raycastTarget = false;
            runtimeMonologueText.alignment = TextAnchor.MiddleCenter;
            runtimeMonologueText.fontSize = 26;
            runtimeMonologueText.fontStyle = FontStyle.Normal;
            runtimeMonologueText.lineSpacing = 1.24f;
            runtimeMonologueText.color = ScotomaUiTheme.BoneIvory;
            runtimeMonologueText.horizontalOverflow = HorizontalWrapMode.Wrap;
            runtimeMonologueText.verticalOverflow = VerticalWrapMode.Overflow;
            runtimeMonologueText.text = string.Empty;

            runtimeMonologueFont = ScotomaUiTheme.GetTerminalFont(false);
            runtimeMonologueText.font = runtimeMonologueFont;

            Shadow shadow = textObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.92f);
            shadow.effectDistance = new Vector2(1.6f, -1.6f);

            runtimeMonologueContainer.SetActive(false);
        }

        private static Sprite CreateSoftSubtitleBackplateSprite(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Runtime_Subtitle_Backplate_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color32[] px = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (y + 0.5f) / height;
                float edgeY = Mathf.Min(ny, 1.0f - ny) * 2.0f;
                float alphaY = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01(edgeY / 0.45f));
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f) / width;
                    float edgeX = Mathf.Min(nx, 1.0f - nx) * 2.0f;
                    float alphaX = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01(edgeX / 0.28f));
                    byte a = (byte)Mathf.RoundToInt(alphaX * alphaY * 0.72f * 255.0f);
                    px[y * width + x] = new Color32(7, 8, 7, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100.0f);
        }

        /// <summary>
        /// No-HUD 몰입감을 해치지 않으면서 핵심 상호작용([E] 정면 사각지대 주사·키카드·단서 등)을
        /// 조준점 바로 아래에 1줄로 직관적으로 안내하는 최소 컨텍스트 프롬프트를 생성합니다.
        /// </summary>
        private void InitializeRuntimeContextPrompt()
        {
            if (!Application.isPlaying || runtimeContextPromptText != null) return;

            Transform parentTransform = inGameHUD != null ? inGameHUD.transform : transform;
            GameObject promptObj = new GameObject("Runtime_Context_Prompt");
            promptObj.transform.SetParent(parentTransform, false);

            RectTransform rt = promptObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0.0f, -56.0f);
            rt.sizeDelta = new Vector2(680.0f, 36.0f);

            runtimeContextPromptGroup = promptObj.AddComponent<CanvasGroup>();
            runtimeContextPromptGroup.alpha = 0.0f;
            runtimeContextPromptGroup.blocksRaycasts = false;
            runtimeContextPromptGroup.interactable = false;

            runtimeContextPromptText = promptObj.AddComponent<Text>();
            runtimeContextPromptText.raycastTarget = false;
            runtimeContextPromptText.alignment = TextAnchor.MiddleCenter;
            runtimeContextPromptText.fontSize = 20;
            runtimeContextPromptText.fontStyle = FontStyle.Bold;
            runtimeContextPromptText.color = availableReticleColor;
            runtimeContextPromptText.horizontalOverflow = HorizontalWrapMode.Wrap;
            runtimeContextPromptText.verticalOverflow = VerticalWrapMode.Overflow;
            runtimeContextPromptText.font = ScotomaUiTheme.GetTerminalFont(true);
            runtimeContextPromptText.text = string.Empty;

            Shadow shadow = promptObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.88f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);

            promptObj.SetActive(false);
        }

        private void UpdateRuntimeContextPrompt()
        {
            if (runtimeContextPromptText == null || runtimeContextPromptGroup == null) return;

            bool allowPrompt = ScotomaUserSettings.ShowContextPrompts &&
                               !(FloorScenarioController.Instance != null && FloorScenarioController.Instance.IsCaptureFramingActive) &&
                               Cursor.lockState == CursorLockMode.Locked &&
                               !DocumentReaderUI.IsReading &&
                               !PauseAndOptionsUI.IsOpen &&
                               !BreakerPuzzleUI.IsOpen &&
                               !InventoryUI.IsOpen;

            string prompt = string.Empty;
            bool available = false;
            if (allowPrompt)
            {
                ResolveActiveInteractionCue(out _, out prompt, out available);
            }

            bool hasPrompt = !string.IsNullOrEmpty(prompt);
            if (!hasPrompt)
            {
                if (runtimeContextPromptGroup.alpha > 0.005f)
                {
                    runtimeContextPromptGroup.alpha = Mathf.MoveTowards(runtimeContextPromptGroup.alpha, 0.0f, Time.unscaledDeltaTime * 12.0f);
                }
                else if (runtimeContextPromptText.gameObject.activeSelf)
                {
                    runtimeContextPromptText.gameObject.SetActive(false);
                    lastRuntimeContextPrompt = string.Empty;
                    lastRawContextPrompt = string.Empty;
                }
                return;
            }

            if (!runtimeContextPromptText.gameObject.activeSelf)
            {
                runtimeContextPromptText.gameObject.SetActive(true);
            }

            if (!string.Equals(lastRawContextPrompt, prompt, System.StringComparison.Ordinal) ||
                lastContextPromptAvailable != available ||
                lastContextPromptColorblindMode != ScotomaUserSettings.ColorblindMode)
            {
                lastRawContextPrompt = prompt;
                lastContextPromptAvailable = available;
                lastContextPromptColorblindMode = ScotomaUserSettings.ColorblindMode;

                string displayPrompt = ScotomaUserSettings.ColorblindMode != ScotomaColorblindMode.Off
                    ? (available ? "[○] " + prompt : "[✕] " + prompt)
                    : prompt;

                if (!string.Equals(lastRuntimeContextPrompt, displayPrompt, System.StringComparison.Ordinal))
                {
                    lastRuntimeContextPrompt = displayPrompt;
                    runtimeContextPromptText.text = displayPrompt;
                }
            }

            Color promptColor = available ? availableReticleColor : lockedReticleColor;
            if (runtimeContextPromptText.color != promptColor)
            {
                runtimeContextPromptText.color = promptColor;
            }
            if (runtimeContextPromptGroup.alpha < 0.999f)
            {
                runtimeContextPromptGroup.alpha = Mathf.MoveTowards(runtimeContextPromptGroup.alpha, 1.0f, Time.unscaledDeltaTime * 14.0f);
            }
        }

        #region G3-06 Closed Captions (CC) & G1-06 Progressive Onboarding Guide

        private void InitializeRuntimeClosedCaptions()
        {
            if (!Application.isPlaying || runtimeClosedCaptionText != null) return;

            Transform parentTransform = inGameHUD != null ? inGameHUD.transform : transform;
            runtimeClosedCaptionContainer = new GameObject("Runtime_ClosedCaptions_Panel");
            runtimeClosedCaptionContainer.transform.SetParent(parentTransform, false);

            RectTransform rt = runtimeClosedCaptionContainer.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.0f);
            rt.anchorMax = new Vector2(0.5f, 0.0f);
            rt.pivot = new Vector2(0.5f, 0.0f);
            rt.anchoredPosition = new Vector2(0.0f, 152.0f);
            rt.sizeDelta = new Vector2(760.0f, 92.0f);

            runtimeClosedCaptionGroup = runtimeClosedCaptionContainer.AddComponent<CanvasGroup>();
            runtimeClosedCaptionGroup.alpha = 0.0f;
            runtimeClosedCaptionGroup.blocksRaycasts = false;
            runtimeClosedCaptionGroup.interactable = false;

            UnityEngine.UI.Image bg = runtimeClosedCaptionContainer.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = runtimeMonologueBackplateSprite != null ? runtimeMonologueBackplateSprite : CreateSoftSubtitleBackplateSprite(128, 32);
            bg.color = Color.white;
            bg.raycastTarget = false;

            GameObject ccRule = new GameObject("ClosedCaptionAccent");
            ccRule.transform.SetParent(runtimeClosedCaptionContainer.transform, false);
            RectTransform ccRuleRt = ccRule.AddComponent<RectTransform>();
            ccRuleRt.anchorMin = new Vector2(0.5f, 0.0f);
            ccRuleRt.anchorMax = new Vector2(0.5f, 0.0f);
            ccRuleRt.pivot = new Vector2(0.5f, 0.0f);
            ccRuleRt.anchoredPosition = new Vector2(0.0f, 4.0f);
            ccRuleRt.sizeDelta = new Vector2(140.0f, 1.5f);
            UnityEngine.UI.Image ccRuleImg = ccRule.AddComponent<UnityEngine.UI.Image>();
            ccRuleImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            ccRuleImg.color = new Color(ScotomaUiTheme.ClinicalOchre.r, ScotomaUiTheme.ClinicalOchre.g, ScotomaUiTheme.ClinicalOchre.b, 0.75f);
            ccRuleImg.raycastTarget = false;

            GameObject txtObj = new GameObject("ClosedCaptionsText");
            txtObj.transform.SetParent(runtimeClosedCaptionContainer.transform, false);
            RectTransform trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(24.0f, 8.0f);
            trt.offsetMax = new Vector2(-24.0f, -6.0f);

            runtimeClosedCaptionText = txtObj.AddComponent<Text>();
            runtimeClosedCaptionText.raycastTarget = false;
            runtimeClosedCaptionText.alignment = TextAnchor.MiddleCenter;
            runtimeClosedCaptionText.fontSize = 18;
            runtimeClosedCaptionText.fontStyle = FontStyle.Normal;
            runtimeClosedCaptionText.lineSpacing = 1.22f;
            runtimeClosedCaptionText.color = ScotomaUiTheme.BoneIvory;
            runtimeClosedCaptionText.font = ScotomaUiTheme.GetTerminalFont(false);
            runtimeClosedCaptionText.text = string.Empty;

            Shadow ccShadow = txtObj.AddComponent<Shadow>();
            ccShadow.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.90f);
            ccShadow.effectDistance = new Vector2(1.2f, -1.2f);

            runtimeClosedCaptionContainer.SetActive(false);
        }

        public void NotifyAudioCaption(ScotomaSfxId sfxId, Vector3 worldPosition, bool isSpatial3D)
        {
            if (!ScotomaUserSettings.ClosedCaptionsEnabled) return;
            string baseLabel = ResolveClosedCaptionLabel(sfxId);
            if (string.IsNullOrEmpty(baseLabel)) return;

            string line = baseLabel;
            if (isSpatial3D)
            {
                Camera cam = ResolveCachedCamera();
                if (cam != null)
                {
                    Vector3 toSound = worldPosition - cam.transform.position;
                    toSound.y = 0.0f;
                    if (toSound.sqrMagnitude > 0.25f)
                    {
                        Vector3 dir = toSound.normalized;
                        Vector3 right = cam.transform.right;
                        right.y = 0.0f;
                        Vector3 forward = cam.transform.forward;
                        forward.y = 0.0f;
                        float dotRight = Vector3.Dot(right.normalized, dir);
                        float dotForward = Vector3.Dot(forward.normalized, dir);
                        if (dotRight < -0.35f) line = "◀ " + baseLabel;
                        else if (dotRight > 0.35f) line = baseLabel + " ▶";
                        else if (dotForward < -0.35f) line = "▼ " + baseLabel + " (후방)";
                        else line = "▲ " + baseLabel;
                    }
                }
            }

            float expireAt = Time.unscaledTime + 3.2f;
            // 동일 텍스트 갱신 우선
            for (int i = 0; i < MaxClosedCaptionSlots; i++)
            {
                if (closedCaptionSlots[i].ExpireUnscaledTime > Time.unscaledTime &&
                    string.Equals(closedCaptionSlots[i].Text, line, System.StringComparison.Ordinal))
                {
                    closedCaptionSlots[i].ExpireUnscaledTime = expireAt;
                    RebuildClosedCaptionDisplay();
                    return;
                }
            }

            // 빈 슬롯 우선, 없으면 가장 오래된 슬롯 덮어쓰기
            int targetIdx = 0;
            float oldest = float.MaxValue;
            for (int i = 0; i < MaxClosedCaptionSlots; i++)
            {
                if (closedCaptionSlots[i].ExpireUnscaledTime <= Time.unscaledTime)
                {
                    targetIdx = i;
                    break;
                }
                if (closedCaptionSlots[i].ExpireUnscaledTime < oldest)
                {
                    oldest = closedCaptionSlots[i].ExpireUnscaledTime;
                    targetIdx = i;
                }
            }

            closedCaptionSlots[targetIdx].Text = line;
            closedCaptionSlots[targetIdx].ExpireUnscaledTime = expireAt;
            latestClosedCaptionText = line;
            RebuildClosedCaptionDisplay();
        }

        private static string ResolveClosedCaptionLabel(ScotomaSfxId sfxId)
        {
            switch (sfxId)
            {
                case ScotomaSfxId.MonsterFootstep: return "[변이체 발소리]";
                case ScotomaSfxId.MonsterBreath: return "[변이체 거친 호흡]";
                case ScotomaSfxId.FirstEncounterStinger: return "[날카로운 변이체 조우음]";
                case ScotomaSfxId.PowerDownBlackout: return "[시설 전력 차단 — 정전]";
                case ScotomaSfxId.GeneratorStartup: return "[비상 발전기 가동음]";
                case ScotomaSfxId.StairCollapse: return "[철제 계단 붕괴음]";
                case ScotomaSfxId.ElectricSpark: return "[전기 스파크 파열음]";
                case ScotomaSfxId.BreakerTrip: return "[차단기 과부하 트립]";
                case ScotomaSfxId.DoorSlide: return "[전동문 개폐음]";
                case ScotomaSfxId.TerminalDenied: return "[단말기 접근 거부음]";
                case ScotomaSfxId.SyringeInjectDefeat: return "[괴사 주사 주입 — 변이체 무력화]";
                case ScotomaSfxId.HeliTakeoff: return "[구조 헬기 로터 가속음]";
                default: return null;
            }
        }

        private void ClearClosedCaptions()
        {
            for (int i = 0; i < MaxClosedCaptionSlots; i++)
            {
                closedCaptionSlots[i].Text = null;
                closedCaptionSlots[i].ExpireUnscaledTime = 0.0f;
            }
            activeClosedCaptionCount = 0;
            if (runtimeClosedCaptionContainer != null) runtimeClosedCaptionContainer.SetActive(false);
        }

        private void RebuildClosedCaptionDisplay()
        {
            if (runtimeClosedCaptionText == null || runtimeClosedCaptionContainer == null) return;
            float now = Time.unscaledTime;
            closedCaptionBuilder.Clear();
            int count = 0;
            for (int i = 0; i < MaxClosedCaptionSlots; i++)
            {
                if (closedCaptionSlots[i].ExpireUnscaledTime > now && !string.IsNullOrEmpty(closedCaptionSlots[i].Text))
                {
                    if (count > 0) closedCaptionBuilder.Append('\n');
                    closedCaptionBuilder.Append(closedCaptionSlots[i].Text);
                    count++;
                }
            }

            activeClosedCaptionCount = count;
            if (count == 0)
            {
                runtimeClosedCaptionContainer.SetActive(false);
                if (runtimeClosedCaptionGroup != null) runtimeClosedCaptionGroup.alpha = 0.0f;
                return;
            }

            runtimeClosedCaptionText.text = closedCaptionBuilder.ToString();
            if (!runtimeClosedCaptionContainer.activeSelf)
            {
                runtimeClosedCaptionContainer.SetActive(true);
            }
            if (runtimeClosedCaptionGroup != null)
            {
                runtimeClosedCaptionGroup.alpha = 1.0f;
            }
        }

        private void UpdateClosedCaptions()
        {
            if (activeClosedCaptionCount == 0) return;
            if (!ScotomaUserSettings.ClosedCaptionsEnabled)
            {
                ClearClosedCaptions();
                return;
            }

            bool overlayBlocking = PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen || InventoryUI.IsOpen;
            if (runtimeClosedCaptionContainer != null && runtimeClosedCaptionContainer.activeSelf == overlayBlocking)
            {
                runtimeClosedCaptionContainer.SetActive(!overlayBlocking);
            }
            if (overlayBlocking) return;

            float now = Time.unscaledTime;
            bool dirty = false;
            for (int i = 0; i < MaxClosedCaptionSlots; i++)
            {
                if (!string.IsNullOrEmpty(closedCaptionSlots[i].Text) && closedCaptionSlots[i].ExpireUnscaledTime <= now)
                {
                    closedCaptionSlots[i].Text = null;
                    dirty = true;
                }
            }
            if (dirty)
            {
                RebuildClosedCaptionDisplay();
            }
        }

        private void InitializeRuntimeOnboardingGuide()
        {
            if (!Application.isPlaying || runtimeOnboardingContainer != null) return;
            if (gameObject.scene.name != "Entrance_Lobby") return;
            if (!ScotomaUserSettings.OnboardingHintsEnabled) return;

            Transform parentTransform = inGameHUD != null ? inGameHUD.transform : transform;
            runtimeOnboardingContainer = new GameObject("Runtime_Onboarding_Guide");
            runtimeOnboardingContainer.transform.SetParent(parentTransform, false);

            RectTransform rt = runtimeOnboardingContainer.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.0f, 1.0f);
            rt.anchorMax = new Vector2(0.0f, 1.0f);
            rt.pivot = new Vector2(0.0f, 1.0f);
            rt.anchoredPosition = new Vector2(36.0f, -34.0f);
            rt.sizeDelta = new Vector2(460.0f, 92.0f);

            runtimeOnboardingGroup = runtimeOnboardingContainer.AddComponent<CanvasGroup>();
            runtimeOnboardingGroup.alpha = 0.0f;
            runtimeOnboardingGroup.blocksRaycasts = false;
            runtimeOnboardingGroup.interactable = false;

            UnityEngine.UI.Image bg = runtimeOnboardingContainer.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            bg.color = new Color(0.027f, 0.031f, 0.027f, 0.70f);
            bg.raycastTarget = false;

            // 테두리 박스 대신 좌측 2px 텅스텐 수직 규칙선만 배치
            GameObject leftBar = new GameObject("OnboardingRule");
            leftBar.transform.SetParent(runtimeOnboardingContainer.transform, false);
            RectTransform barRt = leftBar.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.0f, 0.14f);
            barRt.anchorMax = new Vector2(0.0f, 0.86f);
            barRt.pivot = new Vector2(0.0f, 0.5f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(2.0f, 0.0f);
            UnityEngine.UI.Image barImg = leftBar.AddComponent<UnityEngine.UI.Image>();
            barImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            barImg.color = ScotomaUiTheme.PaleTungsten;
            barImg.raycastTarget = false;

            GameObject titleObj = new GameObject("OnboardingTitle");
            titleObj.transform.SetParent(runtimeOnboardingContainer.transform, false);
            RectTransform titleRt = titleObj.AddComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.0f, 1.0f);
            titleRt.anchorMax = new Vector2(1.0f, 1.0f);
            titleRt.pivot = new Vector2(0.5f, 1.0f);
            titleRt.offsetMin = new Vector2(18.0f, -32.0f);
            titleRt.offsetMax = new Vector2(-16.0f, -10.0f);
            runtimeOnboardingTitleText = titleObj.AddComponent<Text>();
            runtimeOnboardingTitleText.font = ScotomaUiTheme.GetTerminalFont(true);
            runtimeOnboardingTitleText.fontSize = 13;
            runtimeOnboardingTitleText.fontStyle = FontStyle.Bold;
            runtimeOnboardingTitleText.color = ScotomaUiTheme.PaleTungsten;
            runtimeOnboardingTitleText.alignment = TextAnchor.MiddleLeft;
            runtimeOnboardingTitleText.raycastTarget = false;

            GameObject bodyObj = new GameObject("OnboardingBody");
            bodyObj.transform.SetParent(runtimeOnboardingContainer.transform, false);
            RectTransform bodyRt = bodyObj.AddComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0.0f, 0.0f);
            bodyRt.anchorMax = new Vector2(1.0f, 1.0f);
            bodyRt.offsetMin = new Vector2(18.0f, 10.0f);
            bodyRt.offsetMax = new Vector2(-16.0f, -34.0f);
            runtimeOnboardingBodyText = bodyObj.AddComponent<Text>();
            runtimeOnboardingBodyText.font = ScotomaUiTheme.GetTerminalFont(false);
            runtimeOnboardingBodyText.fontSize = 16;
            runtimeOnboardingBodyText.fontStyle = FontStyle.Normal;
            runtimeOnboardingBodyText.color = ScotomaUiTheme.BoneIvory;
            runtimeOnboardingBodyText.alignment = TextAnchor.MiddleLeft;
            runtimeOnboardingBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            runtimeOnboardingBodyText.raycastTarget = false;

            onboardingStartPos = player != null ? player.transform.position : Vector3.zero;
            onboardingStepIndex = 0;
            onboardingStepElapsed = 0.0f;
            RefreshOnboardingStepText();
        }

        private void RefreshOnboardingStepText()
        {
            if (runtimeOnboardingTitleText == null || runtimeOnboardingBodyText == null) return;
            string sprintKey = ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Sprint);
            string flashKey = ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Flashlight);
            string interactKey = ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Interact);
            string crouchKey = ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Crouch);
            string invKey = ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Inventory);
            bool isEn = ScotomaLocalization.CurrentLanguage == ScotomaLanguage.English;

            switch (onboardingStepIndex)
            {
                case 0:
                    runtimeOnboardingTitleText.text = isEn ? "CONTROL GUIDE  (1/4)  —  MOVE · LOOK" : "조작 가이드  (1/4)  —  이동 · 시점";
                    runtimeOnboardingBodyText.text = isEn
                        ? $"Move [WASD]  ·  Sprint [{sprintKey}]  ·  Look [Mouse]"
                        : $"이동 [WASD]  ·  달리기 [{sprintKey}]  ·  시점 [마우스]";
                    break;
                case 1:
                    runtimeOnboardingTitleText.text = isEn ? "CONTROL GUIDE  (2/4)  —  FLASHLIGHT" : "조작 가이드  (2/4)  —  전술 손전등";
                    runtimeOnboardingBodyText.text = isEn
                        ? $"Toggle tactical flashlight in dark zones  [{flashKey}]"
                        : $"어두운 구역에서 손전등 켜기/끄기  [{flashKey}]";
                    break;
                case 2:
                    runtimeOnboardingTitleText.text = isEn ? "CONTROL GUIDE  (3/4)  —  INTERACT" : "조작 가이드  (3/4)  —  탐색 · 상호작용";
                    runtimeOnboardingBodyText.text = isEn
                        ? $"Aim at clues · keys · terminals and press  [{interactKey}]"
                        : $"단서 서류 · 열쇠 · 단말기 조준 후  [{interactKey}]";
                    break;
                case 3:
                    runtimeOnboardingTitleText.text = isEn ? "CONTROL GUIDE  (4/4)  —  STEALTH · INVENTORY" : "조작 가이드  (4/4)  —  은신 · 인벤토리";
                    runtimeOnboardingBodyText.text = isEn
                        ? $"Crouch [{crouchKey}]  ·  Inventory [{invKey}]  ·  Pause [ESC]"
                        : $"웅크리기 [{crouchKey}]  ·  인벤토리 [{invKey}]  ·  일시정지 [ESC]";
                    break;
            }
        }

        private void UpdateOnboardingGuide()
        {
            if (runtimeOnboardingContainer == null || runtimeOnboardingGroup == null) return;
            if (onboardingCompletedForSession || !ScotomaUserSettings.OnboardingHintsEnabled || onboardingStepIndex < 0 || onboardingStepIndex >= 4)
            {
                if (runtimeOnboardingContainer.activeSelf)
                {
                    runtimeOnboardingGroup.alpha = Mathf.MoveTowards(runtimeOnboardingGroup.alpha, 0.0f, Time.unscaledDeltaTime * 3.0f);
                    if (runtimeOnboardingGroup.alpha <= 0.01f)
                    {
                        runtimeOnboardingContainer.SetActive(false);
                    }
                }
                return;
            }

            bool overlayBlocking = PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen || InventoryUI.IsOpen;
            if (overlayBlocking)
            {
                if (runtimeOnboardingContainer.activeSelf) runtimeOnboardingContainer.SetActive(false);
                return;
            }
            if (!runtimeOnboardingContainer.activeSelf) runtimeOnboardingContainer.SetActive(true);

            if (runtimeOnboardingGroup.alpha < 0.999f)
            {
                runtimeOnboardingGroup.alpha = Mathf.MoveTowards(runtimeOnboardingGroup.alpha, 1.0f, Time.unscaledDeltaTime * 3.5f);
            }
            onboardingStepElapsed += Time.deltaTime;

            bool advance = false;
            switch (onboardingStepIndex)
            {
                case 0:
                    if (player != null && (player.transform.position - onboardingStartPos).sqrMagnitude >= 2.25f) advance = true;
                    else if (onboardingStepElapsed >= 12.0f) advance = true;
                    break;
                case 1:
                    if (ScotomaInput.FlashlightPressedThisFrame() || onboardingStepElapsed >= 12.0f) advance = true;
                    break;
                case 2:
                    if (ScotomaInput.InteractPressedThisFrame() || (DocumentReaderUI.Instance != null && DocumentReaderUI.Instance.ReadDocumentCount > 0) || onboardingStepElapsed >= 14.0f) advance = true;
                    break;
                case 3:
                    if (ScotomaInput.CrouchHeld() || onboardingStepElapsed >= 12.0f) advance = true;
                    break;
            }

            if (advance)
            {
                onboardingStepIndex++;
                onboardingStepElapsed = 0.0f;
                if (onboardingStepIndex >= 4)
                {
                    onboardingCompletedForSession = true;
                }
                else
                {
                    RefreshOnboardingStepText();
                }
            }
        }

        #endregion

        /// <summary>
        /// 화면 하단 중앙에 시네마틱 독백 자막을 큐(Queue) 순차 재생으로 출력합니다.
        /// 글자 수에 비례해 충분한 판독 유지 시간을 자동 보장하며, interruptCurrent=true 시 긴급 자막을 즉시 전환합니다.
        /// </summary>
        public void ShowMonologue(string line, float holdDuration = 4.8f, bool interruptCurrent = false)
        {
            if (string.IsNullOrEmpty(line)) return;

            if (runtimeMonologueText == null)
            {
                InitializeRuntimeMonologueSubtitle();
            }
            if (runtimeMonologueText == null || runtimeMonologueGroup == null || runtimeMonologueContainer == null) return;

            float autoReadingDuration = Mathf.Clamp(2.8f + line.Length * 0.078f, 4.0f, 8.2f);
            float resolvedDuration = Mathf.Max(holdDuration, autoReadingDuration);

            if (interruptCurrent)
            {
                monologueQueue.Clear();
                lastQueuedMonologueLine = string.Empty;
                StartMonologueEntry(line, resolvedDuration);
                return;
            }

            // 동일 문구 연속 중복 방지
            if (monologueActive && string.Equals(currentMonologueLine, line, System.StringComparison.Ordinal))
            {
                return;
            }
            if (monologueQueue.Count > 0 && string.Equals(lastQueuedMonologueLine, line, System.StringComparison.Ordinal))
            {
                return;
            }

            if (!monologueActive)
            {
                StartMonologueEntry(line, resolvedDuration);
                return;
            }

            while (monologueQueue.Count >= MaxQueuedMonologues)
            {
                monologueQueue.Dequeue();
            }
            monologueQueue.Enqueue(new MonologueEntry { Line = line, HoldDuration = resolvedDuration });
            lastQueuedMonologueLine = line;
        }

        private void StartMonologueEntry(string line, float holdDuration)
        {
            currentMonologueLine = line;
            runtimeMonologueText.text = line;
            runtimeMonologueContainer.SetActive(true);
            runtimeMonologueGroup.alpha = 0.0f;
            monologueHoldDuration = Mathf.Max(2.0f, holdDuration);
            monologueElapsed = 0.0f;
            monologueActive = true;
        }

        /// <summary>
        /// 출력 중이거나 대기 중인 모든 독백 자막을 즉시 숨깁니다.
        /// </summary>
        public void ClearMonologue()
        {
            monologueActive = false;
            monologueElapsed = 0.0f;
            currentMonologueLine = string.Empty;
            lastQueuedMonologueLine = string.Empty;
            monologueQueue.Clear();
            if (runtimeMonologueGroup != null)
            {
                runtimeMonologueGroup.alpha = 0.0f;
            }
            if (runtimeMonologueContainer != null && runtimeMonologueContainer.activeSelf)
            {
                runtimeMonologueContainer.SetActive(false);
            }
        }

        private void UpdateMonologueFade()
        {
            if (!monologueActive || runtimeMonologueGroup == null || runtimeMonologueContainer == null) return;

            // 일시정지·문서 열람·분전반 퍼즐 중에는 자막을 숨기고 타이머를 일시 정지해 닫은 뒤 이어서 읽을 수 있게 보존
            bool overlayBlocking = PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen || InventoryUI.IsOpen;
            if (overlayBlocking)
            {
                if (runtimeMonologueContainer.activeSelf)
                {
                    runtimeMonologueContainer.SetActive(false);
                }
                return;
            }
            if (!runtimeMonologueContainer.activeSelf)
            {
                runtimeMonologueContainer.SetActive(true);
            }

            monologueElapsed += Time.deltaTime;
            float fadeOutStart = MonologueFadeInSeconds + monologueHoldDuration;
            float totalDuration = fadeOutStart + MonologueFadeOutSeconds;

            if (monologueElapsed < MonologueFadeInSeconds)
            {
                runtimeMonologueGroup.alpha = Mathf.Clamp01(monologueElapsed / MonologueFadeInSeconds);
            }
            else if (monologueElapsed < fadeOutStart)
            {
                if (runtimeMonologueGroup.alpha < 0.999f)
                {
                    runtimeMonologueGroup.alpha = 1.0f;
                }
            }
            else if (monologueElapsed < totalDuration)
            {
                float t = (monologueElapsed - fadeOutStart) / MonologueFadeOutSeconds;
                runtimeMonologueGroup.alpha = 1.0f - Mathf.Clamp01(t);
            }
            else if (monologueQueue.Count > 0)
            {
                MonologueEntry next = monologueQueue.Dequeue();
                if (monologueQueue.Count == 0)
                {
                    lastQueuedMonologueLine = string.Empty;
                }
                StartMonologueEntry(next.Line, next.HoldDuration);
            }
            else
            {
                ClearMonologue();
            }
        }

        private static Sprite CreateInteractionRingSprite(int resolution)
        {
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                name = "Runtime_Interaction_Segments",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[resolution * resolution];
            float center = (resolution - 1) * 0.5f;
            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float radiusError = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 0.72f);
                    float angle = Mathf.Abs(Mathf.DeltaAngle(0.0f, Mathf.Repeat(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 45.0f, 90.0f) - 45.0f));
                    float arc = 1.0f - Mathf.SmoothStep(0.0f, 1.0f, Mathf.InverseLerp(13.0f, 17.0f, angle));
                    float line = (1.0f - Mathf.SmoothStep(0.0f, 1.0f, Mathf.InverseLerp(0.035f, 0.075f, radiusError))) * arc;
                    float halo = (1.0f - Mathf.SmoothStep(0.0f, 1.0f, Mathf.InverseLerp(0.075f, 0.12f, radiusError))) * arc * 0.45f;
                    byte rgb = (byte)Mathf.RoundToInt(Mathf.Lerp(16.0f, 255.0f, line));
                    pixels[y * resolution + x] = new Color32(rgb, rgb, rgb, (byte)Mathf.RoundToInt(Mathf.Max(line, halo) * 255.0f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, resolution, resolution), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateProceduralCircleSprite(int resolution, float innerRadiusRatio, float outerRadiusRatio, bool addContrastHalo)
        {
            Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                name = "Runtime_Reticle_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[resolution * resolution];
            float center = (resolution - 1) * 0.5f;
            float maxRadius = resolution * 0.5f;
            float feather = 0.06f;
            float haloOuter = Mathf.Min(0.98f, outerRadiusRatio + 0.16f);
            float haloInner = innerRadiusRatio > 0.001f ? Mathf.Max(0.0f, innerRadiusRatio - 0.10f) : 0.0f;

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float dx = (x - center) / maxRadius;
                    float dy = (y - center) / maxRadius;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    float coreOuter = 1.0f - Mathf.Clamp01((dist - (outerRadiusRatio - feather)) / feather);
                    float coreInner = innerRadiusRatio > 0.001f
                        ? Mathf.Clamp01((dist - innerRadiusRatio) / feather)
                        : 1.0f;
                    float coreAlpha = Mathf.Clamp01(coreOuter * coreInner);

                    if (!addContrastHalo)
                    {
                        byte a = (byte)Mathf.RoundToInt(coreAlpha * 255.0f);
                        pixels[y * resolution + x] = new Color32(255, 255, 255, a);
                        continue;
                    }

                    // 어두운 대비 외곽 링(Halo): 밝은 조명/타일 바닥 위에서도 조준점이 선명하게 보이도록 보강
                    float haloOuterMask = 1.0f - Mathf.Clamp01((dist - (haloOuter - feather)) / feather);
                    float haloInnerMask = haloInner > 0.001f
                        ? Mathf.Clamp01((dist - haloInner) / feather)
                        : 1.0f;
                    float haloAlpha = Mathf.Clamp01(haloOuterMask * haloInnerMask) * 0.55f;

                    float finalAlpha = Mathf.Max(coreAlpha, haloAlpha);
                    byte rgb = (byte)Mathf.RoundToInt(Mathf.Lerp(20.0f, 255.0f, coreAlpha));
                    byte finalA = (byte)Mathf.RoundToInt(finalAlpha * 255.0f);
                    pixels[y * resolution + x] = new Color32(rgb, rgb, rgb, finalA);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, resolution, resolution), new Vector2(0.5f, 0.5f), 100.0f);
            return sprite;
        }

        /// <summary>
        /// 플레이어 시선에 걸린 상호작용 대상(IInteractable 또는 로비·지하실 퍼즐 설비)을 감지하여
        /// 중앙 조준점의 크기, 외곽 링 확장, 색상(가능: 청록/아이보리, 잠김: 주황/적색)을 실시간으로 갱신합니다.
        /// </summary>
        private void UpdateAdaptiveCenterReticle()
        {
            if (crosshairDot == null) return;

            UpdateReticleScreenScaleIfNeeded();

            bool showReticle = Cursor.lockState == CursorLockMode.Locked &&
                               !(FloorScenarioController.Instance != null && FloorScenarioController.Instance.IsCaptureFramingActive) &&
                               !DocumentReaderUI.IsReading &&
                               !PauseAndOptionsUI.IsOpen &&
                               !BreakerPuzzleUI.IsOpen &&
                               !InventoryUI.IsOpen;
            if (crosshairDot.gameObject.activeSelf != showReticle)
            {
                crosshairDot.gameObject.SetActive(showReticle);
            }
            if (reticleOuterRing != null && reticleOuterRing.gameObject.activeSelf != showReticle)
            {
                reticleOuterRing.gameObject.SetActive(showReticle);
            }
            if (!showReticle) return;

            currentReticleState = EvaluateCurrentReticleState();

            float holdRatio = (playerInteractor != null && playerInteractor.IsHolding) ? playerInteractor.HoldProgress : 0.0f;
            Color targetDotColor = idleReticleColor;
            Color targetRingColor = availableReticleColor;
            float scaledIdleDot = idleDotSize * aspectReticleScale;
            float scaledActiveDot = activeDotSize * aspectReticleScale;
            float targetDotDiameter = scaledIdleDot;
            float targetRingScale = 0.72f;
            float targetRingOpacity = 0.0f;

            switch (currentReticleState)
            {
                case ReticleState.InteractableAvailable:
                    targetDotColor = availableReticleColor;
                    targetRingColor = availableReticleColor;
                    targetDotDiameter = scaledActiveDot;
                    // 홀드 중에는 외곽 링이 중심점으로 수축하며 게이지 역할을 대신함
                    targetRingScale = holdRatio > 0.01f
                        ? Mathf.Lerp(1.0f, 0.55f, holdRatio)
                        : 1.0f;
                    targetRingOpacity = availableReticleColor.a;
                    break;

                case ReticleState.InteractableLocked:
                    targetDotColor = lockedReticleColor;
                    targetRingColor = lockedReticleColor;
                    targetDotDiameter = scaledActiveDot * 0.92f;
                    targetRingScale = 0.84f;
                    targetRingOpacity = lockedReticleColor.a * 0.88f;
                    break;

                default:
                    targetDotColor = idleReticleColor;
                    targetDotColor.a = CalculateDistanceProportionalIdleAlpha();
                    targetDotDiameter = scaledIdleDot;
                    targetRingScale = 0.72f;
                    targetRingOpacity = 0.0f;
                    break;
            }

            float dt = Time.unscaledDeltaTime * reticleTransitionSpeed;
            Color currentDotColor = crosshairDot.color;
            Color nextDotColor = Color.Lerp(currentDotColor, targetDotColor, dt);
            if (Mathf.Abs(nextDotColor.r - currentDotColor.r) > 0.002f ||
                Mathf.Abs(nextDotColor.g - currentDotColor.g) > 0.002f ||
                Mathf.Abs(nextDotColor.b - currentDotColor.b) > 0.002f ||
                Mathf.Abs(nextDotColor.a - currentDotColor.a) > 0.002f)
            {
                crosshairDot.color = nextDotColor;
            }

            if (dotRectTransform != null)
            {
                float nextSize = Mathf.Lerp(currentDotDiameter, targetDotDiameter, dt);
                if (Mathf.Abs(nextSize - currentDotDiameter) > 0.01f)
                {
                    currentDotDiameter = nextSize;
                    dotRectTransform.sizeDelta = new Vector2(currentDotDiameter, currentDotDiameter);
                }
            }

            if (reticleOuterRing != null && ringRectTransform != null)
            {
                float nextScale = Mathf.Lerp(currentRingScale, targetRingScale, dt);
                float nextAlpha = Mathf.Lerp(currentRingAlpha, targetRingOpacity, dt);

                if (Mathf.Abs(nextScale - currentRingScale) > 0.001f)
                {
                    currentRingScale = nextScale;
                    ringRectTransform.localScale = new Vector3(currentRingScale, currentRingScale, 1.0f);
                }

                targetRingColor.a = nextAlpha;
                Color curRingColor = reticleOuterRing.color;
                if (Mathf.Abs(nextAlpha - currentRingAlpha) > 0.002f ||
                    Mathf.Abs(targetRingColor.r - curRingColor.r) > 0.002f ||
                    Mathf.Abs(targetRingColor.g - curRingColor.g) > 0.002f ||
                    Mathf.Abs(targetRingColor.b - curRingColor.b) > 0.002f)
                {
                    currentRingAlpha = nextAlpha;
                    reticleOuterRing.color = targetRingColor;
                }
            }
        }

        private ReticleState EvaluateCurrentReticleState()
        {
            ResolveActiveInteractionCue(out ReticleState state, out _, out _);
            return state;
        }

        /// <summary>
        /// 조준점 상태와 1줄 컨텍스트 프롬프트를 단일 경로로 판정하여 색상·문구 불일치와 프롬프트 누락을 차단합니다.
        /// 동일 프레임 내 중복 호출을 캐시하여 불필요한 물리·시선 판정을 제거합니다.
        /// </summary>
        private void ResolveActiveInteractionCue(out ReticleState state, out string prompt, out bool available)
        {
            int frame = Time.frameCount;
            if (cachedCueFrame == frame)
            {
                state = cachedCueState;
                prompt = cachedCuePrompt;
                available = cachedCueAvailable;
                return;
            }

            state = ReticleState.Idle;
            prompt = string.Empty;
            available = false;

            // 1. PlayerInteractor의 Raycast 기반 IInteractable (Keycard, ClueDocument, 주사기, 괴물, 비상계단 문, 옥상 헬기)
            if (playerInteractor != null && playerInteractor.CurrentTarget != null)
            {
                IInteractable target = playerInteractor.CurrentTarget;
                prompt = target.GetInteractPrompt();
                available = target.CanInteract();
                if (available || !string.IsNullOrEmpty(prompt))
                {
                    state = available ? ReticleState.InteractableAvailable : ReticleState.InteractableLocked;
                }
            }
            else
            {
                // 2. 로비 및 지하 발전기실 설비 (지하실 철문, 주분전반, 발전기, 게이트, 승강기, 정문, 사다리, 환풍구)
                Camera cam = ResolveCachedCamera();
                if (cam != null)
                {
                    if (LobbyPowerAndPuzzleController.Instance != null &&
                        LobbyPowerAndPuzzleController.Instance.TryGetActiveLookPrompt(cam, out prompt, out available))
                    {
                        state = available ? ReticleState.InteractableAvailable : ReticleState.InteractableLocked;
                    }
                    // 3. 2F~4F 승강기 호출 버튼 및 객실 출발 등 층 설비 조준 확인
                    else if (FloorScenarioController.Instance != null &&
                        FloorScenarioController.Instance.TryGetActiveLookPrompt(cam, out prompt, out available))
                    {
                        state = available ? ReticleState.InteractableAvailable : ReticleState.InteractableLocked;
                    }
                }
            }

            cachedCueFrame = frame;
            cachedCueState = state;
            cachedCuePrompt = prompt;
            cachedCueAvailable = available;
        }

        /// <summary>
        /// 아이디어 C (거리 비례 투명도): PlayerInteractor의 단일 Raycast 결과를 재사용해 중복 Raycast 없이
        /// 허공/먼 벽(>2.5m)은 16%(idleFarAlpha), 2.5m 이내 근접 시 38%(idleNearAlpha)까지 부드럽게 보간합니다.
        /// </summary>
        private float CalculateDistanceProportionalIdleAlpha()
        {
            if (proximityFadeDistance <= 0.1f)
            {
                return idleFarAlpha;
            }

            // PlayerInteractor의 단일 전방 Raycast 결과를 그대로 재사용 (중복 Physics.Raycast 제거)
            if (playerInteractor != null)
            {
                if (!playerInteractor.HasForwardSurfaceHit || playerInteractor.ForwardSurfaceDistance > proximityFadeDistance)
                {
                    return idleFarAlpha;
                }

                float proximityRatio = 1.0f - Mathf.Clamp01(playerInteractor.ForwardSurfaceDistance / proximityFadeDistance);
                float smoothProximity = proximityRatio * proximityRatio * (3.0f - 2.0f * proximityRatio);
                return Mathf.Lerp(idleFarAlpha, idleNearAlpha, smoothProximity);
            }

            Camera cam = ResolveCachedCamera();
            if (cam == null)
            {
                return idleFarAlpha;
            }

            Transform camTransform = cam.transform;
            Vector3 rayOrigin = camTransform.position + camTransform.forward * 0.15f;
            float maxCheckDist = Mathf.Max(0.1f, proximityFadeDistance - 0.15f);

            if (Physics.Raycast(rayOrigin, camTransform.forward, out RaycastHit hit, maxCheckDist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (player == null || (hit.transform != player.transform && !hit.transform.IsChildOf(player.transform)))
                {
                    float hitDist = hit.distance + 0.15f;
                    float proximityRatio = 1.0f - Mathf.Clamp01(hitDist / proximityFadeDistance);
                    float smoothProximity = proximityRatio * proximityRatio * (3.0f - 2.0f * proximityRatio);
                    return Mathf.Lerp(idleFarAlpha, idleNearAlpha, smoothProximity);
                }
            }

            return idleFarAlpha;
        }

        /// <summary>
        /// 상호작용 프롬프트 및 홀드 진행 바 갱신 (GC 최소화)
        /// </summary>
        private void UpdateInteractionUI()
        {
            if (playerInteractor == null) return;

            IInteractable target = playerInteractor.CurrentTarget;
            if (target != null)
            {
                if (interactPromptText != null)
                {
                    if (!interactPromptText.gameObject.activeSelf)
                    {
                        interactPromptText.gameObject.SetActive(true);
                    }

                    string prompt = target.GetInteractPrompt();
                    if (!ReferenceEquals(lastInteractPrompt, prompt))
                    {
                        lastInteractPrompt = prompt;
                        interactPromptText.text = prompt;
                    }

                    interactPromptText.color = target.CanInteract() ? normalStrainColor : mediumStrainColor;
                }

                if (interactProgressSlider != null && !useImmersiveNoHud)
                {
                    bool showSlider = playerInteractor.IsHolding && target.CanInteract();
                    if (interactProgressSlider.gameObject.activeSelf != showSlider)
                    {
                        interactProgressSlider.gameObject.SetActive(showSlider);
                    }

                    if (showSlider)
                    {
                        interactProgressSlider.value = playerInteractor.HoldProgress;
                    }
                }
            }
            else
            {
                if (interactPromptText != null && interactPromptText.gameObject.activeSelf)
                {
                    interactPromptText.gameObject.SetActive(false);
                    lastInteractPrompt = null;
                }

                if (interactProgressSlider != null && interactProgressSlider.gameObject.activeSelf)
                {
                    interactProgressSlider.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateEyeStrainUI()
        {
            if (eyeStrainSlider == null) return;

            float strain = player.EyeStrain;
            float maxStrain = player.MaxEyeStrain;
            float normalized = Mathf.Clamp01(strain / maxStrain);

            eyeStrainSlider.value = normalized;

            if (eyeStrainFill != null)
            {
                if (normalized < 0.6f)
                {
                    eyeStrainFill.color = normalStrainColor;
                }
                else if (normalized < 0.85f)
                {
                    eyeStrainFill.color = mediumStrainColor;
                }
                else
                {
                    float pingPong = Mathf.PingPong(Time.time * 6.0f, 1.0f);
                    eyeStrainFill.color = Color.Lerp(mediumStrainColor, highStrainColor, pingPong);
                }
            }

            int currentIntStrain = Mathf.RoundToInt(strain);
            if (currentIntStrain != lastDisplayedStrain)
            {
                lastDisplayedStrain = currentIntStrain;
                if (eyeStrainText != null)
                {
                    eyeStrainText.text = lastDisplayedStrain >= 80
                        ? $"EYE STRAIN: {lastDisplayedStrain}% [SPACE: 능동 깜빡임 요망!]"
                        : $"EYE STRAIN: {lastDisplayedStrain}%";
                }
            }
        }

        private void UpdateGazeStateUI()
        {
            if (gazeStateText == null || player.GazeDetector == null) return;

            GazeState currentState = player.GazeDetector.CurrentState;
            bool isOccluded = player.GazeDetector.IsOccluded;
            bool isForcedStagger = player.IsForcedBlinking || player.PostBlinkStaggerRemaining > 0.0f;
            bool isActiveBlink = player.IsBlinking && !player.IsForcedBlinking;

            if (currentState != lastGazeState || isOccluded != lastOccludedState ||
                isForcedStagger != lastForcedStaggerState || isActiveBlink != lastActiveBlinkState)
            {
                lastGazeState = currentState;
                lastOccludedState = isOccluded;
                lastForcedStaggerState = isForcedStagger;
                lastActiveBlinkState = isActiveBlink;

                if (isForcedStagger)
                {
                    gazeStateText.text = GazeForcedBlinkStr;
                    gazeStateText.color = highStrainColor;
                    return;
                }

                if (isActiveBlink)
                {
                    gazeStateText.text = GazeActiveBlinkStr;
                    gazeStateText.color = normalStrainColor;
                    return;
                }

                switch (currentState)
                {
                    case GazeState.Focus:
                        gazeStateText.text = GazeFocusStr;
                        gazeStateText.color = highStrainColor;
                        break;
                    case GazeState.Peripheral:
                        gazeStateText.text = GazePeripheralStr;
                        gazeStateText.color = mediumStrainColor;
                        break;
                    case GazeState.Lost:
                        gazeStateText.text = isOccluded ? GazeOccludedStr : GazeLostStr;
                        gazeStateText.color = highStrainColor;
                        break;
                }
            }
        }

        private void UpdateEdgeIndicators()
        {
            if (player.GazeDetector == null) return;
            if (leftEdgeIndicator == null && rightEdgeIndicator == null) return;

            GazeState state = player.GazeDetector.CurrentState;
            float crossY = player.GazeDetector.CrossY;
            float strainRatio = player.MaxEyeStrain > 0.0f ? Mathf.Clamp01(player.EyeStrain / player.MaxEyeStrain) : 0.0f;

            Color targetLeftColor = highStrainColor;
            Color targetRightColor = highStrainColor;
            float leftAlpha = 0.0f;
            float rightAlpha = 0.0f;

            if (player.IsForcedBlinking || player.PostBlinkStaggerRemaining > 0.0f)
            {
                float staggerPulse = 0.45f + Mathf.PingPong(Time.time * 10.0f, 0.25f);
                leftAlpha = staggerPulse;
                rightAlpha = staggerPulse;
            }
            else if (state == GazeState.Focus)
            {
                float pulse = 0.42f + Mathf.PingPong(Time.time * 8.0f, 0.25f);
                leftAlpha = pulse;
                rightAlpha = pulse;
            }
            else if (state == GazeState.Peripheral)
            {
                Color edgeColor = Color.Lerp(mediumStrainColor, highStrainColor, strainRatio);
                float intensity = Mathf.Clamp(0.25f + strainRatio * 0.35f, 0.25f, 0.60f);

                if (crossY < 0.0f)
                {
                    targetLeftColor = edgeColor;
                    leftAlpha = intensity;
                }
                else
                {
                    targetRightColor = edgeColor;
                    rightAlpha = intensity;
                }
            }
            else
            {
                float lostPulse = 0.14f + Mathf.PingPong(Time.time * 5.0f, 0.14f);
                if (crossY < 0.0f)
                {
                    leftAlpha = lostPulse;
                }
                else
                {
                    rightAlpha = lostPulse;
                }
            }

            if (leftEdgeIndicator != null)
            {
                targetLeftColor.a = leftAlpha;
                leftEdgeIndicator.color = targetLeftColor;
            }

            if (rightEdgeIndicator != null)
            {
                targetRightColor.a = rightAlpha;
                rightEdgeIndicator.color = targetRightColor;
            }
        }

        private void InitializeRuntimeSpeedrunTimer()
        {
            if (!Application.isPlaying || runtimeSpeedrunContainer != null) return;

            Transform parentTransform = inGameHUD != null ? inGameHUD.transform : transform;
            runtimeSpeedrunContainer = new GameObject("Runtime_Speedrun_Timer");
            runtimeSpeedrunContainer.transform.SetParent(parentTransform, false);

            RectTransform rt = runtimeSpeedrunContainer.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1.0f, 1.0f);
            rt.anchorMax = new Vector2(1.0f, 1.0f);
            rt.pivot = new Vector2(1.0f, 1.0f);
            rt.anchoredPosition = new Vector2(-24.0f, -22.0f);
            rt.sizeDelta = new Vector2(196.0f, 36.0f);

            UnityEngine.UI.Image bg = runtimeSpeedrunContainer.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            bg.color = new Color(0.027f, 0.031f, 0.027f, 0.58f);
            bg.raycastTarget = false;

            GameObject srRule = new GameObject("SpeedrunRule");
            srRule.transform.SetParent(runtimeSpeedrunContainer.transform, false);
            RectTransform srRuleRt = srRule.AddComponent<RectTransform>();
            srRuleRt.anchorMin = new Vector2(0.0f, 0.0f);
            srRuleRt.anchorMax = new Vector2(1.0f, 0.0f);
            srRuleRt.pivot = new Vector2(0.5f, 0.0f);
            srRuleRt.anchoredPosition = Vector2.zero;
            srRuleRt.sizeDelta = new Vector2(0.0f, 1.0f);
            UnityEngine.UI.Image srRuleImg = srRule.AddComponent<UnityEngine.UI.Image>();
            srRuleImg.sprite = ScotomaUiTheme.GetWhitePixelSprite();
            srRuleImg.color = ScotomaUiTheme.HairlineRuleStrong;
            srRuleImg.raycastTarget = false;

            GameObject txtObj = new GameObject("SpeedrunTimer_Text");
            txtObj.transform.SetParent(runtimeSpeedrunContainer.transform, false);
            RectTransform trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(10.0f, 2.0f);
            trt.offsetMax = new Vector2(-10.0f, -2.0f);

            runtimeSpeedrunText = txtObj.AddComponent<Text>();
            runtimeSpeedrunText.font = ScotomaUiTheme.GetTerminalFont(false);
            runtimeSpeedrunText.fontSize = 17;
            runtimeSpeedrunText.fontStyle = FontStyle.Normal;
            runtimeSpeedrunText.color = ScotomaUiTheme.PaleTungsten;
            runtimeSpeedrunText.alignment = TextAnchor.MiddleRight;
            runtimeSpeedrunText.raycastTarget = false;
            runtimeSpeedrunText.text = "TIME  00:00";

            runtimeSpeedrunContainer.SetActive(ScotomaUserSettings.ShowSpeedrunTimer);
        }

        private void UpdateSpeedrunTimer()
        {
            if (runtimeSpeedrunContainer == null || runtimeSpeedrunText == null) return;

            bool shouldShow = ScotomaUserSettings.ShowSpeedrunTimer &&
                              !PauseAndOptionsUI.IsOpen &&
                              !DocumentReaderUI.IsReading &&
                              !InventoryUI.IsOpen;
            if (runtimeSpeedrunContainer.activeSelf != shouldShow)
            {
                runtimeSpeedrunContainer.SetActive(shouldShow);
            }
            if (!shouldShow) return;

            float elapsed = FloorTransitionManager.Instance != null
                ? FloorTransitionManager.Instance.RunElapsedSeconds
                : Time.timeSinceLevelLoad;
            int wholeSec = Mathf.Max(0, Mathf.FloorToInt(elapsed));
            if (wholeSec == lastSpeedrunWholeSecond) return;

            lastSpeedrunWholeSecond = wholeSec;
            int mins = wholeSec / 60;
            int secs = wholeSec % 60;
            speedrunBuilder.Length = 0;
            speedrunBuilder.Append("TIME  ");
            if (mins < 10) speedrunBuilder.Append('0');
            speedrunBuilder.Append(mins);
            speedrunBuilder.Append(':');
            if (secs < 10) speedrunBuilder.Append('0');
            speedrunBuilder.Append(secs);
            runtimeSpeedrunText.text = speedrunBuilder.ToString();
        }

        public void OnClickStart()
        {
            PauseAndOptionsUI.Instance?.ResumeGame();
        }

        public void OnClickRestart()
        {
            FloorScenarioController.Instance?.RestartCurrentFloorCheckpoint();
        }

        public void OnClickResume()
        {
            PauseAndOptionsUI.Instance?.ResumeGame();
        }
    }
}
