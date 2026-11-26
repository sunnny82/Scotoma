using System;
using UnityEngine;

namespace Scotoma.Core
{
    /// <summary>
    /// 연구소 탈출 시 달성한 엔딩 분기 식별자 (G1-08).
    /// </summary>
    public enum ScotomaEndingType
    {
        StandardEscape = 0,          // 기본 탈출 엔딩: 옥상 헬기장 탈출 성공
        TrueEnding_FullArchive = 1,  // 진엔딩: 연구소 단서 8/8 전수 수집 + 4F 변이체 처치 탈출
        NightmareSurvivor = 2        // 악몽 생존자 특전 엔딩: 악몽 난이도 완주
    }

    /// <summary>
    /// 타임어택·수집·생존 종합 클리어 랭크 (G1-08).
    /// </summary>
    public enum ScotomaClearRank
    {
        C = 0,
        B = 1,
        A = 2,
        S = 3
    }

    /// <summary>
    /// 단일 완주 런의 엔딩·랭크·기록 스냅샷 (G1-08).
    /// </summary>
    [Serializable]
    public struct ScotomaRunClearRecord
    {
        public ScotomaEndingType EndingType;
        public ScotomaClearRank Rank;
        public ScotomaDifficultyLevel Difficulty;
        public float ClearElapsedSeconds;
        public int CollectedClueCount;
        public int TotalClueCount;
        public int DeathCount;
        public bool MonsterDefeated;
        public string ClearedUtcIso;

        public bool IsTrueEnding => EndingType == ScotomaEndingType.TrueEnding_FullArchive;
        public bool IsZeroDeath => DeathCount == 0;
    }

    /// <summary>
    /// 멀티 엔딩 분기, 타임어택 클리어 랭크(S/A/B/C) 및 수집 보상 해금 규칙 단일 진실 공급원 (G1-08).
    /// </summary>
    public static class ScotomaRunRanking
    {
        // 타임어택 기준 시간(초) — S: 15분 이내, A: 25분 이내, B: 40분 이내
        public const float RankSMaxSeconds = 900.0f;
        public const float RankAMaxSeconds = 1500.0f;
        public const float RankBMaxSeconds = 2400.0f;

        /// <summary>
        /// 탈출 시점의 진행도·단서·난이도·사망 횟수·소요 시간으로 최종 엔딩과 랭크를 결정합니다.
        /// </summary>
        public static ScotomaRunClearRecord Evaluate(
            float elapsedSeconds,
            ScotomaDifficultyLevel difficulty,
            int collectedClues,
            int totalClues,
            int deathCount,
            bool monsterDefeated)
        {
            float safeElapsed = ScotomaSaveSystem.SanitizeFloat(elapsedSeconds, 0.0f, 360000.0f, 0.0f);
            int safeTotal = Mathf.Max(1, totalClues);
            int safeCollected = Mathf.Clamp(collectedClues, 0, safeTotal);
            int safeDeaths = Mathf.Max(0, deathCount);

            bool allCluesCollected = safeCollected >= safeTotal;
            ScotomaEndingType ending;
            if (allCluesCollected && monsterDefeated)
            {
                ending = ScotomaEndingType.TrueEnding_FullArchive;
            }
            else if (difficulty == ScotomaDifficultyLevel.Nightmare && monsterDefeated)
            {
                ending = ScotomaEndingType.NightmareSurvivor;
            }
            else
            {
                ending = ScotomaEndingType.StandardEscape;
            }

            // 난이도·완전 수집 보정 점수(가상 타임 보너스) 반영
            float effectiveTime = safeElapsed;
            if (difficulty == ScotomaDifficultyLevel.Nightmare)
            {
                effectiveTime *= 0.85f;
            }
            if (allCluesCollected)
            {
                effectiveTime = Mathf.Max(0.0f, effectiveTime - 120.0f);
            }
            effectiveTime += safeDeaths * 180.0f;

            ScotomaClearRank rank;
            if (effectiveTime <= RankSMaxSeconds && safeDeaths == 0 && difficulty != ScotomaDifficultyLevel.Explorer)
            {
                rank = ScotomaClearRank.S;
            }
            else if (effectiveTime <= RankAMaxSeconds && safeDeaths <= 2)
            {
                rank = ScotomaClearRank.A;
            }
            else if (effectiveTime <= RankBMaxSeconds)
            {
                rank = ScotomaClearRank.B;
            }
            else
            {
                rank = ScotomaClearRank.C;
            }

            return new ScotomaRunClearRecord
            {
                EndingType = ending,
                Rank = rank,
                Difficulty = difficulty,
                ClearElapsedSeconds = safeElapsed,
                CollectedClueCount = safeCollected,
                TotalClueCount = safeTotal,
                DeathCount = safeDeaths,
                MonsterDefeated = monsterDefeated,
                ClearedUtcIso = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
            };
        }

