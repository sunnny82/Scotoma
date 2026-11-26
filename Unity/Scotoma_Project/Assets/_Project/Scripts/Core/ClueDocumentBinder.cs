using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Scotoma.Interaction;
using Scotoma.UI;

namespace Scotoma.Core
{
    /// <summary>
    /// 원본 씬(.unity)을 수정하지 않고 각 층(1F 로비, 2F 연구실, 3F 임상 실험실, 4F 병동)에 이미 배치된
    /// 서류·바인더·기록판 소품 위치에 단서 문서(ClueDocument) 상호작용 트리거를 자동 바인딩합니다.
    /// </summary>
    public sealed class ClueDocumentBinder : MonoBehaviour
    {
        public const int TotalClueCount = 8;

        private static ClueDocumentBinder instance;
        public static ClueDocumentBinder Instance => instance;

        private readonly List<GameObject> runtimeNodes = new List<GameObject>(12);
        private readonly List<ClueDocument> boundDocuments = new List<ClueDocument>(12);
        private readonly List<Material> runtimeMaterials = new List<Material>(4);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapOnInitialLoad()
        {
            EnsureForActiveScene();
        }

        public static void EnsureForActiveScene()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (instance != null && instance.gameObject.scene == activeScene) return;

            string name = activeScene.name;
            if (name != "Entrance_Lobby" &&
                name != "Floor2_ResearchLab" &&
                name != "Map_Blockout_A" &&
                name != "Floor3_ExperimentLab" &&
                name != "Floor4_PatientWard")
            {
                return;
            }

            GameObject host = new GameObject("Runtime_ClueDocumentBinder");
            ClueDocumentBinder binder = host.AddComponent<ClueDocumentBinder>();
            binder.BindCluesForScene(name);
        }

        private void Awake()
        {
            if (instance != null && instance != this && instance.gameObject.scene == gameObject.scene)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }

            for (int i = 0; i < runtimeNodes.Count; i++)
            {
                if (runtimeNodes[i] != null)
                {
                    Destroy(runtimeNodes[i]);
                }
            }
            runtimeNodes.Clear();
            boundDocuments.Clear();

