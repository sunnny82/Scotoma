using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.Core
{
    [Serializable]
    public struct NamedSceneMarker
    {
        public string Key;
        public GameObject Target;
    }

    /// <summary>
    /// 씬별 핵심 게임플레이 마커·오브젝트 참조를 직렬화 보관하여 런타임 문자열 기반 GameObject.Find 탐색을
    /// 제거하는 명시적 층별 마커 레지스트리(G4-04).
    /// </summary>
    [DefaultExecutionOrder(-260)]
    public sealed class FloorSceneMarkerRegistry : MonoBehaviour
    {
        private static FloorSceneMarkerRegistry activeInstance;
        private static int fallbackFindCountThisScene = 0;

        public static FloorSceneMarkerRegistry Active => activeInstance;
        public static int FallbackFindCountThisScene => fallbackFindCountThisScene;

        [SerializeField] private FacilityFloor floor = FacilityFloor.Lobby1F;
        [SerializeField] private NamedSceneMarker[] markers = Array.Empty<NamedSceneMarker>();

        private readonly Dictionary<string, GameObject> lookup = new Dictionary<string, GameObject>(32, StringComparer.Ordinal);
        private bool lookupBuilt = false;

        public FacilityFloor Floor => floor;
        public int RegisteredMarkerCount => markers != null ? markers.Length : 0;

        public void ConfigureEditorMarkers(FacilityFloor targetFloor, NamedSceneMarker[] entries)
        {
            floor = targetFloor;
            markers = entries ?? Array.Empty<NamedSceneMarker>();
            lookupBuilt = false;
        }

        private void Awake()
        {
            activeInstance = this;
            fallbackFindCountThisScene = 0;
            RebuildLookup();
        }

        private void OnEnable()
        {
            activeInstance = this;
            if (!lookupBuilt)
            {
                RebuildLookup();
            }
        }

        private void OnDestroy()
        {
            if (activeInstance == this)
            {
                activeInstance = null;
            }
        }

        public void RebuildLookup()
        {
            lookup.Clear();
            if (markers != null)
            {
                for (int i = 0; i < markers.Length; i++)
                {
                    NamedSceneMarker entry = markers[i];
                    if (string.IsNullOrEmpty(entry.Key) || entry.Target == null) continue;
                    lookup[entry.Key] = entry.Target;
                }
            }
            lookupBuilt = true;
        }

        public bool TryGetMarker(string key, out GameObject target)
        {
            if (string.IsNullOrEmpty(key))
            {
                target = null;
                return false;
            }
            if (!lookupBuilt)
            {
                RebuildLookup();
            }
            if (lookup.TryGetValue(key, out target) && target != null)
            {
                return true;
            }
            target = null;
            return false;
        }

        public static void ResetFallbackCounter()
        {
            fallbackFindCountThisScene = 0;
        }

        private static FloorSceneMarkerRegistry ResolveActiveRegistry()
        {
            if (activeInstance != null && activeInstance.gameObject.scene == SceneManager.GetActiveScene())
            {
                return activeInstance;
            }
            FloorSceneMarkerRegistry found = UnityEngine.Object.FindAnyObjectByType<FloorSceneMarkerRegistry>();
            if (found != null)
            {
                activeInstance = found;
                if (!found.lookupBuilt) found.RebuildLookup();
            }
            return found;
        }

        /// <summary>
        /// 활성 씬의 FloorSceneMarkerRegistry에서 직렬화 마커를 우선 조회합니다.
        /// 레지스트리가 없는 격리 테스트 씬에서만 안전 폴백(GameObject.Find)을 수행합니다.
        /// </summary>
        public static GameObject ResolveObject(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;

            FloorSceneMarkerRegistry reg = ResolveActiveRegistry();
            if (reg != null)
            {
                if (reg.TryGetMarker(key, out GameObject mapped))
                {
                    return mapped;
                }
                // 레지스트리가 존재하는 정규 씬에서는 등록되지 않은 선택적 마커(예: 다른 층 전용 또는 선택 앵커)에 대해
                // 불필요한 GameObject.Find 폴백 없이 즉시 null 반환
                return null;
            }

            fallbackFindCountThisScene++;
            return GameObject.Find(key);
        }

        public static GameObject ResolveFirstObject(params string[] candidateKeys)
        {
            if (candidateKeys == null) return null;
            for (int i = 0; i < candidateKeys.Length; i++)
            {
                GameObject obj = ResolveObject(candidateKeys[i]);
                if (obj != null) return obj;
            }
            return null;
        }

        public static Transform ResolveFirstTransform(params string[] candidateKeys)
        {
            GameObject obj = ResolveFirstObject(candidateKeys);
            return obj != null ? obj.transform : null;
        }

        public static Vector3 ResolvePosition(string key, Vector3 fallback)
        {
            GameObject obj = ResolveObject(key);
            return obj != null ? obj.transform.position : fallback;
        }
    }
}
