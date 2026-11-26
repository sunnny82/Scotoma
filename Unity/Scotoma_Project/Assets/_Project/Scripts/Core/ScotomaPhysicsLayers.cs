using UnityEngine;

namespace Scotoma.Core
{
    /// <summary>
    /// ProjectSettings/TagManager.asset 표준 태그 및 물리 레이어 인덱스·마스크 단일 진실 공급원 (G4-06).
    /// 기본 레이어 0~5(Default, TransparentFX, Ignore Raycast, Water, UI)는 유지하고
    /// 사용자 레이어 6~12를 역할별로 명시 분리합니다.
    /// </summary>
    public static class ScotomaPhysicsLayers
    {
        public const int Default = 0;
        public const int TransparentFX = 1;
        public const int IgnoreRaycast = 2;
        public const int Water = 4;
        public const int UI = 5;

        public const int Player = 6;
        public const int Monster = 7;
        public const int Interactable = 8;
        public const int EnvironmentOccluder = 9;
        public const int AudioSurface = 10;
        public const int Viewmodel = 11;
        public const int TriggerVolume = 12;

        public static readonly string[] RequiredCustomTags =
        {
            "Monster",
            "Interactable",
            "ClueDocument",
            "Keycard",
            "EmergencyCore",
            "AudioSurface"
        };

        public static readonly (int Index, string Name)[] RequiredCustomLayers =
        {
            (Player, "Player"),
            (Monster, "Monster"),
            (Interactable, "Interactable"),
            (EnvironmentOccluder, "EnvironmentOccluder"),
            (AudioSurface, "AudioSurface"),
            (Viewmodel, "Viewmodel"),
            (TriggerVolume, "TriggerVolume")
        };

        public static int PlayerMask => 1 << Player;
        public static int MonsterMask => 1 << Monster;
        public static int InteractableMask => 1 << Interactable;
        public static int EnvironmentOccluderMask => 1 << EnvironmentOccluder;
        public static int AudioSurfaceMask => 1 << AudioSurface;
        public static int ViewmodelMask => 1 << Viewmodel;

        /// <summary>
        /// 상호작용 레이캐스트 시 Viewmodel·TriggerVolume·IgnoreRaycast를 제외하는 안전한 마스크를 반환합니다.
        /// </summary>
        public static int BuildGameplayRaycastMask()
        {
            int excluded = (1 << IgnoreRaycast) | (1 << Viewmodel) | (1 << TriggerVolume);
            return ~excluded;
        }

        public static bool AreAllCustomLayersConfigured()
        {
            for (int i = 0; i < RequiredCustomLayers.Length; i++)
            {
                var entry = RequiredCustomLayers[i];
                if (!string.Equals(LayerMask.LayerToName(entry.Index), entry.Name, System.StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
