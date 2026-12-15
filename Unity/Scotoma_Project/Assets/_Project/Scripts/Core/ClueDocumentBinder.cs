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
                        "새벽 두 시, 또다시 전 층 정전이다. 전기가 끊기면 중앙 직원 게이트는 안전 규정대로 풀리지만, 승강기까지 멈춰 서서 결국 지하 발전기실로 내려갈 수밖에 없다.\n\n" +
                        "지난주 순찰 때도 서쪽 철계단 하부 용접부가 쩍쩍 울리며 흔들렸다. 보수 요청서를 세 번이나 올렸는데 윗선은 코빼기도 안 비친다. 만약 내려가는 길에 계단이 주저앉기라도 하면, 안쪽 정비 사다리를 타고 천장 환풍구로 기어 나오는 수밖에 없다. 제발 오늘은 버텨 주길.\n\n" +
                        "잊지 말자. 전기가 복구되는 순간 직원 게이트는 자동으로 다시 잠긴다. 1층 보안 카드를 또 접수대 위에 놔둔 채 내려갔다간 로비 한가운데 갇히는 꼴이 난다.",
                    DiagramType = ClueDiagramType.None
                });

            // 2. 왼쪽 커뮤니티 공간 바인더: 2차 봉쇄 절차 및 2층 비상 무전기 호출 안내
            BindDocumentToProp(
                "Community_Binder",
                new Vector3(-9.49f, 0.79f, 7.07f),
                new ClueDocumentData
                {
                    DocumentId = "1F_CodeBlack_Evacuation",
                    ClassificationStamp = "HANDOVER NOTE // CODE BLACK",
                    Title = "비상 봉쇄(코드 블랙) 인수인계 메모",
                    MetadataLine = "작성: 보안팀 최 대리  |  1층 대기 구역",
                    BodyText =
                        "오늘 비상 대책 회의 내용이 영 찜찜하다. 정문 생체 스캐너가 출입자에게서 미세한 변이 반응이라도 잡는 순간, 시설 전체 전원을 강제 차단하는 '코드 블랙'이 발동된다고 한다.\n\n" +
                        "2차 봉쇄가 걸리면 정문 방폭 셔터와 승강기는 완전히 먹통이 되고, 대신 잠겨 있던 비상계단 방화문만 일괄 해제된다. 외부 회선도 같이 끊기기 때문에 구조 헬기를 부르려면 2층 보안실에 남은 비상 무전기로 직접 SOS 신호를 타전해야 한다.\n\n" +
                        "정문 해제용 마스터 패스는 4층 병동 구역에 보관돼 있고, 옥상 헬기장 열쇠는 격리 구역 담당 주임이 늘 허리춤에 차고 다닌다. 솔직히 무슨 일이 터지면 살아 나갈 사람이 몇이나 될지 모르겠다.",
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
                    Title = "설비 기사의 배전반 수첩 조각",
                    MetadataLine = "작성: 시설 정비 정 기사  |  지하 1층 전기실",
                    BodyText =
                        "이 낡아 빠진 비상 발전기는 성미가 지독하다. 서쪽 벽 주분전반 부하를 단 1 kW의 오차도 없이 정확히 60 kW에 맞추지 않으면 시동 자체가 걸리지 않는다. 60을 조금이라도 넘기면 불꽃을 튀기며 보호 릴레이가 전부 떨어져 버린다.\n\n" +
                        "어젯밤 점검 때도 비상 조명과 중앙 승강기 계통을 빼먹었다가 위층 연구원들이 승강기 앞에 갇혔다고 난리를 쳤다. 무슨 조합을 쓰든 그 두 회로는 반드시 물려 둬야 한다.\n\n" +
                        "반면 냉각수 펌프는 기동 전류가 너무 거칠어서 비상 운전 때 같이 올렸다간 매번 과부하로 트립됐다. 다음 당직자는 나처럼 어둠 속에서 두 번 손대지 않길 바란다.",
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
                    Title = "1번 개체 시각 이상 관찰 일지",
                    MetadataLine = "작성: 신경유전학팀 이 연구원  |  2층 연구실",
                    BodyText =
                        "유리 너머에서 한참을 숨조차 쉬지 못했다. 변이가 끝까지 진행된 1번 개체의 두 안구가 얼굴 정면에서 밀려나 두개골 양옆에 매달려 있었다. 반대로 외이도 조직은 완전히 뭉개져, 등 뒤에서 철제 쟁반을 떨어뜨렸는데도 고개조차 돌리지 않았다.\n\n" +
                        "끔찍한 건 그 시야였다. 내가 관찰창 옆 모서리를 스치는 찰나, 녀석이 목을 부러질 듯 꺾으며 유리에 몸을 내던졌다. 그런데 정작 복도에서 정면으로 맞닥뜨렸을 때—내가 공포에 질려 녀석 코앞 한가운데 얼어붙어 있었는데도, 녀석은 텅 빈 허공을 훑듯 나를 지나쳐 갔다.\n\n" +
                        "안구가 양옆으로 찢어지며 정면 한가운데 거대한 중심 맹점(Scotoma)이 생긴 것이다. 소리는 못 듣고 정면도 못 본다. 다만 팔이 닿을 만큼 바짝 붙은 순간엔 살갗이 스친 듯 즉시 덮쳐 들었으니, 숨을 죽이되 거리는 끝까지 남겨야 한다.",
                    DiagramCaption = "[관찰 스케치] 좌우 측면 시야에 극도로 민감 / 정면 중앙 축은 완전한 맹점",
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
                Title = "투약 직후의 자필 증상 기록",
                MetadataLine = "발견 위치: 3층 임상 구역",
                BodyText =
                    "주삿바늘이 빠지고 얼마 지나지 않아 두 다리부터 남의 살처럼 굳어 갔다. 종아리 힘줄이 쇠줄처럼 당겨서 발을 굴러 뛰어오를 수도, 낮은 문턱 하나 넘을 수도 없었다. 몸을 잔뜩 낮춘 채 바닥을 쓸듯 이동하는 게 고작이었다.\n\n" +
                    "한 시간쯤 더 흐르자 이번엔 갈비뼈 안쪽이 조여 들었다. 몇 걸음만 급하게 내달려도 폐가 찢어질 듯 숨이 막히고, 시야 가장자리가 검게 말려 들어오며 주저앉을 뻔했다. 길게 달아날 몸이 아니다. 짧게 끊어 움직이고 숨을 붙잡아야 한다.\n\n" +
                    "복도 끝 어둠 속에서 나보다 먼저 변이한 그것을 다시 마주쳤다. 옆으로 스치는 그림자엔 미친 듯이 몸을 날리면서도, 정면 한가운데 서 있는 나는 끝내 찾아내지 못했다. 떨리는 무릎을 붙잡고 녀석의 정면 축에 숨을 묻는 수밖에 없었다.",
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
                    FragmentExcerpt = "주삿바늘이 빠지고 얼마 지나지 않아 두 다리부터 남의 살처럼 굳어 갔다. 종아리 힘줄이 쇠줄처럼 당겨서 낮은 문턱 하나 뛰어넘을 수도 없었다. 몸을 낮춰 겨우 빠져나가는 게 고작이었다.",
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
                    FragmentExcerpt = "몇 걸음만 급하게 달려도 폐가 조여 오고 시야가 검게 말려 들어왔다. 복도 끝의 그것은 옆으로 스치는 그림자엔 곧장 덮쳐 들었지만, 정면 한가운데선 끝내 나를 보지 못했다.",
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
                        "이미 통제선 밖으로 풀려난 뒤였다. 최악의 사태를 대비해 비상 봉쇄가 걸리면 동측 관찰·통제실 단말에서 북서쪽 약물 준비실 저온 보관함을 비상 해제할 수 있게 회로를 우회해 두었다. 보관함 안에는 변이 세포를 단번에 괴사시키는 고농도 시약 NC-7을 주사기에 채워 두었다.\n\n" +
                        "저 괴물을 멈출 수 있는 건 이 시약뿐이다. 하지만 양옆 시야에 걸리는 순간 주사기를 꺼낼 틈도 없이 끝장이다.\n\n" +
                        "내 손은 너무 떨려서 바늘 덮개조차 못 벗겼다. 혹시 누군가 이걸 집어 든다면, 녀석의 측면 시야를 피해 정면 맹점 안으로 파고든 단 한 번의 틈에 망설임 없이 찔러 넣어야 한다.",
                    DiagramCaption = "[최종 메모 스케치] 측면 시야 회피 후 정면 맹점에서 단발 주입",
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
                        FragmentExcerpt = "비상 봉쇄가 걸리면 동측 관찰·통제실 단말에서 북서쪽 약물 준비실 저온 보관함을 비상 해제할 수 있게 회로를 돌려 두었다. 안에 변이 세포를 괴사시키는 NC-7 주사기를 채워 두었다.",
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
                        FragmentExcerpt = "양옆 시야에 걸리면 주사기를 꺼낼 틈도 없다. 녀석의 시야를 피해 정면 맹점 안으로 파고든 단 한 번의 틈에 망설임 없이 찔러 넣어야 한다.",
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
                    Title = "피 묻은 구겨진 쪽지",
                    MetadataLine = "발견 위치: 4층 남서 공용 거실",
                    BodyText =
                        "중앙 복도뿐 아니라 병동 바깥쪽까지 젖은 발소리가 끊이질 않는다. 벽장 하나 믿고 숨어 있을 수 있는 상황이 아니다.\n" +
                        "병실 안쪽 연결 통로로 간신히 몸을 뺐지만, 가슴이 쇳덩이에 눌린 것처럼 아파서 더는 한 걸음도 뛸 수가 없다.\n\n" +
                        $"아까 보안 팀장이 놓친 정문 마스터 패스는 {passLocationPhrase}에 밀어 넣어 두었다. 난 여기까지인 것 같다. 아직 숨이 붙어 있는 누군가가 이걸 본다면 제발 이 건물 밖으로 나가 줘.",
                    DiagramType = ClueDiagramType.None
                },
                true);

            // 2. 핵심 서사 단서 (2조각 복원): 동측 관찰실 + 동북 린넨실로 분산 배치
            ClueDocumentData isolationDoc = new ClueDocumentData
            {
                DocumentId = "4F_Isolation_RooftopKey_Chart",
                ClassificationStamp = "WARD LOG // ISOLATION",
                Title = "격리실 소동 야간 당직 기록",
                MetadataLine = "작성: 4층 야간 당직자  |  4층 병동",
                BodyText =
                    "옥상 열쇠 꾸러미를 허리에 찬 채 격리실 잠금을 확인하러 갔던 보안 주임이 스무 분째 무전 응답이 없다. 관찰창 틈으로 내다보니 격리실 문은 이미 뜯겨 있었고, 그것이 병동 복도를 천천히 훑고 지나갔다. 금속 열쇠도 녀석이 끌고 간 흔적 어딘가에 남은 모양이다.\n\n" +
                    "정문이 막히면 남은 탈출구는 옥상뿐인데, 저걸 쓰러뜨리지 못하면 열쇠 근처에도 갈 수 없다.\n\n" +
                    "교대 전 연구원들이 속삭이던 말이 떠오른다. 비상 봉쇄가 걸리면 3층 동쪽 관찰·통제실 단말로 약물 준비실 저온 보관함을 열 수 있다고 했다. 거기 봉인해 둔 괴사 시약이라면... 저걸 멈출 수 있을지도 모른다.",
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
                    FragmentExcerpt = "옥상 열쇠 꾸러미를 찬 채 격리실을 확인하러 갔던 보안 주임이 돌아오지 못했다. 격리실 문은 뜯겨 있었고, 그것이 병동 복도를 배회하고 있었다. 열쇠도 그쪽에 남은 모양이다.",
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
                    FragmentExcerpt = "비상 봉쇄가 걸리면 3층 동쪽 관찰·통제실 단말로 약물 준비실 저온 보관함을 열 수 있다고 했다. 거기 봉인해 둔 괴사 시약이라면 저걸 멈출 수 있을지도 모른다.",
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
