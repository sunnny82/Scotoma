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
        private int lastKeycardCount = -1;
        private string lastInteractPrompt = null;
        private const string GazeFocusStr = "경고: 정면 초점 응시 (기습 위험!)";
        private const string GazePeripheralStr = "억제 중: 주변 시야 (안구 피로도 누적)";
        private const string GazeLostStr = "위험: 시야 완전 이탈 (초고속 돌진!)";

        public CanvasGroup BlinkOverlay => blinkOverlay;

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
                    eyeStrainText.text = $"EYE STRAIN: {lastDisplayedStrain}%";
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
            if (currentState != lastGazeState)
            {
                lastGazeState = currentState;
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
                        gazeStateText.text = GazeLostStr;
                        gazeStateText.color = highStrainColor;
                        if (crosshairDot != null) crosshairDot.color = Color.gray;
                        break;
                }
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
