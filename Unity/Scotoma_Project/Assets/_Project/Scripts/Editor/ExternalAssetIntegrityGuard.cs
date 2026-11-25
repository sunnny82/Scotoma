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
    /// 클린 클론 및 릴리즈 빌드 시 .gitignore 제외 외부 라이선스 에셋 5종(G5-01)의 누락 또는
    /// CI 스텁 혼입을 사전 차단하는 프리빌드 무결성 가드.
    /// </summary>
    public sealed class ExternalAssetIntegrityGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -50;

        [Serializable]
        private sealed class ExternalManifest
        {
            public int schemaVersion;
            public string unityProjectSubdir;
            public string ciStubMarker;
            public ExternalPack[] packs;
        }

        [Serializable]
        private sealed class ExternalPack
        {
            public string id;
            public string name;
            public string relativeRoot;
            public ExternalFileEntry[] files;
        }

        [Serializable]
        private sealed class ExternalFileEntry
        {
            public string path;
            public long size;
            public string sha256;
            public string guid;
            public bool referencedByProject;
        }

        public struct AuditResult
        {
            public bool ManifestFound;
            public bool IsCiStubbed;
            public int CheckedReferencedCount;
            public List<string> MissingReferencedPaths;

            public bool IsReleaseReady =>
                ManifestFound && !IsCiStubbed && (MissingReferencedPaths == null || MissingReferencedPaths.Count == 0);
        }

        public static string ResolveRepoRoot()
        {
            DirectoryInfo unityProjectDir = Directory.GetParent(Application.dataPath);
            DirectoryInfo unityParent = unityProjectDir != null ? unityProjectDir.Parent : null;
            DirectoryInfo repoRoot = unityParent != null ? unityParent.Parent : null;
            return repoRoot != null ? repoRoot.FullName : string.Empty;
        }

        public static AuditResult AuditExternalAssets()
        {
            AuditResult result = new AuditResult
            {
                ManifestFound = false,
                IsCiStubbed = false,
                CheckedReferencedCount = 0,
                MissingReferencedPaths = new List<string>()
            };

            string repoRoot = ResolveRepoRoot();
            string unityProjectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            string manifestPath = Path.Combine(repoRoot, "Tools", "external_assets_manifest.json");
            if (!File.Exists(manifestPath))
            {
                return result;
            }

            result.ManifestFound = true;
            string json = File.ReadAllText(manifestPath, Encoding.UTF8);
            ExternalManifest manifest = JsonUtility.FromJson<ExternalManifest>(json);
            if (manifest == null || manifest.packs == null)
            {
                return result;
            }

            if (!string.IsNullOrEmpty(manifest.ciStubMarker))
            {
                string markerFull = Path.Combine(unityProjectRoot, manifest.ciStubMarker.Replace('/', Path.DirectorySeparatorChar));
                result.IsCiStubbed = File.Exists(markerFull);
            }

            for (int p = 0; p < manifest.packs.Length; p++)
            {
                ExternalPack pack = manifest.packs[p];
                if (pack == null || pack.files == null) continue;
                for (int i = 0; i < pack.files.Length; i++)
                {
                    ExternalFileEntry entry = pack.files[i];
                    if (entry == null || !entry.referencedByProject) continue;
                    result.CheckedReferencedCount++;
                    string fullPath = Path.Combine(unityProjectRoot, entry.path.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(fullPath))
                    {
                        result.MissingReferencedPaths.Add(entry.path);
                    }
                }
            }

            return result;
        }

        [MenuItem("Scotoma/Validation/Verify External Assets (G5-01)", priority = 52)]
        public static void VerifyFromMenu()
        {
            AuditResult audit = AuditExternalAssets();
            if (!audit.ManifestFound)
            {
                Debug.LogError("[ExternalAssetIntegrityGuard] Tools/external_assets_manifest.json을 찾을 수 없습니다.");
                return;
            }

            if (audit.IsReleaseReady)
            {
                Debug.Log($"[PASS] G5-01 외부 라이선스 에셋 전수 확인 완료 (참조 에셋 {audit.CheckedReferencedCount}개 정상, CI 스텁 없음)");
            }
            else
            {
                Debug.LogError(BuildFailureMessage(audit));
            }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            AuditResult audit = AuditExternalAssets();
            if (!audit.ManifestFound)
            {
                throw new BuildFailedException(
                    "[G5-01] Tools/external_assets_manifest.json이 누락되었습니다. " +
                    "'python Tools/scotoma_external_assets.py generate-manifest' 또는 저장소 동기화를 확인하세요.");
            }

            bool isDevBuild = (report.summary.options & BuildOptions.Development) != 0;
            if (audit.IsCiStubbed && !isDevBuild)
            {
                throw new BuildFailedException(
                    "[G5-01] CI 스텁 에셋 상태에서 릴리즈 빌드를 수행할 수 없습니다. " +
                    "'python Tools/scotoma_external_assets.py restore'로 정품 라이선스 에셋을 복원하세요.");
            }

            if (audit.MissingReferencedPaths.Count > 0)
            {
                throw new BuildFailedException(BuildFailureMessage(audit));
            }
        }

        private static string BuildFailureMessage(AuditResult audit)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"[FAIL] G5-01 외부 라이선스 에셋 무결성 오류 (stubbed={audit.IsCiStubbed}, missing={audit.MissingReferencedPaths.Count}/{audit.CheckedReferencedCount})");
            int limit = Mathf.Min(audit.MissingReferencedPaths.Count, 10);
            for (int i = 0; i < limit; i++)
            {
                sb.AppendLine("  - 누락: " + audit.MissingReferencedPaths[i]);
            }
            sb.AppendLine("복원 명령: python Tools/scotoma_external_assets.py restore --source <bundle.zip 또는 SCOTOMA_ASSET_BUNDLE_URL>");
            return sb.ToString();
        }
    }
}
