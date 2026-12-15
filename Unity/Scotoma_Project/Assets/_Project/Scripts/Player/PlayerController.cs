using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Gaze;
using Scotoma.UI;

namespace Scotoma.Player
{
    /// <summary>
    /// 유전자 조작 주사 부작용에 따른 층/단계별 플레이어 신체 변이 상태
    /// </summary>
    public enum PlayerMutationStage
    {
        Stage0_Normal = 0,             // 1F 로비 ~ B1 지하실 ~ 2F 연구실: 정상 상태 (걷기·달리기·점프 모두 가능)
        Stage1_NoJump = 1,             // 3F 실험실: 1차 변이 발현 (하지 근육 경직으로 점프 불가)
        Stage2_ShortSprintFatigue = 2  // 4F 병실 ~ 엔딩: 2차 변이 발현 (점프 불가 + 단거리 달리기 직후 현기증/호흡곤란)
    }

    /// <summary>
    /// CharacterController 기반 1인칭 이동, 층별 유전자 변이 제약(점프 불가/단거리 달리기 후 현기증) 및 몰입형(No-HUD) 화면 피드백 컨트롤러
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float sprintSpeedMultiplier = 1.55f;
        [SerializeField] private float jumpHeight = 0.78f;
        [SerializeField] private float gravity = -22.0f;
        [SerializeField] private float fallGravityMultiplier = 1.85f;      // 하강 시 중력 가속 배율 (무중력 체공감 해소)
        [SerializeField] private float apexGravityMultiplier = 1.35f;      // 점프 정점 부근 체공 단축 배율
        [SerializeField] private float maxFallSpeed = -24.0f;              // 최대 낙하 속도 하한선
        [SerializeField] private float landingDipAmount = 0.11f;           // 착지 순간 무릎 쿠션 카메라 침강 깊이(m)
        [SerializeField] private float landingDipRecoverySpeed = 9.5f;     // 착지 쿠션 복원 속도

        [Header("Mutation & Physical Constraint Settings")]
        [SerializeField] private PlayerMutationStage mutationStage = PlayerMutationStage.Stage0_Normal;
        [SerializeField] private float maxShortSprintDuration = 2.0f;       // 4F 이후 최대 연속 달리기 허용 시간(초)
        [SerializeField] private float sprintRecoveryRate = 0.45f;          // 평상시 호흡/피로 회복 속도 (초당 비율)
        [SerializeField] private float dizzinessPenaltyDuration = 2.8f;     // 단거리 달리기 한계 도달 시 현기증/호흡곤란 지속 시간(초)
        [SerializeField] private float dizzySlowMultiplier = 0.66f;         // 현기증/호흡곤란 중 강제 이동 속도 감속 배율 (표준/악몽 순찰 속도 하회 방지)
        [SerializeField] private float legStiffnessFeedbackDuration = 0.35f;// 점프 불가 상태에서 점프 시도 시 다리 경직 피드백 시간

