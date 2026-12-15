using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;
using Scotoma.UI;
using Scotoma.Core;
using Scotoma.Monster;
using Scotoma.Player;

namespace Scotoma.Audio
{
    /// <summary>
    /// 스코토마 인게임 효과음 식별자 열거형
    /// </summary>
    public enum ScotomaSfxId
    {
        FootstepTile = 0,
        FootstepMetal = 1,
        LandingThud = 2,
        LegStiffnessGrunt = 3,
        KeycardPickup = 4,
        TerminalGranted = 5,
        TerminalDenied = 6,
        DoorSlide = 7,
        StairCollapse = 8,
        GeneratorStartup = 9,
        PowerDownBlackout = 10,
        ElectricSpark = 11,
        FirstEncounterStinger = 12,
        SyringeInjectDefeat = 13,
        FootstepConcrete = 14,
        FootstepMat = 15,
        JumpTakeoff = 16,
        BumpWallConcrete = 17,
        BumpMetal = 18,
        BumpGlass = 19,
        BumpFurniture = 20,
        PaperRustle = 21,
        BreakerToggle = 22,
        BreakerTrip = 23,
        MonsterFootstep = 24,
        MonsterBreath = 25,
        HeliTakeoff = 26,
        MonsterHideBreath,
        MonsterSearchScuff,
        MonsterAlertInhale,
        MonsterDoorRattle,
        MonsterDragShort,
        MonsterDragLong,
        MonsterKickImpact,
        MonsterDoorBreath,
        MonsterCaptureGrab,
        MonsterCaptureShock
    }

    /// <summary>
    /// ObjectPool 기반 3D 공간 음향, 환경 앰비언스, 플레이어 생체음(심장박동/이명) 및
    /// 외부 오디오 에셋 미연결 시 절차적 사운드 폴백을 제공하는 중앙 오디오 매니저.
    /// 원본 씬(.unity) 수정 없이 런타임 자동 부트스트랩 및 PlayerPrefs 볼륨 저장을 지원합니다.
    /// </summary>
    public sealed class ScotomaAudioManager : MonoBehaviour
    {
        private const string PrefMasterVolume = "Scotoma_MasterVolume";
        private const string PrefSfxVolume = "Scotoma_SfxVolume";
        private const string PrefAmbienceVolume = "Scotoma_AmbienceVolume";
        private const string AudioMixerResourcePath = "Audio/ScotomaAudioMixer";
        private const string LoopsResourcePrefix = "Audio/Loops/";
        private const string SfxResourcePrefix = "Audio/SFX/";
        private const int SynthSampleRate = 22050;
        private const int SfxCount = (int)ScotomaSfxId.MonsterCaptureShock + 1;
        private const int TwoDOneShotPoolSize = 4;

        private static ScotomaAudioManager instance;
        private bool captureAmbienceDucked;
        public static ScotomaAudioManager Instance => instance;

        /// <summary>
        /// 접근성 환경음 자막(CC, G3-06) 연동용 0-GC 이벤트: (sfxId, worldPosition, isSpatial3D).
        /// </summary>
        public static event Action<ScotomaSfxId, Vector3, bool> OnCaptionableSfxPlayed;

        [Header("AudioMixer Bus Routing (G2-03)")]
        [SerializeField] private AudioMixer audioMixer;
        private AudioMixerGroup masterMixerGroup;
        private AudioMixerGroup ambienceMixerGroup;
        private AudioMixerGroup sfxMixerGroup;
        private AudioMixerGroup uiMixerGroup;
        private AudioMixerGroup bioMixerGroup;
        private bool mixerParametersBound = false;

        [Header("Volume Settings (Saved via PlayerPrefs)")]
        [SerializeField, Range(0.0f, 1.0f)] private float masterVolume = 0.85f;
        [SerializeField, Range(0.0f, 1.0f)] private float sfxVolume = 0.90f;
        [SerializeField, Range(0.0f, 1.0f)] private float ambienceVolume = 0.65f;

        [Header("Custom AudioClips (Optional Overrides — Auto-Loads 48kHz Mastered Resources)")]
        [SerializeField] private AudioClip blackoutAmbienceClip;
        [SerializeField] private AudioClip poweredAmbienceClip;
        [SerializeField] private AudioClip rooftopAmbienceClip;
        [SerializeField] private AudioClip heartbeatLoopClip;
        [SerializeField] private AudioClip tinnitusLoopClip;
        [SerializeField] private AudioClip footstepTileClip;
        [SerializeField] private AudioClip footstepMetalClip;
        [SerializeField] private AudioClip footstepConcreteClip;
        [SerializeField] private AudioClip footstepMatClip;
        [SerializeField] private AudioClip jumpTakeoffClip;
        [SerializeField] private AudioClip landingThudClip;
        [SerializeField] private AudioClip bumpWallConcreteClip;
        [SerializeField] private AudioClip bumpMetalClip;
        [SerializeField] private AudioClip bumpGlassClip;
        [SerializeField] private AudioClip bumpFurnitureClip;
        [SerializeField] private AudioClip paperRustleClip;
        [SerializeField] private AudioClip legStiffnessClip;
        [SerializeField] private AudioClip keycardPickupClip;
        [SerializeField] private AudioClip terminalGrantedClip;
        [SerializeField] private AudioClip terminalDeniedClip;
        [SerializeField] private AudioClip doorSlideClip;
        [SerializeField] private AudioClip stairCollapseClip;
        [SerializeField] private AudioClip generatorStartupClip;
        [SerializeField] private AudioClip powerDownBlackoutClip;
        [SerializeField] private AudioClip electricSparkClip;
        [SerializeField] private AudioClip firstEncounterStingerClip;
        [SerializeField] private AudioClip syringeInjectDefeatClip;
        [SerializeField] private AudioClip breakerToggleClip;
        [SerializeField] private AudioClip breakerTripClip;
        [SerializeField] private AudioClip monsterFootstepClip;
        [SerializeField] private AudioClip monsterBreathClip;
        [SerializeField] private AudioClip heliTakeoffClip;

        private readonly AudioSource[] oneShot2DSources = new AudioSource[TwoDOneShotPoolSize];
        private int next2DSourceIndex = 0;
        private AudioSource uiAndPlayer2DSource;
        private AudioSource uiIgnorePauseSource;
        private AudioSource blackoutAmbienceSource;
        private AudioSource poweredAmbienceSource;
        private AudioSource rooftopAmbienceSource;
        private AudioSource heartbeatSource;
        private AudioSource tinnitusSource;
        private AudioSource intermittentMusicSource;
        private ScotomaIntermittentMusic intermittentMusic;
        private PlayerController musicLobbyPlayer;
        private float nextMusicPlayerLookup;
        private AudioReverbZone sceneReverbZone;

        private ObjectPool<AudioSource> spatialSourcePool;
        private readonly List<ActiveSpatialEntry> activeSpatialSources = new List<ActiveSpatialEntry>(16);
        private readonly AudioClip[] resolvedSfxClips = new AudioClip[SfxCount];
        private readonly AudioClip[][] footstepVariants = new AudioClip[4][];
        private readonly int[] lastFootstepVariant = { -1, -1, -1, -1 };
        private readonly List<AudioClip> generatedFallbackClips = new List<AudioClip>(20);

        private float targetPoweredBlend = 0.0f;
        private float currentPoweredBlend = 0.0f;
        private float targetRooftopBlend = 0.0f;
        private float currentRooftopBlend = 0.0f;
        private float targetHeartbeatIntensity = 0.0f;
        private float targetTinnitusIntensity = 0.0f;
        private float targetTinnitusPan = 0.0f;
        private bool isEmergencyBlackout = false;
        private bool isWorldAudioPaused = false;
        private bool disposed = false;

