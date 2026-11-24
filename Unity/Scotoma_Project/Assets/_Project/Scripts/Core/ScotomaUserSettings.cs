using System;
using UnityEngine;
using Scotoma.Audio;

namespace Scotoma.Core
{
    /// <summary>
    /// 타이틀 메뉴와 인게임 일시정지·환경 설정 화면이 공유하는 단일 사용자 설정 저장소(PlayerPrefs 영구 저장).
    /// 마우스 감도, 시야각(FOV), Y축 반전 및 오디오 볼륨(전체/SFX/환경음)을 실시간 동기화합니다.
    /// </summary>
    public static class ScotomaUserSettings
    {
        private const string PrefMouseSensitivity = "Scotoma_MouseSensitivity";
        private const string PrefFieldOfView = "Scotoma_FieldOfView";
        private const string PrefInvertY = "Scotoma_InvertY";

        public const float DefaultMouseSensitivity = 2.0f;
        public const float MinMouseSensitivity = 0.4f;
        public const float MaxMouseSensitivity = 5.0f;

        public const float DefaultFieldOfView = 75.0f;
        public const float MinFieldOfView = 55.0f;
        public const float MaxFieldOfView = 95.0f;

        public const float DefaultMasterVolume = 0.85f;
        public const float DefaultSfxVolume = 0.90f;
        public const float DefaultAmbienceVolume = 0.65f;

        private static bool initialized = false;
        private static float mouseSensitivity = DefaultMouseSensitivity;
        private static float fieldOfView = DefaultFieldOfView;
        private static bool invertY = false;

        public static event Action OnSettingsChanged;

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

        public static void ResetToDefaults()
        {
            EnsureLoaded();
            mouseSensitivity = DefaultMouseSensitivity;
            fieldOfView = DefaultFieldOfView;
            invertY = false;

            PlayerPrefs.SetFloat(PrefMouseSensitivity, mouseSensitivity);
            PlayerPrefs.SetFloat(PrefFieldOfView, fieldOfView);
            PlayerPrefs.SetInt(PrefInvertY, 0);

            if (ScotomaAudioManager.Instance != null)
            {
                ScotomaAudioManager.Instance.MasterVolume = DefaultMasterVolume;
                ScotomaAudioManager.Instance.SfxVolume = DefaultSfxVolume;
                ScotomaAudioManager.Instance.AmbienceVolume = DefaultAmbienceVolume;
            }
            else
            {
                PlayerPrefs.SetFloat("Scotoma_MasterVolume", DefaultMasterVolume);
                PlayerPrefs.SetFloat("Scotoma_SfxVolume", DefaultSfxVolume);
                PlayerPrefs.SetFloat("Scotoma_AmbienceVolume", DefaultAmbienceVolume);
            }

            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }
    }
}
