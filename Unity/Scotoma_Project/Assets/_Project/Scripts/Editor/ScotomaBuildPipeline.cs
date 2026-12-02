using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// 헤드리스 Unity CLI(-batchmode -executeMethod) 및 에디터 메뉴용 자동화 검증·Windows x64 IL2CPP 빌드·SteamPipe VDF 파이프라인 (G5-05).
    /// </summary>
    public static class ScotomaBuildPipeline
    {
        public const string DefaultReleaseOutputRelative = "Builds/Windows64_Release/SCOTOMA.exe";
        public const string DefaultDevOutputRelative = "Builds/Windows64_Dev/SCOTOMA.exe";

        [MenuItem("Scotoma/Build/Run Pre-Build Validation (G5-01 & G5-04 & G5-05)")]
        public static void RunPreBuildValidationMenu()
        {
            bool ok = RunPreBuildValidationInternal(false, out string summary);
            if (ok)
            {
                Debug.Log("[ScotomaBuildPipeline] Pre-Build Validation PASS:\n" + summary);
            }
            else
            {
                Debug.LogError("[ScotomaBuildPipeline] Pre-Build Validation FAIL:\n" + summary);
            }
        }

        /// <summary>
        /// CI 헤드리스 사전 검증 엔트리포인트: -executeMethod Scotoma.EditorScripts.ScotomaBuildPipeline.RunPreBuildValidation
        /// </summary>
        public static void RunPreBuildValidation()
        {
            bool allowCiStubs = HasCliFlag("-allowCiStubs");
            bool ok = RunPreBuildValidationInternal(allowCiStubs, out string summary);
            if (ok)
            {
                Debug.Log("[ScotomaBuildPipeline] CLI Pre-Build Validation PASS:\n" + summary);
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError("[ScotomaBuildPipeline] CLI Pre-Build Validation FAIL:\n" + summary);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// 정식 Windows x64 IL2CPP 릴리즈 빌드 엔트리포인트:
        /// -executeMethod Scotoma.EditorScripts.ScotomaBuildPipeline.BuildWindows64Release -outputPath "..." -buildVersion "1.0.0"
        /// </summary>
        [MenuItem("Scotoma/Build/Build Windows x64 Release (IL2CPP)")]
        public static void BuildWindows64Release()
        {
            ExecuteWindows64Build(false);
        }

        /// <summary>
        /// 개발/스모크 테스트용 Windows x64 Development 빌드 엔트리포인트:
        /// -executeMethod Scotoma.EditorScripts.ScotomaBuildPipeline.BuildWindows64Development
        /// </summary>
        [MenuItem("Scotoma/Build/Build Windows x64 Development")]
        public static void BuildWindows64Development()
        {
            ExecuteWindows64Build(true);
        }

        public static bool RunPreBuildValidationInternal(bool allowCiStubs, out string summary)
        {
            StringBuilder sb = new StringBuilder();
            bool passed = true;

            ReleaseHygieneAuditResult hygiene = ReleaseBuildHygieneGuard.AuditReleaseHygiene();
            sb.AppendLine($"- Release Hygiene (G5-04): {(hygiene.IsClean ? "PASS" : "FAIL")} (StoryScenes={hygiene.EnabledStorySceneCount}/6)");
            if (!hygiene.IsClean)
            {
                passed = false;
                for (int i = 0; i < hygiene.Violations.Length; i++)
                {
                    sb.AppendLine("  * " + hygiene.Violations[i]);
                }
            }

            ExternalAssetIntegrityGuard.AuditResult ext = ExternalAssetIntegrityGuard.AuditExternalAssets();
            bool extOk = ext.ManifestFound &&
                         (ext.MissingReferencedPaths == null || ext.MissingReferencedPaths.Count == 0) &&
                         (allowCiStubs || !ext.IsCiStubbed);
            sb.AppendLine($"- External Assets (G5-01): {(extOk ? "PASS" : "FAIL")} (Referenced={ext.CheckedReferencedCount}, Missing={ext.MissingReferencedPaths?.Count ?? 0}, CiStub={ext.IsCiStubbed})");
            if (!extOk)
            {
                passed = false;
            }

            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            bool il2cppOk = backend == ScriptingImplementation.IL2CPP;
            sb.AppendLine($"- Standalone Backend (G4-05): {(il2cppOk ? "PASS" : "FAIL")} ({backend})");
            if (!il2cppOk)
            {
                passed = false;
            }

            summary = sb.ToString().TrimEnd();
            return passed;
        }

        public static string[] ResolveReleaseScenePaths()
        {
            return (string[])ReleaseBuildHygieneGuard.AllowedStoryBuildScenes.Clone();
        }

        private static void ExecuteWindows64Build(bool development)
        {
            string buildVersion = GetCliArgValue("-buildVersion", PlayerSettings.bundleVersion);
            if (!string.IsNullOrWhiteSpace(buildVersion))
            {
                PlayerSettings.bundleVersion = buildVersion.Trim();
            }

            bool allowCiStubs = development || HasCliFlag("-allowCiStubs");
            if (!RunPreBuildValidationInternal(allowCiStubs, out string validationSummary))
            {
                Debug.LogError("[ScotomaBuildPipeline] 빌드 사전 검증 실패로 빌드를 중단합니다:\n" + validationSummary);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            string repoRoot = ExternalAssetIntegrityGuard.ResolveRepoRoot();
            string defaultRelative = development ? DefaultDevOutputRelative : DefaultReleaseOutputRelative;
            string defaultOutput = !string.IsNullOrEmpty(repoRoot)
                ? Path.Combine(repoRoot, defaultRelative)
                : Path.GetFullPath(defaultRelative);
            string outputPath = GetCliArgValue("-outputPath", defaultOutput);

            string outDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            {
                Directory.CreateDirectory(outDir);
            }

            BuildOptions options = BuildOptions.StrictMode;
            if (development)
            {
                options |= BuildOptions.Development | BuildOptions.AllowDebugging;
            }
            else
            {
                options |= BuildOptions.CompressWithLz4HC;
            }

            BuildPlayerOptions playerOptions = new BuildPlayerOptions
            {
                scenes = ResolveReleaseScenePaths(),
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = options
            };

            Debug.Log($"[ScotomaBuildPipeline] Windows x64 빌드 시작 (Dev={development}, Version={PlayerSettings.bundleVersion}, Output={outputPath})");
            BuildReport report = BuildPipeline.BuildPlayer(playerOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                if (!development)
                {
                    CleanupNonShippableReleaseArtifacts(outDir);
                }
                double mb = summary.totalSize / (1024.0 * 1024.0);
                Debug.Log($"[ScotomaBuildPipeline] 빌드 성공: {outputPath} ({mb:F1} MB, {summary.totalTime.TotalSeconds:F1}s, Warnings={summary.totalWarnings})");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"[ScotomaBuildPipeline] 빌드 실패: Result={summary.result}, Errors={summary.totalErrors}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static void CleanupNonShippableReleaseArtifacts(string outputDir)
        {
            if (string.IsNullOrEmpty(outputDir) || !Directory.Exists(outputDir)) return;
            string[] patterns =
            {
                "*_BackUpThisFolder_ButDontShipItWithYourGame",
                "*_BurstDebugInformation_DoNotShip"
            };
            for (int p = 0; p < patterns.Length; p++)
            {
                string[] dirs = Directory.GetDirectories(outputDir, patterns[p], SearchOption.TopDirectoryOnly);
                for (int i = 0; i < dirs.Length; i++)
                {
                    try
                    {
                        Directory.Delete(dirs[i], true);
                        Debug.Log($"[ScotomaBuildPipeline] 배포 제외 임시 폴더 제거: {dirs[i]}");
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[ScotomaBuildPipeline] 배포 제외 폴더 제거 실패({dirs[i]}): {ex.Message}");
                    }
                }
            }
        }

        private static bool HasCliFlag(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetCliArgValue(string argName, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], argName, StringComparison.OrdinalIgnoreCase))
                {
                    string val = args[i + 1];
                    if (!string.IsNullOrWhiteSpace(val) && !val.StartsWith("-", StringComparison.Ordinal))
                    {
                        return val;
                    }
                }
            }
            return fallback;
        }
    }
}