        [Header("Mouse Look Settings")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private bool invertY = false;
        [SerializeField] private float minPitch = -85.0f;
        [SerializeField] private float maxPitch = 85.0f;

        [Header("No-HUD Dizziness & Camera Feedback")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float defaultFOV = 60.0f;
        [SerializeField] private float sprintFOVBoost = 4.0f;
        [SerializeField] private float dizzyMinFOV = 52.0f;
        [SerializeField] private float fovTransitionSpeed = 6.0f;
        [SerializeField] private float maxDizzyRollAngle = 3.2f;
        [SerializeField] private float maxDizzyPitchSway = 2.0f;

        [Header("Legacy Compatibility (Eye Strain & Blink)")]
        [SerializeField] private GazeDetector gazeDetector;
        [SerializeField] private float maxEyeStrain = 100.0f;
        [SerializeField] private float currentEyeStrain = 0.0f;
        [SerializeField] private float activeBlinkDuration = 0.20f;
        [SerializeField] private float forcedBlinkDuration = 0.45f;
        [SerializeField] private float forcedBlinkRecoveryStaggerDuration = 0.60f;
        [SerializeField] private float focusMinFOV = 50.0f;
        [SerializeField] private CanvasGroup blinkOverlay;

        [Header("State (Read-Only)")]
        [SerializeField] private bool canMove = true;
        [SerializeField] private bool isSprinting = false;
        [SerializeField] private bool isDizzyExhausted = false;
        [SerializeField] private float sprintFatigueNormalized = 0.0f;
        [SerializeField] private float currentDizzinessIntensity = 0.0f;
        [SerializeField] private bool isBlinking = false;
        [SerializeField] private bool isForcedBlinking = false;
        [SerializeField] private float lastBlinkDuration = 0.0f;

        private enum SurfaceAudioKind
        {
            Tile = 0,
            Metal = 1,
            Concrete = 2,
            Mat = 3,
            Glass = 4,
            Furniture = 5
        }

        private CharacterController characterController;
        private BasementMapTraversal basementTraversal;
        private PlayerFlashlightController flashlightController;
        private PlayerViewmodelController viewmodelController;
        private PlayerMutationStage initialMutationStage;
        private float verticalVelocity = 0.0f;
        private float lastAirborneVerticalVelocity = 0.0f;
        private float airborneDuration = 0.0f;
        private Vector3 lastHorizontalVelocity = Vector3.zero;
        private float actualHorizontalSpeed = 0.0f;
        private bool wasGrounded = true;
        private float currentLandingDip = 0.0f;
        private float targetLandingDip = 0.0f;
        private bool landingDipDirty = false;
        private float pitch = 0.0f;
        private float baseCameraLocalY = 1.65f;
        private float currentCameraBaseY = 1.65f;
        private float standingControllerHeight = 1.8f;
        private Vector3 standingControllerCenter = new Vector3(0.0f, 0.9f, 0.0f);
        private float standingStepOffset = 0.3f;
        private bool isNativeCrouching = false;
        private readonly Collider[] crouchClearanceBuffer = new Collider[16];
        private float headBobTimer = 0.0f;
        private float footstepTimer = 0.0f;
        private Collider lastGroundCollider;
        private readonly RaycastHit[] footstepGroundHits = new RaycastHit[12];
        private Collider lastBumpedCollider;
        private SurfaceAudioKind cachedBumpSurface = SurfaceAudioKind.Concrete;
        private float lastBumpContactTime = -10.0f;
        private float nextAllowedBumpAudioTime = -10.0f;
        private float nextAllowedCeilingBumpTime = -10.0f;
        private float dizzinessTimer = 0.0f;
        private float legStiffnessTimer = 0.0f;
        private float mutationTransitionTimer = 0.0f;
        private float firstEncounterZoomTimer = 0.0f;
        private float firstEncounterZoomStrength = 1f;
        private float postBlinkStaggerTimer = 0.0f;
        private bool isInjured = false;
        private float injuryRemainingTimer = 0.0f;
        private float injuryDurationTotal = 18.0f;
        private float injuryFlashTimer = 0.0f;
        private Coroutine activeBlinkCoroutine;
        private WaitForSeconds cachedActiveBlinkWait;
        private WaitForSeconds cachedForcedBlinkWait;

        // 런타임 전용 No-HUD 포스트프로세싱 (원본 맵/프로필 에셋 무수정 보장)
        private GameObject runtimeVolumeObject;
        private Volume runtimeDizzinessVolume;
        private VolumeProfile runtimeDizzinessProfile;
        private Vignette runtimeVignette;
        private ChromaticAberration runtimeChromaticAberration;
        private ColorAdjustments runtimeColorAdjustments;
        private LensDistortion runtimeLensDistortion;

        public event Action<PlayerMutationStage> OnMutationStageChanged;

        // 신규 변이 및 이동 상태 프로퍼티
        public PlayerMutationStage MutationStage
        {
            get => mutationStage;
            set => SetMutationStage(value, true);
        }

        public bool CanJump => mutationStage == PlayerMutationStage.Stage0_Normal && !IsCrouchingInternal();
        public bool IsCrouching => IsCrouchingInternal();
        public float LegStiffnessRemaining => legStiffnessTimer;
        public bool IsSprinting => isSprinting;
        public bool IsDizzyExhausted => isDizzyExhausted;
        public float SprintFatigueNormalized => sprintFatigueNormalized;
        public float CurrentDizzinessIntensity => currentDizzinessIntensity;
        public float DizzinessRemaining => dizzinessTimer;
        public bool IsInjured => isInjured;
        public float InjuryRemaining => injuryRemainingTimer;
        public bool IsMotionReductionActive => ScotomaUserSettings.ReduceMotionSickness;
        public PlayerViewmodelController ViewmodelController => viewmodelController;
        public float ActiveChromaticAberrationIntensity => runtimeChromaticAberration != null ? runtimeChromaticAberration.intensity.value : 0.0f;
        public float ActiveLensDistortionIntensity => runtimeLensDistortion != null ? runtimeLensDistortion.intensity.value : 0.0f;

        // 기존 호환 프로퍼티
        public float EyeStrain => currentEyeStrain;
        public float MaxEyeStrain => maxEyeStrain;
        public bool IsBlinking => isBlinking;
        public bool IsForcedBlinking => isForcedBlinking;
        public float ActiveBlinkDuration => activeBlinkDuration;
        public float ForcedBlinkDuration => forcedBlinkDuration;
        public float LastBlinkDuration => lastBlinkDuration;
        public float PostBlinkStaggerRemaining => postBlinkStaggerTimer;
        public float CurrentFOV => playerCamera != null ? playerCamera.fieldOfView : defaultFOV;
        public float CurrentPitch => pitch;
        public float MouseSensitivity => mouseSensitivity;
        public float MovementSpeedMultiplier { get; set; } = 1.0f;

        public bool CanMove
        {
            get => canMove;
            set => canMove = value;
        }

        internal bool IsForcedLookActive { get; private set; }
        internal Vector3 ViewPosition => cameraTransform != null ? cameraTransform.position : transform.position;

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
            basementTraversal = GetComponent<BasementMapTraversal>();
            initialMutationStage = mutationStage;

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }

            if (cameraTransform == null && playerCamera != null)
            {
                cameraTransform = playerCamera.transform;
            }

            if (cameraTransform != null)
            {
                baseCameraLocalY = cameraTransform.localPosition.y;
            }

            if (characterController != null)
            {
                standingControllerHeight = characterController.height;
                standingControllerCenter = characterController.center;
                standingStepOffset = characterController.stepOffset;
            }

            if (playerCamera != null)
            {
                defaultFOV = playerCamera.fieldOfView;
            }

            if (gazeDetector == null)
            {
                gazeDetector = GetComponentInChildren<GazeDetector>();
            }

            // 기존 씬에 직렬화된 구버전 중력(-9.81f) 및 점프 높이(1.10f)가 로드된 경우
            // 씬 파일을 수정하지 않고도 무중력 체공감이 사라지도록 런타임에 자연스러운 물리 수치로 자동 보정
            if (gravity > -15.0f)
            {
                gravity = -22.0f;
            }
            if (jumpHeight > 0.95f)
            {
                jumpHeight = 0.78f;
            }
            if (dizzySlowMultiplier < 0.60f)
            {
                dizzySlowMultiplier = 0.66f;
            }

            currentCameraBaseY = baseCameraLocalY;
            wasGrounded = characterController != null && characterController.isGrounded;
            cachedActiveBlinkWait = new WaitForSeconds(activeBlinkDuration);
            cachedForcedBlinkWait = new WaitForSeconds(forcedBlinkDuration);

            InitializeRuntimeDizzinessVolume();

            if (Application.isPlaying)
            {
                flashlightController = GetComponent<PlayerFlashlightController>();
                if (flashlightController == null)
                {
                    flashlightController = gameObject.AddComponent<PlayerFlashlightController>();
                }
                viewmodelController = GetComponent<PlayerViewmodelController>();
                if (viewmodelController == null)
                {
                    viewmodelController = gameObject.AddComponent<PlayerViewmodelController>();
                }
            }
        }

        private void OnEnable()
        {
            ScotomaUserSettings.OnSettingsChanged += ApplyUserSettings;
        }

        private void OnDisable()
        {
            ScotomaUserSettings.OnSettingsChanged -= ApplyUserSettings;
        }

