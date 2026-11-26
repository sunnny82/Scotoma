using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scotoma.Core
{
    /// <summary>
    /// 옵트인(Opt-In) 크래시·예외 진단 로그 수집기 (G5-03).
    /// 사용자가 설정에서 진단 로그 기록에 동의한 경우에만 PII 없는 로컬 JSON 진단 보고서를
    /// Application.persistentDataPath/CrashReports/에 롤링 저장(최대 10개)합니다.
    /// </summary>
    public static class ScotomaCrashDiagnostics
    {
        public const int MaxStoredReports = 10;
        private const string CrashReportsFolderName = "CrashReports";

        private static bool initialized;
        private static int capturedExceptionCount;
        private static string lastCondition;
        private static float lastWriteRealtime = -10.0f;
        private static string customReportDirectoryOverride;
        private static readonly object writeLock = new object();

        public static bool IsInitialized => initialized;
        public static int CapturedExceptionCount => capturedExceptionCount;

        public static int GetStoredReportCount()
        {
            string dir = ReportsDirectory;
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return 0;
            return Directory.GetFiles(dir, "crash_*.json").Length;
        }

        public static string ReportsDirectory
        {
            get
            {
                if (!string.IsNullOrEmpty(customReportDirectoryOverride))
                {
                    return customReportDirectoryOverride;
                }
                return Path.Combine(Application.persistentDataPath, CrashReportsFolderName);
            }
        }

        [Serializable]
        public sealed class CrashDiagnosticReport
        {
            public string AppVersion;
            public string UnityVersion;
            public string Platform;
            public string UtcTimestamp;
            public string LogType;
            public string ActiveScene;
            public string CurrentFloor;
            public string Condition;
            public string StackTrace;
        }

        public static void SetCustomDirectoryForTesting(string directoryPath)
        {
            customReportDirectoryOverride = directoryPath;
            capturedExceptionCount = 0;
            lastCondition = null;
            lastWriteRealtime = -10.0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            Application.logMessageReceivedThreaded += HandleLogThreaded;
        }

        public static void Shutdown()
        {
            if (!initialized) return;
            Application.logMessageReceivedThreaded -= HandleLogThreaded;
            initialized = false;
        }

        /// <summary>
        /// 테스트 및 명시적 예외 보고용 진입점. 옵트인(CrashDiagnosticsEnabled)이 켜진 경우에만 기록합니다.
        /// </summary>
        public static bool RecordExceptionIfOptedIn(string condition, string stackTrace, LogType type = LogType.Exception)
        {
            if (!ScotomaUserSettings.CrashDiagnosticsEnabled)
            {
                return false;
            }
            if (type != LogType.Exception && type != LogType.Assert)
            {
                return false;
            }

            return WriteReportInternal(condition, stackTrace, type);
        }

        private static void HandleLogThreaded(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Assert) return;
            if (!ScotomaUserSettings.CrashDiagnosticsEnabled) return;

            // 동일 예외 스팸 쓰로틀 (1초 이내 동일 메시지 무시)
            float now = Time.realtimeSinceStartup;
            if (string.Equals(condition, lastCondition, StringComparison.Ordinal) && (now - lastWriteRealtime) < 1.0f)
            {
                return;
            }
            lastCondition = condition;
            lastWriteRealtime = now;
            WriteReportInternal(condition, stackTrace, type);
        }

        private static bool WriteReportInternal(string condition, string stackTrace, LogType type)
        {
            try
            {
                string dir = ReportsDirectory;
                if (string.IsNullOrWhiteSpace(dir)) return false;

                string sceneName = "Unknown";
                string floorName = "Unknown";
                try
                {
                    sceneName = SceneManager.GetActiveScene().name;
                    if (FloorTransitionManager.Instance != null)
                    {
                        floorName = FloorTransitionManager.Instance.CurrentFloor.ToString();
                    }
                }
                catch
                {
                    // 백그라운드 스레드 호출 시 안전 폴백
                }

                CrashDiagnosticReport report = new CrashDiagnosticReport
                {
                    AppVersion = Application.version,
                    UnityVersion = Application.unityVersion,
                    Platform = Application.platform.ToString(),
                    UtcTimestamp = DateTime.UtcNow.ToString("O"),
                    LogType = type.ToString(),
                    ActiveScene = sceneName,
                    CurrentFloor = floorName,
                    Condition = Truncate(condition, 600),
                    StackTrace = Truncate(stackTrace, 2400)
                };

                string json = JsonUtility.ToJson(report, true);
                lock (writeLock)
                {
                    Directory.CreateDirectory(dir);
                    string fileName = $"crash_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_{capturedExceptionCount}.json";
                    File.WriteAllText(Path.Combine(dir, fileName), json, Encoding.UTF8);
                    capturedExceptionCount++;
                    PruneOldReports(dir);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void PruneOldReports(string dir)
        {
            string[] files = Directory.GetFiles(dir, "crash_*.json");
            if (files.Length <= MaxStoredReports) return;
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            int toDelete = files.Length - MaxStoredReports;
            for (int i = 0; i < toDelete; i++)
            {
                try { File.Delete(files[i]); } catch { }
            }
        }

        private static string Truncate(string input, int maxLen)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            return input.Length <= maxLen ? input : input.Substring(0, maxLen);
        }
    }
}
