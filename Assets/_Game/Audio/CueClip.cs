using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// One cue of a voice that runs sources and timing of its own (cannon, finale): the clip of the sound bank at its
    /// place in the mix, or a synthesized one while the bank has none. The stand-in is only computed when it is needed.
    /// </summary>
    internal sealed class CueClip
    {
        private readonly SoundId id;
        private readonly string name;
        private readonly float seconds, peak;
        private readonly SynthClip.Writer write;
        private readonly bool loop;
        private SynthClip standIn;

        /// <param name="peak">
        /// The loudest volume the owner asks for; there the clip of the bank plays at its designed level. 1 for the layers of
        /// a shot: they keep their loudness against each other.
        /// </param>
        /// <param name="loop">The stand-in runs on without a seam.</param>
        public CueClip(SoundId id, string name, float seconds, SynthClip.Writer write, float peak = 1, bool loop = false)
        {
            this.id = id;
            this.name = name;
            this.seconds = seconds;
            this.write = write;
            this.peak = peak;
            this.loop = loop;
        }

        /// <summary>The clip, or null while the stand-in is still being computed.</summary>
        public AudioClip Clip
        {
            get
            {
                var recorded = SoundBoard.Clip(id);
                if (recorded) return recorded;
                Prepare();
                return standIn.Clip;
            }
        }

        /// <summary>Without a clip in the bank the stand-in is computed from now on, so it is there in time.</summary>
        public void Prepare()
        {
            if (standIn == null && !SoundBoard.Has(id)) standIn = new SynthClip(name, seconds, write, loop);
        }

        /// <summary>Volume for the source: what the owner asks for, brought to the place of the sound in the mix.</summary>
        public float Level(float volume) => SoundBoard.Has(id) ? Mathf.Clamp01(volume / peak) * SoundBoard.Level(id) : volume;

        /// <summary>Plays the cue once on a source; nothing happens while it is not ready.</summary>
        public void Play(AudioSource source, float volume)
        {
            if (volume <= .001f) return;
            var clip = Clip;
            if (clip) source.PlayOneShot(clip, Level(volume));
        }

        public void Dispose()
        {
            standIn?.Dispose();
            standIn = null;
        }
    }
}
