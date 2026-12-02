using System;
using System.Collections.Generic;
using UnityEngine;
using Scotoma.Audio;

namespace Scotoma.Core
{
    /// <summary>
    /// 환경 설정 모달의 기능별 탭 분류 (탭 전환 및 탭 한정 기본값 복원 SSOT).
    /// </summary>
    public enum ScotomaSettingsCategory
    {
        GameplayLanguageDiagnostics = 0,
        Accessibility = 1,
        DisplayGraphics = 2,
        Audio = 3,
        Controls = 4,
        KeyBindings = 5
    }

    /// <summary>
    /// 환경 설정 창 진입 시점의 저장 상태를 보관하여 미저장 되돌리기(A안)를 지원하는 스냅샷 구조체.
    /// </summary>
    public struct ScotomaSettingsSnapshot
    {
        public ScotomaDifficultyLevel Difficulty;
        public ScotomaLanguage Language;
        public bool ShowSpeedrunTimer;
        public bool CrashDiagnosticsEnabled;

        public bool ReduceMotionSickness;
        public ScotomaColorblindMode ColorblindMode;
        public bool ClosedCaptionsEnabled;
        public bool ShowContextPrompts;
        public bool OnboardingHintsEnabled;
        public bool ShowMinimalHud;

        public int TargetDisplayIndex;
        public int ResolutionWidth;
        public int ResolutionHeight;
        public FullScreenMode WindowMode;
        public bool VSyncEnabled;
        public int TargetFpsCap;
        public int QualityLevel;
        public float BrightnessExposure;

        public float MasterVolume;
        public float SfxVolume;
        public float AmbienceVolume;

        public float MouseSensitivity;
        public float FieldOfView;
        public bool InvertY;

        public string KeyBindingOverridesJson;
    }

    /// <summary>
    /// 색각 보정 및 고대비 기호 팔레트 프리셋 (G3-06 접근성).
    /// </summary>
    public enum ScotomaColorblindMode
    {
        Off = 0,
        DeuteranopiaProtanopia = 1,
        Tritanopia = 2,
        HighContrast = 3
    }

    /// <summary>
    /// 타이틀 메뉴와 인게임 일시정지·환경 설정 화면이 공유하는 단일 사용자 설정 저장소(PlayerPrefs 영구 저장).
    /// 마우스 감도, 시야각(FOV), Y축 반전, 오디오 볼륨 3종, PC 디스플레이·그래픽 및 접근성·온보딩 옵션을 실시간 동기화합니다.
    /// </summary>
    public static class ScotomaUserSettings
    {
        private const string PrefMouseSensitivity = "Scotoma_MouseSensitivity";
        private const string PrefFieldOfView = "Scotoma_FieldOfView";
        private const string PrefInvertY = "Scotoma_InvertY";
        private const string PrefResWidth = "Scotoma_ResWidth";
        private const string PrefResHeight = "Scotoma_ResHeight";
        private const string PrefWindowMode = "Scotoma_WindowMode";
        private const string PrefVSync = "Scotoma_VSync";
        private const string PrefFpsCap = "Scotoma_FpsCap";
        private const string PrefQualityLevel = "Scotoma_QualityLevel";
        private const string PrefBrightness = "Scotoma_BrightnessExposure";
        private const string PrefDifficulty = "Scotoma_DifficultyLevel";
        private const string PrefTargetDisplay = "Scotoma_TargetDisplay";
        private const string PrefReduceMotionSickness = "Scotoma_ReduceMotionSickness";
        private const string PrefColorblindMode = "Scotoma_ColorblindMode";
        private const string PrefClosedCaptions = "Scotoma_ClosedCaptions";
        private const string PrefShowContextPrompts = "Scotoma_ShowContextPrompts";
        private const string PrefOnboardingHints = "Scotoma_OnboardingHints";
        private const string PrefShowMinimalHud = "Scotoma_ShowMinimalHud";
        private const string PrefLanguage = "Scotoma_Language";
        private const string PrefCrashDiagnostics = "Scotoma_CrashDiagnosticsOptIn";
        private const string PrefShowSpeedrunTimer = "Scotoma_ShowSpeedrunTimer";

        public const float DefaultMouseSensitivity = 2.0f;
        public const float MinMouseSensitivity = 0.4f;
        public const float MaxMouseSensitivity = 5.0f;

        public const float DefaultFieldOfView = 75.0f;
        public const float MinFieldOfView = 55.0f;
        public const float MaxFieldOfView = 95.0f;

        public const float DefaultMasterVolume = 0.85f;
        public const float DefaultSfxVolume = 0.90f;
        public const float DefaultAmbienceVolume = 0.65f;

        public const float DefaultBrightnessExposure = 0.0f;
        public const float MinBrightnessExposure = -1.0f;
        public const float MaxBrightnessExposure = 1.0f;

        public static readonly int[] FpsCapPresets = { 0, 60, 120, 144, 240 };

        private static bool initialized = false;
        private static float mouseSensitivity = DefaultMouseSensitivity;
        private static float fieldOfView = DefaultFieldOfView;
        private static bool invertY = false;
        private static int resolutionWidth = 1920;
        private static int resolutionHeight = 1080;
        private static FullScreenMode windowMode = FullScreenMode.FullScreenWindow;
        private static bool vSyncEnabled = true;
        private static int targetFpsCap = 0;
        private static int qualityLevel = 0;
        private static float brightnessExposure = DefaultBrightnessExposure;
        private static ScotomaDifficultyLevel difficulty = ScotomaDifficultyLevel.Standard;
        private static int targetDisplayIndex = 0;
        private static bool reduceMotionSickness = false;
        private static ScotomaColorblindMode colorblindMode = ScotomaColorblindMode.Off;
        private static bool closedCaptionsEnabled = false;
        private static bool showContextPrompts = true;
        private static bool onboardingHintsEnabled = true;
        private static bool showMinimalHud = true;
        private static ScotomaLanguage language = ScotomaLanguage.Korean;
        private static bool crashDiagnosticsEnabled = false;
        private static bool showSpeedrunTimer = false;
        private static Vector2Int[] cachedResolutions;
        private static readonly List<DisplayInfo> displayLayoutBuffer = new List<DisplayInfo>(4);

