using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Scotoma.Core;
using Scotoma.Gaze;
using Scotoma.Interaction;
using Scotoma.Monster;
using Scotoma.Player;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// Wave P1-1 통합 에디터 빌더 및 무결성 검증 도구:
    /// - G1-07: 5개 씬에서 삭제된 MapWalkthroughControls(Missing Script) 완전 제거
    /// - G4-04: 5개 게임플레이 씬에 FloorSceneMarkerRegistry 직렬화 바인딩
    /// - G2-05: 정규 Player.prefab / Keycard.prefab / Door.prefab 구축
    /// - G1-09: 1~4F 동적 문/승강기/붕괴 계단 Occlusion 플래그 정규화 + StaticOcclusionCulling 재베이크 + 수직 코어/NavGrid 감사
    /// </summary>
    public static class WaveP1_1SceneTools
    {
        private const string CoreMaterialsDir = "Assets/_Project/Materials/Core";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private const string KeycardPrefabPath = "Assets/_Project/Prefabs/Keycard.prefab";
        private const string DoorPrefabPath = "Assets/_Project/Prefabs/Door.prefab";

        private static readonly string[] AllKnownMarkerKeys =
        {
            // 1F Lobby & B1 Basement
            "Lobby_Explorer",
            "Lobby_Staff_Checkpoint",
            "Electrical_Hub_16x14m",
            "Reception_Counter_Top",
            "Shop_BasementKey_Anchor",
            "Shop_Checkout_Counter",
            "Shop_Cash_Register",
            "Electrical_Main_Distribution",
            "Lobby_Emergency_Stairwell",
            "Lobby_Basement_Stairs",
            "MainEntrance_CardReaderPad",
            "Basement_Entrance_Door",
            "Reception_Notepads",
            "office_notepads_yellow_pad",
            "Community_Binder",
            "Electrical_Tool_Chest",
            "Electrical_Maintenance_Shelf",
            "Hub_Fuse_Worktop",

            // 2F Research Lab
            "Clue_2F_Vision_Report",
            "Hall_Duty_Log",
            "Research_Desk_Log",
            "Office_Binder",
            "Clue_2F_Necrosis_Protocol",
            "Observation_Logbook",
            "Analysis_Report",
            "Lab_Clipboard",
            "Stair_Arrival_From_1F",
            "Stair_Arrival_From_2F",
            "Stair_Arrival_From_Roof",
            "Elevator_Arrival_From_1F",
            "Player_Arrival_Position",
            "Elevator_2F_Code",
            "Elevator_2F_Door",
            "Closed_Lift_Door",
            "Elevator_Door",
            "Stair_2F_Code",
            "Stair_Fire_Door",
            "Stair_Placeholder_Code",
            "Emergency_Stair_Door",
            "Floor3_Keycard_Position",
            "Floor3_Keycard_Position_NotImplemented",
            "Keycard_2F_Spawn",
            "Keycard_3F_Spawn",

            // 3F Experiment Lab & Vertical Core
            "Upper_Emergency_Stair_Exit",
            "Emergency_Fire_Door_Hinge",
            "Stairwell_Arrival",
            "Emergency_Stair_Connection_NotImplemented",
            "Elevator_3F_Code",
            "Floor4_Keycard_Position_NotImplemented",
            "Prepared_Syringe_01",
            "First_Encounter_Position_NotImplemented",
            "West_Bypass_Lower",
            "West_Bypass_Spine",
            "West_Bypass_Upper",
            "Control_Log_Binder",
            "Preparation_Bench_A",
            "Preparation_Log",
            "Dosing_Subject_Record",

            // 4F Patient Ward
            "Elevator_Arrival_From_3F",
            "Main_Entrance_Pass_Future",
            "Duty_Counter",
            "Isolation_Monster_And_Rooftop_Key_Future",
            "Abandoned_Patient_Memo",
            "Open_Records",
            "Shift_Handover_Notes",

            // Rooftop Helipad
            "Rescue_Helicopter",
            "Helipad_AccessRamp"
        };

        private static readonly string[] DynamicOcclusionExcludeNames =
        {
            "NextAreaElevator",
            "Emergency_Fire_Door_Hinge",
            "Entry_Door_Hinge",
            "Gate_Leaf_Open",
            "Basement_Entrance_Door",
            "Steel_Stair_Lower_Flight",
            "Stair_Lower_Walk_Ramp",
            "Door_Left",
            "Door_Right",
            "Stair_FloorDoor_1F",
            "Stair_FloorDoor_2F",
            "Stair_FloorDoor_3F",
            "Stair_FloorDoor_4F",
            "Stair_FloorDoor_RF",
            "Stairwell_FireDoor"
        };

        [MenuItem("Scotoma/Setup/Apply Wave P1-1 Scene, Prefab & Occlusion Pass", priority = 60)]
        public static void ApplyAllWaveP1_1()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== SCOTOMA Wave P1-1 적용 및 전수 감사 ===");

            // 1. G2-05: 정규 코어 프리팹 3종(Player, Keycard, Door) 구축
            BuildCanonicalCorePrefabs(report);

            // 2. G1-07 + G4-04 + G1-09: 스토리 씬 및 블록아웃 정리, 마커 레지스트리 직렬화, 오클루전 재베이크
            var gameplayScenes = new (string Path, FacilityFloor Floor, bool BakeOcclusion)[]
            {
                ("Assets/_Project/Scenes/Entrance_Lobby.unity", FacilityFloor.Lobby1F, true),
                ("Assets/_Project/Scenes/Floor2_ResearchLab.unity", FacilityFloor.ResearchLab2F, true),
                ("Assets/_Project/Scenes/Floor3_ExperimentLab.unity", FacilityFloor.ExperimentLab3F, true),
                ("Assets/_Project/Scenes/Floor4_PatientWard.unity", FacilityFloor.PatientWard4F, true),
                ("Assets/_Project/Scenes/Rooftop_Helipad.unity", FacilityFloor.RooftopHelipad, false)
            };

            foreach (var entry in gameplayScenes)
            {
                ProcessGameplayScene(entry.Path, entry.Floor, entry.BakeOcclusion, report);
            }

            // 개발용 Map_Blockout_A에서도 삭제된 MapWalkthroughControls Missing Script 정리
            StripMissingScriptsInScene("Assets/_Project/Scenes/Map_Blockout_A.unity", report);
            // Main.unity 무결성 확인
            StripMissingScriptsInScene("Assets/_Project/Scenes/Main.unity", report);

            // 마지막에 Main.unity 복원 오픈
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity", OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(report.ToString());
        }

        private static void ProcessGameplayScene(string scenePath, FacilityFloor floor, bool bakeOcclusion, StringBuilder report)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // A. G1-07: Missing Scripts (구 MapWalkthroughControls 등) 전수 제거
            int removedMissing = RemoveMissingScriptsRecursive(scene);

            // B. G4-04: FloorSceneMarkerRegistry 직렬화 바인딩
            int boundMarkers = BindFloorMarkerRegistry(scene, floor);

            // C. G1-09: 동적 문/승강기/붕괴 계단의 OccluderStatic 해제 + allowOcclusionWhenDynamic = false
            int dynamicFixed = SanitizeDynamicOcclusionObjects(scene);

            // D. G1-09: NavGrid 물리 샘플링 감사 (3F, 4F)
            string navSummary = string.Empty;
            if (floor == FacilityFloor.ExperimentLab3F || floor == FacilityFloor.PatientWard4F)
            {
                Physics.SyncTransforms();
                PlayerController pc = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
                RuntimeFloorNavGrid nav = new RuntimeFloorNavGrid(new Vector3(0.0f, 0.0f, 18.0f), 26.0f, 26.0f, 0.44f, 0.30f);
                nav.BuildFromPhysics(null, pc != null ? pc.transform : null);
                navSummary = $", NavWalkable={nav.WalkableCellCount}/{nav.TotalCellCount}";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // E. G1-09: 정적 오클루전 재베이크 (수직 코어/문 팝인 방지)
            if (bakeOcclusion)
            {
                bool baked = StaticOcclusionCulling.Compute();
                EditorSceneManager.SaveScene(scene);
                report.AppendLine($"[SCENE] {Path.GetFileName(scenePath)}: RemovedMissing={removedMissing}, Markers={boundMarkers}, DynamicOccFix={dynamicFixed}, OcclusionBaked={baked}{navSummary}");
            }
            else
            {
                report.AppendLine($"[SCENE] {Path.GetFileName(scenePath)}: RemovedMissing={removedMissing}, Markers={boundMarkers}, DynamicOccFix={dynamicFixed}{navSummary}");
            }
        }

        private static void StripMissingScriptsInScene(string scenePath, StringBuilder report)
        {
            if (!File.Exists(Path.Combine(Directory.GetParent(Application.dataPath).FullName, scenePath)))
            {
                return;
            }
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int removed = RemoveMissingScriptsRecursive(scene);
            if (removed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            report.AppendLine($"[SCENE] {Path.GetFileName(scenePath)}: RemovedMissing={removed}");
        }

        private static int RemoveMissingScriptsRecursive(Scene scene)
        {
            int totalRemoved = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            Stack<Transform> stack = new Stack<Transform>(roots.Length * 4);
            for (int i = 0; i < roots.Length; i++)
            {
                stack.Push(roots[i].transform);
            }
            while (stack.Count > 0)
            {
                Transform t = stack.Pop();
                int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (count > 0)
                {
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                    EditorUtility.SetDirty(t.gameObject);
                    totalRemoved += count;
                }
                for (int c = 0; c < t.childCount; c++)
                {
                    stack.Push(t.GetChild(c));
                }
            }
            return totalRemoved;
        }

        internal static int BindFloorMarkerRegistry(Scene scene, FacilityFloor floor)
        {
            // 씬의 모든 Transform을 이름으로 인덱싱 (활성 오브젝트 우선, 동일 조건이면 최초 발견 우선)
            Dictionary<string, GameObject> sceneByName = new Dictionary<string, GameObject>(512, StringComparer.Ordinal);
            GameObject[] roots = scene.GetRootGameObjects();
            Stack<Transform> stack = new Stack<Transform>(256);
            for (int i = 0; i < roots.Length; i++)
            {
                stack.Push(roots[i].transform);
            }
            while (stack.Count > 0)
            {
                Transform t = stack.Pop();
                if (!sceneByName.TryGetValue(t.name, out GameObject existing))
                {
                    sceneByName[t.name] = t.gameObject;
                }
                else if (existing != null && !existing.activeInHierarchy && t.gameObject.activeInHierarchy)
                {
                    sceneByName[t.name] = t.gameObject;
                }
                for (int c = 0; c < t.childCount; c++)
                {
                    stack.Push(t.GetChild(c));
                }
            }

            List<NamedSceneMarker> entries = new List<NamedSceneMarker>(32);
            for (int i = 0; i < AllKnownMarkerKeys.Length; i++)
            {
                string key = AllKnownMarkerKeys[i];
                if (sceneByName.TryGetValue(key, out GameObject target) && target != null)
                {
                    entries.Add(new NamedSceneMarker { Key = key, Target = target });
                }
            }

            FloorSceneMarkerRegistry reg = UnityEngine.Object.FindAnyObjectByType<FloorSceneMarkerRegistry>();
            if (reg == null)
            {
                GameObject host = new GameObject("Scotoma_FloorMarkerRegistry");
                reg = host.AddComponent<FloorSceneMarkerRegistry>();
            }
            reg.ConfigureEditorMarkers(floor, entries.ToArray());
            EditorUtility.SetDirty(reg.gameObject);
            EditorUtility.SetDirty(reg);
            return entries.Count;
        }

        internal static int SanitizeDynamicOcclusionObjects(Scene scene)
        {
            int fixedCount = 0;
            HashSet<string> excludeSet = new HashSet<string>(DynamicOcclusionExcludeNames, StringComparer.Ordinal);
            GameObject[] roots = scene.GetRootGameObjects();
            Stack<Transform> stack = new Stack<Transform>(256);
            for (int i = 0; i < roots.Length; i++)
            {
                stack.Push(roots[i].transform);
            }
            while (stack.Count > 0)
            {
                Transform t = stack.Pop();
                bool isDynamicMoving = excludeSet.Contains(t.name) || t.GetComponent<NextAreaElevator>() != null;
                if (isDynamicMoving)
                {
                    fixedCount += ClearStaticOccluderFlagsRecursive(t);
                    continue;
                }
                for (int c = 0; c < t.childCount; c++)
                {
                    stack.Push(t.GetChild(c));
                }
            }
            return fixedCount;
        }

        private static int ClearStaticOccluderFlagsRecursive(Transform root)
        {
            int count = 0;
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                GameObject go = children[i].gameObject;
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
                StaticEditorFlags cleaned = flags & ~(StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                if (cleaned != flags)
                {
                    GameObjectUtility.SetStaticEditorFlags(go, cleaned);
                    EditorUtility.SetDirty(go);
                    count++;
                }
                if (go.TryGetComponent<Renderer>(out Renderer r) && r.allowOcclusionWhenDynamic)
                {
                    r.allowOcclusionWhenDynamic = false;
                    EditorUtility.SetDirty(r);
                    count++;
                }
            }
            return count;
        }

        #region G2-05 Canonical Core Prefabs (Player, Keycard, Door)

        private static void BuildCanonicalCorePrefabs(StringBuilder report)
        {
            EnsureDirectory(CoreMaterialsDir);
            EnsureDirectory("Assets/_Project/Prefabs");

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material cardBaseMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalKeycard_Base.mat", lit, new Color(0.86f, 0.87f, 0.85f, 1.0f), 0.15f, 0.62f, Color.black);
            Material cardAccentMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalKeycard_Accent.mat", lit, new Color(0.14f, 0.56f, 0.58f, 1.0f), 0.25f, 0.55f, new Color(0.06f, 0.26f, 0.28f, 1.0f));
            Material cardStripeMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalKeycard_Stripe.mat", lit, new Color(0.08f, 0.08f, 0.09f, 1.0f), 0.25f, 0.72f, Color.black);
            Material cardChipMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalKeycard_Chip.mat", lit, new Color(0.74f, 0.60f, 0.24f, 1.0f), 0.85f, 0.72f, Color.black);

            Material doorFrameMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalDoor_Frame.mat", lit, new Color(0.16f, 0.18f, 0.20f, 1.0f), 0.72f, 0.42f, Color.black);
            Material doorLeafMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalDoor_Leaf.mat", lit, new Color(0.24f, 0.27f, 0.29f, 1.0f), 0.58f, 0.36f, Color.black);
            Material doorHardwareMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalDoor_Hardware.mat", lit, new Color(0.62f, 0.64f, 0.66f, 1.0f), 0.88f, 0.68f, Color.black);
            Material doorGlassMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalDoor_Glass.mat", lit, new Color(0.10f, 0.14f, 0.17f, 1.0f), 0.15f, 0.90f, Color.black);
            Material doorLedMat = EnsureLitMaterial($"{CoreMaterialsDir}/M_CanonicalDoor_Led.mat", lit, new Color(0.95f, 0.22f, 0.18f, 1.0f), 0.10f, 0.60f, new Color(1.4f, 0.24f, 0.18f, 1.0f));

            // 1. Player.prefab
            GameObject playerObj = new GameObject("Player");
            try
            {
                playerObj.tag = "Player";
                CharacterController cc = playerObj.AddComponent<CharacterController>();
                cc.height = 1.78f;
                cc.radius = 0.32f;
                cc.center = new Vector3(0.0f, 0.89f, 0.0f);
                cc.stepOffset = 0.32f;
                cc.slopeLimit = 45.0f;

                GameObject camObj = new GameObject("PlayerCamera");
                camObj.tag = "MainCamera";
                camObj.transform.SetParent(playerObj.transform, false);
                camObj.transform.localPosition = new Vector3(0.0f, 1.60f, 0.0f);
                Camera cam = camObj.AddComponent<Camera>();
                cam.fieldOfView = 75.0f;
                cam.nearClipPlane = 0.08f;
                cam.farClipPlane = 150.0f;
                camObj.AddComponent<UniversalAdditionalCameraData>();
                camObj.AddComponent<AudioListener>();

                GazeDetector gaze = playerObj.AddComponent<GazeDetector>();
                PlayerController pc = playerObj.AddComponent<PlayerController>();
                PlayerInteractor interactor = playerObj.AddComponent<PlayerInteractor>();
                playerObj.AddComponent<PlayerFlashlightController>();

                SerializedObject gazeSo = new SerializedObject(gaze);
                gazeSo.FindProperty("playerCamera").objectReferenceValue = cam;
                gazeSo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject pcSo = new SerializedObject(pc);
                pcSo.FindProperty("moveSpeed").floatValue = 3.0f;
                pcSo.FindProperty("cameraTransform").objectReferenceValue = camObj.transform;
                pcSo.FindProperty("playerCamera").objectReferenceValue = cam;
                pcSo.FindProperty("gazeDetector").objectReferenceValue = gaze;
                pcSo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject intSo = new SerializedObject(interactor);
                intSo.FindProperty("playerCamera").objectReferenceValue = cam;
                intSo.FindProperty("playerController").objectReferenceValue = pc;
                intSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(playerObj, PlayerPrefabPath);
                report.AppendLine($"[PREFAB] Built {PlayerPrefabPath}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerObj);
            }

            // 2. Keycard.prefab
            GameObject keycardObj = new GameObject("Keycard");
            try
            {
                BoxCollider kcCol = keycardObj.AddComponent<BoxCollider>();
                kcCol.size = new Vector3(0.28f, 0.14f, 0.22f);
                kcCol.center = new Vector3(0.0f, 0.03f, 0.0f);

                CreatePrimitiveChild(keycardObj.transform, "CardBody_PVC", PrimitiveType.Cube, new Vector3(0.0f, 0.004f, 0.0f), new Vector3(0.11f, 0.005f, 0.072f), cardBaseMat);
                CreatePrimitiveChild(keycardObj.transform, "CardHeader_Band", PrimitiveType.Cube, new Vector3(0.0f, 0.0068f, 0.024f), new Vector3(0.106f, 0.0012f, 0.018f), cardAccentMat);
                CreatePrimitiveChild(keycardObj.transform, "CardMagStripe", PrimitiveType.Cube, new Vector3(0.0f, 0.0068f, -0.020f), new Vector3(0.106f, 0.0010f, 0.011f), cardStripeMat);
                CreatePrimitiveChild(keycardObj.transform, "CardSmartChip", PrimitiveType.Cube, new Vector3(-0.032f, 0.0069f, 0.002f), new Vector3(0.018f, 0.0012f, 0.015f), cardChipMat);

                Keycard kc = keycardObj.AddComponent<Keycard>();
                kc.Configure(1, KeycardRole.Lobby1F_GateAndElevator2F, 0.0f);

                PrefabUtility.SaveAsPrefabAsset(keycardObj, KeycardPrefabPath);
                report.AppendLine($"[PREFAB] Built {KeycardPrefabPath}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(keycardObj);
            }

            // 3. Door.prefab
            GameObject doorObj = new GameObject("Door");
            try
            {
                CreatePrimitiveChild(doorObj.transform, "Frame_Left", PrimitiveType.Cube, new Vector3(-0.56f, 1.15f, 0.0f), new Vector3(0.08f, 2.30f, 0.18f), doorFrameMat);
                CreatePrimitiveChild(doorObj.transform, "Frame_Right", PrimitiveType.Cube, new Vector3(0.56f, 1.15f, 0.0f), new Vector3(0.08f, 2.30f, 0.18f), doorFrameMat);
                CreatePrimitiveChild(doorObj.transform, "Frame_Header", PrimitiveType.Cube, new Vector3(0.0f, 2.26f, 0.0f), new Vector3(1.20f, 0.08f, 0.18f), doorFrameMat);
                CreatePrimitiveChild(doorObj.transform, "Status_LED", PrimitiveType.Cube, new Vector3(0.46f, 2.18f, 0.10f), new Vector3(0.10f, 0.035f, 0.025f), doorLedMat);

                GameObject hinge = new GameObject("Door_Hinge");
                hinge.transform.SetParent(doorObj.transform, false);
                hinge.transform.localPosition = new Vector3(-0.51f, 0.0f, 0.0f);

                GameObject leaf = CreatePrimitiveChild(hinge.transform, "Door_Leaf", PrimitiveType.Cube, new Vector3(0.51f, 1.11f, 0.0f), new Vector3(1.00f, 2.20f, 0.06f), doorLeafMat, keepCollider: true);
                CreatePrimitiveChild(leaf.transform, "Vision_Slit", PrimitiveType.Cube, new Vector3(0.0f, 0.18f, 0.0f), new Vector3(0.24f, 0.26f, 1.12f), doorGlassMat);
                CreatePrimitiveChild(leaf.transform, "PushBar_Front", PrimitiveType.Cube, new Vector3(0.02f, -0.05f, 0.85f), new Vector3(0.76f, 0.045f, 0.60f), doorHardwareMat);
                CreatePrimitiveChild(leaf.transform, "PushBar_Back", PrimitiveType.Cube, new Vector3(0.02f, -0.05f, -0.85f), new Vector3(0.76f, 0.045f, 0.60f), doorHardwareMat);

                PrefabUtility.SaveAsPrefabAsset(doorObj, DoorPrefabPath);
                report.AppendLine($"[PREFAB] Built {DoorPrefabPath}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(doorObj);
            }

            AssetDatabase.SaveAssets();
        }

        private static GameObject CreatePrimitiveChild(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!keepCollider && go.TryGetComponent<Collider>(out Collider col))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }
            if (go.TryGetComponent<Renderer>(out Renderer r))
            {
                r.sharedMaterial = mat;
                r.allowOcclusionWhenDynamic = false;
            }
            return go;
        }

        private static Material EnsureLitMaterial(string assetPath, Shader shader, Color baseColor, float metallic, float smoothness, Color emission)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureDirectory(string assetFolderPath)
        {
            string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetFolderPath);
            if (!Directory.Exists(full))
            {
                Directory.CreateDirectory(full);
            }
        }

        #endregion
    }
}
