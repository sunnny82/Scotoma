using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
#if UNITY_6000_0_OR_NEWER
using UnityEditor.Build.Profile;
#endif
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Scotoma.Interaction;
using Scotoma.Player;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// 2층(Floor2_ResearchLab) 및 옥상(Rooftop_Helipad) 씬 완성 시 코드 수정 없이
    /// Build Settings 자동 동기화, 2층 마커 스텁 일괄 생성, 연동 상태 검증을 지원하는 에디터 유틸리티.
    /// </summary>
    public static class FloorSceneRegistryTools
    {
        internal const string MainScenePath = "Assets/_Project/Scenes/Main.unity";

        internal static readonly string[] CanonicalStoryScenes =
        {
            MainScenePath,
            "Assets/_Project/Scenes/Entrance_Lobby.unity",
            "Assets/_Project/Scenes/Floor2_ResearchLab.unity",
            "Assets/_Project/Scenes/Floor3_ExperimentLab.unity",
            "Assets/_Project/Scenes/Floor4_PatientWard.unity",
            "Assets/_Project/Scenes/Rooftop_Helipad.unity"
        };

        private const string Floor2ScenePath = "Assets/_Project/Scenes/Floor2_ResearchLab.unity";

        internal static bool SceneAssetExists(string assetRelativePath)
        {
            if (string.IsNullOrWhiteSpace(assetRelativePath)) return false;
            string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetRelativePath));
            return File.Exists(fullPath);
        }

        /// <summary>
        /// Unity 6 BuildProfile이 글로벌 씬 목록을 오버라이드 중이면 활성 BuildProfile의 씬 목록을,
        /// 그렇지 않으면 기본 EditorBuildSettings.scenes를 반환합니다.
        /// </summary>
        internal static EditorBuildSettingsScene[] ResolveEffectiveBuildScenes(
            out string sourceDescription,
            out bool isUsingBuildProfileOverride)
        {
#if UNITY_6000_0_OR_NEWER
            return ResolveEffectiveBuildScenesForProfile(
                BuildProfile.GetActiveBuildProfile(),
                EditorBuildSettings.scenes,
                out sourceDescription,
                out isUsingBuildProfileOverride);
#else
            isUsingBuildProfileOverride = false;
            sourceDescription = "Global Scene List (EditorBuildSettings)";
            return EditorBuildSettings.scenes ?? Array.Empty<EditorBuildSettingsScene>();
#endif
        }

#if UNITY_6000_0_OR_NEWER
        /// <summary>
        /// 주어진 BuildProfile과 글로벌 씬 목록으로부터 실제 빌드에 적용될 씬 배열을 판별하는 순수 리졸버.
        /// </summary>
        public static EditorBuildSettingsScene[] ResolveEffectiveBuildScenesForProfile(
            BuildProfile activeProfile,
            EditorBuildSettingsScene[] globalScenes,
            out string sourceDescription,
            out bool isUsingBuildProfileOverride)
        {
            if (activeProfile != null && activeProfile.overrideGlobalScenes)
            {
                isUsingBuildProfileOverride = true;
                string profileName = string.IsNullOrWhiteSpace(activeProfile.name) ? "(Unnamed BuildProfile)" : activeProfile.name;
                sourceDescription = $"Active BuildProfile '{profileName}' (Override Global Scene List)";
                return activeProfile.GetScenesForBuild() ?? activeProfile.scenes ?? Array.Empty<EditorBuildSettingsScene>();
            }

            isUsingBuildProfileOverride = false;
            sourceDescription = activeProfile != null
                ? $"Global Scene List (EditorBuildSettings, Active Profile: '{activeProfile.name}')"
                : "Global Scene List (EditorBuildSettings)";
            return globalScenes ?? Array.Empty<EditorBuildSettingsScene>();
        }