        public static event Action OnSettingsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplySavedSettingsOnStartup()
        {
            EnsureLoaded();
            ApplyDisplayAndGraphicsSettings(false);
            if (!Application.isEditor && targetDisplayIndex > 0)
            {
                ApplyTargetDisplayWindow();
            }
        }

        private static void EnsureLoaded()
        {
            if (initialized) return;
            initialized = true;
            mouseSensitivity = ScotomaSaveSystem.SanitizeFloat(
                PlayerPrefs.GetFloat(PrefMouseSensitivity, DefaultMouseSensitivity),
                MinMouseSensitivity,
                MaxMouseSensitivity,
                DefaultMouseSensitivity);
            fieldOfView = ScotomaSaveSystem.SanitizeFloat(
                PlayerPrefs.GetFloat(PrefFieldOfView, DefaultFieldOfView),
                MinFieldOfView,
                MaxFieldOfView,
                DefaultFieldOfView);
            invertY = PlayerPrefs.GetInt(PrefInvertY, 0) != 0;

            int defaultW = Screen.currentResolution.width >= 1280 ? Screen.currentResolution.width : 1920;
            int defaultH = Screen.currentResolution.height >= 720 ? Screen.currentResolution.height : 1080;
            resolutionWidth = Mathf.Clamp(PlayerPrefs.GetInt(PrefResWidth, defaultW), 1280, 7680);
            resolutionHeight = Mathf.Clamp(PlayerPrefs.GetInt(PrefResHeight, defaultH), 720, 4320);

            int rawMode = PlayerPrefs.GetInt(PrefWindowMode, (int)FullScreenMode.FullScreenWindow);
            windowMode = rawMode == (int)FullScreenMode.ExclusiveFullScreen
                ? FullScreenMode.ExclusiveFullScreen
                : rawMode == (int)FullScreenMode.Windowed
                    ? FullScreenMode.Windowed
                    : FullScreenMode.FullScreenWindow;

            vSyncEnabled = PlayerPrefs.GetInt(PrefVSync, 1) != 0;
            int rawFps = PlayerPrefs.GetInt(PrefFpsCap, 0);
            targetFpsCap = Array.IndexOf(FpsCapPresets, rawFps) >= 0 ? rawFps : 0;

            int maxQual = Mathf.Max(0, QualitySettings.names.Length - 1);
            qualityLevel = Mathf.Clamp(PlayerPrefs.GetInt(PrefQualityLevel, QualitySettings.GetQualityLevel()), 0, maxQual);

            brightnessExposure = ScotomaSaveSystem.SanitizeFloat(
                PlayerPrefs.GetFloat(PrefBrightness, DefaultBrightnessExposure),
                MinBrightnessExposure,
                MaxBrightnessExposure,
                DefaultBrightnessExposure);

            difficulty = ScotomaDifficulty.Normalize(
                PlayerPrefs.GetInt(PrefDifficulty, (int)ScotomaDifficultyLevel.Standard));

            int displayCount = GetAvailableDisplayCount();
            targetDisplayIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefTargetDisplay, 0), 0, Mathf.Max(0, displayCount - 1));

