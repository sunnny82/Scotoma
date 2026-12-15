using UnityEngine;
using UnityEngine.EventSystems;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.UI;

namespace Scotoma.Player
{
    /// <summary>
    /// 1·2차 정전 및 어두운 구역 탐색용 [F] 토글 무한 손전등 컨트롤러.
    /// 카메라를 따라 움직이는 스포트라이트와 근거리 보조광으로 구성되며,
    /// 괴물 측면 시야 감지 거리 연동(점등 시 원거리 노출 / 소등 시 은신 유리)의 단일 진실 공급원 역할을 합니다.
    /// </summary>
    public sealed class PlayerFlashlightController : MonoBehaviour
    {
        private static PlayerFlashlightController activeInstance;
        public static PlayerFlashlightController ActiveInstance => activeInstance;
        public static bool IsAnyFlashlightOn => activeInstance != null && activeInstance.isFlashlightOn;

        [Header("Flashlight Settings")]
        [SerializeField] private float spotRange = 24.0f;
        [SerializeField] private float outerSpotAngle = 56.0f;
        [SerializeField] private float innerSpotAngle = 28.0f;
        [SerializeField] private float baseSpotIntensity = 36.0f;
        [SerializeField] private float baseCloseFillIntensity = 1.65f;
        [SerializeField] private Color beamColor = new Color(0.98f, 0.94f, 0.85f);
        [SerializeField] private float aimFollowSpeed = 16.0f;

        private PlayerController player;
        private BasementMapTraversal basementTraversal;
        private Camera playerCamera;
        private Transform rigTransform;
        private Light mainSpotLight;
        private Light closeFillLight;

        private bool isFlashlightOn = false;
        private bool isEmergencyFlutterMode = false;
        private float flutterSeed = 0.0f;
        private Quaternion smoothedRigWorldRot = Quaternion.identity;
        private bool rigInitialized = false;
        private bool subscribedToLobbyPower = false;

        public bool IsOn => isFlashlightOn;
        public float CurrentSpotIntensity => mainSpotLight != null && mainSpotLight.enabled ? mainSpotLight.intensity : 0.0f;

        private void Awake()
        {
            activeInstance = this;
            player = GetComponent<PlayerController>();
            basementTraversal = GetComponent<BasementMapTraversal>();
            playerCamera = GetComponentInChildren<Camera>();
            if (playerCamera == null)
            {
                playerCamera = Camera.main;
            }

            BuildFlashlightRig();
            ApplyPowerDrivenDefaultState();
        }

        private void OnEnable()
        {
            activeInstance = this;
            EnsureSubscribedToLobbyPower();
        }

        private void OnDisable()
        {
            if (subscribedToLobbyPower && LobbyPowerAndPuzzleController.Instance != null)
            {
                LobbyPowerAndPuzzleController.Instance.OnPowerStateChanged -= HandlePowerStateChanged;
            }
            subscribedToLobbyPower = false;
        }

        private void EnsureSubscribedToLobbyPower()
        {
            if (subscribedToLobbyPower) return;
            LobbyPowerAndPuzzleController lobby = LobbyPowerAndPuzzleController.Instance;
            if (lobby == null) return;
            lobby.OnPowerStateChanged -= HandlePowerStateChanged;
            lobby.OnPowerStateChanged += HandlePowerStateChanged;
            subscribedToLobbyPower = true;
        }

        public void SnapAimImmediate()
        {
            if (playerCamera == null) return;
            smoothedRigWorldRot = playerCamera.transform.rotation;
            rigInitialized = true;
            if (rigTransform != null)
            {
                rigTransform.rotation = smoothedRigWorldRot;
            }
        }

        private void OnDestroy()
        {
            if (activeInstance == this)
            {
                activeInstance = null;
            }
        }

        private void Update()
        {
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
                if (playerCamera == null) return;
                if (rigTransform != null)
                {
                    rigTransform.SetParent(playerCamera.transform, false);
                }
            }

            if (!subscribedToLobbyPower)
            {
                EnsureSubscribedToLobbyPower();
            }

            HandleToggleInput();
            UpdateBeam();
        }

        private void HandleToggleInput()
        {
            if (player == null) return;
            bool climbingLadder = basementTraversal != null && basementTraversal.IsClimbingLadder;
            if ((!player.CanMove && !climbingLadder) || player.IsForcedLookActive) return;
            if (Cursor.lockState != CursorLockMode.Locked) return;
            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame) return;
            if (PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame) return;
            if (BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame) return;
            if (InventoryUI.IsOpen || Time.frameCount == InventoryUI.LastClosedFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            if (ScotomaInput.FlashlightPressedThisFrame())
            {
                ToggleFlashlight();
            }
        }

        public void ToggleFlashlight()
        {
            SetFlashlightOn(!isFlashlightOn, true);
        }

