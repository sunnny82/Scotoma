#!/usr/bin/env python3
"""
Wave 3 Mastered 48kHz Audio & AudioMixer Generator (G2-03)
Generates:
- 5 seamless stereo 48kHz 16-bit PCM ambience/bio loops in Assets/_Project/Resources/Audio/Loops/
- 27 mastered 48kHz 16-bit PCM SFX clips (all 24 ScotomaSfxId + 3 Monster/Rooftop clips) in Assets/_Project/Resources/Audio/SFX/
- Unity AudioImporter .meta files preserving 48kHz sample rate
- Valid Unity AudioMixer asset (Master -> Ambience, SFX, UI, Bio) with exposed volume parameters
"""
import hashlib
import math
import uuid
import wave
from pathlib import Path
import numpy as np
from scipy import signal

SR = 48000
ROOT = Path(__file__).resolve().parents[1]
UNITY = ROOT / "Unity" / "Scotoma_Project"
AUDIO_RES = UNITY / "Assets" / "_Project" / "Resources" / "Audio"
LOOPS_DIR = AUDIO_RES / "Loops"
SFX_DIR = AUDIO_RES / "SFX"


def det_guid(key: str) -> str:
    return hashlib.md5(("scotoma_wave3_audio_" + key).encode("utf-8")).hexdigest()