            reduceMotionSickness = PlayerPrefs.GetInt(PrefReduceMotionSickness, 0) != 0;
            int rawCb = PlayerPrefs.GetInt(PrefColorblindMode, 0);
            colorblindMode = (rawCb >= 0 && rawCb <= (int)ScotomaColorblindMode.HighContrast)
                ? (ScotomaColorblindMode)rawCb
                : ScotomaColorblindMode.Off;
            closedCaptionsEnabled = PlayerPrefs.GetInt(PrefClosedCaptions, 0) != 0;
            showContextPrompts = PlayerPrefs.GetInt(PrefShowContextPrompts, 1) != 0;
            onboardingHintsEnabled = PlayerPrefs.GetInt(PrefOnboardingHints, 1) != 0;
            showMinimalHud = PlayerPrefs.GetInt(PrefShowMinimalHud, 1) != 0;
            int defaultLang = (int)ScotomaLocalization.DetectSystemDefaultLanguage();
            int rawLang = PlayerPrefs.GetInt(PrefLanguage, defaultLang);
            language = ScotomaLocalization.NormalizeLanguage(rawLang);
            crashDiagnosticsEnabled = PlayerPrefs.GetInt(PrefCrashDiagnostics, 0) != 0;
            showSpeedrunTimer = PlayerPrefs.GetInt(PrefShowSpeedrunTimer, 0) != 0;
        }

        public static float MouseSensitivity
        {
            get
            {
                EnsureLoaded();
                return mouseSensitivity;
            }
            set
            {
                EnsureLoaded();
                float clamped = ScotomaSaveSystem.SanitizeFloat(value, MinMouseSensitivity, MaxMouseSensitivity, DefaultMouseSensitivity);
                if (Mathf.Abs(clamped - mouseSensitivity) < 0.001f) return;
                mouseSensitivity = clamped;
                PlayerPrefs.SetFloat(PrefMouseSensitivity, mouseSensitivity);
                OnSettingsChanged?.Invoke();
            }
        }

        public static float FieldOfView
        {
            get
            {
                EnsureLoaded();
                return fieldOfView;
            }
            set
            {
                EnsureLoaded();
                float clamped = ScotomaSaveSystem.SanitizeFloat(value, MinFieldOfView, MaxFieldOfView, DefaultFieldOfView);
                if (Mathf.Abs(clamped - fieldOfView) < 0.05f) return;
                fieldOfView = clamped;
                PlayerPrefs.SetFloat(PrefFieldOfView, fieldOfView);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool InvertY
        {
            get
            {
                EnsureLoaded();
                return invertY;
            }
            set
            {
                EnsureLoaded();
                if (invertY == value) return;
                invertY = value;
                PlayerPrefs.SetInt(PrefInvertY, invertY ? 1 : 0);
                OnSettingsChanged?.Invoke();
            }
        }

        public static float MasterVolume
        {
            get => ScotomaAudioManager.Instance != null
                ? ScotomaAudioManager.Instance.MasterVolume
                : ScotomaSaveSystem.SanitizeFloat(PlayerPrefs.GetFloat("Scotoma_MasterVolume", DefaultMasterVolume), 0.0f, 1.0f, DefaultMasterVolume);
            set
            {
                float clamped = ScotomaSaveSystem.SanitizeFloat(value, 0.0f, 1.0f, DefaultMasterVolume);
                if (ScotomaAudioManager.Instance != null)
                {
                    ScotomaAudioManager.Instance.MasterVolume = clamped;
                }
                else
                {
                    PlayerPrefs.SetFloat("Scotoma_MasterVolume", clamped);
                }
                OnSettingsChanged?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get => ScotomaAudioManager.Instance != null
                ? ScotomaAudioManager.Instance.SfxVolume
                : ScotomaSaveSystem.SanitizeFloat(PlayerPrefs.GetFloat("Scotoma_SfxVolume", DefaultSfxVolume), 0.0f, 1.0f, DefaultSfxVolume);
            set
            {
                float clamped = ScotomaSaveSystem.SanitizeFloat(value, 0.0f, 1.0f, DefaultSfxVolume);
                if (ScotomaAudioManager.Instance != null)
                {
                    ScotomaAudioManager.Instance.SfxVolume = clamped;
                }
                else
                {
                    PlayerPrefs.SetFloat("Scotoma_SfxVolume", clamped);
                }
                OnSettingsChanged?.Invoke();
            }
        }

        public static float AmbienceVolume
        {
            get => ScotomaAudioManager.Instance != null
                ? ScotomaAudioManager.Instance.AmbienceVolume
                : ScotomaSaveSystem.SanitizeFloat(PlayerPrefs.GetFloat("Scotoma_AmbienceVolume", DefaultAmbienceVolume), 0.0f, 1.0f, DefaultAmbienceVolume);
            set
            {
                float clamped = ScotomaSaveSystem.SanitizeFloat(value, 0.0f, 1.0f, DefaultAmbienceVolume);
                if (ScotomaAudioManager.Instance != null)
                {
                    ScotomaAudioManager.Instance.AmbienceVolume = clamped;
                }
                else
                {
                    PlayerPrefs.SetFloat("Scotoma_AmbienceVolume", clamped);
                }
                OnSettingsChanged?.Invoke();
            }
        }

        public static int ResolutionWidth
        {
            get { EnsureLoaded(); return resolutionWidth; }
        }

        public static int ResolutionHeight
        {
            get { EnsureLoaded(); return resolutionHeight; }
        }

        public static FullScreenMode WindowMode
        {
            get { EnsureLoaded(); return windowMode; }
            set
            {
                EnsureLoaded();
                FullScreenMode normalized = value == FullScreenMode.ExclusiveFullScreen
                    ? FullScreenMode.ExclusiveFullScreen
                    : value == FullScreenMode.Windowed
                        ? FullScreenMode.Windowed
                        : FullScreenMode.FullScreenWindow;
                if (windowMode == normalized) return;
                windowMode = normalized;
                PlayerPrefs.SetInt(PrefWindowMode, (int)windowMode);
                ApplyDisplayAndGraphicsSettings(true);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool VSyncEnabled
        {
            get { EnsureLoaded(); return vSyncEnabled; }
            set
            {
                EnsureLoaded();
                if (vSyncEnabled == value) return;
                vSyncEnabled = value;
                PlayerPrefs.SetInt(PrefVSync, vSyncEnabled ? 1 : 0);
                ApplyDisplayAndGraphicsSettings(false);
                OnSettingsChanged?.Invoke();
            }
        }

        public static int TargetFpsCap
        {
            get { EnsureLoaded(); return targetFpsCap; }
            set
            {
                EnsureLoaded();
                int normalized = Array.IndexOf(FpsCapPresets, value) >= 0 ? value : 0;
                if (targetFpsCap == normalized) return;
                targetFpsCap = normalized;
                PlayerPrefs.SetInt(PrefFpsCap, targetFpsCap);
                ApplyDisplayAndGraphicsSettings(false);
                OnSettingsChanged?.Invoke();
            }
        }

        public static int QualityLevel
        {
            get { EnsureLoaded(); return qualityLevel; }
            set
            {
                EnsureLoaded();
                int maxQual = Mathf.Max(0, QualitySettings.names.Length - 1);
                int clamped = Mathf.Clamp(value, 0, maxQual);
                if (qualityLevel == clamped) return;
                qualityLevel = clamped;
                PlayerPrefs.SetInt(PrefQualityLevel, qualityLevel);
                ApplyDisplayAndGraphicsSettings(false);
                OnSettingsChanged?.Invoke();
            }
        }

        public static float BrightnessExposure
        {
            get { EnsureLoaded(); return brightnessExposure; }
            set
            {
                EnsureLoaded();
                float clamped = ScotomaSaveSystem.SanitizeFloat(value, MinBrightnessExposure, MaxBrightnessExposure, DefaultBrightnessExposure);
                if (Mathf.Abs(clamped - brightnessExposure) < 0.005f) return;
                brightnessExposure = clamped;
                PlayerPrefs.SetFloat(PrefBrightness, brightnessExposure);
                OnSettingsChanged?.Invoke();
            }
        }

        public static ScotomaDifficultyLevel Difficulty
        {
            get { EnsureLoaded(); return difficulty; }
            set
            {
                EnsureLoaded();
                ScotomaDifficultyLevel normalized = ScotomaDifficulty.Normalize((int)value);
                if (difficulty == normalized) return;
                difficulty = normalized;
                PlayerPrefs.SetInt(PrefDifficulty, (int)difficulty);
                OnSettingsChanged?.Invoke();
            }
        }

        public static ScotomaDifficultyProfile CurrentDifficultyProfile =>
            ScotomaDifficulty.GetProfile(Difficulty);

        public static int TargetDisplayIndex
        {
            get
            {
                EnsureLoaded();
                int count = GetAvailableDisplayCount();
                if (count > 0 && targetDisplayIndex >= count)
                {
                    targetDisplayIndex = 0;
                }
                return targetDisplayIndex;
            }
            set
            {
                EnsureLoaded();
                int count = GetAvailableDisplayCount();
                int clamped = count > 0 ? Mathf.Clamp(value, 0, count - 1) : 0;
                if (targetDisplayIndex == clamped) return;
                targetDisplayIndex = clamped;
                PlayerPrefs.SetInt(PrefTargetDisplay, targetDisplayIndex);
                ApplyTargetDisplayWindow();
                OnSettingsChanged?.Invoke();
            }
        }

        public static int GetAvailableDisplayCount()
        {
            try
            {
                displayLayoutBuffer.Clear();
                Screen.GetDisplayLayout(displayLayoutBuffer);
                if (displayLayoutBuffer.Count > 0)
                {
                    return displayLayoutBuffer.Count;
                }
            }
            catch
            {
                // 헤드리스/에디터 환경 폴백
            }
            return Display.displays != null && Display.displays.Length > 0 ? Display.displays.Length : 1;
        }

        public static string GetDisplayLabel(int index)
        {
            try
            {
                displayLayoutBuffer.Clear();
                Screen.GetDisplayLayout(displayLayoutBuffer);
                if (displayLayoutBuffer.Count > 0)
                {
                    int safe = Mathf.Clamp(index, 0, displayLayoutBuffer.Count - 1);
                    DisplayInfo info = displayLayoutBuffer[safe];
                    string name = !string.IsNullOrWhiteSpace(info.name) ? info.name.Trim() : $"디스플레이 {safe + 1}";
                    return $"모니터 {safe + 1} · {name} ({info.width}×{info.height})";
                }
            }
            catch
            {
                // 폴백
            }

            int dispCount = Display.displays != null && Display.displays.Length > 0 ? Display.displays.Length : 1;
            int idx = Mathf.Clamp(index, 0, dispCount - 1);
            int w = idx == 0 ? Screen.currentResolution.width : Display.displays[idx].systemWidth;
            int h = idx == 0 ? Screen.currentResolution.height : Display.displays[idx].systemHeight;
            return $"모니터 {idx + 1} ({w}×{h})";
        }

        public static void ApplyTargetDisplayWindow()
        {
            if (Application.isEditor) return;
            try
            {
                displayLayoutBuffer.Clear();
                Screen.GetDisplayLayout(displayLayoutBuffer);
                if (displayLayoutBuffer.Count == 0) return;

                int safe = Mathf.Clamp(targetDisplayIndex, 0, displayLayoutBuffer.Count - 1);
                DisplayInfo target = displayLayoutBuffer[safe];
                Vector2Int targetPos = windowMode == FullScreenMode.Windowed
                    ? new Vector2Int(
                        Mathf.Max(0, (target.workArea.width - resolutionWidth) / 2),
                        Mathf.Max(0, (target.workArea.height - resolutionHeight) / 2))
                    : Vector2Int.zero;
                Screen.MoveMainWindowTo(in target, targetPos);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ScotomaUserSettings] 타겟 모니터 이동 실패: {ex.Message}");
            }
        }

        public static Vector2Int[] GetAvailableResolutions()
        {
            if (cachedResolutions != null && cachedResolutions.Length > 0)
            {
                return cachedResolutions;
            }

            List<Vector2Int> list = new List<Vector2Int>(12);
            HashSet<long> seen = new HashSet<long>();
            Resolution[] sysRes = Screen.resolutions;
            if (sysRes != null)
            {
                for (int i = 0; i < sysRes.Length; i++)
                {
                    int w = sysRes[i].width;
                    int h = sysRes[i].height;
                    if (w < 1280 || h < 720) continue;
                    long key = ((long)w << 32) | (uint)h;
                    if (seen.Add(key))
                    {
                        list.Add(new Vector2Int(w, h));
                    }
                }
            }

            if (list.Count == 0)
            {
                list.Add(new Vector2Int(1280, 720));
                list.Add(new Vector2Int(1280, 800));
                list.Add(new Vector2Int(1600, 900));
                list.Add(new Vector2Int(1920, 1080));
                list.Add(new Vector2Int(2560, 1440));
            }
            else if (seen.Add(((long)1280 << 32) | 800u))
            {
                // G6-06: Steam Deck 네이티브 16:10(1280×800) 해상도를 항상 선택 가능하게 보장
                list.Add(new Vector2Int(1280, 800));
            }

            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            cachedResolutions = list.ToArray();
            return cachedResolutions;
        }

        public static void SetResolution(int width, int height)
        {
            EnsureLoaded();
            int w = Mathf.Clamp(width, 1280, 7680);
            int h = Mathf.Clamp(height, 720, 4320);
            if (resolutionWidth == w && resolutionHeight == h) return;

            resolutionWidth = w;
            resolutionHeight = h;
            PlayerPrefs.SetInt(PrefResWidth, resolutionWidth);
            PlayerPrefs.SetInt(PrefResHeight, resolutionHeight);
            ApplyDisplayAndGraphicsSettings(true);
            OnSettingsChanged?.Invoke();
        }

        public static void ApplyDisplayAndGraphicsSettings(bool applyScreenResolution)
        {
            EnsureLoaded();
            QualitySettings.vSyncCount = vSyncEnabled ? 1 : 0;
            Application.targetFrameRate = targetFpsCap > 0 ? targetFpsCap : -1;

            int maxQual = Mathf.Max(0, QualitySettings.names.Length - 1);
            int targetQual = Mathf.Clamp(qualityLevel, 0, maxQual);
            if (QualitySettings.GetQualityLevel() != targetQual)
            {
                QualitySettings.SetQualityLevel(targetQual, true);
            }

            if (applyScreenResolution && !Application.isEditor)
            {
                Screen.SetResolution(resolutionWidth, resolutionHeight, windowMode);
                ApplyTargetDisplayWindow();
            }
        }

        public static string GetWindowModeLabel(FullScreenMode mode)
        {
            switch (mode)
            {
                case FullScreenMode.ExclusiveFullScreen: return "전체화면";
                case FullScreenMode.Windowed: return "창모드";
                default: return "테두리 없는 창";
            }
        }

        public static string GetFpsCapLabel(int fpsCap)
        {
            return fpsCap <= 0 ? "무제한" : (fpsCap + " FPS");
        }

        public static bool ReduceMotionSickness
        {
            get { EnsureLoaded(); return reduceMotionSickness; }
            set
            {
                EnsureLoaded();
                if (reduceMotionSickness == value) return;
                reduceMotionSickness = value;
                PlayerPrefs.SetInt(PrefReduceMotionSickness, reduceMotionSickness ? 1 : 0);
                OnSettingsChanged?.Invoke();
            }
        }

        public static ScotomaColorblindMode ColorblindMode
        {
            get { EnsureLoaded(); return colorblindMode; }
            set
            {
                EnsureLoaded();
                ScotomaColorblindMode normalized = ((int)value >= 0 && (int)value <= (int)ScotomaColorblindMode.HighContrast)
                    ? value
                    : ScotomaColorblindMode.Off;
                if (colorblindMode == normalized) return;
                colorblindMode = normalized;
                PlayerPrefs.SetInt(PrefColorblindMode, (int)colorblindMode);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool ClosedCaptionsEnabled
        {
            get { EnsureLoaded(); return closedCaptionsEnabled; }
            set
            {
                EnsureLoaded();
                if (closedCaptionsEnabled == value) return;
                closedCaptionsEnabled = value;
                PlayerPrefs.SetInt(PrefClosedCaptions, closedCaptionsEnabled ? 1 : 0);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool ShowContextPrompts
        {
            get { EnsureLoaded(); return showContextPrompts; }
            set
            {
                EnsureLoaded();
                if (showContextPrompts == value) return;
                showContextPrompts = value;
                PlayerPrefs.SetInt(PrefShowContextPrompts, showContextPrompts ? 1 : 0);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool OnboardingHintsEnabled
        {
            get { EnsureLoaded(); return onboardingHintsEnabled; }
            set
            {
                EnsureLoaded();
                if (onboardingHintsEnabled == value) return;
                onboardingHintsEnabled = value;
                PlayerPrefs.SetInt(PrefOnboardingHints, onboardingHintsEnabled ? 1 : 0);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool ShowMinimalHud
        {
            get { EnsureLoaded(); return showMinimalHud; }
            set
            {
                EnsureLoaded();
                if (showMinimalHud == value) return;
                showMinimalHud = value;
                PlayerPrefs.SetInt(PrefShowMinimalHud, showMinimalHud ? 1 : 0);
                OnSettingsChanged?.Invoke();
            }
        }

        public static ScotomaLanguage Language
        {
            get { EnsureLoaded(); return language; }
            set
            {
                EnsureLoaded();
                ScotomaLanguage norm = ScotomaLocalization.NormalizeLanguage((int)value);
                if (language == norm) return;
                language = norm;
                PlayerPrefs.SetInt(PrefLanguage, (int)language);
                ScotomaLocalization.SetLanguage(language);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool CrashDiagnosticsEnabled
        {
            get { EnsureLoaded(); return crashDiagnosticsEnabled; }
            set
            {
                EnsureLoaded();
                if (crashDiagnosticsEnabled == value) return;
                crashDiagnosticsEnabled = value;
                PlayerPrefs.SetInt(PrefCrashDiagnostics, crashDiagnosticsEnabled ? 1 : 0);
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool ShowSpeedrunTimer
        {
            get { EnsureLoaded(); return showSpeedrunTimer; }
            set
            {
                EnsureLoaded();
                if (showSpeedrunTimer == value) return;
                showSpeedrunTimer = value;
                PlayerPrefs.SetInt(PrefShowSpeedrunTimer, showSpeedrunTimer ? 1 : 0);
                OnSettingsChanged?.Invoke();
            }
        }

        /// <summary>
        /// Steam Deck / SteamOS 휴대용 기기 실행 환경 여부를 감지합니다 (G6-06).
        /// </summary>
        public static bool IsSteamDeckEnvironment()
        {
            string deckEnv = Environment.GetEnvironmentVariable("SteamDeck");
            if (!string.IsNullOrEmpty(deckEnv) && deckEnv != "0") return true;
            string gpu = SystemInfo.graphicsDeviceName ?? string.Empty;
            if (gpu.IndexOf("AMD Custom GPU 0405", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gpu.IndexOf("AMD Custom GPU 0932", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gpu.IndexOf("Vangogh", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            string model = SystemInfo.deviceModel ?? string.Empty;
            return model.IndexOf("Jupiter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   model.IndexOf("Galileo", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Steam Deck 검증 프리셋(1280×800 16:10, 60 FPS 제한, Medium/High URP 품질, 75° FOV)을 적용합니다 (G6-06).
        /// </summary>
        public static void ApplySteamDeckRecommendedProfile()
        {
            EnsureLoaded();
            resolutionWidth = 1280;
            resolutionHeight = 800;
            windowMode = FullScreenMode.FullScreenWindow;
            vSyncEnabled = true;
            targetFpsCap = 60;
            qualityLevel = Mathf.Clamp(2, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            fieldOfView = 75.0f;

            PlayerPrefs.SetInt(PrefResWidth, resolutionWidth);
            PlayerPrefs.SetInt(PrefResHeight, resolutionHeight);
            PlayerPrefs.SetInt(PrefWindowMode, (int)windowMode);
            PlayerPrefs.SetInt(PrefVSync, 1);
            PlayerPrefs.SetInt(PrefFpsCap, targetFpsCap);
            PlayerPrefs.SetInt(PrefQualityLevel, qualityLevel);
            PlayerPrefs.SetFloat(PrefFieldOfView, fieldOfView);
            ApplyDisplayAndGraphicsSettings(true);
            OnSettingsChanged?.Invoke();
        }

        public static string GetColorblindModeLabel(ScotomaColorblindMode mode)
        {
            switch (mode)
            {
                case ScotomaColorblindMode.DeuteranopiaProtanopia: return "적녹 색각 보정 (청/황)";
                case ScotomaColorblindMode.Tritanopia: return "청황 색각 보정 (청록/적)";
                case ScotomaColorblindMode.HighContrast: return "고대비 기호 강조";
                default: return "꺼짐 (기본)";
            }
        }

        public static ScotomaColorblindMode NextColorblindMode(ScotomaColorblindMode current)
        {
            int next = ((int)current + 1) % 4;
            return (ScotomaColorblindMode)next;
        }

        /// <summary>
        /// 현재 색각 보정 설정에 맞춰 정상(가능)/주의(대기)/위험(잠김·과부하) 시맨틱 색상을 반환합니다 (0-GC).
        /// </summary>
        public static void GetAccessibleSemanticColors(out Color availableColor, out Color warningColor, out Color dangerColor)
        {
            switch (ColorblindMode)
            {
                case ScotomaColorblindMode.DeuteranopiaProtanopia:
                    availableColor = new Color(0.34f, 0.78f, 0.98f, 0.96f); // Sky Blue
                    warningColor = new Color(0.96f, 0.90f, 0.28f, 0.96f);   // Yellow
                    dangerColor = new Color(0.95f, 0.44f, 0.08f, 0.96f);    // Vermilion Orange
                    break;
                case ScotomaColorblindMode.Tritanopia:
                    availableColor = new Color(0.18f, 0.90f, 0.86f, 0.96f); // Cyan-Teal
                    warningColor = new Color(0.96f, 0.62f, 0.78f, 0.96f);   // Pink
                    dangerColor = new Color(0.96f, 0.20f, 0.24f, 0.96f);    // Crimson
                    break;
                case ScotomaColorblindMode.HighContrast:
                    availableColor = new Color(0.84f, 1.0f, 1.0f, 1.0f);    // Bright Cyan-White
                    warningColor = new Color(1.0f, 0.96f, 0.30f, 1.0f);     // Bright Yellow
                    dangerColor = new Color(1.0f, 0.28f, 0.74f, 1.0f);      // Bright Magenta
                    break;
                default:
                    availableColor = new Color(0.55f, 0.96f, 0.88f, 0.92f); // Default Mint-Cyan
                    warningColor = new Color(0.96f, 0.72f, 0.22f, 0.92f);   // Default Amber
                    dangerColor = new Color(1.0f, 0.40f, 0.18f, 0.90f);     // Default Orange-Red
                    break;
            }
        }

        public static ScotomaSettingsSnapshot CaptureSnapshot()
        {
            EnsureLoaded();
            return new ScotomaSettingsSnapshot
            {
                Difficulty = difficulty,
                Language = language,
                ShowSpeedrunTimer = showSpeedrunTimer,
                CrashDiagnosticsEnabled = crashDiagnosticsEnabled,
                ReduceMotionSickness = reduceMotionSickness,
                ColorblindMode = colorblindMode,
                ClosedCaptionsEnabled = closedCaptionsEnabled,
                ShowContextPrompts = showContextPrompts,
                OnboardingHintsEnabled = onboardingHintsEnabled,
                ShowMinimalHud = showMinimalHud,
                TargetDisplayIndex = targetDisplayIndex,
                ResolutionWidth = resolutionWidth,
                ResolutionHeight = resolutionHeight,
                WindowMode = windowMode,
                VSyncEnabled = vSyncEnabled,
                TargetFpsCap = targetFpsCap,
                QualityLevel = qualityLevel,
                BrightnessExposure = brightnessExposure,
                MasterVolume = MasterVolume,
                SfxVolume = SfxVolume,
                AmbienceVolume = AmbienceVolume,
                MouseSensitivity = mouseSensitivity,
                FieldOfView = fieldOfView,
                InvertY = invertY,
                KeyBindingOverridesJson = ScotomaInput.ExportBindingOverridesJson()
            };
        }

        public static void RestoreSnapshot(in ScotomaSettingsSnapshot snapshot, bool saveToDisk = true)
        {
            EnsureLoaded();

            bool displayWindowChanged =
                resolutionWidth != snapshot.ResolutionWidth ||
                resolutionHeight != snapshot.ResolutionHeight ||
                windowMode != snapshot.WindowMode ||
                targetDisplayIndex != snapshot.TargetDisplayIndex;
            bool languageChanged = language != snapshot.Language;

            difficulty = ScotomaDifficulty.Normalize((int)snapshot.Difficulty);
            language = ScotomaLocalization.NormalizeLanguage((int)snapshot.Language);
            showSpeedrunTimer = snapshot.ShowSpeedrunTimer;
            crashDiagnosticsEnabled = snapshot.CrashDiagnosticsEnabled;

            reduceMotionSickness = snapshot.ReduceMotionSickness;
            colorblindMode = ((int)snapshot.ColorblindMode >= 0 && (int)snapshot.ColorblindMode <= (int)ScotomaColorblindMode.HighContrast)
                ? snapshot.ColorblindMode
                : ScotomaColorblindMode.Off;
            closedCaptionsEnabled = snapshot.ClosedCaptionsEnabled;
            showContextPrompts = snapshot.ShowContextPrompts;
            onboardingHintsEnabled = snapshot.OnboardingHintsEnabled;
            showMinimalHud = snapshot.ShowMinimalHud;

            int displayCount = GetAvailableDisplayCount();
            targetDisplayIndex = Mathf.Clamp(snapshot.TargetDisplayIndex, 0, Mathf.Max(0, displayCount - 1));
            resolutionWidth = Mathf.Clamp(snapshot.ResolutionWidth, 1280, 7680);
            resolutionHeight = Mathf.Clamp(snapshot.ResolutionHeight, 720, 4320);
            windowMode = snapshot.WindowMode == FullScreenMode.ExclusiveFullScreen
                ? FullScreenMode.ExclusiveFullScreen
                : snapshot.WindowMode == FullScreenMode.Windowed
                    ? FullScreenMode.Windowed
                    : FullScreenMode.FullScreenWindow;
            vSyncEnabled = snapshot.VSyncEnabled;
            targetFpsCap = Array.IndexOf(FpsCapPresets, snapshot.TargetFpsCap) >= 0 ? snapshot.TargetFpsCap : 0;
            int maxQual = Mathf.Max(0, QualitySettings.names.Length - 1);
            qualityLevel = Mathf.Clamp(snapshot.QualityLevel, 0, maxQual);
            brightnessExposure = ScotomaSaveSystem.SanitizeFloat(
                snapshot.BrightnessExposure,
                MinBrightnessExposure,
                MaxBrightnessExposure,
                DefaultBrightnessExposure);

            mouseSensitivity = ScotomaSaveSystem.SanitizeFloat(
                snapshot.MouseSensitivity,
                MinMouseSensitivity,
                MaxMouseSensitivity,
                DefaultMouseSensitivity);
            fieldOfView = ScotomaSaveSystem.SanitizeFloat(
                snapshot.FieldOfView,
                MinFieldOfView,
                MaxFieldOfView,
                DefaultFieldOfView);
            invertY = snapshot.InvertY;

            WriteGameplayPrefs();
            WriteAccessibilityPrefs();
            WriteDisplayGraphicsPrefs();
            WriteControlsPrefs();
            ApplyAudioVolumes(
                ScotomaSaveSystem.SanitizeFloat(snapshot.MasterVolume, 0.0f, 1.0f, DefaultMasterVolume),
                ScotomaSaveSystem.SanitizeFloat(snapshot.SfxVolume, 0.0f, 1.0f, DefaultSfxVolume),
                ScotomaSaveSystem.SanitizeFloat(snapshot.AmbienceVolume, 0.0f, 1.0f, DefaultAmbienceVolume));

            if (languageChanged)
            {
                ScotomaLocalization.SetLanguage(language);
            }

            ApplyDisplayAndGraphicsSettings(displayWindowChanged);
            ScotomaInput.ImportBindingOverridesJson(snapshot.KeyBindingOverridesJson, persistToPlayerPrefs: saveToDisk);

            if (saveToDisk)
            {
                PlayerPrefs.Save();
            }

            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// 선택한 환경 설정 탭(카테고리)에 속한 설정 요소만 기본값으로 초기화합니다.
        /// 타 카테고리의 사용자 설정은 보존됩니다.
        /// </summary>
        public static void ResetCategoryToDefaults(ScotomaSettingsCategory category, bool saveImmediately = false)
        {
            EnsureLoaded();
            switch (category)
            {
                case ScotomaSettingsCategory.GameplayLanguageDiagnostics:
                    ResetGameplayLanguageDiagnosticsInternal();
                    break;
                case ScotomaSettingsCategory.Accessibility:
                    ResetAccessibilityInternal();
                    break;
                case ScotomaSettingsCategory.DisplayGraphics:
                    ResetDisplayGraphicsInternal();
                    break;
                case ScotomaSettingsCategory.Audio:
                    ResetAudioInternal();
                    break;
                case ScotomaSettingsCategory.Controls:
                    ResetControlsInternal();
                    break;
                case ScotomaSettingsCategory.KeyBindings:
                    ScotomaInput.ResetAllBindings();
                    break;
            }

            if (saveImmediately)
            {
                PlayerPrefs.Save();
            }

            OnSettingsChanged?.Invoke();
        }

        public static void ResetToDefaults()
        {
            EnsureLoaded();
            ResetGameplayLanguageDiagnosticsInternal();
            ResetAccessibilityInternal();
            ResetDisplayGraphicsInternal();
            ResetAudioInternal();
            ResetControlsInternal();

            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        private static void ResetGameplayLanguageDiagnosticsInternal()
        {
            difficulty = ScotomaDifficultyLevel.Standard;
            language = ScotomaLanguage.Korean;
            showSpeedrunTimer = false;
            crashDiagnosticsEnabled = false;
            WriteGameplayPrefs();
            ScotomaLocalization.SetLanguage(language);
        }

        private static void ResetAccessibilityInternal()
        {
            reduceMotionSickness = false;
            colorblindMode = ScotomaColorblindMode.Off;
            closedCaptionsEnabled = false;
            showContextPrompts = true;
            onboardingHintsEnabled = true;
            showMinimalHud = true;
            WriteAccessibilityPrefs();
        }

        private static void ResetDisplayGraphicsInternal()
        {
            int defaultW = Screen.currentResolution.width >= 1280 ? Screen.currentResolution.width : 1920;
            int defaultH = Screen.currentResolution.height >= 720 ? Screen.currentResolution.height : 1080;
            targetDisplayIndex = 0;
            resolutionWidth = defaultW;
            resolutionHeight = defaultH;
            windowMode = FullScreenMode.FullScreenWindow;
            vSyncEnabled = true;
            targetFpsCap = 0;
            qualityLevel = Mathf.Max(0, QualitySettings.names.Length - 1);
            brightnessExposure = DefaultBrightnessExposure;
            WriteDisplayGraphicsPrefs();
            ApplyDisplayAndGraphicsSettings(true);
        }

        private static void ResetAudioInternal()
        {
            ApplyAudioVolumes(DefaultMasterVolume, DefaultSfxVolume, DefaultAmbienceVolume);
        }

        private static void ResetControlsInternal()
        {
            mouseSensitivity = DefaultMouseSensitivity;
            fieldOfView = DefaultFieldOfView;
            invertY = false;
            WriteControlsPrefs();
        }

        private static void WriteGameplayPrefs()
        {
            PlayerPrefs.SetInt(PrefDifficulty, (int)difficulty);
            PlayerPrefs.SetInt(PrefLanguage, (int)language);
            PlayerPrefs.SetInt(PrefShowSpeedrunTimer, showSpeedrunTimer ? 1 : 0);
            PlayerPrefs.SetInt(PrefCrashDiagnostics, crashDiagnosticsEnabled ? 1 : 0);
        }

        private static void WriteAccessibilityPrefs()
        {
            PlayerPrefs.SetInt(PrefReduceMotionSickness, reduceMotionSickness ? 1 : 0);
            PlayerPrefs.SetInt(PrefColorblindMode, (int)colorblindMode);
            PlayerPrefs.SetInt(PrefClosedCaptions, closedCaptionsEnabled ? 1 : 0);
            PlayerPrefs.SetInt(PrefShowContextPrompts, showContextPrompts ? 1 : 0);
            PlayerPrefs.SetInt(PrefOnboardingHints, onboardingHintsEnabled ? 1 : 0);
            PlayerPrefs.SetInt(PrefShowMinimalHud, showMinimalHud ? 1 : 0);
        }

        private static void WriteDisplayGraphicsPrefs()
        {
            PlayerPrefs.SetInt(PrefTargetDisplay, targetDisplayIndex);
            PlayerPrefs.SetInt(PrefResWidth, resolutionWidth);
            PlayerPrefs.SetInt(PrefResHeight, resolutionHeight);
            PlayerPrefs.SetInt(PrefWindowMode, (int)windowMode);
            PlayerPrefs.SetInt(PrefVSync, vSyncEnabled ? 1 : 0);
            PlayerPrefs.SetInt(PrefFpsCap, targetFpsCap);
            PlayerPrefs.SetInt(PrefQualityLevel, qualityLevel);
            PlayerPrefs.SetFloat(PrefBrightness, brightnessExposure);
        }

        private static void WriteControlsPrefs()
        {
            PlayerPrefs.SetFloat(PrefMouseSensitivity, mouseSensitivity);
            PlayerPrefs.SetFloat(PrefFieldOfView, fieldOfView);
            PlayerPrefs.SetInt(PrefInvertY, invertY ? 1 : 0);
        }

        private static void ApplyAudioVolumes(float master, float sfx, float ambience)
        {
            if (ScotomaAudioManager.Instance != null)
            {
                ScotomaAudioManager.Instance.MasterVolume = master;
                ScotomaAudioManager.Instance.SfxVolume = sfx;
                ScotomaAudioManager.Instance.AmbienceVolume = ambience;
            }
            else
            {
                PlayerPrefs.SetFloat("Scotoma_MasterVolume", master);
                PlayerPrefs.SetFloat("Scotoma_SfxVolume", sfx);
                PlayerPrefs.SetFloat("Scotoma_AmbienceVolume", ambience);
            }
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }
    }
}
