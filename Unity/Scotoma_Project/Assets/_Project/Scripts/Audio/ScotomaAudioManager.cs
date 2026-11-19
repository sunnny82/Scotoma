using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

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
        SyringeInjectDefeat = 13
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
        private const int SynthSampleRate = 22050;
        private const int SfxCount = 14;

        private static ScotomaAudioManager instance;
        public static ScotomaAudioManager Instance => instance;

        [Header("Volume Settings (Saved via PlayerPrefs)")]
        [SerializeField, Range(0.0f, 1.0f)] private float masterVolume = 0.85f;
        [SerializeField, Range(0.0f, 1.0f)] private float sfxVolume = 0.90f;
        [SerializeField, Range(0.0f, 1.0f)] private float ambienceVolume = 0.65f;

        [Header("Custom AudioClips (Optional Overrides — Empty Slots Use Procedural Fallback)")]
        [SerializeField] private AudioClip blackoutAmbienceClip;
        [SerializeField] private AudioClip poweredAmbienceClip;
        [SerializeField] private AudioClip heartbeatLoopClip;
        [SerializeField] private AudioClip tinnitusLoopClip;
        [SerializeField] private AudioClip footstepTileClip;
        [SerializeField] private AudioClip footstepMetalClip;
        [SerializeField] private AudioClip landingThudClip;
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

        private AudioSource uiAndPlayer2DSource;
        private AudioSource blackoutAmbienceSource;
        private AudioSource poweredAmbienceSource;
        private AudioSource heartbeatSource;
        private AudioSource tinnitusSource;

        private ObjectPool<AudioSource> spatialSourcePool;
        private readonly List<ActiveSpatialEntry> activeSpatialSources = new List<ActiveSpatialEntry>(16);
        private readonly AudioClip[] resolvedSfxClips = new AudioClip[SfxCount];
        private readonly List<AudioClip> generatedFallbackClips = new List<AudioClip>(20);

        private float targetPoweredBlend = 0.0f;
        private float currentPoweredBlend = 0.0f;
        private float targetHeartbeatIntensity = 0.0f;
        private float targetTinnitusIntensity = 0.0f;
        private bool isEmergencyBlackout = false;
        private bool disposed = false;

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
            host.hideFlags = HideFlags.DontSave;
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

            LoadSavedVolumes();
            BuildAudioSourcesAndPool();
            ResolveOrSynthesizeAllClips();
            StartAmbienceLoops();
        }

        private void OnDestroy()
        {
            disposed = true;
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

            // 2. 정전 앰비언스 <-> 전력 복구 형광등 험 크로스페이드
            if (Mathf.Abs(currentPoweredBlend - targetPoweredBlend) > 0.002f)
            {
                currentPoweredBlend = Mathf.MoveTowards(currentPoweredBlend, targetPoweredBlend, dt * 0.9f);
                ApplyAmbienceVolumes();
            }

            // 3. 플레이어 심장박동 및 측면 시야 노출 이명음 부드러운 보간
            UpdateContinuousBioAudio(dt);
        }

        private void LoadSavedVolumes()
        {
            masterVolume = PlayerPrefs.GetFloat(PrefMasterVolume, masterVolume);
            sfxVolume = PlayerPrefs.GetFloat(PrefSfxVolume, sfxVolume);
            ambienceVolume = PlayerPrefs.GetFloat(PrefAmbienceVolume, ambienceVolume);
        }

        private void BuildAudioSourcesAndPool()
        {
            uiAndPlayer2DSource = CreateLoopOr2DSource("Audio_2D_SFX", false, 0.0f);
            blackoutAmbienceSource = CreateLoopOr2DSource("Audio_Ambience_Blackout", true, 0.0f);
            poweredAmbienceSource = CreateLoopOr2DSource("Audio_Ambience_Powered", true, 0.0f);
            heartbeatSource = CreateLoopOr2DSource("Audio_Bio_Heartbeat", true, 0.0f);
            tinnitusSource = CreateLoopOr2DSource("Audio_Bio_Tinnitus", true, 0.0f);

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

        private AudioSource CreateLoopOr2DSource(string childName, bool loop, float spatialBlend)
        {
            GameObject go = new GameObject(childName);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);

            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = spatialBlend;
            src.volume = 0.0f;
            return src;
        }

        private AudioSource CreatePooledSpatialSource()
        {
            GameObject go = new GameObject("Pooled_3D_AudioSource");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);

            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.5f;
            src.maxDistance = 24.0f;
            src.dopplerLevel = 0.0f;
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
        /// 플레이어의 현기증/호흡곤란 강도(0~1)와 괴물 측면 시야 노출 경계 위험도(0~1)에 따라
        /// 심장박동 및 신경성 이명 루프의 목표 강도를 갱신합니다.
        /// </summary>
        public void SetPlayerBioAudioIntensity(float dizzinessIntensity, float sideExposureDanger)
        {
            targetHeartbeatIntensity = Mathf.Clamp01(Mathf.Max(dizzinessIntensity, sideExposureDanger * 0.85f));
            targetTinnitusIntensity = Mathf.Clamp01(sideExposureDanger);
        }

        /// <summary>
        /// 2D 플레이어/UI 효과음을 즉시 재생합니다 (GC 0바이트).
        /// </summary>
        public void PlaySfx2D(ScotomaSfxId sfxId, float volumeScale = 1.0f, float pitchMin = 0.96f, float pitchMax = 1.04f)
        {
            if (disposed || uiAndPlayer2DSource == null) return;

            AudioClip clip = GetResolvedSfxClip(sfxId);
            if (clip == null) return;

            float finalVol = Mathf.Clamp01(volumeScale * sfxVolume * masterVolume);
            if (finalVol <= 0.001f) return;

            uiAndPlayer2DSource.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
            uiAndPlayer2DSource.PlayOneShot(clip, finalVol);
        }

        /// <summary>
        /// 월드 좌표에서 ObjectPool 기반 3D 공간 효과음을 재생합니다 (GC 0바이트).
        /// </summary>
        public void PlaySfx3D(ScotomaSfxId sfxId, Vector3 worldPosition, float volumeScale = 1.0f, float maxDistance = 22.0f, float pitchMin = 0.95f, float pitchMax = 1.05f)
        {
            if (disposed || spatialSourcePool == null) return;

            AudioClip clip = GetResolvedSfxClip(sfxId);
            if (clip == null) return;

            float finalVol = Mathf.Clamp01(volumeScale * sfxVolume * masterVolume);
            if (finalVol <= 0.001f) return;

            AudioSource src = spatialSourcePool.Get();
            src.transform.position = worldPosition;
            src.clip = clip;
            src.volume = finalVol;
            src.maxDistance = Mathf.Max(4.0f, maxDistance);
            src.pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
            src.Play();

            float duration = clip.length / Mathf.Max(0.25f, src.pitch);
            activeSpatialSources.Add(new ActiveSpatialEntry
            {
                Source = src,
                ReleaseTime = Time.unscaledTime + duration + 0.05f
            });
        }

        /// <summary>
        /// R키 초기화 시 진행 중인 3D 효과음 및 생체 긴장 루프를 초기 상태로 정리합니다.
        /// </summary>
        public void ResetAudioState()
        {
            targetHeartbeatIntensity = 0.0f;
            targetTinnitusIntensity = 0.0f;
            targetPoweredBlend = 0.0f;
            currentPoweredBlend = 0.0f;
            isEmergencyBlackout = false;

            for (int i = activeSpatialSources.Count - 1; i >= 0; i--)
            {
                spatialSourcePool.Release(activeSpatialSources[i].Source);
            }
            activeSpatialSources.Clear();

            if (heartbeatSource != null) heartbeatSource.volume = 0.0f;
            if (tinnitusSource != null) tinnitusSource.volume = 0.0f;
            ApplyAmbienceVolumes();
        }

        private AudioClip GetResolvedSfxClip(ScotomaSfxId sfxId)
        {
            int idx = (int)sfxId;
            if (idx < 0 || idx >= resolvedSfxClips.Length) return null;
            return resolvedSfxClips[idx];
        }

        private void ApplyLoopVolumes()
        {
            ApplyAmbienceVolumes();
        }

        private void ApplyAmbienceVolumes()
        {
            float baseAmb = ambienceVolume * masterVolume;

            if (blackoutAmbienceSource != null)
            {
                float emergencyBoost = isEmergencyBlackout ? 1.25f : 1.0f;
                blackoutAmbienceSource.volume = Mathf.Clamp01((1.0f - currentPoweredBlend) * 0.42f * emergencyBoost * baseAmb);
                blackoutAmbienceSource.pitch = isEmergencyBlackout ? 0.88f : 1.0f;
            }

            if (poweredAmbienceSource != null)
            {
                poweredAmbienceSource.volume = Mathf.Clamp01(currentPoweredBlend * 0.34f * baseAmb);
            }
        }

        private void UpdateContinuousBioAudio(float dt)
        {
            float bioScale = sfxVolume * masterVolume;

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
            }
        }

        private void ResolveOrSynthesizeAllClips()
        {
            // 앰비언스 및 생체음 루프 폴백 합성 (커스텀 클립이 비어 있는 경우에만 1회 생성)
            if (blackoutAmbienceClip == null) blackoutAmbienceClip = SynthesizeAmbienceDrone("Fallback_Ambience_Blackout", 4.0f, 48.0f, 73.0f, 0.22f);
            if (poweredAmbienceClip == null) poweredAmbienceClip = SynthesizeAmbienceDrone("Fallback_Ambience_Powered", 4.0f, 60.0f, 120.0f, 0.14f);
            if (heartbeatLoopClip == null) heartbeatLoopClip = SynthesizeHeartbeatLoop("Fallback_Bio_Heartbeat", 0.92f);
            if (tinnitusLoopClip == null) tinnitusLoopClip = SynthesizeTinnitusLoop("Fallback_Bio_Tinnitus", 2.0f);

            resolvedSfxClips[(int)ScotomaSfxId.FootstepTile] = footstepTileClip != null ? footstepTileClip : SynthesizeFootstep("Fallback_Footstep_Tile", false);
            resolvedSfxClips[(int)ScotomaSfxId.FootstepMetal] = footstepMetalClip != null ? footstepMetalClip : SynthesizeFootstep("Fallback_Footstep_Metal", true);
            resolvedSfxClips[(int)ScotomaSfxId.LandingThud] = landingThudClip != null ? landingThudClip : SynthesizeLandingThud("Fallback_Landing_Thud");
            resolvedSfxClips[(int)ScotomaSfxId.LegStiffnessGrunt] = legStiffnessClip != null ? legStiffnessClip : SynthesizeLowPulse("Fallback_Leg_Stiffness", 0.24f, 115.0f, 68.0f);
            resolvedSfxClips[(int)ScotomaSfxId.KeycardPickup] = keycardPickupClip != null ? keycardPickupClip : SynthesizeTerminalChime("Fallback_Keycard_Pickup", 880.0f, 1320.0f, 0.16f);
            resolvedSfxClips[(int)ScotomaSfxId.TerminalGranted] = terminalGrantedClip != null ? terminalGrantedClip : SynthesizeTerminalChime("Fallback_Terminal_Granted", 740.0f, 1180.0f, 0.22f);
            resolvedSfxClips[(int)ScotomaSfxId.TerminalDenied] = terminalDeniedClip != null ? terminalDeniedClip : SynthesizeTerminalDenied("Fallback_Terminal_Denied");
            resolvedSfxClips[(int)ScotomaSfxId.DoorSlide] = doorSlideClip != null ? doorSlideClip : SynthesizeDoorSlide("Fallback_Door_Slide");
            resolvedSfxClips[(int)ScotomaSfxId.StairCollapse] = stairCollapseClip != null ? stairCollapseClip : SynthesizeHeavyCrash("Fallback_Stair_Collapse");
            resolvedSfxClips[(int)ScotomaSfxId.GeneratorStartup] = generatorStartupClip != null ? generatorStartupClip : SynthesizePowerSweep("Fallback_Generator_Startup", true);
            resolvedSfxClips[(int)ScotomaSfxId.PowerDownBlackout] = powerDownBlackoutClip != null ? powerDownBlackoutClip : SynthesizePowerSweep("Fallback_Power_Blackout", false);
            resolvedSfxClips[(int)ScotomaSfxId.ElectricSpark] = electricSparkClip != null ? electricSparkClip : SynthesizeElectricSpark("Fallback_Electric_Spark");
            resolvedSfxClips[(int)ScotomaSfxId.FirstEncounterStinger] = firstEncounterStingerClip != null ? firstEncounterStingerClip : SynthesizeEncounterStinger("Fallback_Encounter_Stinger");
            resolvedSfxClips[(int)ScotomaSfxId.SyringeInjectDefeat] = syringeInjectDefeatClip != null ? syringeInjectDefeatClip : SynthesizeSyringeDefeat("Fallback_Syringe_Defeat");
        }

        private AudioClip CreateFallbackClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SynthSampleRate, false);
            clip.hideFlags = HideFlags.DontSave;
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

        private AudioClip SynthesizeFootstep(string name, bool metallic)
        {
            float duration = metallic ? 0.14f : 0.10f;
            int count = Mathf.RoundToInt(duration * SynthSampleRate);
            float[] data = new float[count];
            uint seed = metallic ? 0x2468ACE1u : 0x98765431u;
            float lp = 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SynthSampleRate;
                float env = Mathf.Exp(-t * (metallic ? 24.0f : 36.0f));
                float n = NextNoise(ref seed);
                lp += (n - lp) * (metallic ? 0.28f : 0.15f);
                float body = Mathf.Sin(2.0f * Mathf.PI * (metallic ? 240.0f : 95.0f) * t) * (metallic ? 0.45f : 0.55f);
                float ring = metallic ? Mathf.Sin(2.0f * Mathf.PI * 760.0f * t) * 0.25f : 0.0f;
                data[i] = Mathf.Clamp((lp * 0.65f + body + ring) * env * 0.65f, -0.95f, 0.95f);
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
    }
}
