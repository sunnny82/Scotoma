using System;
using System.Collections.Generic;
using UnityEngine;

namespace Scotoma.Core
{
    /// <summary>
    /// Steam 도전과제 식별자 (G6-04).
    /// </summary>
    public enum ScotomaAchievementId
    {
        ACH_POWER_RESTORED_1F = 0,
        ACH_REACH_FLOOR_2 = 1,
        ACH_SURVIVE_FIRST_ENCOUNTER = 2,
        ACH_SECOND_BLACKOUT = 3,
        ACH_OBTAIN_NC7_SYRINGE = 4,
        ACH_DEFEAT_MONSTER_4F = 5,
        ACH_ESCAPE_ROOFTOP = 6,
        ACH_COLLECT_ALL_CLUES = 7,
        ACH_TRUE_ENDING = 8,
        ACH_SPEEDRUN_RANK_S = 9,
        ACH_NIGHTMARE_CLEAR = 10
    }

    /// <summary>
    /// Steamworks SDK 추상화 인터페이스 (Steamworks.NET 실연동 및 오프라인/테스트 로컬 폴백 공통 규약).
    /// </summary>
    public interface ISteamPlatformBackend
    {
        bool IsInitialized { get; }
        bool IsOverlayActive { get; }
        string BackendName { get; }
        string CurrentRichPresence { get; }
        bool Initialize(uint appId);
        void RunCallbacks();
        void Shutdown();
        bool UnlockAchievement(string apiName);
        bool IsAchievementUnlocked(string apiName);
        void SetRichPresence(string key, string value);
        bool CloudWriteBytes(string fileName, byte[] data);
        bool CloudReadBytes(string fileName, out byte[] data);
        bool CloudDelete(string fileName);
    }

    /// <summary>
    /// Steam 클라이언트 미실행/오프라인/자동화 테스트 환경에서 안전하게 동작하는 로컬 폴백 백엔드.
    /// </summary>
    public sealed class LocalSteamPlatformFallback : ISteamPlatformBackend
    {
        private readonly HashSet<string> unlocked = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, byte[]> virtualCloud = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        private bool initialized;
        private bool overlayActive;
        private string richPresence = string.Empty;

        public bool IsInitialized => initialized;
        public bool IsOverlayActive => overlayActive;
        public string BackendName => "LocalFallback";
        public string CurrentRichPresence => richPresence;

        public bool Initialize(uint appId)
        {
            initialized = appId > 0;
            return initialized;
        }

        public void RunCallbacks() { }

        public void Shutdown()
        {
            initialized = false;
            overlayActive = false;
        }

        public bool UnlockAchievement(string apiName)
        {
            if (string.IsNullOrEmpty(apiName)) return false;
            return unlocked.Add(apiName);
        }

        public bool IsAchievementUnlocked(string apiName) => !string.IsNullOrEmpty(apiName) && unlocked.Contains(apiName);

        public void SetRichPresence(string key, string value)
        {
            richPresence = $"{key}={value}";
        }

        public bool CloudWriteBytes(string fileName, byte[] data)
        {
            if (string.IsNullOrEmpty(fileName) || data == null) return false;
            byte[] copy = new byte[data.Length];
            Buffer.BlockCopy(data, 0, copy, 0, data.Length);
            virtualCloud[fileName] = copy;
            return true;
        }

        public bool CloudReadBytes(string fileName, out byte[] data)
        {
            if (!string.IsNullOrEmpty(fileName) && virtualCloud.TryGetValue(fileName, out byte[] stored))
            {
                data = new byte[stored.Length];
                Buffer.BlockCopy(stored, 0, data, 0, stored.Length);
                return true;
            }
            data = null;
            return false;
        }

        public bool CloudDelete(string fileName)
        {
            return !string.IsNullOrEmpty(fileName) && virtualCloud.Remove(fileName);
        }