        public bool IsWorldAudioPaused => isWorldAudioPaused;
        public AudioMixer ActiveAudioMixer => audioMixer;
        public AudioMixerGroup MasterMixerGroup => masterMixerGroup;
        public AudioMixerGroup AmbienceMixerGroup => ambienceMixerGroup;
        public AudioMixerGroup SfxMixerGroup => sfxMixerGroup;
        public AudioMixerGroup UiMixerGroup => uiMixerGroup;
        public AudioMixerGroup BioMixerGroup => bioMixerGroup;
        public bool IsMixerParametersBound => mixerParametersBound;
        public float EffectiveSfxBusGain => mixerParametersBound ? 1.0f : (sfxVolume * masterVolume);
        public float TargetTinnitusPan => targetTinnitusPan;
        public float CurrentTinnitusPan => tinnitusSource != null ? tinnitusSource.panStereo : 0.0f;

        public AudioClip GetSfxClip(ScotomaSfxId sfxId)
        {
            return GetResolvedSfxClip(sfxId);
        }

        private struct ActiveSpatialEntry
        {
            public AudioSource Source;
            public float ReleaseTime;
        }

        public float MasterVolume
        {
            get => masterVolume;
            set
            {
                masterVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefMasterVolume, masterVolume);
                ApplyLoopVolumes();
            }
        }

