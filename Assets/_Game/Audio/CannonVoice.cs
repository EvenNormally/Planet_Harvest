using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The sound of the orbital cannon's firing sequence, synthesized like every other cue: horn and bolt while the breech
    /// locks, a hum that rises with the charge, the bang (it travels at the speed of sound) with its long echo, and the
    /// rumble of the flight. Own sources, so other cues do not bend its pitch. Follows <see cref="EarthElevator.Firing"/>.
    /// </summary>
    internal sealed class CannonVoice
    {
        /// <summary>Metres per second of the bang, and the distance (m) beyond which nothing is heard.</summary>
        public const float SoundSpeed = 340, Reach = 900;
        private const int Rate = 22050;
        private static readonly float[] HornAt = { .1f, 1.05f };
        private const float BoltAt = .8f;

        private readonly AudioSource charge, shots;
        private readonly AudioClip horn, bolt, hum, bang, rumble;
        private EarthElevator elevator;
        private float lastAge = -1, bangAt = float.PositiveInfinity;

        public CannonVoice(Transform parent)
        {
            charge = Source(parent, "Kanone Ladung");
            shots = Source(parent, "Kanone Schuss");
            horn = Clip("Warnhupe", .8f, Horn);
            bolt = Clip("Verschluss", .5f, Bolt);
            hum = Clip("Ladung", FiringSequence.BlastAt - FiringSequence.LockSeconds, Hum);
            bang = Clip("Kanonenschuss", 6, Bang);
            rumble = Clip("Schussgrollen", 9, Rumble);
            charge.clip = hum;
        }

        private static AudioSource Source(Transform parent, string name)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        /// <summary>Call once per frame.</summary>
        public void Update(EarthElevator cannon, Vector3 listener)
        {
            if (elevator != cannon)
            {
                Detach();
                elevator = cannon;
                if (elevator) elevator.ShotFired += Fired;
            }
            if (!elevator) return;
            float distance = Vector3.Distance(listener, elevator.MuzzlePoint);
            float near = 1 - Mathf.Clamp01(distance / Reach);
            near *= near;
            var frame = elevator.Firing;
            // Paused: the picture stands still, so does the hum.
            if (Time.timeScale <= 0) { if (charge.isPlaying) charge.Pause(); return; }
            if (float.IsNegativeInfinity(bangAt)) bangAt = Time.time + distance / SoundSpeed;
            if (Time.time >= bangAt)
            {
                bangAt = float.PositiveInfinity;
                shots.PlayOneShot(bang, near);
                shots.PlayOneShot(rumble, .6f * near);
            }
            // A state joined or loaded in the middle starts without the cues that are over.
            float before = lastAge < 0 ? (frame.Age > .5f ? frame.Age : -1) : frame.Age < lastAge ? -1 : lastAge;
            if (frame.Phase == FiringPhase.Lock)
            {
                foreach (float at in HornAt) if (before < at && frame.Age >= at) shots.PlayOneShot(horn, .4f * near);
                if (before < BoltAt && frame.Age >= BoltAt) shots.PlayOneShot(bolt, .6f * near);
            }
            if (frame.Phase == FiringPhase.Charge)
            {
                if (!charge.isPlaying)
                {
                    charge.time = Mathf.Clamp(frame.Age - FiringSequence.LockSeconds, 0, hum.length - .05f);
                    charge.Play();
                }
                charge.volume = near * (.25f + .45f * frame.Charge);
            }
            else if (charge.isPlaying)
            {
                // The shot cuts the hum off within a tenth of a second.
                charge.volume = Mathf.MoveTowards(charge.volume, 0, Time.deltaTime * 8);
                if (charge.volume <= 0) charge.Stop();
            }
            lastAge = frame.Active ? frame.Age : -1;
        }

        /// <summary>The distance is measured in the next <see cref="Update"/>.</summary>
        private void Fired() => bangAt = float.NegativeInfinity;

        private void Detach()
        {
            if (elevator) elevator.ShotFired -= Fired;
            elevator = null;
        }

        public void Dispose()
        {
            Detach();
            Object.Destroy(horn);
            Object.Destroy(bolt);
            Object.Destroy(hum);
            Object.Destroy(bang);
            Object.Destroy(rumble);
        }

        private delegate void Synth(float[] data, System.Random noise);

        private static AudioClip Clip(string name, float seconds, Synth synth)
        {
            var data = new float[(int)(seconds * Rate)];
            synth(data, new System.Random(27));
            // Soft limit, and no click at the end.
            const int tail = 400;
            for (int i = 0; i < data.Length; i++)
                data[i] = (float)System.Math.Tanh(data[i]) * Mathf.Min(1, (data.Length - 1 - i) / (float)tail);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(System.Random noise) => 2 * (float)noise.NextDouble() - 1;
        private static float Wave(float hertz, float time) => Mathf.Sin(2 * Mathf.PI * hertz * time);

        /// <summary>Two brassy tones a third apart.</summary>
        private static void Horn(float[] data, System.Random noise)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                float envelope = Mathf.Min(1, t * 30) * Mathf.Min(1, (1 - u) * 6);
                float low = Wave(174, t) + .5f * Wave(348, t) + .33f * Wave(522, t) + .2f * Wave(696, t);
                float high = Wave(219, t) + .5f * Wave(438, t) + .33f * Wave(657, t);
                data[i] = envelope * .5f * (low + high);
            }
        }

        /// <summary>Heavy steel falling into its lock.</summary>
        private static void Bolt(float[] data, System.Random noise)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Exp(-t * 11) * Wave(62, t) * 1.3f + Mathf.Exp(-t * 26) * (.6f * Wave(311, t) + .4f * Wave(497, t)) +
                          Mathf.Exp(-t * 60) * Noise(noise) * .8f;
            }
        }

        /// <summary>A hum that climbs from 36 to 230 Hz and beats faster and faster.</summary>
        private static void Hum(float[] data, System.Random noise)
        {
            float phase = 0, beat = 0, hiss = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length;
                phase += 2 * Mathf.PI * 36 * Mathf.Pow(230f / 36, u) / Rate;
                beat += 2 * Mathf.PI * Mathf.Lerp(3, 19, u * u) / Rate;
                hiss += (Noise(noise) - hiss) * Mathf.Lerp(.04f, .5f, u);
                float tone = Mathf.Sin(phase) + .5f * Mathf.Sin(2 * phase) + .3f * Mathf.Sin(3 * phase) + .2f * u * Mathf.Sin(6 * phase);
                data[i] = Mathf.Min(1, u * 14) * (.35f + .65f * u) * (tone * (.75f + .25f * Mathf.Sin(beat)) * .6f + hiss * u * .7f);
            }
        }

        /// <summary>Crack, a falling bass blow, and echoes from the hills.</summary>
        private static void Bang(float[] data, System.Random noise)
        {
            float phase = 0, low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2 * Mathf.PI * (24 + 90 * Mathf.Exp(-t * 5)) / Rate;
                float white = Noise(noise);
                low += (white - low) * (.02f + .3f * Mathf.Exp(-t * 4));
                data[i] = Mathf.Min(1, t * 900) * (1.5f * Mathf.Exp(-t * 20) * white + 1.7f * Mathf.Exp(-t * 1.5f) * Mathf.Sin(phase) +
                                                   2.6f * Mathf.Exp(-t * 1.1f) * low);
            }
            Echo(data, .34f, .38f);
            Echo(data, .71f, .26f);
        }

        /// <summary>Adds the signal again after a delay (feeding back, so every echo has its own echo).</summary>
        private static void Echo(float[] data, float seconds, float gain)
        {
            int delay = (int)(seconds * Rate);
            for (int i = delay; i < data.Length; i++) data[i] += data[i - delay] * gain;
        }

        /// <summary>Deep rolling noise of the climbing shell.</summary>
        private static void Rumble(float[] data, System.Random noise)
        {
            float a = 0, b = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length;
                a += (Noise(noise) - a) * .025f;
                b += (a - b) * .06f;
                float roll = .7f + .3f * Mathf.Sin(2 * Mathf.PI * 1.7f * t) * Mathf.Sin(2 * Mathf.PI * .6f * t);
                data[i] = 14 * b * roll * Mathf.Min(1, t * 3) * (1 - u) * (1 - u);
            }
        }
    }
}
