using UnityEngine;
using UnityEngine.Pool;
using Scotoma.Audio;

namespace Scotoma.Utils
{
    /// <summary>Small intermittent electrical fault; a prewarmed emitter is reused without per-frame allocations.</summary>
    public sealed class BrokenLiftFaultEffect : MonoBehaviour
    {
        [SerializeField] private ParticleSystem sparkTemplate;
        [SerializeField] private Light flashLight;
        [SerializeField] private Vector2 interval = new Vector2(3, 6.5f);
        private ObjectPool<ParticleSystem> pool;
        private ParticleSystem activeEmitter;
        private Transform observer;
        private float nextBurst, burstAt, releaseAt;
        private bool disposed;
        public int BurstCount { get; private set; }
        public int EmitterCount => pool == null ? 0 : pool.CountAll;
        public int LiveParticles => activeEmitter == null ? 0 : activeEmitter.particleCount;

        public void Configure(ParticleSystem template, Light light) { sparkTemplate = template; flashLight = light; }
        private void Awake()
        {
            observer = Camera.main != null ? Camera.main.transform : null;
            pool = new ObjectPool<ParticleSystem>(CreateEmitter, Activate, ReleaseEmitter, DestroyEmitter, true, 1, 2);
            var warm = pool.Get(); pool.Release(warm); ResetEffect();
        }
        private ParticleSystem CreateEmitter()
        {
            var emitter = Instantiate(sparkTemplate, transform);
            emitter.name = "Pooled_Lift_Sparks"; return emitter;
        }
        private static void Activate(ParticleSystem emitter) { emitter.gameObject.SetActive(true); emitter.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        private static void ReleaseEmitter(ParticleSystem emitter) { if (emitter == null) return; emitter.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); emitter.gameObject.SetActive(false); }
        private static void DestroyEmitter(ParticleSystem emitter) { if (emitter != null) Destroy(emitter.gameObject); }
        private void Update()
        {
            float now = Time.time;
            if (activeEmitter != null && now >= releaseAt) { pool.Release(activeEmitter); activeEmitter = null; }
            if (now >= nextBurst)
            {
                nextBurst = now + Random.Range(interval.x, interval.y);
                if (observer == null || (observer.position - transform.position).sqrMagnitude < 225) TriggerBurst();
            }
            if (flashLight != null) flashLight.enabled = activeEmitter != null && (now - burstAt < .075f || (now - burstAt > .16f && now - burstAt < .215f));
        }
        public void TriggerBurst()
        {
            if (disposed || pool == null) return;
            if (activeEmitter != null) pool.Release(activeEmitter);
            activeEmitter = pool.Get(); activeEmitter.Play(true); activeEmitter.Emit(Random.Range(12, 20));
            burstAt = Time.time; releaseAt = burstAt + .85f; nextBurst = burstAt + Random.Range(interval.x, interval.y); BurstCount++;
            if (flashLight != null) flashLight.enabled = true;
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.ElectricSpark, transform.position, 0.65f, 14.0f, 0.90f, 1.15f);
        }
        public void ResetEffect()
        {
            if (disposed) return;
            if (activeEmitter != null && pool != null) { pool.Release(activeEmitter); activeEmitter = null; }
            if (flashLight != null) flashLight.enabled = false;
            nextBurst = Time.time + Random.Range(interval.x, interval.y);
        }
        private void OnDisable() { ResetEffect(); }
        private void OnDestroy() { ResetEffect(); disposed = true; pool?.Dispose(); }
    }
}