        public void SimulateOverlayState(bool active)
        {
            overlayActive = active;
        }
    }

#if STEAMWORKS_NET
    /// <summary>
    /// Steamworks.NET 패키지 설치 및 STEAMWORKS_NET 심볼 활성화 시 동작하는 네이티브 Steam 백엔드.
    /// </summary>
    public sealed class NativeSteamworksBackend : ISteamPlatformBackend
    {
        private bool initialized;
        private bool overlayActive;
        private string richPresence = string.Empty;
        private Steamworks.Callback<Steamworks.GameOverlayActivated_t> overlayCallback;
        private readonly Action<bool> onOverlayChanged;

        public NativeSteamworksBackend(Action<bool> overlayChangedHandler)
        {
            onOverlayChanged = overlayChangedHandler;
        }

        public bool IsInitialized => initialized;
        public bool IsOverlayActive => overlayActive;
        public string BackendName => "Steamworks.NET";
        public string CurrentRichPresence => richPresence;

        public bool Initialize(uint appId)
        {
            try
            {
                if (!Steamworks.SteamAPI.Init())
                {
                    initialized = false;
                    return false;
                }
                initialized = true;
                overlayCallback = Steamworks.Callback<Steamworks.GameOverlayActivated_t>.Create(cb =>
                {
                    overlayActive = cb.m_bActive != 0;
                    onOverlayChanged?.Invoke(overlayActive);
                });
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ScotomaSteamManager] SteamAPI.Init 실패: {ex.Message}");
                initialized = false;
                return false;
            }
        }

        public void RunCallbacks()
        {
            if (initialized) Steamworks.SteamAPI.RunCallbacks();
        }

        public void Shutdown()
        {
            if (!initialized) return;
            Steamworks.SteamAPI.Shutdown();
            initialized = false;
        }

        public bool UnlockAchievement(string apiName)
        {
            if (!initialized || string.IsNullOrEmpty(apiName)) return false;
            Steamworks.SteamUserStats.SetAchievement(apiName);
            return Steamworks.SteamUserStats.StoreStats();
        }

        public bool IsAchievementUnlocked(string apiName)
        {
            if (!initialized || string.IsNullOrEmpty(apiName)) return false;
            return Steamworks.SteamUserStats.GetAchievement(apiName, out bool achieved) && achieved;
        }

        public void SetRichPresence(string key, string value)
        {
            if (!initialized) return;
            richPresence = $"{key}={value}";
            Steamworks.SteamFriends.SetRichPresence(key, value);
        }

        public bool CloudWriteBytes(string fileName, byte[] data)
        {
            if (!initialized || data == null) return false;
            return Steamworks.SteamRemoteStorage.FileWrite(fileName, data, data.Length);
        }

        public bool CloudReadBytes(string fileName, out byte[] data)
        {
            data = null;
            if (!initialized || !Steamworks.SteamRemoteStorage.FileExists(fileName)) return false;
            int size = Steamworks.SteamRemoteStorage.GetFileSize(fileName);
            if (size <= 0) return false;
            data = new byte[size];
            int read = Steamworks.SteamRemoteStorage.FileRead(fileName, data, size);
            return read == size;
        }

        public bool CloudDelete(string fileName)
        {
            if (!initialized || !Steamworks.SteamRemoteStorage.FileExists(fileName)) return false;
            return Steamworks.SteamRemoteStorage.FileDelete(fileName);
        }
    }
