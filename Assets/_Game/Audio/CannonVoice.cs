using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The sound of the orbital cannon's firing sequence, from the sound bank or synthesized: horn and bolt while the breech
    /// locks, a hum that rises with the charge, the bang (it travels at the speed of sound) with its long echo, and the
    /// rumble of the flight. The size of the shot (<see cref="ShotProfile"/>) adds layers: a deep blow from grade 3,
    /// thunder that rolls round the planet from grade 4, a chord of triumph for grade 5. A stage of water rushes instead of
    /// banging, as long as its jet stands, and is followed by rain. Own sources, so other cues do not bend its pitch: what
    /// comes out of the cannon is heard from its muzzle, thunder, rain and chord all around. How loud the distance leaves
    /// them follows the size of the shot (<see cref="Near"/>), not the falloff of the source.
    /// Follows <see cref="EarthElevator.Firing"/>.
    /// </summary>
    internal sealed class CannonVoice
    {
        /// <summary>Metres per second of the bang, and the distance (m) beyond which horn and charge are not heard.</summary>
        public const float SoundSpeed = 340, Reach = 900;
        private const int Rate = SynthClip.Rate;
        private static readonly float[] HornAt = { .1f, 1.05f };
        private const float BoltAt = .8f;
        /// <summary>The chord of the largest shots sounds this long after the blast (s).</summary>
        private const float FanfareAfter = 2.2f;
        /// <summary>The loudest each single cue gets, at the muzzle and with the largest shot.</summary>
        private const float HornLevel = .4f, BoltLevel = .6f, HumLevel = .84f, FanfareLevel = .5f, RainLevel = .45f;

        private readonly AudioSource charge, shots, sky, water, rain;
        private readonly CueClip horn, bolt, hum, bang, rumble, boom, thunder, fanfare, gush, rush, drizzle;
        private readonly CueClip[] cues;
        private EarthElevator elevator;
        private float lastAge = -1, bangAt = float.PositiveInfinity, fanfareAt = float.PositiveInfinity;

        public CannonVoice(Transform parent)
        {
            charge = AtMuzzle(SynthClip.Source(parent, "Kanone Ladung"));
            shots = AtMuzzle(SynthClip.Source(parent, "Kanone Schuss"));
            water = AtMuzzle(SynthClip.Source(parent, "Kanone Wasserstrahl"));
            sky = SynthClip.Source(parent, "Kanone Himmel");
            rain = SynthClip.Source(parent, "Kanone Regen");
            water.loop = rain.loop = true;
            horn = new CueClip(SoundId.CannonHorn, "Warnhupe", .8f, Horn, HornLevel);
            bolt = new CueClip(SoundId.CannonBolt, "Verschluss", .5f, Bolt, BoltLevel);
            hum = new CueClip(SoundId.CannonHum, "Ladung", FiringSequence.BlastAt - FiringSequence.LockSeconds, Hum, HumLevel);
            bang = new CueClip(SoundId.CannonBang, "Kanonenschuss", 6, Bang);
            rumble = new CueClip(SoundId.CannonRumble, "Schussgrollen", 9, Rumble);
            boom = new CueClip(SoundId.CannonBoom, "Tiefschlag", 5, Boom);
            thunder = new CueClip(SoundId.CannonThunder, "Donner", 11, Thunder);
            fanfare = new CueClip(SoundId.CannonFanfare, "Triumph", 6, Fanfare, FanfareLevel);
            gush = new CueClip(SoundId.WaterGush, "Wasserausbruch", 3, Gush);
            rush = new CueClip(SoundId.WaterRush, "Wasserstrahl", 4, Rush, 1, true);
            drizzle = new CueClip(SoundId.RainLoop, "Regen", 4, Drizzle, RainLevel, true);
            cues = new[] { horn, bolt, hum, bang, rumble, boom, thunder, fanfare, gush, rush, drizzle };
            foreach (var cue in cues) cue.Prepare();
        }

        /// <summary>The source is heard from where it stands, but no quieter for it: <see cref="Near"/> does that.</summary>
        private static AudioSource AtMuzzle(AudioSource source)
        {
            source.spatialBlend = 1;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.maxDistance = ShotProfile.PlanetWide;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1));
            return source;
        }

        /// <summary>How loud something is at a distance when it is heard up to <paramref name="reach"/> metres (0 … 1).</summary>
        private static float Near(float distance, float reach)
        {
            float near = 1 - Mathf.Clamp01(distance / reach);
            return near * near;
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
            Vector3 muzzle = elevator.MuzzlePoint;
            float distance = Vector3.Distance(listener, muzzle), near = Near(distance, Reach);
            charge.transform.position = shots.transform.position = water.transform.position = muzzle;
            var frame = elevator.Firing;
            var shot = elevator.Shot;
            // Paused: the picture stands still, so do hum and water.
            if (Time.timeScale <= 0)
            {
                Hold(charge);
                Hold(water);
                Hold(rain);
                return;
            }
            if (float.IsNegativeInfinity(bangAt)) bangAt = Time.time + distance / SoundSpeed;
            if (Time.time >= bangAt)
            {
                bangAt = float.PositiveInfinity;
                Blast(shot, Near(distance, shot.SoundReach));
            }
            if (Time.time >= fanfareAt)
            {
                fanfareAt = float.PositiveInfinity;
                fanfare.Play(sky, FanfareLevel * Mathf.Max(.35f, Near(distance, shot.SoundReach)));
            }
            ShowWater(frame, shot, distance);
            // A state joined or loaded in the middle starts without the cues that are over.
            float before = lastAge < 0 ? (frame.Age > .5f ? frame.Age : -1) : frame.Age < lastAge ? -1 : lastAge;
            if (frame.Phase == FiringPhase.Lock)
            {
                foreach (float at in HornAt) if (before < at && frame.Age >= at) horn.Play(shots, HornLevel * near);
                if (before < BoltAt && frame.Age >= BoltAt) bolt.Play(shots, BoltLevel * near);
            }
            if (frame.Phase == FiringPhase.Charge)
            {
                if (!charge.isPlaying && hum.Clip)
                {
                    charge.clip = hum.Clip;
                    charge.time = Mathf.Clamp(frame.Age - FiringSequence.LockSeconds, 0, charge.clip.length - .05f);
                    charge.Play();
                }
                charge.volume = hum.Level(near * (.25f + .45f * frame.Charge) * (.8f + .4f * shot.Power));
            }
            else if (charge.isPlaying)
            {
                // The shot cuts the hum off within a tenth of a second.
                charge.volume = Mathf.MoveTowards(charge.volume, 0, Time.deltaTime * 8);
                if (charge.volume <= 0) charge.Stop();
            }
            lastAge = frame.Active ? frame.Age : -1;
        }

        private static void Hold(AudioSource source)
        {
            if (source.isPlaying) source.Pause();
        }

        /// <summary>The sound of the shot arrives: the layers its size has earned.</summary>
        private void Blast(in ShotProfile shot, float near)
        {
            if (shot.Kind == ShotKind.Water)
            {
                gush.Play(shots, Mathf.Lerp(.6f, 1, shot.Power) * near);
                if (shot.Grade >= ShotProfile.CameraCut) boom.Play(shots, .45f * near);
            }
            else
            {
                bang.Play(shots, Mathf.Lerp(.7f, 1, shot.Power) * near);
                rumble.Play(shots, Mathf.Lerp(.35f, .85f, shot.Power) * near);
                if (shot.Grade >= ShotProfile.CameraCut) boom.Play(shots, Mathf.Lerp(.5f, 1, shot.Power) * near);
            }
            if (shot.Grade >= ShotProfile.Storm) thunder.Play(sky, (shot.Kind == ShotKind.Water ? .35f : .8f) * near);
            // The finale has its own music (FinaleVoice).
            if (shot.Grade >= ShotProfile.Spectacle && shot.Kind != ShotKind.Core) fanfareAt = Time.time + FanfareAfter;
        }

        /// <summary>The rush of the jet follows its height and breaks off with it; the rain is heard where it falls.</summary>
        private void ShowWater(in FiringFrame frame, in ShotProfile shot, float distance)
        {
            float jet = 0, fall = 0;
            if (frame.Fired && shot.Kind == ShotKind.Water)
            {
                float heard = frame.Since - distance / SoundSpeed, stands = shot.JetSeconds;
                jet = Mathf.Clamp01(heard / .25f) * Mathf.Clamp01((stands + .8f - heard) / 1.4f) * Mathf.Lerp(.45f, 1, shot.Power) *
                      Near(distance, shot.SoundReach);
                float end = Mathf.Min(WaterShot.LastDrop, WaterShot.RainStart + stands * .5f + shot.RainSeconds);
                fall = Mathf.Clamp01((frame.Since - WaterShot.RainStart) / 1.5f) * Mathf.Clamp01((end - frame.Since) / 3) *
                       Mathf.Lerp(.15f, RainLevel, shot.Power) * (1 - Mathf.Clamp01((distance - 100) / shot.RainReach));
            }
            Loop(water, rush, jet, Mathf.Lerp(1.15f, .8f, shot.Power));
            Loop(rain, drizzle, fall, 1);
        }

        private static void Loop(AudioSource source, CueClip sound, float volume, float pitch)
        {
            if (volume <= .002f)
            {
                if (source.isPlaying) source.Stop();
                return;
            }
            source.volume = sound.Level(volume);
            source.pitch = pitch;
            if (source.isPlaying || !sound.Clip) return;
            source.clip = sound.Clip;
            source.Play();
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
            foreach (var cue in cues) cue.Dispose();
        }

        private static float Noise(System.Random noise) => SynthClip.Noise(noise);
        // Written on a worker thread: only plain arithmetic, no Unity objects.
        private static float Wave(float hertz, float time) => SynthClip.Wave(hertz, time);
        private static void Echo(float[] data, float seconds, float gain) => SynthClip.Echo(data, seconds, gain);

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

        /// <summary>A blow so deep that it is felt more than heard (large shots).</summary>
        private static void Boom(float[] data, System.Random noise)
        {
            float phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2 * Mathf.PI * (22 + 55 * SynthClip.Fall(t, 2.4f)) / Rate;
                data[i] = Mathf.Min(1, t * 120) * 2.4f * SynthClip.Fall(t, .9f) * (Mathf.Sin(phase) + .35f * Mathf.Sin(2 * phase));
            }
        }

        /// <summary>Thunder that breaks again and again while it rolls round the planet.</summary>
        private static void Thunder(float[] data, System.Random noise)
        {
            float[] claps = { .5f, 1.35f, 2.1f, 3.6f, 5.4f, 7.3f };
            float a = 0, b = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, force = .12f * SynthClip.Fall(t, .25f);
                for (int k = 0; k < claps.Length; k++)
                {
                    float since = t - claps[k];
                    if (since > 0) force += Mathf.Min(1, since * 40) * SynthClip.Fall(since, 1.6f) / (1 + .45f * k);
                }
                a += (Noise(noise) - a) * (.02f + .10f * force);
                b += (a - b) * .25f;
                data[i] = 6.5f * b * force;
            }
            Echo(data, .53f, .3f);
        }

        /// <summary>Broad brass over a deep fifth: this one counted.</summary>
        private static void Fanfare(float[] data, System.Random noise)
        {
            float[] tones = { 87.3f, 130.8f, 174.6f, 220, 261.6f, 349.2f, 523.3f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)data.Length, sum = 0;
                for (int k = 0; k < tones.Length; k++)
                {
                    // The voices enter one after the other.
                    float since = t - k * .16f;
                    if (since <= 0) continue;
                    float bright = .5f * SynthClip.Fall(since, .8f);
                    sum += Mathf.Min(1, since * 9) * (Wave(tones[k], t) + .5f * Wave(tones[k] * 2.003f, t) * (.4f + bright) + bright * .4f * Wave(tones[k] * 3, t)) /
                           (1 + .3f * k);
                }
                data[i] = .3f * sum * Mathf.Min(1, (1 - u) * 2.2f);
            }
            Echo(data, .29f, .25f);
        }

        /// <summary>The water breaks out of the barrel: a wet blow and a wall of hiss.</summary>
        private static void Gush(float[] data, System.Random noise)
        {
            float low = 0, phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, white = Noise(noise);
                low += (white - low) * (.05f + .35f * SynthClip.Fall(t, 1.6f));
                phase += 2 * Mathf.PI * (38 + 70 * SynthClip.Fall(t, 6)) / Rate;
                data[i] = Mathf.Min(1, t * 60) * (1.5f * SynthClip.Fall(t, 2.2f) * Mathf.Sin(phase) + 2.2f * SynthClip.Fall(t, 1.1f) * low);
            }
        }

        /// <summary>Steady roar of the jet: noise in three bands that sway against each other (loop).</summary>
        private static void Rush(float[] data, System.Random noise)
        {
            float a = 0, b = 0, c = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, white = Noise(noise);
                a += (white - a) * .015f;
                b += (white - b) * .12f;
                c += (white - c) * .55f;
                data[i] = 4.2f * a * (.8f + .2f * Wave(1.5f, t)) + 1.3f * (b - a) * (.85f + .15f * Wave(4, t)) + .32f * (white - c);
            }
        }

        /// <summary>Rain on rock: soft hiss with single drops in it (loop).</summary>
        private static void Drizzle(float[] data, System.Random noise)
        {
            float soft = 0, drop = 0, tone = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, white = Noise(noise);
                soft += (white - soft) * .45f;
                if (noise.NextDouble() < 55.0 / Rate)
                {
                    drop = .25f + .5f * (float)noise.NextDouble();
                    tone = 900 + 2400 * (float)noise.NextDouble();
                }
                drop *= .9965f;
                data[i] = .3f * (white - soft) + .22f * soft + drop * .35f * Wave(tone, t);
            }
        }
    }
}