        public float SfxVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefSfxVolume, sfxVolume);
                ApplyLoopVolumes();
            }
        }

        public float AmbienceVolume
        {
            get => ambienceVolume;
            set
            {
                ambienceVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefAmbienceVolume, ambienceVolume);
                ApplyLoopVolumes();
            }
        }

        /// <summary>
        /// 원본 씬 파일(.unity)을 수정하지 않고 플레이 모드 진입 시 오디오 매니저를 자동 생성합니다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureAudioManager()
        {
            if (instance != null) return;

            ScotomaAudioManager existing = FindAnyObjectByType<ScotomaAudioManager>();
            if (existing != null)
            {
                instance = existing;
                return;
            }

            GameObject host = new GameObject("Scotoma_AudioManager");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<ScotomaAudioManager>();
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

            LoadSavedVolumes();
            ResolveAudioMixerAndGroups();
            BuildAudioSourcesAndPool();
            ResolveOrSynthesizeAllClips();
            StartAmbienceLoops();
            ApplyMixerVolumes();
            ConfigureSceneReverbZone(SceneManager.GetActiveScene());
            ResetMusicForScene(SceneManager.GetActiveScene());
        }

        private void Start()
        {
            // Unity는 Awake() 내 AudioMixer.SetFloat() 호출을 스냅샷 초기화로 덮어쓸 수 있으므로 Start()에서 한 번 더 확정 적용
            ApplyMixerVolumes();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // 영속 오디오 매니저가 이전 층의 시야 위험 방향을 물려주지 않도록 초기화.
            targetHeartbeatIntensity = 0.0f;
            targetTinnitusIntensity = 0.0f;
            targetTinnitusPan = 0.0f;
            if (heartbeatSource != null) heartbeatSource.volume = 0.0f;
            if (tinnitusSource != null)
            {
                tinnitusSource.volume = 0.0f;
                tinnitusSource.panStereo = 0.0f;
            }
            ConfigureSceneReverbZone(scene);
            SetRooftopAmbienceActive(scene.name == "Rooftop_Helipad");
            ResetMusicForScene(scene);
        }

        private void ResolveAudioMixerAndGroups()
        {
            if (audioMixer == null)
            {
                audioMixer = Resources.Load<AudioMixer>(AudioMixerResourcePath);
            }
            if (audioMixer == null)
            {
                mixerParametersBound = false;
                return;
            }

            masterMixerGroup = FindMixerGroup("Master");
            ambienceMixerGroup = FindMixerGroup("Ambience") ?? masterMixerGroup;
            sfxMixerGroup = FindMixerGroup("SFX") ?? masterMixerGroup;
            uiMixerGroup = FindMixerGroup("UI") ?? sfxMixerGroup;
            bioMixerGroup = FindMixerGroup("Bio") ?? ambienceMixerGroup;

            mixerParametersBound = audioMixer.GetFloat("MasterVol", out _) ||
                                   audioMixer.GetFloat("SfxVol", out _) ||
                                   audioMixer.GetFloat("AmbienceVol", out _);
        }

        private AudioMixerGroup FindMixerGroup(string groupName)
        {
            if (audioMixer == null) return null;
            AudioMixerGroup[] groups = audioMixer.FindMatchingGroups(groupName);
            return (groups != null && groups.Length > 0) ? groups[0] : null;
        }

        private static float LinearToDecibel(float linear)
        {
            return linear <= 0.0001f ? -80.0f : Mathf.Clamp(20.0f * Mathf.Log10(linear), -80.0f, 0.0f);
        }

        private void ApplyMixerVolumes()
        {
            if (audioMixer == null || !mixerParametersBound) return;
            audioMixer.SetFloat("MasterVol", LinearToDecibel(masterVolume));
            audioMixer.SetFloat("SfxVol", LinearToDecibel(sfxVolume));
            audioMixer.SetFloat("AmbienceVol", LinearToDecibel(ambienceVolume));
            audioMixer.SetFloat("UiVol", LinearToDecibel(sfxVolume));
            audioMixer.SetFloat("BioVol", LinearToDecibel(sfxVolume));
        }

        private void ConfigureSceneReverbZone(Scene scene)
        {
            if (scene.name == "Main")
            {
                if (sceneReverbZone != null) sceneReverbZone.enabled = false;
                return;
            }

            if (sceneReverbZone == null)
            {
                GameObject rvObj = new GameObject("Scotoma_Global_ReverbZone");
                rvObj.transform.SetParent(transform, false);
                sceneReverbZone = rvObj.AddComponent<AudioReverbZone>();
                sceneReverbZone.minDistance = 240.0f;
                sceneReverbZone.maxDistance = 320.0f;
            }

            sceneReverbZone.enabled = true;
            if (scene.name == "Rooftop_Helipad")
            {
                sceneReverbZone.reverbPreset = AudioReverbPreset.Plain;
            }
            else if (scene.name == "Entrance_Lobby")
            {
                sceneReverbZone.reverbPreset = AudioReverbPreset.Hallway;
            }
            else
            {
                sceneReverbZone.reverbPreset = AudioReverbPreset.StoneCorridor;
            }
        }

        private void OnDestroy()
        {
            disposed = true;
            if (isWorldAudioPaused)
            {
                AudioListener.pause = false;
                isWorldAudioPaused = false;
            }
            if (instance == this)
            {
                instance = null;
            }

            spatialSourcePool?.Dispose();

            for (int i = 0; i < generatedFallbackClips.Count; i++)
            {
                if (generatedFallbackClips[i] != null)
                {
                    Destroy(generatedFallbackClips[i]);
                }
            }
            generatedFallbackClips.Clear();
        }

        private void Update()
        {
            // 일시정지·문서 열람·창 포커스 이탈 시 AudioListener.pause를 연동해 고주파 이명음과 앰비언스를 정지(G2-09)
            // 단, 인게임 단서 열람 중에는 이미 재생 중인 배경 음악(Audio_BGM_Intermittent)만 끊기지 않고 유지한다.
            bool keepBgmDuringDocumentRead = DocumentReaderUI.IsReading && !PauseAndOptionsUI.IsOpen && !InventoryUI.IsOpen && Application.isFocused;
            bool shouldPauseWorldAudio = PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || InventoryUI.IsOpen || !Application.isFocused;
            if (intermittentMusicSource != null)
            {
                bool allowBgmThroughPause = keepBgmDuringDocumentRead && intermittentMusic != null && intermittentMusic.IsPlaying;
                if (intermittentMusicSource.ignoreListenerPause != allowBgmThroughPause)
                {
                    intermittentMusicSource.ignoreListenerPause = allowBgmThroughPause;
                }
            }
            if (shouldPauseWorldAudio != isWorldAudioPaused)
            {
                isWorldAudioPaused = shouldPauseWorldAudio;
                AudioListener.pause = isWorldAudioPaused;
            }
            if (isWorldAudioPaused)
            {
                if (keepBgmDuringDocumentRead)
                {
                    UpdateIntermittentMusic(Time.unscaledDeltaTime, true);
                }
                return;
            }

            float dt = Time.unscaledDeltaTime;

            // 1. 3D 공간 AudioSource 풀 반환 처리 (역순 순회, GC 0바이트)
            float now = Time.unscaledTime;
            for (int i = activeSpatialSources.Count - 1; i >= 0; i--)
            {
                if (now >= activeSpatialSources[i].ReleaseTime || !activeSpatialSources[i].Source.isPlaying)
                {
                    AudioSource src = activeSpatialSources[i].Source;
                    activeSpatialSources.RemoveAt(i);
                    spatialSourcePool.Release(src);
                }
            }

            // 2. 정전 앰비언스 <-> 전력 복구 형광등 험 / 옥상 헬기장 크로스페이드
            bool ambDirty = false;
            if (Mathf.Abs(currentPoweredBlend - targetPoweredBlend) > 0.002f)
            {
                currentPoweredBlend = Mathf.MoveTowards(currentPoweredBlend, targetPoweredBlend, dt * 0.9f);
                ambDirty = true;
            }
            if (Mathf.Abs(currentRooftopBlend - targetRooftopBlend) > 0.002f)
            {
                currentRooftopBlend = Mathf.MoveTowards(currentRooftopBlend, targetRooftopBlend, dt * 0.85f);
                ambDirty = true;
            }
            if (ambDirty)
            {
                ApplyAmbienceVolumes();
            }

            // 3. 플레이어 심장박동 및 측면 시야 노출 이명음 부드러운 보간
            UpdateContinuousBioAudio(dt);
            UpdateIntermittentMusic(dt);
        }

        private void ResetMusicForScene(Scene scene)
        {
            intermittentMusic?.SetScene(scene.name);
            musicLobbyPlayer = null;
            nextMusicPlayerLookup = 0f;
        }

        private void UpdateIntermittentMusic(float dt, bool readingDocument = false)
        {
            if (intermittentMusic == null) return;
            bool inBasement = false;
            if (!readingDocument && intermittentMusic.InLobby)
            {
                // Lobby and B1 share one scene. Cache the player rather than searching per frame.
                if (musicLobbyPlayer == null && Time.unscaledTime >= nextMusicPlayerLookup)
                {
                    musicLobbyPlayer = FindAnyObjectByType<PlayerController>();
                    nextMusicPlayerLookup = Time.unscaledTime + 1f;
                }
                if (musicLobbyPlayer != null)
                {
                    Vector3 position = musicLobbyPlayer.transform.position;
                    inBasement = position.y < -1.8f && position.x <= -10f;
                }
            }

            FloorScenarioController scenario = FloorScenarioController.Instance;
            MonsterAI monster = scenario != null ? scenario.ActiveMonster : null;
            bool threat = !readingDocument && (
                (scenario != null && scenario.IsCaptureFramingActive) ||
                (monster != null && monster.isActiveAndEnabled && monster.CurrentState == MonsterState.Chasing));
            float gain = mixerParametersBound ? 1f : ambienceVolume * masterVolume;
            intermittentMusic.Tick(dt, inBasement, threat, !readingDocument && BreakerPuzzleUI.IsOpen, gain, readingDocument);
        }

        private void LoadSavedVolumes()
        {
            masterVolume = SanitizeVolume(PlayerPrefs.GetFloat(PrefMasterVolume, masterVolume), 0.85f);
            sfxVolume = SanitizeVolume(PlayerPrefs.GetFloat(PrefSfxVolume, sfxVolume), 0.90f);
            ambienceVolume = SanitizeVolume(PlayerPrefs.GetFloat(PrefAmbienceVolume, ambienceVolume), 0.65f);
        }

        private static float SanitizeVolume(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return Mathf.Clamp01(value);
        }

        private void BuildAudioSourcesAndPool()
        {
            // PlayOneShot은 AudioSource.volume * volumeScale로 곱해지므로 2D SFX 소스는 반드시 volume = 1.0f로 유지
            for (int i = 0; i < TwoDOneShotPoolSize; i++)
            {
                AudioSource src2D = CreateLoopOr2DSource("Audio_2D_SFX_" + i, false, 0.0f, sfxMixerGroup);
                src2D.volume = 1.0f;
                oneShot2DSources[i] = src2D;
            }
            uiAndPlayer2DSource = oneShot2DSources[0];

            // 일시정지·문서 열람 중에도 종이 넘김·단말 클릭 피드백만 정상 출력하는 전용 UI 2D 채널 (G2-09)
            uiIgnorePauseSource = CreateLoopOr2DSource("Audio_2D_UI_IgnorePause", false, 0.0f, uiMixerGroup);
            uiIgnorePauseSource.volume = 1.0f;
            uiIgnorePauseSource.ignoreListenerPause = true;

            blackoutAmbienceSource = CreateLoopOr2DSource("Audio_Ambience_Blackout", true, 0.0f, ambienceMixerGroup);
            poweredAmbienceSource = CreateLoopOr2DSource("Audio_Ambience_Powered", true, 0.0f, ambienceMixerGroup);
            rooftopAmbienceSource = CreateLoopOr2DSource("Audio_Ambience_Rooftop", true, 0.0f, ambienceMixerGroup);
            heartbeatSource = CreateLoopOr2DSource("Audio_Bio_Heartbeat", true, 0.0f, bioMixerGroup);
            tinnitusSource = CreateLoopOr2DSource("Audio_Bio_Tinnitus", true, 0.0f, bioMixerGroup);
            intermittentMusicSource = CreateLoopOr2DSource("Audio_BGM_Intermittent", false, 0.0f, ambienceMixerGroup);
            intermittentMusic = new ScotomaIntermittentMusic(intermittentMusicSource);

            spatialSourcePool = new ObjectPool<AudioSource>(
                CreatePooledSpatialSource,
                OnTakeSpatialSource,
                OnReleaseSpatialSource,
                OnDestroySpatialSource,
                true,
                6,
                16);

            // 초기 풀 워밍 (런타임 스파이크 방지)
            AudioSource warm = spatialSourcePool.Get();
            spatialSourcePool.Release(warm);
        }

        private AudioSource CreateLoopOr2DSource(string childName, bool loop, float spatialBlend, AudioMixerGroup mixerGroup = null)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);

            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = spatialBlend;
            src.volume = 0.0f;
            src.outputAudioMixerGroup = mixerGroup;
            return src;
        }

        private AudioSource CreatePooledSpatialSource()
        {
            GameObject go = new GameObject("Pooled_3D_AudioSource");
            go.transform.SetParent(transform, false);

            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.5f;
            src.maxDistance = 24.0f;
            src.dopplerLevel = 0.0f;
            src.outputAudioMixerGroup = sfxMixerGroup;
            return src;
        }

        private static void OnTakeSpatialSource(AudioSource src)
        {
            if (src != null) src.gameObject.SetActive(true);
        }

        private static void OnReleaseSpatialSource(AudioSource src)
        {
            if (src == null) return;
            src.Stop();
            src.clip = null;
            src.gameObject.SetActive(false);
        }

        private static void OnDestroySpatialSource(AudioSource src)
        {
            if (src != null) Destroy(src.gameObject);
        }

        private void StartAmbienceLoops()
        {
            if (blackoutAmbienceSource != null && blackoutAmbienceClip != null)
            {
                blackoutAmbienceSource.clip = blackoutAmbienceClip;
                blackoutAmbienceSource.Play();
            }

            if (poweredAmbienceSource != null && poweredAmbienceClip != null)
            {
                poweredAmbienceSource.clip = poweredAmbienceClip;
                poweredAmbienceSource.Play();
            }

            if (rooftopAmbienceSource != null && rooftopAmbienceClip != null)
            {
                rooftopAmbienceSource.clip = rooftopAmbienceClip;
                rooftopAmbienceSource.Play();
            }

            if (heartbeatSource != null && heartbeatLoopClip != null)
            {
                heartbeatSource.clip = heartbeatLoopClip;
                heartbeatSource.Play();
            }

            if (tinnitusSource != null && tinnitusLoopClip != null)
            {
                tinnitusSource.clip = tinnitusLoopClip;
                tinnitusSource.Play();
            }

            ApplyLoopVolumes();
        }

        /// <summary>
        /// 전력 상태(1차 정전 / 전력 복구 / 2차 비상 정전)에 맞춰 환경 앰비언스 배합을 전환합니다.
        /// </summary>
        public void SetFacilityPowerAudioState(bool isPowerRestored, bool emergencyBlackout = false)
        {
            isEmergencyBlackout = emergencyBlackout;
            targetPoweredBlend = isPowerRestored ? 1.0f : 0.0f;
            ApplyAmbienceVolumes();
        }

        /// <summary>
        /// 옥상 헬기장 씬 진입 시 강풍·헬기 로터 48kHz 스테레오 앰비언스를 활성화합니다.
        /// </summary>
        public void SetRooftopAmbienceActive(bool active)
        {
            targetRooftopBlend = active ? 1.0f : 0.0f;
            ApplyAmbienceVolumes();
        }

        /// <summary>
        /// 플레이어의 현기증/호흡곤란 강도(0~1)와 괴물 측면 시야 노출 경계 위험도(0~1)에 따라
        /// 심장박동 및 신경성 이명 루프의 목표 강도를 갱신합니다.
        /// </summary>
        public void SetPlayerBioAudioIntensity(float dizzinessIntensity, float sideExposureDanger, float listenerCrossY = 0.0f)
        {
            targetHeartbeatIntensity = Mathf.Clamp01(Mathf.Max(dizzinessIntensity, sideExposureDanger * 0.85f));
            targetTinnitusIntensity = Mathf.Clamp01(sideExposureDanger);
            // 위험 신호의 좌우감은 주되, 한쪽 귀를 완전히 소거하거나 기존 최대 음량을 높이지 않는다.
            targetTinnitusPan = targetTinnitusIntensity > 0.05f && !float.IsNaN(listenerCrossY)
                ? Mathf.Clamp(listenerCrossY, -1.0f, 1.0f) * 0.8f
                : 0.0f;
        }

        /// <summary>
        /// 2D 플레이어/UI 효과음을 즉시 재생합니다 (GC 0바이트, 다중 채널 라운드로빈 및 일시정지 중 UI 채널 분리).
        /// </summary>
        public void PlaySfx2D(ScotomaSfxId sfxId, float volumeScale = 1.0f, float pitchMin = 0.96f, float pitchMax = 1.04f)
        {
            if (disposed || uiAndPlayer2DSource == null) return;

            AudioClip clip = ResolvePlaybackSfxClip(sfxId);
            if (clip == null) return;

            float busGain = mixerParametersBound ? 1.0f : (sfxVolume * masterVolume);
            float finalVol = Mathf.Clamp01(volumeScale * busGain);
            if (finalVol <= 0.001f) return;

            bool isUiSafeSfx = sfxId == ScotomaSfxId.PaperRustle ||
                               sfxId == ScotomaSfxId.TerminalGranted ||
                               sfxId == ScotomaSfxId.TerminalDenied ||
                               sfxId == ScotomaSfxId.BreakerToggle ||
                               sfxId == ScotomaSfxId.BreakerTrip;

            AudioSource src;
            if (isUiSafeSfx && uiIgnorePauseSource != null)
            {
                src = uiIgnorePauseSource;
            }
            else if (isWorldAudioPaused)
            {
                return;
            }
            else
            {
                src = oneShot2DSources[next2DSourceIndex];
                next2DSourceIndex = (next2DSourceIndex + 1) % TwoDOneShotPoolSize;
                if (src == null) src = uiAndPlayer2DSource;
            }

            src.volume = 1.0f;
            src.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
            src.PlayOneShot(clip, finalVol);

            if (!isUiSafeSfx)
            {
                OnCaptionableSfxPlayed?.Invoke(sfxId, Vector3.zero, false);
            }
        }

        /// <summary>
        /// 월드 좌표에서 ObjectPool 기반 3D 공간 효과음을 재생합니다 (GC 0바이트).
        /// </summary>
        public void PlaySfx3D(ScotomaSfxId sfxId, Vector3 worldPosition, float volumeScale = 1.0f,
            float maxDistance = 22.0f, float pitchMin = 0.95f, float pitchMax = 1.05f, float minDistance = 1.5f)
        {
            if (disposed || isWorldAudioPaused || spatialSourcePool == null) return;

            AudioClip clip = ResolvePlaybackSfxClip(sfxId);
            if (clip == null) return;

            float busGain = mixerParametersBound ? 1.0f : (sfxVolume * masterVolume);
            float finalVol = Mathf.Clamp01(volumeScale * busGain);
            if (finalVol <= 0.001f) return;

            AudioSource src = spatialSourcePool.Get();
            src.transform.position = worldPosition;
            src.clip = clip;
            src.volume = finalVol;
            src.maxDistance = Mathf.Max(4.0f, maxDistance);
            src.minDistance = Mathf.Clamp(minDistance, 0.01f, src.maxDistance);
            src.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
            src.Play();

            float duration = clip.length / Mathf.Max(0.25f, src.pitch);
            activeSpatialSources.Add(new ActiveSpatialEntry
            {
                Source = src,
                ReleaseTime = Time.unscaledTime + duration + 0.05f
            });

            OnCaptionableSfxPlayed?.Invoke(sfxId, worldPosition, true);
        }

        /// <summary>
        /// R키 초기화 시 진행 중인 3D 효과음 및 생체 긴장 루프를 초기 상태로 정리합니다.
        /// </summary>
        public void ResetAudioState()
        {
            captureAmbienceDucked = false;
            targetHeartbeatIntensity = 0.0f;
            targetTinnitusIntensity = 0.0f;
            targetTinnitusPan = 0.0f;
            targetPoweredBlend = 0.0f;
            currentPoweredBlend = 0.0f;
            targetRooftopBlend = 0.0f;
            currentRooftopBlend = 0.0f;
            isEmergencyBlackout = false;

            for (int i = activeSpatialSources.Count - 1; i >= 0; i--)
            {
                spatialSourcePool.Release(activeSpatialSources[i].Source);
            }
            activeSpatialSources.Clear();

            if (heartbeatSource != null) heartbeatSource.volume = 0.0f;
            if (tinnitusSource != null)
            {
                tinnitusSource.volume = 0.0f;
                tinnitusSource.panStereo = 0.0f;
            }
            ApplyAmbienceVolumes();
        }

        private static int FootstepSurfaceIndex(ScotomaSfxId id)
        {
            switch (id)
            {
                case ScotomaSfxId.FootstepTile: return 0;
                case ScotomaSfxId.FootstepMetal: return 1;
                case ScotomaSfxId.FootstepConcrete: return 2;
                case ScotomaSfxId.FootstepMat: return 3;
                default: return -1;
            }
        }

        private void LoadFootstepVariants(ScotomaSfxId id, string surface)
        {
            int index = FootstepSurfaceIndex(id);
            AudioClip[] variants = Resources.LoadAll<AudioClip>(SfxResourcePrefix + "Footsteps/" + surface);
            footstepVariants[index] = variants;
            if (variants.Length > 0)
            {
                resolvedSfxClips[(int)id] = variants[0];
            }
        }

        private AudioClip ResolvePlaybackSfxClip(ScotomaSfxId id)
        {
            int surface = FootstepSurfaceIndex(id);
            if (surface < 0 || footstepVariants[surface] == null || footstepVariants[surface].Length < 2)
            {
                return GetResolvedSfxClip(id);
            }

            AudioClip[] choices = footstepVariants[surface];
            int previous = lastFootstepVariant[surface];
            int next = UnityEngine.Random.Range(0, previous < 0 ? choices.Length : choices.Length - 1);
            if (previous >= 0 && next >= previous) next++;
            lastFootstepVariant[surface] = next;
            return choices[next];
        }

        private AudioClip GetResolvedSfxClip(ScotomaSfxId sfxId)
        {
            int idx = (int)sfxId;
            if (idx < 0 || idx >= resolvedSfxClips.Length) return null;
            return resolvedSfxClips[idx];
        }

        private void ApplyLoopVolumes()
        {
            ApplyMixerVolumes();
            ApplyAmbienceVolumes();
        }

        private void ApplyAmbienceVolumes()
        {
            float baseAmb = mixerParametersBound ? 1.0f : (ambienceVolume * masterVolume);
            if (captureAmbienceDucked) baseAmb *= 0.28f;
            float indoorScale = 1.0f - currentRooftopBlend;

            if (blackoutAmbienceSource != null)
            {
                float emergencyBoost = isEmergencyBlackout ? 1.25f : 1.0f;
                blackoutAmbienceSource.volume = Mathf.Clamp01((1.0f - currentPoweredBlend) * 0.42f * emergencyBoost * baseAmb * indoorScale);
                blackoutAmbienceSource.pitch = isEmergencyBlackout ? 0.88f : 1.0f;
            }

            if (poweredAmbienceSource != null)
            {
                poweredAmbienceSource.volume = Mathf.Clamp01(currentPoweredBlend * 0.34f * baseAmb * indoorScale);
            }

            if (rooftopAmbienceSource != null)
            {
                rooftopAmbienceSource.volume = Mathf.Clamp01(currentRooftopBlend * 0.62f * baseAmb);
            }
        }

        internal void SetCaptureAmbienceDucked(bool ducked)
        {
            captureAmbienceDucked = ducked;
            ApplyAmbienceVolumes();
        }

        private void UpdateContinuousBioAudio(float dt)
        {
            float bioScale = mixerParametersBound ? 1.0f : (sfxVolume * masterVolume);

            if (heartbeatSource != null)
            {
                float targetHeartVol = targetHeartbeatIntensity > 0.02f
                    ? Mathf.Clamp01(targetHeartbeatIntensity * 0.65f * bioScale)
                    : 0.0f;
                if (Mathf.Abs(heartbeatSource.volume - targetHeartVol) > 0.002f)
                {
                    heartbeatSource.volume = Mathf.MoveTowards(heartbeatSource.volume, targetHeartVol, dt * 1.6f);
                }
                heartbeatSource.pitch = Mathf.Lerp(0.95f, 1.32f, targetHeartbeatIntensity);
                heartbeatSource.panStereo = Mathf.MoveTowards(heartbeatSource.panStereo, targetTinnitusPan * 0.30f, dt * 3.0f);
            }

            if (tinnitusSource != null)
            {
                float targetTinVol = targetTinnitusIntensity > 0.05f
                    ? Mathf.Clamp01(targetTinnitusIntensity * 0.24f * bioScale)
                    : 0.0f;
                if (Mathf.Abs(tinnitusSource.volume - targetTinVol) > 0.002f)
                {
                    tinnitusSource.volume = Mathf.MoveTowards(tinnitusSource.volume, targetTinVol, dt * 1.4f);
                }
                // 좌우 전환 및 위험 해제 시 짧은 보간으로 급격한 귀 전환 방지.
                tinnitusSource.panStereo = Mathf.MoveTowards(tinnitusSource.panStereo, targetTinnitusPan, dt * 4.0f);
            }
        }

        private static AudioClip LoadResourceAudioClip(AudioClip overrideClip, string resourcePath)
        {
            if (overrideClip != null) return overrideClip;
            return Resources.Load<AudioClip>(resourcePath);
        }

        private void ResolveOrSynthesizeAllClips()
        {
            // 1. 48kHz 마스터링 앰비언스·생체음 스테레오 루프 로드 (미존재 시에만 절차적 폴백)
            blackoutAmbienceClip = LoadResourceAudioClip(blackoutAmbienceClip, LoopsResourcePrefix + "AMB_Blackout_48k")
                                   ?? SynthesizeAmbienceDrone("Fallback_Ambience_Blackout", 4.0f, 48.0f, 73.0f, 0.22f);
            poweredAmbienceClip = LoadResourceAudioClip(poweredAmbienceClip, LoopsResourcePrefix + "AMB_Powered_48k")
                                  ?? SynthesizeAmbienceDrone("Fallback_Ambience_Powered", 4.0f, 60.0f, 120.0f, 0.14f);
            rooftopAmbienceClip = LoadResourceAudioClip(rooftopAmbienceClip, LoopsResourcePrefix + "AMB_RooftopWindHeli_48k")
                                  ?? blackoutAmbienceClip;
            heartbeatLoopClip = LoadResourceAudioClip(heartbeatLoopClip, LoopsResourcePrefix + "BIO_Heartbeat_48k")
                                ?? SynthesizeHeartbeatLoop("Fallback_Bio_Heartbeat", 0.92f);
            tinnitusLoopClip = LoadResourceAudioClip(tinnitusLoopClip, LoopsResourcePrefix + "BIO_Tinnitus_48k")
                               ?? SynthesizeTinnitusLoop("Fallback_Bio_Tinnitus", 2.0f);

            // 2. 48kHz 마스터링 효과음 27종 로드 (Assets/_Project/Resources/Audio/SFX/)
            resolvedSfxClips[(int)ScotomaSfxId.FootstepTile] = LoadResourceAudioClip(footstepTileClip, SfxResourcePrefix + "SFX_FootstepTile") ?? SynthesizeFootstep("Fallback_Footstep_Tile", 0);
            resolvedSfxClips[(int)ScotomaSfxId.FootstepMetal] = LoadResourceAudioClip(footstepMetalClip, SfxResourcePrefix + "SFX_FootstepMetal") ?? SynthesizeFootstep("Fallback_Footstep_Metal", 1);
            resolvedSfxClips[(int)ScotomaSfxId.FootstepConcrete] = LoadResourceAudioClip(footstepConcreteClip, SfxResourcePrefix + "SFX_FootstepConcrete") ?? SynthesizeFootstep("Fallback_Footstep_Concrete", 2);
            resolvedSfxClips[(int)ScotomaSfxId.FootstepMat] = LoadResourceAudioClip(footstepMatClip, SfxResourcePrefix + "SFX_FootstepMat") ?? SynthesizeFootstep("Fallback_Footstep_Mat", 3);
            LoadFootstepVariants(ScotomaSfxId.FootstepTile, "Tile");
            LoadFootstepVariants(ScotomaSfxId.FootstepMetal, "Metal");
            LoadFootstepVariants(ScotomaSfxId.FootstepConcrete, "Concrete");
            LoadFootstepVariants(ScotomaSfxId.FootstepMat, "Mat");
            resolvedSfxClips[(int)ScotomaSfxId.JumpTakeoff] = LoadResourceAudioClip(jumpTakeoffClip, SfxResourcePrefix + "SFX_JumpTakeoff") ?? SynthesizeJumpTakeoff("Fallback_Jump_Takeoff");
            resolvedSfxClips[(int)ScotomaSfxId.LandingThud] = LoadResourceAudioClip(landingThudClip, SfxResourcePrefix + "SFX_LandingThud") ?? SynthesizeLandingThud("Fallback_Landing_Thud");
            resolvedSfxClips[(int)ScotomaSfxId.BumpWallConcrete] = LoadResourceAudioClip(bumpWallConcreteClip, SfxResourcePrefix + "SFX_BumpWallConcrete") ?? SynthesizeObjectBump("Fallback_Bump_Concrete", 0);
            resolvedSfxClips[(int)ScotomaSfxId.BumpMetal] = LoadResourceAudioClip(bumpMetalClip, SfxResourcePrefix + "SFX_BumpMetal") ?? SynthesizeObjectBump("Fallback_Bump_Metal", 1);
            resolvedSfxClips[(int)ScotomaSfxId.BumpGlass] = LoadResourceAudioClip(bumpGlassClip, SfxResourcePrefix + "SFX_BumpGlass") ?? SynthesizeObjectBump("Fallback_Bump_Glass", 2);
            resolvedSfxClips[(int)ScotomaSfxId.BumpFurniture] = LoadResourceAudioClip(bumpFurnitureClip, SfxResourcePrefix + "SFX_BumpFurniture") ?? SynthesizeObjectBump("Fallback_Bump_Furniture", 3);
            resolvedSfxClips[(int)ScotomaSfxId.PaperRustle] = LoadResourceAudioClip(paperRustleClip, SfxResourcePrefix + "SFX_PaperRustle") ?? SynthesizePaperRustle("Fallback_Paper_Rustle");
            resolvedSfxClips[(int)ScotomaSfxId.LegStiffnessGrunt] = LoadResourceAudioClip(legStiffnessClip, SfxResourcePrefix + "SFX_LegStiffnessGrunt") ?? SynthesizeLowPulse("Fallback_Leg_Stiffness", 0.24f, 115.0f, 68.0f);
            resolvedSfxClips[(int)ScotomaSfxId.KeycardPickup] = LoadResourceAudioClip(keycardPickupClip, SfxResourcePrefix + "SFX_KeycardPickup") ?? SynthesizeTerminalChime("Fallback_Keycard_Pickup", 880.0f, 1320.0f, 0.16f);
            resolvedSfxClips[(int)ScotomaSfxId.TerminalGranted] = LoadResourceAudioClip(terminalGrantedClip, SfxResourcePrefix + "SFX_TerminalGranted") ?? SynthesizeTerminalChime("Fallback_Terminal_Granted", 740.0f, 1180.0f, 0.22f);
            resolvedSfxClips[(int)ScotomaSfxId.TerminalDenied] = LoadResourceAudioClip(terminalDeniedClip, SfxResourcePrefix + "SFX_TerminalDenied") ?? SynthesizeTerminalDenied("Fallback_Terminal_Denied");
            resolvedSfxClips[(int)ScotomaSfxId.DoorSlide] = LoadResourceAudioClip(doorSlideClip, SfxResourcePrefix + "SFX_DoorSlide") ?? SynthesizeDoorSlide("Fallback_Door_Slide");
            resolvedSfxClips[(int)ScotomaSfxId.StairCollapse] = LoadResourceAudioClip(stairCollapseClip, SfxResourcePrefix + "SFX_StairCollapse") ?? SynthesizeHeavyCrash("Fallback_Stair_Collapse");
            resolvedSfxClips[(int)ScotomaSfxId.GeneratorStartup] = LoadResourceAudioClip(generatorStartupClip, SfxResourcePrefix + "SFX_GeneratorStartup") ?? SynthesizePowerSweep("Fallback_Generator_Startup", true);
            resolvedSfxClips[(int)ScotomaSfxId.PowerDownBlackout] = LoadResourceAudioClip(powerDownBlackoutClip, SfxResourcePrefix + "SFX_PowerDownBlackout") ?? SynthesizePowerSweep("Fallback_Power_Blackout", false);
            resolvedSfxClips[(int)ScotomaSfxId.ElectricSpark] = LoadResourceAudioClip(electricSparkClip, SfxResourcePrefix + "SFX_ElectricSpark") ?? SynthesizeElectricSpark("Fallback_Electric_Spark");
            resolvedSfxClips[(int)ScotomaSfxId.FirstEncounterStinger] = LoadResourceAudioClip(firstEncounterStingerClip, SfxResourcePrefix + "SFX_FirstEncounterStinger") ?? SynthesizeEncounterStinger("Fallback_Encounter_Stinger");
            resolvedSfxClips[(int)ScotomaSfxId.SyringeInjectDefeat] = LoadResourceAudioClip(syringeInjectDefeatClip, SfxResourcePrefix + "SFX_SyringeInjectDefeat") ?? SynthesizeSyringeDefeat("Fallback_Syringe_Defeat");
            resolvedSfxClips[(int)ScotomaSfxId.BreakerToggle] = LoadResourceAudioClip(breakerToggleClip, SfxResourcePrefix + "SFX_BreakerToggle") ?? SynthesizeBreakerToggle("Fallback_Breaker_Toggle");
            resolvedSfxClips[(int)ScotomaSfxId.BreakerTrip] = LoadResourceAudioClip(breakerTripClip, SfxResourcePrefix + "SFX_BreakerTrip") ?? SynthesizeBreakerTrip("Fallback_Breaker_Trip");
            resolvedSfxClips[(int)ScotomaSfxId.MonsterFootstep] = LoadResourceAudioClip(monsterFootstepClip, SfxResourcePrefix + "SFX_MonsterFootstep") ?? SynthesizeFootstep("Fallback_Monster_Footstep", 2);
            resolvedSfxClips[(int)ScotomaSfxId.MonsterBreath] = LoadResourceAudioClip(monsterBreathClip, SfxResourcePrefix + "SFX_MonsterBreath") ?? SynthesizeLowPulse("Fallback_Monster_Breath", 0.55f, 92.0f, 64.0f);
            resolvedSfxClips[(int)ScotomaSfxId.HeliTakeoff] = LoadResourceAudioClip(heliTakeoffClip, SfxResourcePrefix + "SFX_HeliTakeoff") ?? SynthesizePowerSweep("Fallback_Heli_Takeoff", true);
            for (int i = (int)ScotomaSfxId.MonsterHideBreath; i < SfxCount; i++)
                resolvedSfxClips[i] = Resources.Load<AudioClip>(SfxResourcePrefix + "Monster/SFX_" + (ScotomaSfxId)i);
        }

        private AudioClip CreateFallbackClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SynthSampleRate, false);
            clip.SetData(samples, 0);
            generatedFallbackClips.Add(clip);
            return clip;
        }

        private static float NextNoise(ref uint seed)
        {
            seed = seed * 1664525u + 1013904223u;
            return ((seed >> 8) / 16777216.0f) * 2.0f - 1.0f;
        }

        private AudioClip SynthesizeAmbienceDrone(string name, float duration, float freqA, float freqB, float noiseAmt)
        {
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x13579BDFu;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float n = NextNoise(ref seed);
                lp += (n - lp) * 0.035f;
                float wave = Mathf.Sin(2.0f * Mathf.PI * freqA * t) * 0.35f +
                             Mathf.Sin(2.0f * Mathf.PI * freqB * t) * 0.18f +
                             lp * noiseAmt;
                data[i] = Mathf.Clamp(wave * 0.45f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeHeartbeatLoop(string name, float duration)
        {
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float beat1 = HeartbeatPulse(t, 0.08f, 56.0f, 0.95f);
                float beat2 = HeartbeatPulse(t, 0.30f, 48.0f, 0.65f);
                data[i] = Mathf.Clamp(beat1 + beat2, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private static float HeartbeatPulse(float t, float center, float freq, float amp)
        {
            float dt = t - center;
            if (dt < 0.0f || dt > 0.18f) return 0.0f;
            float env = Mathf.Exp(-dt * 26.0f) * Mathf.Sin(Mathf.Min(1.0f, dt / 0.02f) * Mathf.PI * 0.5f);
            return Mathf.Sin(2.0f * Mathf.PI * freq * dt) * env * amp;
        }

        private AudioClip SynthesizeTinnitusLoop(string name, float duration)
        {
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float shimmer = 0.85f + 0.15f * Mathf.Sin(2.0f * Mathf.PI * 2.5f * t);
                data[i] = Mathf.Sin(2.0f * Mathf.PI * 3650.0f * t) * 0.28f * shimmer;
            }
            return CreateFallbackClip(name, data);
        }

        /// <summary>
        /// 재질별 2단계(뒤꿈치 충격 + 발바닥 마찰 스침) 현실감 있는 발소리 합성
        /// surfaceType: 0=Tile, 1=Metal, 2=Concrete, 3=Mat/Carpet
        /// </summary>
        private AudioClip SynthesizeFootstep(string name, int surfaceType)
        {
            float duration = surfaceType == 1 ? 0.16f : (surfaceType == 3 ? 0.13f : 0.12f);
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x98765431u ^ ((uint)surfaceType * 0x1F3D5B79u);
            float lp = 0.0f;
            float prevLp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float n = NextNoise(ref seed);

                // 1단계: 뒤꿈치 접지 임팩트 (0 ~ 35ms)
                float heelEnv = Mathf.Exp(-t * (surfaceType == 3 ? 34.0f : (surfaceType == 1 ? 26.0f : 42.0f)));
                // 2단계: 발볼 굴림 마찰음 (24ms 이후)
                float toeT = Mathf.Max(0.0f, t - 0.024f);
                float toeEnv = t >= 0.024f
                    ? Mathf.Sin(Mathf.Min(1.0f, toeT / 0.014f) * Mathf.PI * 0.5f) * Mathf.Exp(-toeT * 34.0f)
                    : 0.0f;

                float cutoff = surfaceType == 0 ? 0.32f : (surfaceType == 1 ? 0.42f : (surfaceType == 2 ? 0.25f : 0.12f));
                lp += (n - lp) * cutoff;
                float hpScuff = lp - prevLp;
                prevLp = lp;

                float sample;
                if (surfaceType == 0)
                {
                    // 로비 타일/석재 바닥: 또렷한 구두 뒤꿈치 탭 + 깔끔한 마찰
                    float heelTap = Mathf.Sin(2.0f * Mathf.PI * Mathf.Lerp(175.0f, 88.0f, t / duration) * t) * 0.52f;
                    float click = Mathf.Sin(2.0f * Mathf.PI * 520.0f * t) * Mathf.Exp(-t * 95.0f) * 0.34f;
                    sample = (heelTap + click + lp * 0.65f) * heelEnv + (lp * 0.45f + hpScuff * 0.75f) * toeEnv;
                }
                else if (surfaceType == 1)
                {
                    // 철계단/사다리/덕트: 금속판 울림 + 쇳소리 배음
                    float clangLow = Mathf.Sin(2.0f * Mathf.PI * 215.0f * t) * 0.48f;
                    float clangMid = Mathf.Sin(2.0f * Mathf.PI * 645.0f * t) * Mathf.Exp(-t * 28.0f) * 0.32f;
                    float clangHigh = Mathf.Sin(2.0f * Mathf.PI * 1180.0f * t) * Mathf.Exp(-t * 48.0f) * 0.18f;
                    sample = (clangLow + clangMid + clangHigh + lp * 0.55f) * heelEnv + (lp * 0.40f + hpScuff * 0.85f) * toeEnv;
                }
                else if (surfaceType == 2)
                {
                    // 지하 콘크리트/보도: 거칠고 묵직한 모래·콘크리트 마찰음
                    float thud = Mathf.Sin(2.0f * Mathf.PI * Mathf.Lerp(130.0f, 65.0f, t / duration) * t) * 0.58f;
                    sample = (thud + lp * 0.80f) * heelEnv + (lp * 0.65f + hpScuff * 1.05f) * toeEnv;
                }
                else
                {
                    // 입구 매트/카펫: 저음 위주의 푹신하고 먹먹한 발소리
                    float softThud = Mathf.Sin(2.0f * Mathf.PI * Mathf.Lerp(95.0f, 52.0f, t / duration) * t) * 0.50f;
                    sample = (softThud + lp * 0.65f) * heelEnv + lp * 0.50f * toeEnv;
                }

                data[i] = Mathf.Clamp(sample * 0.88f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        /// <summary>
        /// 점프 도약 순간의 발 박차기 + 옷깃 스침 음향 합성
        /// </summary>
        private AudioClip SynthesizeJumpTakeoff(string name)
        {
            float duration = 0.17f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x7A3B9C11u;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float p = t / duration;
                float env = Mathf.Sin(Mathf.Min(1.0f, t / 0.022f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 17.0f);
                float n = NextNoise(ref seed);
                lp += (n - lp) * Mathf.Lerp(0.18f, 0.36f, p);
                float pushTone = Mathf.Sin(2.0f * Mathf.PI * Mathf.Lerp(78.0f, 165.0f, p) * t) * 0.42f;
                float rustle = lp * 0.72f;
                data[i] = Mathf.Clamp((pushTone + rustle) * env * 0.88f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        /// <summary>
        /// 플레이어가 벽·금속·유리·가구와 접촉/충돌했을 때 재질별 사운드 합성
        /// materialType: 0=Concrete/Wall, 1=Metal, 2=Glass, 3=Furniture/Wood
        /// </summary>
        private AudioClip SynthesizeObjectBump(string name, int materialType)
        {
            float duration = materialType == 1 ? 0.24f : (materialType == 2 ? 0.20f : 0.16f);
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0xC0111DE0u ^ ((uint)materialType * 0x27D4EB2Du);
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float n = NextNoise(ref seed);
                float env = Mathf.Exp(-t * (materialType == 1 ? 15.0f : (materialType == 2 ? 22.0f : 28.0f)));
                lp += (n - lp) * (materialType == 0 ? 0.14f : 0.24f);

                float sample;
                if (materialType == 0)
                {
                    // 콘크리트/석고 벽·기둥: 묵직하고 둔탁한 충격음
                    float body = Mathf.Sin(2.0f * Mathf.PI * Mathf.Lerp(105.0f, 48.0f, t / duration) * t) * 0.78f;
                    sample = (body + lp * 0.58f) * env;
                }
                else if (materialType == 1)
                {
                    // 금속 설비(게이트/자판기/승강기 문/분전함/배관): 묵직한 철판 텅 울림
                    float body = Mathf.Sin(2.0f * Mathf.PI * 168.0f * t) * 0.52f;
                    float ring1 = Mathf.Sin(2.0f * Mathf.PI * 442.0f * t) * Mathf.Exp(-t * 16.0f) * 0.34f;
                    float ring2 = Mathf.Sin(2.0f * Mathf.PI * 890.0f * t) * Mathf.Exp(-t * 32.0f) * 0.20f;
                    sample = (body + ring1 + ring2 + lp * 0.35f) * env;
                }
                else if (materialType == 2)
                {
                    // 유리문/유리창/파티션: 단단하고 맑은 유리 툭·팅 울림
                    float thump = Mathf.Sin(2.0f * Mathf.PI * 240.0f * t) * Mathf.Exp(-t * 38.0f) * 0.42f;
                    float glass1 = Mathf.Sin(2.0f * Mathf.PI * 980.0f * t) * Mathf.Exp(-t * 24.0f) * 0.36f;
                    float glass2 = Mathf.Sin(2.0f * Mathf.PI * 1640.0f * t) * Mathf.Exp(-t * 34.0f) * 0.22f;
                    sample = (thump + glass1 + glass2 + lp * 0.20f) * env;
                }
                else
                {
                    // 가구/책상/의자/카운터/선반: 속이 빈 나무·플라스틱 가구 턱 부딪힘
                    float knock1 = Mathf.Sin(2.0f * Mathf.PI * Mathf.Lerp(190.0f, 95.0f, t / duration) * t) * 0.65f;
                    float knock2 = Mathf.Sin(2.0f * Mathf.PI * 360.0f * t) * Mathf.Exp(-t * 44.0f) * 0.32f;
                    sample = (knock1 + knock2 + lp * 0.45f) * env;
                }

                data[i] = Mathf.Clamp(sample * 0.88f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        /// <summary>
        /// 단서 문서 열기/닫기 시 종이 넘기는 바스락거림 음향 합성
        /// </summary>
        private AudioClip SynthesizePaperRustle(string name)
        {
            const float duration = 0.22f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x50415045u;
            float lp1 = 0.0f;
            float lp2 = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float p = t / duration;
                float n = NextNoise(ref seed);

                // 고역대 종이 마찰(Band-pass 근사: 빠른 로우패스 - 느린 로우패스)
                lp1 += (n - lp1) * 0.55f;
                lp2 += (n - lp2) * 0.14f;
                float band = lp1 - lp2;

                // 두 번 스치는 자연스러운 종이 펼침 포락선
                float env1 = Mathf.Sin(Mathf.Clamp01(p / 0.55f) * Mathf.PI) * 0.85f;
                float env2 = p > 0.35f ? Mathf.Sin(Mathf.Clamp01((p - 0.35f) / 0.65f) * Mathf.PI) * 0.65f : 0.0f;
                float env = Mathf.Max(env1, env2);

                data[i] = Mathf.Clamp(band * env * 0.92f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeLandingThud(string name)
        {
            float duration = 0.20f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x55AA1234u;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float env = Mathf.Exp(-t * 19.0f);
                float freq = Mathf.Lerp(110.0f, 42.0f, t / duration);
                lp += (NextNoise(ref seed) - lp) * 0.12f;
                data[i] = Mathf.Clamp((Mathf.Sin(2.0f * Mathf.PI * freq * t) * 0.8f + lp * 0.5f) * env * 0.85f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeLowPulse(string name, float duration, float startFreq, float endFreq)
        {
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float p = t / duration;
                float env = Mathf.Sin(p * Mathf.PI) * Mathf.Exp(-t * 6.0f);
                float freq = Mathf.Lerp(startFreq, endFreq, p);
                data[i] = Mathf.Sin(2.0f * Mathf.PI * freq * t) * env * 0.7f;
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeTerminalChime(string name, float freq1, float freq2, float duration)
        {
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            int half = count / 2;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float freq = i < half ? freq1 : freq2;
                float localT = (i < half ? i : i - half) / (float)SynthSampleRate;
                float env = Mathf.Exp(-localT * 18.0f);
                data[i] = Mathf.Sin(2.0f * Mathf.PI * freq * t) * env * 0.45f;
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeTerminalDenied(string name)
        {
            float duration = 0.28f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                bool secondPulse = t > 0.14f;
                float localT = secondPulse ? (t - 0.14f) : t;
                float env = localT < 0.10f ? Mathf.Exp(-localT * 14.0f) : 0.0f;
                float sq = Mathf.Sign(Mathf.Sin(2.0f * Mathf.PI * 220.0f * t));
                data[i] = (sq * 0.25f + Mathf.Sin(2.0f * Mathf.PI * 165.0f * t) * 0.35f) * env;
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeDoorSlide(string name)
        {
            float duration = 0.85f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x31415926u;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float p = t / duration;
                float env = Mathf.Sin(p * Mathf.PI);
                lp += (NextNoise(ref seed) - lp) * 0.18f;
                float motor = Mathf.Sin(2.0f * Mathf.PI * (82.0f + p * 24.0f) * t) * 0.28f;
                data[i] = Mathf.Clamp((lp * 0.55f + motor) * env * 0.65f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeHeavyCrash(string name)
        {
            float duration = 1.45f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0xDEADBEEFu;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float env = Mathf.Exp(-t * 2.6f);
                float n = NextNoise(ref seed);
                lp += (n - lp) * 0.22f;
                float metalClang = Mathf.Sin(2.0f * Mathf.PI * 138.0f * t) * 0.35f +
                                   Mathf.Sin(2.0f * Mathf.PI * 312.0f * t) * 0.22f +
                                   Mathf.Sin(2.0f * Mathf.PI * 52.0f * t) * 0.55f;
                data[i] = Mathf.Clamp((lp * 0.9f + metalClang * 0.6f) * env * 0.9f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizePowerSweep(string name, bool powerUp)
        {
            float duration = powerUp ? 1.35f : 1.10f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            float phase = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float p = i / (float)count;
                float freq = powerUp ? Mathf.Lerp(38.0f, 155.0f, p * p) : Mathf.Lerp(150.0f, 26.0f, p);
                phase += (2.0f * Mathf.PI * freq) / SynthSampleRate;
                float env = Mathf.Sin(p * Mathf.PI);
                float harmonic = Mathf.Sin(phase * 2.0f) * 0.25f;
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.65f + harmonic) * env * 0.8f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeElectricSpark(string name)
        {
            float duration = 0.26f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x77771111u;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float burstEnv = (t < 0.08f || (t > 0.14f && t < 0.21f)) ? Mathf.Exp(-t * 9.0f) : 0.05f;
                float crackle = NextNoise(ref seed) * (Mathf.Sin(2.0f * Mathf.PI * 950.0f * t) * 0.5f + 0.5f);
                data[i] = Mathf.Clamp(crackle * burstEnv * 0.65f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeEncounterStinger(string name)
        {
            float duration = 1.60f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float env = Mathf.Min(1.0f, t / 0.04f) * Mathf.Exp(-t * 1.9f);
                // 공포 불협화음 (저음 드론 + 반음 충돌)
                float s = Mathf.Sin(2.0f * Mathf.PI * 62.0f * t) * 0.5f +
                          Mathf.Sin(2.0f * Mathf.PI * 233.0f * t) * 0.30f +
                          Mathf.Sin(2.0f * Mathf.PI * 247.0f * t) * 0.30f +
                          Mathf.Sin(2.0f * Mathf.PI * 698.0f * t) * 0.16f;
                data[i] = Mathf.Clamp(s * env * 0.85f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        private AudioClip SynthesizeSyringeDefeat(string name)
        {
            float duration = 0.95f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0xCAFEBABEu;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float hiss = t < 0.28f ? NextNoise(ref seed) * Mathf.Exp(-t * 10.0f) * 0.45f : 0.0f;
                lp += (NextNoise(ref seed) - lp) * 0.08f;
                float fallDrop = t > 0.22f
                    ? Mathf.Sin(2.0f * Mathf.PI * Mathf.Lerp(145.0f, 36.0f, (t - 0.22f) / 0.73f) * t) * Mathf.Exp(-(t - 0.22f) * 3.2f) * 0.75f
                    : 0.0f;
                data[i] = Mathf.Clamp(hiss + fallDrop + lp * 0.25f * Mathf.Exp(-t * 2.5f), -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        /// <summary>
        /// 산업용 차단기 레버를 올리거나 내릴 때의 묵직한 2단 기계식 "철컥" 효과음 합성
        /// </summary>
        private AudioClip SynthesizeBreakerToggle(string name)
        {
            const float duration = 0.095f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x51A7B201u;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float n = NextNoise(ref seed);
                lp += (n - lp) * 0.36f;

                // 1단: 레버 걸쇠 접촉 클릭 (0 ~ 25ms)
                float click1Env = Mathf.Exp(-t * 140.0f);
                float click1 = (Mathf.Sin(2.0f * Mathf.PI * 420.0f * t) * 0.55f + lp * 0.65f) * click1Env;

                // 2단: 스프링 스냅 고정 철컥 (26ms 이후)
                float t2 = t - 0.026f;
                float click2 = 0.0f;
                if (t2 >= 0.0f)
                {
                    float click2Env = Mathf.Exp(-t2 * 72.0f);
                    float metalBody = Mathf.Sin(2.0f * Mathf.PI * 215.0f * t2) * 0.55f +
                                      Mathf.Sin(2.0f * Mathf.PI * 780.0f * t2) * 0.28f +
                                      lp * 0.50f;
                    click2 = metalBody * click2Env;
                }

                data[i] = Mathf.Clamp((click1 * 0.72f + click2 * 0.92f) * 0.85f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }

        /// <summary>
        /// 정격 부하 초과 시 주 차단기 릴레이가 튕기며 전체 차단되는 과부하 트립 효과음 합성
        /// </summary>
        private AudioClip SynthesizeBreakerTrip(string name)
        {
            const float duration = 0.30f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = 0x9933DEADu;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float n = NextNoise(ref seed);
                lp += (n - lp) * 0.28f;

                // 짧은 전기 아크 버즈 (0 ~ 75ms)
                float buzzEnv = t < 0.085f ? Mathf.Exp(-t * 18.0f) : 0.0f;
                float buzz = (Mathf.Sin(2.0f * Mathf.PI * 120.0f * t) * 0.45f + n * 0.55f) * buzzEnv;

                // 무거운 차단기 전체 드롭 충격음 (55ms 이후)
                float tDrop = t - 0.055f;
                float clunk = 0.0f;
                if (tDrop >= 0.0f)
                {
                    float dropEnv = Mathf.Exp(-tDrop * 22.0f);
                    float metallicDrop = Mathf.Sin(2.0f * Mathf.PI * 105.0f * tDrop) * 0.65f +
                                         Mathf.Sin(2.0f * Mathf.PI * 265.0f * tDrop) * 0.32f +
                                         lp * 0.75f;
                    clunk = metallicDrop * dropEnv;
                }

                data[i] = Mathf.Clamp((buzz * 0.65f + clunk * 0.90f) * 0.88f, -0.95f, 0.95f);
            }
            return CreateFallbackClip(name, data);
        }
    }
}