        private void Start()
        {
            ApplyUserSettings();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void ApplyUserSettings()
        {
            mouseSensitivity = ScotomaUserSettings.MouseSensitivity;
            invertY = ScotomaUserSettings.InvertY;
            defaultFOV = ScotomaUserSettings.FieldOfView;
            ScotomaDifficultyProfile diff = ScotomaUserSettings.CurrentDifficultyProfile;
            maxShortSprintDuration = diff.ShortSprintDuration4F;
            dizzinessPenaltyDuration = diff.DizzinessPenaltyDuration4F;
            if (isDizzyExhausted && dizzinessPenaltyDuration > 0.01f)
            {
                dizzinessTimer = Mathf.Clamp01(sprintFatigueNormalized) * dizzinessPenaltyDuration;
            }
            if (playerCamera != null && currentDizzinessIntensity <= 0.05f && firstEncounterZoomTimer <= 0.0f)
            {
                playerCamera.fieldOfView = defaultFOV;
            }
        }

        private void OnDestroy()
        {
            CleanupRuntimeDizzinessVolume();
        }

        private void Update()
        {
            if (!canMove || IsForcedLookActive)
            {
                // 모달 오버레이가 모두 닫힌 상태에서 커서 잠금이 풀려 있는 경우(MapWalkthroughControls 미부착 층 포함),
                // 게임 화면 클릭 시 안전하게 1인칭 커서 캡처 및 이동 제어권을 복구합니다.
                if (!IsForcedLookActive && Cursor.lockState != CursorLockMode.Locked &&
                    !(FloorTransitionManager.Instance != null && FloorTransitionManager.Instance.IsTransitioning) &&
                    !(FloorScenarioController.Instance != null && FloorScenarioController.Instance.IsDeathOrRespawnActive) &&
                    !RooftopEscapeController.IsEscapeSequenceRunning &&
                    !PauseAndOptionsUI.IsOpen && Time.frameCount != PauseAndOptionsUI.LastClosedFrame &&
                    !DocumentReaderUI.IsReading && Time.frameCount != DocumentReaderUI.LastClosedFrame &&
                    !BreakerPuzzleUI.IsOpen && Time.frameCount != BreakerPuzzleUI.LastClosedFrame &&
                    !InventoryUI.IsOpen && Time.frameCount != InventoryUI.LastClosedFrame &&
                    (basementTraversal == null || !basementTraversal.IsBusy) &&
                    ScotomaInput.PrimaryClickPressedThisFrame() &&
                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    canMove = true;
                }
                else
                {
                    isSprinting = false;
                    UpdateMutationTimersAndRecovery(false);
                    currentDizzinessIntensity = Mathf.MoveTowards(currentDizzinessIntensity, 0.0f, Time.deltaTime * 2.5f);
                    UpdateNoHudVisualFeedback(currentDizzinessIntensity);
                    return;
                }
            }

            HandleLook();
            UpdateNativeCrouchIfStandalone();
            HandleMovement();
            UpdateCameraAndImmersionFeedback();
        }

        /// <summary>
        /// 층 번호(1층~4층, 지하 B1=0, 옥상=5)에 따라 기획서 기준 변이 단계를 자동 설정합니다.
        /// 1F/B1/2F: Stage0_Normal | 3F: Stage1_NoJump | 4F 이상: Stage2_ShortSprintFatigue
        /// 이미 상위 변이가 발현된 상태(FloorTransitionManager.HighestMutationStage)에서는 하위 층으로 이동해도 제약이 풀리지 않습니다.
        /// </summary>
        public void SetMutationStageByFloor(int floorNumber, bool playTransitionPulse = true)
        {
            PlayerMutationStage targetStage;
            if (floorNumber <= 2)
            {
                targetStage = PlayerMutationStage.Stage0_Normal;
            }
            else if (floorNumber == 3)
            {
                targetStage = PlayerMutationStage.Stage1_NoJump;
            }
            else
            {
                targetStage = PlayerMutationStage.Stage2_ShortSprintFatigue;
            }

            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm != null)
            {
                FacilityFloor clampedFloor = (FacilityFloor)Mathf.Clamp(floorNumber, (int)FacilityFloor.BasementB1, (int)FacilityFloor.RooftopHelipad);
                PlayerMutationStage persistentStage = ftm.GetEffectiveMutationStage(clampedFloor);
                if (persistentStage > targetStage)
                {
                    targetStage = persistentStage;
                }
            }

            SetMutationStage(targetStage, playTransitionPulse && targetStage > mutationStage);
        }

        /// <summary>
        /// 플레이어 유전자 변이 단계를 변경하고 필요 시 발작/경직 전환 연출을 재생합니다.
        /// </summary>
        public void SetMutationStage(PlayerMutationStage newStage, bool playTransitionPulse = true)
        {
            if (mutationStage == newStage) return;

            mutationStage = newStage;

            if (newStage == PlayerMutationStage.Stage0_Normal)
            {
                isDizzyExhausted = false;
                sprintFatigueNormalized = 0.0f;
                dizzinessTimer = 0.0f;
                legStiffnessTimer = 0.0f;
                mutationTransitionTimer = 0.0f;
            }
            else if (playTransitionPulse)
            {
                // 변이 단계 상승 시 일시적인 신경 발작/현기증 펄스 부여
                mutationTransitionTimer = 1.25f;
            }

            OnMutationStageChanged?.Invoke(mutationStage);
        }

        /// <summary>
        /// 3층 도착 후 복도 끝 정면에서 괴물과 첫 조우 시 카메라 줌(FOV 축소) 및 긴장 연출을 트리거합니다.
        /// </summary>
        public void TriggerFirstEncounterZoom(float duration = 1.6f, float strength = 1f)
        {
            firstEncounterZoomStrength = firstEncounterZoomTimer > 0f
                ? Mathf.Max(firstEncounterZoomStrength, Mathf.Clamp01(strength))
                : Mathf.Clamp01(strength);
            firstEncounterZoomTimer = Mathf.Max(firstEncounterZoomTimer, duration);
        }

