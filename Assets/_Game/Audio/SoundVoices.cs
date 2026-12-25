using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// A few loops for many machines: every frame the owner offers everything that sounds, the loudest at the listener
    /// get a voice and keep it (<see cref="VoiceRanks"/>). Each voice follows its machine in place, level and pitch and
    /// may play a different loop from one machine to the next.
    /// </summary>
    public sealed class SoundVoices
    {
        private readonly VoiceRanks ranks;
        private readonly SoundLoop[] loops;
        private Vector3 ear;

        public SoundVoices(int voices, float fade = .25f)
        {
            ranks = new VoiceRanks(voices);
            loops = new SoundLoop[voices];
            for (int i = 0; i < voices; i++) loops[i] = new SoundLoop(SoundId.None, fade);
        }

        /// <summary>Machines that have a voice after <see cref="End"/>.</summary>
        public int Heard => ranks.Heard;
        public VoiceRanks Ranks => ranks;

        public void Begin(Vector3 listener)
        {
            ear = listener;
            ranks.Begin();
        }

        /// <summary>
        /// A machine sounds. <paramref name="key"/> names it (stable from frame to frame), <paramref name="reach"/> is
        /// the reach of its loop in metres.
        /// </summary>
        public void Offer(int key, SoundId loop, Vector3 position, float level, float pitch, float reach)
        {
            if (level <= .001f) return;
            float score = level * SoundRules.Rolloff(Vector3.Distance(ear, position), reach);
            ranks.Offer(key, (int)loop, position, level, pitch, score);
        }

        public void End()
        {
            ranks.End();
            for (int i = 0; i < loops.Length; i++)
            {
                if (!ranks.Used(i))
                {
                    loops[i].Stop();
                    continue;
                }
                loops[i].Sound = (SoundId)ranks.Kind(i);
                loops[i].SetAt(ranks.Position(i), ranks.Level(i), ranks.Pitch(i));
            }
        }

        /// <summary>Everything silent (the owner goes).</summary>
        public void Stop()
        {
            ranks.Clear();
            foreach (var loop in loops) loop.Stop();
        }
    }
}
