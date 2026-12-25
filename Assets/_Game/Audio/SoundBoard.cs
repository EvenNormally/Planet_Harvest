using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// Plays the sounds of the <see cref="SoundBank"/>: a stock of voices, each with a source of its own (the pitch of a
    /// source also bends what it already plays), single sounds in 2D or at a place, and loops through <see cref="SoundLoop"/>.
    /// Reached statically and safely from anywhere: without a board or without a bank every call does nothing. Sound is
    /// display only: nothing here is saved or sent. No allocation per frame.
    /// </summary>
    public sealed class SoundBoard : MonoBehaviour
    {
        /// <summary>Voices for single sounds and the most loops that run at once.</summary>
        public const int Voices = 24, Loops = 40;
        /// <summary>Length of the list of the sounds played last (tests, protocol of a session).</summary>
        public const int Remembered = 64;

        private static SoundBoard current;
        /// <summary>The board of the running scene, or null.</summary>
        public static SoundBoard Current => current ? current : null;

        private SoundBank bank;
        private readonly AudioSource[] voices = new AudioSource[Voices];
        private readonly SoundBus[] voiceBus = new SoundBus[Voices];
        private readonly float[] voiceStart = new float[Voices];
        private readonly bool[] voiceHeld = new bool[Voices];
        private readonly AudioSource[] loopSources = new AudioSource[Loops];
        private readonly SoundLoop[] loops = new SoundLoop[Loops];
        private int loopSourcesMade;
        private float[] lastPlay;
        private int[] lastVariant, plays;
        private readonly SoundId[] recent = new SoundId[Remembered];
        private int recentCount;
        private uint seed = 0x9E3779B9;
        private bool paused;
        private Transform ear;
        private AnimationCurve rolloff;
        private readonly float[] busLevels = new float[SoundRules.BusLevels.Length];

        /// <summary>
        /// Makes the board for a bank (null: the game stays silent). A second call with the same bank returns the board
        /// that is there; it survives scene changes.
        /// </summary>
        public static SoundBoard Open(SoundBank bank)
        {
            if (current && current.bank == bank) return current;
            if (current) Destroy(current.gameObject);
            var board = new GameObject("Klangpult").AddComponent<SoundBoard>();
            // Lives on from the lobby into the game, so a sound that starts the game is not cut off by the scene change.
            DontDestroyOnLoad(board.gameObject);
            board.Prepare(bank);
            current = board;
            SceneManager.sceneLoaded += board.SceneLoaded;
            return board;
        }

        /// <summary>A new scene: loops whose owners went with the old one fade out; owners that live drive theirs again.</summary>
        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            ear = null;
            for (int i = 0; i < Loops; i++) loops[i]?.Stop();
        }

        public SoundBank Bank => bank;

        private void Prepare(SoundBank sounds)
        {
            bank = sounds;
            lastPlay = new float[SoundIds.Last + 1];
            lastVariant = new int[SoundIds.Last + 1];
            plays = new int[SoundIds.Last + 1];
            for (int i = 0; i < lastPlay.Length; i++)
            {
                lastPlay[i] = float.NegativeInfinity;
                lastVariant[i] = -1;
            }
            SoundRules.BusLevels.CopyTo(busLevels, 0);
            var keys = new Keyframe[17];
            for (int i = 0; i < keys.Length; i++)
            {
                float x = i / (float)(keys.Length - 1);
                keys[i] = new Keyframe(x * x, SoundRules.Rolloff(x * x, 1));
            }
            rolloff = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) rolloff.SmoothTangents(i, 0);
            for (int i = 0; i < Voices; i++) voices[i] = Source("Stimme " + i);
        }

        private AudioSource Source(string label)
        {
            var source = new GameObject(label).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, rolloff);
            return source;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (current == this) current = null;
        }

        // ------------------------------------------------------------------ single sounds

        /// <summary>Plays a sound once, in the head (interface, own actions). Returns whether it sounded.</summary>
        public static bool Play(SoundId id, float volume = 1, float pitch = 1)
            => current && current.Emit(id, default, false, volume, pitch, 0);

        /// <summary>Plays a sound once at a place in the world; beyond its reach nothing is played.</summary>
        public static bool PlayAt(SoundId id, Vector3 position, float volume = 1, float pitch = 1, float delay = 0)
            => current && current.Emit(id, position, true, volume, pitch, delay);

        /// <summary>The clip of a sound for code that runs sources of its own (cannon, finale); null without a bank.</summary>
        public static AudioClip Clip(SoundId id, int variant = 0)
        {
            var entry = current && current.bank ? current.bank.Find(id) : null;
            return entry != null && entry.Clips.Length > 0 ? entry.Clips[Mathf.Clamp(variant, 0, entry.Clips.Length - 1)] : null;
        }

        /// <summary>Volume that puts a clip from <see cref="Clip"/> at its place in the mix (take gain × group level).</summary>
        public static float Level(SoundId id, int variant = 0)
        {
            var entry = current && current.bank ? current.bank.Find(id) : null;
            if (entry == null || entry.Gains.Length == 0) return 0;
            return entry.Gains[Mathf.Clamp(variant, 0, entry.Gains.Length - 1)] * current.busLevels[(int)entry.Bus];
        }

        /// <summary>Whether the bank holds this sound.</summary>
        public static bool Has(SoundId id) => Clip(id) != null;

        private bool Emit(SoundId id, Vector3 position, bool placed, float volume, float pitch, float delay)
        {
            var entry = bank ? bank.Find(id) : null;
            if (entry == null || entry.Clips.Length == 0 || volume <= .001f) return false;
            if (paused && SoundRules.BusPauses[(int)entry.Bus]) return false;
            float now = Time.unscaledTime;
            if (!SoundRules.Due(now, lastPlay[(int)id], entry.Gap)) return false;
            bool spatial = placed && entry.Reach > 0;
            if (spatial)
            {
                var listener = Ear();
                if (listener && (listener.position - position).sqrMagnitude >= entry.Reach * entry.Reach) return false;
            }
            int slot = FreeVoice(entry.Bus);
            if (slot < 0) return false;
            int variant = SoundRules.NextVariant(entry.Clips.Length, lastVariant[(int)id], ref seed);
            var clip = entry.Clips[variant];
            if (!clip) return false;
            lastVariant[(int)id] = variant;
            lastPlay[(int)id] = now;
            plays[(int)id]++;
            recent[recentCount++ % Remembered] = id;
            var source = voices[slot];
            source.Stop();
            Dress(source, entry, spatial);
            if (spatial) source.transform.position = position;
            source.clip = clip;
            source.loop = false;
            source.volume = Mathf.Clamp01(volume * entry.Gains[variant] * busLevels[(int)entry.Bus]);
            source.pitch = Mathf.Clamp(pitch * (1 + entry.Pitch * SoundRules.Spread(ref seed)), .1f, 3);
            if (delay > 0) source.PlayDelayed(delay);
            else source.Play();
            voiceBus[slot] = entry.Bus;
            voiceStart[slot] = now + delay;
            voiceHeld[slot] = false;
            return true;
        }

        private void Dress(AudioSource source, SoundBank.Entry entry, bool spatial)
        {
            source.spatialBlend = spatial ? 1 : 0;
            source.priority = SoundRules.BusPriority[(int)entry.Bus];
            // The interface is not under water with the diver.
            source.bypassListenerEffects = entry.Bus == SoundBus.Ui || entry.Dry;
            source.bypassEffects = source.bypassListenerEffects;
            if (!spatial) return;
            source.minDistance = entry.Reach * SoundRules.NearShare;
            source.maxDistance = entry.Reach;
        }

        /// <summary>A voice that is silent; else the oldest of the least important group, if that is not above the asker.</summary>
        private int FreeVoice(SoundBus bus)
        {
            int rank = SoundRules.BusPriority[(int)bus], worst = -1, worstRank = -1;
            float worstStart = float.PositiveInfinity;
            for (int i = 0; i < Voices; i++)
            {
                var source = voices[i];
                if (!source.isPlaying && !voiceHeld[i] && Time.unscaledTime >= voiceStart[i]) return i;
                int other = SoundRules.BusPriority[(int)voiceBus[i]];
                if (other < worstRank || (other == worstRank && voiceStart[i] >= worstStart)) continue;
                worst = i;
                worstRank = other;
                worstStart = voiceStart[i];
            }
            return worstRank >= rank ? worst : -1;
        }

        private Transform Ear()
        {
            if (ear && ear.gameObject.activeInHierarchy) return ear;
            var listener = FindAnyObjectByType<AudioListener>();
            ear = listener ? listener.transform : null;
            return ear;
        }

        /// <summary>Where the listener is; <paramref name="fallback"/> while the scene has none.</summary>
        public static Vector3 EarPosition(Vector3 fallback)
        {
            var listener = current ? current.Ear() : null;
            return listener ? listener.position : fallback;
        }

        // ------------------------------------------------------------------ groups, pause, counters

        /// <summary>Loudness of a mix group (default <see cref="SoundRules.BusLevels"/>).</summary>
        public static void SetBus(SoundBus bus, float level)
        {
            if (current) current.busLevels[(int)bus] = Mathf.Max(0, level);
        }

        public static float BusLevel(SoundBus bus) => current ? current.busLevels[(int)bus] : SoundRules.BusLevels[(int)bus];

        /// <summary>How often a sound was played on this board.</summary>
        public static int Played(SoundId id) => current && (uint)id < (uint)current.plays.Length ? current.plays[(int)id] : 0;

        /// <summary>All single sounds played on this board.</summary>
        public static int PlayedTotal => current ? current.recentCount : 0;

        /// <summary>The sound played <paramref name="back"/> plays ago (0 = the last); None beyond the memory.</summary>
        public static SoundId Recent(int back = 0)
        {
            if (!current || back < 0 || back >= Remembered || back >= current.recentCount) return SoundId.None;
            return current.recent[(current.recentCount - 1 - back) % Remembered];
        }

        /// <summary>Loops that sound right now.</summary>
        public static int LoopsHeard
        {
            get
            {
                if (!current) return 0;
                int count = 0;
                for (int i = 0; i < Loops; i++)
                    if (current.loops[i] != null) count++;
                return count;
            }
        }

        /// <summary>Whether a loop of this sound runs right now.</summary>
        public static bool LoopHeard(SoundId id)
        {
            if (!current) return false;
            for (int i = 0; i < Loops; i++)
                if (current.loops[i] != null && current.loops[i].Playing == id) return true;
            return false;
        }

        /// <summary>Single voices that sound right now.</summary>
        public static int VoicesHeard
        {
            get
            {
                if (!current) return 0;
                int count = 0;
                for (int i = 0; i < Voices; i++)
                    if (current.voices[i].isPlaying) count++;
                return count;
            }
        }

        private void Update()
        {
            bool stop = Time.timeScale <= 0;
            if (stop != paused)
            {
                paused = stop;
                for (int i = 0; i < Voices; i++)
                {
                    if (!SoundRules.BusPauses[(int)voiceBus[i]]) continue;
                    if (paused && voices[i].isPlaying)
                    {
                        voices[i].Pause();
                        voiceHeld[i] = true;
                    }
                    else if (!paused && voiceHeld[i])
                    {
                        voices[i].UnPause();
                        voiceHeld[i] = false;
                    }
                }
            }
            float step = Time.unscaledDeltaTime;
            for (int i = 0; i < Loops; i++)
            {
                var loop = loops[i];
                if (loop == null) continue;
                if (!loop.Step(this, loopSources[i], step, paused)) loops[i] = null;
            }
        }

        // ------------------------------------------------------------------ loops (called by SoundLoop)

        /// <summary>Gives a loop a source; -1 when all are taken or the sound is missing.</summary>
        internal int Attach(SoundLoop loop, SoundId id, out SoundBank.Entry entry)
        {
            entry = bank ? bank.Find(id) : null;
            if (entry == null || entry.Clips.Length == 0 || !entry.Clips[0]) return -1;
            for (int i = 0; i < Loops; i++)
            {
                if (loops[i] != null) continue;
                if (i >= loopSourcesMade)
                {
                    loopSources[i] = Source("Schleife " + i);
                    loopSourcesMade = i + 1;
                }
                loops[i] = loop;
                return i;
            }
            return -1;
        }

        internal AudioSource LoopSource(int slot) => loopSources[slot];
        internal bool Holds(int slot, SoundLoop loop) => (uint)slot < Loops && loops[slot] == loop;
        internal float Bus(SoundBus bus) => busLevels[(int)bus];
        internal void DressLoop(AudioSource source, SoundBank.Entry entry, bool spatial) => Dress(source, entry, spatial);
        internal float Random01() => SoundRules.Spread(ref seed) * .5f + .5f;
        internal bool Paused => paused;
    }
}