        public static string GetRankBadgeText(ScotomaClearRank rank)
        {
            switch (rank)
            {
                case ScotomaClearRank.S: return "RANK S";
                case ScotomaClearRank.A: return "RANK A";
                case ScotomaClearRank.B: return "RANK B";
                default: return "RANK C";
            }
        }

        public static Color GetRankAccentColor(ScotomaClearRank rank)
        {
            switch (rank)
            {
                case ScotomaClearRank.S: return new Color(1.0f, 0.84f, 0.30f, 1.0f);
                case ScotomaClearRank.A: return new Color(0.42f, 0.94f, 0.84f, 1.0f);
                case ScotomaClearRank.B: return new Color(0.68f, 0.82f, 0.96f, 1.0f);
                default: return new Color(0.76f, 0.78f, 0.80f, 1.0f);
            }
        }

        public static string GetEndingTitle(ScotomaEndingType ending)
        {
            switch (ending)
            {
                case ScotomaEndingType.TrueEnding_FullArchive:
                    return ScotomaLocalization.Get("ending.true_title", "진엔딩 — 스코토마 진실 폭로");
                case ScotomaEndingType.NightmareSurvivor:
                    return ScotomaLocalization.Get("ending.nightmare_title", "악몽 생존자 — 완전 격리 돌파");
                default:
                    return ScotomaLocalization.Get("victory.title", "연구소 탈출 성공");
            }
        }

        public static string GetEndingNarrative(ScotomaEndingType ending)
        {
            switch (ending)
            {
                case ScotomaEndingType.TrueEnding_FullArchive:
                    return ScotomaLocalization.Get(
                        "ending.true_narrative",
                        "모든 연구소 기밀 문서(8/8)와 NC-7 괴사 기록을 확보한 채 구조 헬기에 올랐습니다.\n유전자 조작 실험의 진실이 외부에 폭로되고, 2회차 특전 기밀 부록과 타임어택 모드가 해금되었습니다.");
                case ScotomaEndingType.NightmareSurvivor:
                    return ScotomaLocalization.Get(
                        "ending.nightmare_narrative",
                        "청각 감지·즉사 위험의 악몽 조건에서 선행 변이체를 쓰러뜨리고 옥상으로 탈출했습니다.\n생존 기록과 최상위 생존자 훈장이 아카이브에 영구 기록됩니다.");
                default:
                    return ScotomaLocalization.Get(
                        "ending.standard_narrative",
                        "옥상 헬기장 방화문을 열고 유전자 조작 연구소에서 벗어났습니다.\n모든 연구 단서(8종)를 수집하고 변이체를 처치하면 진엔딩과 기밀 부록이 해금됩니다.");
            }
        }

        public static string GetTrueEndingClassifiedEpilogue()
        {
            return
                "==================================================\n" +
                "[해금 특전] 기밀 부록 #09 — 프로젝트 SCOTOMA 사후 보고서\n" +
                "==================================================\n\n" +
                "수신: 대외 조사위원회 및 국립 생물안전국\n" +
                "첨부: 연구소 1F~4F 기밀 문서 8종 원본 및 NC-7 괴사 시료\n\n" +
                "1. 선행 변이 피실험자(Subject-01)의 시신경 측면 편향(정면 ±20° 맹점)은\n" +
                "   유전자 재조합 약물 과다 투여로 인한 시교차 변형임이 확인되었다.\n" +
                "2. 생존자가 회수한 8종의 기밀 문서는 폐쇄 병동 내 비인가 인체 실험의\n" +
                "   결정적 증거로 채택되어 연구소 전면 폐쇄 및 관련자 기소가 확정되었다.\n" +
                "3. 생존자의 경미한 2차 변이 증상은 초기 NC-7 중화 프로토콜 투여로\n" +
                "   안정화 단계에 진입하였다.\n\n" +
                "[특전 보상: 옵션에서 '타임어택 타이머 HUD'를 활성화해 S랭크(15분 이내·무사망)에 도전하세요.]";
        }
    }
}
