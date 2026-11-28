using System;

namespace Scotoma.Core
{
    /// <summary>
    /// 다양한 실력대의 플레이어를 지원하기 위한 3단계 난이도 프리셋 열거형.
    /// </summary>
    public enum ScotomaDifficultyLevel
    {
        Explorer = 0,   // 탐색 (스토리·입문)
        Standard = 1,   // 표준 (권장)
        Nightmare = 2   // 악몽 (하드코어)
    }

    /// <summary>
    /// 난이도별 괴물 시야·속도·순찰 리듬·피격 유예·청각 감지 및 4F 변이 파라미터 단일 진실 공급원(SSOT).
    /// </summary>
    public readonly struct ScotomaDifficultyProfile
    {
        public readonly ScotomaDifficultyLevel Level;
        public readonly string DisplayName;
        public readonly string ShortTag;
        public readonly string SummaryText;

        public readonly float FrontBlindHalfAngle;
        public readonly float RearBlindStartAngle;
        public readonly float MaxSideVisionRange;
        public readonly float ProximityContactRadius;
        public readonly float SyringeFrontBlindProximityRadius;
        public readonly float SyringeInjectRange;
        public readonly float DetectionReactionDelay;
        public readonly float PatrolSpeed;
        public readonly float BaseChaseSpeed;
        public readonly float PatrolWaypointPauseSeconds;
        public readonly float ChaseMemoryDuration;
        public readonly float SearchDuration;

        public readonly int MaxPlayerHitsBeforeDeath;
        public readonly float InjuryRecoverySeconds;
        public readonly float InjuryStaggerGraceSeconds;

        public readonly bool ReactsToSprintAudio;
        public readonly float SprintHearingRange;

        public readonly float ShortSprintDuration4F;
        public readonly float DizzinessPenaltyDuration4F;

        public ScotomaDifficultyProfile(
            ScotomaDifficultyLevel level,
            string displayName,
            string shortTag,
            string summaryText,
            float frontBlindHalfAngle,
            float rearBlindStartAngle,
            float maxSideVisionRange,
            float proximityContactRadius,
            float syringeFrontBlindProximityRadius,
            float syringeInjectRange,
            float detectionReactionDelay,
            float patrolSpeed,
            float baseChaseSpeed,
            float patrolWaypointPauseSeconds,
            float chaseMemoryDuration,
            float searchDuration,
            int maxPlayerHitsBeforeDeath,
            float injuryRecoverySeconds,
            float injuryStaggerGraceSeconds,
            bool reactsToSprintAudio,
            float sprintHearingRange,
            float shortSprintDuration4F,
            float dizzinessPenaltyDuration4F)
        {
            Level = level;
            DisplayName = displayName;
            ShortTag = shortTag;
            SummaryText = summaryText;
            FrontBlindHalfAngle = frontBlindHalfAngle;
            RearBlindStartAngle = rearBlindStartAngle;
            MaxSideVisionRange = maxSideVisionRange;
            ProximityContactRadius = proximityContactRadius;
            SyringeFrontBlindProximityRadius = syringeFrontBlindProximityRadius;
            SyringeInjectRange = syringeInjectRange;
            DetectionReactionDelay = detectionReactionDelay;
            PatrolSpeed = patrolSpeed;
            BaseChaseSpeed = baseChaseSpeed;
            PatrolWaypointPauseSeconds = patrolWaypointPauseSeconds;
            ChaseMemoryDuration = chaseMemoryDuration;
            SearchDuration = searchDuration;
            MaxPlayerHitsBeforeDeath = maxPlayerHitsBeforeDeath;
            InjuryRecoverySeconds = injuryRecoverySeconds;
            InjuryStaggerGraceSeconds = injuryStaggerGraceSeconds;
            ReactsToSprintAudio = reactsToSprintAudio;
            SprintHearingRange = sprintHearingRange;
            ShortSprintDuration4F = shortSprintDuration4F;
            DizzinessPenaltyDuration4F = dizzinessPenaltyDuration4F;
        }
    }