#endif

        [MenuItem("Scotoma/Scenes/Sync Build Settings (Main -> 1F -> 2F -> 3F -> 4F -> RF)", priority = 10)]
        public static void SyncBuildSettings()
        {
            List<EditorBuildSettingsScene> nextScenes = new List<EditorBuildSettingsScene>(CanonicalStoryScenes.Length);
            List<string> registered = new List<string>();
            List<string> pending = new List<string>();

            for (int i = 0; i < CanonicalStoryScenes.Length; i++)
            {
                string scenePath = CanonicalStoryScenes[i];
                if (SceneAssetExists(scenePath))
                {
                    nextScenes.Add(new EditorBuildSettingsScene(scenePath, true));
                    registered.Add(Path.GetFileNameWithoutExtension(scenePath));
                }
                else
                {
                    pending.Add(Path.GetFileNameWithoutExtension(scenePath));
                }
            }

            EditorBuildSettingsScene[] sceneArray = nextScenes.ToArray();
            EditorBuildSettings.scenes = sceneArray;

            string syncedTargets = "Global Scene List (EditorBuildSettings)";
#if UNITY_6000_0_OR_NEWER
            BuildProfile activeProfile = BuildProfile.GetActiveBuildProfile();
            if (activeProfile != null && activeProfile.overrideGlobalScenes)
            {
                activeProfile.scenes = sceneArray;
                EditorUtility.SetDirty(activeProfile);
                syncedTargets += $" + Active BuildProfile '{activeProfile.name}'";
            }
#endif
            AssetDatabase.SaveAssets();

            Debug.Log(
                "[Scotoma] Build Settings 동기화 완료\n" +
                $"• 동기화 대상: {syncedTargets}\n" +
                $"• 등록된 스토리 씬 ({registered.Count}개): {string.Join(" -> ", registered)}\n" +
                $"• 아직 미제작/대기 중 ({pending.Count}개): {(pending.Count > 0 ? string.Join(", ", pending) : "없음")}");
        }

        [MenuItem("Scotoma/Scenes/Create Floor2 Gameplay Marker Stubs", priority = 20)]
        public static void CreateFloor2MarkerStubs()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Scotoma] Play Mode에서는 마커를 생성할 수 없습니다. Edit Mode에서 실행하세요.");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid())
            {
                Debug.LogError("[Scotoma] 열려 있는 유효한 씬이 없습니다.");
                return;
            }

            GameObject root = GameObject.Find("Floor2_Gameplay_Markers");
            if (root == null)
            {
                root = new GameObject("Floor2_Gameplay_Markers");
                Undo.RegisterCreatedObjectUndo(root, "Create Floor2 Gameplay Markers");
            }

            EnsureMarkerChild(root.transform, "Elevator_Arrival_From_1F", new Vector3(0.0f, 0.05f, 1.50f));
            EnsureMarkerChild(root.transform, "Stair_Arrival_From_1F", new Vector3(11.5f, 0.05f, 1.50f));
            EnsureMarkerChild(root.transform, "Elevator_2F_Code", new Vector3(0.0f, 1.35f, 0.12f));
            EnsureMarkerChild(root.transform, "Stair_2F_Code", new Vector3(11.5f, 1.35f, 0.12f));
            EnsureMarkerChild(root.transform, "Floor3_Keycard_Position", new Vector3(0.0f, 0.95f, 8.00f));
            EnsureMarkerChild(root.transform, "Clue_2F_Vision_Report", new Vector3(-2.5f, 0.90f, 6.00f));
            EnsureMarkerChild(root.transform, "Clue_2F_Necrosis_Protocol", new Vector3(2.5f, 0.90f, 10.00f));

            EditorSceneManager.MarkSceneDirty(active);
            Selection.activeGameObject = root;

            Debug.Log(
                $"[Scotoma] '{active.name}' 씬에 Floor2_Gameplay_Markers(7개)를 준비했습니다.\n" +
                "Scene 뷰에서 각 빈 오브젝트를 실제 승강기 문, 비상계단 문, 책상 위 키카드/단서 위치로 드래그한 뒤 씬을 저장하고 'Sync Build Settings'를 실행하세요.");
        }

        [MenuItem("Scotoma/Scenes/Validate Floor2 Integration", priority = 30)]
        public static void ValidateFloor2Integration()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== SCOTOMA 2F (Floor2_ResearchLab) 연동 점검 ===");

            bool fileExists = SceneAssetExists(Floor2ScenePath);
            sb.AppendLine(fileExists
                ? $"[PASS] 씬 파일 존재: {Floor2ScenePath}"
                : $"[WAIT] 씬 파일 미생성: {Floor2ScenePath} (미제작 동안 1F 승강기가 자동으로 3F로 브리지 전환합니다)");

            bool inBuild = false;
            int buildIdx = -1;
            EditorBuildSettingsScene[] scenes = ResolveEffectiveBuildScenes(out string sceneListSource, out _);
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i].path == Floor2ScenePath && scenes[i].enabled)
                {
                    inBuild = true;
                    buildIdx = i;
                    break;
                }
            }

            if (fileExists)
            {
                sb.AppendLine(inBuild
                    ? $"[PASS] 빌드 씬 목록 등록됨 (Index {buildIdx}, 대상: {sceneListSource})"
                    : $"[WARN] 빌드 씬 목록 미등록 (대상: {sceneListSource}) — 메뉴 'Scotoma/Scenes/Sync Build Settings'를 실행하세요.");
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.name == "Floor2_ResearchLab")
            {
                PlayerController player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
                sb.AppendLine(player != null
                    ? $"[PASS] PlayerController 발견: {player.name}"
                    : "[FAIL] PlayerController가 씬에 없습니다! 플레이어 프리팹/오브젝트를 배치하세요.");

                Camera cam = player != null ? player.GetComponentInChildren<Camera>() : UnityEngine.Object.FindAnyObjectByType<Camera>();
                sb.AppendLine(cam != null
                    ? $"[PASS] Player Camera 발견: {cam.name}"
                    : "[FAIL] 활성 카메라가 없습니다.");

                NextAreaElevator elevComp = UnityEngine.Object.FindAnyObjectByType<NextAreaElevator>();
                bool hasElevMarker = FindAnyName("Elevator_2F_Code", "Elevator_2F_Door", "Closed_Lift_Door", "Elevator_Door") != null;
                sb.AppendLine(elevComp != null || hasElevMarker
                    ? $"[PASS] 승강기 연동 준비 완료 (NextAreaElevator={elevComp != null}, Marker={hasElevMarker})"
                    : "[WARN] 승강기 마커(Elevator_2F_Code) 또는 NextAreaElevator가 없습니다.");

                bool hasStairMarker = FindAnyName("Stair_2F_Code", "Stair_Fire_Door", "Stair_Placeholder_Code", "Emergency_Stair_Door") != null;
                sb.AppendLine(hasStairMarker
                    ? "[PASS] 비상계단 마커 발견"
                    : "[WARN] 비상계단 마커(Stair_2F_Code)가 없습니다.");

                bool hasSpawnMarker = FindAnyName("Elevator_Arrival_From_1F", "Player_Arrival_Position") != null;
                sb.AppendLine(hasSpawnMarker
                    ? "[PASS] 1F 승강기 도착 스폰 마커 발견"
                    : "[INFO] 도착 스폰 마커 미배치 — 씬의 플레이어 초기 위치를 그대로 사용합니다.");

                bool hasKeyMarker = FindAnyName("Floor3_Keycard_Position", "Floor3_Keycard_Position_NotImplemented", "Keycard_2F_Spawn", "Keycard_3F_Spawn") != null;
                bool hasManualKey = HasKeycardRoleInScene(KeycardRole.Floor2_ToElevator3F);
                sb.AppendLine(hasKeyMarker || hasManualKey
                    ? $"[PASS] 3F행 키카드 준비 완료 (Marker={hasKeyMarker}, ManualKeycard={hasManualKey})"
                    : "[WARN] 3F행 키카드 마커(Floor3_Keycard_Position)가 없습니다.");

                bool hasClue1 = FindAnyName("Clue_2F_Vision_Report", "Hall_Duty_Log", "Research_Desk_Log", "Office_Binder") != null
                                || HasClueDocumentIdInScene("2F_Scotoma_Vision_Report");
                bool hasClue2 = FindAnyName("Clue_2F_Necrosis_Protocol", "Observation_Logbook", "Analysis_Report", "Lab_Clipboard") != null
                                || HasClueDocumentIdInScene("2F_Necrosis_Drug_Protocol");
                sb.AppendLine(hasClue1
                    ? "[PASS] 단서 1(괴물 시야각 도식 보고서) 연동 준비 완료"
                    : "[WARN] 단서 1 마커(Clue_2F_Vision_Report) 미발견");
                sb.AppendLine(hasClue2
                    ? "[PASS] 단서 2(NC-7 괴사 약물 프로토콜) 연동 준비 완료"
                    : "[WARN] 단서 2 마커(Clue_2F_Necrosis_Protocol) 미발견");
            }
            else
            {
                sb.AppendLine($"[INFO] 현재 열린 씬은 '{active.name}'입니다. 2층 씬('Floor2_ResearchLab.unity')을 연 상태에서 다시 실행하면 내부 마커까지 정밀 검증합니다.");
            }

            Debug.Log(sb.ToString());
        }

        private static void EnsureMarkerChild(Transform parent, string childName, Vector3 localPos)
        {
            if (GameObject.Find(childName) != null) return;
            GameObject marker = new GameObject(childName);
            Undo.RegisterCreatedObjectUndo(marker, "Create Marker " + childName);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = localPos;
        }

        private static GameObject FindAnyName(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                GameObject go = GameObject.Find(names[i]);
                if (go != null) return go;
            }
            return null;
        }

        private static bool HasKeycardRoleInScene(KeycardRole role)
        {
            Keycard[] keys = UnityEngine.Object.FindObjectsByType<Keycard>(FindObjectsInactive.Exclude);
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != null && keys[i].Role == role) return true;
            }
            return false;
        }

        private static bool HasClueDocumentIdInScene(string documentId)
        {
            ClueDocument[] docs = UnityEngine.Object.FindObjectsByType<ClueDocument>(FindObjectsInactive.Exclude);
            for (int i = 0; i < docs.Length; i++)
            {
                if (docs[i] != null && docs[i].Data.DocumentId == documentId) return true;
            }
            return false;
        }
    }
}
