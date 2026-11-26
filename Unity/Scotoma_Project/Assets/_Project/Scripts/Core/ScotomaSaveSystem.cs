using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Scotoma.Interaction;

namespace Scotoma.Core
{
    [Serializable]
    public sealed class CheckpointSaveData
    {
        public int SchemaVersion = 2;
        public int SlotIndex = 0;
        public string SavedUtcIso = string.Empty;
        public string Checksum = string.Empty;
        public RunProgressState Progress = RunProgressState.CreateInitial();
        public float RunElapsedSeconds = 0.0f;
        public bool LastArrivalViaStairwell = false;
        public List<ClueDocumentData> CollectedClues = new List<ClueDocumentData>();
        public List<ClueFragmentData> CollectedFragments = new List<ClueFragmentData>();
    }

    [Serializable]
    public sealed class GlobalClueArchiveData
    {
        public int SchemaVersion = 2;
        public string SavedUtcIso = string.Empty;
        public string Checksum = string.Empty;
        public List<ClueDocumentData> Clues = new List<ClueDocumentData>();
    }

    [Serializable]
    public sealed class CareerRecordsData
    {
        public int SchemaVersion = 2;
        public string SavedUtcIso = string.Empty;
        public string Checksum = string.Empty;
        public int TotalClears = 0;
        public bool UnlockedStandardEnding = false;
        public bool UnlockedTrueEnding = false;
        public bool UnlockedNightmareEnding = false;
        public ScotomaClearRank HighestRank = ScotomaClearRank.C;
        public float BestClearTimeSeconds = 0.0f;
        public float BestNightmareTimeSeconds = 0.0f;
        public ScotomaRunClearRecord LastClearRecord;
    }

    /// <summary>
    /// Application.persistentDataPath 기반 원자적 JSON 체크포인트 세이브/로드(멀티 슬롯 0~2, 스키마 v1→v2 자동 업그레이더) 및
    /// 전역 수집 단서 아카이브 영구 저장소 (백업 폴백·SHA-256 무결성 검증·Steam Cloud 미러링·NaN 방어 포함).
    /// </summary>
    public static class ScotomaSaveSystem
    {
        public const int CurrentSchemaVersion = 2;
        public const int MinSupportedSchemaVersion = 1;
        public const int MaxSaveSlots = 3;
        private const string PrefActiveSaveSlot = "Scotoma_ActiveSaveSlot";
        private const string CheckpointFileName = "scotoma_checkpoint.json";
        private const string ArchiveFileName = "scotoma_clue_archive.json";
        private const string CareerFileName = "scotoma_career_records.json";
        private const string LegacyMigrationMarkerFileName = "scotoma_legacy_migrated_v1.flag";
        private const string LegacyCompanyFolder = "DefaultCompany";
        private const string LegacyProductFolder = "Scotoma_Project";

        private static string customDirectoryOverride = null;
        private static bool legacyMigrationChecked = false;
        private static int activeSlotIndex = -1;

