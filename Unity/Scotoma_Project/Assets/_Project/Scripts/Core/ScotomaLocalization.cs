using System;
using System.Collections.Generic;
using UnityEngine;

namespace Scotoma.Core
{
    /// <summary>
    /// 지원 언어 로케일 열거형 (G3-04: ko/en, G3-07: ja/zh-Hans 4개 언어 확장).
    /// </summary>
    public enum ScotomaLanguage
    {
        Korean = 0,
        English = 1,
        Japanese = 2,
        SimplifiedChinese = 3
    }

    /// <summary>
    /// Resources/Localization/strings_{ko|en|ja|zh}.json 기반 제로-의존·IL2CPP 안전 다국어 로컬라이제이션 시스템 (G3-04, G3-07).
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
        private static readonly Dictionary<string, string> jaTable = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> zhTable = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> koToEnLookup = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> koToJaLookup = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> koToZhLookup = new Dictionary<string, string>(StringComparer.Ordinal);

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

        public static int JapaneseEntryCount
        {
            get
            {
                EnsureLoaded();
                return jaTable.Count;
            }
        }

        public static int SimplifiedChineseEntryCount
        {
            get
            {
                EnsureLoaded();
                return zhTable.Count;
            }
        }

        public static int GetEntryCount(ScotomaLanguage lang)
        {
            EnsureLoaded();
            return GetTableForLanguage(lang).Count;
        }

        public static bool RequiresExtendedCjkFont(ScotomaLanguage lang)
        {
            return lang == ScotomaLanguage.Japanese || lang == ScotomaLanguage.SimplifiedChinese;
        }

        public static ScotomaLanguage NormalizeLanguage(int raw)
        {
            if (raw >= (int)ScotomaLanguage.Korean && raw <= (int)ScotomaLanguage.SimplifiedChinese)
            {
                return (ScotomaLanguage)raw;
            }
            return ScotomaLanguage.Korean;
        }

        public static ScotomaLanguage NextLanguage(ScotomaLanguage current)
        {
            int next = ((int)current + 1) % 4;
            return (ScotomaLanguage)next;
        }

        public static void EnsureLoaded()
        {
            if (initialized) return;
            initialized = true;
            LoadTable("ko", koTable);
            LoadTable("en", enTable);
            LoadTable("ja", jaTable);
            LoadTable("zh", zhTable);

            BuildReverseLookup(enTable, koToEnLookup);
            BuildReverseLookup(jaTable, koToJaLookup);
            BuildReverseLookup(zhTable, koToZhLookup);

            currentLanguage = ScotomaUserSettings.Language;
        }

        public static void ReloadTablesForTesting()
        {
            initialized = false;
            EnsureLoaded();
        }

        public static void SetLanguage(ScotomaLanguage language)
        {
            EnsureLoaded();
            ScotomaLanguage norm = NormalizeLanguage((int)language);
            if (currentLanguage == norm) return;
            currentLanguage = norm;
            OnLanguageChanged?.Invoke(currentLanguage);
        }

        public static string Get(string key, string fallback = "")
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(key)) return fallback ?? string.Empty;
            Dictionary<string, string> active = GetTableForLanguage(currentLanguage);
            if (active.TryGetValue(key, out string val) && !string.IsNullOrEmpty(val))
            {
                return val;
            }
            if (enTable.TryGetValue(key, out string enFallback) && !string.IsNullOrEmpty(enFallback))
            {
                return enFallback;
            }
            if (koTable.TryGetValue(key, out string koFallback) && !string.IsNullOrEmpty(koFallback))
            {
                return koFallback;
            }
            return fallback ?? key;
        }

        /// <summary>
        /// 현재 선택 언어에 맞춰 등록된 한국어 문자열을 자동 번역 반환합니다(미등록 시 원문 유지).
        /// </summary>
        public static string Translate(string koreanText)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(koreanText) || currentLanguage == ScotomaLanguage.Korean)
            {
                return koreanText ?? string.Empty;
            }

            Dictionary<string, string> lookup = currentLanguage == ScotomaLanguage.Japanese
                ? koToJaLookup
                : currentLanguage == ScotomaLanguage.SimplifiedChinese
                    ? koToZhLookup
                    : koToEnLookup;

            return lookup.TryGetValue(koreanText, out string translated) ? translated : koreanText;
        }

        public static string GetLanguageDisplayName(ScotomaLanguage lang)
        {
            switch (lang)
            {
                case ScotomaLanguage.English: return "English (EN)";
                case ScotomaLanguage.Japanese: return "日本語 (JA)";
                case ScotomaLanguage.SimplifiedChinese: return "简体中文 (ZH)";
                default: return "한국어 (KO)";
            }
        }

        public static string GetLocaleCode(ScotomaLanguage lang)
        {
            switch (lang)
            {
                case ScotomaLanguage.English: return "en";
                case ScotomaLanguage.Japanese: return "ja";
                case ScotomaLanguage.SimplifiedChinese: return "zh-Hans";
                default: return "ko";
            }
        }

        public static ScotomaLanguage DetectSystemDefaultLanguage()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Korean:
                    return ScotomaLanguage.Korean;
                case SystemLanguage.Japanese:
                    return ScotomaLanguage.Japanese;
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.ChineseTraditional:
                    return ScotomaLanguage.SimplifiedChinese;
                default:
                    return ScotomaLanguage.English;
            }
        }

        private static Dictionary<string, string> GetTableForLanguage(ScotomaLanguage lang)
        {
            switch (lang)
            {
                case ScotomaLanguage.English: return enTable;
                case ScotomaLanguage.Japanese: return jaTable;
                case ScotomaLanguage.SimplifiedChinese: return zhTable;
                default: return koTable;
            }
        }

        private static void BuildReverseLookup(Dictionary<string, string> targetTable, Dictionary<string, string> reverseLookup)
        {
            reverseLookup.Clear();
            foreach (KeyValuePair<string, string> kv in koTable)
            {
                if (!string.IsNullOrEmpty(kv.Value) && targetTable.TryGetValue(kv.Key, out string val) && !string.IsNullOrEmpty(val))
                {
                    if (!reverseLookup.ContainsKey(kv.Value))
                    {
                        reverseLookup[kv.Value] = val;
                    }
                }
            }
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
