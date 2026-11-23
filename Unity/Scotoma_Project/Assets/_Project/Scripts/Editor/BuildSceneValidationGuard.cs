using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// 빌드 전 Build Settings 정합성 검사 결과 스냅샷.
    /// (차단 대상 오류와 비차단 경고를 명확히 분리하여 에디터 메뉴·IPreprocessBuildWithReport·자동 검증에서 공통 사용합니다.)
    /// </summary>
    public sealed class BuildSceneAuditResult
    {
        public readonly List<string> MissingExistingStoryScenes = new List<string>();
        public readonly List<string> DisabledExistingStoryScenes = new List<string>();
        public readonly List<string> BrokenEnabledBuildEntries = new List<string>();
        public readonly List<string> DuplicateEnabledBuildEntries = new List<string>();
        public readonly List<string> NonCanonicalEnabledScenes = new List<string>();
        public readonly List<string> PendingNotYetCreatedScenes = new List<string>();
        public readonly List<string> VerifiedEnabledStoryScenes = new List<string>();
        public string InvalidFirstScenePath = string.Empty;
        public string SceneListSource = "Global Scene List (EditorBuildSettings)";
        public bool IsUsingBuildProfileOverride = false;

        public bool HasBlockingErrors =>
            MissingExistingStoryScenes.Count > 0 ||
            DisabledExistingStoryScenes.Count > 0 ||
            BrokenEnabledBuildEntries.Count > 0 ||
            DuplicateEnabledBuildEntries.Count > 0 ||
            !string.IsNullOrEmpty(InvalidFirstScenePath);

        public bool HasWarnings => NonCanonicalEnabledScenes.Count > 0;
    }

    /// <summary>
    /// 플레이어 빌드 직전(IPreprocessBuildWithReport)에 프로젝트에 존재하는 정식 스토리 씬(Main, 1F~4F, 옥상)이
    /// Build Settings에서 누락되거나 비활성화되지 않았는지 자동 검증하고, 이상 발견 시 빌드를 즉시 차단합니다.
    /// </summary>
    public sealed class BuildSceneValidationGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report != null && (report.summary.options & BuildOptions.IncludeTestAssemblies) != 0)
            {
                Debug.Log("[Scotoma] 테스트 어셈블리 포함 빌드이므로 스토리 씬 차단 검증을 건너뜁니다.");
                return;
            }

            BuildSceneAuditResult result = AuditCurrentBuildSettings();
            string formatted = FormatAuditReport(result);

            if (result.HasBlockingErrors)
            {
                Debug.LogError(formatted);
                throw new BuildFailedException(
                    "[Scotoma] Build Settings 씬 누락/오류가 감지되어 빌드를 차단했습니다.\n" +
                    "Unity 상단 메뉴 'Scotoma -> Scenes -> Sync Build Settings (Main -> 1F -> 2F -> 3F -> 4F -> RF)'를 실행한 뒤 다시 빌드하세요.\n\n" +
                    formatted);
            }

            if (result.HasWarnings)
            {
                Debug.LogWarning(formatted);
            }
            else
            {
                Debug.Log(formatted);
            }
        }

        [MenuItem("Scotoma/Scenes/Validate Build Settings (Pre-Build Check)", priority = 35)]
        public static void RunPreBuildValidationFromMenu()
        {
            BuildSceneAuditResult result = AuditCurrentBuildSettings();
            string formatted = FormatAuditReport(result);

            if (result.HasBlockingErrors)
            {
                Debug.LogError(formatted);
            }
            else if (result.HasWarnings)
            {
                Debug.LogWarning(formatted);
            }
            else
            {
                Debug.Log(formatted);
            }
        }

        /// <summary>
        /// 현재 활성 BuildProfile 오버라이드(또는 글로벌 EditorBuildSettings)와 디스크 상의 정규 스토리 씬 목록을 대조해 검증 결과를 생성합니다.
        /// </summary>
        public static BuildSceneAuditResult AuditCurrentBuildSettings()
        {
            EditorBuildSettingsScene[] effectiveScenes = FloorSceneRegistryTools.ResolveEffectiveBuildScenes(
                out string sourceDescription,
                out bool isUsingBuildProfileOverride);

            return EvaluateBuildScenes(
                FloorSceneRegistryTools.CanonicalStoryScenes,
                FloorSceneRegistryTools.MainScenePath,
                effectiveScenes,
                FloorSceneRegistryTools.SceneAssetExists,
                sourceDescription,
                isUsingBuildProfileOverride);
        }

        /// <summary>
        /// 에디터 상태를 변경하지 않고 임의의 씬 목록/Build Settings 조합을 순수 검증하는 핵심 로직.
        /// </summary>
        public static BuildSceneAuditResult EvaluateBuildScenes(
            IReadOnlyList<string> canonicalScenes,
            string requiredFirstScenePath,
            EditorBuildSettingsScene[] buildScenes,
            Func<string, bool> sceneExistsPredicate,
            string sceneListSource = "Global Scene List (EditorBuildSettings)",
            bool isUsingBuildProfileOverride = false)
        {
            BuildSceneAuditResult result = new BuildSceneAuditResult
            {
                SceneListSource = string.IsNullOrWhiteSpace(sceneListSource)
                    ? "Global Scene List (EditorBuildSettings)"
                    : sceneListSource,
                IsUsingBuildProfileOverride = isUsingBuildProfileOverride
            };
            if (canonicalScenes == null || sceneExistsPredicate == null)
            {
                return result;
            }

            EditorBuildSettingsScene[] safeBuildScenes = buildScenes ?? Array.Empty<EditorBuildSettingsScene>();
            HashSet<string> canonicalSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < canonicalScenes.Count; i++)
            {
                canonicalSet.Add(NormalizeAssetPath(canonicalScenes[i]));
            }

            // Build Settings 내 경로별 상태 집계 및 깨진 항목·중복 항목·비정규 씬 탐지
            Dictionary<string, bool> buildSceneEnabledMap = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenEnabledPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string firstEnabledPath = string.Empty;

            for (int i = 0; i < safeBuildScenes.Length; i++)
            {
                EditorBuildSettingsScene entry = safeBuildScenes[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.path)) continue;

                string normalizedPath = NormalizeAssetPath(entry.path);

                if (buildSceneEnabledMap.TryGetValue(normalizedPath, out bool prevEnabled))
                {
                    buildSceneEnabledMap[normalizedPath] = prevEnabled || entry.enabled;
                }
                else
                {
                    buildSceneEnabledMap[normalizedPath] = entry.enabled;
                }

                if (!entry.enabled) continue;

                if (string.IsNullOrEmpty(firstEnabledPath))
                {
                    firstEnabledPath = normalizedPath;
                }

                if (!seenEnabledPaths.Add(normalizedPath) && !result.DuplicateEnabledBuildEntries.Contains(normalizedPath))
                {
                    result.DuplicateEnabledBuildEntries.Add(normalizedPath);
                }

                if (!sceneExistsPredicate(normalizedPath))
                {
                    result.BrokenEnabledBuildEntries.Add(normalizedPath);
                }
                else if (!canonicalSet.Contains(normalizedPath))
                {
                    result.NonCanonicalEnabledScenes.Add(normalizedPath);
                }
            }

            // 1. 디스크에 존재하는 모든 정규 스토리 씬이 Build Settings에 등록 및 활성화되어 있는지 확인
            for (int i = 0; i < canonicalScenes.Count; i++)
            {
                string canonicalPath = NormalizeAssetPath(canonicalScenes[i]);
                bool existsOnDisk = sceneExistsPredicate(canonicalPath);

                if (!existsOnDisk)
                {
                    result.PendingNotYetCreatedScenes.Add(canonicalPath);
                    continue;
                }

                if (!buildSceneEnabledMap.TryGetValue(canonicalPath, out bool isEnabled))
                {
                    result.MissingExistingStoryScenes.Add(canonicalPath);
                }
                else if (!isEnabled)
                {
                    result.DisabledExistingStoryScenes.Add(canonicalPath);
                }
                else
                {
                    result.VerifiedEnabledStoryScenes.Add(canonicalPath);
                }
            }

            // 2. 첫 번째 활성 씬(Index 0)이 타이틀(Main.unity)인지 검증
            string normalizedRequiredFirst = NormalizeAssetPath(requiredFirstScenePath);
            if (!string.IsNullOrEmpty(normalizedRequiredFirst) && sceneExistsPredicate(normalizedRequiredFirst))
            {
                if (string.IsNullOrEmpty(firstEnabledPath))
                {
                    result.InvalidFirstScenePath = "(활성화된 시작 씬 없음)";
                }
                else if (!string.Equals(firstEnabledPath, normalizedRequiredFirst, StringComparison.OrdinalIgnoreCase))
                {
                    result.InvalidFirstScenePath = firstEnabledPath;
                }
            }

            return result;
        }

        public static string FormatAuditReport(BuildSceneAuditResult result)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== SCOTOMA 빌드 전 씬 정합성 점검 (Pre-Build Scene Guard) ===");
            sb.AppendLine($"[INFO] 검사 대상 씬 목록: {result.SceneListSource}");

            if (result.VerifiedEnabledStoryScenes.Count > 0)
            {
                sb.AppendLine($"[PASS] 빌드 포함 스토리 씬 ({result.VerifiedEnabledStoryScenes.Count}개): {FormatSceneNames(result.VerifiedEnabledStoryScenes)}");
            }

            if (result.PendingNotYetCreatedScenes.Count > 0)
            {
                sb.AppendLine($"[INFO] 미제작 대기 씬 ({result.PendingNotYetCreatedScenes.Count}개): {FormatSceneNames(result.PendingNotYetCreatedScenes)} (런타임 폴백 자동 유지)");
            }

            for (int i = 0; i < result.MissingExistingStoryScenes.Count; i++)
            {
                sb.AppendLine($"[FAIL] Build Settings 누락 씬: {result.MissingExistingStoryScenes[i]} (프로젝트에 존재하지만 빌드에서 빠져 런타임 건너뜀 발생 위험)");
            }

            for (int i = 0; i < result.DisabledExistingStoryScenes.Count; i++)
            {
                sb.AppendLine($"[FAIL] Build Settings 체크 해제(비활성) 씬: {result.DisabledExistingStoryScenes[i]}");
            }

            if (!string.IsNullOrEmpty(result.InvalidFirstScenePath))
            {
                sb.AppendLine($"[FAIL] 시작 씬(Index 0) 불일치: 현재 '{result.InvalidFirstScenePath}' -> 필수 시작 씬은 '{FloorSceneRegistryTools.MainScenePath}'입니다.");
            }

            for (int i = 0; i < result.BrokenEnabledBuildEntries.Count; i++)
            {
                sb.AppendLine($"[FAIL] 존재하지 않는 깨진 씬 항목: {result.BrokenEnabledBuildEntries[i]}");
            }

            for (int i = 0; i < result.DuplicateEnabledBuildEntries.Count; i++)
            {
                sb.AppendLine($"[FAIL] 중복 등록된 활성 씬: {result.DuplicateEnabledBuildEntries[i]}");
            }

            for (int i = 0; i < result.NonCanonicalEnabledScenes.Count; i++)
            {
                sb.AppendLine($"[WARN] 비정규/개발용 씬이 빌드에 활성화되어 있습니다: {result.NonCanonicalEnabledScenes[i]}");
            }

            if (result.HasBlockingErrors)
            {
                if (result.IsUsingBuildProfileOverride)
                {
                    sb.AppendLine("[ACTION] 해결 방법: 메뉴 'Scotoma -> Scenes -> Sync Build Settings (Main -> 1F -> 2F -> 3F -> 4F -> RF)'를 실행해 글로벌 + 활성 BuildProfile 씬 목록을 함께 동기화하거나, Build Profiles 창에서 해당 프로필의 씬 목록을 보정하세요.");
                }
                else
                {
                    sb.AppendLine("[ACTION] 해결 방법: Unity 상단 메뉴 'Scotoma -> Scenes -> Sync Build Settings (Main -> 1F -> 2F -> 3F -> 4F -> RF)' 실행 후 다시 확인하세요.");
                }
            }
            else
            {
                sb.AppendLine("[PASS] 빌드 차단 오류 없음 — 안전하게 플레이어 빌드를 진행할 수 있습니다.");
            }

            return sb.ToString();
        }

        private static string NormalizeAssetPath(string path)
        {
            return string.IsNullOrWhiteSpace(path) ? string.Empty : path.Trim().Replace('\\', '/');
        }

        private static string FormatSceneNames(IReadOnlyList<string> paths)
        {
            string[] names = new string[paths.Count];
            for (int i = 0; i < paths.Count; i++)
            {
                names[i] = Path.GetFileNameWithoutExtension(paths[i]);
            }
            return string.Join(" -> ", names);
        }
    }
}
