using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using TMPro;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// 2차 정전 비상계단 구조를 1F~4F~RF 전 층(5개 레벨, 층고 4.2m)이 처음부터 연속 연결되도록
    /// 4개 실내 씬(Entrance_Lobby, Floor2_ResearchLab, Floor3_ExperimentLab, Floor4_PatientWard)과
    /// 옥상 씬(Rooftop_Helipad)을 일괄 재구축하는 에디터 도구입니다.
    /// </summary>
    public static class EmergencyStairwellBuilderTools
    {
        private const float FloorHeight = 4.2f;
        private const float HalfRise = 2.1f;
        private const int StepsPerFlight = 12;
        private const string StairwellMaterialsDir = "Assets/_Project/Materials/Stairwell";
        private const string WorldSignTmpFontAssetPath = "Assets/_Project/Resources/Fonts/ScotomaUI_Sans_SDF.asset";

        private struct StairMaterials
        {
            public Material Wall;
            public Material Landing;
            public Material Tread;
            public Material Rail;
            public Material DoorLeaf;
            public Material DoorFrame;
            public Material Hardware;
            public Material SignBoard;
        }

        [MenuItem("Scotoma/Map/Rebuild 5-Floor Emergency Stairwells", priority = 62)]
        public static void RebuildAllEmergencyStairwells()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== SCOTOMA 5-Floor Emergency Stairwell Rebuild ===");

            StairMaterials fallbackMats = EnsureFallbackMaterials();

            RebuildLobby1F(fallbackMats, report);
            RebuildUpperFloor(
                "Assets/_Project/Scenes/Floor2_ResearchLab.unity",
                FacilityFloor.ResearchLab2F,
                "Emergency_Stairwell_2F",
                2,
                fallbackMats,
                report);
            RebuildUpperFloor(
                "Assets/_Project/Scenes/Floor3_ExperimentLab.unity",
                FacilityFloor.ExperimentLab3F,
                "Emergency_Stairwell_3F",
                3,
                fallbackMats,
                report);
            RebuildUpperFloor(
                "Assets/_Project/Scenes/Floor4_PatientWard.unity",
                FacilityFloor.PatientWard4F,
                "Emergency_Stairwell_4F",
                4,
                fallbackMats,
                report);
            RebuildRooftopDescentDoor(report);

            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity", OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(report.ToString());
        }

        #region 1F Entrance_Lobby (East Stairwell Shaft)

        private static void RebuildLobby1F(StairMaterials fallback, StringBuilder report)
        {
            const string scenePath = "Assets/_Project/Scenes/Entrance_Lobby.unity";
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            GameObject stairRootObj = FindInScene(scene, "Lobby_Emergency_Stairwell");
            if (stairRootObj == null)
            {
                throw new InvalidOperationException("Entrance_Lobby.unity missing Lobby_Emergency_Stairwell");
            }
            Transform root = stairRootObj.transform;

            StairMaterials mats = ExtractExistingMaterials(root, fallback);

            // 보존 대상: 1F 출입구 문틀/경첩/바닥/가시성 볼륨/기존 마커
            HashSet<string> preserveNames = new HashSet<string>(StringComparer.Ordinal)
            {
                "Entry_Door_Hinge",
                "Entry_Fire_Door_Header",
                "Entry_Fire_Door_Jamb",
                "Entry_Fire_Door_Threshold",
                "Ground_Stair_Floor",
                "Stairwell_Visibility_Volume",
                "Stair_North_Wainscot",
                "Stair_South_Wainscot"
            };
            DestroyUnpreservedChildren(root, preserveNames);

            // 1F 샤프트 범위: X [10.30 .. 15.36] (벽 중심 10.18 / 15.48), Z [13.70 .. 17.46] (벽 중심 13.58 / 17.58)
            // 5개 레벨: 1F(0.0), 2F(4.2), 3F(8.4), 4F(12.6), RF(16.8), 천장 20.1
            const float wallMinY = 0.0f;
            const float ceilingY = 20.1f;
            const float wallHeight = ceilingY - wallMinY;
            const float wallMidY = wallMinY + wallHeight * 0.5f;

            // 외벽 4면 및 천장
            CreateBox(root, "Stair_South_Wall", new Vector3(12.83f, wallMidY, 13.58f), new Vector3(5.06f, wallHeight, 0.24f), mats.Wall, true, true);
            CreateBox(root, "Stair_North_Wall", new Vector3(12.83f, wallMidY, 17.58f), new Vector3(5.06f, wallHeight, 0.24f), mats.Wall, true, true);
            CreateBox(root, "Stair_East_Wall", new Vector3(15.48f, wallMidY, 15.58f), new Vector3(0.24f, wallHeight, 4.00f), mats.Wall, true, true);
            // 서측 벽은 1F 로비 동측 벽(Y=0~5.0)과 겹치지 않도록 Y=5.0~20.1 구간만 닫아 Z-fighting 방지
            const float westStartY = 5.0f;
            float westHeight = ceilingY - westStartY;
            CreateBox(root, "Upper_Stair_West_Wall", new Vector3(10.18f, westStartY + westHeight * 0.5f, 15.58f), new Vector3(0.24f, westHeight, 3.76f), mats.Wall, true, true);
            CreateBox(root, "Stairwell_Ceiling", new Vector3(12.83f, ceilingY + 0.10f, 15.58f), new Vector3(5.30f, 0.24f, 4.00f), mats.Wall, true, true);

            // 1F 내부 표지판
            CreateFloorPlaque(root, "Stair_FloorSign_1F", new Vector3(10.34f, 2.66f, 15.60f), Quaternion.Euler(0.0f, -90.0f, 0.0f), "1F", mats.SignBoard);
            CreateEmergencyStairLight(root, "Emergency_Stair_Ambient_Level_1F", new Vector3(12.40f, 2.85f, 15.58f));

            // 4개 층간 모듈(1F->2F, 2F->3F, 3F->4F, 4F->RF)
            for (int level = 1; level <= 4; level++)
            {
                float y0 = (level - 1) * FloorHeight;
                BuildLobby1FFlightModule(root, level, y0, mats);
            }

            // 2F, 3F, 4F, RF 참 슬래브 + 방화문(EmergencyStairFloorDoor) + 표지판 + 비상등
            int doorCount = 0;
            for (int floorIndex = 2; floorIndex <= 5; floorIndex++)
            {
                float y = (floorIndex - 1) * FloorHeight;
                string tag = GetFloorTag(floorIndex);
                FacilityFloor targetFloor = IndexToFloor(floorIndex);
                bool isRooftop = floorIndex == 5;

                // 서측 메인 참 (Z 전체 폭 3.76m로 남/북 동선 완전 연결)
                GameObject landing = CreateBox(
                    root,
                    $"Landing_Main_{tag}",
                    new Vector3(10.925f, y - 0.11f, 15.58f),
                    new Vector3(1.25f, 0.22f, 3.76f),
                    mats.Landing,
                    true,
                    true);
                AttachSurfaceTag(landing, SurfaceAudioTag.SurfaceKind.Concrete);

                // 참 중앙 개구부 가드레일 (X=11.52, 남/북 계단 사이 틈새 보호)
                CreateRailPost(root, $"Landing_GuardPost_{tag}_S", new Vector3(11.52f, y + 0.50f, 15.39f), 1.00f, mats.Rail);
                CreateRailPost(root, $"Landing_GuardPost_{tag}_N", new Vector3(11.52f, y + 0.50f, 15.78f), 1.00f, mats.Rail);
                CreateBox(root, $"Landing_GuardTop_{tag}", new Vector3(11.52f, y + 0.98f, 15.585f), new Vector3(0.055f, 0.055f, 0.44f), mats.Rail, true, false);

                // 방화문 (서측 벽 X=10.355, 북측 참 앞 Z=16.57, 문 정면이 +X 계단실 내부를 향함)
                CreateTransferFireDoor(
                    root,
                    targetFloor,
                    tag,
                    isRooftop,
                    new Vector3(10.355f, y, 16.57f),
                    facingPositiveX: true,
                    mats);
                doorCount++;

                CreateEmergencyStairLight(root, $"Emergency_Stair_Ambient_Level_{tag}", new Vector3(12.35f, y + 2.75f, 15.58f));
            }

            // 기존 참조 호환 마커(Upper_Stair_Exit_Interact)를 최상단 RF 문 앞으로 갱신
            GameObject exitMarker = new GameObject("Upper_Stair_Exit_Interact");
            exitMarker.transform.SetParent(root, false);
            exitMarker.transform.localPosition = new Vector3(10.45f, 4 * FloorHeight + 1.25f, 16.57f);

            int bound = WaveP1_1SceneTools.BindFloorMarkerRegistry(scene, FacilityFloor.Lobby1F);
            int dynFix = WaveP1_1SceneTools.SanitizeDynamicOcclusionObjects(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool baked = StaticOcclusionCulling.Compute();
            EditorSceneManager.SaveScene(scene);

            report.AppendLine($"[1F Entrance_Lobby] 5-level stairwell built (Doors={doorCount}, Markers={bound}, DynOcc={dynFix}, OcclusionBaked={baked})");
        }

        private static void BuildLobby1FFlightModule(Transform root, int fromFloorIndex, float y0, StairMaterials mats)
        {
            string tag = $"{GetFloorTag(fromFloorIndex)}To{GetFloorTag(fromFloorIndex + 1)}";
            GameObject group = new GameObject($"Stair_Module_{tag}");
            group.transform.SetParent(root, false);

            // 동측 중간 참 (y0 + 2.10)
            GameObject halfLanding = CreateBox(
                group.transform,
                $"Landing_Half_{tag}",
                new Vector3(14.835f, y0 + HalfRise - 0.11f, 15.58f),
                new Vector3(1.05f, 0.22f, 3.76f),
                mats.Landing,
                true,
                true);
            AttachSurfaceTag(halfLanding, SurfaceAudioTag.SurfaceKind.Concrete);

            // 하단 계단 (남측 Z=14.60, 서 X=11.55 -> 동 X=14.31, y0 -> y0+2.10)
            BuildStraightFlight(
                group.transform,
                $"Flight_Lower_{tag}",
                new Vector3(11.55f, y0, 14.60f),
                new Vector3(14.31f, y0 + HalfRise, 14.60f),
                1.58f,
                innerRailOffsetZ: +0.79f,
                mats);

            // 상단 계단 (북측 Z=16.57, 동 X=14.31 -> 서 X=11.55, y0+2.10 -> y0+4.20)
            BuildStraightFlight(
                group.transform,
                $"Flight_Upper_{tag}",
                new Vector3(14.31f, y0 + HalfRise, 16.57f),
                new Vector3(11.55f, y0 + FloorHeight, 16.57f),
                1.58f,
                innerRailOffsetZ: -0.79f,
                mats);
        }

        #endregion

        #region 2F / 3F / 4F (West Vertical Core Stairwell Shaft)

        private static void RebuildUpperFloor(
            string scenePath,
            FacilityFloor floor,
            string stairRootName,
            int currentFloorIndex,
            StairMaterials fallback,
            StringBuilder report)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            GameObject stairRootObj = FindInScene(scene, stairRootName);
            if (stairRootObj == null)
            {
                throw new InvalidOperationException($"{scenePath} missing {stairRootName}");
            }
            Transform root = stairRootObj.transform;

            // 수직 코어 직하에 남아 있던 구형 상층 이전 문/외벽/크로스오버 정리
            if (root.parent != null)
            {
                CleanupLegacyVerticalCoreSiblings(root.parent);
            }

            StairMaterials mats = ExtractExistingMaterials(root, fallback);

            // 보존 대상: 현재 층 출입구 방화문(Emergency_Fire_Door_Hinge) 및 동측 출입구 문틀/기둥/헤더
            HashSet<string> preserveNames = new HashSet<string>(StringComparer.Ordinal)
            {
                "Emergency_Fire_Door_Hinge",
                "Fire_Door_Jamb",
                "Fire_Door_Header",
                "Fire_Door_Threshold",
                "Stair_East_South_Pier",
                "Stair_East_North_Pier",
                "Stair_East_Header"
            };
            DestroyUnpreservedChildren(root, preserveNames);

            // 2F/3F/4F 로컬 샤프트 범위:
            // West Wall X=-14.869553 (내면 -14.77), East Wall X=-9.864553 (내면 -9.965)
            // South Wall Z=0.0 (내면 0.10), North Wall Z=4.204747 (내면 4.105)
            // Half Landing(서): X=-14.344553, width=1.05 -> [-14.87 .. -13.82]
            // Main Landing(동): X=-10.434553, width=1.25 -> [-11.06 .. -9.81]
            // Flights run X: -11.06 <-> -13.82 (run = 2.76m), Z_north=3.304747, Z_south=1.334747
            float minFloorY = (1 - currentFloorIndex) * FloorHeight;
            float maxFloorY = (5 - currentFloorIndex) * FloorHeight;
            float shaftBottomY = minFloorY - 0.35f;
            float shaftTopY = maxFloorY + 3.30f;
            float shaftHeight = shaftTopY - shaftBottomY;
            float shaftMidY = shaftBottomY + shaftHeight * 0.5f;

            // 외벽 3면(서·남·북), 바닥, 천장
            CreateBox(root, "Stair_West_Wall", new Vector3(-14.869553f, shaftMidY, 2.1023736f), new Vector3(0.20f, shaftHeight, 4.204747f), mats.Wall, true, true);
            CreateBox(root, "Stair_South_Wall", new Vector3(-12.339553f, shaftMidY, 0.0f), new Vector3(5.06f, shaftHeight, 0.20f), mats.Wall, true, true);
            CreateBox(root, "Stair_North_Wall", new Vector3(-12.339553f, shaftMidY, 4.204747f), new Vector3(5.06f, shaftHeight, 0.20f), mats.Wall, true, true);
            CreateBox(root, "Stairwell_Bottom", new Vector3(-12.339553f, shaftBottomY - 0.11f, 2.1023736f), new Vector3(5.06f, 0.22f, 4.204747f), mats.Landing, true, true);
            CreateBox(root, "Stairwell_Ceiling", new Vector3(-12.339553f, shaftTopY + 0.11f, 2.1023736f), new Vector3(5.06f, 0.22f, 4.204747f), mats.Wall, true, true);

            // 동측 벽: 현재 층 출입구 구간(Y=0.0 ~ 3.0)은 기존 기둥/헤더 유지, 그 아래와 위를 빈틈없이 밀폐
            if (shaftBottomY < -0.01f)
            {
                float belowH = 0.0f - shaftBottomY;
                CreateBox(root, "Stair_East_Below_Landing", new Vector3(-9.864553f, shaftBottomY + belowH * 0.5f, 2.1023736f), new Vector3(0.20f, belowH, 4.204747f), mats.Wall, true, true);
            }
            if (shaftTopY > 3.01f)
            {
                float aboveH = shaftTopY - 3.0f;
                CreateBox(root, "Stair_East_Above_Landing", new Vector3(-9.864553f, 3.0f + aboveH * 0.5f, 2.1023736f), new Vector3(0.20f, aboveH, 4.204747f), mats.Wall, true, true);
            }

            // 4개 층간 계단 모듈(1F->2F, 2F->3F, 3F->4F, 4F->RF)
            for (int level = 1; level <= 4; level++)
            {
                float y0 = (level - currentFloorIndex) * FloorHeight;
                BuildUpperFloorFlightModule(root, level, y0, mats);
            }

            // 5개 층 메인 참(1F..RF) + 비현재층 방화문 4개 + 전 층 표지판/비상등
            int doorCount = 0;
            for (int floorIndex = 1; floorIndex <= 5; floorIndex++)
            {
                float y = (floorIndex - currentFloorIndex) * FloorHeight;
                string tag = GetFloorTag(floorIndex);
                FacilityFloor targetFloor = IndexToFloor(floorIndex);
                bool isCurrent = floorIndex == currentFloorIndex;
                bool isRooftop = floorIndex == 5;

                // 동측 메인 참 (Z 전체 폭 4.205m로 남/북 동선 완전 연결)
                GameObject landing = CreateBox(
                    root,
                    $"Landing_Main_{tag}",
                    new Vector3(-10.434553f, y - 0.11f, 2.1023736f),
                    new Vector3(1.25f, 0.22f, 4.204747f),
                    mats.Landing,
                    true,
                    true);
                AttachSurfaceTag(landing, SurfaceAudioTag.SurfaceKind.Concrete);

                // 참 중앙 개구부 가드레일 (X=-11.03, Z=2.125..2.515 틈새 보호)
                CreateRailPost(root, $"Landing_GuardPost_{tag}_S", new Vector3(-11.03f, y + 0.50f, 2.125f), 1.00f, mats.Rail);
                CreateRailPost(root, $"Landing_GuardPost_{tag}_N", new Vector3(-11.03f, y + 0.50f, 2.515f), 1.00f, mats.Rail);
                CreateBox(root, $"Landing_GuardTop_{tag}", new Vector3(-11.03f, y + 0.98f, 2.320f), new Vector3(0.055f, 0.055f, 0.44f), mats.Rail, true, false);

                if (isCurrent)
                {
                    // 현재 층 출입구 상단에 층 표지판 배치 (계단실 안쪽 -X 방향을 향함)
                    CreateFloorPlaque(root, $"Stair_FloorSign_{tag}", new Vector3(-9.98f, y + 2.52f, 1.334747f), Quaternion.Euler(0.0f, 90.0f, 0.0f), tag, mats.SignBoard);
                }
                else
                {
                    // 타 층 이동 방화문 (동측 벽 X=-9.995, Z=1.334747, 문 정면이 -X 계단실 내부를 향함)
                    CreateTransferFireDoor(
                        root,
                        targetFloor,
                        tag,
                        isRooftop,
                        new Vector3(-9.995f, y, 1.334747f),
                        facingPositiveX: false,
                        mats);
                    doorCount++;
                }

                CreateEmergencyStairLight(root, $"Stairwell_Emergency_Light_{tag}", new Vector3(-12.35f, y + 2.75f, 2.10f));
            }

            // 기존 테스트가 참조하는 Upper_Emergency_Stair_Exit 마커 유지 (최상단 RF 참 앞 배치)
            GameObject upperExitMarker = FindInScene(scene, "Upper_Emergency_Stair_Exit");
            if (upperExitMarker != null)
            {
                Vector3 rfWorldPos = root.TransformPoint(new Vector3(-10.35f, maxFloorY + 1.25f, 1.334747f));
                upperExitMarker.transform.position = rfWorldPos;
            }

            int bound = WaveP1_1SceneTools.BindFloorMarkerRegistry(scene, floor);
            int dynFix = WaveP1_1SceneTools.SanitizeDynamicOcclusionObjects(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool baked = StaticOcclusionCulling.Compute();
            EditorSceneManager.SaveScene(scene);

            report.AppendLine($"[{GetFloorTag(currentFloorIndex)} {Path.GetFileNameWithoutExtension(scenePath)}] 5-level stairwell built (Doors={doorCount}, Markers={bound}, DynOcc={dynFix}, OcclusionBaked={baked})");
        }

        private static void BuildUpperFloorFlightModule(Transform root, int fromFloorIndex, float y0, StairMaterials mats)
        {
            string tag = $"{GetFloorTag(fromFloorIndex)}To{GetFloorTag(fromFloorIndex + 1)}";
            GameObject group = new GameObject($"Stair_Module_{tag}");
            group.transform.SetParent(root, false);

            // 서측 중간 참 (y0 + 2.10)
            GameObject halfLanding = CreateBox(
                group.transform,
                $"Landing_Half_{tag}",
                new Vector3(-14.344553f, y0 + HalfRise - 0.11f, 2.1023736f),
                new Vector3(1.05f, 0.22f, 4.204747f),
                mats.Landing,
                true,
                true);
            AttachSurfaceTag(halfLanding, SurfaceAudioTag.SurfaceKind.Concrete);

            // 하단 계단 (북측 Z=3.304747, 동 X=-11.06 -> 서 X=-13.82, y0 -> y0+2.10)
            BuildStraightFlight(
                group.transform,
                $"Flight_Lower_{tag}",
                new Vector3(-11.06f, y0, 3.304747f),
                new Vector3(-13.82f, y0 + HalfRise, 3.304747f),
                1.58f,
                innerRailOffsetZ: -0.79f,
                mats);

            // 상단 계단 (남측 Z=1.334747, 서 X=-13.82 -> 동 X=-11.06, y0+2.10 -> y0+4.20)
            BuildStraightFlight(
                group.transform,
                $"Flight_Upper_{tag}",
                new Vector3(-13.82f, y0 + HalfRise, 1.334747f),
                new Vector3(-11.06f, y0 + FloorHeight, 1.334747f),
                1.58f,
                innerRailOffsetZ: +0.79f,
                mats);
        }

        private static void CleanupLegacyVerticalCoreSiblings(Transform verticalCore)
        {
            string[] legacyPrefixes =
            {
                "Upper_Stair_Transfer_Fire_Door",
                "Upper_Stair_Transfer_Pushbar",
                "Stair_East_Upper_Wall",
                "Stair_Floor_Landing_Crossover"
            };

            List<GameObject> toDestroy = new List<GameObject>();
            for (int i = 0; i < verticalCore.childCount; i++)
            {
                Transform child = verticalCore.GetChild(i);
                for (int p = 0; p < legacyPrefixes.Length; p++)
                {
                    if (child.name.StartsWith(legacyPrefixes[p], StringComparison.Ordinal))
                    {
                        toDestroy.Add(child.gameObject);
                        break;
                    }
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(toDestroy[i]);
            }
        }

        #endregion

        #region Rooftop_Helipad Descent Door (RF -> 4F)

        private static void RebuildRooftopDescentDoor(StringBuilder report)
        {
            const string scenePath = "Assets/_Project/Scenes/Rooftop_Helipad.unity";
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            GameObject fireDoor = FindInScene(scene, "Stairwell_FireDoor");
            if (fireDoor == null)
            {
                throw new InvalidOperationException("Rooftop_Helipad.unity missing Stairwell_FireDoor");
            }

            BoxCollider col = fireDoor.GetComponent<BoxCollider>();
            if (col == null)
            {
                col = fireDoor.AddComponent<BoxCollider>();
            }
            col.isTrigger = false;

            Transform existingLed = fireDoor.transform.Find("Runtime_StairDoor_LED_4F");
            Light ledLight;
            if (existingLed != null)
            {
                ledLight = existingLed.GetComponent<Light>() ?? existingLed.gameObject.AddComponent<Light>();
            }
            else
            {
                GameObject ledObj = new GameObject("Runtime_StairDoor_LED_4F");
                ledObj.transform.SetParent(fireDoor.transform, false);
                ledObj.transform.localPosition = new Vector3(0.42f, 0.95f, 0.85f);
                ledLight = ledObj.AddComponent<Light>();
            }
            ledLight.type = LightType.Point;
            ledLight.range = 1.8f;
            ledLight.color = new Color(0.15f, 1.0f, 0.35f);
            ledLight.intensity = 1.25f;
            ledLight.shadows = LightShadows.None;

            EmergencyStairFloorDoor doorComp = fireDoor.GetComponent<EmergencyStairFloorDoor>();
            if (doorComp == null)
            {
                doorComp = fireDoor.AddComponent<EmergencyStairFloorDoor>();
            }
            SerializeDoorFields(doorComp, FacilityFloor.PatientWard4F, false, ledLight);

            int bound = WaveP1_1SceneTools.BindFloorMarkerRegistry(scene, FacilityFloor.RooftopHelipad);
            int dynFix = WaveP1_1SceneTools.SanitizeDynamicOcclusionObjects(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            report.AppendLine($"[RF Rooftop_Helipad] Bound EmergencyStairFloorDoor (RF->4F) on Stairwell_FireDoor (Markers={bound}, DynOcc={dynFix})");
        }

        #endregion

        #region Shared Geometry & Door Builders

        private static void BuildStraightFlight(
            Transform parent,
            string flightName,
            Vector3 startCenter,
            Vector3 endCenter,
            float width,
            float innerRailOffsetZ,
            StairMaterials mats)
        {
            GameObject flightObj = new GameObject(flightName);
            flightObj.transform.SetParent(parent, false);

            Vector3 delta = endCenter - startCenter;
            float run = Mathf.Abs(delta.x);
            float rise = delta.y;
            float length = Mathf.Sqrt(run * run + rise * rise);
            float dirX = Mathf.Sign(delta.x);

            // 1. 매끄러운 이동용 투명 경사로 BoxCollider (CharacterController stepOffset 안정 통과)
            GameObject rampObj = new GameObject($"{flightName}_Walk_Ramp");
            rampObj.transform.SetParent(flightObj.transform, false);
            Vector3 mid = (startCenter + endCenter) * 0.5f;
            // 경사로 상면이 계단 디딤판 선단 라인과 일치하도록 두께(0.14m) 절반만큼 하향 보정
            rampObj.transform.localPosition = new Vector3(mid.x, mid.y - 0.06f, mid.z);
            Vector3 slopeForward = delta.normalized;
            rampObj.transform.localRotation = Quaternion.LookRotation(slopeForward, Vector3.up);
            BoxCollider rampCol = rampObj.AddComponent<BoxCollider>();
            rampCol.size = new Vector3(width, 0.14f, length + 0.12f);
            AttachSurfaceTag(rampObj, SurfaceAudioTag.SurfaceKind.Concrete);

            // 2. 시각적 계단 디딤판(Collider 없음 -> 경사로와 물리 충돌 중복 방지)
            float stepRun = run / StepsPerFlight;
            float stepRise = rise / StepsPerFlight;
            for (int s = 0; s < StepsPerFlight; s++)
            {
                float frac = (s + 0.5f) / StepsPerFlight;
                float sx = Mathf.Lerp(startCenter.x, endCenter.x, frac);
                float topY = startCenter.y + (s + 1) * stepRise;
                float thickness = stepRise + 0.08f;
                CreateBox(
                    flightObj.transform,
                    $"Tread_{s:00}",
                    new Vector3(sx, topY - thickness * 0.5f, startCenter.z),
                    new Vector3(stepRun + 0.025f, thickness, width),
                    mats.Tread,
                    withCollider: false,
                    staticOccluder: true);
            }

            // 3. 계단 하부 경사 슬래브 (아래에서 올려다볼 때 속이 비어 보이지 않도록)
            GameObject soffit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            soffit.name = $"{flightName}_Soffit";
            soffit.transform.SetParent(flightObj.transform, false);
            soffit.transform.localPosition = new Vector3(mid.x, mid.y - 0.14f, mid.z);
            soffit.transform.localRotation = Quaternion.LookRotation(slopeForward, Vector3.up);
            soffit.transform.localScale = new Vector3(width - 0.02f, 0.16f, length + 0.08f);
            if (soffit.TryGetComponent<Collider>(out Collider soffitCol)) UnityEngine.Object.DestroyImmediate(soffitCol);
            if (soffit.TryGetComponent<Renderer>(out Renderer soffitRend)) soffitRend.sharedMaterial = mats.Landing;
            GameObjectUtility.SetStaticEditorFlags(soffit, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);

            // 4. 중앙 틈새 추락 방지용 내측 난간 (기둥 3개 + 상단/중단 사선 난간대)
            float railZ = startCenter.z + innerRailOffsetZ;
            CreateRailPost(flightObj.transform, $"{flightName}_Post_Start", new Vector3(startCenter.x + dirX * 0.08f, startCenter.y + 0.50f, railZ), 1.00f, mats.Rail);
            CreateRailPost(flightObj.transform, $"{flightName}_Post_Mid", new Vector3(mid.x, mid.y + 0.50f, railZ), 1.00f, mats.Rail);
            CreateRailPost(flightObj.transform, $"{flightName}_Post_End", new Vector3(endCenter.x - dirX * 0.08f, endCenter.y + 0.50f, railZ), 1.00f, mats.Rail);

            CreateAngledRail(flightObj.transform, $"{flightName}_TopRail", new Vector3(startCenter.x, startCenter.y + 0.98f, railZ), new Vector3(endCenter.x, endCenter.y + 0.98f, railZ), 0.055f, mats.Rail, withCollider: true);
            CreateAngledRail(flightObj.transform, $"{flightName}_MidRail", new Vector3(startCenter.x, startCenter.y + 0.52f, railZ), new Vector3(endCenter.x, endCenter.y + 0.52f, railZ), 0.040f, mats.Rail, withCollider: true);
        }

        private static void CreateTransferFireDoor(
            Transform parent,
            FacilityFloor targetFloor,
            string floorTag,
            bool requiresRooftopKey,
            Vector3 floorAnchorPos,
            bool facingPositiveX,
            StairMaterials mats)
        {
            float inwardSign = facingPositiveX ? 1.0f : -1.0f;

            GameObject doorRoot = new GameObject($"Stair_FloorDoor_{floorTag}");
            doorRoot.transform.SetParent(parent, false);
            doorRoot.transform.localPosition = floorAnchorPos;

            // 프레임 (좌/우 잼 + 상단 헤더)
            CreateBox(doorRoot.transform, "Frame_Left", new Vector3(0.0f, 1.15f, -0.76f), new Vector3(0.14f, 2.30f, 0.08f), mats.DoorFrame, false, false);
            CreateBox(doorRoot.transform, "Frame_Right", new Vector3(0.0f, 1.15f, 0.76f), new Vector3(0.14f, 2.30f, 0.08f), mats.DoorFrame, false, false);
            CreateBox(doorRoot.transform, "Frame_Header", new Vector3(0.0f, 2.28f, 0.0f), new Vector3(0.14f, 0.09f, 1.60f), mats.DoorFrame, false, false);

            // 방화문 본체 (시각 메시; 상호작용 BoxCollider는 루트에 정확히 맞춤)
            CreateBox(doorRoot.transform, "Door_Leaf", new Vector3(0.0f, 1.12f, 0.0f), new Vector3(0.085f, 2.24f, 1.44f), mats.DoorLeaf, false, false);

            // 패닉 푸시바 (계단실 안쪽으로 돌출)
            CreateBox(doorRoot.transform, "Pushbar", new Vector3(inwardSign * 0.075f, 1.04f, 0.0f), new Vector3(0.055f, 0.05f, 1.04f), mats.Hardware, false, false);

            // 층 표지판 (문 상단 헤더 위, 계단실 안쪽을 향함)
            Quaternion signRot = facingPositiveX ? Quaternion.Euler(0.0f, -90.0f, 0.0f) : Quaternion.Euler(0.0f, 90.0f, 0.0f);
            CreateFloorPlaque(doorRoot.transform, $"FloorSign_{floorTag}", new Vector3(inwardSign * 0.07f, 2.54f, 0.0f), signRot, floorTag, mats.SignBoard);

            // 상태 표시 LED (이름을 Runtime_으로 시작시켜 정전 조명 제어에서 제외)
            GameObject ledObj = new GameObject($"Runtime_StairDoor_LED_{floorTag}");
            ledObj.transform.SetParent(doorRoot.transform, false);
            ledObj.transform.localPosition = new Vector3(inwardSign * 0.16f, 2.16f, 0.56f);
            Light ledLight = ledObj.AddComponent<Light>();
            ledLight.type = LightType.Point;
            ledLight.range = 1.65f;
            ledLight.color = requiresRooftopKey ? new Color(1.0f, 0.16f, 0.12f) : new Color(0.15f, 1.0f, 0.35f);
            ledLight.intensity = 1.25f;
            ledLight.shadows = LightShadows.None;

            // 루트에 정확한 방화문 크기의 BoxCollider + EmergencyStairFloorDoor 부착
            BoxCollider doorCol = doorRoot.AddComponent<BoxCollider>();
            doorCol.center = new Vector3(0.0f, 1.12f, 0.0f);
            doorCol.size = new Vector3(0.18f, 2.24f, 1.48f);
            doorCol.isTrigger = false;

            EmergencyStairFloorDoor doorComp = doorRoot.AddComponent<EmergencyStairFloorDoor>();
            SerializeDoorFields(doorComp, targetFloor, requiresRooftopKey, ledLight);
        }

        private static void SerializeDoorFields(EmergencyStairFloorDoor doorComp, FacilityFloor targetFloor, bool requiresRooftopKey, Light statusLed)
        {
            SerializedObject so = new SerializedObject(doorComp);
            so.FindProperty("targetFloor").enumValueIndex = (int)targetFloor;
            so.FindProperty("requiresRooftopKey").boolValue = requiresRooftopKey;
            so.FindProperty("statusLed").objectReferenceValue = statusLed;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(doorComp);
        }

        [MenuItem("Scotoma/Map/Migrate World Signs To Depth-Tested TMP", priority = 63)]
        public static void MigrateAllLegacyWorldTextToDepthTestedTMP()
        {
            TMP_FontAsset sdfFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(WorldSignTmpFontAssetPath);
            if (sdfFont == null)
            {
                throw new InvalidOperationException($"Missing TMP SDF font asset at {WorldSignTmpFontAssetPath}");
            }

            string[] targetScenes =
            {
                "Assets/_Project/Scenes/Entrance_Lobby.unity",
                "Assets/_Project/Scenes/Floor2_ResearchLab.unity",
                "Assets/_Project/Scenes/Floor3_ExperimentLab.unity",
                "Assets/_Project/Scenes/Floor4_PatientWard.unity"
            };

            StringBuilder report = new StringBuilder();
            report.AppendLine("=== SCOTOMA World TextMesh -> Depth-Tested TMP Migration ===");
            int totalConverted = 0;

            for (int s = 0; s < targetScenes.Length; s++)
            {
                string scenePath = targetScenes[s];
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                TextMesh[] legacyMeshes = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                int sceneConverted = 0;

                for (int i = 0; i < legacyMeshes.Length; i++)
                {
                    TextMesh tm = legacyMeshes[i];
                    if (tm == null || tm.gameObject.scene != scene) continue;

                    MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                    // LobbyWorldTextBaker 등으로 이미 MeshRenderer가 비활성화되고 Depth_Tested_Lettering으로 대체된 항목은 보존
                    if (mr != null && !mr.enabled && tm.transform.Find("Depth_Tested_Lettering") != null)
                    {
                        continue;
                    }

                    ConvertLegacyTextMeshToDepthTestedTMP(tm, sdfFont);
                    sceneConverted++;
                }

                if (sceneConverted > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }

                totalConverted += sceneConverted;
                report.AppendLine($"[{Path.GetFileNameWithoutExtension(scenePath)}] Converted={sceneConverted}");
            }

            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity", OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            report.AppendLine($"Total legacy TextMesh converted to depth-tested TMP: {totalConverted}");
            Debug.Log(report.ToString());
        }

        private static void ConvertLegacyTextMeshToDepthTestedTMP(TextMesh legacy, TMP_FontAsset sdfFont)
        {
            GameObject go = legacy.gameObject;
            string text = legacy.text ?? string.Empty;
            Color color = legacy.color;
            FontStyle legacyStyle = legacy.fontStyle;
            TextAnchor anchor = legacy.anchor;
            TextAlignment alignment = legacy.alignment;
            float charSize = legacy.characterSize > 0.0f ? legacy.characterSize : 0.045f;
            int legacyFontSize = legacy.fontSize > 0 ? legacy.fontSize : 32;
            float lineSpacing = legacy.lineSpacing;

            MeshRenderer oldMr = go.GetComponent<MeshRenderer>();
            Bounds origLocalBounds = oldMr != null ? oldMr.localBounds : default;
            bool hasValidBounds = origLocalBounds.size.y > 0.005f;
            bool isFloorSignPlaque = go.transform.parent != null &&
                                     go.transform.parent.name.IndexOf("FloorSign", StringComparison.OrdinalIgnoreCase) >= 0;

            UnityEngine.Object.DestroyImmediate(legacy);
            if (oldMr != null)
            {
                UnityEngine.Object.DestroyImmediate(oldMr);
            }

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.font = sdfFont;
            tmp.text = text;
            tmp.color = color;
            tmp.fontStyle = ConvertFontStyle(legacyStyle);
            tmp.alignment = ConvertAlignment(anchor, alignment);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.extraPadding = false;
            tmp.lineSpacing = (lineSpacing - 1.0f) * 20.0f;

            RectTransform rt = tmp.rectTransform;
            rt.pivot = ConvertPivot(anchor);

            if (isFloorSignPlaque)
            {
                rt.sizeDelta = new Vector2(0.58f, 0.24f);
                tmp.fontSize = 1.65f;
                tmp.alignment = TextAlignmentOptions.Center;
                rt.pivot = new Vector2(0.5f, 0.5f);
            }
            else
            {
                // 레거시 TextMesh의 초기 추정 크기 설정 후 실제 렌더 바운드 비율로 1단계 정밀 보정
                float estWorldHeight = charSize * (legacyFontSize / 12.0f);
                tmp.fontSize = Mathf.Clamp(estWorldHeight * 10.0f, 0.35f, 12.0f);
                rt.sizeDelta = new Vector2(
                    Mathf.Max(hasValidBounds ? origLocalBounds.size.x * 1.2f : 0.6f, 0.25f),
                    Mathf.Max(hasValidBounds ? origLocalBounds.size.y * 1.2f : 0.25f, 0.12f));
                tmp.ForceMeshUpdate(true);

                if (hasValidBounds && tmp.textBounds.size.y > 0.005f)
                {
                    float ratio = origLocalBounds.size.y / tmp.textBounds.size.y;
                    tmp.fontSize = Mathf.Clamp(tmp.fontSize * ratio, 0.25f, 14.0f);
                }
            }

            tmp.ForceMeshUpdate(true);

            MeshRenderer tmpMr = go.GetComponent<MeshRenderer>();
            if (tmpMr != null)
            {
                tmpMr.shadowCastingMode = ShadowCastingMode.Off;
                tmpMr.receiveShadows = false;
                tmpMr.allowOcclusionWhenDynamic = false;
            }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
            EditorUtility.SetDirty(go);
        }

        private static FontStyles ConvertFontStyle(FontStyle style)
        {
            switch (style)
            {
                case FontStyle.Bold: return FontStyles.Bold;
                case FontStyle.Italic: return FontStyles.Italic;
                case FontStyle.BoldAndItalic: return FontStyles.Bold | FontStyles.Italic;
                default: return FontStyles.Normal;
            }
        }

        private static TextAlignmentOptions ConvertAlignment(TextAnchor anchor, TextAlignment alignment)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default:
                    if (alignment == TextAlignment.Left) return TextAlignmentOptions.MidlineLeft;
                    if (alignment == TextAlignment.Right) return TextAlignmentOptions.MidlineRight;
                    return TextAlignmentOptions.Center;
            }
        }

        private static Vector2 ConvertPivot(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return new Vector2(0.0f, 1.0f);
                case TextAnchor.UpperCenter: return new Vector2(0.5f, 1.0f);
                case TextAnchor.UpperRight: return new Vector2(1.0f, 1.0f);
                case TextAnchor.MiddleLeft: return new Vector2(0.0f, 0.5f);
                case TextAnchor.MiddleRight: return new Vector2(1.0f, 0.5f);
                case TextAnchor.LowerLeft: return new Vector2(0.0f, 0.0f);
                case TextAnchor.LowerCenter: return new Vector2(0.5f, 0.0f);
                case TextAnchor.LowerRight: return new Vector2(1.0f, 0.0f);
                default: return new Vector2(0.5f, 0.5f);
            }
        }

        private static void CreateFloorPlaque(Transform parent, string name, Vector3 localPos, Quaternion localRot, string text, Material boardMat)
        {
            GameObject plaque = new GameObject(name);
            plaque.transform.SetParent(parent, false);
            plaque.transform.localPosition = localPos;
            plaque.transform.localRotation = localRot;

            CreateBox(plaque.transform, "Board", Vector3.zero, new Vector3(0.62f, 0.28f, 0.025f), boardMat, false, false);

            GameObject labelObj = new GameObject("Text");
            labelObj.transform.SetParent(plaque.transform, false);
            labelObj.transform.localPosition = new Vector3(0.0f, 0.0f, -0.016f);
            labelObj.transform.localRotation = Quaternion.identity;

            TMP_FontAsset sdfFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(WorldSignTmpFontAssetPath);
            TextMeshPro tmp = labelObj.AddComponent<TextMeshPro>();
            if (sdfFont != null) tmp.font = sdfFont;
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 1.65f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.92f, 0.94f, 0.90f, 1.0f);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.rectTransform.sizeDelta = new Vector2(0.58f, 0.24f);
            tmp.ForceMeshUpdate(true);

            MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.allowOcclusionWhenDynamic = false;
            }
            GameObjectUtility.SetStaticEditorFlags(labelObj, StaticEditorFlags.OccludeeStatic);
        }

        private static void CreateEmergencyStairLight(Transform parent, string name, Vector3 localPos)
        {
            GameObject lightObj = new GameObject(name);
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.localPosition = localPos;
            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.96f, 0.86f, 0.72f);
            l.intensity = 1.65f;
            l.range = 8.5f;
            l.shadows = LightShadows.None;
        }

        private static void CreateRailPost(Transform parent, string name, Vector3 localPos, float height, Material mat)
        {
            CreateBox(parent, name, localPos, new Vector3(0.055f, height, 0.055f), mat, withCollider: true, staticOccluder: false);
        }

        private static void CreateAngledRail(Transform parent, string name, Vector3 a, Vector3 b, float thickness, Material mat, bool withCollider)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
            go.transform.localScale = new Vector3(thickness, thickness, len + 0.04f);
            if (!withCollider && go.TryGetComponent<Collider>(out Collider c)) UnityEngine.Object.DestroyImmediate(c);
            if (go.TryGetComponent<Renderer>(out Renderer r))
            {
                r.sharedMaterial = mat;
                r.allowOcclusionWhenDynamic = false;
            }
        }

        private static GameObject CreateBox(
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool withCollider,
            bool staticOccluder)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!withCollider && go.TryGetComponent<Collider>(out Collider col))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }
            if (go.TryGetComponent<Renderer>(out Renderer r))
            {
                r.sharedMaterial = mat;
                if (!staticOccluder) r.allowOcclusionWhenDynamic = false;
            }
            if (staticOccluder)
            {
                GameObjectUtility.SetStaticEditorFlags(
                    go,
                    StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
            }
            return go;
        }

        private static void AttachSurfaceTag(GameObject go, SurfaceAudioTag.SurfaceKind kind)
        {
            SurfaceAudioTag tag = go.GetComponent<SurfaceAudioTag>() ?? go.AddComponent<SurfaceAudioTag>();
            SerializedObject so = new SerializedObject(tag);
            so.FindProperty("surface").enumValueIndex = (int)kind;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #region Materials & Helpers

        private static StairMaterials ExtractExistingMaterials(Transform stairRoot, StairMaterials fallback)
        {
            StairMaterials m = fallback;
            Renderer[] rends = stairRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || r.sharedMaterial == null) continue;
                string n = r.name;
                if (n.Contains("Wall") && m.Wall == fallback.Wall) m.Wall = r.sharedMaterial;
                else if (n.Contains("Landing") && m.Landing == fallback.Landing) m.Landing = r.sharedMaterial;
                else if (n.Contains("Tread") && m.Tread == fallback.Tread) m.Tread = r.sharedMaterial;
                else if (n.Contains("Rail") && m.Rail == fallback.Rail) m.Rail = r.sharedMaterial;
                else if ((n.Contains("Fire_Door_Leaf") || n.Contains("Stair_Fire_Door") || n.Contains("Transfer_Fire_Door")) && m.DoorLeaf == fallback.DoorLeaf) m.DoorLeaf = r.sharedMaterial;
                else if (n.Contains("Jamb") && m.DoorFrame == fallback.DoorFrame) m.DoorFrame = r.sharedMaterial;
                else if (n.Contains("Push") && m.Hardware == fallback.Hardware) m.Hardware = r.sharedMaterial;
            }
            return m;
        }

        private static StairMaterials EnsureFallbackMaterials()
        {
            string fullDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, StairwellMaterialsDir);
            if (!Directory.Exists(fullDir)) Directory.CreateDirectory(fullDir);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return new StairMaterials
            {
                Wall = EnsureMat($"{StairwellMaterialsDir}/M_Stair_ConcreteWall.mat", lit, new Color(0.28f, 0.29f, 0.28f, 1.0f), 0.05f, 0.22f),
                Landing = EnsureMat($"{StairwellMaterialsDir}/M_Stair_Landing.mat", lit, new Color(0.24f, 0.25f, 0.25f, 1.0f), 0.08f, 0.25f),
                Tread = EnsureMat($"{StairwellMaterialsDir}/M_Stair_Tread.mat", lit, new Color(0.22f, 0.23f, 0.24f, 1.0f), 0.12f, 0.28f),
                Rail = EnsureMat($"{StairwellMaterialsDir}/M_Stair_Rail.mat", lit, new Color(0.18f, 0.20f, 0.21f, 1.0f), 0.78f, 0.45f),
                DoorLeaf = EnsureMat($"{StairwellMaterialsDir}/M_Stair_FireDoorLeaf.mat", lit, new Color(0.22f, 0.25f, 0.27f, 1.0f), 0.55f, 0.35f),
                DoorFrame = EnsureMat($"{StairwellMaterialsDir}/M_Stair_FireDoorFrame.mat", lit, new Color(0.15f, 0.17f, 0.19f, 1.0f), 0.72f, 0.42f),
                Hardware = EnsureMat($"{StairwellMaterialsDir}/M_Stair_Hardware.mat", lit, new Color(0.62f, 0.64f, 0.66f, 1.0f), 0.88f, 0.68f),
                SignBoard = EnsureMat($"{StairwellMaterialsDir}/M_Stair_FloorSign.mat", lit, new Color(0.10f, 0.13f, 0.14f, 1.0f), 0.35f, 0.45f)
            };
        }

        private static Material EnsureMat(string assetPath, Shader shader, Color color, float metallic, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void DestroyUnpreservedChildren(Transform root, HashSet<string> preserveNames)
        {
            List<GameObject> toDestroy = new List<GameObject>(root.childCount);
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (!preserveNames.Contains(child.name))
                {
                    toDestroy.Add(child.gameObject);
                }
            }
            for (int i = 0; i < toDestroy.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(toDestroy[i]);
            }
        }

        private static GameObject FindInScene(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            Stack<Transform> stack = new Stack<Transform>(256);
            for (int i = 0; i < roots.Length; i++) stack.Push(roots[i].transform);
            while (stack.Count > 0)
            {
                Transform t = stack.Pop();
                if (string.Equals(t.name, name, StringComparison.Ordinal)) return t.gameObject;
                for (int c = 0; c < t.childCount; c++) stack.Push(t.GetChild(c));
            }
            return null;
        }

        private static string GetFloorTag(int floorIndex)
        {
            switch (floorIndex)
            {
                case 1: return "1F";
                case 2: return "2F";
                case 3: return "3F";
                case 4: return "4F";
                case 5: return "RF";
                default: return $"{floorIndex}F";
            }
        }

        private static FacilityFloor IndexToFloor(int floorIndex)
        {
            switch (floorIndex)
            {
                case 1: return FacilityFloor.Lobby1F;
                case 2: return FacilityFloor.ResearchLab2F;
                case 3: return FacilityFloor.ExperimentLab3F;
                case 4: return FacilityFloor.PatientWard4F;
                default: return FacilityFloor.RooftopHelipad;
            }
        }

        #endregion
    }
}
