using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// Hands a few voices to the loudest of many sounding things, and keeps the assignment steady: who holds a voice keeps
    /// it while it is among the loudest, so a voice never jumps between two machines of equal distance (pure, no
    /// allocation per frame). Use: <see cref="Begin"/>, <see cref="Offer"/> for everything that sounds, <see cref="End"/>;
    /// then read the slots. The pump voices of old, for anything.
    /// </summary>
    public sealed class VoiceRanks
    {
        /// <summary>A newcomer takes a held voice only if it is louder than the holder by this factor.</summary>
        public const float Hold = 1.25f;

        private readonly int[] keys, kinds, nextKeys, nextKinds;
        private readonly Vector3[] positions, nextPositions;
        private readonly float[] levels, pitches, scores, nextLevels, nextPitches, nextScores;
        private readonly bool[] used, kept;
        private int candidates;

        public VoiceRanks(int voices)
        {
            Voices = voices;
            keys = new int[voices];
            kinds = new int[voices];
            positions = new Vector3[voices];
            levels = new float[voices];
            pitches = new float[voices];
            scores = new float[voices];
            used = new bool[voices];
            kept = new bool[voices];
            nextKeys = new int[voices];
            nextKinds = new int[voices];
            nextPositions = new Vector3[voices];
            nextLevels = new float[voices];
            nextPitches = new float[voices];
            nextScores = new float[voices];
        }

        public int Voices { get; }
        /// <summary>Slots that hold something after <see cref="End"/>.</summary>
        public int Heard { get; private set; }

        public bool Used(int slot) => used[slot];
        /// <summary>What the caller gave as identity (an index, an id).</summary>
        public int Key(int slot) => keys[slot];
        /// <summary>What the caller gave as kind (which loop to play).</summary>
        public int Kind(int slot) => kinds[slot];
        public Vector3 Position(int slot) => positions[slot];
        public float Level(int slot) => levels[slot];
        public float Pitch(int slot) => pitches[slot];

        public void Begin()
        {
            candidates = 0;
            for (int i = 0; i < Voices; i++) kept[i] = false;
        }

        /// <summary>
        /// Something sounds: <paramref name="score"/> says how loud it arrives at the listener (level × rolloff; 0 or less
        /// is not heard). Key and kind together name it; the same pair must come again in the next frame to keep its voice.
        /// </summary>
        public void Offer(int key, int kind, Vector3 position, float level, float pitch, float score)
        {
            if (score <= 0) return;
            // A holder refreshes its own slot and is judged with a bonus.
            for (int i = 0; i < Voices; i++)
            {
                if (!used[i] || kept[i] || keys[i] != key || kinds[i] != kind) continue;
                kept[i] = true;
                positions[i] = position;
                levels[i] = level;
                pitches[i] = pitch;
                scores[i] = score;
                return;
            }
            // A newcomer waits in the list of the best, sorted by score.
            int at = candidates < Voices ? candidates++ : -1;
            if (at < 0)
            {
                if (score <= nextScores[Voices - 1]) return;
                at = Voices - 1;
            }
            while (at > 0 && nextScores[at - 1] < score)
            {
                Move(at - 1, at);
                at--;
            }
            nextKeys[at] = key;
            nextKinds[at] = kind;
            nextPositions[at] = position;
            nextLevels[at] = level;
            nextPitches[at] = pitch;
            nextScores[at] = score;
        }

        private void Move(int from, int to)
        {
            nextKeys[to] = nextKeys[from];
            nextKinds[to] = nextKinds[from];
            nextPositions[to] = nextPositions[from];
            nextLevels[to] = nextLevels[from];
            nextPitches[to] = nextPitches[from];
            nextScores[to] = nextScores[from];
        }

        public void End()
        {
            // Holders that were not offered again fall silent and free their slot.
            for (int i = 0; i < Voices; i++)
                if (used[i] && !kept[i]) used[i] = false;
            for (int c = 0; c < candidates; c++)
            {
                int slot = -1;
                for (int i = 0; i < Voices && slot < 0; i++)
                    if (!used[i]) slot = i;
                if (slot < 0)
                {
                    // All taken: the quietest holder gives way, but only to a clearly louder newcomer.
                    int quietest = 0;
                    for (int i = 1; i < Voices; i++)
                        if (scores[i] < scores[quietest]) quietest = i;
                    if (nextScores[c] <= scores[quietest] * Hold) break;
                    slot = quietest;
                }
                used[slot] = true;
                keys[slot] = nextKeys[c];
                kinds[slot] = nextKinds[c];
                positions[slot] = nextPositions[c];
                levels[slot] = nextLevels[c];
                pitches[slot] = nextPitches[c];
                scores[slot] = nextScores[c];
            }
            int heard = 0;
            for (int i = 0; i < Voices; i++)
                if (used[i]) heard++;
            Heard = heard;
        }

        /// <summary>Lets go of everything (scene change, pause of the system).</summary>
        public void Clear()
        {
            for (int i = 0; i < Voices; i++) used[i] = false;
            Heard = 0;
            candidates = 0;
        }
    }
}
