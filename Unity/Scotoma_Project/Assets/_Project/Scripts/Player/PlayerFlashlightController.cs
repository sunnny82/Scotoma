using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.UI;

namespace Scotoma.Player
{
    /// <summary>
    /// 1·2차 정전 및 어두운 구역 탐색용 [F] 토글 무한 손전등 컨트롤러.
    /// URP SpotLight + 근거리 보조 Fill + 1인칭 경량 택티컬 뷰모델로 구성되며,
    /// 괴물 측면 시야 감지 거리 연동(점등 시 원거리 노출 / 소등 시 은신 유리)의 단일 진실 공급원 역할을 합니다.
    /// </summary>
    public sealed class PlayerFlashlightController : MonoBehaviour
    {
        private static PlayerFlashlightController activeInstance;
        public static PlayerFlashlightController ActiveInstance => activeInstance;
        public static bool IsAnyFlashlightOn => activeInstance != null && activeInstance.isFlashlightOn;

        [Header("Flashlight Settings")]
        [SerializeField] private KeyCode toggleKey = KeyCode.F;
        [SerializeField] private float spotRange = 24.0f;
        [SerializeField] private float outerSpotAngle = 56.0f;
        [SerializeField] private float innerSpotAngle = 28.0f;
        [SerializeField] private float baseSpotIntensity = 36.0f;
        [SerializeField] private float baseCloseFillIntensity = 1.65f;
        [SerializeField] private Color beamColor = new Color(0.98f, 0.94f, 0.85f);
        [SerializeField] private float aimFollowSpeed = 16.0f;

        private PlayerController player;
        private Camera playerCamera;
        private Transform rigTransform;
        private Transform viewModelRoot;
        private Light mainSpotLight;
        private Light closeFillLight;
        private Material bodyMaterial;
        private Material gripMaterial;
        private Material lensMaterial;
        private Material indicatorMaterial;

        private bool isFlashlightOn = false;
        private bool isEmergencyFlutterMode = false;
        private float bobPhase = 0.0f;
        private float flutterSeed = 0.0f;
        private Quaternion smoothedRigWorldRot = Quaternion.identity;
        private bool rigInitialized = false;

        public bool IsOn => isFlashlightOn;
        public float CurrentSpotIntensity => mainSpotLight != null && mainSpotLight.enabled ? mainSpotLight.intensity : 0.0f;

        private void Awake()
        {
            activeInstance = this;
            player = GetComponent<PlayerController>();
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
            if (LobbyPowerAndPuzzleController.Instance != null)
            {
                LobbyPowerAndPuzzleController.Instance.OnPowerStateChanged += HandlePowerStateChanged;
            }
        }

        private void OnDisable()
        {
            if (LobbyPowerAndPuzzleController.Instance != null)
            {
                LobbyPowerAndPuzzleController.Instance.OnPowerStateChanged -= HandlePowerStateChanged;
            }
        }

        private void OnDestroy()
        {
            if (activeInstance == this)
            {
                activeInstance = null;
            }
            if (bodyMaterial != null) Destroy(bodyMaterial);
            if (gripMaterial != null) Destroy(gripMaterial);
            if (lensMaterial != null) Destroy(lensMaterial);
            if (indicatorMaterial != null) Destroy(indicatorMaterial);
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

            if (LobbyPowerAndPuzzleController.Instance != null)
            {
                // 부트스트랩 순서 차이로 OnEnable에서 놓친 경우 안전 재구독
                LobbyPowerAndPuzzleController.Instance.OnPowerStateChanged -= HandlePowerStateChanged;
                LobbyPowerAndPuzzleController.Instance.OnPowerStateChanged += HandlePowerStateChanged;
            }

            HandleToggleInput();
            UpdateHandMotionAndBeam();
        }