    /// <summary>
    /// 0-GC 정적 캐시 기반 난이도 프리셋 테이블.
    /// </summary>
    public static class ScotomaDifficulty
    {
        private static readonly ScotomaDifficultyProfile ExplorerProfile = new ScotomaDifficultyProfile(
            level: ScotomaDifficultyLevel.Explorer,
            displayName: "탐색 (입문)",
            shortTag: "탐색",
            summaryText: "정면 맹점 ±28° · 1회 부상 유예(14초 회복) · 괴물 감지·속도 및 4F 호흡곤란 완화",
            frontBlindHalfAngle: 28.0f,
            rearBlindStartAngle: 155.0f,
            maxSideVisionRange: 8.5f,
            proximityContactRadius: 1.10f,
            syringeFrontBlindProximityRadius: 0.70f,
            syringeInjectRange: 3.10f,
            detectionReactionDelay: 0.36f,
            patrolSpeed: 1.45f,
            baseChaseSpeed: 4.25f,
            patrolWaypointPauseSeconds: 1.65f,
            chaseMemoryDuration: 1.20f,
            searchDuration: 2.20f,
            maxPlayerHitsBeforeDeath: 2,
            injuryRecoverySeconds: 14.0f,
            injuryStaggerGraceSeconds: 2.60f,
            reactsToSprintAudio: false,
            sprintHearingRange: 0.0f,
            shortSprintDuration4F: 3.00f,
            dizzinessPenaltyDuration4F: 2.00f);

        private static readonly ScotomaDifficultyProfile StandardProfile = new ScotomaDifficultyProfile(
            level: ScotomaDifficultyLevel.Standard,
            displayName: "표준 (권장)",
            shortTag: "표준",
            summaryText: "정면 맹점 ±22° · 1회 부상 유예(18초 회복) · 순찰 정지 리듬 · 청각 비반응",
            frontBlindHalfAngle: 22.0f,
            rearBlindStartAngle: 160.0f,
            maxSideVisionRange: 11.0f,
            proximityContactRadius: 1.25f,
            syringeFrontBlindProximityRadius: 0.80f,
            syringeInjectRange: 2.85f,
            detectionReactionDelay: 0.24f,
            patrolSpeed: 1.65f,
            baseChaseSpeed: 4.75f,
            patrolWaypointPauseSeconds: 1.25f,
            chaseMemoryDuration: 1.55f,
            searchDuration: 2.60f,
            maxPlayerHitsBeforeDeath: 2,
            injuryRecoverySeconds: 18.0f,
            injuryStaggerGraceSeconds: 2.20f,
            reactsToSprintAudio: false,
            sprintHearingRange: 0.0f,
            shortSprintDuration4F: 2.35f,
            dizzinessPenaltyDuration4F: 2.60f);

        private static readonly ScotomaDifficultyProfile NightmareProfile = new ScotomaDifficultyProfile(
            level: ScotomaDifficultyLevel.Nightmare,
            displayName: "악몽 (하드코어)",
            shortTag: "악몽",
            summaryText: "정면 맹점 ±18° · 1회 접촉 즉사 · 달리기 발소리 청각 감지(9.5m) · 고속 추격",
            frontBlindHalfAngle: 18.0f,
            rearBlindStartAngle: 164.0f,
            maxSideVisionRange: 14.5f,
            proximityContactRadius: 1.45f,
            syringeFrontBlindProximityRadius: 0.90f,
            syringeInjectRange: 2.65f,
            detectionReactionDelay: 0.14f,
            patrolSpeed: 1.85f,
            baseChaseSpeed: 5.35f,
            patrolWaypointPauseSeconds: 0.75f,
            chaseMemoryDuration: 2.10f,
            searchDuration: 3.20f,
            maxPlayerHitsBeforeDeath: 1,
            injuryRecoverySeconds: 0.0f,
            injuryStaggerGraceSeconds: 0.0f,
            reactsToSprintAudio: true,
            sprintHearingRange: 9.5f,
            shortSprintDuration4F: 1.85f,
            dizzinessPenaltyDuration4F: 3.30f);

        public static ScotomaDifficultyProfile GetProfile(ScotomaDifficultyLevel level)
        {
            switch (level)
            {
                case ScotomaDifficultyLevel.Explorer:
                    return ExplorerProfile;
                case ScotomaDifficultyLevel.Nightmare:
                    return NightmareProfile;
                default:
                    return StandardProfile;
            }
        }

        public static ScotomaDifficultyLevel Normalize(int rawValue)
        {
            if (rawValue == (int)ScotomaDifficultyLevel.Explorer) return ScotomaDifficultyLevel.Explorer;
            if (rawValue == (int)ScotomaDifficultyLevel.Nightmare) return ScotomaDifficultyLevel.Nightmare;
            return ScotomaDifficultyLevel.Standard;
        }

        public static ScotomaDifficultyLevel Next(ScotomaDifficultyLevel current)
        {
            switch (current)
            {
                case ScotomaDifficultyLevel.Explorer:
                    return ScotomaDifficultyLevel.Standard;
                case ScotomaDifficultyLevel.Standard:
                    return ScotomaDifficultyLevel.Nightmare;
                default:
                    return ScotomaDifficultyLevel.Explorer;
            }
        }
    }
}
