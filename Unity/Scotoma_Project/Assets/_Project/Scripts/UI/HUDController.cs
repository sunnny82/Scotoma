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
    /// 인게임 Canvas HUD, 안구 피로도 게이지, 눈 깜빡임 암전 오버레이, 게임 상태 패널 통제 컨트롤러
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Entity References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private PlayerInteractor playerInteractor;

        [Header("Eye Strain UI")]
        [SerializeField] private Slider eyeStrainSlider;
        [SerializeField] private Image eyeStrainFill;
        [SerializeField] private Text eyeStrainText;
        [SerializeField] private Color normalStrainColor = new Color(0.2f, 0.8f, 1.0f);
        [SerializeField] private Color mediumStrainColor = new Color(1.0f, 0.7f, 0.1f);
        [SerializeField] private Color highStrainColor = new Color(1.0f, 0.2f, 0.2f);

        [Header("Gaze State UI")]
        [SerializeField] private Text gazeStateText;
        [SerializeField] private Image crosshairDot;
        [SerializeField] private Image leftEdgeIndicator;
        [SerializeField] private Image rightEdgeIndicator;

        [Header("Interaction UI")]
        [SerializeField] private Text interactPromptText;
        [SerializeField] private Slider interactProgressSlider;

        [Header("Keycard Objective UI")]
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

        // GC 최적화 캐시 변수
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

        public CanvasGroup BlinkOverlay => blinkOverlay;
        public float LeftEdgeAlpha => leftEdgeIndicator != null ? leftEdgeIndicator.color.a : 0.0f;
        public float RightEdgeAlpha => rightEdgeIndicator != null ? rightEdgeIndicator.color.a : 0.0f;

        private void Awake()
        {
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerController>();
            }

            if (playerInteractor == null && player != null)
            {
                playerInteractor = player.GetComponent<PlayerInteractor>();
            }

            // PlayerController에 암전 오버레이 자동 등록
            if (player != null && blinkOverlay != null)
            {
                player.BlinkOverlay = blinkOverlay;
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

            UpdateEyeStrainUI();
            UpdateGazeStateUI();
            UpdateEdgeIndicators();
            UpdateInteractionUI();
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

                if (interactProgressSlider != null)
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

        /// <summary>
        /// 안구 피로도 슬라이더 및 텍스트 갱신 (정수 단위 변화 시에만 문자열 할당하여 GC 최소화)
        /// </summary>
        private void UpdateEyeStrainUI()
        {
            if (eyeStrainSlider == null) return;

            float strain = player.EyeStrain;
            float maxStrain = player.MaxEyeStrain;
            float normalized = Mathf.Clamp01(strain / maxStrain);

            eyeStrainSlider.value = normalized;

            // 색상 단계 전환 (안전: 시안/블루 -> 주의: 오렌지 -> 위험: 레드)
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
                    // 임계치 도달 시 점멸 연출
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
                    if (lastDisplayedStrain >= 80)
                    {
                        eyeStrainText.text = $"EYE STRAIN: {lastDisplayedStrain}% [SPACE: 능동 깜빡임 요망!]";
                    }
                    else
                    {
                        eyeStrainText.text = $"EYE STRAIN: {lastDisplayedStrain}%";
                    }
                }
            }
        }

        /// <summary>
        /// 시선 판정 상태 UI 갱신 (상태 변경 시에만 갱신)
        /// </summary>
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
                    if (crosshairDot != null) crosshairDot.color = highStrainColor;
                    return;
                }

                if (isActiveBlink)
                {
                    gazeStateText.text = GazeActiveBlinkStr;
                    gazeStateText.color = normalStrainColor;
                    if (crosshairDot != null) crosshairDot.color = normalStrainColor;
                    return;
                }

                switch (currentState)
                {
                    case GazeState.Focus:
                        gazeStateText.text = GazeFocusStr;
                        gazeStateText.color = highStrainColor;
                        if (crosshairDot != null) crosshairDot.color = highStrainColor;
                        break;
                    case GazeState.Peripheral:
                        gazeStateText.text = GazePeripheralStr;
                        gazeStateText.color = mediumStrainColor;
                        if (crosshairDot != null) crosshairDot.color = mediumStrainColor;
                        break;
                    case GazeState.Lost:
                        gazeStateText.text = isOccluded ? GazeOccludedStr : GazeLostStr;
                        gazeStateText.color = highStrainColor;
                        if (crosshairDot != null) crosshairDot.color = Color.gray;
                        break;
                }
            }
        }

        /// <summary>
        /// 외적(CrossY) 부호 기반 좌/우 화면 테두리 위협 인디케이터 갱신
        /// CrossY < 0 : 괴물이 화면 좌측에 위치 | CrossY > 0 : 괴물이 화면 우측에 위치
        /// </summary>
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
                // 강제 눈 깜빡임 패널티 중에는 양쪽 화면 테두리 모두 강렬한 적색 경고 점멸
                float staggerPulse = 0.45f + Mathf.PingPong(Time.time * 10.0f, 0.25f);
                leftAlpha = staggerPulse;
                rightAlpha = staggerPulse;
            }
            else if (state == GazeState.Focus)
            {
                // 정면 초점 위험 상태: 양쪽 테두리 모두 강렬한 적색 점멸
                float pulse = 0.42f + Mathf.PingPong(Time.time * 8.0f, 0.25f);
                leftAlpha = pulse;
                rightAlpha = pulse;
            }
            else if (state == GazeState.Peripheral)
            {
                // 주변 시야 억제 상태: 괴물이 걸려 있는 방향(CrossY 부호) 테두리에 피로도 비례 경고색 점등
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
                // 시야 완전 이탈(Lost) 상태: 괴물이 마지막으로 위치한 방향 쪽에 붉은 잔상 경고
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

        /// <summary>
        /// 키카드 획득 카운트 및 괴물 각성 단계 UI 갱신
        /// </summary>
        private void HandleKeycardCountChanged(int currentCount)
        {
            if (currentCount == lastKeycardCount) return;
            lastKeycardCount = currentCount;

            if (keycardText != null && GameManager.Instance != null)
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

        /// <summary>
        /// 게임 상태에 따른 UI 패널 On/Off 전환
        /// </summary>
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

        /// <summary>
        /// UI 버튼 클릭 연동: 게임 시작 (Ready -> Playing)
        /// </summary>
        public void OnClickStart()
        {
            if (EventSystem.current != null && !EventSystem.current.IsPointerOverGameObject()) return;
            GameManager.Instance?.StartGame();
        }

        /// <summary>
        /// UI 버튼 클릭 연동: 즉시 재시작 (GameOver/Clear -> ResetRun)
        /// </summary>
        public void OnClickRestart()
        {
            if (EventSystem.current != null && !EventSystem.current.IsPointerOverGameObject()) return;
            GameManager.Instance?.ResetRun();
            GameManager.Instance?.StartGame();
        }

        /// <summary>
        /// UI 버튼 클릭 연동: 일시정지 해제 (Paused -> Playing)
        /// </summary>
        public void OnClickResume()
        {
            if (EventSystem.current != null && !EventSystem.current.IsPointerOverGameObject()) return;
            GameManager.Instance?.ChangeState(GameState.Playing);
        }
    }
}
