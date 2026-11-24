using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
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
        [SerializeField] private Color idleReticleColor = new Color(0.90f, 0.94f, 0.96f, 0.34f);
        [SerializeField] private Color availableReticleColor = new Color(0.55f, 0.96f, 0.88f, 0.92f);
        [SerializeField] private Color lockedReticleColor = new Color(1.0f, 0.40f, 0.18f, 0.88f);
        [SerializeField] private float idleDotSize = 12.0f;            // 1080p 기준 평상시 조준점 지름 (화면 높이 약 1.1%)
        [SerializeField] private float activeDotSize = 16.0f;          // 1080p 기준 상호작용 조준 시 지름 (화면 높이 약 1.5%)
        [SerializeField] private float outerRingSize = 44.0f;          // 1080p 기준 상호작용 외곽 링 지름 (화면 높이 약 4.1%)
        [SerializeField] private float reticleTransitionSpeed = 12.0f;
        [SerializeField] private float idleFarAlpha = 0.28f;           // 허공이나 먼 벽(>2.5m) 주시 시 은은한 투명도 (28%)
        [SerializeField] private float idleNearAlpha = 0.62f;          // 벽이나 사물 2.5m 이내 근접 시 또렷하게 떠오르는 투명도 (62%)
        [SerializeField] private float proximityFadeDistance = 2.5f;   // 거리 비례 투명도 반응 시작 거리 (2.5m)
        [SerializeField] private float minIdleScreenHeightRatio = 0.012f; // 화면 세로 높이 대비 조준점 기준 비율 (1.2%)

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
        private readonly System.Collections.Generic.Queue<MonologueEntry> monologueQueue = new System.Collections.Generic.Queue<MonologueEntry>(8);
        private string currentMonologueLine = string.Empty;
        private string lastQueuedMonologueLine = string.Empty;
        private float monologueElapsed = 0.0f;
        private float monologueHoldDuration = 4.8f;
        private bool monologueActive = false;
        private const int MaxQueuedMonologues = 5;
        private const float MonologueFadeInSeconds = 0.40f;
        private const float MonologueFadeOutSeconds = 0.70f;

        public bool IsMonologueActive => monologueActive;
        public string CurrentMonologueText => currentMonologueLine;
        public int QueuedMonologueCount => monologueQueue.Count;
        public float CurrentMonologueHoldDuration => monologueHoldDuration;

        // 레거시 GC 최적화 캐시 변수
        private int lastDisplayedStrain = -1;
        private GazeState lastGazeState = (GazeState)(-1);
        private bool lastOccludedState = false;
        private bool lastForcedStaggerState = false;
        private bool lastActiveBlinkState = false;
        private int lastKeycardCount = -1;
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

            // 기존 씬에 직렬화된 너무 작은 구버전 조준점 수치(5px 등)가 로드되어도 씬 수정 없이 자동 보정
            if (idleDotSize < 10.0f) idleDotSize = 12.0f;
            if (activeDotSize < 14.0f) activeDotSize = 16.0f;
            if (outerRingSize < 36.0f) outerRingSize = 44.0f;
            if (idleFarAlpha < 0.24f) idleFarAlpha = 0.28f;
            if (idleNearAlpha < 0.50f) idleNearAlpha = 0.62f;

            cachedCanvasScaler = GetComponentInParent<CanvasScaler>();
            ResolveCachedCamera();
            UpdateReticleScreenScaleIfNeeded();
            currentDotDiameter = idleDotSize * aspectReticleScale;
            InitializeAdaptiveReticleGraphics();
            InitializeRuntimeMonologueSubtitle();
            InitializeRuntimeContextPrompt();
            ApplyImmersiveNoHudVisibility();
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

            if (runtimeMonologueFont != null)
            {
                Destroy(runtimeMonologueFont);
                runtimeMonologueFont = null;
            }
        }

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged += HandleStateChanged;
                GameManager.Instance.OnKeycardCountChanged += HandleKeycardCountChanged;
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged -= HandleStateChanged;
                GameManager.Instance.OnKeycardCountChanged -= HandleKeycardCountChanged;
            }
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                HandleStateChanged(GameManager.Instance.CurrentState);
                HandleKeycardCountChanged(GameManager.Instance.CollectedKeycards);
            }
        }

        private void Update()
        {
            if (player == null) return;

            UpdateAdaptiveCenterReticle();
            UpdateRuntimeContextPrompt();
            UpdateMonologueFade();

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
            runtimeRingSprite = CreateProceduralCircleSprite(96, 0.66f, 0.88f, true);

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
            float minReadableCanvasDot = 8.0f / Mathf.Max(0.1f, canvasScaleFactor);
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
            runtimeMonologueText.lineSpacing = 1.22f;
            runtimeMonologueText.color = new Color(0.95f, 0.96f, 0.94f, 1.0f);
            runtimeMonologueText.horizontalOverflow = HorizontalWrapMode.Wrap;
            runtimeMonologueText.verticalOverflow = VerticalWrapMode.Overflow;
            runtimeMonologueText.text = string.Empty;

            runtimeMonologueFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "맑은 고딕", "AppleGothic", "NanumGothic", "Arial" },
                26);
            if (runtimeMonologueFont != null)
            {
                runtimeMonologueText.font = runtimeMonologueFont;
            }
            else
            {
                runtimeMonologueText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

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
                    px[y * width + x] = new Color32(6, 9, 11, a);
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
            runtimeContextPromptText.font = runtimeMonologueFont != null
                ? runtimeMonologueFont
                : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            runtimeContextPromptText.text = string.Empty;

            Shadow shadow = promptObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.88f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);

            promptObj.SetActive(false);
        }

        private void UpdateRuntimeContextPrompt()
        {
            if (runtimeContextPromptText == null || runtimeContextPromptGroup == null) return;

            bool allowPrompt = Cursor.lockState == CursorLockMode.Locked &&
                               !DocumentReaderUI.IsReading &&
                               !PauseAndOptionsUI.IsOpen &&
                               !BreakerPuzzleUI.IsOpen &&
                               playerInteractor != null &&
                               playerInteractor.CurrentTarget != null;

            string prompt = string.Empty;
            bool available = false;
            if (allowPrompt)
            {
                IInteractable target = playerInteractor.CurrentTarget;
                prompt = target.GetInteractPrompt();
                available = target.CanInteract();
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
                }
                return;
            }

            if (!runtimeContextPromptText.gameObject.activeSelf)
            {
                runtimeContextPromptText.gameObject.SetActive(true);
            }

            if (!string.Equals(lastRuntimeContextPrompt, prompt, System.StringComparison.Ordinal))
            {
                lastRuntimeContextPrompt = prompt;
                runtimeContextPromptText.text = prompt;
            }

            runtimeContextPromptText.color = available ? availableReticleColor : lockedReticleColor;
            runtimeContextPromptGroup.alpha = Mathf.MoveTowards(runtimeContextPromptGroup.alpha, 1.0f, Time.unscaledDeltaTime * 14.0f);
        }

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
            bool overlayBlocking = PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen;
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
                runtimeMonologueGroup.alpha = 1.0f;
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
                               !DocumentReaderUI.IsReading &&
                               !PauseAndOptionsUI.IsOpen &&
                               !BreakerPuzzleUI.IsOpen;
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
                    float pulse = Mathf.Sin(Time.time * 6.0f) * 0.05f;
                    targetRingScale = holdRatio > 0.01f
                        ? Mathf.Lerp(1.18f, 0.55f, holdRatio)
                        : (1.05f + pulse);
                    targetRingOpacity = availableReticleColor.a;
                    break;

                case ReticleState.InteractableLocked:
                    targetDotColor = lockedReticleColor;
                    targetRingColor = lockedReticleColor;
                    targetDotDiameter = scaledActiveDot * 0.92f;
                    targetRingScale = 0.95f;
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

                if (Mathf.Abs(nextAlpha - currentRingAlpha) > 0.002f || nextAlpha > 0.002f)
                {
                    currentRingAlpha = nextAlpha;
                    targetRingColor.a = currentRingAlpha;
                    reticleOuterRing.color = targetRingColor;
                }
            }
        }

        private ReticleState EvaluateCurrentReticleState()
        {
            // 1. PlayerInteractor의 Raycast 기반 IInteractable 감지 확인 (Keycard, MonsterAI 정면 주사, BlastHatch 등)
            if (playerInteractor != null && playerInteractor.CurrentTarget != null)
            {
                return playerInteractor.CurrentTarget.CanInteract()
                    ? ReticleState.InteractableAvailable
                    : ReticleState.InteractableLocked;
            }

            // 2. 로비 및 지하 발전기실 설비(발전기, 직원 게이트 리더기, 엘리베이터 호출 버튼, 사다리, 천장 환풍구) 조준 확인
            Camera cam = ResolveCachedCamera();
            if (LobbyPowerAndPuzzleController.Instance != null && cam != null)
            {
                if (LobbyPowerAndPuzzleController.Instance.TryEvaluateLookTarget(cam, out bool isAvailable))
                {
                    return isAvailable
                        ? ReticleState.InteractableAvailable
                        : ReticleState.InteractableLocked;
                }
            }

            // 3. 3층 실험실 및 4층 병동 설비(승강기 문, 비상계단 방화문) 조준 확인
            if (FloorScenarioController.Instance != null && cam != null)
            {
                if (FloorScenarioController.Instance.TryEvaluateLookTarget(cam, out bool floorAvailable))
                {
                    return floorAvailable
                        ? ReticleState.InteractableAvailable
                        : ReticleState.InteractableLocked;
                }
            }

            return ReticleState.Idle;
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

        private void HandleKeycardCountChanged(int currentCount)
        {
            if (currentCount == lastKeycardCount) return;
            lastKeycardCount = currentCount;

            if (!useImmersiveNoHud && keycardText != null && GameManager.Instance != null)
            {
                int required = GameManager.Instance.RequiredKeycards;
                if (currentCount <= 0)
                {
                    keycardText.text = $"KEYCARDS: 0 / {required}";
                    keycardText.color = Color.white;
                }
                else if (currentCount < required)
                {
                    keycardText.text = $"KEYCARDS: {currentCount} / {required}  [괴물 각성 {currentCount}단계!]";
                    keycardText.color = mediumStrainColor;
                }
                else
                {
                    keycardText.text = $"KEYCARDS: {currentCount} / {required}  [방폭 해치 개방 가능!]";
                    keycardText.color = new Color(0.3f, 1.0f, 0.4f);
                }
            }
        }

        private void HandleStateChanged(GameState newState)
        {
            if (inGameHUD != null) inGameHUD.SetActive(newState == GameState.Playing || newState == GameState.Paused);
            if (readyPanel != null) readyPanel.SetActive(newState == GameState.Ready);
            if (pausePanel != null) pausePanel.SetActive(newState == GameState.Paused);
            if (gameOverPanel != null) gameOverPanel.SetActive(newState == GameState.GameOver);
            if (clearPanel != null) clearPanel.SetActive(newState == GameState.Clear);

            if (newState == GameState.GameOver)
            {
                if (survivalTimeText != null && GameManager.Instance != null)
                {
                    survivalTimeText.text = $"생존 시간: {GameManager.Instance.SurvivalTime:F1}초";
                }
            }
            else if (newState == GameState.Clear)
            {
                string clearStr = GameManager.Instance != null
                    ? $"탈출 성공 시간: {GameManager.Instance.SurvivalTime:F1}초"
                    : "탈출 성공!";
                if (clearSurvivalTimeText != null)
                {
                    clearSurvivalTimeText.text = clearStr;
                }
                else if (survivalTimeText != null)
                {
                    survivalTimeText.text = clearStr;
                }
            }
        }

        public void OnClickStart()
        {
            GameManager.Instance?.StartGame();
        }

        public void OnClickRestart()
        {
            GameManager.Instance?.ResetRun();
            GameManager.Instance?.StartGame();
        }

        public void OnClickResume()
        {
            GameManager.Instance?.ChangeState(GameState.Playing);
        }
    }
}
