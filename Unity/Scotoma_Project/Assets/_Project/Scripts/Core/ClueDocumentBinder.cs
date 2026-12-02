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
                    BindResearchLab2FClues();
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
            // 1. 접수대 위 실제 노란 메모패드(Reception_Notepads): 야간 당직 경비원의 1인칭 메모
            BindDocumentToFirstProp(
                new[] { "Reception_Notepads" },
                true,
                new Vector3(-0.44f, 1.115f, 6.731f),
                new ClueDocumentData
                {
                    DocumentId = "1F_Security_Blackout_Log",
                    ClassificationStamp = "SHIFT MEMO // 1F RECEPTION",
                    Title = "야간 당직자의 급한 메모",
                    MetadataLine = "작성: 야간 경비 박 주임  |  1층 로비 접수대",
                    BodyText =
                        "또 정전이다. 전기가 나가면 중앙 직원 게이트는 자동으로 풀리지만, 승강기까지 멈춰 버려서 결국 지하 발전기를 돌리러 내려갈 수밖에 없다.\n\n" +
                        "지난주에 내려갔을 때도 서쪽 철계단 아랫부분이 심하게 흔들리던데, 끝내 보수를 안 해 줬다. 만약 계단이 주저앉기라도 하면 위쪽 정비 사다리 쪽 환풍구로 기어 나올 수밖에 없을 텐데... 제발 오늘은 버텨 주길.\n\n" +
                        "그리고 내 정신 좀 봐. 전기가 다시 들어오면 게이트가 곧장 잠겨 버리니, 내 1층 출입증을 또 데스크 위에 두고 내려가지 말 것.",
                    DiagramType = ClueDiagramType.None
                });

            // 2. 왼쪽 커뮤니티 공간 바인더: 2차 봉쇄 절차 관련 1인칭 인수인계 메모
            BindDocumentToProp(
                "Community_Binder",
                new Vector3(-9.49f, 0.79f, 7.07f),
                new ClueDocumentData
                {
                    DocumentId = "1F_CodeBlack_Evacuation",
                    ClassificationStamp = "HANDOVER NOTE // CODE BLACK",
                    Title = "비상 봉쇄 관련 인수인계 메모",
                    MetadataLine = "작성: 보안팀 최 대리  |  1층 대기 구역",
                    BodyText =
                        "오늘 회의에서 들은 얘기인데, 정문 스캐너가 조금이라도 변이 반응을 잡으면 그 즉시 시설 전체 전원이 떨어지면서 2차 봉쇄가 걸린다고 한다.\n\n" +
                        "그렇게 되면 정문 셔터와 승강기는 아예 먹통이 되고, 대신 비상계단 쪽 잠금만 한꺼번에 풀린다고 했다. 다들 위로 올라가 옥상에서 구조를 기다리라는 뜻이겠지.\n\n" +
                        "솔직히 나도 불안하다. 정문 해제 권한이 있는 마스터 패스는 위층 병동 통제실 쪽에 맡겨 뒀고, 옥상 문 열쇠는 격리 구역 담당 주임이 직접 차고 다니니 무슨 일이 터져도 쉽게 빠져나갈 수 있을지 모르겠다.",
                    DiagramType = ClueDiagramType.None
                });

            // 3. 지하 1층 전기실 공구함 위 설비 기사 작업 일지
            BindDocumentToSurfaceProp(
                new[] { "Electrical_Tool_Chest", "Electrical_Maintenance_Shelf", "Hub_Fuse_Worktop" },
                new Vector3(0.0f, 0.008f, 0.0f),
                new Vector3(-22.30f, -1.88f, 10.63f),
                new ClueDocumentData
                {
                    DocumentId = "B1_Electrical_Breaker_Manual",
                    ClassificationStamp = "WORK LOG // B1 ELECTRICAL HUB",
                    Title = "설비 기사의 배전반 작업 메모",
                    MetadataLine = "작성: 시설 정비 정 기사  |  지하 1층 전기실",
                    BodyText =
                        "구형 비상 발전기라 성질이 여간 까다로운 게 아니다. 서쪽 벽 주분전반 부하를 정확히 60 kW에 맞추지 않으면 기동 자체가 안 되고, 1 kW라도 넘기면 보호 릴레이가 터지면서 차단기가 전부 내려가 버린다.\n\n" +
                        "어젯밤 시험 가동 때도 비상 조명과 중앙 승강기 계통을 빼먹었다가 위층에서 난리가 났다. 그 두 회로는 무슨 일이 있어도 꼭 물려 둬야 한다.\n\n" +
                        "반대로 냉각수 펌프 쪽은 전력을 너무 잡아먹어서 비상 운전 때 같이 올렸다간 바로 과부하로 떨어졌다. 다음 교대자는 나처럼 헛고생하지 말길.",
                    DiagramType = ClueDiagramType.None
                },
                true);
        }

        private void BindResearchLab2FClues()
        {
            // 2F 유일 단서: 신경유전학 연구원의 1인칭 관찰 일지
            BindDocumentToFirstProp(
                new[] { "Clue_2F_Vision_Report", "Hall_Duty_Log", "Research_Desk_Log", "Office_Binder" },
                false,
                new Vector3(-4.85f, 1.06f, 13.31f),
                new ClueDocumentData
                {
                    DocumentId = "2F_Scotoma_Vision_Report",
                    ClassificationStamp = "LAB JOURNAL // SUBJECT #01",
                    Title = "선행 개체 시각 이상 관찰 일지",
                    MetadataLine = "작성: 신경유전학팀 이 연구원  |  2층 연구실",
                    BodyText =
                        "눈을 뗄 수가 없었다. 변이가 진행된 1번 개체의 두 눈이 얼굴 정면이 아니라 두개골 양옆으로 기형적으로 벌어져 있었다. 귀 쪽 조직은 아예 퇴화해서 철제 쟁반을 떨어뜨렸을 때도 미동조차 하지 않았다.\n\n" +
                        "문제는 시야였다. 내가 관찰창 옆을 스쳐 지나가자마자 짐승처럼 고개를 꺾더니 달려들었다. 반대로 아까 복도에서 마주쳤을 땐 너무 놀라 정면 코앞에 그대로 얼어붙어 있었는데... 믿기지 않게도 나를 못 본 채 지나쳐 갔다.\n\n" +
                        "눈이 양옆으로 벌어진 탓에 정면 한가운데가 텅 빈 사각지대가 된 게 분명하다. 다만 팔이 닿을 만큼 바짝 붙었을 땐 기척을 느끼고 바로 반응했으니, 거리는 반드시 띄워야 한다.",
                    DiagramCaption = "[관찰 스케치] 양옆 시야에 극도로 민감함 / 정면 중앙은 보지 못하는 듯함",
                    DiagramType = ClueDiagramType.ScotomaVisionDiagram
                });
        }

        private void BindExperimentLab3FClues()
        {
            // 1. 핵심 서사 단서 (2조각 복원): 선행 투약자의 1인칭 신체 변이 기록
            ClueDocumentData sideEffectsDoc = new ClueDocumentData
            {
                DocumentId = "3F_Mutation_SideEffects",
                ClassificationStamp = "PERSONAL LOG // SUBJECT SYMPTOMS",
                Title = "투약 직후 남긴 증상 기록",
                MetadataLine = "발견 위치: 3층 임상 구역",
                BodyText =
                    "주사를 맞은 뒤 얼마 지나지 않아 두 다리부터 이상해졌다. 종아리가 돌처럼 뻣뻣하게 굳어서 발을 떼어 뛰는 것도, 낮은 턱 하나 넘는 것조차 할 수 없게 됐다. 몸을 낮춰 겨우 기어가듯 움직이는 게 전부였다.\n\n" +
                    "조금 더 시간이 흐르자 이번엔 폐가 조여 왔다. 몇 걸음만 급하게 뛰어도 숨이 턱 막히고 눈앞이 핑 돌아 주저앉을 뻔했다. 오래 달릴 수 없으니 짧게 움직이고 숨을 고르는 수밖에 없다.\n\n" +
                    "복도 끝에서 먼저 변이한 그것을 다시 봤다. 옆으로 스치는 그림자엔 미친 듯이 달려들지만, 정면 한가운데선 나를 찾지 못했다. 숨을 죽이고 정면 축을 맞추는 수밖에 없었다.",
                DiagramType = ClueDiagramType.None
            };

            BindFragmentToProp(
                "Sample_Checkin_Record",
                new Vector3(-5.40f, 0.92f, 10.75f),
                new ClueFragmentData
                {
                    FragmentId = "3F_Mutation_SideEffects#1",
                    ParentDocumentId = sideEffectsDoc.DocumentId,
                    FragmentIndex = 1,
                    TotalFragments = 2,
                    FragmentExcerpt = "주사를 맞은 뒤 얼마 지나지 않아 두 다리부터 이상해졌다. 종아리가 돌처럼 굳어서 작은 턱 하나 넘을 수도 없게 됐다. 몸을 낮춰 겨우 빠져나가는 게 전부였다.",
                    ParentDocument = sideEffectsDoc
                });

            BindFragmentToProp(
                "Cleaning_Checklist",
                new Vector3(12.70f, 0.82f, 0.95f),
                new ClueFragmentData
                {
                    FragmentId = "3F_Mutation_SideEffects#2",
                    ParentDocumentId = sideEffectsDoc.DocumentId,
                    FragmentIndex = 2,
                    TotalFragments = 2,
                    FragmentExcerpt = "조금 더 지나자 몇 걸음만 뛰어도 숨이 막히고 눈앞이 핑 돌았다. 복도 끝의 그것은 옆으로 스치는 움직임엔 곧장 달려들지만, 정면 한가운데선 나를 찾지 못했다.",
                    ParentDocument = sideEffectsDoc
                });

            // 2. 2차 정전 전용 핵심 단서 (2조각 복원): 동측 관찰·통제실 및 서측 시료 보관실로 분산 배치
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            bool isSecondBlackout = ftm != null && ftm.Progress.PowerState == FacilityPowerState.SecondBlackout_Emergency;
            if (isSecondBlackout)
            {
                ClueDocumentData nc7Doc = new ClueDocumentData
                {
                    DocumentId = "3F_Prep_NC7_Syringe",
                    ClassificationStamp = "LAB NOTE // NC-7 REAGENT",
                    Title = "약물 준비실 연구원의 마지막 메모",
                    MetadataLine = "배치 코드: NC7-B04  |  3층 임상 구역",
                    BodyText =
                        "만약의 사태를 대비해 비상 봉쇄 시 동측 관찰·통제실 단말에서 북서쪽 약물 준비실 저온 보관함 잠금을 비상 해제할 수 있도록 손을 써 뒀다. 그 안에 변이 세포를 즉각 괴사시키는 고농도 시약(NC-7)을 주사기에 채워 두었다.\n\n" +
                        "이미 통제를 벗어난 개체를 멈출 수 있는 건 이것뿐이다. 하지만 옆으로 다가가면 절대 가까이 갈 수 없다.\n\n" +
                        "손이 떨려 내가 직접 쓰진 못했지만, 누군가 이걸 손에 넣는다면 녀석의 시야를 피해 정면 사각으로 바짝 파고든 순간 단번에 찔러 넣어야 한다.",
                    DiagramCaption = "[최종 메모 스케치] 측면 시야 회피 후 정면 사각에서 즉각 주입",
                    DiagramType = ClueDiagramType.ScotomaVisionDiagram
                };

                BindFragmentToProp(
                    "Observation_Record_Stack",
                    new Vector3(6.00f, 0.82f, 15.75f),
                    new ClueFragmentData
                    {
                        FragmentId = "3F_Prep_NC7_Syringe#1",
                        ParentDocumentId = nc7Doc.DocumentId,
                        FragmentIndex = 1,
                        TotalFragments = 2,
                        FragmentExcerpt = "비상 봉쇄가 걸리면 동측 관찰·통제실 단말에서 북서쪽 약물 준비실 저온 보관함 잠금을 해제할 수 있게 해 두었다. 안에 변이 세포를 괴사시키는 NC-7 시약을 채워 두었다.",
                        ParentDocument = nc7Doc
                    });

                BindFragmentToSurfaceProp(
                    new[] { "Specimen_Transit_Crate_B", "Island_Experiment_Record" },
                    new Vector3(0.0f, 0.012f, 0.0f),
                    new Vector3(-4.90f, 0.85f, 15.55f),
                    new ClueFragmentData
                    {
                        FragmentId = "3F_Prep_NC7_Syringe#2",
                        ParentDocumentId = nc7Doc.DocumentId,
                        FragmentIndex = 2,
                        TotalFragments = 2,
                        FragmentExcerpt = "옆으로 다가가면 절대 가까이 갈 수 없다. 녀석의 시야를 피해 정면 사각으로 바짝 파고든 순간 단번에 찔러 넣어야 한다.",
                        ParentDocument = nc7Doc
                    },
                    true);
            }
        }

        private void BindPatientWard4FClues()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            int passSlot = ftm != null ? ftm.ResolveFloor4PassSpawnIndex(3) : 0;
            string passLocationPhrase = FloorScenarioController.GetFloor4PassLocationHint(passSlot);

            // 1. 4층 남서 공용 거실 버려진 메모: 도주 연구원의 1인칭 쪽지 (런당 마스터 패스 실제 스폰 구역과 동적 연동)
            BindDocumentToSurfaceProp(
                new[] { "Coffee_Table", "Bedside_Observation_Sheet" },
                new Vector3(0.0f, 0.012f, 0.0f),
                new Vector3(-10.30f, 0.56f, 9.40f),
                new ClueDocumentData
                {
                    DocumentId = "4F_MainPass_Location_Memo",
                    ClassificationStamp = "TORN NOTE // 4F DAY ROOM",
                    Title = "찢어진 긴급 쪽지",
                    MetadataLine = "발견 위치: 4층 남서 공용 거실",
                    BodyText =
                        "중앙 복도와 병동 바깥쪽까지 발소리가 울려 퍼져서 한곳에 숨어 있을 수가 없었다.\n" +
                        "병실 안쪽 통로로 겨우 돌아 피했지만, 숨이 턱까지 차올라 더는 뛸 힘이 없다.\n\n" +
                        $"아까 보안 팀장이 떨어뜨린 정문 마스터 패스를 {passLocationPhrase}에 두고 간다. 내가 못 나가더라도 누군가 이걸 찾으면 제발 밖으로 나가 줬으면 좋겠다.",
                    DiagramType = ClueDiagramType.None
                },
                true);

            // 2. 핵심 서사 단서 (2조각 복원): 동측 관찰실 + 동북 린넨실로 분산 배치
            ClueDocumentData isolationDoc = new ClueDocumentData
            {
                DocumentId = "4F_Isolation_RooftopKey_Chart",
                ClassificationStamp = "WARD LOG // ISOLATION",
                Title = "격리실 소동 당직 기록",
                MetadataLine = "작성: 4층 야간 당직자  |  4층 병동",
                BodyText =
                    "옥상 문을 열 열쇠를 들고 격리실 쪽을 확인하러 갔던 보안 주임이 끝내 돌아오지 못했다. 관찰창 너머로 보니 그것이 격리실 밖 복도까지 배회하기 시작했고, 열쇠는 녀석 주변 어딘가에 남은 것 같았다.\n\n" +
                    "정문이 막히면 남은 길은 옥상뿐인데, 저걸 치우지 못하면 열쇠에 손도 댈 수 없다.\n\n" +
                    "아까 비상 봉쇄가 걸리면 아래층 3층 관찰·통제실 단말로 약물 준비실 보관함을 열 수 있다는 얘기를 들었다. 거기 남겨 둔 괴사 시약이라면 혹시 저걸 멈출 수 있지 않을까...",
                DiagramType = ClueDiagramType.None
            };

            BindFragmentToProp(
                "Monitoring_Log_Sheets",
                new Vector3(8.20f, 0.82f, 18.58f),
                new ClueFragmentData
                {
                    FragmentId = "4F_Isolation_RooftopKey_Chart#1",
                    ParentDocumentId = isolationDoc.DocumentId,
                    FragmentIndex = 1,
                    TotalFragments = 2,
                    FragmentExcerpt = "옥상 열쇠를 들고 격리실 쪽을 확인하러 갔던 보안 주임이 끝내 돌아오지 못했다. 관찰창 너머로 보니 그것이 복도까지 돌아다니고 있었고, 열쇠도 그쪽에 남은 것 같다.",
                    ParentDocument = isolationDoc
                });

            BindFragmentToProp(
                "Linen_Inventory_Log",
                new Vector3(15.72f, 0.84f, 32.21f),
                new ClueFragmentData
                {
                    FragmentId = "4F_Isolation_RooftopKey_Chart#2",
                    ParentDocumentId = isolationDoc.DocumentId,
                    FragmentIndex = 2,
                    TotalFragments = 2,
                    FragmentExcerpt = "비상 봉쇄가 걸리면 3층 관찰·통제실 단말로 약물 준비실 저온 보관함을 열 수 있다고 했다. 거기 남겨 둔 괴사 시약이라면 혹시 저걸 멈출 수 있지 않을까...",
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
            GameObject existingProp = ResolveFirstActiveObject(new[] { propName });
            if (existingProp != null && TryComputeActiveVisualBounds(existingProp, out Bounds visualBounds))
            {
                SpawnFragmentNodeAt(visualBounds.center, fragment, spawnPaperVisual, ComputeColliderSizeFromBounds(visualBounds));
                return;
            }

            Vector3 worldPos = existingProp != null && existingProp.activeInHierarchy ? existingProp.transform.position : fallbackPos;
            SpawnFragmentNodeAt(worldPos, fragment, spawnPaperVisual, null);
        }

        private void BindFragmentToSurfaceProp(
            string[] candidatePropNames,
            Vector3 topSurfaceOffset,
            Vector3 fallbackPos,
            ClueFragmentData fragment,
            bool spawnPaperVisual)
        {
            DocumentReaderUI reader = DocumentReaderUI.Instance;
            if (reader != null && (reader.HasReadDocument(fragment.ParentDocumentId) || reader.HasCollectedFragment(fragment.FragmentId)))
            {
                return;
            }

            GameObject foundProp = ResolveFirstActiveObject(candidatePropNames);
            Vector3 worldPos = ResolveSurfacePoint(foundProp, topSurfaceOffset, fallbackPos);
            SpawnFragmentNodeAt(worldPos, fragment, spawnPaperVisual, null);
        }

        private void SpawnFragmentNodeAt(Vector3 worldPos, ClueFragmentData fragment, bool spawnPaperVisual, Vector3? customColliderSize)
        {
            GameObject node = new GameObject("Runtime_ClueFragment_" + fragment.FragmentId);
            node.transform.SetParent(transform, false);
            node.transform.position = worldPos + (spawnPaperVisual || customColliderSize.HasValue ? Vector3.zero : Vector3.up * 0.04f);
            runtimeNodes.Add(node);

            if (spawnPaperVisual)
            {
                SpawnRuntimePaperVisual(node.transform);
            }

            BoxCollider triggerBox = node.AddComponent<BoxCollider>();
            triggerBox.isTrigger = true;
            triggerBox.size = customColliderSize ?? new Vector3(0.32f, 0.20f, 0.30f);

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

            GameObject foundProp = ResolveFirstActiveObject(candidatePropNames);

            if (foundProp != null)
            {
                if (TryComputeActiveVisualBounds(foundProp, out Bounds visualBounds))
                {
                    SpawnClueNodeAt(visualBounds.center, data, false, ComputeColliderSizeFromBounds(visualBounds));
                }
                else
                {
                    SpawnClueNodeAt(foundProp.transform.position, data, false, null);
                }
                return;
            }

            if (allowFallbackCoord)
            {
                SpawnClueNodeAt(fallbackPos, data, false, null);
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
            if (existingProp != null && existingProp.activeInHierarchy && TryComputeActiveVisualBounds(existingProp, out Bounds visualBounds))
            {
                SpawnClueNodeAt(visualBounds.center, data, false, ComputeColliderSizeFromBounds(visualBounds));
                return;
            }
            Vector3 worldPos = existingProp != null && existingProp.activeInHierarchy ? existingProp.transform.position : fallbackPos;
            SpawnClueNodeAt(worldPos, data, false, null);
        }

        private void BindDocumentToSurfaceProp(
            string[] candidatePropNames,
            Vector3 topSurfaceOffset,
            Vector3 fallbackPos,
            ClueDocumentData data,
            bool spawnPaperVisual)
        {
            if (HasExistingClueWithId(data.DocumentId)) return;

            GameObject foundProp = ResolveFirstActiveObject(candidatePropNames);
            Vector3 worldPos = ResolveSurfacePoint(foundProp, topSurfaceOffset, fallbackPos);
            SpawnClueNodeAt(worldPos, data, spawnPaperVisual, null);
        }

        private static GameObject ResolveFirstActiveObject(string[] candidatePropNames)
        {
            if (candidatePropNames == null) return null;
            for (int i = 0; i < candidatePropNames.Length; i++)
            {
                GameObject obj = FloorSceneMarkerRegistry.ResolveObject(candidatePropNames[i]);
                if (obj != null && obj.activeInHierarchy) return obj;
            }
            for (int i = 0; i < candidatePropNames.Length; i++)
            {
                GameObject obj = GameObject.Find(candidatePropNames[i]);
                if (obj != null && obj.activeInHierarchy) return obj;
            }
            return null;
        }

        private static bool TryComputeActiveVisualBounds(GameObject target, out Bounds combined)
        {
            combined = default;
            if (target == null || !target.activeInHierarchy) return false;
            Renderer[] rends = target.GetComponentsInChildren<Renderer>(false);
            bool hasBounds = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null || !rends[i].enabled) continue;
                if (!hasBounds)
                {
                    combined = rends[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(rends[i].bounds);
                }
            }
            return hasBounds;
        }

        private static Vector3 ComputeColliderSizeFromBounds(Bounds visualBounds)
        {
            Vector3 s = visualBounds.size;
            return new Vector3(
                Mathf.Clamp(s.x + 0.08f, 0.28f, 0.72f),
                Mathf.Clamp(s.y + 0.12f, 0.18f, 0.42f),
                Mathf.Clamp(s.z + 0.08f, 0.28f, 0.72f));
        }

        private static Vector3 ResolveSurfacePoint(GameObject foundProp, Vector3 topSurfaceOffset, Vector3 fallbackPos)
        {
            if (foundProp == null) return fallbackPos;
            if (TryComputeActiveVisualBounds(foundProp, out Bounds b))
            {
                float clampedOffsetX = Mathf.Clamp(topSurfaceOffset.x, -b.extents.x * 0.72f, b.extents.x * 0.72f);
                float clampedOffsetZ = Mathf.Clamp(topSurfaceOffset.z, -b.extents.z * 0.65f, b.extents.z * 0.65f);
                return new Vector3(b.center.x + clampedOffsetX, b.max.y + topSurfaceOffset.y, b.center.z + clampedOffsetZ);
            }
            Collider col = foundProp.GetComponentInChildren<Collider>(false);
            if (col != null)
            {
                Bounds cb = col.bounds;
                float clampedOffsetX = Mathf.Clamp(topSurfaceOffset.x, -cb.extents.x * 0.72f, cb.extents.x * 0.72f);
                float clampedOffsetZ = Mathf.Clamp(topSurfaceOffset.z, -cb.extents.z * 0.65f, cb.extents.z * 0.65f);
                return new Vector3(cb.center.x + clampedOffsetX, cb.max.y + topSurfaceOffset.y, cb.center.z + clampedOffsetZ);
            }
            return foundProp.transform.position + topSurfaceOffset;
        }

        private void SpawnClueNodeAt(Vector3 worldPos, ClueDocumentData data, bool spawnPaperVisual = false, Vector3? customColliderSize = null)
        {
            GameObject node = new GameObject("Runtime_Clue_" + data.DocumentId);
            node.transform.SetParent(transform, false);
            node.transform.position = worldPos + (spawnPaperVisual || customColliderSize.HasValue ? Vector3.zero : Vector3.up * 0.04f);
            runtimeNodes.Add(node);

            if (spawnPaperVisual)
            {
                SpawnRuntimePaperVisual(node.transform);
            }

            // 이동을 방해하지 않으면서 PlayerInteractor의 Raycast(QueryTriggerInteraction.Collide)에 정확히 잡히는 트리거 콜라이더
            BoxCollider triggerBox = node.AddComponent<BoxCollider>();
            triggerBox.isTrigger = true;
            triggerBox.size = customColliderSize ?? new Vector3(0.32f, 0.20f, 0.30f);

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
