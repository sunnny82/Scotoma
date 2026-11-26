using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    public readonly struct ReleaseHygieneAuditResult
    {
        public readonly bool IsClean;
        public readonly int EnabledStorySceneCount;
        public readonly string[] Violations;
        public readonly string[] UnreferencedDevScenes;

        public ReleaseHygieneAuditResult(bool isClean, int enabledStorySceneCount, string[] violations, string[] unreferencedDevScenes)
        {
            IsClean = isClean;
            EnabledStorySceneCount = enabledStorySceneCount;
            Violations = violations ?? Array.Empty<string>();
            UnreferencedDevScenes = unreferencedDevScenes ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// 미출시 개발 씬(Map_Blockout_A, SampleScene) 및 서드파티 데모 씬(Dnk_Dev/RetroStyleGames)이
    /// 정식 릴리즈 Build Settings에 혼입되는 것을 빌드 시점에 사전 차단하는 위생 가드(G5-04).
    /// G5-01 외부 에셋 매니페스트(Tools/external_assets_manifest.json) 무결성을 해치지 않고 릴리즈 빌드 포함 대상을 엄격히 격리합니다.
    /// </summary>
    public sealed class ReleaseBuildHygieneGuard : IPreprocessBuildWithReport
    {
        public static readonly string[] AllowedStoryBuildScenes =
        {
            "Assets/_Project/Scenes/Main.unity",
            "Assets/_Project/Scenes/Entrance_Lobby.unity",
            "Assets/_Project/Scenes/Floor2_ResearchLab.unity",
            "Assets/_Project/Scenes/Floor3_ExperimentLab.unity",
            "Assets/_Project/Scenes/Floor4_PatientWard.unity",
            "Assets/_Project/Scenes/Rooftop_Helipad.unity"
        };

        private static readonly string[] ForbiddenBuildSceneTokens =
        {
            "Map_Blockout_A",
            "SampleScene",
            "Dnk_Dev",
            "RetroStyleGames",
            "Demo",
            "TestScene"
        };

        public int callbackOrder => -50;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report == null) return;
            if ((report.summary.options & BuildOptions.IncludeTestAssemblies) != 0)
            {
                return;
            }

            ReleaseHygieneAuditResult audit = AuditReleaseHygiene();
            if (!audit.IsClean)
            {
                string detail = string.Join("\n - ", audit.Violations);
                throw new BuildFailedException(
                    $"[Scotoma ReleaseBuildHygieneGuard] 릴리즈 빌드 위생 검사 실패 (G5-04):\n - {detail}");
            }

            Debug.Log(
                $"[Scotoma ReleaseBuildHygieneGuard] 릴리즈 빌드 위생 통과: 스토리 씬 {audit.EnabledStorySceneCount}종 정상, " +
                $"미포함 개발/데모 씬 {audit.UnreferencedDevScenes.Length}건 빌드 격리 확인.");
        }

        [MenuItem("Scotoma/Build/Audit Release Build Hygiene (G5-04)")]
        public static void RunMenuAudit()
        {
            ReleaseHygieneAuditResult audit = AuditReleaseHygiene();
            if (audit.IsClean)
            {
                Debug.Log(
                    $"[Scotoma Hygiene Audit] PASS — Build Settings 스토리 씬 {audit.EnabledStorySceneCount}/6종 정합, " +
                    $"미포함 개발/데모 씬 {audit.UnreferencedDevScenes.Length}건 안전 격리.");
            }
            else
            {
                Debug.LogError(
                    $"[Scotoma Hygiene Audit] FAIL — 위반 {audit.Violations.Length}건:\n - " +
                    string.Join("\n - ", audit.Violations));
            }
        }

        public static ReleaseHygieneAuditResult AuditReleaseHygiene()
        {
            List<string> violations = new List<string>();
            HashSet<string> allowedSet = new HashSet<string>(AllowedStoryBuildScenes, StringComparer.OrdinalIgnoreCase);
            HashSet<string> enabledFound = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            for (int i = 0; i < scenes.Length; i++)
            {
                EditorBuildSettingsScene s = scenes[i];
                if (s == null || !s.enabled) continue;
                string normalized = (s.path ?? string.Empty).Replace('\\', '/');

                if (!allowedSet.Contains(normalized))
                {
                    violations.Add($"허용되지 않은 씬이 Build Settings에 활성화됨: {normalized}");
                }
                else
                {
                    enabledFound.Add(normalized);
                }

                for (int t = 0; t < ForbiddenBuildSceneTokens.Length; t++)
                {
                    if (normalized.IndexOf(ForbiddenBuildSceneTokens[t], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        violations.Add($"금지된 개발/데모 씬 토큰('{ForbiddenBuildSceneTokens[t]}')이 Build Settings에 포함됨: {normalized}");
                    }
                }
            }

            for (int i = 0; i < AllowedStoryBuildScenes.Length; i++)
            {
                if (!enabledFound.Contains(AllowedStoryBuildScenes[i]))
                {
                    violations.Add($"필수 정식 스토리 씬이 Build Settings에서 누락됨: {AllowedStoryBuildScenes[i]}");
                }
            }

            // 프로젝트 내 존재하지만 빌드에서 안전하게 격리된 개발/데모 씬 목록 수집 (삭제 시 G5-01 외부 에셋 매니페스트 깨짐 방지)
            List<string> unreferencedDevScenes = new List<string>();
            string assetsRoot = Application.dataPath;
            if (Directory.Exists(assetsRoot))
            {
                string[] allUnityScenes = Directory.GetFiles(assetsRoot, "*.unity", SearchOption.AllDirectories);
                for (int i = 0; i < allUnityScenes.Length; i++)
                {
                    string rel = "Assets" + allUnityScenes[i].Substring(assetsRoot.Length).Replace('\\', '/');
                    if (!allowedSet.Contains(rel))
                    {
                        unreferencedDevScenes.Add(rel);
                    }
                }
            }

            // EditorOnly 개발/데모 씬이 Resources 폴더 아래에 잘못 배치되어 빌드 번들에 강제 포함되는지 점검
            string resourcesRoot = Path.Combine(assetsRoot, "_Project", "Resources");
            if (Directory.Exists(resourcesRoot))
            {
                string[] leakedDemoInResources = Directory.GetFiles(resourcesRoot, "*Demo*", SearchOption.AllDirectories);
                for (int i = 0; i < leakedDemoInResources.Length; i++)
                {
                    violations.Add($"Resources 폴더 내 데모 에셋 혼입 감지: {leakedDemoInResources[i]}");
                }
            }

            return new ReleaseHygieneAuditResult(
                violations.Count == 0,
                enabledFound.Count,
                violations.ToArray(),
                unreferencedDevScenes.ToArray());
        }
    }
}
