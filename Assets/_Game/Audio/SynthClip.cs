using System;
using System.Threading.Tasks;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// A sound that is computed instead of recorded: the samples are written on a worker thread, the clip is made from them
    /// when it is first asked for afterwards, so long cues cost no frame. Holds the few tools all synthesized cues share.
    /// </summary>
    public sealed class SynthClip
    {
        public const int Rate = 22050;
        public delegate void Writer(float[] data, System.Random noise);

        private readonly string name;
        private Task<float[]> work;
        private AudioClip clip;

        /// <param name="loop">The end is blended into the start, so the clip can run on.</param>
        public SynthClip(string name, float seconds, Writer write, bool loop = false)
        {
            this.name = name;
            Seconds = seconds;
            work = Task.Run(() => Render(seconds, write, loop));
        }

        public float Seconds { get; }

        /// <summary>The clip, or null while it is still being computed.</summary>
        public AudioClip Clip
        {
            get
            {
                if (clip || work == null || !work.IsCompleted) return clip;
                if (work.Status == TaskStatus.RanToCompletion)
                {
                    clip = AudioClip.Create(name, work.Result.Length, 1, Rate, false);
                    clip.SetData(work.Result, 0);
                }
                else Debug.LogException(work.Exception);
                work = null;
                return clip;
            }
        }

        /// <summary>Plays the cue once on a source; nothing happens while it is not ready.</summary>
        public void Play(AudioSource source, float volume)
        {
            if (volume > .001f && Clip) source.PlayOneShot(clip, volume);
        }

        public void Dispose()
        {
            work = null;
            if (clip) UnityEngine.Object.Destroy(clip);
        }

        /// <summary>The samples of a cue: soft limit, no click at the end, or a seamless loop.</summary>
        public static float[] Render(float seconds, Writer write, bool loop)
        {
            const int tail = 400;
            int length = (int)(seconds * Rate), blend = loop ? Math.Min(length / 4, Rate / 2) : 0;
            var data = new float[length + blend];
            write(data, new System.Random(27));
            for (int i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i]);
            if (!loop)
            {
                for (int i = 0; i < data.Length; i++) data[i] *= Math.Min(1, (data.Length - 1 - i) / (float)tail);
                return data;
            }
            var round = new float[length];
            Array.Copy(data, round, length);
            for (int i = 0; i < blend; i++)
            {
                float u = i / (float)blend;
                round[i] = data[i] * u + data[length + i] * (1 - u);
            }
            return round;
        }

        public static AudioSource Source(Transform parent, string name)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        // ------------------------------------------------------------------ tools of the writers (any thread)

        public static float Noise(System.Random noise) => 2 * (float)noise.NextDouble() - 1;
        public static float Wave(float hertz, float time) => (float)Math.Sin(2 * Math.PI * hertz * time);
        public static float Fall(float time, float speed) => (float)Math.Exp(-time * speed);
        public static float Clamp(float value) => value < 0 ? 0 : value > 1 ? 1 : value;
        public static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Adds the signal again after a delay (feeding back, so every echo has its own echo).</summary>
        public static void Echo(float[] data, float seconds, float gain)
        {
            int delay = (int)(seconds * Rate);
            for (int i = delay; i < data.Length; i++) data[i] += data[i - delay] * gain;
        }
    }
}
