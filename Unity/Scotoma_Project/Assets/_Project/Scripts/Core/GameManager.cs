using System;
using UnityEngine;
using Scotoma.Player;
using Scotoma.Monster;
using Scotoma.Interaction;
using Scotoma.UI;

namespace Scotoma.Core
{
    /// <summary>
    /// 게임 상태 머신 열거형
    /// </summary>
    public enum GameState
    {
        Ready,    // 게임 시작 대기
        Playing,  // 인게임 플레이 진행
        Paused,   // 일시 정지
        GameOver, // 사망 (괴물 피격)
        Clear     // 방폭 해치 탈출 성공
    }

    /// <summary>
    /// 단일 씬 상태 머신 통제 및 메모리 기반 무재로드 ResetRun 관리 싱글톤
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        private static GameManager instance;
        public static GameManager Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<GameManager>();
                }
                return instance;
            }
            private set => instance = value;
        }

        public event Action<GameState> OnStateChanged;
        public event Action<int> OnKeycardCountChanged;

        [Header("Game State")]
        [SerializeField] private GameState currentState = GameState.Ready;

        [Header("Entity References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private Transform monster;

        [Header("Spawn Transforms")]
        [SerializeField] private Transform playerSpawnPoint;
        [SerializeField] private Transform monsterSpawnPoint;

        [Header("Game Objectives")]
        [SerializeField] private int requiredKeycards = 3;
        [SerializeField] private int collectedKeycards = 0;

        [Header("Timers")]
        [SerializeField] private float survivalTime = 0.0f;

        private Vector3 defaultPlayerSpawnPosition = Vector3.zero;
        private Quaternion defaultPlayerSpawnRotation = Quaternion.identity;
        private Vector3 defaultMonsterSpawnPosition = Vector3.zero;
        private Quaternion defaultMonsterSpawnRotation = Quaternion.identity;
        private Keycard[] cachedKeycards;
        private BlastHatch[] cachedBlastHatches;

        public GameState CurrentState => currentState;
        public int CollectedKeycards => collectedKeycards;
        public int RequiredKeycards => requiredKeycards;
        public float SurvivalTime => survivalTime;
        public bool HasAllKeycards => collectedKeycards >= requiredKeycards;

        public PlayerController Player
        {
            get => player;
            set => player = value;
        }

        public Transform Monster
        {
            get => monster;
            set => monster = value;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            CacheSpawnPoints();
            CacheInteractables();
        }

        private void Start()
        {
            ChangeState(GameState.Ready);
        }

        private void Update()
        {
            if (currentState == GameState.Ready)
            {
                // 시작 대기 상태: Space, Enter, E, 또는 마우스 좌클릭 시 게임 시작
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0))
                {
                    StartGame();
                }
                return;
            }

            if (currentState == GameState.GameOver || currentState == GameState.Clear)
            {
                // 게임오버/클리어 상태에서 R 키 입력 시 ResetRun 메모리 즉시 재시작
                if (Input.GetKeyDown(KeyCode.R))
                {
                    ResetRun();
                    StartGame();
                }
                return;
            }

            if (currentState == GameState.Playing)
            {
                survivalTime += Time.deltaTime;
            }

            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame ||
                PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame ||
                BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame)
            {
                return;
            }

            // ESC 키로 일시정지 / 재개 토글
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (currentState == GameState.Playing)
                {
                    ChangeState(GameState.Paused);
                }
                else if (currentState == GameState.Paused)
                {
                    ChangeState(GameState.Playing);
                }
            }
        }

        private void CacheSpawnPoints()
        {
            if (playerSpawnPoint != null)
            {
                defaultPlayerSpawnPosition = playerSpawnPoint.position;
                defaultPlayerSpawnRotation = playerSpawnPoint.rotation;
            }
            else if (player != null)
            {
                defaultPlayerSpawnPosition = player.transform.position;
                defaultPlayerSpawnRotation = player.transform.rotation;
            }

            if (monsterSpawnPoint != null)
            {
                defaultMonsterSpawnPosition = monsterSpawnPoint.position;
                defaultMonsterSpawnRotation = monsterSpawnPoint.rotation;
            }
            else if (monster != null)
            {
                defaultMonsterSpawnPosition = monster.transform.position;
                defaultMonsterSpawnRotation = monster.transform.rotation;
            }
        }

        private void CacheInteractables()
        {
            cachedKeycards = FindObjectsByType<Keycard>(FindObjectsInactive.Include);
            cachedBlastHatches = FindObjectsByType<BlastHatch>(FindObjectsInactive.Include);
        }

        /// <summary>
        /// 단일 씬 상태 머신 전환
        /// </summary>
        public void ChangeState(GameState newState)
        {
            if (currentState == newState) return;

            currentState = newState;

            switch (currentState)
            {
                case GameState.Ready:
                    Time.timeScale = 1.0f;
                    SetCursorState(true);
                    if (player != null) player.CanMove = false;
                    break;

                case GameState.Playing:
                    Time.timeScale = 1.0f;
                    SetCursorState(false);
                    if (player != null) player.CanMove = true;
                    break;

                case GameState.Paused:
                    Time.timeScale = 0.0f;
                    SetCursorState(true);
                    if (player != null) player.CanMove = false;
                    break;

                case GameState.GameOver:
                    DocumentReaderUI.Instance?.ForceCloseImmediate();
                    Time.timeScale = 0.0f;
                    SetCursorState(true);
                    if (player != null) player.CanMove = false;
                    break;

                case GameState.Clear:
                    DocumentReaderUI.Instance?.ForceCloseImmediate();
                    Time.timeScale = 0.0f;
                    SetCursorState(true);
                    if (player != null) player.CanMove = false;
                    break;
            }

            OnStateChanged?.Invoke(currentState);
        }

        public void StartGame()
        {
            ChangeState(GameState.Playing);
        }

        public void TriggerGameOver()
        {
            ChangeState(GameState.GameOver);
        }

        public void TriggerVictory()
        {
            ChangeState(GameState.Clear);
        }

        /// <summary>
        /// 키카드 수집 처리
        /// </summary>
        public void AddKeycard()
        {
            collectedKeycards++;
            OnKeycardCountChanged?.Invoke(collectedKeycards);
        }

        /// <summary>
        /// 씬 무재로드(No SceneManager.LoadScene) 메모리 상 즉시 재시작
        /// </summary>
        public void ResetRun()
        {
            // 1. 플레이어 위치, 회전, 피로도 초기화
            if (player != null)
            {
                player.ResetPlayer(defaultPlayerSpawnPosition, defaultPlayerSpawnRotation);
            }

            // 2. 괴물 위치, 회전 및 AI 상태 초기화
            if (monster != null)
            {
                MonsterAI monsterAI = monster.GetComponent<MonsterAI>();
                if (monsterAI != null)
                {
                    monsterAI.ResetMonster(defaultMonsterSpawnPosition, defaultMonsterSpawnRotation);
                }
                else
                {
                    monster.position = defaultMonsterSpawnPosition;
                    monster.rotation = defaultMonsterSpawnRotation;
                }
            }

            // 3. 키카드 및 방폭 해치 메모리 상 초기 상태 복구
            if (cachedKeycards == null || cachedKeycards.Length == 0)
            {
                CacheInteractables();
            }

            if (cachedKeycards != null)
            {
                for (int i = 0; i < cachedKeycards.Length; i++)
                {
                    if (cachedKeycards[i] != null)
                    {
                        cachedKeycards[i].ResetInteractable();
                    }
                }
            }

            if (cachedBlastHatches != null)
            {
                for (int i = 0; i < cachedBlastHatches.Length; i++)
                {
                    if (cachedBlastHatches[i] != null)
                    {
                        cachedBlastHatches[i].ResetInteractable();
                    }
                }
            }

            // 4. 게임 목표, 단서 열람 이력 및 타이머 리셋
            collectedKeycards = 0;
            survivalTime = 0.0f;
            DocumentReaderUI.Instance?.ResetReadHistory();
            ClueDocumentBinder.Instance?.ResetAllBoundDocuments();
            OnKeycardCountChanged?.Invoke(collectedKeycards);

            // 5. 상태를 Ready로 원복 (재도전 준비 완료)
            ChangeState(GameState.Ready);
        }

        private void SetCursorState(bool unlocked)
        {
            Cursor.lockState = unlocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = unlocked;
        }
    }
}
