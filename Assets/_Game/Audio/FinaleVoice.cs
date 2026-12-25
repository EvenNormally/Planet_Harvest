using System;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The sound of the finale, from the sound bank or synthesized (<see cref="CueClip"/>): clamps slam shut, the heart
    /// beats faster and faster, a storm sucks it into the barrel, dissonance climbs with the overload, near silence in
    /// space, then the burst, the wave that rolls over the planet, and a quiet chord. Horn, charge and bang come from the cannon itself
    /// (<see cref="CannonVoice"/>). Follows <see cref="FinaleSequence.TotalElapsed"/>; a skip starts no cue it jumped over.
    /// </summary>
    internal sealed class FinaleVoice
    {
        /// <summary>A longer step than this was a skip (s).</summary>
        private const float Jump = .5f;
        /// <summary>Volume of each cue; the heart beats up to its own.</summary>
        private const float ClankLevel = .55f, BeatLevel = .9f, StormLevel = .8f, StrainLevel = .5f, DriftLevel = .5f, WaveLevel = .9f,
            ChordLevel = .45f;

        private readonly struct Cue
        {
            public readonly float At, Volume;
            public readonly CueClip Sound;
            public Cue(float at, CueClip sound, float volume)
            {
                At = at;
                Sound = sound;
                Volume = volume;
            }
        }

        private readonly AudioSource source;
        private readonly CueClip clank, beat, storm, strain, drift, burst, wave, chord;
        private readonly Cue[] cues;
        private float last = -1, nextBeat;

        public FinaleVoice(Transform parent)
        {
            source = SynthClip.Source(parent, "Finale-Ton");
            clank = new CueClip(SoundId.FinaleClank, "Klammer", 1.4f, Clank, ClankLevel);
            beat = new CueClip(SoundId.FinaleBeat, "Herzschlag", .7f, Beat, BeatLevel);
            storm = new CueClip(SoundId.FinaleStorm, "Sog", FinaleSequence.SwallowSeconds, Storm, StormLevel);
            strain = new CueClip(SoundId.FinaleStrain, "Überladung", FinaleSequence.OverloadSeconds, Strain, StrainLevel);
            drift = new CueClip(SoundId.FinaleDrift, "Stille im All", FinaleSequence.FlightSeconds, Drift, DriftLevel);
            burst = new CueClip(SoundId.FinaleBurst, "Kernexplosion", 9, Burst);
            wave = new CueClip(SoundId.FinaleWave, "Druckwelle", 5, Swell, WaveLevel);
            chord = new CueClip(SoundId.FinaleChord, "Nachhall", 7, Chord, ChordLevel);
            cues = new Cue[UI.FinaleStage.Grips + 6];
            int n = 0;
            for (; n < UI.FinaleStage.Grips; n++) cues[n] = new Cue(UI.FinaleStage.GripAt(n), clank, ClankLevel);
            cues[n++] = new Cue(FinaleSequence.StartOf(FinalePhase.Swallow), storm, StormLevel);
            cues[n++] = new Cue(FinaleSequence.StartOf(FinalePhase.Overload), strain, StrainLevel);
            cues[n++] = new Cue(FinaleSequence.StartOf(FinalePhase.Flight), drift, DriftLevel);
            cues[n++] = new Cue(FinaleSequence.StartOf(FinalePhase.Explosion), burst, 1);
            cues[n++] = new Cue(FinaleSequence.StartOf(FinalePhase.Shockwave), wave, WaveLevel);
            cues[n] = new Cue(FinaleSequence.StartOf(FinalePhase.Shockwave) + 1.6f, chord, ChordLevel);
        }

        /// <summary>Call once per frame while the scene plays.</summary>
        public void Update(FinaleSequence sequence)
        {
            float now = sequence.TotalElapsed, before = last;
            last = now;
            source.volume = sequence.Phase == FinalePhase.Fade ? 1 - sequence.PhaseProgress : 1;
            if (now - before > Jump && before >= 0) return;
            foreach (var cue in cues)
            {
                if (before >= cue.At || now < cue.At) continue;
                // The same clamp six times over: a voice of the board gives each blow a pitch of its own.
                if (cue.Sound == clank && SoundBoard.Play(SoundId.FinaleClank)) continue;
                cue.Sound.Play(source, cue.Volume);
            }
            // The heart beats until it is shot away, faster and faster.
            float gone = FinaleSequence.StartOf(FinalePhase.Shot);
            if (now >= gone || now < nextBeat) return;
            float share = now / gone;
            nextBeat = now + Mathf.Lerp(1.15f, .28f, share * share);
            beat.Play(source, Mathf.Lerp(.5f, BeatLevel, share));
        }

        public void Begin()
        {
            last = -1;
            nextBeat = 0;
            foreach (var cue in cues) cue.Sound.Prepare();
            beat.Prepare();
        }

        public void End()
        {
            if (source) source.Stop();
        }

        public void Dispose()
        {
            foreach (var cue in cues) cue.Sound.Dispose();
            beat.Dispose();
            if (source) UnityEngine.Object.Destroy(source.gameObject);
        }

        private const int Rate = SynthClip.Rate;

        /// <summary>A clamp the size of a house closes on rock.</summary>
        private static void Clank(float[] data, System.Random noise)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[i] = 1.5f * SynthClip.Fall(t, 7) * SynthClip.Wave(41, t) + SynthClip.Fall(t, 5) * (.35f * SynthClip.Wave(187, t) + .28f * SynthClip.Wave(293, t)) +
                          SynthClip.Fall(t, 14) * .4f * SynthClip.Wave(701, t) + SynthClip.Fall(t, 45) * SynthClip.Noise(noise);
            }
            SynthClip.Echo(data, .19f, .3f);
        }

        /// <summary>Two soft blows, like a heart of rock.</summary>
        private static void Beat(float[] data, System.Random noise)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, second = t - .2f;
                data[i] = 1.6f * SynthClip.Fall(t, 14) * SynthClip.Wave(52, t) * Math.Min(1, t * 200);
                if (second > 0) data[i] += 1.1f * SynthClip.Fall(second, 17) * SynthClip.Wave(44, second) * Math.Min(1, second * 200);
            }
        }

        /// <summary>A storm that rises in pitch until the heart is in the barrel.</summary>
        private static void Storm(float[] data, System.Random noise)
        {
            float low = 0, band = 0, phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length, t = i / (float)Rate;
                // A resonant band wanders upwards through the noise.
                float cut = SynthClip.Mix(.03f, .32f, u * u) * (1 + .25f * SynthClip.Wave(.7f, t));
                low += cut * band;
                band += cut * (SynthClip.Noise(noise) - low - .35f * band);
                phase += 2 * (float)Math.PI * SynthClip.Mix(28, 74, u) / Rate;
                float swell = Math.Min(1, t * .8f) * SynthClip.Mix(.4f, 1, u) * Math.Min(1, (1 - u) * 9);
                data[i] = swell * (.55f * band + .5f * low + .6f * (float)Math.Sin(phase));
            }
        }

        /// <summary>Stacked tones a semitone apart that climb and beat against each other.</summary>
        private static void Strain(float[] data, System.Random noise)
        {
            var phase = new float[5];
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length, sum = 0;
                for (int k = 0; k < phase.Length; k++)
                {
                    float hertz = 98 * (float)Math.Pow(2, (k * 7 % 12 + (k & 1)) / 12f + 1.4f * u * u);
                    phase[k] += 2 * (float)Math.PI * hertz / Rate;
                    sum += (float)Math.Sin(phase[k]) + .3f * (float)Math.Sin(2 * phase[k]);
                }
                float pulse = .75f + .25f * (float)Math.Sin(2 * Math.PI * (3 * u + 9 * u * u * u) * data.Length / Rate);
                data[i] = Math.Min(1, u * 8) * (.12f + .5f * u * u) * sum * pulse * .6f + u * u * u * .25f * SynthClip.Noise(noise);
            }
        }

        /// <summary>Hardly anything: a thin tone and the breath of the camera behind the heart; it stops just before the burst.</summary>
        private static void Drift(float[] data, System.Random noise)
        {
            float air = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length, t = i / (float)Rate;
                air += (SynthClip.Noise(noise) - air) * .02f;
                float hold = Math.Min(1, u * 5) * Math.Min(1, Math.Max(0, .9f - u) * 12);
                data[i] = hold * (.18f * SynthClip.Wave(440, t) * (.6f + .4f * SynthClip.Wave(.9f, t)) + .1f * SynthClip.Wave(662, t) + 1.4f * air);
            }
        }

        /// <summary>The end of a planet's heart: crack, a blow that falls below hearing, and thunder that will not stop.</summary>
        private static void Burst(float[] data, System.Random noise)
        {
            float phase = 0, low = 0, deep = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, white = SynthClip.Noise(noise);
                phase += 2 * (float)Math.PI * (19 + 120 * SynthClip.Fall(t, 3.5f)) / Rate;
                low += (white - low) * (.015f + .4f * SynthClip.Fall(t, 2.5f));
                deep += (low - deep) * .05f;
                float roll = .75f + .25f * SynthClip.Wave(1.3f, t) * SynthClip.Wave(.43f, t);
                data[i] = Math.Min(1, t * 700) * (1.8f * SynthClip.Fall(t, 12) * white + 2.2f * SynthClip.Fall(t, .75f) * (float)Math.Sin(phase) +
                                                  2.4f * SynthClip.Fall(t, .8f) * low * roll + 5 * SynthClip.Fall(t, .4f) * deep * roll);
            }
            SynthClip.Echo(data, .43f, .35f);
            SynthClip.Echo(data, .97f, .25f);
        }

        /// <summary>The wave comes, passes and rolls away.</summary>
        private static void Swell(float[] data, System.Random noise)
        {
            float low = 0, phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, near = (float)Math.Exp(-(t - 1.1f) * (t - 1.1f) * (t < 1.1f ? 5 : .8f));
                low += (SynthClip.Noise(noise) - low) * (.02f + .22f * near);
                phase += 2 * (float)Math.PI * SynthClip.Mix(30, 58, near) / Rate;
                data[i] = near * (2.2f * low + .9f * (float)Math.Sin(phase));
            }
        }

        /// <summary>An open chord that swells and fades: it is done.</summary>
        private static void Chord(float[] data, System.Random noise)
        {
            float[] tones = { 98, 147, 196, 247, 294, 392 };
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length, t = i / (float)Rate, sum = 0;
                for (int k = 0; k < tones.Length; k++)
                    sum += (SynthClip.Wave(tones[k], t) + .8f * SynthClip.Wave(tones[k] * 1.004f, t)) / (1 + k * .5f);
                data[i] = .28f * sum * Math.Min(1, u * 4) * (1 - u) * (1 - u);
            }
        }
    }
}
