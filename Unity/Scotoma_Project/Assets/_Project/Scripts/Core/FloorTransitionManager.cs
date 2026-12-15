using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Scotoma.Audio;
using Scotoma.Interaction;
using Scotoma.Monster;
using Scotoma.Player;
using Scotoma.UI;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Scotoma.Core
{
    /// <summary>
    /// 유전자 조작 연구소 건물 층 식별자 열거형 (B1 ~ 4F + 옥상 헬기장)
    /// </summary>
    public enum FacilityFloor
    {
        BasementB1 = 0,     // 지하 1층: 발전기실
        Lobby1F = 1,        // 1층: 로비 & 편의점 (시작 장소)
        ResearchLab2F = 2,  // 2층: 연구원 업무 연구실
        ExperimentLab3F = 3,// 3층: 약물 임상 실험실 (괴물 첫 조우 & 1차 변이 점프 불가)
        PatientWard4F = 4,  // 4층: 피실험자 병실 (2차 변이 호흡곤란 & 정문 출입증 / 괴물 처치·옥상 열쇠)
        RooftopHelipad = 5  // 옥상: 헬기 착륙장 (최종 탈출 엔딩)
    }

    /// <summary>
    /// 씬/층간 전환에도 초기화되지 않고 영구 유지되는 플레이어 인벤토리 및 스토리 진행 상태 스냅샷
    /// </summary>
    [Serializable]
    public struct RunProgressState
    {
        public FacilityFloor CurrentFloor;
        public FacilityPowerState PowerState;
        public int HighestMutationStage;    // 단조 증가 변이 단계 (0=정상, 1=점프불가, 2=점프불가+단거리 달리기 피로)

        // 인벤토리 플래그
        public int BasementKeySpawnSlot;  // 0이면 미선택, 1부터 상점 내 위치 번호
        public int Floor4PassSpawnSlot;   // 0이면 미선택, 1~3번 4F 정문 마스터 패스 후보 위치
        public bool HasBasementDoorKey;     // 1F 상점 구역 획득 -> 지하 전기실 입구 물리 열쇠
        public bool HasLobby1FKeycard;      // 1F 로비 키카드 (직원 게이트 통과 + 2F 엘리베이터 겸용)
        public bool HasFloor2ObservationKeycard;
        public bool HasAuthorizedFloor2ObservationInterlock;
        public bool HasReleasedFloor2IsolationSubject;
        public bool HasOpenedFloor2IsolationAccess;
        public bool HasBreachedFloor2PreparationRoom;
        public bool HasReachedFloor2PursuitCheckpoint;
        public bool HasFloor2To3FKeycard;   // 2F 연구실 획득 -> 3F행 키카드
        public bool HasFloor3To4FKeycard;   // 3F 실험실 획득 -> 4F행 키카드
        public bool HasMainEntrancePass;    // 4F 병실 획득 -> 1F 정문 관리자 마스터 패스
        public bool HasNecrosisSyringe;     // 변이 세포 괴사 약물 주사기 (4F 괴물 처치용)
        public bool HasHelicopterRescueRequest;
        public bool HasRooftopEscapeKey;    // 4F 괴물 처치 후 획득 -> 옥상 탈출 열쇠

        // 스토리 / 월드 이벤트 플래그
        public bool HasUnlockedFloor2WestResearchGate;
        public bool HasUnlockedFloor2EastUtilitiesGate;
        public Floor2WestAccessStage WestRoomAccess;
        public bool IsBasementDoorUnlocked;
        public bool HasBasementStairCollapsed;
        public bool IsStaffGateUnlockedAfterPower;
        public bool IsEmergencyStairwellUnlocked;
        public bool IsFloor3ColdStorageUnlocked; // 2차 정전 시 3F 관찰·통제실 단말로 약물 준비실 저온보관함 잠금 해제 여부
        public bool HasSeenFirstEncounter3F;
        public bool HasCheckedLockedRooftopDoor;
        public bool IsMonsterDefeated;
        public bool HasEscapedRooftop;

        public static RunProgressState CreateInitial()
        {
            return new RunProgressState
            {
                CurrentFloor = FacilityFloor.Lobby1F,
                PowerState = FacilityPowerState.InitialBlackout,
                HighestMutationStage = 0,
                BasementKeySpawnSlot = 0,
                Floor4PassSpawnSlot = 0,
                HasBasementDoorKey = false,
                HasLobby1FKeycard = false,
                HasFloor2To3FKeycard = false,
                HasFloor3To4FKeycard = false,
                HasMainEntrancePass = false,
                HasNecrosisSyringe = false,
                HasRooftopEscapeKey = false,
                HasUnlockedFloor2WestResearchGate = false,
                HasUnlockedFloor2EastUtilitiesGate = false,
                IsBasementDoorUnlocked = false,
                HasBasementStairCollapsed = false,
                IsStaffGateUnlockedAfterPower = false,
                IsEmergencyStairwellUnlocked = false,
                IsFloor3ColdStorageUnlocked = false,
                HasSeenFirstEncounter3F = false,
                HasCheckedLockedRooftopDoor = false,
                IsMonsterDefeated = false,
                HasEscapedRooftop = false
            };
        }
    }

    /// <summary>
    /// 연구소 층간 이동(엘리베이터·비상계단)과 씬 전환 간 인벤토리·전력·변이 상태를 영구 유지하는 중앙 매니저.
    /// 원본 씬(.unity) 수정 없이 자동 부트스트랩(DontDestroyOnLoad)으로 동작합니다.
    /// </summary>
    public sealed class FloorTransitionManager : MonoBehaviour
    {
        private static FloorTransitionManager instance;
        public static FloorTransitionManager Instance => instance;

        [Header("Persistent Run State (Read-Only)")]
        [SerializeField] private RunProgressState progress = RunProgressState.CreateInitial();

        [Header("Scene Names Per Floor (Optional — Falls Back To In-Place State Transition If Unregistered)")]
        [SerializeField] private string lobby1FSceneName = "Entrance_Lobby";
        [SerializeField] private string researchLab2FSceneName = "Floor2_ResearchLab";
        [SerializeField] private string experimentLab3FSceneName = "Floor3_ExperimentLab";
        [SerializeField] private string patientWard4FSceneName = "Floor4_PatientWard";
        [SerializeField] private string rooftopSceneName = "Rooftop_Helipad";

        [Header("Transition Visual Settings")]
        [SerializeField] private float fadeDuration = 0.45f;

        private bool isTransitioning = false;
        private bool isMainMenuScene = false;
        private bool lastArrivalViaStairwell = false;
        private float runElapsedSeconds = 0.0f;
        private int deathCountThisRun = 0;
        private bool hasLastClearRecord = false;
        private ScotomaRunClearRecord lastClearRecord;
        private RunProgressState floorEntryProgressSnapshot;
        private bool hasFloorEntrySnapshot = false;
        private readonly List<string> floorEntryFragmentIdsSnapshot = new List<string>(8);
        private CanvasGroup runtimeFadeGroup;
        private GameObject runtimeFadeCanvasObj;
        private Coroutine activeTransitionCoroutine;

        public event Action<FacilityFloor, FacilityFloor> OnFloorTransitionCompleted;
        public event Action<RunProgressState> OnProgressChanged;
        public event Action OnRooftopEscapeEndingTriggered;

        public RunProgressState Progress => progress;
        public FacilityFloor CurrentFloor => progress.CurrentFloor;
        public bool IsTransitioning => isTransitioning;
        public bool LastArrivalViaStairwell => lastArrivalViaStairwell;
        public float RunElapsedSeconds => runElapsedSeconds;
        public int DeathCountThisRun => deathCountThisRun;
        public bool HasLastClearRecord => hasLastClearRecord;
        public ScotomaRunClearRecord LastClearRecord => lastClearRecord;
        public bool IsFloor2SceneReady => HasSceneAvailable(FacilityFloor.ResearchLab2F);
        public string GetExpectedSceneName(FacilityFloor floor) => GetSceneNameForFloor(floor);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureFloorTransitionManager()
        {
            if (instance != null) return;

            FloorTransitionManager existing = FindAnyObjectByType<FloorTransitionManager>();
            if (existing != null)
            {
                instance = existing;
                return;
            }

            GameObject host = new GameObject("Scotoma_FloorTransitionManager");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<FloorTransitionManager>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            isMainMenuScene = SceneManager.GetActiveScene().name == "Main";
            progress = RunProgressState.CreateInitial();
            BuildRuntimeFadeOverlay();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Update()
        {
            if (isTransitioning || progress.HasEscapedRooftop || isMainMenuScene) return;
            runElapsedSeconds += Time.deltaTime;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }

            if (runtimeFadeCanvasObj != null)
            {
                Destroy(runtimeFadeCanvasObj);
                runtimeFadeCanvasObj = null;
            }
        }

        private void BuildRuntimeFadeOverlay()
        {
            if (runtimeFadeCanvasObj != null) return;

            runtimeFadeCanvasObj = new GameObject("Runtime_FloorTransition_FadeCanvas");
            DontDestroyOnLoad(runtimeFadeCanvasObj);

            Canvas canvas = runtimeFadeCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            GameObject panelObj = new GameObject("Fade_Blackout_Panel");
            panelObj.transform.SetParent(runtimeFadeCanvasObj.transform, false);

            RectTransform rt = panelObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image img = panelObj.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;

            runtimeFadeGroup = panelObj.AddComponent<CanvasGroup>();
            runtimeFadeGroup.alpha = 0.0f;
            runtimeFadeGroup.blocksRaycasts = false;
            runtimeFadeGroup.interactable = false;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            isMainMenuScene = scene.name == "Main";
            PromoteHighestMutationStage(progress.CurrentFloor);
            HUDController.EnsureRuntimeReticleForActiveScene();
            LobbyPowerAndPuzzleController.EnsureForActiveScene();
            FloorScenarioController.EnsureForActiveScene();
            ClueDocumentBinder.EnsureForActiveScene();
            ApplyPersistentStateToActiveScene();
            if (scene.name != "Main")
            {
                CaptureFloorEntrySnapshot();
                ScotomaSteamManager.Instance?.UpdateRichPresenceForFloor(
                    progress.CurrentFloor,
                    progress.PowerState == FacilityPowerState.SecondBlackout_Emergency);
                if (progress.CurrentFloor >= FacilityFloor.ResearchLab2F)
                {
                    ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_REACH_FLOOR_2);
                }
            }
        }

        /// <summary>
        /// 현재 층 진입 또는 중간 체크포인트의 아이템·진행 상태 및 미완성 단서 조각을 저장합니다.
        /// 게임오버 시 이 스냅샷으로 롤백하되, 이미 완성한 단서는 유지합니다.
        /// </summary>
        public void CaptureFloorEntrySnapshot()
        {
            floorEntryProgressSnapshot = progress;
            hasFloorEntrySnapshot = true;
            floorEntryFragmentIdsSnapshot.Clear();
            DocumentReaderUI reader = DocumentReaderUI.Instance;
            if (reader != null)
            {
                IReadOnlyList<ClueFragmentData> frags = reader.CollectedFragments;
                for (int i = 0; i < frags.Count; i++)
                {
                    if (!string.IsNullOrEmpty(frags[i].FragmentId))
                    {
                        floorEntryFragmentIdsSnapshot.Add(frags[i].FragmentId);
                    }
                }
            }
        }

        /// <summary>
        /// 게임오버 시 현재 층의 마지막 체크포인트로 아이템과 미완성 단서 조각을 롤백합니다.
        /// 완성한 단서 문서와 이전 층 진행 상태는 그대로 유지됩니다.
        /// </summary>
        public void RollbackCurrentFloorItemsAndIncompleteFragments(bool countAsDeath = true)
        {
            if (countAsDeath)
            {
                deathCountThisRun++;
            }
            if (hasFloorEntrySnapshot)
            {
                bool keepSeenEncounter = progress.HasSeenFirstEncounter3F;
                bool keepRescueRequest = progress.HasHelicopterRescueRequest;
                progress = floorEntryProgressSnapshot;
                progress.HasHelicopterRescueRequest |= keepRescueRequest;
                if (keepSeenEncounter)
                {
                    progress.HasSeenFirstEncounter3F = true;
                }
            }

            DocumentReaderUI.Instance?.RollbackIncompleteFragmentsToSnapshot(floorEntryFragmentIdsSnapshot);
            ApplyPersistentStateToActiveScene();
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        /// <summary>
        /// 에디터에서 3F/4F 씬을 직접 열어 Play할 때 층 상태·전력 상태를 즉시 정합합니다.
        /// </summary>
        public void SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor floor)
        {
            progress.CurrentFloor = floor;
            if (floor >= FacilityFloor.ResearchLab2F && progress.PowerState == FacilityPowerState.InitialBlackout)
            {
                progress.PowerState = FacilityPowerState.PowerRestored;
                progress.HasLobby1FKeycard = true;
                progress.HasBasementStairCollapsed = true;
                progress.IsStaffGateUnlockedAfterPower = true;
            }
            if (floor >= FacilityFloor.ExperimentLab3F)
            {
                progress.HasFloor2To3FKeycard = true;
            }
            if (floor >= FacilityFloor.PatientWard4F)
            {
                progress.HasFloor3To4FKeycard = true;
            }
            if (floor >= FacilityFloor.RooftopHelipad)
            {
                progress.PowerState = FacilityPowerState.SecondBlackout_Emergency;
                progress.HasMainEntrancePass = true;
                progress.HasNecrosisSyringe = true;
                progress.HasHelicopterRescueRequest = true;
                progress.IsEmergencyStairwellUnlocked = true;
                progress.IsFloor3ColdStorageUnlocked = true;
                progress.IsMonsterDefeated = true;
                progress.HasRooftopEscapeKey = true;
            }
            PromoteHighestMutationStage(floor);
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordCheckedLockedRooftopDoor()
        {
            progress.HasCheckedLockedRooftopDoor = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        /// <summary>
        /// 현재 런의 층·전력·인벤토리·단서 진행도를 디스크 JSON 체크포인트로 원자적 저장합니다(G4-01).
        /// </summary>
        public void SaveCurrentCheckpoint()
        {
            if (progress.HasEscapedRooftop) return;
            if (isMainMenuScene || SceneManager.GetActiveScene().name == "Main") return;

            var clues = DocumentReaderUI.Instance != null ? DocumentReaderUI.Instance.CollectedClues : null;
            var frags = DocumentReaderUI.Instance != null ? DocumentReaderUI.Instance.CollectedFragments : null;
            ScotomaSaveSystem.SaveCheckpoint(progress, runElapsedSeconds, lastArrivalViaStairwell, clues, frags, deathCountThisRun);
        }

        /// <summary>
        /// 저장된 체크포인트(JSON)에서 이어하기를 시작합니다(G4-01).
        /// </summary>
        public bool ContinueFromSavedCheckpoint()
        {
            if (isTransitioning) return false;
            if (!ScotomaSaveSystem.TryLoadCheckpoint(out CheckpointSaveData saveData))
            {
                return false;
            }

            if (activeTransitionCoroutine != null)
            {
                StopCoroutine(activeTransitionCoroutine);
            }
            activeTransitionCoroutine = StartCoroutine(ContinueSavedRunRoutine(saveData));
            return true;
        }

        private IEnumerator ContinueSavedRunRoutine(CheckpointSaveData saveData)
        {
            isTransitioning = true;
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
            BreakerPuzzleUI.Instance?.ForceCloseImmediate(false);
            Time.timeScale = 1.0f;

            yield return FadeOverlay(runtimeFadeGroup != null ? runtimeFadeGroup.alpha : 0.0f, 1.0f, 0.35f);

            progress = saveData.Progress;
            // Saves made beyond this objective before the radio was added can continue from there.
            if (progress.IsFloor3ColdStorageUnlocked || progress.HasNecrosisSyringe ||
                progress.IsMonsterDefeated || progress.HasRooftopEscapeKey)
            {
                progress.HasHelicopterRescueRequest = true;
            }
            if (!progress.HasFloor2To3FKeycard) progress.HasReachedFloor2PursuitCheckpoint = false;
            PromoteHighestMutationStage(progress.CurrentFloor);
            runElapsedSeconds = saveData.RunElapsedSeconds;
            deathCountThisRun = Mathf.Max(0, saveData.DeathCountThisRun);
            lastArrivalViaStairwell = saveData.LastArrivalViaStairwell;

            DocumentReaderUI.EnsureInstance()?.RestoreReadHistory(saveData.CollectedClues, saveData.CollectedFragments);
            ScotomaAudioManager.Instance?.ResetAudioState();

            FacilityFloor targetFloor = progress.CurrentFloor;
            if (targetFloor == FacilityFloor.ResearchLab2F && !HasSceneAvailable(FacilityFloor.ResearchLab2F))
            {
                targetFloor = FacilityFloor.ExperimentLab3F;
                progress.CurrentFloor = targetFloor;
            }
            else if (targetFloor == FacilityFloor.RooftopHelipad && !HasSceneAvailable(FacilityFloor.RooftopHelipad))
            {
                targetFloor = FacilityFloor.PatientWard4F;
                progress.CurrentFloor = targetFloor;
            }

            string targetSceneName = GetSceneNameForFloor(targetFloor);
            if (string.IsNullOrWhiteSpace(targetSceneName) || !HasSceneAvailable(targetFloor))
            {
                targetSceneName = lobby1FSceneName;
                progress.CurrentFloor = FacilityFloor.Lobby1F;
            }

            bool inBuildSettings = Application.CanStreamedLevelBeLoaded(targetSceneName);
            if (inBuildSettings)
            {
                AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(targetSceneName);
                while (asyncLoad != null && !asyncLoad.isDone)
                {
                    yield return null;
                }
            }
#if UNITY_EDITOR
            else if (HasEditorSceneFile(targetSceneName))
            {
                AsyncOperation editorLoad = EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/_Project/Scenes/" + targetSceneName + ".unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                while (editorLoad != null && !editorLoad.isDone)
                {
                    yield return null;
                }
            }
#endif

            OnProgressChanged?.Invoke(progress);
            yield return FadeOverlay(1.0f, 0.0f, 0.35f);

            isTransitioning = false;
            activeTransitionCoroutine = null;
        }

        /// <summary>
        /// 인게임 일시정지 또는 엔딩 화면에서 1층 로비 새 게임으로 즉시 복귀합니다.
        /// </summary>
        public void RestartFromLobby1F()
        {
            if (activeTransitionCoroutine != null)
            {
                StopCoroutine(activeTransitionCoroutine);
            }
            ScotomaSaveSystem.DeleteCheckpoint();
            activeTransitionCoroutine = StartCoroutine(LoadCleanSceneRoutine(lobby1FSceneName, true, true));
        }

        /// <summary>
        /// 인게임 일시정지 또는 엔딩 화면에서 메인 타이틀(Main 씬)로 깔끔하게 복귀합니다.
        /// 복귀 전 현재 진행도와 전역 단서 아카이브를 보존하여 타이틀에서 '이어하기' 및 '격리 기록' 열람이 가능합니다.
        /// </summary>
        public void ReturnToTitleMenu(bool saveCheckpoint = true)
        {
            if (activeTransitionCoroutine != null)
            {
                StopCoroutine(activeTransitionCoroutine);
            }
            if (saveCheckpoint)
            {
                SaveCurrentCheckpoint();
            }
            if (DocumentReaderUI.Instance != null && DocumentReaderUI.Instance.CollectedClues.Count > 0)
            {
                ScotomaSaveSystem.SaveGlobalClueArchive(DocumentReaderUI.Instance.CollectedClues);
            }
            activeTransitionCoroutine = StartCoroutine(LoadCleanSceneRoutine("Main", false, false));
        }

        private IEnumerator LoadCleanSceneRoutine(string targetScene, bool lockCursorAfterLoad, bool resetReadHistory)
        {
            isTransitioning = true;
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
            BreakerPuzzleUI.Instance?.ForceCloseImmediate(false);
            Time.timeScale = 1.0f;

            yield return FadeOverlay(runtimeFadeGroup != null ? runtimeFadeGroup.alpha : 0.0f, 1.0f, 0.35f);

            runElapsedSeconds = 0.0f;
            deathCountThisRun = 0;
            hasLastClearRecord = false;
            lastArrivalViaStairwell = false;
            progress = RunProgressState.CreateInitial();
            if (resetReadHistory)
            {
                DocumentReaderUI.Instance?.ResetReadHistory();
            }
            ScotomaAudioManager.Instance?.ResetAudioState();

            AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(targetScene);
            while (asyncLoad != null && !asyncLoad.isDone)
            {
                yield return null;
            }

            if (!lockCursorAfterLoad)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            yield return FadeOverlay(1.0f, 0.0f, 0.35f);

            isTransitioning = false;
            activeTransitionCoroutine = null;
        }

        public IEnumerator PlayExternalFade(float from, float to, float duration)
        {
            yield return FadeOverlay(from, to, duration);
        }

        /// <summary>
        /// 특정 층에 처음 도달했을 때 발현되는 최소 변이 단계(0=정상, 1=점프불가, 2=점프불가+단거리 달리기 피로)를 계산합니다.
        /// </summary>
        public static int ComputeMinMutationStageForFloor(FacilityFloor floor)
        {
            if (floor >= FacilityFloor.PatientWard4F) return (int)PlayerMutationStage.Stage2_ShortSprintFatigue;
            if (floor == FacilityFloor.ExperimentLab3F) return (int)PlayerMutationStage.Stage1_NoJump;
            return (int)PlayerMutationStage.Stage0_Normal;
        }

        /// <summary>
        /// 한 번 발현된 유전자 변이는 하위 층(1F/2F/3F)으로 복귀해도 풀리지 않도록
        /// 단조 증가 최고 변이 단계와 스토리 진행 플래그를 합산해 유효 변이 단계를 반환합니다.
        /// </summary>
        public PlayerMutationStage GetEffectiveMutationStage(FacilityFloor? floorOverride = null)
        {
            FacilityFloor targetFloor = floorOverride ?? progress.CurrentFloor;
            int stage = Mathf.Clamp(progress.HighestMutationStage, 0, (int)PlayerMutationStage.Stage2_ShortSprintFatigue);
            stage = Mathf.Max(stage, ComputeMinMutationStageForFloor(targetFloor));
            stage = Mathf.Max(stage, ComputeMinMutationStageForFloor(progress.CurrentFloor));

            if (progress.HasMainEntrancePass ||
                progress.PowerState == FacilityPowerState.SecondBlackout_Emergency ||
                progress.IsEmergencyStairwellUnlocked ||
                progress.IsFloor3ColdStorageUnlocked ||
                progress.HasNecrosisSyringe ||
                progress.HasRooftopEscapeKey ||
                progress.IsMonsterDefeated ||
                progress.HasCheckedLockedRooftopDoor)
            {
                stage = Mathf.Max(stage, (int)PlayerMutationStage.Stage2_ShortSprintFatigue);
            }
            else if (progress.HasSeenFirstEncounter3F || progress.HasFloor3To4FKeycard)
            {
                stage = Mathf.Max(stage, (int)PlayerMutationStage.Stage1_NoJump);
            }

            return (PlayerMutationStage)stage;
        }

        public void PromoteHighestMutationStage(FacilityFloor floor)
        {
            int effective = (int)GetEffectiveMutationStage(floor);
            if (effective > progress.HighestMutationStage)
            {
                progress.HighestMutationStage = effective;
            }
        }

        /// <summary>
        /// 현재 활성 씬의 플레이어(변이 단계), 괴물(주사기 보유·처치 여부), 오디오, 로비 퍼즐 상태를 영구 데이터와 동기화합니다.
        /// </summary>
        public void ApplyPersistentStateToActiveScene()
        {
            PromoteHighestMutationStage(progress.CurrentFloor);
            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                player.SetMutationStage(GetEffectiveMutationStage(), false);
            }

            MonsterAI monster = FindAnyObjectByType<MonsterAI>();
            if (monster != null)
            {
                monster.PlayerHasNecrosisSyringe = progress.HasNecrosisSyringe;
            }

            if (ScotomaAudioManager.Instance != null)
            {
                bool powered = progress.PowerState == FacilityPowerState.PowerRestored;
                bool emergency = progress.PowerState == FacilityPowerState.SecondBlackout_Emergency;
                ScotomaAudioManager.Instance.SetFacilityPowerAudioState(powered, emergency);
            }
        }

        #region State Recording APIs

        public void RecordKeycardCollected(KeycardRole role)
        {
            switch (role)
            {
                case KeycardRole.Lobby1F_GateAndElevator2F:
                    progress.HasLobby1FKeycard = true;
                    break;
                case KeycardRole.Floor2_ToElevator3F:
                    progress.HasFloor2To3FKeycard = true;
                    break;
                case KeycardRole.Floor2_ObservationAccess:
                    progress.HasFloor2ObservationKeycard = true;
                    break;
                case KeycardRole.Floor3_ToElevator4F:
                    progress.HasFloor3To4FKeycard = true;
                    break;
                case KeycardRole.Floor4_MainEntrancePass:
                    progress.HasMainEntrancePass = true;
                    break;
                case KeycardRole.Rooftop_EscapeKey:
                    progress.HasRooftopEscapeKey = true;
                    break;
                case KeycardRole.Lobby1F_BasementDoorKey:
                    progress.HasBasementDoorKey = true;
                    break;
            }
            PromoteHighestMutationStage(progress.CurrentFloor);
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public int ResolveBasementKeySpawnIndex(int candidateCount)
        {
            if (candidateCount <= 0) return -1;
            if (progress.BasementKeySpawnSlot < 1 || progress.BasementKeySpawnSlot > candidateCount)
            {
                progress.BasementKeySpawnSlot = UnityEngine.Random.Range(1, candidateCount + 1);
            }
            return progress.BasementKeySpawnSlot - 1;
        }

        public int ResolveFloor4PassSpawnIndex(int candidateCount)
        {
            if (candidateCount <= 0) return -1;
            if (progress.Floor4PassSpawnSlot < 1 || progress.Floor4PassSpawnSlot > candidateCount)
            {
                progress.Floor4PassSpawnSlot = UnityEngine.Random.Range(1, candidateCount + 1);
            }
            return progress.Floor4PassSpawnSlot - 1;
        }

        public void RecordFloor3ColdStorageUnlocked()
        {
            if (progress.IsFloor3ColdStorageUnlocked) return;
            progress.IsFloor3ColdStorageUnlocked = true;
            PromoteHighestMutationStage(progress.CurrentFloor);
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordNecrosisSyringeCollected()
        {
            progress.HasNecrosisSyringe = true;
            MonsterAI monster = FindAnyObjectByType<MonsterAI>();
            if (monster != null)
            {
                monster.PlayerHasNecrosisSyringe = true;
            }
            ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_OBTAIN_NC7_SYRINGE);
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        internal bool TryRecordHelicopterRescueRequest()
        {
            if (isTransitioning || progress.CurrentFloor != FacilityFloor.ResearchLab2F ||
                progress.PowerState != FacilityPowerState.SecondBlackout_Emergency ||
                progress.HasHelicopterRescueRequest) return false;

            progress.HasHelicopterRescueRequest = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
            return true;
        }

        public void RecordPowerState(FacilityPowerState powerState)
        {
            progress.PowerState = powerState;
            if (powerState == FacilityPowerState.PowerRestored)
            {
                ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_POWER_RESTORED_1F);
            }
            else if (powerState == FacilityPowerState.SecondBlackout_Emergency)
            {
                progress.IsEmergencyStairwellUnlocked = true;
                ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_SECOND_BLACKOUT);
            }
            ScotomaSteamManager.Instance?.UpdateRichPresenceForFloor(
                progress.CurrentFloor,
                powerState == FacilityPowerState.SecondBlackout_Emergency);
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordFloor2WestResearchGateUnlocked()
        {
            if (progress.HasUnlockedFloor2WestResearchGate) return;
            progress.HasUnlockedFloor2WestResearchGate = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordFloor2EastUtilitiesGateUnlocked()
        {
            if (progress.HasUnlockedFloor2EastUtilitiesGate) return;
            progress.HasUnlockedFloor2EastUtilitiesGate = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordFloor2ResearchRoomUnlocked()
        {
            if (progress.WestRoomAccess == Floor2WestAccessStage.ResearchOpen) return;
            progress.WestRoomAccess = Floor2WestAccessStage.ResearchOpen;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordFloor2ObservationInterlockAuthorized()
        {
            if (progress.HasAuthorizedFloor2ObservationInterlock) return;
            progress.HasAuthorizedFloor2ObservationInterlock = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordFloor2IsolationSubjectReleased()
        {
            if (!progress.HasFloor2To3FKeycard || progress.HasReleasedFloor2IsolationSubject) return;
            progress.HasReleasedFloor2IsolationSubject = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        internal void RecordFloor2IsolationAccessOpened()
        {
            if (progress.HasOpenedFloor2IsolationAccess) return;
            progress.HasOpenedFloor2IsolationAccess = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        internal void RecordFloor2PreparationRoomBreached()
        {
            if (progress.HasBreachedFloor2PreparationRoom) return;
            progress.HasBreachedFloor2PreparationRoom = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        internal void RecordFloor2PursuitCheckpoint()
        {
            if (!progress.HasFloor2To3FKeycard || progress.HasReachedFloor2PursuitCheckpoint) return;
            progress.HasReachedFloor2PursuitCheckpoint = true;
            CaptureFloorEntrySnapshot();
            SaveCurrentCheckpoint();
        }

        public void RecordBasementDoorUnlocked()
        {
            progress.IsBasementDoorUnlocked = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordBasementStairCollapsed()
        {
            progress.HasBasementStairCollapsed = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordStaffGateUnlocked()
        {
            progress.IsStaffGateUnlockedAfterPower = true;
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordFirstEncounterSeen()
        {
            progress.HasSeenFirstEncounter3F = true;
            ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_SURVIVE_FIRST_ENCOUNTER);
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public void RecordMonsterDefeated()
        {
            progress.IsMonsterDefeated = true;
            ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_DEFEAT_MONSTER_4F);
            SaveCurrentCheckpoint();
            OnProgressChanged?.Invoke(progress);
        }

        public bool TryOpenRooftopHelipadDoor()
        {
            if (progress.CurrentFloor != FacilityFloor.RooftopHelipad)
            {
                return false;
            }

            if (!progress.HasRooftopEscapeKey)
            {
                progress.HasCheckedLockedRooftopDoor = true;
                ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalDenied, 0.85f);
                SaveCurrentCheckpoint();
                OnProgressChanged?.Invoke(progress);
                return false;
            }

            progress.HasEscapedRooftop = true;
            int readClues = DocumentReaderUI.Instance != null ? DocumentReaderUI.Instance.ReadDocumentCount : 0;
            lastClearRecord = ScotomaRunRanking.Evaluate(
                runElapsedSeconds,
                ScotomaUserSettings.Difficulty,
                readClues,
                ClueDocumentBinder.TotalClueCount,
                deathCountThisRun,
                progress.IsMonsterDefeated);
            hasLastClearRecord = true;
            ScotomaSaveSystem.RecordRunClear(lastClearRecord, out _);

            ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_ESCAPE_ROOFTOP);
            if (lastClearRecord.EndingType == ScotomaEndingType.TrueEnding_FullArchive)
            {
                ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_TRUE_ENDING);
            }
            if (lastClearRecord.Rank == ScotomaClearRank.S)
            {
                ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_SPEEDRUN_RANK_S);
            }
            if (lastClearRecord.Difficulty == ScotomaDifficultyLevel.Nightmare)
            {
                ScotomaSteamManager.Instance?.UnlockAchievement(ScotomaAchievementId.ACH_NIGHTMARE_CLEAR);
            }
            if (DocumentReaderUI.Instance != null && DocumentReaderUI.Instance.CollectedClues.Count > 0)
            {
                ScotomaSaveSystem.SaveGlobalClueArchive(DocumentReaderUI.Instance.CollectedClues);
            }
            ScotomaSaveSystem.DeleteCheckpoint();
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalGranted, 0.90f);
            OnProgressChanged?.Invoke(progress);
            OnRooftopEscapeEndingTriggered?.Invoke();
            return true;
        }

        #endregion

        #region Floor Travel Validation & Execution

        /// <summary>
        /// 엘리베이터를 이용한 층간 이동 가능 여부를 기획서 규칙에 따라 판정합니다.
        /// (전력 복구 상태 필수 + 층별 키카드/정문 출입증 보유 확인)
        /// </summary>
        public bool CanTravelByElevator(FacilityFloor targetFloor)
        {
            if (isTransitioning || progress.PowerState != FacilityPowerState.PowerRestored)
            {
                return false;
            }

            if (targetFloor == progress.CurrentFloor)
            {
                return false;
            }

            switch (targetFloor)
            {
                case FacilityFloor.ResearchLab2F:
                    return progress.HasLobby1FKeycard;
                case FacilityFloor.ExperimentLab3F:
                    return progress.HasFloor2To3FKeycard;
                case FacilityFloor.PatientWard4F:
                    return progress.HasFloor3To4FKeycard;
                case FacilityFloor.Lobby1F:
                    return progress.HasMainEntrancePass || progress.HasLobby1FKeycard;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 후반부 2차 정전 이후 비상 대피 프로토콜로 개방된 지상 비상계단(1F~4F~옥상) 이동 가능 여부를 판정합니다.
        /// </summary>
        public bool CanTravelByEmergencyStairwell(FacilityFloor targetFloor)
        {
            if (isTransitioning || !progress.IsEmergencyStairwellUnlocked)
            {
                return false;
            }

            return targetFloor >= FacilityFloor.Lobby1F &&
                   targetFloor <= FacilityFloor.RooftopHelipad &&
                   targetFloor != progress.CurrentFloor;
        }

        public bool TryTravelByElevator(FacilityFloor targetFloor)
        {
            if (!CanTravelByElevator(targetFloor))
            {
                return false;
            }

            StartFloorTransition(targetFloor, true);
            return true;
        }

        public bool TryTravelByEmergencyStairwell(FacilityFloor targetFloor)
        {
            if (!CanTravelByEmergencyStairwell(targetFloor))
            {
                return false;
            }

            StartFloorTransition(targetFloor, false);
            return true;
        }

        /// <summary>
        /// 대상 층의 Unity 씬이 Build Settings(또는 에디터 프로젝트 경로)에 실제 존재하는지 판별합니다.
        /// </summary>
        public bool HasSceneAvailable(FacilityFloor floor)
        {
            string sceneName = GetSceneNameForFloor(floor);
            if (string.IsNullOrWhiteSpace(sceneName)) return false;

            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                return true;
            }

#if UNITY_EDITOR
            if (HasEditorSceneFile(sceneName))
            {
                return true;
            }
#endif
            return false;
        }

#if UNITY_EDITOR
        private static bool HasEditorSceneFile(string sceneName)
        {
            string fullPath = System.IO.Path.GetFullPath(
                System.IO.Path.Combine(Application.dataPath, "_Project", "Scenes", sceneName + ".unity"));
            return System.IO.File.Exists(fullPath);
        }
#endif

        /// <summary>
        /// 현재 층에서 스토리 흐름상 다음 엘리베이터 목적지 층을 자동 계산해 이동을 시도합니다.
        /// (1F -> 2F -> 3F -> 4F -> [정문 출입증 획득 시] 1F 하강;
        ///  2층 씬이 아직 미제작인 경우 1F에서 곧바로 3F 실험실로 브리지 전환)
        /// </summary>
        public bool TryTravelToNextElevatorDestination()
        {
            FacilityFloor next = progress.CurrentFloor;
            switch (progress.CurrentFloor)
            {
                case FacilityFloor.Lobby1F:
                    if (HasSceneAvailable(FacilityFloor.ResearchLab2F))
                    {
                        next = FacilityFloor.ResearchLab2F;
                    }
                    else if (HasSceneAvailable(FacilityFloor.ExperimentLab3F) && progress.HasLobby1FKeycard)
                    {
                        // 2층 연구실 씬 미제작 단계: 1F 키카드 인증 후 3층 임상 실험실 씬으로 자동 브리지
                        progress.HasFloor2To3FKeycard = true;
                        next = FacilityFloor.ExperimentLab3F;
                    }
                    else
                    {
                        next = FacilityFloor.ResearchLab2F;
                    }
                    break;
                case FacilityFloor.ResearchLab2F:
                    next = FacilityFloor.ExperimentLab3F;
                    break;
                case FacilityFloor.ExperimentLab3F:
                    next = FacilityFloor.PatientWard4F;
                    break;
                case FacilityFloor.PatientWard4F:
                    next = FacilityFloor.Lobby1F;
                    break;
                default:
                    return false;
            }

            return TryTravelByElevator(next);
        }

        private void StartFloorTransition(FacilityFloor targetFloor, bool viaElevator)
        {
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
            if (activeTransitionCoroutine != null)
            {
                StopCoroutine(activeTransitionCoroutine);
            }
            activeTransitionCoroutine = StartCoroutine(TransitionRoutine(targetFloor, viaElevator));
        }

        private IEnumerator TransitionRoutine(FacilityFloor targetFloor, bool viaElevator)
        {
            isTransitioning = true;
            FacilityFloor previousFloor = progress.CurrentFloor;

            PlayerController currentPlayer = FindAnyObjectByType<PlayerController>();
            bool restoreMove = currentPlayer != null && currentPlayer.CanMove;
            if (currentPlayer != null)
            {
                currentPlayer.CanMove = false;
            }

            if (viaElevator)
            {
                ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.DoorSlide, 0.75f);
            }

            // 1. 암전 페이드 아웃
            yield return FadeOverlay(0.0f, 1.0f, fadeDuration);

            // 2. 층 상태 갱신 및 대상 씬이 Build Settings(또는 에디터 경로)에 존재하면 실제 씬 로드
            progress.CurrentFloor = targetFloor;
            PromoteHighestMutationStage(targetFloor);
            lastArrivalViaStairwell = !viaElevator;

            string targetSceneName = GetSceneNameForFloor(targetFloor);
            bool differentScene = !string.IsNullOrWhiteSpace(targetSceneName) &&
                                  SceneManager.GetActiveScene().name != targetSceneName;
            bool inBuildSettings = differentScene && Application.CanStreamedLevelBeLoaded(targetSceneName);

            if (inBuildSettings)
            {
                AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(targetSceneName);
                while (asyncLoad != null && !asyncLoad.isDone)
                {
                    yield return null;
                }
            }
#if UNITY_EDITOR
            else if (differentScene && HasEditorSceneFile(targetSceneName))
            {
                AsyncOperation editorLoad = EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/_Project/Scenes/" + targetSceneName + ".unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                while (editorLoad != null && !editorLoad.isDone)
                {
                    yield return null;
                }
            }
#endif
            else
            {
                // 상위 층 씬 미제작/미등록 단계에서는 현재 씬을 유지한 채 층 상태 및 변이 단계만 즉시 동기화
                PlayerController activePlayer = FindAnyObjectByType<PlayerController>();
                if (activePlayer != null)
                {
                    PlayerMutationStage effectiveStage = GetEffectiveMutationStage(targetFloor);
                    activePlayer.SetMutationStage(effectiveStage, effectiveStage > activePlayer.MutationStage);
                }
            }

            SaveCurrentCheckpoint();
            ScotomaAssetStreamingManager.Instance?.TrimUnusedMemoryAfterTransition();
            OnProgressChanged?.Invoke(progress);
            OnFloorTransitionCompleted?.Invoke(previousFloor, targetFloor);

            // 3. 페이드 인 복귀
            yield return FadeOverlay(1.0f, 0.0f, fadeDuration);

            PlayerController postPlayer = FindAnyObjectByType<PlayerController>();
            if (postPlayer != null && restoreMove)
            {
                postPlayer.CanMove = Cursor.lockState == CursorLockMode.Locked;
            }

            isTransitioning = false;
            activeTransitionCoroutine = null;
        }

        private IEnumerator FadeOverlay(float from, float to, float duration)
        {
            if (runtimeFadeGroup == null) yield break;

            float elapsed = 0.0f;
            float safeDuration = Mathf.Max(0.05f, duration);
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                runtimeFadeGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / safeDuration));
                yield return null;
            }
            runtimeFadeGroup.alpha = to;
        }

        private string GetSceneNameForFloor(FacilityFloor floor)
        {
            switch (floor)
            {
                case FacilityFloor.BasementB1:
                case FacilityFloor.Lobby1F:
                    return lobby1FSceneName;
                case FacilityFloor.ResearchLab2F:
                    return researchLab2FSceneName;
                case FacilityFloor.ExperimentLab3F:
                    return experimentLab3FSceneName;
                case FacilityFloor.PatientWard4F:
                    return patientWard4FSceneName;
                case FacilityFloor.RooftopHelipad:
                    return rooftopSceneName;
                default:
                    return lobby1FSceneName;
            }
        }

        #endregion

        /// <summary>
        /// R키 또는 ResetRun 호출 시 씬 재로드 없이 전체 층/인벤토리/진행 상태를 메모리에서 초기 상태로 리셋합니다.
        /// </summary>
        public void ResetFullRun()
        {
            if (activeTransitionCoroutine != null)
            {
                StopCoroutine(activeTransitionCoroutine);
                activeTransitionCoroutine = null;
            }

            isTransitioning = false;
            if (runtimeFadeGroup != null)
            {
                runtimeFadeGroup.alpha = 0.0f;
            }

            runElapsedSeconds = 0.0f;
            deathCountThisRun = 0;
            hasLastClearRecord = false;
            progress = RunProgressState.CreateInitial();
            DocumentReaderUI.Instance?.ResetReadHistory();
            ClueDocumentBinder.Instance?.ResetAllBoundDocuments();
            ApplyPersistentStateToActiveScene();
            OnProgressChanged?.Invoke(progress);
        }
    }
}