        /// <summary>
        /// 탐색/표준 난이도에서 변이체 1회 피격 시 즉사 대신 부상 유예 상태로 전환합니다.
        /// 이미 부상 중이거나 악몽 난이도(recoverySeconds <= 0)라면 false를 반환해 사망 처리합니다.
        /// </summary>
        public bool TrySurviveMonsterHit(Vector3 monsterWorldPos, float recoverySeconds)
        {
            if (recoverySeconds <= 0.01f || isInjured)
            {
                return false;
            }

            isInjured = true;
            injuryDurationTotal = Mathf.Max(4.0f, recoverySeconds);
            injuryRemainingTimer = injuryDurationTotal;
            injuryFlashTimer = 1.15f;
            TriggerFirstEncounterZoom(0.55f);

            if (characterController != null && characterController.enabled)
            {
                Vector3 away = transform.position - monsterWorldPos;
                away.y = 0.0f;
                if (away.sqrMagnitude < 0.001f)
                {
                    away = -transform.forward;
                    away.y = 0.0f;
                }
                if (away.sqrMagnitude > 0.001f)
                {
                    characterController.Move(away.normalized * 0.90f);
                }
            }

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.LandingThud, 0.95f, 0.78f, 0.86f);
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.LegStiffnessGrunt, 0.88f, 0.86f, 0.96f);
            return true;
        }

        public void ClearInjuryState()
        {
            isInjured = false;
            injuryRemainingTimer = 0.0f;
            injuryFlashTimer = 0.0f;
        }

        /// <summary>
        /// 사다리 등반/환풍구 파손 등 외부 시점 연출 종료 후 카메라 상하 각도(Pitch)를 이질감 없이 동기화합니다.
        /// </summary>
        public void SetLookPitch(float newPitch)
        {
            pitch = Mathf.Clamp(newPitch, minPitch, maxPitch);
        }

        internal void BeginForcedLook() => IsForcedLookActive = true;

        internal void EndForcedLook() => IsForcedLookActive = false;

        internal void AimForcedLook(Vector3 target, float degreesPerSecond)
        {
            if (!IsForcedLookActive || cameraTransform == null) return;

            Vector3 direction = target - cameraTransform.position;
            if (direction.sqrMagnitude < 0.0001f) return;

            Vector3 angles = Quaternion.LookRotation(direction).eulerAngles;
            float maxTurn = degreesPerSecond * Time.deltaTime;
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, angles.y, maxTurn);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            SetLookPitch(Mathf.MoveTowards(pitch, Mathf.DeltaAngle(0f, angles.x), maxTurn));
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        /// <summary>
        /// 사다리 하차 직후 오탐 착지 충격이 발생하지 않도록 수직 속도와 접지 상태를 초기화합니다.
        /// </summary>
        public void ResetVerticalVelocity()
        {
            verticalVelocity = 0.0f;
            lastAirborneVerticalVelocity = 0.0f;
            wasGrounded = true;
        }

        private void HandleLook()
        {
            Vector2 lookDelta = ScotomaInput.ReadLookDelta(mouseSensitivity);
            float mouseX = lookDelta.x;
            float mouseY = lookDelta.y;

            transform.Rotate(Vector3.up * mouseX);

            pitch += invertY ? mouseY : -mouseY;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        private void HandleMovement()
        {
            Vector2 moveInput = ScotomaInput.ReadMove();
            float horizontal = moveInput.x;
            float vertical = moveInput.y;

            Vector3 moveDirection = transform.forward * vertical + transform.right * horizontal;
            float inputMagnitude = Mathf.Clamp01(moveDirection.magnitude);
            if (inputMagnitude > 0.001f)
            {
                moveDirection.Normalize();
            }

            bool isGrounded = characterController.isGrounded;
            bool isCrouched = IsCrouchingInternal();

            if (isGrounded)
            {
                // 실제 낙하(체공 >= 0.14s 및 의미 있는 하강 속도)에서만 착지 침강·착지음 재생 (계단 하행 1프레임 오탐 차단)
                if (!wasGrounded && airborneDuration >= 0.14f && lastAirborneVerticalVelocity < -4.2f)
                {
                    float impactFactor = Mathf.Clamp01((-lastAirborneVerticalVelocity - 4.2f) / 10.0f);
                    targetLandingDip = landingDipAmount * Mathf.Lerp(0.38f, 1.0f, impactFactor);
                    PlayContextualLandingAudio(impactFactor);
                }

                airborneDuration = 0.0f;
                lastAirborneVerticalVelocity = 0.0f;

                if (verticalVelocity < 0.0f)
                {
                    verticalVelocity = -2.5f;
                }

                // 점프 입력 처리 (Spacebar / 게임패드 South)
                if (ScotomaInput.JumpPressedThisFrame() && !isCrouched)
                {
                    if (mutationStage == PlayerMutationStage.Stage0_Normal)
                    {
                        verticalVelocity = Mathf.Sqrt(jumpHeight * -2.0f * gravity);
                        PlayContextualJumpAudio();
                    }
                    else if (legStiffnessTimer <= 0.05f)
                    {
                        // 3F 이후(Stage1_NoJump, Stage2_ShortSprintFatigue): 다리 근육 경직으로 점프 불가 피드백 (연타 스팸 방지)
                        legStiffnessTimer = legStiffnessFeedbackDuration;
                        ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.LegStiffnessGrunt, 0.72f, 0.92f, 1.04f);
                    }
                }
            }
            else
            {
                // 계단 등에서 지면을 벗어난 첫 프레임은 접지 유지 속도(-2.5) 대신 0에서 자연 하강 시작
                if (wasGrounded && verticalVelocity < 0.0f)
                {
                    verticalVelocity = 0.0f;
                }
                airborneDuration += Time.deltaTime;

                // 상승 vs 정점 vs 하강 구간별 차등 중력 가속도 적용 (하강 시 빠르게 가속하여 무중력 이질감 제거)
                float gravityScale = 1.0f;
                if (verticalVelocity < -0.1f)
                {
                    gravityScale = fallGravityMultiplier;
                }
                else if (Mathf.Abs(verticalVelocity) <= 0.65f)
                {
                    gravityScale = apexGravityMultiplier;
                }

                verticalVelocity = Mathf.Max(maxFallSpeed, verticalVelocity + (gravity * gravityScale) * Time.deltaTime);
                lastAirborneVerticalVelocity = verticalVelocity;
            }

            wasGrounded = isGrounded;

            // 달리기(Shift / 게임패드 L3) 입력 및 층별 변이 제약 처리
            bool wantsToSprint = ScotomaInput.SprintHeld()
                                 && inputMagnitude > 0.1f
                                 && vertical > -0.1f
                                 && !isCrouched
                                 && !isDizzyExhausted;

            isSprinting = wantsToSprint;
            bool accumulatingSprintFatigue = isSprinting && actualHorizontalSpeed > 0.5f;
            UpdateMutationTimersAndRecovery(accumulatingSprintFatigue);

            float currentSpeed = moveSpeed * MovementSpeedMultiplier;
            if (isDizzyExhausted)
            {
                // 4F 이후 단거리 달리기 한계 도달 시 현기증/호흡곤란 강제 감속
                currentSpeed *= dizzySlowMultiplier;
            }
            else if (isSprinting)
            {
                currentSpeed *= sprintSpeedMultiplier;
            }
            if (legStiffnessTimer > 0.0f)
            {
                // 점프 불가 경직 순간 미세 감속 (달리기 중에도 일관 적용)
                currentSpeed *= 0.80f;
            }

            Vector3 velocity = moveDirection * currentSpeed;
            lastHorizontalVelocity = velocity;
            velocity.y = verticalVelocity;

            Vector3 preMovePos = transform.position;
            CollisionFlags flags = characterController.Move(velocity * Time.deltaTime);
            if (Time.deltaTime > 0.0001f)
            {
                Vector3 moved = transform.position - preMovePos;
                moved.y = 0.0f;
                actualHorizontalSpeed = moved.magnitude / Time.deltaTime;
            }
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0.0f)
            {
                // 천장에 머리가 닿으면 상승 속도를 즉시 제거하고 천장 충돌음 재생
                if (verticalVelocity > 1.5f && Time.time >= nextAllowedCeilingBumpTime)
                {
                    nextAllowedCeilingBumpTime = Time.time + 0.35f;
                    ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.BumpWallConcrete, 0.45f, 0.95f, 1.08f);
                }
                verticalVelocity = -0.5f;
            }

            // 이동 중 걸음걸이 타이머 및 재질별 발소리 갱신 (걷기 / 달리기 / 웅크리기 차등 적용)
            Vector3 movementVelocity = characterController.velocity;
            movementVelocity.y = 0.0f;
            if (characterController.isGrounded && inputMagnitude > 0.1f && movementVelocity.sqrMagnitude > 0.01f)
            {
                if (!isCrouched)
                {
                    float bobFrequency = isSprinting ? 13.5f : (isDizzyExhausted ? 6.5f : 9.0f);
                    headBobTimer += Time.deltaTime * bobFrequency;
                }
                else
                {
                    headBobTimer = 0.0f;
                }

                float stepInterval = isCrouched ? 0.64f : (isSprinting ? 0.31f : (isDizzyExhausted ? 0.60f : 0.48f));
                footstepTimer -= Time.deltaTime;
                if (footstepTimer <= 0.0f)
                {
                    footstepTimer = stepInterval;
                    PlayContextualFootstep(isCrouched);
                }
            }
            else
            {
                headBobTimer = 0.0f;
                footstepTimer = 0.10f;
            }
        }

        private void PlayContextualFootstep(bool isCrouched)
        {
            if (ScotomaAudioManager.Instance == null) return;

            ScotomaSfxId sfx = ResolveFloorFootstepSfx();

            float vol;
            float pitchMin;
            float pitchMax;
            if (isCrouched)
            {
                vol = 0.25f;
                pitchMin = 0.94f;
                pitchMax = 1.00f;
            }
            else if (isSprinting)
            {
                vol = 0.74f;
                pitchMin = 1.01f;
                pitchMax = 1.07f;
            }
            else
            {
                vol = isDizzyExhausted ? 0.42f : 0.57f;
                pitchMin = 0.97f;
                pitchMax = 1.03f;
            }

            ScotomaAudioManager.Instance.PlaySfx2D(sfx, vol, pitchMin, pitchMax);
        }

        private void PlayContextualJumpAudio()
        {
            if (ScotomaAudioManager.Instance == null) return;

            ScotomaAudioManager.Instance.PlaySfx2D(ScotomaSfxId.JumpTakeoff, 0.64f, 0.94f, 1.06f);
            ScotomaAudioManager.Instance.PlaySfx2D(ResolveFloorFootstepSfx(), 0.38f, 1.08f, 1.18f);
        }

        private void PlayContextualLandingAudio(float impactFactor)
        {
            if (ScotomaAudioManager.Instance == null) return;

            float thudVol = Mathf.Lerp(0.48f, 0.98f, impactFactor);
            float thudPitch = Mathf.Lerp(1.06f, 0.84f, impactFactor);
            ScotomaAudioManager.Instance.PlaySfx2D(ScotomaSfxId.LandingThud, thudVol, thudPitch - 0.04f, thudPitch + 0.04f);

            // 바닥 재질 특유의 착지 질감(금속 울림, 타일 탭, 매트 흡수 등) 레이어링
            float surfaceVol = Mathf.Lerp(0.32f, 0.72f, impactFactor);
            ScotomaAudioManager.Instance.PlaySfx2D(ResolveFloorFootstepSfx(), surfaceVol, 0.82f, 0.94f);
        }

        private ScotomaSfxId ResolveFloorFootstepSfx()
        {
            // 실제 발 아래 가장 가까운 표면을 선택한다. 얇은 매트가 바닥과 함께 충돌해도 매트가 우선된다.
            // 프레임마다 검사하지 않고 발걸음/착지 소리를 재생할 때만 고정 버퍼를 사용한다.
            if (characterController != null)
            {
                Bounds bounds = characterController.bounds;
                Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + 0.35f, bounds.center.z);
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, footstepGroundHits, 0.85f,
                    ~0, QueryTriggerInteraction.Ignore);
                float nearest = float.PositiveInfinity;
                Collider surface = null;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = footstepGroundHits[i];
                    Collider hitCol = hit.collider;
                    if (hitCol == null || hit.normal.y <= 0.5f || hit.distance >= nearest ||
                        hitCol.transform == transform || hitCol.transform.IsChildOf(transform)) continue;
                    surface = hitCol;
                    nearest = hit.distance;
                }
                if (surface != null) return SurfaceAudioTag.ResolveFootstep(surface);
            }
            return SurfaceAudioTag.ResolveFootstep(lastGroundCollider);
        }

        /// <summary>
        /// CharacterController 충돌 콜백: 바닥 재질 캐싱 및 벽·금속·유리·가구 접촉 시 적합한 3D 충돌음 재생 (GC 0바이트)
        /// </summary>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Collider hitCol = hit.collider;
            if (hitCol == null || hitCol.isTrigger) return;

            // 1. 발밑 바닥 표면 판별 및 캐싱
            if (hit.normal.y > 0.55f)
            {
                lastGroundCollider = hitCol;
                return;
            }

            // 2. 측면 물체(벽·금속·유리·가구) 접촉/충돌음 처리
            if (hit.normal.y < -0.55f || ScotomaAudioManager.Instance == null) return;

            float approachSpeed = Vector3.Dot(lastHorizontalVelocity, -hit.normal);
            if (approachSpeed < 1.15f) return;

            float now = Time.time;
            bool sameCollider = ReferenceEquals(hitCol, lastBumpedCollider);
            if (sameCollider && (now - lastBumpContactTime) < 0.14f)
            {
                // 같은 벽/물체에 계속 비비며 밀고 있는 동안에는 접촉 시각만 갱신해 연타 스팸 차단
                lastBumpContactTime = now;
                return;
            }

            if (now < nextAllowedBumpAudioTime) return;
            if (sameCollider && (now - lastBumpContactTime) < 0.38f) return;

            if (!sameCollider)
            {
                lastBumpedCollider = hitCol;
                cachedBumpSurface = ClassifyBumpSurface(hitCol);
            }

            lastBumpContactTime = now;
            nextAllowedBumpAudioTime = now + 0.22f;

            ScotomaSfxId bumpSfx;
            switch (cachedBumpSurface)
            {
                case SurfaceAudioKind.Metal:
                    bumpSfx = ScotomaSfxId.BumpMetal;
                    break;
                case SurfaceAudioKind.Glass:
                    bumpSfx = ScotomaSfxId.BumpGlass;
                    break;
                case SurfaceAudioKind.Furniture:
                    bumpSfx = ScotomaSfxId.BumpFurniture;
                    break;
                default:
                    bumpSfx = ScotomaSfxId.BumpWallConcrete;
                    break;
            }

            float speedFactor = Mathf.Clamp01((approachSpeed - 1.15f) / 3.6f);
            float bumpVol = Mathf.Lerp(0.34f, 0.78f, speedFactor);
            float pitchCenter = Mathf.Lerp(0.94f, 1.06f, speedFactor);
            ScotomaAudioManager.Instance.PlaySfx3D(bumpSfx, hit.point, bumpVol, 14.0f, pitchCenter - 0.05f, pitchCenter + 0.05f);
        }

        private static readonly string[] MatKeywords = { "Mat", "Carpet", "Rug" };
        private static readonly string[] GlassKeywords = { "Glass", "Window", "Glazing", "Partition_Glass" };
        private static readonly string[] MetalKeywords =
        {
            "Metal", "Steel", "Stair", "Ladder", "Duct", "Lift", "Elevator", "Gate",
            "Turnstile", "Vending", "Shield", "Pipe", "Grate", "Hatch", "Rail", "Generator", "Panel", "Barrier"
        };
        private static readonly string[] FurnitureKeywords =
        {
            "Desk", "Chair", "Table", "Counter", "Reception", "Cabinet", "Shelf", "Plant",
            "Stand", "Sofa", "Bench", "Freezer", "Register", "Monitor", "Door", "Box", "Trash", "Cup", "Bottle", "Can"
        };
        private static readonly string[] ConcreteKeywords = { "Electrical_Floor", "Basement", "Pit", "Concrete", "Pavement", "Road", "Sidewalk" };

        private static SurfaceAudioKind ClassifyBumpSurface(Collider col)
        {
            string objName = col.name;
            string parentName = col.transform.parent != null ? col.transform.parent.name : string.Empty;

            if (ContainsAnyKeyword(objName, parentName, MatKeywords))
            {
                return SurfaceAudioKind.Mat;
            }

            if (ContainsAnyKeyword(objName, parentName, GlassKeywords))
            {
                return SurfaceAudioKind.Glass;
            }

            if (ContainsAnyKeyword(objName, parentName, MetalKeywords))
            {
                return SurfaceAudioKind.Metal;
            }

            if (ContainsAnyKeyword(objName, parentName, FurnitureKeywords))
            {
                return SurfaceAudioKind.Furniture;
            }

            if (ContainsAnyKeyword(objName, parentName, ConcreteKeywords))
            {
                return SurfaceAudioKind.Concrete;
            }

            return SurfaceAudioKind.Concrete;
        }

        private static bool ContainsAnyKeyword(string primary, string secondary, string[] keywords)
        {
            for (int i = 0; i < keywords.Length; i++)
            {
                string kw = keywords[i];
                if (!string.IsNullOrEmpty(primary) && primary.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
                if (!string.IsNullOrEmpty(secondary) && secondary.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private void UpdateMutationTimersAndRecovery(bool currentlySprinting)
        {
            if (legStiffnessTimer > 0.0f)
            {
                legStiffnessTimer = Mathf.Max(0.0f, legStiffnessTimer - Time.deltaTime);
            }

            if (mutationTransitionTimer > 0.0f)
            {
                mutationTransitionTimer = Mathf.Max(0.0f, mutationTransitionTimer - Time.deltaTime);
            }

            if (firstEncounterZoomTimer > 0.0f)
            {
                firstEncounterZoomTimer = Mathf.Max(0.0f, firstEncounterZoomTimer - Time.deltaTime);
            }

            if (injuryFlashTimer > 0.0f)
            {
                injuryFlashTimer = Mathf.Max(0.0f, injuryFlashTimer - Time.deltaTime);
            }

            if (isInjured)
            {
                injuryRemainingTimer = Mathf.Max(0.0f, injuryRemainingTimer - Time.deltaTime);
                if (injuryRemainingTimer <= 0.0f)
                {
                    isInjured = false;
                    HUDController.Instance?.ShowMonologue(
                        ScotomaLocalization.Get("player.injury_recovered", "겨우 숨이 돌아왔어..."),
                        3.0f);
                }
            }

            if (mutationStage == PlayerMutationStage.Stage2_ShortSprintFatigue)
            {
                if (isDizzyExhausted)
                {
                    dizzinessTimer = Mathf.Max(0.0f, dizzinessTimer - Time.deltaTime);
                    float recoveryStep = dizzinessPenaltyDuration > 0.01f
                        ? (Time.deltaTime / dizzinessPenaltyDuration)
                        : 1.0f;
                    sprintFatigueNormalized = Mathf.Max(0.0f, sprintFatigueNormalized - recoveryStep);

                    if (dizzinessTimer <= 0.0f)
                    {
                        isDizzyExhausted = false;
                        sprintFatigueNormalized = 0.0f;
                    }
                }
                else if (currentlySprinting)
                {
                    float accumulateRate = maxShortSprintDuration > 0.05f ? (1.0f / maxShortSprintDuration) : 1.0f;
                    sprintFatigueNormalized = Mathf.Clamp01(sprintFatigueNormalized + accumulateRate * Time.deltaTime);

                    if (sprintFatigueNormalized >= 1.0f)
                    {
                        // 짧은 달리기 한계 도달 -> 즉시 현기증/호흡곤란 상태 진입
                        isDizzyExhausted = true;
                        isSprinting = false;
                        dizzinessTimer = dizzinessPenaltyDuration;
                    }
                }
                else if (sprintFatigueNormalized > 0.0f)
                {
                    sprintFatigueNormalized = Mathf.Max(0.0f, sprintFatigueNormalized - sprintRecoveryRate * Time.deltaTime);
                }
            }
            else
            {
                isDizzyExhausted = false;
                dizzinessTimer = 0.0f;
                sprintFatigueNormalized = 0.0f;
            }
        }

        private void UpdateNativeCrouchIfStandalone()
        {
            // Entrance_Lobby에서는 BasementMapTraversal이 웅크리기를 관리하므로, 3F/4F 등 단독 씬에서만 네이티브 Ctrl 웅크리기 처리
            if (basementTraversal != null || characterController == null) return;

            bool wantsCrouch = ScotomaInput.CrouchHeld();
            if (!wantsCrouch && isNativeCrouching)
            {
                // 경사로/계단 바닥 오검출을 막기 위해 상부 헤드룸 구간(y=0.85m~1.75m)만 검사
                float radius = Mathf.Max(0.18f, characterController.radius - 0.02f);
                Vector3 p = transform.position;
                int hitCount = Physics.OverlapCapsuleNonAlloc(
                    p + Vector3.up * 0.85f,
                    p + Vector3.up * (standingControllerHeight - radius),
                    radius,
                    crouchClearanceBuffer,
                    ~0,
                    QueryTriggerInteraction.Ignore);
                if (hitCount == crouchClearanceBuffer.Length) return;
                for (int i = 0; i < hitCount; i++)
                {
                    if (!crouchClearanceBuffer[i].transform.IsChildOf(transform)) return;
                }
            }

            if (wantsCrouch != isNativeCrouching)
            {
                isNativeCrouching = wantsCrouch;
                characterController.height = wantsCrouch ? 0.85f : standingControllerHeight;
                characterController.stepOffset = wantsCrouch ? 0.025f : standingStepOffset;
                characterController.center = wantsCrouch
                    ? new Vector3(standingControllerCenter.x, 0.425f, standingControllerCenter.z)
                    : standingControllerCenter;
                MovementSpeedMultiplier = wantsCrouch ? 0.38f : 1.0f;
            }

            if (cameraTransform != null)
            {
                float targetEyeY = isNativeCrouching ? 0.66f : baseCameraLocalY;
                float lerpSpeed = ScotomaUserSettings.ReduceMotionSickness ? 16.0f : 11.0f;
                currentCameraBaseY = Mathf.MoveTowards(currentCameraBaseY, targetEyeY, Time.deltaTime * lerpSpeed);
                Vector3 camPos = cameraTransform.localPosition;
                camPos.y = currentCameraBaseY - (isNativeCrouching ? 0.0f : currentLandingDip);
                cameraTransform.localPosition = camPos;
            }
        }

        private bool IsCrouchingInternal()
        {
            if (basementTraversal != null && basementTraversal.IsCrouched)
            {
                return true;
            }
            if (isNativeCrouching)
            {
                return true;
            }
            return MovementSpeedMultiplier < 0.90f;
        }

        /// <summary>
        /// 변이 단계별 현기증/호흡곤란 카메라 흔들림(절뚝거림), FOV 맥동 및 No-HUD 포스트프로세싱 갱신
        /// </summary>
        private void UpdateCameraAndImmersionFeedback()
        {
            if (cameraTransform == null) return;

            if (postBlinkStaggerTimer > 0.0f)
            {
                postBlinkStaggerTimer = Mathf.Max(0.0f, postBlinkStaggerTimer - Time.deltaTime);
            }

            // 현재 현기증/변이 압박 강도(0 ~ 1) 계산
            float targetDizziness = 0.0f;
            if (mutationStage == PlayerMutationStage.Stage2_ShortSprintFatigue)
            {
                if (isDizzyExhausted)
                {
                    float remainRatio = dizzinessPenaltyDuration > 0.01f
                        ? Mathf.Clamp01(dizzinessTimer / dizzinessPenaltyDuration)
                        : 0.0f;
                    targetDizziness = Mathf.Clamp01(0.35f + remainRatio * 0.65f);
                }
                else
                {
                    targetDizziness = sprintFatigueNormalized * 0.55f;
                }
            }

            if (legStiffnessTimer > 0.0f && legStiffnessFeedbackDuration > 0.01f)
            {
                float stiffnessRatio = Mathf.Clamp01(legStiffnessTimer / legStiffnessFeedbackDuration);
                targetDizziness = Mathf.Max(targetDizziness, stiffnessRatio * 0.45f);
            }

            if (mutationTransitionTimer > 0.0f)
            {
                float transitionRatio = Mathf.Clamp01(mutationTransitionTimer / 1.25f);
                targetDizziness = Mathf.Max(targetDizziness, transitionRatio * 0.75f);
            }

            // 괴물 좌우 측면 시야 노출 경계 접근 및 1회 피격 부상 유예 상태 시 No-HUD 시각 압박 반영
            float sideExposure = gazeDetector != null ? gazeDetector.SideExposureDanger : 0.0f;
            if (sideExposure > 0.01f)
            {
                targetDizziness = Mathf.Max(targetDizziness, sideExposure * 0.65f);
            }

            if (isInjured)
            {
                float remainNorm = injuryDurationTotal > 0.01f ? Mathf.Clamp01(injuryRemainingTimer / injuryDurationTotal) : 0.0f;
                float flashBoost = Mathf.Clamp01(injuryFlashTimer / 1.15f) * 0.45f;
                targetDizziness = Mathf.Max(targetDizziness, Mathf.Clamp01(0.42f + remainNorm * 0.34f + flashBoost));
            }

            currentDizzinessIntensity = Mathf.MoveTowards(currentDizzinessIntensity, targetDizziness, Time.deltaTime * 3.5f);

            // 1. 카메라 회전(Pitch/Roll) 및 호흡곤란/절뚝거림 연출 (G3-06 멀미 완화 토글 연동)
            bool reduceMotion = ScotomaUserSettings.ReduceMotionSickness;
            float motionScale = reduceMotion ? 0.15f : 1.0f;
            float extraPitch = 0.0f;
            float extraRoll = 0.0f;

            if (currentDizzinessIntensity > 0.01f)
            {
                // 거친 호흡과 현기증으로 인한 비대칭 카메라 울렁임
                float breathWave = Mathf.Sin(Time.time * 5.2f);
                float swayWave = Mathf.Cos(Time.time * 3.4f);
                extraPitch += breathWave * maxDizzyPitchSway * currentDizzinessIntensity * motionScale;
                extraRoll += swayWave * maxDizzyRollAngle * currentDizzinessIntensity * motionScale;
            }

            if (legStiffnessTimer > 0.0f && legStiffnessFeedbackDuration > 0.01f)
            {
                // 점프 불가 상태에서 Space 입력 시 다리가 굳어 내려앉는 충격 피드백
                float stiffPulse = Mathf.Sin((1.0f - (legStiffnessTimer / legStiffnessFeedbackDuration)) * Mathf.PI);
                extraPitch += stiffPulse * 3.2f * motionScale;
                extraRoll += stiffPulse * 1.4f * motionScale;
            }

            // 착지 순간 무릎 쿠션 반동(카메라 높이 침강 및 시선 미세 끄덕임) 보간
            if (targetLandingDip > 0.001f)
            {
                currentLandingDip = Mathf.Lerp(currentLandingDip, targetLandingDip, Time.deltaTime * 22.0f);
                landingDipDirty = true;
                if (Mathf.Abs(currentLandingDip - targetLandingDip) < 0.012f)
                {
                    targetLandingDip = 0.0f;
                }
            }
            else if (currentLandingDip > 0.0001f)
            {
                currentLandingDip = Mathf.MoveTowards(currentLandingDip, 0.0f, Time.deltaTime * landingDipRecoverySpeed);
                landingDipDirty = true;
            }

            if (currentLandingDip > 0.001f && landingDipAmount > 0.001f)
            {
                extraPitch += (currentLandingDip / landingDipAmount) * 1.8f;
            }

            if (landingDipDirty && !IsCrouchingInternal())
            {
                Vector3 camLocalPos = cameraTransform.localPosition;
                camLocalPos.y = baseCameraLocalY - currentLandingDip;
                cameraTransform.localPosition = camLocalPos;
                if (currentLandingDip <= 0.0001f && targetLandingDip <= 0.0001f)
                {
                    landingDipDirty = false;
                }
            }

            if (mutationStage != PlayerMutationStage.Stage0_Normal && headBobTimer > 0.0f && !IsCrouchingInternal())
            {
                // 3F/4F 변이 상태에서 걸을 때 미세하게 절뚝거리는 비대칭 걸음걸이(Limp) 연출
                float limpFactor = (mutationStage == PlayerMutationStage.Stage2_ShortSprintFatigue ? 0.85f : 0.45f) * motionScale;
                extraRoll += Mathf.Sin(headBobTimer * 0.5f) * limpFactor;
                extraPitch += Mathf.Abs(Mathf.Cos(headBobTimer * 0.5f)) * (limpFactor * 0.6f);
            }

            // (G1-07) 현 기획(정면 ±20° 맹점 접근 및 4F 주사 기습)과 충돌하던 레거시 48~55Hz Focus 카메라 흔들림 및 강제 눈깜빡임 비틀거림 제거
            cameraTransform.localRotation = Quaternion.Euler(Mathf.Clamp(pitch + extraPitch, minPitch, maxPitch), 0.0f, extraRoll);

            // 2. 카메라 FOV 연출 (3층 첫 조우 줌인 / 달리기 확장 / 현기증·호흡곤란 수축 및 맥동)
            if (playerCamera != null)
            {
                float targetFOV = defaultFOV;
                if (firstEncounterZoomTimer > 0.0f)
                {
                    float zoom = firstEncounterZoomStrength * (reduceMotion ? 0.35f : 1f);
                    targetFOV = Mathf.Lerp(defaultFOV, focusMinFOV, zoom);
                }
                else if (currentDizzinessIntensity > 0.05f)
                {
                    float pulse = reduceMotion ? 0.0f : (Mathf.Sin(Time.time * 7.5f) * 1.6f * currentDizzinessIntensity);
                    float fovStrength = reduceMotion ? (currentDizzinessIntensity * 0.22f) : currentDizzinessIntensity;
                    targetFOV = Mathf.Lerp(defaultFOV, dizzyMinFOV, fovStrength) + pulse;
                }
                else if (isSprinting)
                {
                    targetFOV = defaultFOV + (reduceMotion ? sprintFOVBoost * 0.35f : sprintFOVBoost);
                }

                if (Mathf.Abs(playerCamera.fieldOfView - targetFOV) > 0.01f)
                {
                    playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * fovTransitionSpeed);
                }
            }

            // 3. No-HUD 포스트프로세싱(핏줄 비네트, 색수차, 시야 왜곡) 및 심장박동·이명 생체음 업데이트
            UpdateNoHudVisualFeedback(currentDizzinessIntensity);
            ScotomaAudioManager.Instance?.SetPlayerBioAudioIntensity(
                currentDizzinessIntensity, sideExposure, gazeDetector != null ? gazeDetector.ListenerStereoCrossY : 0.0f);
        }

        /// <summary>
        /// 원본 맵이나 VolumeProfile 에셋을 수정하지 않고 런타임에만 동작하는 몰입형(No-HUD) 현기증 Volume을 생성합니다.
        /// </summary>
        private void InitializeRuntimeDizzinessVolume()
        {
            if (!Application.isPlaying || runtimeDizzinessVolume != null) return;

            runtimeVolumeObject = new GameObject("Player_Runtime_MutationVolume");
            runtimeVolumeObject.transform.SetParent(transform, false);

            runtimeDizzinessVolume = runtimeVolumeObject.AddComponent<Volume>();
            runtimeDizzinessVolume.isGlobal = true;
            runtimeDizzinessVolume.priority = 100.0f;
            runtimeDizzinessVolume.weight = 0.0f;

            runtimeDizzinessProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            runtimeDizzinessProfile.name = "Runtime_MutationDizziness_Profile";

            // 1. 검붉은 핏줄/호흡곤란 비네트 (Vignette)
            runtimeVignette = runtimeDizzinessProfile.Add<Vignette>(true);
            runtimeVignette.color.Override(new Color(0.28f, 0.02f, 0.03f, 1.0f));
            runtimeVignette.intensity.Override(0.54f);
            runtimeVignette.smoothness.Override(0.48f);

            // 2. 현기증 색수차 (ChromaticAberration)
            runtimeChromaticAberration = runtimeDizzinessProfile.Add<ChromaticAberration>(true);
            runtimeChromaticAberration.intensity.Override(0.75f);

            // 3. 시야 암전 및 채도 저하 (ColorAdjustments)
            runtimeColorAdjustments = runtimeDizzinessProfile.Add<ColorAdjustments>(true);
            runtimeColorAdjustments.postExposure.Override(-0.40f);
            runtimeColorAdjustments.contrast.Override(14.0f);
            runtimeColorAdjustments.saturation.Override(-38.0f);

            // 4. 어지럼증 렌즈 울렁임 (LensDistortion)
            runtimeLensDistortion = runtimeDizzinessProfile.Add<LensDistortion>(true);
            runtimeLensDistortion.intensity.Override(0.0f);
            runtimeLensDistortion.scale.Override(1.0f);

            runtimeDizzinessVolume.sharedProfile = runtimeDizzinessProfile;
            runtimeDizzinessVolume.enabled = false;
        }

        private void UpdateNoHudVisualFeedback(float intensity)
        {
            if (runtimeDizzinessVolume == null) return;

            float clamped = Mathf.Clamp01(intensity);
            bool shouldEnable = clamped > 0.001f;

            // 평상시(강도 0)에는 글로벌 Volume 자체를 비활성화하여 URP VolumeManager 블렌딩 비용 절감
            if (runtimeDizzinessVolume.enabled != shouldEnable)
            {
                runtimeDizzinessVolume.enabled = shouldEnable;
                if (!shouldEnable)
                {
                    runtimeDizzinessVolume.weight = 0.0f;
                }
            }

            if (!shouldEnable) return;

            runtimeDizzinessVolume.weight = clamped;

            bool reduceMotion = ScotomaUserSettings.ReduceMotionSickness;
            float heartPulse = reduceMotion ? 0.0f : (0.5f + 0.5f * Mathf.Sin(Time.time * 8.0f));
            if (runtimeVignette != null)
            {
                runtimeVignette.intensity.value = Mathf.Lerp(0.32f, 0.58f, clamped) + (heartPulse * 0.06f * clamped);
            }

            if (runtimeChromaticAberration != null)
            {
                runtimeChromaticAberration.intensity.value = reduceMotion ? 0.0f : 0.75f;
            }

            if (runtimeLensDistortion != null)
            {
                float wave = reduceMotion ? 0.0f : (Mathf.Sin(Time.time * 4.2f) * -0.22f * clamped);
                runtimeLensDistortion.intensity.value = wave;
            }
        }

        private void CleanupRuntimeDizzinessVolume()
        {
            if (runtimeDizzinessProfile != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(runtimeDizzinessProfile);
                }
                else
                {
                    DestroyImmediate(runtimeDizzinessProfile);
                }
                runtimeDizzinessProfile = null;
            }

            if (runtimeVolumeObject != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(runtimeVolumeObject);
                }
                else
                {
                    DestroyImmediate(runtimeVolumeObject);
                }
                runtimeVolumeObject = null;
                runtimeDizzinessVolume = null;
            }
        }

        /// <summary>
        /// 레거시 호환용 눈 깜빡임 실행 메서드
        /// </summary>
        public void TriggerBlink(bool forced = false)
        {
            if (isBlinking) return;
            activeBlinkCoroutine = StartCoroutine(BlinkRoutine(forced));
        }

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

            if (blinkOverlay != null)
            {
                blinkOverlay.alpha = 1.0f;
            }

            yield return forced ? cachedForcedBlinkWait : cachedActiveBlinkWait;

            if (blinkOverlay != null)
            {
                blinkOverlay.alpha = 0.0f;
            }

            isBlinking = false;
            isForcedBlinking = false;
            activeBlinkCoroutine = null;
        }

        /// <summary>
        /// 체크포인트 복귀/사망 리스폰 시 웅크리기·탈진·현기증·경직·착지 침강 등 일시적 이동 상태를 기립 기준으로 완전히 초기화합니다.
        /// </summary>
        public void ClearTransientMovementStates()
        {
            isNativeCrouching = false;
            MovementSpeedMultiplier = 1.0f;
            if (characterController != null)
            {
                characterController.height = standingControllerHeight;
                characterController.center = standingControllerCenter;
                characterController.stepOffset = standingStepOffset;
            }
            currentCameraBaseY = baseCameraLocalY;
            if (cameraTransform != null)
            {
                Vector3 camLocalPos = cameraTransform.localPosition;
                camLocalPos.y = baseCameraLocalY;
                cameraTransform.localPosition = camLocalPos;
            }

            isSprinting = false;
            isDizzyExhausted = false;
            sprintFatigueNormalized = 0.0f;
            currentDizzinessIntensity = 0.0f;
            dizzinessTimer = 0.0f;
            legStiffnessTimer = 0.0f;
            mutationTransitionTimer = 0.0f;
            firstEncounterZoomTimer = 0.0f;
            verticalVelocity = 0.0f;
            lastAirborneVerticalVelocity = 0.0f;
            airborneDuration = 0.0f;
            actualHorizontalSpeed = 0.0f;
            wasGrounded = true;
            currentLandingDip = 0.0f;
            targetLandingDip = 0.0f;
            landingDipDirty = false;
            UpdateNoHudVisualFeedback(0.0f);
            flashlightController?.SnapAimImmediate();
        }

        /// <summary>
        /// ResetRun 또는 R키 호출 시 메모리 상에서 플레이어 위치·변이 피로도·시각 효과를 초기 상태로 복원합니다.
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

            mutationStage = initialMutationStage;
            ClearTransientMovementStates();
            isInjured = false;
            injuryRemainingTimer = 0.0f;
            injuryFlashTimer = 0.0f;
            headBobTimer = 0.0f;
            footstepTimer = 0.12f;

            currentEyeStrain = 0.0f;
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