#endif

    /// <summary>
    /// Steam 플랫폼 통합 매니저 (G6-04):
    /// AppID 초기화, Steam Cloud 세이브 동기화, 도전과제 8종, Steam Overlay 자동 일시정지, Rich Presence를 관리합니다.
    /// </summary>
    [DefaultExecutionOrder(-220)]
    public sealed class ScotomaSteamManager : MonoBehaviour
    {
        public const uint DefaultSteamAppId = 480; // Spacewar dev AppID (출시 시 Steamworks 발급 정식 AppID로 교체)

        private static ScotomaSteamManager instance;
        public static ScotomaSteamManager Instance => instance;

        private ISteamPlatformBackend backend;

        public static event Action<bool> OnSteamOverlayStateChanged;
        public static event Action<ScotomaAchievementId> OnAchievementUnlocked;

        public bool IsSteamReady => backend != null && backend.IsInitialized;
        public string ActiveBackendName => backend != null ? backend.BackendName : "Uninitialized";
        public string CurrentRichPresence => backend != null ? backend.CurrentRichPresence : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        public static ScotomaSteamManager EnsureInstance()
        {
            if (instance != null) return instance;
            ScotomaSteamManager existing = FindAnyObjectByType<ScotomaSteamManager>();
            if (existing != null)
            {
                instance = existing;
                return instance;
            }
            GameObject host = new GameObject("Scotoma_SteamManager");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<ScotomaSteamManager>();
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeBackend();
        }

        private void InitializeBackend()
        {
#if STEAMWORKS_NET
            var native = new NativeSteamworksBackend(NotifyOverlayActivated);
            if (native.Initialize(DefaultSteamAppId))
            {
                backend = native;
                return;
            }
#endif
            var fallback = new LocalSteamPlatformFallback();
            fallback.Initialize(DefaultSteamAppId);
            backend = fallback;
        }

        public void SetBackendForTesting(ISteamPlatformBackend customBackend)
        {
            backend = customBackend;
        }

        private void Update()
        {
            backend?.RunCallbacks();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                backend?.Shutdown();
                instance = null;
            }
        }

        public void NotifyOverlayActivated(bool active)
        {
            if (backend is LocalSteamPlatformFallback fallback)
            {
                fallback.SimulateOverlayState(active);
            }
            OnSteamOverlayStateChanged?.Invoke(active);
            if (active)
            {
                Scotoma.UI.PauseAndOptionsUI.Instance?.HandleApplicationFocusLost();
            }
        }

        public bool UnlockAchievement(ScotomaAchievementId id)
        {
            if (backend == null || !backend.IsInitialized) return false;
            string apiName = id.ToString();
            bool newlyUnlocked = backend.UnlockAchievement(apiName);
            if (newlyUnlocked)
            {
                OnAchievementUnlocked?.Invoke(id);
            }
            return newlyUnlocked;
        }

        public bool IsAchievementUnlocked(ScotomaAchievementId id)
        {
            return backend != null && backend.IsInitialized && backend.IsAchievementUnlocked(id.ToString());
        }

        public void UpdateRichPresenceForFloor(FacilityFloor floor, bool secondBlackout)
        {
            if (backend == null || !backend.IsInitialized) return;
            string status;
            switch (floor)
            {
                case FacilityFloor.BasementB1: status = "B1 Electrical Hub"; break;
                case FacilityFloor.Lobby1F: status = secondBlackout ? "1F Code Black Emergency" : "1F Main Lobby"; break;
                case FacilityFloor.ResearchLab2F: status = "2F Research Lab"; break;
                case FacilityFloor.ExperimentLab3F: status = "3F Experiment Lab"; break;
                case FacilityFloor.PatientWard4F: status = "4F Patient Ward"; break;
                case FacilityFloor.RooftopHelipad: status = "Rooftop Helipad Escape"; break;
                default: status = "Main Menu"; break;
            }
            backend.SetRichPresence("status", status);
        }

        public bool TryWriteCloudFile(string fileName, string utf8Content)
        {
            if (backend == null || !backend.IsInitialized || string.IsNullOrEmpty(fileName) || utf8Content == null) return false;
            return backend.CloudWriteBytes(fileName, System.Text.Encoding.UTF8.GetBytes(utf8Content));
        }

        public bool TryReadCloudFile(string fileName, out string utf8Content)
        {
            utf8Content = null;
            if (backend == null || !backend.IsInitialized || string.IsNullOrEmpty(fileName)) return false;
            if (!backend.CloudReadBytes(fileName, out byte[] bytes) || bytes == null || bytes.Length == 0) return false;
            utf8Content = System.Text.Encoding.UTF8.GetString(bytes);
            return true;
        }

        public bool DeleteCloudFile(string fileName)
        {
            return backend != null && backend.IsInitialized && backend.CloudDelete(fileName);
        }
    }
}