            for (int i = 0; i < runtimeMaterials.Count; i++)
            {
                if (runtimeMaterials[i] != null)
                {
                    Destroy(runtimeMaterials[i]);
                }
            }
            runtimeMaterials.Clear();
        }

        public void ResetAllBoundDocuments()
        {
            for (int i = 0; i < boundDocuments.Count; i++)
            {
                if (boundDocuments[i] != null)
                {
                    boundDocuments[i].ResetInteractable();
                }
            }
        }

        private void BindCluesForScene(string sceneName)
        {
            switch (sceneName)
            {
                case "Entrance_Lobby":
                    BindLobby1FClues();
                    break;
                case "Floor2_ResearchLab":
                    BindResearchLab2FClues(false);
                    break;
                case "Map_Blockout_A":
                    BindResearchLab2FClues(true);
                    break;
                case "Floor3_ExperimentLab":
                    BindExperimentLab3FClues();
                    break;
                case "Floor4_PatientWard":
                    BindPatientWard4FClues();
                    break;
            }
        }

        private void BindLobby1FClues()
        {
            // 1. 접수대 위 실제 노란 메모패드(office_notepads_yellow_pad): 1차 정전·지하 발전기·직원 게이트·1층 키카드 안내
            BindDocumentToProp(
                "office_notepads_yellow_pad",
                new Vector3(-0.35f, 1.12f, 6.90f),
                new ClueDocumentData
                {
                    DocumentId = "1F_Security_Blackout_Log",
                    ClassificationStamp = "INTERNAL MEMO // 1F SECURITY DESK",
                    Title = "정전 시 설비 복구 및 보안 게이트 수칙",
                    MetadataLine = "작성: 시설관리팀  |  위치: 1층 메인 로비 접수대",
                    BodyText =
                        "1. 주 전원이 차단(1차 정전)되면 중앙 직원 출입 게이트의 전자 잠금이 자동 해제된다.\n" +
                        "   서쪽 철계단을 통해 지하 1층 전기실로 내려가 비상 발전기를 가동해야 승강기가 복구된다.\n\n" +
                        "2. 주의: 노후된 지하 철계단 하부는 진동에 취약하므로 진입 후 파손 시\n" +
                        "   지하 북쪽 정비 통로 끝 사다리를 타고 천장 환풍구를 통해 로비로 복귀할 것.\n\n" +
                        "3. 전력이 복구되는 즉시 직원 출입 게이트 보안 잠금이 재가동된다.\n" +
                        "   접수대 상판의 [1층 보안 키카드]를 미리 챙겨 두어야 게이트 통과와 상위 층 승강기 호출이 가능하다.",
                    DiagramType = ClueDiagramType.None
                });

            // 2. 왼쪽 커뮤니티 공간 바인더: 2차 정전 비상 대피 프로토콜 복선
            BindDocumentToProp(
                "Community_Binder",
                new Vector3(-9.49f, 0.79f, 7.07f),
                new ClueDocumentData
                {
                    DocumentId = "1F_CodeBlack_Evacuation",
                    ClassificationStamp = "EMERGENCY PROTOCOL // CODE BLACK",
                    Title = "생물학적 이탈(Code Black) 시 건물 봉쇄 절차",
                    MetadataLine = "문서번호: SC-EM-02  |  위치: 1층 로비 서쪽 대기 구역",
                    BodyText =
                        "변이 혈청(Project SCOTOMA) 감염자나 선행 피실험체의 외부 유출을 막기 위해,\n" +
                        "1층 정문 출입 패드의 생체 스캐너가 체내 변이 감염을 감지하는 즉시 [2차 비상 봉쇄(정전)]가 발동된다.\n\n" +
                        "- 1층 정문 격리 셔터 및 모든 승강기 전원 영구 차단.\n" +
                        "- 동시에 1층 동쪽 홀에 위치한 [지상 비상계단] 방화문의 전자 잠금이 강제 해제된다.\n" +
                        "- 비감염·생존 인원은 비상계단을 따라 옥상 헬기 착륙장으로 대피할 것.\n\n" +
                        "※ 정문 격리 해제용 [관리자 마스터 패스]는 4층 병동 통제실(간호기록실)에 보관되어 있으며,\n" +
                        "   옥상 헬기장 예비 열쇠는 4층 격리실 보안 주임이 직접 관리한다.",
                    DiagramType = ClueDiagramType.None
                });

            // 3. 지하 1층 전기실 중앙 공구함 상판 위 배전 복구 지침서 (1차 정전 주분전반 5스위치 부하 밸런싱 퍼즐 단서)
            BindDocumentToSurfaceProp(
                new[] { "Electrical_Tool_Chest", "Electrical_Maintenance_Shelf", "Hub_Fuse_Worktop" },
                new Vector3(0.0f, 0.008f, 0.0f),
                new Vector3(-22.30f, -1.88f, 10.63f),
                new ClueDocumentData
                {
                    DocumentId = "B1_Electrical_Breaker_Manual",
                    ClassificationStamp = "FACILITY MAINTENANCE // B1 ELECTRICAL HUB",
                    Title = "지하 1층 비상 주분전반 복구 지침서",
                    MetadataLine = "문서번호: SC-EL-01  |  위치: 지하 1층 전기실 정비 구역",
                    BodyText =
                        "1차 정전 발생 시 중앙 기계실의 휴대용 발전기 2대는 서쪽 벽 대형 [비상 주분전반]의\n" +
                        "차단기 출력이 정격 부하에 정확히 동기화되어야 자동 기동된다.\n\n" +
                        "1. 비상 발전기 정격 허용 부하는 정확히 [60 kW]이다.\n" +
                        "   60 kW를 초과하면 과부하 보호 릴레이가 작동해 모든 차단기가 즉시 트립(초기화)된다.\n\n" +
                        "2. 건물 복구 및 상층부 이동을 위해 [SW-01 비상 조명(+15 kW)]과\n" +
                        "   [SW-03 중앙 승강기(+25 kW)] 두 필수 회로는 반드시 투입해야 한다.\n\n" +
                        "3. 남은 정격 여유분(20 kW)에 맞는 보조 회로를 조합해 정확히 60 kW를 맞출 것.\n" +
                        "   ※ 주의: 냉각수 펌프(+35 kW)는 고부하 설비이므로 비상 복구 시 함께 투입하면 과부하가 발생한다.",
                    DiagramType = ClueDiagramType.None
                },
                true);
        }

        private void BindResearchLab2FClues(bool useBlockoutFallbackCoords)
        {
            // 2F 유일 단서(중복 NC-7 약물 프로토콜은 2차 정전 3F 단서로 통합): 시야 사각지대(Scotoma) 관찰 보고서
            BindDocumentToFirstProp(
                new[] { "Clue_2F_Vision_Report", "Hall_Duty_Log", "Research_Desk_Log", "Office_Binder" },
                useBlockoutFallbackCoords,
                new Vector3(-4.85f, 1.06f, 13.31f),
                new ClueDocumentData
                {
                    DocumentId = "2F_Scotoma_Vision_Report",
                    ClassificationStamp = "CONFIDENTIAL // SUBJECT #01 ANATOMY",
                    Title = "선행 피실험체 시각 편향(Scotoma) 관찰 보고서",
                    MetadataLine = "문서번호: SC-2F-04  |  담당: 신경유전학 연구팀",
                    BodyText =
                        "강제 유전자 변이 이후 피실험체의 안구가 두개골 양옆(측두부)으로 비정상 돌출되었다.\n" +
                        "이로 인해 시신경이 극단적으로 측면에 편향되었으며, 반대로 청각 기관은 완전히 퇴화했다.\n\n" +
                        "• [위험] 좌우 측면 시야(±20° ~ ±160°): 움직임을 포착하는 즉시 고속 추격한다.\n" +
                        "• [사각지대] 정면 중앙(±20°) 및 등 뒤(>160°): 눈이 양옆으로 벌어져 코앞 정면을 보지 못한다.\n" +
                        "• [주의] 사각지대라도 1.5m 이내로 밀착하면 체온·기척을 감지해 공격한다. 발소리에는 반응하지 않는다.",
                    DiagramCaption = "[임상 도식] 붉은색: 측면 감지 구역(±20°~160°) / 청록색: 정면 맹점(±20°) / 점선: 근접 1.5m",
                    DiagramType = ClueDiagramType.ScotomaVisionDiagram
                });
        }

        private void BindExperimentLab3FClues()
        {
            // 1. 핵심 서사 단서 (2조각 복원): 강제 투약 피실험자 단계별 부작용 기록 + 3F 현장 사각지대 메모 통합
            ClueDocumentData sideEffectsDoc = new ClueDocumentData
            {
                DocumentId = "3F_Mutation_SideEffects",
                ClassificationStamp = "CLINICAL CHART // SUBJECT SYMPTOM LOG",
                Title = "강제 투약 피실험자 단계별 부작용 기록",
                MetadataLine = "피실험자: 무단 침입 기자(4F 수용)  |  위치: 3층 투약실·통제실",
                BodyText =
                    "4층 병실에서 강제 주입된 초기 변이 혈청의 시간 경과별 반응 예측:\n\n" +
                    "[1단계 — 약 10분 경과 (현재 3층 시점)]\n" +
                    "하지 근육의 급성 경직이 시작되어 도약(점프)이 완전히 불가능해진다.\n" +
                    "낮은 장애물을 넘을 수 없으므로 웅크리기(Ctrl)와 서쪽 우회 통로를 이용해야 한다.\n\n" +
                    "[2단계 — 약 20분 경과 (4층 진입 시점)]\n" +
                    "폐포 위축과 안압 상승으로 장거리 질주가 불가능해진다.\n" +
                    "2~3초 이상 뛰면 극심한 현기증과 호흡곤란으로 발이 묶이므로 짧은 질주와 엄폐를 반복해야 한다.\n\n" +
                    "※ 통제실 현장 추기: 복도 변이체는 양옆 시야가 넓고 정면 중앙(±20°)이 맹점이다. 엄폐물과 정면 축을 활용할 것.",
                DiagramType = ClueDiagramType.None
            };

            BindFragmentToProp(
                "Dosing_Subject_Record",
                new Vector3(7.35f, 0.82f, 27.10f),
                new ClueFragmentData
                {
                    FragmentId = "3F_Mutation_SideEffects#1",
                    ParentDocumentId = sideEffectsDoc.DocumentId,
                    FragmentIndex = 1,
                    TotalFragments = 2,
                    FragmentExcerpt = "[1단계 — 약 10분 경과]\n하지 근육 급성 경직으로 점프 불가. 웅크리기(Ctrl)와 서쪽 우회 통로를 활용할 것.",
                    ParentDocument = sideEffectsDoc
                });

            BindFragmentToProp(
                "Control_Log_Binder",
                new Vector3(9.65f, 0.82f, 15.95f),
                new ClueFragmentData
                {
                    FragmentId = "3F_Mutation_SideEffects#2",
                    ParentDocumentId = sideEffectsDoc.DocumentId,
                    FragmentIndex = 2,
                    TotalFragments = 2,
                    FragmentExcerpt = "[2단계 — 약 20분 경과]\n2~3초 이상 질주 시 현기증·호흡곤란 발현.\n※ 통제실 추기: 복도 변이체는 양옆 시야가 넓고 정면(±20°)이 맹점이다.",
                    ParentDocument = sideEffectsDoc
                });

            // 2. 2차 정전 전용 핵심 단서 (2조각 복원): 변이 세포 괴사 약물(NC-7) 투여 지침
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            bool isSecondBlackout = ftm != null && ftm.Progress.PowerState == FacilityPowerState.SecondBlackout_Emergency;
            if (isSecondBlackout)
            {
                ClueDocumentData nc7Doc = new ClueDocumentData
                {
                    DocumentId = "3F_Prep_NC7_Syringe",
                    ClassificationStamp = "BIO-LAB FORMULA // CODE BLACK UNLOCKED",
                    Title = "변이 세포 괴사 약물(NC-7) 비상 해제 및 투여 지침",
                    MetadataLine = "배치 코드: NC7-B04  |  위치: 3층 약물 준비실",
                    BodyText =
                        "Code Black(2차 정전) 발령 시 3층 약물 준비실의 저온 약품 보관함 전자 잠금이 비상 해제된다.\n" +
                        "보관된 고농도 [변이 세포 괴사 약물(NC-7) 주사기]는 4층 격리실 폭주 개체를 무력화할 유일한 수단이다.\n\n" +
                        "투여 절차:\n" +
                        "1. 3층 약물 준비실에서 괴사 주사기를 확보한 뒤 비상계단으로 4층 격리실에 진입한다.\n" +
                        "2. 측면 시야(±20°~160°)를 피해 괴물의 [정면 사각지대(±20°)] 일직선상으로 접근한다.\n" +
                        "3. 사거리 내 조준점 안내가 뜨면 [E] 키를 눌러 심장부에 즉시 주입한다.",
                    DiagramCaption = "[최종 대응 도식] 측면(적색) 회피 -> 정면 맹점(청록) 접근 -> [E] 즉발 주사기 처치",
                    DiagramType = ClueDiagramType.ScotomaVisionDiagram
                };

                BindFragmentToProp(
                    "Preparation_Log",
                    new Vector3(-7.35f, 0.85f, 26.87f),
                    new ClueFragmentData
                    {
                        FragmentId = "3F_Prep_NC7_Syringe#1",
                        ParentDocumentId = nc7Doc.DocumentId,
                        FragmentIndex = 1,
                        TotalFragments = 2,
                        FragmentExcerpt = "Code Black(2차 정전) 발령 시 3층 약물 준비실 저온 보관함 잠금이 비상 해제된다.\n고농도 [변이 세포 괴사 약물(NC-7) 주사기]를 확보할 것.",
                        ParentDocument = nc7Doc
                    });

                BindFragmentToProp(
                    "West_Bypass_Upper",
                    new Vector3(-6.75f, 0.85f, 19.0f),
                    new ClueFragmentData
                    {
                        FragmentId = "3F_Prep_NC7_Syringe#2",
                        ParentDocumentId = nc7Doc.DocumentId,
                        FragmentIndex = 2,
                        TotalFragments = 2,
                        FragmentExcerpt = "투여 절차: 측면 시야를 피해 4층 격리실 괴물의 [정면 사각지대(±20°)]로 파고들어 [E] 키로 심장부에 즉시 주입한다.",
                        ParentDocument = nc7Doc
                    },
                    true);
            }
        }

        private void BindPatientWard4FClues()
        {
            // 1. 4층 초입 버려진 메모 (필수 진행 단서 -> 단일 문서 즉시 열람): 1층 정문 출입증 위치 안내
            BindDocumentToProp(
                "Abandoned_Patient_Memo",
                new Vector3(1.82f, 0.83f, 17.95f),
                new ClueDocumentData
                {
                    DocumentId = "4F_MainPass_Location_Memo",
                    ClassificationStamp = "HANDWRITTEN MEMO // EVACUATION NOTE",
                    Title = "찢어진 연구원의 긴급 메모",
                    MetadataLine = "위치: 4층 중앙 병동 복도",
                    BodyText =
                        "괴물이 격리실 주변을 배회하고 있어서 중앙 복도를 곧장 통과할 수 없었다.\n" +
                        "8인실(B병실)과 서쪽 복도, 2인실(C병실)을 거쳐 북쪽 끝 [간호기록실]로 도망쳤지만\n" +
                        "숨이 차서 더 못 뛰겠다...\n\n" +
                        "보안 팀장이 흘린 [1층 정문 관리자 마스터 패스]를 간호기록실 안쪽 책상 위에 올려두었다.\n" +
                        "누구든 이걸 보면 마스터 패스를 챙겨 엘리베이터로 1층 정문 출입 패드까지 내려가라.",
                    DiagramType = ClueDiagramType.None
                });

            // 2. 핵심 서사 단서 (2조각 복원): 격리실 습격 보고 및 옥상 열쇠·2차 정전 3F 주사기 안내 (구 4F 백업 주사기 단서 통합 제거)
            ClueDocumentData isolationDoc = new ClueDocumentData
            {
                DocumentId = "4F_Isolation_RooftopKey_Chart",
                ClassificationStamp = "WARD RECORD // ISOLATION INCIDENT",
                Title = "격리실 습격 보고 및 옥상 열쇠 행방",
                MetadataLine = "문서번호: SC-4F-09  |  위치: 4층 간호기록실·간호 스테이션",
                BodyText =
                    "Code Black(2차 정전) 발령 시 정문은 봉쇄되지만, 동쪽 비상계단과 3층 약물 준비실 저온 보관함 잠금이 함께 해제된다.\n" +
                    "유일한 탈출구인 [옥상 헬기장 열쇠]를 갖고 있던 보안 주임이 중앙 동쪽 [격리실(Isolation)] 안에서 괴물에게 습격당했다.\n\n" +
                    "열쇠는 지금도 격리실 괴물의 몸에 걸려 있다.\n" +
                    "2차 정전 발동 후 비상계단으로 3층 약물 준비실에 들러 [괴사 약물 주사기]를 확보한 뒤,\n" +
                    "4층 격리실 괴물의 정면 사각지대(±20°)로 접근해 쓰러뜨리고 옥상 열쇠를 회수하라.",
                DiagramType = ClueDiagramType.None
            };

            BindFragmentToProp(
                "Open_Records",
                new Vector3(-5.55f, 0.83f, 38.14f),
                new ClueFragmentData
                {
                    FragmentId = "4F_Isolation_RooftopKey_Chart#1",
                    ParentDocumentId = isolationDoc.DocumentId,
                    FragmentIndex = 1,
                    TotalFragments = 2,
                    FragmentExcerpt = "Code Black 발령 시 정문이 봉쇄되고 비상계단이 열린다.\n[옥상 헬기장 열쇠]를 가진 보안 주임이 4층 중앙 동쪽 [격리실]에서 괴물에게 습격당했다.",
                    ParentDocument = isolationDoc
                });

            BindFragmentToProp(
                "Shift_Handover_Notes",
                new Vector3(4.48f, 0.84f, 35.38f),
                new ClueFragmentData
                {
                    FragmentId = "4F_Isolation_RooftopKey_Chart#2",
                    ParentDocumentId = isolationDoc.DocumentId,
                    FragmentIndex = 2,
                    TotalFragments = 2,
                    FragmentExcerpt = "2차 정전 시 3층 약물 준비실 저온 보관함 잠금이 해제된다.\n비상계단으로 3층에서 [괴사 약물 주사기]를 확보해 4층 괴물의 정면 사각지대(±20°)로 처치하고 옥상 열쇠를 회수하라.",
                    ParentDocument = isolationDoc
                });
        }

        private void BindFragmentToProp(string propName, Vector3 fallbackPos, ClueFragmentData fragment, bool spawnPaperVisual = false)
        {
            DocumentReaderUI reader = DocumentReaderUI.Instance;
            if (reader != null && (reader.HasReadDocument(fragment.ParentDocumentId) || reader.HasCollectedFragment(fragment.FragmentId)))
            {
                return;
            }
            GameObject existingProp = !string.IsNullOrEmpty(propName) ? FloorSceneMarkerRegistry.ResolveObject(propName) : null;
            Vector3 worldPos = existingProp != null ? existingProp.transform.position : fallbackPos;
            SpawnFragmentNodeAt(worldPos, fragment, spawnPaperVisual);
        }

        private void SpawnFragmentNodeAt(Vector3 worldPos, ClueFragmentData fragment, bool spawnPaperVisual)
        {
            GameObject node = new GameObject("Runtime_ClueFragment_" + fragment.FragmentId);
            node.transform.SetParent(transform, false);
            node.transform.position = worldPos + (spawnPaperVisual ? Vector3.zero : Vector3.up * 0.04f);
            runtimeNodes.Add(node);

            if (spawnPaperVisual)
            {
                SpawnRuntimePaperVisual(node.transform);
            }

            BoxCollider triggerBox = node.AddComponent<BoxCollider>();
            triggerBox.isTrigger = true;
            triggerBox.size = new Vector3(0.32f, 0.20f, 0.30f);

            GameObject lightObj = new GameObject("Unread_Clue_Glint");
            lightObj.transform.SetParent(node.transform, false);
            lightObj.transform.localPosition = new Vector3(0.0f, 0.14f, 0.0f);

            Light glintLight = lightObj.AddComponent<Light>();
            glintLight.type = LightType.Point;
            glintLight.color = new Color(0.95f, 0.78f, 0.42f);
            glintLight.range = 0.72f;
            glintLight.intensity = 0.48f;
            glintLight.shadows = LightShadows.None;
            glintLight.enabled = true;

            ClueDocument clue = node.AddComponent<ClueDocument>();
            clue.ConfigureFragment(fragment, glintLight);
            boundDocuments.Add(clue);
        }

        private void BindDocumentToFirstProp(string[] candidatePropNames, bool allowFallbackCoord, Vector3 fallbackPos, ClueDocumentData data)
        {
            if (HasExistingClueWithId(data.DocumentId)) return;

            GameObject foundProp = FloorSceneMarkerRegistry.ResolveFirstObject(candidatePropNames);

            if (foundProp != null)
            {
                SpawnClueNodeAt(foundProp.transform.position, data);
                return;
            }

            if (allowFallbackCoord)
            {
                SpawnClueNodeAt(fallbackPos, data);
            }
            else
            {
                Debug.Log($"[ClueDocumentBinder] 2층 단서 '{data.DocumentId}' 마커({string.Join(" / ", candidatePropNames)})를 찾지 못해 스폰을 생략했습니다. Scotoma/Scenes/Create Floor2 Gameplay Marker Stubs로 마커를 배치하세요.");
            }
        }

        private static bool HasExistingClueWithId(string documentId)
        {
            if (string.IsNullOrEmpty(documentId)) return false;
            ClueDocument[] existing = FindObjectsByType<ClueDocument>(FindObjectsInactive.Exclude);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].Data.DocumentId == documentId)
                {
                    return true;
                }
            }
            return false;
        }

        private void BindDocumentToProp(string propName, Vector3 fallbackPos, ClueDocumentData data)
        {
            if (HasExistingClueWithId(data.DocumentId)) return;
            GameObject existingProp = !string.IsNullOrEmpty(propName) ? FloorSceneMarkerRegistry.ResolveObject(propName) : null;
            Vector3 worldPos = existingProp != null ? existingProp.transform.position : fallbackPos;
            SpawnClueNodeAt(worldPos, data, false);
        }

        private void BindDocumentToSurfaceProp(
            string[] candidatePropNames,
            Vector3 topSurfaceOffset,
            Vector3 fallbackPos,
            ClueDocumentData data,
            bool spawnPaperVisual)
        {
            if (HasExistingClueWithId(data.DocumentId)) return;

            GameObject foundProp = FloorSceneMarkerRegistry.ResolveFirstObject(candidatePropNames);

            Vector3 worldPos = fallbackPos;
            if (foundProp != null)
            {
                Renderer[] propRends = foundProp.GetComponentsInChildren<Renderer>(true);
                bool hasBounds = false;
                Bounds b = new Bounds();
                for (int i = 0; i < propRends.Length; i++)
                {
                    if (propRends[i] == null) continue;
                    if (!hasBounds)
                    {
                        b = propRends[i].bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        b.Encapsulate(propRends[i].bounds);
                    }
                }

                if (hasBounds)
                {
                    float clampedOffsetX = Mathf.Clamp(topSurfaceOffset.x, -b.extents.x * 0.72f, b.extents.x * 0.72f);
                    float clampedOffsetZ = Mathf.Clamp(topSurfaceOffset.z, -b.extents.z * 0.65f, b.extents.z * 0.65f);
                    worldPos = new Vector3(b.center.x + clampedOffsetX, b.max.y + topSurfaceOffset.y, b.center.z + clampedOffsetZ);
                }
                else
                {
                    worldPos = foundProp.transform.position + topSurfaceOffset;
                }
            }

            SpawnClueNodeAt(worldPos, data, spawnPaperVisual);
        }

        private void SpawnClueNodeAt(Vector3 worldPos, ClueDocumentData data, bool spawnPaperVisual = false)
        {
            GameObject node = new GameObject("Runtime_Clue_" + data.DocumentId);
            node.transform.SetParent(transform, false);
            node.transform.position = worldPos + (spawnPaperVisual ? Vector3.zero : Vector3.up * 0.04f);
            runtimeNodes.Add(node);

            if (spawnPaperVisual)
            {
                SpawnRuntimePaperVisual(node.transform);
            }

            // 이동을 방해하지 않으면서 PlayerInteractor의 Raycast(QueryTriggerInteraction.Collide)에 정확히 잡히는 트리거 콜라이더
            BoxCollider triggerBox = node.AddComponent<BoxCollider>();
            triggerBox.isTrigger = true;
            triggerBox.size = new Vector3(0.32f, 0.20f, 0.30f);

            // 어두운 공포 복도에서 읽지 않은 단서 문서를 자연스럽게 알아볼 수 있도록 은은한 미세 광택 부여
            bool alreadyRead = DocumentReaderUI.Instance != null && DocumentReaderUI.Instance.HasReadDocument(data.DocumentId);
            GameObject lightObj = new GameObject("Unread_Clue_Glint");
            lightObj.transform.SetParent(node.transform, false);
            lightObj.transform.localPosition = new Vector3(0.0f, 0.14f, 0.0f);

            Light glintLight = lightObj.AddComponent<Light>();
            glintLight.type = LightType.Point;
            glintLight.color = new Color(1.0f, 0.90f, 0.65f);
            glintLight.range = 0.72f;
            glintLight.intensity = alreadyRead ? 0.0f : 0.45f;
            glintLight.shadows = LightShadows.None;
            glintLight.enabled = !alreadyRead;

            ClueDocument clue = node.AddComponent<ClueDocument>();
            clue.Configure(data, glintLight);
            boundDocuments.Add(clue);
        }

        private void SpawnRuntimePaperVisual(Transform parent)
        {
            Shader urpLit = ScotomaShaderRegistry.ResolveLitShader();
            if (urpLit == null) return;

            GameObject sheetObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheetObj.name = "Runtime_Manual_Sheet";
            sheetObj.transform.SetParent(parent, false);
            sheetObj.transform.localPosition = new Vector3(0.0f, 0.006f, 0.0f);
            sheetObj.transform.localRotation = Quaternion.Euler(0.0f, 12.0f, 0.0f);
            sheetObj.transform.localScale = new Vector3(0.22f, 0.008f, 0.29f);
            if (sheetObj.TryGetComponent<Collider>(out Collider sheetCol))
            {
                Destroy(sheetCol);
            }

            Material paperMat = ScotomaShaderRegistry.CreateLitMaterialInstance("Runtime_M_ClueManualPaper", true);
            paperMat.SetColor("_BaseColor", new Color(0.86f, 0.83f, 0.74f));
            paperMat.SetFloat("_Smoothness", 0.12f);
            paperMat.EnableKeyword("_EMISSION");
            paperMat.SetColor("_EmissionColor", new Color(0.08f, 0.07f, 0.05f));
            runtimeMaterials.Add(paperMat);
            if (sheetObj.TryGetComponent<Renderer>(out Renderer sheetRend))
            {
                sheetRend.sharedMaterial = paperMat;
            }

            GameObject headerBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            headerBar.name = "Runtime_Manual_HeaderStripe";
            headerBar.transform.SetParent(sheetObj.transform, false);
            headerBar.transform.localPosition = new Vector3(0.0f, 0.56f, 0.34f);
            headerBar.transform.localScale = new Vector3(0.82f, 0.18f, 0.14f);
            if (headerBar.TryGetComponent<Collider>(out Collider barCol))
            {
                Destroy(barCol);
            }

            Material stripeMat = ScotomaShaderRegistry.CreateLitMaterialInstance("Runtime_M_ClueManualStripe", false);
            stripeMat.SetColor("_BaseColor", new Color(0.76f, 0.28f, 0.14f));
            stripeMat.SetFloat("_Smoothness", 0.18f);
            runtimeMaterials.Add(stripeMat);
            if (headerBar.TryGetComponent<Renderer>(out Renderer barRend))
            {
                barRend.sharedMaterial = stripeMat;
            }
        }
    }
}
