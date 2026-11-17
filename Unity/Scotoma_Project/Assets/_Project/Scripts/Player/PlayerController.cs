using System.Collections;
using UnityEngine;
using Scotoma.Gaze;

namespace Scotoma.Player
{
    /// <summary>
    /// CharacterController 기반 1인칭 조작 및 안구 피로도/눈 깜빡임 시스템
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float gravity = -9.81f;

        [Header("Mouse Look Settings")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private float minPitch = -85.0f;
        [SerializeField] private float maxPitch = 85.0f;

        [Header("Eye Strain & Gaze")]
        [SerializeField] private GazeDetector gazeDetector;
        [SerializeField] private float eyeStrainAccumulationRate = 18.0f; // 초당 18 누적
        [SerializeField] private float maxEyeStrain = 100.0f;
        [SerializeField] private float currentEyeStrain = 0.0f;

        [Header("Blink Settings")]
        [SerializeField] private float activeBlinkDuration = 0.20f; // 능동 깜빡임 암전 시간 (0.20초)
        [SerializeField] private float forcedBlinkDuration = 0.45f; // 피로도 100% 강제 깜빡임 패널티 시간 (0.45초)
        [SerializeField] private float forcedBlinkRecoveryStaggerDuration = 0.60f; // 강제 깜빡임 후 시야 흔들림 패널티 시간
        [SerializeField] private CanvasGroup blinkOverlay;

        [Header("Immersion & Focus Pressure")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float defaultFOV = 60.0f;
        [SerializeField] private float focusMinFOV = 50.0f;
        [SerializeField] private float fovTransitionSpeed = 6.0f;
        [SerializeField] private float maxFocusShakeAngle = 1.6f;

        [Header("State")]
        [SerializeField] private bool canMove = true;
        [SerializeField] private bool isBlinking = false;
        [SerializeField] private bool isForcedBlinking = false;
        [SerializeField] private float lastBlinkDuration = 0.0f;

        private CharacterController characterController;
        private float verticalVelocity = 0.0f;
        private float pitch = 0.0f;
        private float postBlinkStaggerTimer = 0.0f;
        private Coroutine activeBlinkCoroutine;

        public float EyeStrain => currentEyeStrain;
        public float MaxEyeStrain => maxEyeStrain;
        public bool IsBlinking => isBlinking;
        public bool IsForcedBlinking => isForcedBlinking;
        public float ActiveBlinkDuration => activeBlinkDuration;
        public float ForcedBlinkDuration => forcedBlinkDuration;
        public float LastBlinkDuration => lastBlinkDuration;
        public float PostBlinkStaggerRemaining => postBlinkStaggerTimer;
        public float CurrentFOV => playerCamera != null ? playerCamera.fieldOfView : defaultFOV;
        public float MovementSpeedMultiplier { get; set; } = 1.0f;

        public bool CanMove
        {
            get => canMove;
            set => canMove = value;
        }

        public GazeDetector GazeDetector
        {
            get => gazeDetector;
            set => gazeDetector = value;
        }

        public CanvasGroup BlinkOverlay
        {
            get => blinkOverlay;
            set => blinkOverlay = value;
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }

            if (cameraTransform == null && playerCamera != null)
            {
                cameraTransform = playerCamera.transform;
            }

            if (playerCamera != null)
            {
                defaultFOV = playerCamera.fieldOfView;
            }

            if (gazeDetector == null)
            {
                gazeDetector = GetComponentInChildren<GazeDetector>();
            }
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            if (!canMove) return;

            HandleLook();
            HandleMovement();
            HandleBlinkInput();
            UpdateEyeStrain();
            UpdateCameraPressure();
        }

        private void HandleLook()
        {
            float mouseX = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;

            // 좌우 회전 (플레이어 몸체 회전)
            transform.Rotate(Vector3.up * mouseX);

            // 상하 회전 (카메라 pitch 각도 Clamp)
            pitch -= mouseY;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(pitch, 0.0f, 0.0f);
            }
        }

        private void HandleMovement()
        {
            float horizontal = Input.GetAxisRaw("Horizontal"); // A, D
            float vertical = Input.GetAxisRaw("Vertical");     // W, S

            Vector3 moveDirection = (transform.forward * vertical + transform.right * horizontal).normalized;

            if (characterController.isGrounded)
            {
                if (verticalVelocity < 0.0f)
                {
                    verticalVelocity = -2.0f; // 지면 밀착
                }
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
            }

            Vector3 velocity = moveDirection * (moveSpeed * MovementSpeedMultiplier);
            velocity.y = verticalVelocity;

            characterController.Move(velocity * Time.deltaTime);
        }

        private void HandleBlinkInput()
        {
            if (Input.GetKeyDown(KeyCode.Space) && !isBlinking)
            {
                TriggerBlink(false);
            }
        }

        private void UpdateEyeStrain()
        {
            if (isBlinking) return;

            // GazeDetector가 Peripheral(주변 시야 억제) 상태일 때 초당 18씩 누적
            if (gazeDetector != null && gazeDetector.CurrentState == GazeState.Peripheral)
            {
                currentEyeStrain = Mathf.Min(currentEyeStrain + eyeStrainAccumulationRate * Time.deltaTime, maxEyeStrain);

                // 안구 피로도 100% 한계 도달 시 강제 눈 깜빡임(패널티) 발생
                if (currentEyeStrain >= maxEyeStrain)
                {
                    TriggerBlink(true);
                }
            }
        }