        public void SetFlashlightOn(bool on, bool playSfx = true)
        {
            bool changed = isFlashlightOn != on;
            isFlashlightOn = on;

            if (mainSpotLight != null)
            {
                mainSpotLight.enabled = on;
                mainSpotLight.intensity = on ? baseSpotIntensity : 0.0f;
            }
            if (closeFillLight != null)
            {
                closeFillLight.enabled = on;
                closeFillLight.intensity = on ? baseCloseFillIntensity : 0.0f;
            }

            if (changed && playSfx)
            {
                ScotomaAudioManager.Instance?.PlaySfx2D(
                    ScotomaSfxId.BreakerToggle,
                    0.34f,
                    on ? 1.28f : 1.02f,
                    on ? 1.36f : 1.10f);
            }
        }

        public void SyncForPowerState(FacilityPowerState powerState, bool autoToggleOnBlackout)
        {
            isEmergencyFlutterMode = powerState == FacilityPowerState.SecondBlackout_Emergency;
            if (autoToggleOnBlackout &&
                (powerState == FacilityPowerState.InitialBlackout ||
                 powerState == FacilityPowerState.SecondBlackout_Emergency))
            {
                SetFlashlightOn(true, false);
            }
        }

        private void ApplyPowerDrivenDefaultState()
        {
            FacilityPowerState state = FacilityPowerState.InitialBlackout;
            if (FloorTransitionManager.Instance != null)
            {
                state = FloorTransitionManager.Instance.Progress.PowerState;
            }
            else if (LobbyPowerAndPuzzleController.Instance != null)
            {
                state = LobbyPowerAndPuzzleController.Instance.CurrentPowerState;
            }

            isEmergencyFlutterMode = state == FacilityPowerState.SecondBlackout_Emergency;
            bool shouldStartOn = state == FacilityPowerState.InitialBlackout ||
                                 state == FacilityPowerState.SecondBlackout_Emergency;
            SetFlashlightOn(shouldStartOn, false);
        }

        private void HandlePowerStateChanged(FacilityPowerState newState)
        {
            isEmergencyFlutterMode = newState == FacilityPowerState.SecondBlackout_Emergency;
            if (newState == FacilityPowerState.SecondBlackout_Emergency && !isFlashlightOn)
            {
                SetFlashlightOn(true, true);
            }
        }

        private void UpdateBeam()
        {
            if (rigTransform == null || playerCamera == null) return;

            Quaternion targetWorldRot = playerCamera.transform.rotation;
            if (!rigInitialized)
            {
                smoothedRigWorldRot = targetWorldRot;
                rigInitialized = true;
            }
            else
            {
                float t = 1.0f - Mathf.Exp(-aimFollowSpeed * Time.deltaTime);
                smoothedRigWorldRot = Quaternion.Slerp(smoothedRigWorldRot, targetWorldRot, t);
            }

            rigTransform.rotation = smoothedRigWorldRot;

            if (!isFlashlightOn) return;

            if (mainSpotLight != null)
            {
                float flutter = 1.0f;
                if (isEmergencyFlutterMode)
                {
                    flutterSeed += Time.deltaTime * 14.0f;
                    float pulse = Mathf.Sin(flutterSeed) * Mathf.Cos(flutterSeed * 2.3f);
                    if (pulse > 0.86f)
                    {
                        flutter = 0.72f;
                    }
                }
                mainSpotLight.intensity = baseSpotIntensity * flutter;
            }
        }

        private void BuildFlashlightRig()
        {
            if (playerCamera == null || rigTransform != null) return;

            GameObject rigObj = new GameObject("Runtime_Player_FlashlightRig");
            rigObj.transform.SetParent(playerCamera.transform, false);
            rigObj.transform.localPosition = Vector3.zero;
            rigObj.transform.localRotation = Quaternion.identity;
            rigTransform = rigObj.transform;

            // 1. 주 스포트라이트 (벽 관통 빛샘 방지용 바이어스/니어플레인 보정)
            GameObject spotObj = new GameObject("Flashlight_MainSpot");
            spotObj.transform.SetParent(rigTransform, false);
            spotObj.transform.localPosition = new Vector3(0.05f, -0.06f, 0.16f);
            spotObj.transform.localRotation = Quaternion.identity;

            mainSpotLight = spotObj.AddComponent<Light>();
            mainSpotLight.type = LightType.Spot;
            mainSpotLight.range = spotRange;
            mainSpotLight.spotAngle = outerSpotAngle;
            mainSpotLight.innerSpotAngle = innerSpotAngle;
            mainSpotLight.intensity = baseSpotIntensity;
            mainSpotLight.color = beamColor;
            mainSpotLight.shadows = LightShadows.Soft;
            mainSpotLight.shadowBias = 0.045f;
            mainSpotLight.shadowNormalBias = 0.25f;
            mainSpotLight.shadowNearPlane = 0.16f;

            // 2. 근거리 주변 산란 보조광 (바로 앞 바닥·책상·단서 가독성 확보)
            GameObject fillObj = new GameObject("Flashlight_CloseFill");
            fillObj.transform.SetParent(rigTransform, false);
            fillObj.transform.localPosition = new Vector3(0.06f, -0.08f, 0.28f);

            closeFillLight = fillObj.AddComponent<Light>();
            closeFillLight.type = LightType.Point;
            closeFillLight.range = 3.6f;
            closeFillLight.intensity = baseCloseFillIntensity;
            closeFillLight.color = beamColor;
            closeFillLight.shadows = LightShadows.None;
        }
    }
}