def write_folder_meta(folder: Path, key: str):
    meta = Path(str(folder) + ".meta")
    if not meta.exists():
        meta.write_text(f"""fileFormatVersion: 2
guid: {det_guid("folder_" + key)}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")


def write_audio_meta(wav_path: Path, key: str, is_loop: bool = False):
    meta = wav_path.with_suffix(".wav.meta")
    # loadType: 1 = CompressedInMemory (loops), 0 = DecompressOnLoad (SFX)
    load_type = 1 if is_loop else 0
    comp_fmt = 1 if is_loop else 0  # 1=Vorbis for long loops, 0=PCM for crisp short SFX
    meta.write_text(f"""fileFormatVersion: 2
guid: {det_guid(key)}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 6
  defaultSettings:
    loadType: {load_type}
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: {comp_fmt}
    quality: 0.85
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  preloadAudioData: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")


def butter_filter(data: np.ndarray, cutoff, btype: str, order: int = 3) -> np.ndarray:
    nyq = SR * 0.5
    if isinstance(cutoff, (tuple, list)):
        wn = [max(10.0, cutoff[0]) / nyq, min(nyq * 0.96, cutoff[1]) / nyq]
    else:
        wn = min(nyq * 0.96, max(10.0, cutoff)) / nyq
    sos = signal.butter(order, wn, btype=btype, output="sos")
    return signal.sosfilt(sos, data)


def add_room_reverb(mono: np.ndarray, decay_sec: float = 0.45, wet: float = 0.24, seed: int = 42) -> np.ndarray:
    rng = np.random.default_rng(seed)
    ir_len = int(decay_sec * SR)
    t = np.arange(ir_len) / SR
    ir = rng.normal(0.0, 1.0, ir_len) * np.exp(-t * (6.2 / max(0.08, decay_sec)))
    ir = butter_filter(ir, (140.0, 5200.0), "bandpass", order=2)
    ir[0] = 1.0
    # Early reflections simulating concrete hospital corridor
    for delay_ms, gain in ((11, 0.35), (23, 0.24), (37, 0.16), (54, 0.11)):
        idx = int(delay_ms * 0.001 * SR)
        if idx < ir_len:
            ir[idx] += gain
    ir /= (np.sqrt(np.sum(ir * ir)) + 1e-6)
    rev = signal.fftconvolve(mono, ir, mode="full")[: len(mono)]
    return mono * (1.0 - wet) + rev * wet


def master_normalize(audio: np.ndarray, peak_db: float = -1.2) -> np.ndarray:
    # Soft saturation mastering limiter + exact peak normalization
    audio = np.tanh(audio * 1.12) / math.tanh(1.12)
    peak = float(np.max(np.abs(audio)))
    if peak > 1e-6:
        target = 10.0 ** (peak_db / 20.0)
        audio = audio * (target / peak)
    return np.clip(audio, -0.995, 0.995)


def make_seamless_loop(stereo: np.ndarray, xfade_sec: float = 0.6) -> np.ndarray:
    """Overlap-adds tail into head for click-free seamless looping."""
    n = int(xfade_sec * SR)
    if stereo.shape[0] <= n * 2:
        return stereo
    body = stereo[:-n].copy()
    tail = stereo[-n:]
    fade_in = np.linspace(0.0, 1.0, n)[:, None]
    fade_out = 1.0 - fade_in
    body[:n] = body[:n] * fade_in + tail * fade_out
    return body


def save_wav(path: Path, data: np.ndarray, key: str, is_loop: bool = False):
    path.parent.mkdir(parents=True, exist_ok=True)
    if data.ndim == 1:
        channels = 1
        pcm = (np.clip(data, -1.0, 1.0) * 32767.0).astype("<i2")
    else:
        channels = data.shape[1]
        pcm = (np.clip(data, -1.0, 1.0) * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(channels)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    write_audio_meta(path, key, is_loop=is_loop)


# ---------------------------------------------------------------------------
# 5 STEREO 48kHz LOOPS
# ---------------------------------------------------------------------------
def build_loops():
    # 1. AMB_Blackout_48k (8s stereo seamless dark facility drone + cold air draft)
    dur = 8.6
    n = int(dur * SR)
    t = np.arange(n) / SR
    rng = np.random.default_rng(1001)
    lfo1 = 0.5 + 0.5 * np.sin(2 * math.pi * 0.14 * t)
    lfo2 = 0.5 + 0.5 * np.sin(2 * math.pi * 0.21 * t + 1.1)
    drone_l = (
        0.34 * np.sin(2 * math.pi * 41.2 * t + 0.2 * np.sin(2 * math.pi * 0.18 * t))
        + 0.20 * np.sin(2 * math.pi * 61.7 * t)
        + 0.11 * np.sin(2 * math.pi * 82.4 * t) * lfo1
    )
    drone_r = (
        0.34 * np.sin(2 * math.pi * 41.5 * t + 0.5)
        + 0.20 * np.sin(2 * math.pi * 62.1 * t + 0.8)
        + 0.11 * np.sin(2 * math.pi * 83.0 * t) * lfo2
    )
    air_l = butter_filter(rng.normal(0, 1, n), (45.0, 420.0), "bandpass", 3) * (0.28 + 0.10 * lfo1)
    air_r = butter_filter(rng.normal(0, 1, n), (50.0, 440.0), "bandpass", 3) * (0.28 + 0.10 * lfo2)
    hiss_l = butter_filter(rng.normal(0, 1, n), (1200.0, 3800.0), "bandpass", 2) * 0.025
    hiss_r = butter_filter(rng.normal(0, 1, n), (1250.0, 3900.0), "bandpass", 2) * 0.025
    stereo = np.stack([drone_l + air_l + hiss_l, drone_r + air_r + hiss_r], axis=-1)
    stereo = make_seamless_loop(stereo, 0.6)
    save_wav(LOOPS_DIR / "AMB_Blackout_48k.wav", master_normalize(stereo, -4.0), "AMB_Blackout_48k", True)

    # 2. AMB_Powered_48k (8s stereo clinical fluorescent ballast hum + institutional HVAC)
    rng = np.random.default_rng(1002)
    hum_l = (
        0.32 * np.sin(2 * math.pi * 60.0 * t)
        + 0.24 * np.sin(2 * math.pi * 120.0 * t + 0.2)
        + 0.10 * np.sin(2 * math.pi * 180.0 * t + 0.4)
        + 0.04 * np.sin(2 * math.pi * 240.0 * t)
    )
    hum_r = (
        0.32 * np.sin(2 * math.pi * 60.0 * t + 0.15)
        + 0.24 * np.sin(2 * math.pi * 120.0 * t + 0.55)
        + 0.10 * np.sin(2 * math.pi * 180.0 * t + 0.85)
        + 0.04 * np.sin(2 * math.pi * 240.0 * t + 0.3)
    )
    vent_l = butter_filter(rng.normal(0, 1, n), (90.0, 950.0), "bandpass", 2) * 0.18
    vent_r = butter_filter(rng.normal(0, 1, n), (95.0, 980.0), "bandpass", 2) * 0.18
    stereo = np.stack([hum_l + vent_l, hum_r + vent_r], axis=-1)
    stereo = make_seamless_loop(stereo, 0.6)
    save_wav(LOOPS_DIR / "AMB_Powered_48k.wav", master_normalize(stereo, -5.0), "AMB_Powered_48k", True)

    # 3. BIO_Heartbeat_48k (0.92s exact cardiac cycle lub-dub stereo sub-thump)
    hb_dur = 0.92
    hb_n = int(hb_dur * SR)
    th = np.arange(hb_n) / SR
    rng = np.random.default_rng(1003)

    def pulse(center, f0, f1, amp, decay):
        dt = th - center
        mask = (dt >= 0.0) & (dt < 0.24)
        out = np.zeros_like(th)
        dm = dt[mask]
        env = np.sin(np.minimum(1.0, dm / 0.016) * math.pi * 0.5) * np.exp(-dm * decay)
        freq = f0 + (f1 - f0) * np.minimum(1.0, dm / 0.14)
        phase = 2.0 * math.pi * np.cumsum(freq) / SR
        out[mask] = (np.sin(phase) + 0.35 * np.sin(2.0 * phase)) * env * amp
        return out

    lub = pulse(0.06, 72.0, 38.0, 1.0, 20.0)
    dub = pulse(0.28, 60.0, 32.0, 0.72, 24.0)
    rush = butter_filter(rng.normal(0, 1, hb_n), (35.0, 180.0), "bandpass", 2) * (
        0.22 * np.exp(-np.maximum(0.0, th - 0.06) * 8.0) * (th >= 0.06)
    )
    hb_mono = butter_filter(lub + dub + rush, 240.0, "lowpass", 3)
    hb_stereo = np.stack([hb_mono, np.roll(hb_mono, 24)], axis=-1)
    save_wav(LOOPS_DIR / "BIO_Heartbeat_48k.wav", master_normalize(hb_stereo, -1.5), "BIO_Heartbeat_48k", True)

    # 4. BIO_Tinnitus_48k (4.6s stereo seamless clinical neuro-tinnitus shimmer)
    tin_dur = 4.6
    tn = int(tin_dur * SR)
    tt = np.arange(tn) / SR
    rng = np.random.default_rng(1004)
    mod_l = 0.82 + 0.18 * np.sin(2 * math.pi * 1.75 * tt)
    mod_r = 0.82 + 0.18 * np.sin(2 * math.pi * 1.92 * tt + 1.2)
    sig_l = (
        0.55 * np.sin(2 * math.pi * 3680.0 * tt) * mod_l
        + 0.22 * np.sin(2 * math.pi * 5520.0 * tt) * (0.7 + 0.3 * np.sin(2 * math.pi * 0.65 * tt))
        + butter_filter(rng.normal(0, 1, tn), (3200.0, 4400.0), "bandpass", 3) * 0.12
    )
    sig_r = (
        0.55 * np.sin(2 * math.pi * 3686.0 * tt + 0.4) * mod_r
        + 0.22 * np.sin(2 * math.pi * 5528.0 * tt + 0.9) * (0.7 + 0.3 * np.sin(2 * math.pi * 0.72 * tt))
        + butter_filter(rng.normal(0, 1, tn), (3200.0, 4400.0), "bandpass", 3) * 0.12
    )
    tin_stereo = make_seamless_loop(np.stack([sig_l, sig_r], axis=-1), 0.6)
    save_wav(LOOPS_DIR / "BIO_Tinnitus_48k.wav", master_normalize(tin_stereo, -6.0), "BIO_Tinnitus_48k", True)

    # 5. AMB_RooftopWindHeli_48k (8s stereo night rooftop wind gusts + distant helicopter rotor chop)
    rng = np.random.default_rng(1005)
    gust_l = 0.45 + 0.55 * (0.5 + 0.5 * np.sin(2 * math.pi * 0.22 * t))
    gust_r = 0.45 + 0.55 * (0.5 + 0.5 * np.sin(2 * math.pi * 0.19 * t + 1.7))
    wind_l = butter_filter(rng.normal(0, 1, n), (110.0, 900.0), "bandpass", 2) * gust_l * 0.55
    wind_r = butter_filter(rng.normal(0, 1, n), (130.0, 960.0), "bandpass", 2) * gust_r * 0.55
    howl = butter_filter(rng.normal(0, 1, n), (420.0, 620.0), "bandpass", 4) * 0.22 * gust_l
    # Helicopter blade chop at ~11.5 Hz (twin-blade / 4-blade rescue chopper idle)
    chop_env = np.power(0.5 + 0.5 * np.sin(2 * math.pi * 11.5 * t), 3.0)
    rotor_sub = (np.sin(2 * math.pi * 46.0 * t) * 0.55 + butter_filter(rng.normal(0, 1, n), (60.0, 340.0), "bandpass", 2) * 0.85) * chop_env
    turbine = 0.08 * np.sin(2 * math.pi * 880.0 * t) + 0.04 * np.sin(2 * math.pi * 1760.0 * t)
    heli_l = rotor_sub * 0.52 + turbine * 0.45
    heli_r = np.roll(rotor_sub, 140) * 0.48 + turbine * 0.42
    roof_stereo = make_seamless_loop(np.stack([wind_l + howl + heli_l, wind_r + howl * 0.8 + heli_r], axis=-1), 0.6)
    save_wav(LOOPS_DIR / "AMB_RooftopWindHeli_48k.wav", master_normalize(roof_stereo, -3.5), "AMB_RooftopWindHeli_48k", True)


# ---------------------------------------------------------------------------
# 27 MASTERED 48kHz SFX CLIPS
# ---------------------------------------------------------------------------
def synth_footstep(surface: str, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    dur = 0.22 if surface == "metal" else 0.18
    n = int(dur * SR)
    t = np.arange(n) / SR
    noise = rng.normal(0, 1, n)

    heel_env = np.exp(-t * (22.0 if surface == "metal" else (28.0 if surface == "mat" else 36.0)))
    toe_t = np.maximum(0.0, t - 0.026)
    toe_env = np.where(t >= 0.026, np.sin(np.minimum(1.0, toe_t / 0.014) * math.pi * 0.5) * np.exp(-toe_t * 32.0), 0.0)

    if surface == "tile":
        body = np.sin(2 * math.pi * (190.0 - 95.0 * t / dur) * t) * 0.50 + np.sin(2 * math.pi * 620.0 * t) * np.exp(-t * 85.0) * 0.35
        scuff = butter_filter(noise, (800.0, 4800.0), "bandpass", 2)
        out = (body + scuff * 0.48) * heel_env + scuff * 0.35 * toe_env
        out = add_room_reverb(out, 0.25, 0.22, seed)
    elif surface == "metal":
        modes = (
            0.46 * np.sin(2 * math.pi * 218.0 * t)
            + 0.32 * np.sin(2 * math.pi * 586.0 * t) * np.exp(-t * 22.0)
            + 0.20 * np.sin(2 * math.pi * 1190.0 * t) * np.exp(-t * 34.0)
            + 0.14 * np.sin(2 * math.pi * 2140.0 * t) * np.exp(-t * 50.0)
        )
        grit = butter_filter(noise, (600.0, 6200.0), "bandpass", 2)
        out = (modes + grit * 0.35) * heel_env + grit * 0.28 * toe_env
        out = add_room_reverb(out, 0.32, 0.26, seed)
    elif surface == "concrete":
        thud = np.sin(2 * math.pi * (140.0 - 75.0 * t / dur) * t) * 0.62
        grit = butter_filter(noise, (320.0, 3200.0), "bandpass", 2)
        out = (thud + grit * 0.65) * heel_env + grit * 0.52 * toe_env
        out = add_room_reverb(out, 0.22, 0.18, seed)
    else:  # mat
        thud = np.sin(2 * math.pi * (96.0 - 44.0 * t / dur) * t) * 0.58
        soft = butter_filter(noise, (120.0, 1200.0), "bandpass", 2)
        out = (thud + soft * 0.52) * heel_env + soft * 0.35 * toe_env
    return master_normalize(out, -2.0)


def synth_bump(mat: str, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    dur = 0.30 if mat in ("metal", "glass") else 0.22
    n = int(dur * SR)
    t = np.arange(n) / SR
    noise = rng.normal(0, 1, n)
    if mat == "concrete":
        env = np.exp(-t * 24.0)
        out = (np.sin(2 * math.pi * (112.0 - 60.0 * t / dur) * t) * 0.8 + butter_filter(noise, 550.0, "lowpass", 2) * 0.55) * env
    elif mat == "metal":
        env = np.exp(-t * 13.0)
        ring = 0.5 * np.sin(2 * math.pi * 172.0 * t) + 0.34 * np.sin(2 * math.pi * 452.0 * t) * np.exp(-t * 14.0) + 0.22 * np.sin(2 * math.pi * 920.0 * t) * np.exp(-t * 26.0)
        out = (ring + butter_filter(noise, (300.0, 2600.0), "bandpass", 2) * 0.32) * env
    elif mat == "glass":
        env = np.exp(-t * 18.0)
        ring = 0.42 * np.sin(2 * math.pi * 980.0 * t) + 0.34 * np.sin(2 * math.pi * 1690.0 * t) * np.exp(-t * 22.0) + 0.22 * np.sin(2 * math.pi * 2840.0 * t) * np.exp(-t * 36.0)
        out = (ring + np.sin(2 * math.pi * 240.0 * t) * np.exp(-t * 42.0) * 0.4 + butter_filter(noise, (900.0, 5000.0), "bandpass", 2) * 0.18) * env
    else:  # furniture
        env = np.exp(-t * 22.0)
        knock = 0.65 * np.sin(2 * math.pi * (205.0 - 95.0 * t / dur) * t) + 0.35 * np.sin(2 * math.pi * 380.0 * t) * np.exp(-t * 40.0)
        out = (knock + butter_filter(noise, (180.0, 1500.0), "bandpass", 2) * 0.42) * env
    return master_normalize(add_room_reverb(out, 0.28, 0.22, seed), -1.8)


def build_sfx():
    # Footsteps 0, 1, 14, 15
    save_wav(SFX_DIR / "SFX_FootstepTile.wav", synth_footstep("tile", 2001), "SFX_FootstepTile")
    save_wav(SFX_DIR / "SFX_FootstepMetal.wav", synth_footstep("metal", 2002), "SFX_FootstepMetal")
    save_wav(SFX_DIR / "SFX_FootstepConcrete.wav", synth_footstep("concrete", 2003), "SFX_FootstepConcrete")
    save_wav(SFX_DIR / "SFX_FootstepMat.wav", synth_footstep("mat", 2004), "SFX_FootstepMat")

    # 2. LandingThud
    rng = np.random.default_rng(2005)
    t = np.arange(int(0.28 * SR)) / SR
    thud = (np.sin(2 * math.pi * (128.0 - 80.0 * t / 0.28) * t) * 0.85 + butter_filter(rng.normal(0, 1, len(t)), (40.0, 480.0), "bandpass", 2) * 0.72) * np.exp(-t * 16.0)
    save_wav(SFX_DIR / "SFX_LandingThud.wav", master_normalize(add_room_reverb(thud, 0.30, 0.22, 2005), -1.2), "SFX_LandingThud")

    # 3. LegStiffnessGrunt
    rng = np.random.default_rng(2006)
    t = np.arange(int(0.32 * SR)) / SR
    env = np.sin(np.minimum(1.0, t / 0.03) * math.pi * 0.5) * np.exp(-t * 8.5)
    f = 132.0 - 52.0 * (t / 0.32)
    ph = 2 * math.pi * np.cumsum(f) / SR
    grunt = (np.sin(ph) * 0.6 + np.sin(2 * ph) * 0.28 + butter_filter(rng.normal(0, 1, len(t)), (220.0, 950.0), "bandpass", 3) * 0.35) * env
    save_wav(SFX_DIR / "SFX_LegStiffnessGrunt.wav", master_normalize(grunt, -2.5), "SFX_LegStiffnessGrunt")

    # 4. KeycardPickup (crisp plastic/metal swipe + subtle telemetry chime)
    rng = np.random.default_rng(2007)
    t = np.arange(int(0.24 * SR)) / SR
    snap = butter_filter(rng.normal(0, 1, len(t)), (1400.0, 7200.0), "bandpass", 2) * np.exp(-t * 58.0) * 0.55
    tone1 = np.sin(2 * math.pi * 920.0 * t) * np.exp(-t * 28.0) * 0.42
    t2 = np.maximum(0.0, t - 0.055)
    tone2 = np.where(t >= 0.055, np.sin(2 * math.pi * 1380.0 * t2) * np.exp(-t2 * 22.0) * 0.48, 0.0)
    save_wav(SFX_DIR / "SFX_KeycardPickup.wav", master_normalize(snap + tone1 + tone2, -1.8), "SFX_KeycardPickup")

    # 5. TerminalGranted (clean dual-tone hospital access beep)
    t = np.arange(int(0.30 * SR)) / SR
    a = np.where(t < 0.11, (np.sin(2 * math.pi * 784.0 * t) + 0.18 * np.sin(2 * math.pi * 1568.0 * t)) * np.exp(-t * 14.0), 0.0)
    t2 = np.maximum(0.0, t - 0.095)
    b = np.where(t >= 0.095, (np.sin(2 * math.pi * 1174.6 * t2) + 0.16 * np.sin(2 * math.pi * 2349.3 * t2)) * np.exp(-t2 * 13.0), 0.0)
    save_wav(SFX_DIR / "SFX_TerminalGranted.wav", master_normalize(add_room_reverb(a + b, 0.22, 0.15, 2008), -2.0), "SFX_TerminalGranted")

    # 6. TerminalDenied (harsh double-pulse security error buzz)
    t = np.arange(int(0.38 * SR)) / SR
    gate = ((t < 0.12) | ((t >= 0.17) & (t < 0.34))).astype(np.float64)
    buzz = (np.sign(np.sin(2 * math.pi * 185.0 * t)) * 0.42 + np.sin(2 * math.pi * 246.0 * t) * 0.45) * gate * np.exp(-t * 3.5)
    buzz = butter_filter(buzz, 2200.0, "lowpass", 3)
    save_wav(SFX_DIR / "SFX_TerminalDenied.wav", master_normalize(add_room_reverb(buzz, 0.20, 0.15, 2009), -2.0), "SFX_TerminalDenied")

    # 7. DoorSlide (heavy hydraulic elevator/fire door mechanical slide + latch)
    rng = np.random.default_rng(2010)
    dur = 0.85
    t = np.arange(int(dur * SR)) / SR
    env = np.sin(np.minimum(1.0, t / 0.08) * math.pi * 0.5) * np.sin(np.minimum(1.0, (dur - t) / 0.12) * math.pi * 0.5)
    motor = (0.35 * np.sin(2 * math.pi * (88.0 + 34.0 * t / dur) * t) + 0.18 * np.sin(2 * math.pi * 192.0 * t)) * env
    rail = butter_filter(rng.normal(0, 1, len(t)), (240.0, 2100.0), "bandpass", 2) * env * 0.55
    latch_t = np.maximum(0.0, t - 0.70)
    latch = np.where(t >= 0.70, (np.sin(2 * math.pi * 140.0 * latch_t) + 0.4 * np.sin(2 * math.pi * 510.0 * latch_t)) * np.exp(-latch_t * 32.0), 0.0)
    save_wav(SFX_DIR / "SFX_DoorSlide.wav", master_normalize(add_room_reverb(motor + rail + latch, 0.40, 0.25, 2010), -1.5), "SFX_DoorSlide")

    # 8. StairCollapse (catastrophic 1.85s iron stairwell tearing & debris crash)
    rng = np.random.default_rng(2011)
    dur = 1.85
    t = np.arange(int(dur * SR)) / SR
    noise = rng.normal(0, 1, len(t))
    sub_boom = np.sin(2 * math.pi * (84.0 * np.exp(-t * 1.4) + 28.0) * t) * np.exp(-t * 2.2) * 0.95
    metal_ring = (
        0.40 * np.sin(2 * math.pi * 235.0 * t) * np.exp(-t * 2.8)
        + 0.30 * np.sin(2 * math.pi * 518.0 * t) * np.exp(-t * 3.8)
        + 0.22 * np.sin(2 * math.pi * 942.0 * t) * np.exp(-t * 5.2)
    )
    debris = butter_filter(noise, (120.0, 4800.0), "bandpass", 2) * (np.exp(-t * 2.1) + 0.45 * np.exp(-np.maximum(0.0, t - 0.32) * 4.5) * (t >= 0.32) + 0.30 * np.exp(-np.maximum(0.0, t - 0.72) * 5.0) * (t >= 0.72))
    out = add_room_reverb(sub_boom + metal_ring + debris * 0.78, 0.85, 0.34, 2011)
    save_wav(SFX_DIR / "SFX_StairCollapse.wav", master_normalize(out, -0.8), "SFX_StairCollapse")

    # 9. GeneratorStartup (1.45s heavy industrial diesel/turbine spin-up + relay lock)
    rng = np.random.default_rng(2012)
    dur = 1.45
    t = np.arange(int(dur * SR)) / SR
    p = t / dur
    freq = 32.0 + 96.0 * np.power(p, 1.35)
    ph = 2 * math.pi * np.cumsum(freq) / SR
    env = np.sin(np.minimum(1.0, t / 0.18) * math.pi * 0.5) * np.sin(np.minimum(1.0, (dur - t) / 0.16) * math.pi * 0.5)
    gen = (0.55 * np.sin(ph) + 0.28 * np.sin(2 * ph) + 0.15 * np.sin(3 * ph) + butter_filter(rng.normal(0, 1, len(t)), (80.0, 1200.0), "bandpass", 2) * 0.32) * env
    save_wav(SFX_DIR / "SFX_GeneratorStartup.wav", master_normalize(add_room_reverb(gen, 0.45, 0.24, 2012), -1.2), "SFX_GeneratorStartup")

    # 10. PowerDownBlackout (1.35s dramatic facility power-down pitch drop + contactor clunk)
    rng = np.random.default_rng(2013)
    dur = 1.35
    t = np.arange(int(dur * SR)) / SR
    p = t / dur
    freq = 148.0 * np.exp(-p * 2.2) + 22.0
    ph = 2 * math.pi * np.cumsum(freq) / SR
    clunk = (np.sin(2 * math.pi * 110.0 * t) + butter_filter(rng.normal(0, 1, len(t)), (150.0, 1600.0), "bandpass", 2) * 0.8) * np.exp(-t * 36.0) * 0.9
    sweep = (0.60 * np.sin(ph) + 0.24 * np.sin(2 * ph) + butter_filter(rng.normal(0, 1, len(t)), (60.0, 900.0), "bandpass", 2) * 0.26) * np.exp(-p * 1.6)
    save_wav(SFX_DIR / "SFX_PowerDownBlackout.wav", master_normalize(add_room_reverb(clunk + sweep, 0.55, 0.28, 2013), -1.0), "SFX_PowerDownBlackout")

    # 11. ElectricSpark (sharp high-voltage arc crackle)
    rng = np.random.default_rng(2014)
    dur = 0.42
    t = np.arange(int(dur * SR)) / SR
    burst = ((t < 0.05) | ((t > 0.09) & (t < 0.16)) | ((t > 0.22) & (t < 0.29))).astype(np.float64)
    arc = butter_filter(rng.normal(0, 1, len(t)), (1800.0, 11000.0), "bandpass", 2) * burst * np.exp(-t * 4.2)
    buzz = np.sign(np.sin(2 * math.pi * 120.0 * t)) * 0.22 * burst * np.exp(-t * 4.5)
    save_wav(SFX_DIR / "SFX_ElectricSpark.wav", master_normalize(add_room_reverb(arc + buzz, 0.24, 0.18, 2014), -1.2), "SFX_ElectricSpark")

    # 12. FirstEncounterStinger (1.75s terrifying brass/string horror dissonant boom)
    rng = np.random.default_rng(2015)
    dur = 1.75
    t = np.arange(int(dur * SR)) / SR
    env = np.sin(np.minimum(1.0, t / 0.025) * math.pi * 0.5) * np.exp(-t * 1.45)
    sub = np.sin(2 * math.pi * (55.0 - 18.0 * t / dur) * t) * 0.72
    dissonance = (
        0.42 * np.sin(2 * math.pi * 146.8 * t)
        + 0.38 * np.sin(2 * math.pi * 155.6 * t)  # minor 2nd horror clash
        + 0.30 * np.sin(2 * math.pi * 311.1 * t + 0.5 * np.sin(2 * math.pi * 6.0 * t))
        + 0.22 * np.sin(2 * math.pi * 622.2 * t) * np.exp(-t * 2.5)
    )
    screech = butter_filter(rng.normal(0, 1, len(t)), (900.0, 3600.0), "bandpass", 3) * np.exp(-t * 2.8) * 0.40
    stinger = add_room_reverb((sub + dissonance + screech) * env, 0.95, 0.38, 2015)
    save_wav(SFX_DIR / "SFX_FirstEncounterStinger.wav", master_normalize(stinger, -0.8), "SFX_FirstEncounterStinger")

    # 13. SyringeInjectDefeat (1.35s needle puncture + fluid hiss + mutant agony collapse)
    rng = np.random.default_rng(2016)
    dur = 1.35
    t = np.arange(int(dur * SR)) / SR
    puncture = butter_filter(rng.normal(0, 1, len(t)), (1400.0, 6800.0), "bandpass", 2) * np.exp(-t * 48.0) * 0.7
    hiss_t = np.maximum(0.0, t - 0.04)
    hiss = np.where((t >= 0.04) & (t < 0.34), butter_filter(rng.normal(0, 1, len(t)), (2400.0, 8200.0), "bandpass", 2) * np.exp(-hiss_t * 9.0) * 0.45, 0.0)
    roar_t = np.maximum(0.0, t - 0.14)
    roar_f = 240.0 * np.exp(-roar_t * 1.9) + 52.0
    roar_ph = 2 * math.pi * np.cumsum(roar_f) / SR
    roar = np.where(t >= 0.14, (np.sin(roar_ph) * 0.6 + np.sin(2.03 * roar_ph) * 0.35 + butter_filter(rng.normal(0, 1, len(t)), (300.0, 1800.0), "bandpass", 2) * 0.5) * np.exp(-roar_t * 2.4), 0.0)
    fall_t = np.maximum(0.0, t - 0.88)
    fall = np.where(t >= 0.88, (np.sin(2 * math.pi * 64.0 * fall_t) * 0.85 + butter_filter(rng.normal(0, 1, len(t)), 320.0, "lowpass", 2) * 0.65) * np.exp(-fall_t * 14.0), 0.0)
    save_wav(SFX_DIR / "SFX_SyringeInjectDefeat.wav", master_normalize(add_room_reverb(puncture + hiss + roar + fall, 0.55, 0.28, 2016), -0.9), "SFX_SyringeInjectDefeat")

    # 16. JumpTakeoff
    rng = np.random.default_rng(2017)
    t = np.arange(int(0.20 * SR)) / SR
    env = np.sin(np.minimum(1.0, t / 0.022) * math.pi * 0.5) * np.exp(-t * 16.0)
    out = (np.sin(2 * math.pi * (82.0 + 95.0 * t / 0.20) * t) * 0.42 + butter_filter(rng.normal(0, 1, len(t)), (300.0, 2600.0), "bandpass", 2) * 0.62) * env
    save_wav(SFX_DIR / "SFX_JumpTakeoff.wav", master_normalize(out, -2.5), "SFX_JumpTakeoff")

    # 17..20 Bumps
    save_wav(SFX_DIR / "SFX_BumpWallConcrete.wav", synth_bump("concrete", 2018), "SFX_BumpWallConcrete")
    save_wav(SFX_DIR / "SFX_BumpMetal.wav", synth_bump("metal", 2019), "SFX_BumpMetal")
    save_wav(SFX_DIR / "SFX_BumpGlass.wav", synth_bump("glass", 2020), "SFX_BumpGlass")
    save_wav(SFX_DIR / "SFX_BumpFurniture.wav", synth_bump("furniture", 2021), "SFX_BumpFurniture")

    # 21. PaperRustle (crisp organic clinical document page turn)
    rng = np.random.default_rng(2022)
    t = np.arange(int(0.28 * SR)) / SR
    env = np.sin(np.minimum(1.0, t / 0.025) * math.pi * 0.5) * np.exp(-t * 11.0) * (0.65 + 0.35 * np.sin(2 * math.pi * 22.0 * t))
    paper = butter_filter(rng.normal(0, 1, len(t)), (1800.0, 9200.0), "bandpass", 2) * env
    save_wav(SFX_DIR / "SFX_PaperRustle.wav", master_normalize(paper, -3.0), "SFX_PaperRustle")

    # 22. BreakerToggle (heavy spring-loaded industrial circuit breaker clack)
    rng = np.random.default_rng(2023)
    t = np.arange(int(0.18 * SR)) / SR
    c1 = (np.sin(2 * math.pi * 310.0 * t) * 0.5 + butter_filter(rng.normal(0, 1, len(t)), (900.0, 5200.0), "bandpass", 2) * 0.7) * np.exp(-t * 68.0)
    t2 = np.maximum(0.0, t - 0.032)
    c2 = np.where(t >= 0.032, (np.sin(2 * math.pi * 195.0 * t2) * 0.65 + np.sin(2 * math.pi * 840.0 * t2) * 0.35) * np.exp(-t2 * 45.0), 0.0)
    save_wav(SFX_DIR / "SFX_BreakerToggle.wav", master_normalize(add_room_reverb(c1 + c2, 0.18, 0.16, 2023), -1.5), "SFX_BreakerToggle")

    # 23. BreakerTrip (violent overload trip slam + electrical arc pop)
    rng = np.random.default_rng(2024)
    t = np.arange(int(0.55 * SR)) / SR
    slam = (np.sin(2 * math.pi * 115.0 * t) * 0.8 + np.sin(2 * math.pi * 390.0 * t) * 0.4) * np.exp(-t * 18.0)
    spark = butter_filter(rng.normal(0, 1, len(t)), (1600.0, 9600.0), "bandpass", 2) * np.exp(-t * 8.5) * 0.68
    buzz = np.sign(np.sin(2 * math.pi * 120.0 * t)) * 0.25 * np.exp(-t * 6.0)
    save_wav(SFX_DIR / "SFX_BreakerTrip.wav", master_normalize(add_room_reverb(slam + spark + buzz, 0.32, 0.22, 2024), -1.0), "SFX_BreakerTrip")

    # Bonus 24. SFX_MonsterFootstep (heavy gaunt predatory stride for 3D monster audio)
    rng = np.random.default_rng(2025)
    t = np.arange(int(0.26 * SR)) / SR
    sub = np.sin(2 * math.pi * (86.0 - 44.0 * t / 0.26) * t) * np.exp(-t * 16.0) * 0.85
    claw = butter_filter(rng.normal(0, 1, len(t)), (700.0, 3800.0), "bandpass", 2) * np.exp(-t * 28.0) * 0.45
    save_wav(SFX_DIR / "SFX_MonsterFootstep.wav", master_normalize(add_room_reverb(sub + claw, 0.35, 0.25, 2025), -1.5), "SFX_MonsterFootstep")

    # Bonus 25. SFX_MonsterBreath (raspy inhuman breath wheeze for 3D monster spatial cue)
    rng = np.random.default_rng(2026)
    dur = 0.95
    t = np.arange(int(dur * SR)) / SR
    env = np.sin(np.minimum(1.0, t / 0.22) * math.pi * 0.5) * np.exp(-np.maximum(0.0, t - 0.22) * 3.2)
    wheeze = butter_filter(rng.normal(0, 1, len(t)), (420.0, 1650.0), "bandpass", 4) * env
    growl = np.sin(2 * math.pi * 92.0 * t + 1.5 * np.sin(2 * math.pi * 19.0 * t)) * env * 0.28
    save_wav(SFX_DIR / "SFX_MonsterBreath.wav", master_normalize(add_room_reverb(wheeze + growl, 0.40, 0.25, 2026), -3.0), "SFX_MonsterBreath")

    # Bonus 26. SFX_HeliTakeoff (3.2s rescue helicopter climb-out swell for Rooftop finale)
    rng = np.random.default_rng(2027)
    dur = 3.2
    t = np.arange(int(dur * SR)) / SR
    p = t / dur
    blade_hz = 11.5 + 5.5 * p
    blade_ph = 2 * math.pi * np.cumsum(blade_hz) / SR
    chop = np.power(0.5 + 0.5 * np.sin(blade_ph), 2.5)
    wash = butter_filter(rng.normal(0, 1, len(t)), (55.0, 680.0), "bandpass", 2) * chop
    sub = np.sin(2 * math.pi * (48.0 + 18.0 * p) * t) * chop * 0.6
    turbine = np.sin(2 * math.pi * (860.0 + 420.0 * p) * t) * 0.14
    fade = np.sin(np.minimum(1.0, t / 0.25) * math.pi * 0.5) * np.sin(np.minimum(1.0, (dur - t) / 0.45) * math.pi * 0.5)
    save_wav(SFX_DIR / "SFX_HeliTakeoff.wav", master_normalize((wash + sub + turbine) * fade, -1.0), "SFX_HeliTakeoff")


def build_unity_audio_mixer():
    """
    Creates a valid Unity AudioMixer asset (Assets/_Project/Resources/Audio/ScotomaAudioMixer.mixer)
    with hierarchy Master -> (Ambience, SFX, UI, Bio) and 5 exposed volume parameters:
    MasterVol, AmbienceVol, SfxVol, UiVol, BioVol.
    """
    def ghex(seed: str) -> str:
        return hashlib.md5(("scotoma_mixer_guid_" + seed).encode("utf-8")).hexdigest()

    mixer_id = 24100000
    snap_id = 24500000
    groups = [
        ("Master",   "MasterVol",   24300002, 24400002, None),
        ("Ambience", "AmbienceVol", 24300010, 24400010, 24300002),
        ("SFX",      "SfxVol",      24300020, 24400020, 24300002),
        ("UI",       "UiVol",       24300030, 24400030, 24300002),
        ("Bio",      "BioVol",      24300040, 24400040, 24300002),
    ]

    master_children = "\n".join(f"  - {{fileID: {gid}}}" for _, _, gid, _, parent in groups if parent == 24300002)
    exposed_yaml = "\n".join(
        f"  - guid: {ghex('vol_' + name)}\n    name: {param}"
        for name, param, _, _, _ in groups
    )
    snap_values_yaml = "\n".join(
        f"    {ghex('vol_' + name)}: 0\n    {ghex('pitch_' + name)}: 1"
        for name, _, _, _, _ in groups
    )

    blocks = [f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!241 &{mixer_id}
AudioMixerController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: ScotomaAudioMixer
  m_OutputGroup: {{fileID: 0}}
  m_MasterGroup: {{fileID: {groups[0][2]}}}
  m_Snapshots:
  - {{fileID: {snap_id}}}
  m_StartSnapshot: {{fileID: {snap_id}}}
  m_SuspendThreshold: 0
  m_EnableSuspend: 0
  m_UpdateMode: 0
  m_MixerConstant:
    groups: []
    groupGUIDs: []
    effects: []
    effectGUIDs: []
    numSideChainBuffers: 0
    snapshots: []
    snapshotGUIDs: []
    groupNameBuffer: 
    snapshotNameBuffer: 
    pluginEffectNameBuffer: 
    exposedParameterNames: 
    exposedParameterIndices: []
  m_AudioMixerGroupViews:
  - guids:
    - {ghex('grp_Master')}
    - {ghex('grp_Ambience')}
    - {ghex('grp_SFX')}
    - {ghex('grp_UI')}
    - {ghex('grp_Bio')}
    name: View
  m_CurrentViewIndex: 0
  m_TargetSnapshot: {{fileID: {snap_id}}}
  m_ExposedParameters:
{exposed_yaml}
--- !u!245 &{snap_id}
AudioMixerSnapshotController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: Default
  m_AudioMixer: {{fileID: {mixer_id}}}
  m_SnapshotID: {ghex('snap_default')}
  m_FloatValues:
{snap_values_yaml}
  m_TransitionOverrides: {{}}"""]

    for name, param, gid, eid, parent in groups:
        children_block = f"  m_Children:\n{master_children}" if name == "Master" else "  m_Children: []"
        blocks.append(f"""--- !u!243 &{gid}
AudioMixerGroupController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_AudioMixer: {{fileID: {mixer_id}}}
  m_GroupID: {ghex('grp_' + name)}
{children_block}
  m_Volume: {ghex('vol_' + name)}
  m_Pitch: {ghex('pitch_' + name)}
  m_Effects:
  - {{fileID: {eid}}}
  m_UserColourIndex: 0
  m_Mute: 0
  m_Solo: 0
  m_BypassEffects: 0
--- !u!244 &{eid}
AudioMixerEffectController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: Attenuation
  m_EffectID: {ghex('eff_' + name)}
  m_EffectName: Attenuation
  m_Parameters: []
  m_SendTarget: {{fileID: 0}}
  m_EnableWetMix: 0
  m_MixLevel: {ghex('mix_' + name)}
  m_Bypass: 0""")

    mixer_path = AUDIO_RES / "ScotomaAudioMixer.mixer"
    mixer_path.write_text("\n".join(blocks) + "\n", encoding="utf-8")
    (AUDIO_RES / "ScotomaAudioMixer.mixer.meta").write_text(f"""fileFormatVersion: 2
guid: {det_guid("ScotomaAudioMixer")}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: {mixer_id}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")
    print(f"[G2-03] Created {mixer_path} with 5 groups (Master/Ambience/SFX/UI/Bio) and 5 exposed volume params.")


def update_audio_manager_settings():
    am_path = UNITY / "ProjectSettings" / "AudioManager.asset"
    text = am_path.read_text(encoding="utf-8")
    text = text.replace("m_SampleRate: 0", "m_SampleRate: 48000")
    am_path.write_text(text, encoding="utf-8")
    print("[G2-03] Updated ProjectSettings/AudioManager.asset m_SampleRate -> 48000.")


if __name__ == "__main__":
    AUDIO_RES.mkdir(parents=True, exist_ok=True)
    LOOPS_DIR.mkdir(parents=True, exist_ok=True)
    SFX_DIR.mkdir(parents=True, exist_ok=True)
    write_folder_meta(AUDIO_RES, "Audio")
    write_folder_meta(LOOPS_DIR, "Loops")
    write_folder_meta(SFX_DIR, "SFX")

    build_loops()
    build_sfx()
    build_unity_audio_mixer()
    update_audio_manager_settings()
    print("[G2-03] Generated 5 stereo 48kHz loops + 27 mastered 48kHz SFX + AudioMixer.")
