using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// 정식 빌드 완료 후 저장소 루트의 THIRD_PARTY_NOTICES.txt(CC BY 4.0 10종 + SIL OFL 1.1 전문 + CC0/EULA 고지)를
    /// 빌드 출력 폴더 루트에 자동 동봉하는 후처리기(G6-02).
    /// </summary>
    public sealed class ThirdPartyNoticesBuildPostprocessor : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report == null) return;
            if ((report.summary.options & BuildOptions.IncludeTestAssemblies) != 0) return;

            string outputPath = report.summary.outputPath;
            if (string.IsNullOrEmpty(outputPath)) return;

            string targetDir = Directory.Exists(outputPath) ? outputPath : Path.GetDirectoryName(outputPath);
            if (string.IsNullOrEmpty(targetDir) || !Directory.Exists(targetDir)) return;

            CopyLegalDocumentIfFound(targetDir, "THIRD_PARTY_NOTICES.txt", true);
            CopyLegalDocumentIfFound(targetDir, "EULA.md", false);
            CopyLegalDocumentIfFound(targetDir, "PRIVACY_POLICY.md", false);
        }

        private static void CopyLegalDocumentIfFound(string targetDir, string fileName, bool warnIfMissing)
        {
            string sourcePath = ResolveLegalDocumentPath(fileName);
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
            {
                if (warnIfMissing)
                {
                    Debug.LogWarning($"[Scotoma Build] {fileName} 원본을 찾지 못해 빌드 출력 폴더에 복사하지 못했습니다.");
                }
                return;
            }

            string destinationPath = Path.Combine(targetDir, fileName);
            try
            {
                File.Copy(sourcePath, destinationPath, true);
                Debug.Log($"[Scotoma Build] 법무/라이선스 문서 자동 동봉 완료: {destinationPath}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Scotoma Build] {fileName} 복사 실패: {ex.Message}");
            }
        }

        public static string ResolveNoticesSourcePath()
        {
            return ResolveLegalDocumentPath("THIRD_PARTY_NOTICES.txt");
        }

        public static string ResolveLegalDocumentPath(string fileName)
        {
            // Application.dataPath = <repo>/Unity/Scotoma_Project/Assets
            DirectoryInfo assetsDir = new DirectoryInfo(Application.dataPath);
            DirectoryInfo projectDir = assetsDir.Parent;
            DirectoryInfo unityDir = projectDir != null ? projectDir.Parent : null;
            DirectoryInfo repoRoot = unityDir != null ? unityDir.Parent : null;

            if (repoRoot != null)
            {
                string repoCandidate = Path.Combine(repoRoot.FullName, fileName);
                if (File.Exists(repoCandidate)) return repoCandidate;
            }

            if (projectDir != null)
            {
                string projectCandidate = Path.Combine(projectDir.FullName, fileName);
                if (File.Exists(projectCandidate)) return projectCandidate;
            }

            return null;
        }
    }
}