        private void HandleToggleInput()
        {
            if (player == null || !player.CanMove) return;
            if (Cursor.lockState != CursorLockMode.Locked) return;
            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame) return;
            if (PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame) return;
            if (BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            if (Input.GetKeyDown(toggleKey))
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
            if (viewModelRoot != null)
            {
                viewModelRoot.gameObject.SetActive(on);
            }
            if (lensMaterial != null)
            {
                lensMaterial.SetColor("_EmissionColor", on ? new Color(1.6f, 1.48f, 1.24f) : Color.black);
            }
            if (indicatorMaterial != null)
            {
                indicatorMaterial.SetColor("_EmissionColor", on ? new Color(0.18f, 0.95f, 0.45f) : new Color(0.25f, 0.04f, 0.04f));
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

        private void UpdateHandMotionAndBeam()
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

            float moveSpeed = player != null ? (player.IsSprinting ? 11.5f : 6.2f) : 0.0f;
            bool moving = player != null && player.CanMove &&
                          (Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f);
            if (moving)
            {
                bobPhase += Time.deltaTime * moveSpeed;
            }
            else
            {
                bobPhase += Time.deltaTime * 1.4f;
            }

            if (viewModelRoot != null)
            {
                float bobX = Mathf.Sin(bobPhase) * (moving ? 0.008f : 0.0018f);
                float bobY = Mathf.Abs(Mathf.Cos(bobPhase)) * (moving ? -0.007f : -0.0015f);
                viewModelRoot.localPosition = new Vector3(0.24f + bobX, -0.22f + bobY, 0.34f);
            }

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

            // 3. 경량 1인칭 택티컬 손전등 뷰모델 (충돌·그림자 없음)
            BuildHandheldViewModel();
        }

        private void BuildHandheldViewModel()
        {
            GameObject root = new GameObject("Flashlight_ViewModel");
            root.transform.SetParent(rigTransform, false);
            root.transform.localPosition = new Vector3(0.24f, -0.22f, 0.34f);
            root.transform.localRotation = Quaternion.Euler(4.0f, -8.0f, 0.0f);
            viewModelRoot = root.transform;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            bodyMaterial = CreateMat(urpLit, "Runtime_M_Flashlight_Body", new Color(0.11f, 0.12f, 0.13f), 0.72f, 0.42f, Color.black);
            gripMaterial = CreateMat(urpLit, "Runtime_M_Flashlight_Grip", new Color(0.06f, 0.06f, 0.07f), 0.10f, 0.18f, Color.black);
            lensMaterial = CreateMat(urpLit, "Runtime_M_Flashlight_Lens", new Color(0.95f, 0.92f, 0.84f), 0.10f, 0.92f, new Color(1.6f, 1.48f, 1.24f));
            indicatorMaterial = CreateMat(urpLit, "Runtime_M_Flashlight_LED", new Color(0.15f, 0.85f, 0.38f), 0.0f, 0.6f, new Color(0.18f, 0.95f, 0.45f));

            CreatePart(viewModelRoot, PrimitiveType.Cylinder, "Body", new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.036f, 0.095f, 0.036f), Quaternion.Euler(90.0f, 0.0f, 0.0f), bodyMaterial);
            CreatePart(viewModelRoot, PrimitiveType.Cylinder, "Grip", new Vector3(0.0f, 0.0f, -0.025f), new Vector3(0.040f, 0.055f, 0.040f), Quaternion.Euler(90.0f, 0.0f, 0.0f), gripMaterial);
            CreatePart(viewModelRoot, PrimitiveType.Cylinder, "HeadBezel", new Vector3(0.0f, 0.0f, 0.088f), new Vector3(0.048f, 0.026f, 0.048f), Quaternion.Euler(90.0f, 0.0f, 0.0f), bodyMaterial);
            CreatePart(viewModelRoot, PrimitiveType.Cylinder, "Lens", new Vector3(0.0f, 0.0f, 0.112f), new Vector3(0.040f, 0.004f, 0.040f), Quaternion.Euler(90.0f, 0.0f, 0.0f), lensMaterial);
            CreatePart(viewModelRoot, PrimitiveType.Cube, "PowerSwitch", new Vector3(0.0f, 0.021f, 0.042f), new Vector3(0.011f, 0.008f, 0.018f), Quaternion.identity, gripMaterial);
            CreatePart(viewModelRoot, PrimitiveType.Sphere, "StatusLED", new Vector3(0.0f, 0.022f, 0.022f), new Vector3(0.006f, 0.006f, 0.006f), Quaternion.identity, indicatorMaterial);
        }

        private static Material CreateMat(Shader shader, string name, Color color, float metallic, float smoothness, Color emission)
        {
            Material mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            return mat;
        }

        private static void CreatePart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            if (go.TryGetComponent<Renderer>(out Renderer r))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }
}
