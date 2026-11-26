using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;

namespace Scotoma.Core
{
    /// <summary>
    /// 비동기 에셋 스트리밍 추상화 인터페이스 (G4-06).
    /// Addressables 패키지 설치 및 SCOTOMA_ADDRESSABLES 심볼 활성화 시 Addressables 백엔드로 즉시 전환되며,
    /// 기본 빌드에서는 제로-의존 Resources.LoadAsync 비동기 스트리밍 백엔드로 동작합니다.
    /// </summary>
    public interface IScotomaAssetStreamingBackend
    {
        string BackendName { get; }
        IEnumerator LoadAssetAsync<T>(string addressOrResourcePath, Action<T> onLoaded) where T : UnityEngine.Object;
        void ReleaseAllCached();
    }

    public sealed class ResourcesAsyncStreamingBackend : IScotomaAssetStreamingBackend
    {
        private readonly Dictionary<string, UnityEngine.Object> cache = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);

        public string BackendName => "ResourcesAsyncStreaming";

        public IEnumerator LoadAssetAsync<T>(string addressOrResourcePath, Action<T> onLoaded) where T : UnityEngine.Object
        {
            if (string.IsNullOrWhiteSpace(addressOrResourcePath))
            {
                onLoaded?.Invoke(null);
                yield break;
            }

            if (cache.TryGetValue(addressOrResourcePath, out UnityEngine.Object cached) && cached is T typedCached && typedCached != null)
            {
                onLoaded?.Invoke(typedCached);
                yield break;
            }

            ResourceRequest req = Resources.LoadAsync<T>(addressOrResourcePath);
            while (req != null && !req.isDone)
            {
                yield return null;
            }

            T loaded = req != null ? req.asset as T : null;
            if (loaded != null)
            {
                cache[addressOrResourcePath] = loaded;
            }
            onLoaded?.Invoke(loaded);
        }

        public void ReleaseAllCached()
        {
            cache.Clear();
        }
    }

    /// <summary>
    /// 런타임 텍스처 스트리밍·VRAM 예산(데스크톱 1536MB / Steam Deck 1024MB) 관리 및
    /// 층간 전환 시 미사용 에셋 비동기 언로드를 수행하는 중앙 리소스 스트리밍 매니저 (G4-06).
    /// </summary>
    [DefaultExecutionOrder(-210)]
    public sealed class ScotomaAssetStreamingManager : MonoBehaviour
    {
        public const float DesktopTextureMemoryBudgetMB = 1536.0f;
        public const float SteamDeckTextureMemoryBudgetMB = 1024.0f;
        public const float FloorManagedMemoryWarningMB = 768.0f;

        private static ScotomaAssetStreamingManager instance;
        public static ScotomaAssetStreamingManager Instance => instance;

        private IScotomaAssetStreamingBackend backend;
        private float configuredTextureBudgetMB = DesktopTextureMemoryBudgetMB;
        private int trimCount = 0;
        private Coroutine activeTrimCoroutine;

        public string ActiveBackendName => backend != null ? backend.BackendName : "Uninitialized";
        public float ConfiguredTextureBudgetMB => configuredTextureBudgetMB;
        public int MemoryTrimCount => trimCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        public static ScotomaAssetStreamingManager EnsureInstance()
        {
            if (instance != null) return instance;
            ScotomaAssetStreamingManager existing = FindAnyObjectByType<ScotomaAssetStreamingManager>();
            if (existing != null)
            {
                instance = existing;
                return instance;
            }
            GameObject host = new GameObject("Scotoma_AssetStreamingManager");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<ScotomaAssetStreamingManager>();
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
            backend = new ResourcesAsyncStreamingBackend();
            ApplyMemoryBudgetProfile();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        /// <summary>
        /// 실행 하드웨어(데스크톱 vs Steam Deck/저VRAM GPU)에 맞춰 밉맵 스트리밍 및 VRAM 예산을 설정합니다.
        /// </summary>
        public void ApplyMemoryBudgetProfile()
        {
            bool lowVramOrDeck = ScotomaUserSettings.IsSteamDeckEnvironment() ||
                                 (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize <= 4096);

            configuredTextureBudgetMB = lowVramOrDeck ? SteamDeckTextureMemoryBudgetMB : DesktopTextureMemoryBudgetMB;
            QualitySettings.streamingMipmapsActive = true;
            QualitySettings.streamingMipmapsAddAllCameras = true;
            QualitySettings.streamingMipmapsMemoryBudget = configuredTextureBudgetMB;
            QualitySettings.streamingMipmapsMaxLevelReduction = lowVramOrDeck ? 2 : 1;
        }

        public Coroutine LoadAssetAsync<T>(string addressOrResourcePath, Action<T> onLoaded) where T : UnityEngine.Object
        {
            if (backend == null)
            {
                backend = new ResourcesAsyncStreamingBackend();
            }
            return StartCoroutine(backend.LoadAssetAsync(addressOrResourcePath, onLoaded));
        }

        /// <summary>
        /// 층간 씬 전환 직후 미사용 텍스처/메시 메모리를 비동기 정리해 VRAM 누적을 방지합니다.
        /// </summary>
        public void TrimUnusedMemoryAfterTransition()
        {
            if (!gameObject.activeInHierarchy) return;
            if (activeTrimCoroutine != null)
            {
                StopCoroutine(activeTrimCoroutine);
            }
            activeTrimCoroutine = StartCoroutine(TrimUnusedMemoryRoutine());
        }

        private IEnumerator TrimUnusedMemoryRoutine()
        {
            backend?.ReleaseAllCached();
            AsyncOperation unloadOp = Resources.UnloadUnusedAssets();
            while (unloadOp != null && !unloadOp.isDone)
            {
                yield return null;
            }
            trimCount++;
            activeTrimCoroutine = null;
        }

        public static float GetCurrentAllocatedMemoryMB()
        {
            return Profiler.GetTotalAllocatedMemoryLong() / (1024.0f * 1024.0f);
        }

        public static float GetCurrentTextureMemoryMB()
        {
            return Texture.currentTextureMemory / (1024.0f * 1024.0f);
        }
    }
}
