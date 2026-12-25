using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// A sound that runs on: an engine, a machine, the air of a place. The owner keeps one of these and says every frame
    /// how loud and how high it is (<see cref="Set"/>, <see cref="SetAt"/>); the loop fades in, follows, fades out at 0
    /// and then gives its source back to the <see cref="SoundBoard"/>. It may change the sound it plays (the old one fades
    /// out first). A loop that is no longer driven keeps its last value: owners call <see cref="Stop"/> when they go.
    /// Making one allocates, driving it does not.
    /// </summary>
    public sealed class SoundLoop
    {
        private SoundId wanted, playing;
        private float target, volume, pitch = 1;
        private Vector3 position;
        private bool placed;
        private SoundBoard board;
        private int slot = -1;
        private SoundBank.Entry entry;
        private float nextTry;

        /// <param name="id">The loop to play; may be changed later with <see cref="Sound"/>.</param>
        /// <param name="fade">Seconds from silence to full volume and back.</param>
        /// <param name="sync">Starts at the beginning instead of somewhere in the loop (for loops that follow a motion).</param>
        public SoundLoop(SoundId id, float fade = .15f, bool sync = false)
        {
            wanted = id;
            Fade = fade;
            Sync = sync;
        }

        public float Fade { get; set; }
        public bool Sync { get; set; }

        /// <summary>The sound this loop should play. Changing it fades the running one out first.</summary>
        public SoundId Sound
        {
            get => wanted;
            set => wanted = value;
        }

        /// <summary>What sounds right now (None while silent).</summary>
        public SoundId Playing => Bound ? playing : SoundId.None;
        /// <summary>The volume reached by the fade (0…1, before the mix).</summary>
        public float Volume => Bound ? volume : 0;
        public bool Heard => Bound && volume > 0;

        private bool Bound => slot >= 0 && board && board.Holds(slot, this);

        /// <summary>Drives a loop in the head (own vehicle, own tool, ambience).</summary>
        public void Set(float level, float pitchFactor = 1)
        {
            target = level < 0 ? 0 : level;
            pitch = pitchFactor;
            placed = false;
            Wake();
        }

        /// <summary>Drives a loop at a place in the world.</summary>
        public void SetAt(Vector3 place, float level, float pitchFactor = 1)
        {
            target = level < 0 ? 0 : level;
            pitch = pitchFactor;
            position = place;
            placed = true;
            Wake();
        }

        /// <summary>Fades out and lets go of the source.</summary>
        public void Stop() => target = 0;

        /// <summary>Silent at once (the owner is destroyed, the scene ends).</summary>
        public void Cut()
        {
            target = 0;
            volume = 0;
        }

        private void Wake()
        {
            if (target <= .001f || Bound) return;
            var now = SoundBoard.Current;
            if (!now || wanted == SoundId.None || Time.unscaledTime < nextTry) return;
            slot = now.Attach(this, wanted, out entry);
            if (slot < 0)
            {
                // No source or no such sound: ask again later, not every frame.
                nextTry = Time.unscaledTime + .5f;
                return;
            }
            board = now;
            volume = 0;
            Begin(now.LoopSource(slot));
        }

        private void Begin(AudioSource source)
        {
            playing = entry.Id;
            var clip = entry.Clips[0];
            source.Stop();
            source.clip = clip;
            source.loop = true;
            source.volume = 0;
            board.DressLoop(source, entry, placed && entry.Reach > 0);
            source.time = Sync ? 0 : board.Random01() * clip.length * .98f;
            source.Play();
        }

        /// <summary>One frame, called by the board. False: the loop has ended and its source is free.</summary>
        internal bool Step(SoundBoard owner, AudioSource source, float seconds, bool paused)
        {
            bool stands = paused && SoundRules.BusPauses[(int)entry.Bus];
            if (stands)
            {
                if (source.isPlaying) source.Pause();
                return true;
            }
            if (!source.isPlaying) source.UnPause();
            bool change = wanted != playing;
            float aim = change ? 0 : target;
            float rate = Fade > 0 ? seconds / Fade : 1;
            volume = Mathf.MoveTowards(volume, aim, rate);
            if (volume <= 0 && aim <= 0)
            {
                if (change && target > .001f && wanted != SoundId.None)
                {
                    var next = owner.Bank ? owner.Bank.Find(wanted) : null;
                    if (next != null && next.Clips.Length > 0 && next.Clips[0])
                    {
                        entry = next;
                        Begin(source);
                        return true;
                    }
                }
                source.Stop();
                source.clip = null;
                slot = -1;
                return false;
            }
            bool spatial = placed && entry.Reach > 0;
            if (spatial) source.transform.position = position;
            if ((source.spatialBlend > .5f) != spatial) owner.DressLoop(source, entry, spatial);
            source.volume = Mathf.Clamp01(volume * entry.Gains[0] * owner.Bus(entry.Bus));
            source.pitch = Mathf.Clamp(pitch, .1f, 3);
            return true;
        }
    }
}
