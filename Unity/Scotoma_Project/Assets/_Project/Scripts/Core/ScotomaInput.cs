using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace Scotoma.Core
{
    /// <summary>
    /// 옵션 UI에서 런타임 인터랙티브 키 리바인딩을 지원하는 핵심 게임플레이 액션 식별자.
    /// </summary>
    public enum ScotomaRebindableAction
    {
        Interact = 0,
        Sprint = 1,
        Crouch = 2,
        Jump = 3,
        Flashlight = 4,
        Inventory = 5
    }

    /// <summary>
    /// Unity Input System(.inputactions) 기반 중앙 입력 어댑터 (G4-02).
    /// - 0-GC Update/FixedUpdate 폴링 (모든 InputAction 캐싱)
    /// - Keyboard & Mouse + Xbox/DualSense Gamepad 동시 지원
    /// - 런타임 키 리바인딩 및 PlayerPrefs JSON 영속 저장
    /// - InputSystemUIInputModule 자동 정합
    /// </summary>
    public static class ScotomaInput
    {
        private const string PrefBindingOverridesKey = "Scotoma_InputBindingOverrides_v1";
        private const string ResourcesRegistryPath = "Input/ScotomaInputRegistry";
        private const string ResourcesInputAssetPath = "Input/ScotomaControls";
        private const float LegacyMouseDeltaScale = 0.1f;
        private const float GamepadLookDegreesPerSecond = 72.0f;
        private const float GamepadLookDeadzone = 0.16f;

        private static InputActionAsset actionAsset;
        private static InputActionMap playerMap;
        private static InputActionMap uiMap;

        private static InputAction moveAction;
        private static InputAction lookMouseAction;
        private static InputAction lookGamepadAction;
        private static InputAction interactAction;
        private static InputAction sprintAction;
        private static InputAction crouchAction;
        private static InputAction jumpAction;
        private static InputAction flashlightAction;
        private static InputAction inventoryAction;
        private static InputAction pauseAction;
        private static InputAction primaryClickAction;
        private static InputAction secondaryCancelAction;
        private static InputAction quickResetAction;
        private static InputAction uiSubmitAction;
        private static InputAction uiNavigateAction;
        private static InputAction uiCancelAction;
        private static readonly InputAction[] breakerSlotActions = new InputAction[5];

        private static InputActionRebindingExtensions.RebindingOperation activeRebindOp;
        private static bool initialized = false;
        private static int lastRebindEndFrame = -10;

        public static event Action OnBindingsChanged;

        public static bool IsInitialized => initialized;
        public static bool IsRebinding => activeRebindOp != null;
        public static int LastRebindEndFrame => lastRebindEndFrame;

        public static InputActionAsset ActionAsset
        {
            get
            {
                EnsureInitialized();
                return actionAsset;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInitialized();
        }

        public static void EnsureInitialized()
        {
            if (initialized && actionAsset != null)
            {
                return;
            }

            ScotomaInputAssetRegistry registry = Resources.Load<ScotomaInputAssetRegistry>(ResourcesRegistryPath);
            InputActionAsset loaded = registry != null && registry.ControlsAsset != null
                ? registry.ControlsAsset
                : Resources.Load<InputActionAsset>(ResourcesInputAssetPath);
            if (loaded != null)
            {
                actionAsset = UnityEngine.Object.Instantiate(loaded);
                actionAsset.name = loaded.name + "_Runtime";
            }
            else
            {
                actionAsset = BuildFallbackActionAsset();
            }

            BindCachedActions();
            LoadSavedBindingOverrides();
            EnableAllMaps();
            initialized = true;
        }

        /// <summary>
        /// 테스트 및 에디터 검증용 명시적 Asset 주입 (기존 런타임 상태 교체).
        /// </summary>
        public static void InitializeWithAsset(InputActionAsset customAsset, bool loadPlayerPrefsOverrides = false)
        {
            Shutdown();
            actionAsset = customAsset != null ? UnityEngine.Object.Instantiate(customAsset) : BuildFallbackActionAsset();
            BindCachedActions();
            if (loadPlayerPrefsOverrides)
            {
                LoadSavedBindingOverrides();
            }
            EnableAllMaps();
            initialized = true;
        }

        public static void Shutdown()
        {
            CancelInteractiveRebind();
            if (actionAsset != null)
            {
                actionAsset.Disable();
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(actionAsset);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(actionAsset);
                }
                actionAsset = null;
            }
            playerMap = null;
            uiMap = null;
            moveAction = null;
            lookMouseAction = null;
            lookGamepadAction = null;
            interactAction = null;
            sprintAction = null;
            crouchAction = null;
            jumpAction = null;
            flashlightAction = null;
            inventoryAction = null;
            pauseAction = null;
            primaryClickAction = null;
            secondaryCancelAction = null;
            quickResetAction = null;
            uiSubmitAction = null;
            uiNavigateAction = null;
            uiCancelAction = null;
            for (int i = 0; i < breakerSlotActions.Length; i++)
            {
                breakerSlotActions[i] = null;
            }
            initialized = false;
        }

        private static void BindCachedActions()
        {
            playerMap = actionAsset.FindActionMap("Player", false);
            uiMap = actionAsset.FindActionMap("UI", false);

            if (playerMap != null)
            {
                moveAction = playerMap.FindAction("Move", false);
                lookMouseAction = playerMap.FindAction("LookMouse", false);
                lookGamepadAction = playerMap.FindAction("LookGamepad", false);
                interactAction = playerMap.FindAction("Interact", false);
                sprintAction = playerMap.FindAction("Sprint", false);
                crouchAction = playerMap.FindAction("Crouch", false);
                jumpAction = playerMap.FindAction("Jump", false);
                flashlightAction = playerMap.FindAction("Flashlight", false);
                inventoryAction = playerMap.FindAction("Inventory", false);
                pauseAction = playerMap.FindAction("Pause", false);
                primaryClickAction = playerMap.FindAction("PrimaryClick", false);
                secondaryCancelAction = playerMap.FindAction("SecondaryCancel", false);
                quickResetAction = playerMap.FindAction("QuickReset", false);
                breakerSlotActions[0] = playerMap.FindAction("BreakerSlot1", false);
                breakerSlotActions[1] = playerMap.FindAction("BreakerSlot2", false);
                breakerSlotActions[2] = playerMap.FindAction("BreakerSlot3", false);
                breakerSlotActions[3] = playerMap.FindAction("BreakerSlot4", false);
                breakerSlotActions[4] = playerMap.FindAction("BreakerSlot5", false);
            }

            if (uiMap != null)
            {
                uiSubmitAction = uiMap.FindAction("Submit", false);
                uiNavigateAction = uiMap.FindAction("Navigate", false);
                uiCancelAction = uiMap.FindAction("Cancel", false);
            }
        }

        private static void EnableAllMaps()
        {
            playerMap?.Enable();
            uiMap?.Enable();
        }

        #region 0-GC Runtime Input Queries

        public static Vector2 ReadMove()
        {
            EnsureInitialized();
            return moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        }

        public static Vector2 ReadPuzzleDirection()
        {
            Vector2 move = ReadMove();
            Vector2 navigation = uiNavigateAction != null ? uiNavigateAction.ReadValue<Vector2>() : Vector2.zero;
            return navigation.sqrMagnitude > move.sqrMagnitude ? navigation : move;
        }

        /// <summary>
        /// 마우스 델타(레거시 Mouse X/Y와 동일 감도 스케일 0.1f)와 게임패드 우측 스틱(프레임 독립 각속도)을 통합 반환합니다.
        /// </summary>
        public static Vector2 ReadLookDelta(float sensitivity)
        {
            EnsureInitialized();
            Vector2 delta = Vector2.zero;
            if (lookMouseAction != null)
            {
                Vector2 mouse = lookMouseAction.ReadValue<Vector2>();
                delta.x += mouse.x * LegacyMouseDeltaScale * sensitivity;
                delta.y += mouse.y * LegacyMouseDeltaScale * sensitivity;
            }
            if (lookGamepadAction != null)
            {
                Vector2 stick = lookGamepadAction.ReadValue<Vector2>();
                float magnitude = stick.magnitude;
                if (magnitude > GamepadLookDeadzone)
                {
                    // Preserve the maximum turn speed and ease in from the drift threshold.
                    float adjusted = Mathf.InverseLerp(GamepadLookDeadzone, 1f, magnitude);
                    float padScale = GamepadLookDegreesPerSecond * Mathf.Max(0.25f, sensitivity * 0.5f) * Time.deltaTime;
                    delta += stick * (adjusted * padScale / magnitude);
                }
            }
            return delta;
        }

        public static bool InteractPressedThisFrame()
        {
            EnsureInitialized();
            return !IsRebinding && interactAction != null && interactAction.WasPressedThisFrame();
        }

        public static bool InteractHeld()
        {
            EnsureInitialized();
            return !IsRebinding && interactAction != null && interactAction.IsPressed();
        }

        public static bool SprintHeld()
        {
            EnsureInitialized();
            return !IsRebinding && sprintAction != null && sprintAction.IsPressed();
        }

        public static bool CrouchHeld()
        {
            EnsureInitialized();
            return !IsRebinding && crouchAction != null && crouchAction.IsPressed();
        }

        public static bool JumpPressedThisFrame()
        {
            EnsureInitialized();
            return !IsRebinding && jumpAction != null && jumpAction.WasPressedThisFrame();
        }

        public static bool FlashlightPressedThisFrame()
        {
            EnsureInitialized();
            return !IsRebinding && flashlightAction != null && flashlightAction.WasPressedThisFrame();
        }

        public static bool InventoryPressedThisFrame()
        {
            EnsureInitialized();
            if (IsRebinding || Time.frameCount == lastRebindEndFrame) return false;
            return inventoryAction != null && inventoryAction.WasPressedThisFrame();
        }

        public static bool PausePressedThisFrame()
        {
            EnsureInitialized();
            if (IsRebinding || Time.frameCount == lastRebindEndFrame)
            {
                return false;
            }
            return pauseAction != null && pauseAction.WasPressedThisFrame();
        }

        public static bool PrimaryClickPressedThisFrame()
        {
            EnsureInitialized();
            return !IsRebinding && primaryClickAction != null && primaryClickAction.WasPressedThisFrame();
        }

        internal static bool IsRescueRadioKeyHeld()
        {
            EnsureInitialized();
            if (IsRebinding) return false;
            return (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
                   (jumpAction != null && jumpAction.IsPressed()) ||
                   (uiSubmitAction != null && uiSubmitAction.IsPressed()) ||
                   (interactAction != null && interactAction.IsPressed());
        }

        public static bool SecondaryCancelPressedThisFrame()
        {
            EnsureInitialized();
            if (IsRebinding || Time.frameCount == lastRebindEndFrame)
            {
                return false;
            }
            return secondaryCancelAction != null && secondaryCancelAction.WasPressedThisFrame();
        }

        public static bool QuickResetPressedThisFrame()
        {
            EnsureInitialized();
            return !IsRebinding && quickResetAction != null && quickResetAction.WasPressedThisFrame();
        }

        public static bool ConfirmStartPressedThisFrame()
        {
            EnsureInitialized();
            if (IsRebinding) return false;
            return (uiSubmitAction != null && uiSubmitAction.WasPressedThisFrame()) ||
                   (interactAction != null && interactAction.WasPressedThisFrame()) ||
                   (primaryClickAction != null && primaryClickAction.WasPressedThisFrame());
        }

        public static bool UiCancelPressedThisFrame()
        {
            EnsureInitialized();
            if (IsRebinding || Time.frameCount == lastRebindEndFrame) return false;
            return (uiCancelAction != null && uiCancelAction.WasPressedThisFrame()) ||
                   (pauseAction != null && pauseAction.WasPressedThisFrame());
        }

        /// <summary>
        /// 개발자 전용 Ctrl+Shift+R 단축키 (New Input System Keyboard 장치 직접 조회, 0-GC).
        /// </summary>
        public static bool DebugResetPressedThisFrame()
        {
            // 런타임 빌드의 개발 모드 여부를 기준으로 릴리즈 단축키를 확실히 차단한다.
            if (!Debug.isDebugBuild || IsRebinding) return false;
            Keyboard kb = Keyboard.current;
            if (kb == null) return false;
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            return ctrl && shift && kb.rKey.wasPressedThisFrame;
        }

        /// <summary>
        /// 출입 키패드의 숫자 키(상단/넘패드) 입력을 0~9로 반환합니다(미입력 시 -1).
        /// </summary>
        public static int ReadAccessKeypadDigitPressedThisFrame()
        {
            if (IsRebinding) return -1;
            Keyboard kb = Keyboard.current;
            if (kb == null) return -1;
            if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) return 0;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 4;
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) return 5;
            if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) return 6;
            if (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame) return 7;
            if (kb.digit8Key.wasPressedThisFrame || kb.numpad8Key.wasPressedThisFrame) return 8;
            if (kb.digit9Key.wasPressedThisFrame || kb.numpad9Key.wasPressedThisFrame) return 9;
            return -1;
        }

        public static bool AccessKeypadBackspacePressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            return !IsRebinding && kb != null && kb.backspaceKey.wasPressedThisFrame;
        }

        public static bool AccessKeypadSubmitPressedThisFrame()
        {
            Keyboard kb = Keyboard.current;
            return !IsRebinding && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
        }

        public static int ReadBreakerSlotPressedThisFrame(int maxActiveSlots)
        {
            EnsureInitialized();
            if (IsRebinding) return -1;
            int limit = Mathf.Min(maxActiveSlots, breakerSlotActions.Length);
            for (int i = 0; i < limit; i++)
            {
                InputAction slot = breakerSlotActions[i];
                if (slot != null && slot.WasPressedThisFrame())
                {
                    return i;
                }
            }
            return -1;
        }

        #endregion

        #region Interactive Rebinding & Persistence

        public static InputAction GetRebindableAction(ScotomaRebindableAction target)
        {
            EnsureInitialized();
            switch (target)
            {
                case ScotomaRebindableAction.Interact: return interactAction;
                case ScotomaRebindableAction.Sprint: return sprintAction;
                case ScotomaRebindableAction.Crouch: return crouchAction;
                case ScotomaRebindableAction.Jump: return jumpAction;
                case ScotomaRebindableAction.Flashlight: return flashlightAction;
                case ScotomaRebindableAction.Inventory: return inventoryAction;
                default: return null;
            }
        }

        public static string GetRebindableActionLabel(ScotomaRebindableAction target)
        {
            switch (target)
            {
                case ScotomaRebindableAction.Interact: return "상호작용 / 줍기";
                case ScotomaRebindableAction.Sprint: return "달리기 (Shift)";
                case ScotomaRebindableAction.Crouch: return "웅크리기 (Ctrl)";
                case ScotomaRebindableAction.Jump: return "점프 (Space)";
                case ScotomaRebindableAction.Flashlight: return "손전등 점등/소등";
                case ScotomaRebindableAction.Inventory: return "인벤토리 / 단서 열기 (Q)";
                default: return target.ToString();
            }
        }

        public static int GetPrimaryKeyboardBindingIndex(InputAction action)
        {
            if (action == null) return -1;
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].isComposite || bindings[i].isPartOfComposite) continue;
                string groups = bindings[i].groups;
                if (!string.IsNullOrEmpty(groups) && groups.IndexOf("Keyboard", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return i;
                }
            }
            return bindings.Count > 0 ? 0 : -1;
        }

        public static string GetBindingDisplayName(ScotomaRebindableAction target)
        {
            InputAction action = GetRebindableAction(target);
            if (action == null) return "-";
            int idx = GetPrimaryKeyboardBindingIndex(action);
            if (idx < 0) return "-";
            string display = action.GetBindingDisplayString(idx);
            return string.IsNullOrEmpty(display) ? "-" : display.ToUpperInvariant();
        }

        public static void StartInteractiveRebind(ScotomaRebindableAction target, Action<bool, string> onComplete)
        {
            EnsureInitialized();
            CancelInteractiveRebind();

            InputAction action = GetRebindableAction(target);
            int bindingIndex = GetPrimaryKeyboardBindingIndex(action);
            if (action == null || bindingIndex < 0)
            {
                onComplete?.Invoke(false, "-");
                return;
            }

            action.Disable();
            activeRebindOp = action.PerformInteractiveRebinding(bindingIndex)
                .WithCancelingThrough("<Keyboard>/escape")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithControlsExcluding("<Gamepad>/leftStick")
                .WithControlsExcluding("<Gamepad>/rightStick")
                .OnMatchWaitForAnother(0.08f)
                .OnCancel(op =>
                {
                    FinishRebindOperation(action, false, target, onComplete);
                })
                .OnComplete(op =>
                {
                    SaveBindingOverrides();
                    FinishRebindOperation(action, true, target, onComplete);
                });

            activeRebindOp.Start();
        }

        public static void CancelInteractiveRebind()
        {
            if (activeRebindOp != null)
            {
                activeRebindOp.Cancel();
                activeRebindOp?.Dispose();
                activeRebindOp = null;
            }
        }

        private static void FinishRebindOperation(InputAction action, bool succeeded, ScotomaRebindableAction target, Action<bool, string> onComplete)
        {
            if (activeRebindOp != null)
            {
                activeRebindOp.Dispose();
                activeRebindOp = null;
            }
            action?.Enable();
            lastRebindEndFrame = Time.frameCount;

            string display = GetBindingDisplayName(target);
            if (succeeded)
            {
                OnBindingsChanged?.Invoke();
            }
            onComplete?.Invoke(succeeded, display);
        }

        public static void ResetAllBindings()
        {
            EnsureInitialized();
            CancelInteractiveRebind();
            if (actionAsset != null)
            {
                actionAsset.RemoveAllBindingOverrides();
            }
            PlayerPrefs.DeleteKey(PrefBindingOverridesKey);
            PlayerPrefs.Save();
            OnBindingsChanged?.Invoke();
        }

        public static string ExportBindingOverridesJson()
        {
            EnsureInitialized();
            return actionAsset != null ? actionAsset.SaveBindingOverridesAsJson() : string.Empty;
        }

        public static void ImportBindingOverridesJson(string json, bool persistToPlayerPrefs = false)
        {
            EnsureInitialized();
            if (actionAsset == null) return;
            actionAsset.RemoveAllBindingOverrides();
            if (!string.IsNullOrEmpty(json))
            {
                actionAsset.LoadBindingOverridesFromJson(json);
            }
            if (persistToPlayerPrefs)
            {
                SaveBindingOverrides();
            }
            OnBindingsChanged?.Invoke();
        }

        private static void SaveBindingOverrides()
        {
            if (actionAsset == null) return;
            string json = actionAsset.SaveBindingOverridesAsJson();
            PlayerPrefs.SetString(PrefBindingOverridesKey, json);
            PlayerPrefs.Save();
        }

        private static void LoadSavedBindingOverrides()
        {
            if (actionAsset == null) return;
            string json = PlayerPrefs.GetString(PrefBindingOverridesKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    actionAsset.LoadBindingOverridesFromJson(json);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[ScotomaInput] 저장된 키 바인딩 오버라이드 로드 실패로 기본값을 복원합니다: {ex.Message}");
                    actionAsset.RemoveAllBindingOverrides();
                }
            }
        }

        #endregion

        #region EventSystem InputSystemUIInputModule Helper

        /// <summary>
        /// 모든 씬의 EventSystem이 Legacy StandaloneInputModule 대신 InputSystemUIInputModule을 사용하도록 보장합니다.
        /// </summary>
        public static void EnsureEventSystemInputModule()
        {
            EventSystem es = EventSystem.current != null
                ? EventSystem.current
                : UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("Scotoma_RuntimeEventSystem");
                es = esObj.AddComponent<EventSystem>();
            }

            StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null)
            {
                legacy.enabled = false;
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(legacy);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(legacy);
                }
            }

            InputSystemUIInputModule uiModule = es.GetComponent<InputSystemUIInputModule>();
            if (uiModule == null)
            {
                uiModule = es.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            if (uiModule.actionsAsset == null)
            {
                uiModule.AssignDefaultActions();
            }
        }

        #endregion

        #region Programmatic Fallback (Identical to ScotomaControls.inputactions)

        private static InputActionAsset BuildFallbackActionAsset()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "ScotomaControls_Fallback";

            InputActionMap pMap = new InputActionMap("Player");
            InputAction move = pMap.AddAction("Move", InputActionType.Value);
            move.expectedControlType = "Vector2";
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", groups: "Keyboard&Mouse")
                .With("Down", "<Keyboard>/s", groups: "Keyboard&Mouse")
                .With("Left", "<Keyboard>/a", groups: "Keyboard&Mouse")
                .With("Right", "<Keyboard>/d", groups: "Keyboard&Mouse");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow", groups: "Keyboard&Mouse")
                .With("Down", "<Keyboard>/downArrow", groups: "Keyboard&Mouse")
                .With("Left", "<Keyboard>/leftArrow", groups: "Keyboard&Mouse")
                .With("Right", "<Keyboard>/rightArrow", groups: "Keyboard&Mouse");
            move.AddBinding("<Gamepad>/leftStick", groups: "Gamepad", processors: "StickDeadzone(min=0.125)");

            InputAction lookMouse = pMap.AddAction("LookMouse", InputActionType.Value, "<Mouse>/delta", groups: "Keyboard&Mouse");
            lookMouse.expectedControlType = "Vector2";
            InputAction lookGamepad = pMap.AddAction("LookGamepad", InputActionType.Value, "<Gamepad>/rightStick", groups: "Gamepad", processors: "StickDeadzone(min=0.15)");
            lookGamepad.expectedControlType = "Vector2";

            InputAction interact = pMap.AddAction("Interact", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e", groups: "Keyboard&Mouse");
            interact.AddBinding("<Gamepad>/buttonWest", groups: "Gamepad");

            InputAction sprint = pMap.AddAction("Sprint", InputActionType.Button);
            sprint.AddBinding("<Keyboard>/leftShift", groups: "Keyboard&Mouse");
            sprint.AddBinding("<Keyboard>/rightShift", groups: "Keyboard&Mouse");
            sprint.AddBinding("<Gamepad>/leftStickPress", groups: "Gamepad");

            InputAction crouch = pMap.AddAction("Crouch", InputActionType.Button);
            crouch.AddBinding("<Keyboard>/leftCtrl", groups: "Keyboard&Mouse");
            crouch.AddBinding("<Keyboard>/rightCtrl", groups: "Keyboard&Mouse");
            crouch.AddBinding("<Gamepad>/buttonEast", groups: "Gamepad");

            InputAction jump = pMap.AddAction("Jump", InputActionType.Button);
            jump.AddBinding("<Keyboard>/space", groups: "Keyboard&Mouse");
            jump.AddBinding("<Gamepad>/buttonSouth", groups: "Gamepad");

            InputAction flashlight = pMap.AddAction("Flashlight", InputActionType.Button);
            flashlight.AddBinding("<Keyboard>/f", groups: "Keyboard&Mouse");
            flashlight.AddBinding("<Gamepad>/buttonNorth", groups: "Gamepad");

            InputAction inventory = pMap.AddAction("Inventory", InputActionType.Button);
            inventory.AddBinding("<Keyboard>/q", groups: "Keyboard&Mouse");
            inventory.AddBinding("<Gamepad>/dpad/up", groups: "Gamepad");

            InputAction pause = pMap.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape", groups: "Keyboard&Mouse");
            pause.AddBinding("<Gamepad>/start", groups: "Gamepad");

            InputAction primaryClick = pMap.AddAction("PrimaryClick", InputActionType.Button);
            primaryClick.AddBinding("<Mouse>/leftButton", groups: "Keyboard&Mouse");
            primaryClick.AddBinding("<Gamepad>/rightTrigger", groups: "Gamepad");

            InputAction secondaryCancel = pMap.AddAction("SecondaryCancel", InputActionType.Button);
            secondaryCancel.AddBinding("<Keyboard>/escape", groups: "Keyboard&Mouse");
            secondaryCancel.AddBinding("<Keyboard>/tab", groups: "Keyboard&Mouse");
            secondaryCancel.AddBinding("<Mouse>/rightButton", groups: "Keyboard&Mouse");
            secondaryCancel.AddBinding("<Gamepad>/buttonEast", groups: "Gamepad");

            InputAction quickReset = pMap.AddAction("QuickReset", InputActionType.Button);
            quickReset.AddBinding("<Keyboard>/r", groups: "Keyboard&Mouse");
            quickReset.AddBinding("<Gamepad>/select", groups: "Gamepad");

            for (int i = 0; i < 5; i++)
            {
                int num = i + 1;
                InputAction slot = pMap.AddAction("BreakerSlot" + num, InputActionType.Button);
                slot.AddBinding($"<Keyboard>/{num}", groups: "Keyboard&Mouse");
                slot.AddBinding($"<Keyboard>/numpad{num}", groups: "Keyboard&Mouse");
            }

            InputActionMap uMap = new InputActionMap("UI");
            InputAction submit = uMap.AddAction("Submit", InputActionType.Button);
            submit.AddBinding("<Keyboard>/enter", groups: "Keyboard&Mouse");
            submit.AddBinding("<Keyboard>/numpadEnter", groups: "Keyboard&Mouse");
            submit.AddBinding("<Keyboard>/space", groups: "Keyboard&Mouse");
            submit.AddBinding("<Gamepad>/buttonSouth", groups: "Gamepad");

            InputAction cancel = uMap.AddAction("Cancel", InputActionType.Button);
            cancel.AddBinding("<Keyboard>/escape", groups: "Keyboard&Mouse");
            cancel.AddBinding("<Gamepad>/buttonEast", groups: "Gamepad");

            asset.AddActionMap(pMap);
            asset.AddActionMap(uMap);
            return asset;
        }

        #endregion
    }
}
