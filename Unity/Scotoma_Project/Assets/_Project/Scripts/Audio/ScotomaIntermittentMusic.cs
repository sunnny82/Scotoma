using UnityEngine;

namespace Scotoma.Audio
{
    /// <summary>
    /// A non-looping score independent of gameplay randomization. Exploration has long silent
    /// intervals; danger and modal UI never start a new cue.
    /// </summary>
    public sealed class ScotomaIntermittentMusic
    {
        private const float MinSilence = 60f;
        private const float MaxSilence = 120f;
        private const float MinOpeningSilence = 12f;
        private const float MaxOpeningSilence = 20f;
        private const float FadeIn = 3f;
        private const float FadeOut = 5f;
        private const float PuzzleGain = 0.18f;

        private readonly AudioSource source;
        private readonly AudioClip[] clips;
        private readonly System.Random random = new System.Random();
        private string sceneName;
        private float silenceRemaining;
        private float elapsed;
        private float contextGain = 1f;
        private int lastTrack = -1;

        public ScotomaIntermittentMusic(AudioSource source)
        {
            this.source = source;
            clips = new[]
            {
                Resources.Load<AudioClip>("Audio/BGM/BGM_Take_01"),
                Resources.Load<AudioClip>("Audio/BGM/BGM_Take_02"),
                Resources.Load<AudioClip>("Audio/BGM/BGM_Take_03")
            };
            source.loop = false;
            source.playOnAwake = false;
            source.bypassReverbZones = true;
            source.priority = 180;
        }

        public bool InLobby => sceneName == "Entrance_Lobby";
        public bool IsPlaying => source != null && source.clip != null;
        public float SilenceRemaining => silenceRemaining;

        public void SetScene(string name)
        {
            sceneName = name;
            StopAndSchedule(MinOpeningSilence, MaxOpeningSilence);
        }

        public void Tick(float deltaTime, bool inBasement, bool threat, bool puzzleOpen, float busGain, bool documentReading = false)
        {
            if (!IsExplorationScene(sceneName)) return;
            if (source.clip != null)
            {
                elapsed += deltaTime;
                bool activeThreat = !documentReading && threat;
                bool activePuzzle = !documentReading && puzzleOpen;
                contextGain = Mathf.MoveTowards(contextGain, activeThreat ? 0f : activePuzzle ? PuzzleGain : 1f,
                    deltaTime * (activeThreat ? 2.5f : 0.8f));
                if (elapsed >= source.clip.length || (elapsed > 1f && !source.isPlaying) ||
                    (activeThreat && contextGain <= 0.001f))
                {
                    StopAndSchedule();
                    return;
                }

                float envelope = Mathf.Min(Mathf.Clamp01(elapsed / FadeIn),
                    Mathf.Clamp01((source.clip.length - elapsed) / FadeOut));
                source.volume = envelope * contextGain * Mathf.Clamp01(busGain);
                return;
            }

            // Only time spent freely exploring counts toward the next cue.
            if (threat || puzzleOpen || documentReading) return;
            silenceRemaining -= deltaTime;
            if (silenceRemaining > 0f) return;

            int track = SelectTrack(inBasement);
            AudioClip clip = clips[track];
            if (clip == null)
            {
                StopAndSchedule();
                return;
            }
            lastTrack = track;
            elapsed = 0f;
            contextGain = 1f;
            source.clip = clip;
            source.volume = 0f;
            source.Play();
        }

        private int SelectTrack(bool inBasement)
        {
            int preferred;
            int alternate;
            switch (sceneName)
            {
                case "Entrance_Lobby":
                    preferred = inBasement ? 1 : 0;
                    alternate = inBasement ? 2 : 1;
                    break;
                case "Floor2_ResearchLab":
                    preferred = random.Next(2);
                    alternate = 1 - preferred;
                    break;
                case "Floor3_ExperimentLab":
                    preferred = random.Next(1, 3);
                    alternate = 3 - preferred;
                    break;
                default: // Floor4_PatientWard
                    preferred = 2;
                    alternate = 1;
                    break;
            }
            // A different film cue should never follow the same take consecutively.
            return preferred == lastTrack ? alternate : preferred;
        }

        private void StopAndSchedule(float minimum = MinSilence, float maximum = MaxSilence)
        {
            source.Stop();
            source.clip = null;
            source.volume = 0f;
            elapsed = 0f;
            contextGain = 1f;
            silenceRemaining = Mathf.Lerp(minimum, maximum, (float)random.NextDouble());
        }

        private static bool IsExplorationScene(string name)
        {
            return name == "Entrance_Lobby" || name == "Floor2_ResearchLab" ||
                name == "Floor3_ExperimentLab" || name == "Floor4_PatientWard";
        }
    }
}
