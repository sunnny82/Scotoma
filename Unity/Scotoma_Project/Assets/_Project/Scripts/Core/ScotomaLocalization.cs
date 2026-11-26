using System;
using System.Collections.Generic;
using UnityEngine;

namespace Scotoma.Core
{
    /// <summary>
    /// 지원 언어 로케일 열거형 (G3-04: 최소 ko + en 지원).
    /// </summary>
    public enum ScotomaLanguage
    {
        Korean = 0,
        English = 1
    }

    /// <summary>
    /// Resources/Localization/strings_{ko|en}.json 기반 제로-의존·IL2CPP 안전 다국어 로컬라이제이션 시스템 (G3-04).
    /// OS 언어 자동 감지, 키 기반 조회(Get), 한국어 원문 자동 번역 폴백(Translate) 및 실시간 언어 전환 이벤트를 제공합니다.
    /// </summary>
    public static class ScotomaLocalization
    {
        private const string ResourcePrefix = "Localization/strings_";

        [Serializable]
        private sealed class LocalizationEntry
        {
            public string key;
            public string value;
        }

        [Serializable]
        private sealed class LocalizationTableJson
        {
            public string locale;
            public LocalizationEntry[] entries;
        }

        private static bool initialized;
        private static ScotomaLanguage currentLanguage = ScotomaLanguage.Korean;
        private static readonly Dictionary<string, string> koTable = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> enTable = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> koToEnLookup = new Dictionary<string, string>(StringComparer.Ordinal);

        public static event Action<ScotomaLanguage> OnLanguageChanged;

        public static ScotomaLanguage CurrentLanguage
        {
            get
            {
                EnsureLoaded();
                return currentLanguage;
            }
        }

        public static int KoreanEntryCount
        {
            get
            {
                EnsureLoaded();
                return koTable.Count;
            }
        }

        public static int EnglishEntryCount
        {
            get
            {
                EnsureLoaded();
                return enTable.Count;
            }
        }

        public static void EnsureLoaded()
        {
            if (initialized) return;
            initialized = true;
            LoadTable("ko", koTable);
            LoadTable("en", enTable);

            koToEnLookup.Clear();
            foreach (KeyValuePair<string, string> kv in koTable)
            {
                if (!string.IsNullOrEmpty(kv.Value) && enTable.TryGetValue(kv.Key, out string enVal) && !string.IsNullOrEmpty(enVal))
                {
                    if (!koToEnLookup.ContainsKey(kv.Value))
                    {
                        koToEnLookup[kv.Value] = enVal;
                    }
                }
            }

            currentLanguage = ScotomaUserSettings.Language;
        }

        public static void SetLanguage(ScotomaLanguage language)
        {
            EnsureLoaded();
            if (currentLanguage == language) return;
            currentLanguage = language;
            OnLanguageChanged?.Invoke(currentLanguage);
        }

        public static string Get(string key, string fallback = "")
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(key)) return fallback ?? string.Empty;
            Dictionary<string, string> active = currentLanguage == ScotomaLanguage.English ? enTable : koTable;
            if (active.TryGetValue(key, out string val) && !string.IsNullOrEmpty(val))
            {
                return val;
            }
            if (koTable.TryGetValue(key, out string koFallback) && !string.IsNullOrEmpty(koFallback))
            {
                return koFallback;
            }
            return fallback ?? key;
        }

        /// <summary>
        /// 현재 언어가 영어일 때 등록된 한국어 문자열을 영어로 자동 번역 반환합니다(미등록 시 원문 유지).
        /// </summary>
        public static string Translate(string koreanText)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(koreanText) || currentLanguage == ScotomaLanguage.Korean)
            {
                return koreanText ?? string.Empty;
            }
            return koToEnLookup.TryGetValue(koreanText, out string translated) ? translated : koreanText;
        }

        public static string GetLanguageDisplayName(ScotomaLanguage lang)
        {
            return lang == ScotomaLanguage.English ? "English (EN)" : "한국어 (KO)";
        }

        public static ScotomaLanguage DetectSystemDefaultLanguage()
        {
            return Application.systemLanguage == SystemLanguage.Korean
                ? ScotomaLanguage.Korean
                : ScotomaLanguage.English;
        }

        private static void LoadTable(string localeCode, Dictionary<string, string> target)
        {
            target.Clear();
            TextAsset asset = Resources.Load<TextAsset>(ResourcePrefix + localeCode);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                return;
            }

            try
            {
                LocalizationTableJson parsed = JsonUtility.FromJson<LocalizationTableJson>(asset.text);
                if (parsed == null || parsed.entries == null) return;
                for (int i = 0; i < parsed.entries.Length; i++)
                {
                    LocalizationEntry e = parsed.entries[i];
                    if (e != null && !string.IsNullOrEmpty(e.key))
                    {
                        target[e.key] = e.value ?? string.Empty;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ScotomaLocalization] 테이블 로드 실패({localeCode}): {ex.Message}");
            }
        }
    }
}