        /// <summary>
        /// 정면 응시(Focus), 고피로도 및 강제 깜빡임 회복 시 카메라 FOV 압박 및 미세 떨림(Camera Shake) 연출
        /// </summary>
        private void UpdateCameraPressure()
        {
            if (gazeDetector == null || cameraTransform == null) return;

            if (postBlinkStaggerTimer > 0.0f)
            {
                postBlinkStaggerTimer = Mathf.Max(0.0f, postBlinkStaggerTimer - Time.deltaTime);
            }

            if (gazeDetector.CurrentState == GazeState.Focus && !isBlinking)
            {
                if (playerCamera != null)
                {
                    playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, focusMinFOV, Time.deltaTime * fovTransitionSpeed);
                }

                float shakeX = Mathf.Sin(Time.time * 48.0f) * maxFocusShakeAngle;
                float shakeZ = Mathf.Cos(Time.time * 55.0f) * (maxFocusShakeAngle * 0.65f);
                cameraTransform.localRotation = Quaternion.Euler(pitch + shakeX, 0.0f, shakeZ);
            }
            else if (postBlinkStaggerTimer > 0.0f)
            {
                // 강제 눈 깜빡임(100% 피로도 도달) 패널티: 암전 중 및 직후 강한 현기증/시야 흔들림
                float staggerRatio = forcedBlinkRecoveryStaggerDuration > 0.01f
                    ? Mathf.Clamp01(postBlinkStaggerTimer / forcedBlinkRecoveryStaggerDuration)
                    : 0.0f;

                if (playerCamera != null)
                {
                    float targetFOV = defaultFOV - (4.5f * staggerRatio);
                    playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * 10.0f);
                }

                float staggerX = Mathf.Sin(Time.time * 28.0f) * (2.4f * staggerRatio);
                float staggerZ = Mathf.Cos(Time.time * 22.0f) * (2.0f * staggerRatio);
                cameraTransform.localRotation = Quaternion.Euler(pitch + staggerX, 0.0f, staggerZ);
            }
            else
            {
                if (playerCamera != null)
                {
                    playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, defaultFOV, Time.deltaTime * fovTransitionSpeed * 1.5f);
                }

                if (gazeDetector.CurrentState == GazeState.Peripheral && currentEyeStrain > 75.0f && !isBlinking)
                {
                    float strainRatio = (currentEyeStrain - 75.0f) / 25.0f;
                    float tremor = Mathf.Sin(Time.time * 32.0f) * (0.45f * strainRatio);
                    cameraTransform.localRotation = Quaternion.Euler(pitch + tremor, 0.0f, 0.0f);
                }
            }
        }

        /// <summary>
        /// 능동(forced=false: 0.20초) 또는 강제(forced=true: 0.45초 패널티) 눈 깜빡임 실행
        /// </summary>
        public void TriggerBlink(bool forced = false)
        {
            if (isBlinking) return;
            activeBlinkCoroutine = StartCoroutine(BlinkRoutine(forced));
        }

        /// <summary>
        /// 차등형 눈 깜빡임 루틴: 능동 깜빡임(0.20초) vs 강제 깜빡임(0.45초 + 현기증 패널티)
        /// </summary>
        public IEnumerator BlinkRoutine(bool forced = false)
        {
            isBlinking = true;
            isForcedBlinking = forced;
            lastBlinkDuration = forced ? forcedBlinkDuration : activeBlinkDuration;
            currentEyeStrain = 0.0f;

            if (forced)
            {
                postBlinkStaggerTimer = forcedBlinkDuration + forcedBlinkRecoveryStaggerDuration;
            }

            // 암전 시작
            if (blinkOverlay != null)
            {
                blinkOverlay.alpha = 1.0f;
            }

            yield return new WaitForSeconds(lastBlinkDuration);

            // 암전 해제
            if (blinkOverlay != null)
            {
                blinkOverlay.alpha = 0.0f;
            }

            isBlinking = false;
            isForcedBlinking = false;
            activeBlinkCoroutine = null;
        }

        /// <summary>
        /// ResetRun 호출 시 메모리 상에서 플레이어 상태 초기화
        /// </summary>
        public void ResetPlayer(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            if (activeBlinkCoroutine != null)
            {
                StopCoroutine(activeBlinkCoroutine);
                activeBlinkCoroutine = null;
            }

            if (characterController != null)
            {
                characterController.enabled = false;
            }

            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            pitch = 0.0f;
            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.identity;
            }

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = defaultFOV;
            }

            if (characterController != null)
            {
                characterController.enabled = true;
            }

            currentEyeStrain = 0.0f;
            verticalVelocity = 0.0f;
            isBlinking = false;
            isForcedBlinking = false;
            lastBlinkDuration = 0.0f;
            postBlinkStaggerTimer = 0.0f;

            if (blinkOverlay != null)
            {
                blinkOverlay.alpha = 0.0f;
            }
        }
    }
}