        public static int ActiveSlotIndex
        {
            get
            {
                if (activeSlotIndex < 0)
                {
                    activeSlotIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefActiveSaveSlot, 0), 0, MaxSaveSlots - 1);
                }
                return activeSlotIndex;
            }
            set
            {
                int clamped = Mathf.Clamp(value, 0, MaxSaveSlots - 1);
                activeSlotIndex = clamped;
                PlayerPrefs.SetInt(PrefActiveSaveSlot, clamped);
            }
        }

        public static string SaveDirectory =>
            !string.IsNullOrEmpty(customDirectoryOverride) ? customDirectoryOverride : Application.persistentDataPath;

        public static string GetCheckpointFileNameForSlot(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, MaxSaveSlots - 1);
            return clamped == 0 ? CheckpointFileName : $"scotoma_checkpoint_slot{clamped}.json";
        }

        public static string GetCheckpointFilePathForSlot(int slotIndex) =>
            Path.Combine(SaveDirectory, GetCheckpointFileNameForSlot(slotIndex));

        public static string CheckpointFilePath => GetCheckpointFilePathForSlot(ActiveSlotIndex);
        public static string CheckpointBackupPath => CheckpointFilePath + ".bak";
        public static string ArchiveFilePath => Path.Combine(SaveDirectory, ArchiveFileName);
        public static string ArchiveBackupPath => ArchiveFilePath + ".bak";
        public static string CareerFilePath => Path.Combine(SaveDirectory, CareerFileName);
        public static string CareerBackupPath => CareerFilePath + ".bak";

        /// <summary>
        /// 자동화 테스트 전용 격리 저장 디렉터리 설정 (null 전달 시 기본 persistentDataPath 복원).
        /// </summary>
        public static void SetCustomDirectoryForTesting(string directoryPath)
        {
            customDirectoryOverride = directoryPath;
            legacyMigrationChecked = !string.IsNullOrEmpty(directoryPath);
        }

        /// <summary>
        /// G6-03 브랜딩 확정(DefaultCompany/Scotoma_Project -> Scotoma Studio/SCOTOMA) 이후
        /// 기존 유저의 체크포인트 및 단서 아카이브가 소실되지 않도록 최초 1회 구 경로에서 무결성 검증 후 자동 이전합니다.
        /// </summary>
        private static void EnsureLegacySaveMigrated()
        {
            if (legacyMigrationChecked || !string.IsNullOrEmpty(customDirectoryOverride))
            {
                return;
            }
            legacyMigrationChecked = true;

            try
            {
                string currentDir = Application.persistentDataPath;
                if (string.IsNullOrWhiteSpace(currentDir)) return;

                string markerPath = Path.Combine(currentDir, LegacyMigrationMarkerFileName);
                if (File.Exists(markerPath)) return;

                DirectoryInfo currentInfo = new DirectoryInfo(currentDir);
                DirectoryInfo companyParent = currentInfo.Parent != null ? currentInfo.Parent.Parent : null;
                if (companyParent == null) return;

                string legacyDir = Path.Combine(companyParent.FullName, LegacyCompanyFolder, LegacyProductFolder);
                bool hasLegacyDir = Directory.Exists(legacyDir) &&
                                    !string.Equals(Path.GetFullPath(legacyDir), Path.GetFullPath(currentDir), StringComparison.OrdinalIgnoreCase);

                if (hasLegacyDir)
                {
                    if (!File.Exists(CheckpointFilePath))
                    {
                        string legacyCkpt = Path.Combine(legacyDir, CheckpointFileName);
                        string legacyCkptBak = legacyCkpt + ".bak";
                        string validSource = TryReadAndVerifyCheckpointFile(legacyCkpt, out _)
                            ? legacyCkpt
                            : (TryReadAndVerifyCheckpointFile(legacyCkptBak, out _) ? legacyCkptBak : null);
                        if (!string.IsNullOrEmpty(validSource))
                        {
                            Directory.CreateDirectory(currentDir);
                            File.Copy(validSource, CheckpointFilePath, false);
                            Debug.Log("[ScotomaSaveSystem] 구 세이브 경로(DefaultCompany/Scotoma_Project)에서 체크포인트를 자동 이전했습니다.");
                        }
                    }

                    if (!File.Exists(ArchiveFilePath))
                    {
                        string legacyArch = Path.Combine(legacyDir, ArchiveFileName);
                        string legacyArchBak = legacyArch + ".bak";
                        string validSource = TryReadAndVerifyArchiveFile(legacyArch, out _)
                            ? legacyArch
                            : (TryReadAndVerifyArchiveFile(legacyArchBak, out _) ? legacyArchBak : null);
                        if (!string.IsNullOrEmpty(validSource))
                        {
                            Directory.CreateDirectory(currentDir);
                            File.Copy(validSource, ArchiveFilePath, false);
                            Debug.Log("[ScotomaSaveSystem] 구 세이브 경로(DefaultCompany/Scotoma_Project)에서 단서 아카이브를 자동 이전했습니다.");
                        }
                    }
                }

                // 삭제/클리어 이후 다음 실행에서 구 세이브가 부활하지 않도록 영구 마커를 1회 기록
                Directory.CreateDirectory(currentDir);
                File.WriteAllText(markerPath, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ScotomaSaveSystem] 구 세이브 경로 이전 확인 중 예외(무시하고 계속): {ex.Message}");
            }
        }

        public static float SanitizeFloat(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return Mathf.Clamp(fallback, min, max);
            }
            return Mathf.Clamp(value, min, max);
        }

        public static bool HasValidCheckpoint()
        {
            return HasValidCheckpoint(ActiveSlotIndex);
        }

        public static bool HasValidCheckpoint(int slotIndex)
        {
            return TryLoadCheckpointFromSlot(slotIndex, out _);
        }

        public static bool SaveCheckpoint(
            RunProgressState progress,
            float runElapsedSeconds,
            bool lastArrivalViaStairwell,
            IReadOnlyList<ClueDocumentData> collectedClues,
            IReadOnlyList<ClueFragmentData> collectedFragments = null)
        {
            return SaveCheckpointToSlot(ActiveSlotIndex, progress, runElapsedSeconds, lastArrivalViaStairwell, collectedClues, collectedFragments);
        }

        public static bool SaveCheckpointToSlot(
            int slotIndex,
            RunProgressState progress,
            float runElapsedSeconds,
            bool lastArrivalViaStairwell,
            IReadOnlyList<ClueDocumentData> collectedClues,
            IReadOnlyList<ClueFragmentData> collectedFragments = null)
        {
            EnsureLegacySaveMigrated();
            int safeSlot = Mathf.Clamp(slotIndex, 0, MaxSaveSlots - 1);
            try
            {
                CheckpointSaveData data = new CheckpointSaveData
                {
                    SchemaVersion = CurrentSchemaVersion,
                    SlotIndex = safeSlot,
                    SavedUtcIso = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    Progress = progress,
                    RunElapsedSeconds = SanitizeFloat(runElapsedSeconds, 0.0f, 360000.0f, 0.0f),
                    LastArrivalViaStairwell = lastArrivalViaStairwell,
                    CollectedClues = CopyClueList(collectedClues),
                    CollectedFragments = collectedFragments != null ? new List<ClueFragmentData>(collectedFragments) : new List<ClueFragmentData>()
                };

                data.Checksum = ComputeCheckpointChecksum(data);
                string json = JsonUtility.ToJson(data, true);
                string path = GetCheckpointFilePathForSlot(safeSlot);
                WriteAtomicWithBackup(path, path + ".bak", json);
                ScotomaSteamManager.Instance?.TryWriteCloudFile(GetCheckpointFileNameForSlot(safeSlot), json);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ScotomaSaveSystem] 체크포인트 저장 실패(slot={safeSlot}): {ex.Message}");
                return false;
            }
        }

        public static bool TryLoadCheckpoint(out CheckpointSaveData data)
        {
            return TryLoadCheckpointFromSlot(ActiveSlotIndex, out data);
        }

        public static bool TryLoadCheckpointFromSlot(int slotIndex, out CheckpointSaveData data)
        {
            EnsureLegacySaveMigrated();
            int safeSlot = Mathf.Clamp(slotIndex, 0, MaxSaveSlots - 1);
            string path = GetCheckpointFilePathForSlot(safeSlot);
            string backupPath = path + ".bak";

            if (TryReadAndVerifyCheckpointFile(path, safeSlot, out data))
            {
                return true;
            }

            if (TryReadAndVerifyCheckpointFile(backupPath, safeSlot, out data))
            {
                Debug.LogWarning($"[ScotomaSaveSystem] 슬롯 {safeSlot + 1} 체크포인트 손상 감지 — 백업 파일(.bak)에서 복구했습니다.");
                return true;
            }

            data = null;
            return false;
        }

        public static void DeleteCheckpoint()
        {
            DeleteCheckpoint(ActiveSlotIndex);
        }

        public static void DeleteCheckpoint(int slotIndex)
        {
            EnsureLegacySaveMigrated();
            int safeSlot = Mathf.Clamp(slotIndex, 0, MaxSaveSlots - 1);
            string path = GetCheckpointFilePathForSlot(safeSlot);
            TryDeleteFile(path);
            TryDeleteFile(path + ".bak");
            TryDeleteFile(path + ".tmp");
            ScotomaSteamManager.Instance?.DeleteCloudFile(GetCheckpointFileNameForSlot(safeSlot));
        }

        public static bool SaveGlobalClueArchive(IReadOnlyList<ClueDocumentData> newlyCollectedClues)
        {
            try
            {
                List<ClueDocumentData> merged = new List<ClueDocumentData>(16);
                HashSet<string> seenIds = new HashSet<string>();

                if (TryLoadGlobalClueArchive(merged))
                {
                    for (int i = 0; i < merged.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(merged[i].DocumentId))
                        {
                            seenIds.Add(merged[i].DocumentId);
                        }
                    }
                }

                if (newlyCollectedClues != null)
                {
                    for (int i = 0; i < newlyCollectedClues.Count; i++)
                    {
                        ClueDocumentData item = newlyCollectedClues[i];
                        if (string.IsNullOrEmpty(item.DocumentId)) continue;
                        if (seenIds.Add(item.DocumentId))
                        {
                            merged.Add(item);
                        }
                    }
                }

                GlobalClueArchiveData archive = new GlobalClueArchiveData
                {
                    SchemaVersion = CurrentSchemaVersion,
                    SavedUtcIso = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    Clues = merged
                };
                archive.Checksum = ComputeArchiveChecksum(archive);
                string json = JsonUtility.ToJson(archive, true);
                WriteAtomicWithBackup(ArchiveFilePath, ArchiveBackupPath, json);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ScotomaSaveSystem] 전역 단서 아카이브 저장 실패: {ex.Message}");
                return false;
            }
        }

        public static bool TryLoadGlobalClueArchive(List<ClueDocumentData> outClues)
        {
            if (outClues == null) return false;
            EnsureLegacySaveMigrated();
            outClues.Clear();

            if (TryReadAndVerifyArchiveFile(ArchiveFilePath, out GlobalClueArchiveData archive) ||
                TryReadAndVerifyArchiveFile(ArchiveBackupPath, out archive))
            {
                if (archive != null && archive.Clues != null && archive.Clues.Count > 0)
                {
                    outClues.AddRange(archive.Clues);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// G1-08: 멀티 엔딩 해금·최고 클리어 랭크·최단 타임어택 기록을 원자적 저장하고 Steam Cloud에 미러링합니다.
        /// </summary>
        public static bool RecordRunClear(ScotomaRunClearRecord record, out CareerRecordsData updatedCareer)
        {
            EnsureLegacySaveMigrated();
            if (!TryLoadCareerRecords(out CareerRecordsData career) || career == null)
            {
                career = new CareerRecordsData();
            }

            career.SchemaVersion = CurrentSchemaVersion;
            career.SavedUtcIso = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            career.TotalClears = Mathf.Max(0, career.TotalClears) + 1;
            career.LastClearRecord = record;

            if (record.EndingType == ScotomaEndingType.TrueEnding_FullArchive)
            {
                career.UnlockedTrueEnding = true;
                career.UnlockedStandardEnding = true;
            }
            else if (record.EndingType == ScotomaEndingType.NightmareSurvivor)
            {
                career.UnlockedNightmareEnding = true;
                career.UnlockedStandardEnding = true;
            }
            else
            {
                career.UnlockedStandardEnding = true;
            }

            if (record.Difficulty == ScotomaDifficultyLevel.Nightmare)
            {
                career.UnlockedNightmareEnding = true;
            }

            if (career.TotalClears == 1 || record.Rank > career.HighestRank)
            {
                career.HighestRank = record.Rank;
            }

            float clearSec = SanitizeFloat(record.ClearElapsedSeconds, 0.0f, 360000.0f, 0.0f);
            if (clearSec > 0.0f && (career.BestClearTimeSeconds <= 0.0f || clearSec < career.BestClearTimeSeconds))
            {
                career.BestClearTimeSeconds = clearSec;
            }

            if (record.Difficulty == ScotomaDifficultyLevel.Nightmare && clearSec > 0.0f &&
                (career.BestNightmareTimeSeconds <= 0.0f || clearSec < career.BestNightmareTimeSeconds))
            {
                career.BestNightmareTimeSeconds = clearSec;
            }

            updatedCareer = career;
            try
            {
                career.Checksum = ComputeCareerChecksum(career);
                string json = JsonUtility.ToJson(career, true);
                WriteAtomicWithBackup(CareerFilePath, CareerBackupPath, json);
                ScotomaSteamManager.Instance?.TryWriteCloudFile(CareerFileName, json);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ScotomaSaveSystem] 커리어 클리어 기록 저장 실패: {ex.Message}");
                return false;
            }
        }

        public static bool TryLoadCareerRecords(out CareerRecordsData data)
        {
            EnsureLegacySaveMigrated();
            if (TryReadAndVerifyCareerFile(CareerFilePath, out data) ||
                TryReadAndVerifyCareerFile(CareerBackupPath, out data))
            {
                return data != null;
            }

            data = null;
            return false;
        }

        public static bool HasUnlockedTrueEnding()
        {
            return TryLoadCareerRecords(out CareerRecordsData career) && career != null && career.UnlockedTrueEnding;
        }

        private static bool TryReadAndVerifyCareerFile(string path, out CareerRecordsData data)
        {
            data = null;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return false;

                CareerRecordsData parsed = JsonUtility.FromJson<CareerRecordsData>(json);
                if (parsed == null || parsed.SchemaVersion < MinSupportedSchemaVersion || parsed.SchemaVersion > CurrentSchemaVersion) return false;

                string expected = ComputeCareerChecksum(parsed);
                if (!string.Equals(parsed.Checksum, expected, StringComparison.Ordinal)) return false;

                parsed.BestClearTimeSeconds = SanitizeFloat(parsed.BestClearTimeSeconds, 0.0f, 360000.0f, 0.0f);
                parsed.BestNightmareTimeSeconds = SanitizeFloat(parsed.BestNightmareTimeSeconds, 0.0f, 360000.0f, 0.0f);
                data = parsed;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string ComputeCareerChecksum(CareerRecordsData data)
        {
            string savedChecksum = data.Checksum;
            data.Checksum = string.Empty;
            string payload = JsonUtility.ToJson(data, false);
            data.Checksum = savedChecksum;
            return ComputeSha256Hex(payload);
        }

        public static string FormatCheckpointSummary(CheckpointSaveData data)
        {
            if (data == null) return string.Empty;

            string floorTag;
            switch (data.Progress.CurrentFloor)
            {
                case FacilityFloor.BasementB1: floorTag = "B1 전기실"; break;
                case FacilityFloor.Lobby1F: floorTag = "1F 로비"; break;
                case FacilityFloor.ResearchLab2F: floorTag = "2F 연구실"; break;
                case FacilityFloor.ExperimentLab3F: floorTag = "3F 실험실"; break;
                case FacilityFloor.PatientWard4F: floorTag = "4F 병동"; break;
                case FacilityFloor.RooftopHelipad: floorTag = "옥상"; break;
                default: floorTag = "1F 로비"; break;
            }

            int totalSec = Mathf.Max(0, Mathf.FloorToInt(data.RunElapsedSeconds));
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            return $"{floorTag} · {mins:00}:{secs:00}";
        }

        private static bool TryReadAndVerifyCheckpointFile(string path, int expectedSlot, out CheckpointSaveData data)
        {
            data = null;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return false;

                CheckpointSaveData parsed = JsonUtility.FromJson<CheckpointSaveData>(json);
                if (parsed == null || parsed.SchemaVersion < MinSupportedSchemaVersion || parsed.SchemaVersion > CurrentSchemaVersion) return false;

                string expectedChecksum = ComputeCheckpointChecksum(parsed);
                bool checksumMatches = string.Equals(parsed.Checksum, expectedChecksum, StringComparison.Ordinal);
                if (!checksumMatches && parsed.SchemaVersion == 1 && !json.Contains("\"SlotIndex\""))
                {
                    checksumMatches = string.Equals(parsed.Checksum, ComputeCheckpointChecksum(parsed, !json.Contains("\"BasementKeySpawnSlot\""), true), StringComparison.Ordinal);
                }
                else if (!checksumMatches && parsed.Progress.BasementKeySpawnSlot == 0 &&
                    !json.Contains("\"BasementKeySpawnSlot\""))
                {
                    // 이전 스키마 1 저장 파일은 무작위 열쇠 위치 필드가 없었다.
                    checksumMatches = string.Equals(parsed.Checksum, ComputeCheckpointChecksum(parsed, true, false), StringComparison.Ordinal);
                }
                if (!checksumMatches) return false;

                if (parsed.Progress.HasEscapedRooftop)
                {
                    return false;
                }

                UpgradeCheckpointSchemaIfNeeded(parsed, expectedSlot);
                data = parsed;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryReadAndVerifyCheckpointFile(string path, out CheckpointSaveData data)
        {
            return TryReadAndVerifyCheckpointFile(path, 0, out data);
        }

        /// <summary>
        /// 구버전 세이브(SchemaVersion 1 → 2)를 무손실 업그레이드하고 중복 폐기 단서 ID 및 누락 컬렉션을 정규화합니다(G4-08).
        /// </summary>
        public static bool UpgradeCheckpointSchemaIfNeeded(CheckpointSaveData data, int slotIndex = 0)
        {
            if (data == null) return false;

            bool upgraded = false;
            data.RunElapsedSeconds = SanitizeFloat(data.RunElapsedSeconds, 0.0f, 360000.0f, 0.0f);
            if (data.CollectedClues == null) data.CollectedClues = new List<ClueDocumentData>();
            if (data.CollectedFragments == null) data.CollectedFragments = new List<ClueFragmentData>();

            if (data.SchemaVersion < 2)
            {
                // v1 → v2: 통합 제거된 구 중복 단서 ID를 정리하고 슬롯 인덱스·스키마 버전을 갱신
                for (int i = data.CollectedClues.Count - 1; i >= 0; i--)
                {
                    string id = data.CollectedClues[i].DocumentId;
                    if (id == "2F_Necrosis_Drug_Protocol" || id == "3F_Control_Scotoma_Diagram" || id == "4F_Duty_Backup_Syringe")
                    {
                        data.CollectedClues.RemoveAt(i);
                    }
                }
                data.SlotIndex = Mathf.Clamp(slotIndex, 0, MaxSaveSlots - 1);
                data.SchemaVersion = CurrentSchemaVersion;
                data.Checksum = ComputeCheckpointChecksum(data);
                upgraded = true;
            }

            return upgraded;
        }

        private static bool TryReadAndVerifyArchiveFile(string path, out GlobalClueArchiveData data)
        {
            data = null;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return false;

                GlobalClueArchiveData parsed = JsonUtility.FromJson<GlobalClueArchiveData>(json);
                if (parsed == null || parsed.SchemaVersion < MinSupportedSchemaVersion || parsed.SchemaVersion > CurrentSchemaVersion) return false;

                string expectedChecksum = ComputeArchiveChecksum(parsed);
                if (!string.Equals(parsed.Checksum, expectedChecksum, StringComparison.Ordinal))
                {
                    return false;
                }

                if (parsed.Clues == null)
                {
                    parsed.Clues = new List<ClueDocumentData>();
                }
                if (parsed.SchemaVersion < CurrentSchemaVersion)
                {
                    parsed.SchemaVersion = CurrentSchemaVersion;
                }

                data = parsed;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void WriteAtomicWithBackup(string targetPath, string backupPath, string content)
        {
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tempPath = targetPath + ".tmp";
            File.WriteAllText(tempPath, content, Encoding.UTF8);

            if (File.Exists(targetPath))
            {
                File.Copy(targetPath, backupPath, true);
                File.Delete(targetPath);
            }

            File.Move(tempPath, targetPath);
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // 파일 잠금 등 예외 시 게임 흐름을 중단하지 않음
            }
        }

        private static List<ClueDocumentData> CopyClueList(IReadOnlyList<ClueDocumentData> source)
        {
            List<ClueDocumentData> list = new List<ClueDocumentData>(source != null ? source.Count : 0);
            if (source == null) return list;
            for (int i = 0; i < source.Count; i++)
            {
                list.Add(source[i]);
            }
            return list;
        }

        private static string ComputeCheckpointChecksum(CheckpointSaveData data, bool legacyWithoutKeySpawnSlot = false, bool legacyV1WithoutSlotOrFragments = false)
        {
            string savedChecksum = data.Checksum;
            data.Checksum = string.Empty;
            string payload = JsonUtility.ToJson(data, false);
            data.Checksum = savedChecksum;
            if (legacyWithoutKeySpawnSlot)
            {
                payload = payload.Replace("\"BasementKeySpawnSlot\":0,", string.Empty);
            }
            if (legacyV1WithoutSlotOrFragments)
            {
                payload = payload.Replace("\"SlotIndex\":0,", string.Empty);
                payload = payload.Replace(",\"CollectedFragments\":[]", string.Empty);
            }
            return ComputeSha256Hex(payload);
        }

        private static string ComputeArchiveChecksum(GlobalClueArchiveData data)
        {
            string savedChecksum = data.Checksum;
            data.Checksum = string.Empty;
            string payload = JsonUtility.ToJson(data, false);
            data.Checksum = savedChecksum;
            return ComputeSha256Hex(payload);
        }

        private static string ComputeSha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
                byte[] hash = sha.ComputeHash(bytes);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return sb.ToString();
            }
        }
    }
}
