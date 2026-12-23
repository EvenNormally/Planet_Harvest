using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    // Short synthesized cues keep the prototype self-contained.
    public sealed class ExpeditionAudio : MonoBehaviour
    {
        private AudioSource source;
        private AudioClip drill, launch, arrival, siren, implosion, clunk;
        private CannonVoice cannon;
        /// <summary>One cue per alien tool (index = tool - ResonanceFork): ringing fork, cracking lash, rising grapple,
        /// shimmering splitter, chittering swarm, the singularity's whistle.</summary>
        private readonly AudioClip[] alien = new AudioClip[6];
        private float nextSiren;
        private MaterialId lastFlight;
        private bool returning;
        private int arrivals = -1;
        private EarthMining miner;
        /// <summary>Pump sound: up to three 3D loops at the nearest working pumps.</summary>
        public const int PumpVoices = 3;
        public const float PumpReach = 70;
        private readonly AudioSource[] pumpVoices = new AudioSource[PumpVoices];
        private readonly Vector3[] pumpPositions = new Vector3[PumpVoices];
        private readonly float[] pumpEfforts = new float[PumpVoices];
        private AudioClip pumpLoop;
        /// <summary>Pump voices sounding right now (tests).</summary>
        public int PumpsHeard { get; private set; }

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            drill = Tone("Bohrkontakt", .14f, 195, 72, .45f);
            launch = Tone("Liftstart", .54f, 82, 380, .08f);
            arrival = Tone("Orbitbestätigung", .26f, 475, 760, 0);
            siren = Tone("Plattformsirene", .6f, 540, 820, 0);
            cannon = new CannonVoice(transform);
            clunk = Tone("Kapsel im Rohr", .32f, 120, 60, .3f);
            alien[0] = Tone("Resonanzgabel", .5f, 880, 620, 0);
            alien[1] = Tone("Plasmapeitsche", .3f, 1400, 300, .35f);
            alien[2] = Tone("Gravitationsgreifer", .55f, 70, 190, .1f);
            alien[3] = Tone("Phasenzerleger", .45f, 320, 1250, .2f);
            alien[4] = Tone("Nanitschwarm", .6f, 2200, 1800, .7f);
            alien[5] = Tone("Singularitaetswurf", .4f, 600, 150, .05f);
            implosion = Tone("Implosion", 1.1f, 180, 35, .3f);
            BreakClips();
            for (int i = 0; i < BreakVoices; i++)
            {
                var voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.outputAudioMixerGroup = source.outputAudioMixerGroup;
                voice.spatialBlend = source.spatialBlend;
                voice.volume = source.volume;
                breakVoices[i] = voice;
            }
            pumpLoop = PumpLoop();
            for (int i = 0; i < PumpVoices; i++)
            {
                var voice = new GameObject("Pumpenton " + i).AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.clip = pumpLoop;
                voice.loop = true;
                voice.playOnAwake = false;
                voice.spatialBlend = 1;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 4;
                voice.maxDistance = PumpReach;
                voice.dopplerLevel = 0;
                voice.volume = 0;
                pumpVoices[i] = voice;
            }
        }

        /// <summary>The cue of an alien tool when it is used (no cue for the classic tools).</summary>
        public void AlienCue(MiningTool tool)
        {
            int index = tool - MiningTool.ResonanceFork;
            if (index < 0 || index >= alien.Length) return;
            source.pitch = Random.Range(.94f, 1.06f);
            source.PlayOneShot(alien[index], .3f);
        }

        /// <summary>The singularity's collapse, quieter with distance (0 beyond <paramref name="reach"/>).</summary>
        public void Implosion(float distance, float reach)
        {
            float volume = .45f * (1 - Mathf.Clamp01(distance / reach));
            if (volume <= .01f) return;
            source.pitch = 1;
            source.PlayOneShot(implosion, volume);
        }

        /// <summary>Distance (m) up to which breaking ground is heard, and the shortest pause between two sounds of a style (s).</summary>
        public const float BreakReach = 90, BreakPause = .16f;
        /// <summary>Loudest volume of a large break right beside the listener.</summary>
        private const float BreakVolume = .26f;
        private AudioClip rubble, stream, sizzle, chime, grind;
        private readonly float[] nextBreak = new float[GroundBreak.Styles];
        /// <summary>
        /// Sources of their own, used in turn: the pitch of a source also bends the one-shots it already plays, so breaking
        /// ground would detune the siren, the implosion or another style.
        /// </summary>
        private const int BreakVoices = 4;
        private readonly AudioSource[] breakVoices = new AudioSource[BreakVoices];
        private int nextBreakVoice;

        /// <summary>
        /// Variants of the contact sound for the ground that comes apart: falling rubble, a stream into nozzle or maw, hot
        /// rock, dissolving crystal, and the grinding of the big machines.
        /// </summary>
        private void BreakClips()
        {
            rubble = Tone("Geröll", .3f, 130, 48, .7f);
            stream = Tone("Sog", .34f, 210, 420, .6f);
            sizzle = Tone("Glut", .36f, 900, 160, .8f);
            chime = Tone("Auflösung", .4f, 640, 1500, .12f);
            grind = Tone("Mahlwerk", .42f, 74, 52, .5f);
        }

        /// <summary>
        /// Ground breaks in this frame: <paramref name="lumps"/> shown cells of a style, the nearest <paramref name="distance"/>
        /// metres away. Louder for larger breaks, quieter with distance, at most one sound per style and pause.
        /// </summary>
        public void GroundBreaks(BreakStyle style, int lumps, float distance)
        {
            int index = (int)style;
            if ((uint)index >= (uint)nextBreak.Length || Time.time < nextBreak[index]) return;
            float near = 1 - Mathf.Clamp01(distance / BreakReach);
            float volume = BreakVolume * near * near * Mathf.Lerp(.35f, 1, Mathf.Clamp01(lumps / 60f));
            if (volume <= .01f) return;
            nextBreak[index] = Time.time + BreakPause;
            AudioClip clip;
            float pitch = 1;
            switch (style)
            {
                case BreakStyle.Suction: clip = stream; pitch = 1.15f; break;
                case BreakStyle.Lift: clip = stream; pitch = .75f; break;
                case BreakStyle.Vortex: clip = stream; pitch = .5f; break;
                case BreakStyle.Maw: clip = grind; pitch = .7f; break;
                case BreakStyle.Plasma: clip = sizzle; break;
                case BreakStyle.Slabs: clip = sizzle; pitch = 1.3f; break;
                case BreakStyle.Blast: clip = rubble; pitch = .6f; break;
                case BreakStyle.Resonance: clip = rubble; pitch = 1.5f; break;
                case BreakStyle.Dissolve: clip = chime; break;
                case BreakStyle.Crystal: clip = chime; pitch = .8f; break;
                case BreakStyle.Nanites: clip = chime; pitch = 1.7f; volume *= .5f; break;
                case BreakStyle.Auger: clip = grind; break;
                case BreakStyle.Wheel: clip = grind; pitch = 1.35f; break;
                case BreakStyle.Shards: clip = rubble; pitch = 1.25f; break;
                default: clip = rubble; break;
            }
            var voice = breakVoices[nextBreakVoice];
            nextBreakVoice = (nextBreakVoice + 1) % BreakVoices;
            voice.pitch = pitch * Random.Range(.93f, 1.07f);
            voice.PlayOneShot(clip, volume);
        }

        private AudioClip siteFreed;
        /// <summary>Distance (m) up to which a finished excavation site is heard.</summary>
        public const float SiteReach = 220;

        /// <summary>A ruin was dug free: earth runs off, three rising tones, a deep chord (<see cref="SiteChime"/>). Quieter with distance.</summary>
        public void SiteFreed(float distance)
        {
            float volume = .5f * (1 - Mathf.Clamp01(distance / SiteReach));
            if (volume <= .01f) return;
            if (!siteFreed) siteFreed = SiteChime.Create();
            source.pitch = 1;
            source.PlayOneShot(siteFreed, volume);
        }

        public void Contact(MaterialId material)
        {
            source.pitch = material == MaterialId.Soil ? .78f : material == MaterialId.Stone ? 1.05f : 1.45f;
            source.PlayOneShot(drill, .24f);
        }

        /// <summary>Moves the pump voices to the nearest working pumps; pitch and volume follow their effort.</summary>
        private void PumpSound()
        {
            int count = 0;
            if (miner.Buildings)
            {
                var listener = Camera.main ? Camera.main.transform.position : miner.transform.position;
                count = miner.Buildings.WorkingPumps(listener, pumpPositions, pumpEfforts, PumpReach);
            }
            PumpsHeard = count;
            for (int i = 0; i < PumpVoices; i++)
            {
                var voice = pumpVoices[i];
                float target = i < count ? .22f * pumpEfforts[i] : 0;
                voice.volume = Mathf.MoveTowards(voice.volume, target, Time.deltaTime * .5f);
                if (i < count)
                {
                    voice.transform.position = pumpPositions[i];
                    voice.pitch = .8f + .35f * pumpEfforts[i] + i * .04f;
                    if (!voice.isPlaying) voice.Play();
                }
                else if (voice.isPlaying && voice.volume <= 0) voice.Stop();
            }
        }

        /// <summary>One second of machine: two piston thumps on a low hum with a hiss of water, looping without a click.</summary>
        private static AudioClip PumpLoop()
        {
            const int rate = 22050;
            var data = new float[rate];
            var noise = new System.Random(5);
            float hiss = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float beat = (t * 2) % 1;
                float thump = Mathf.Exp(-beat * 14) * Mathf.Sin(2 * Mathf.PI * (60 + 50 * Mathf.Exp(-beat * 20)) * beat * .5f);
                float hum = .16f * Mathf.Sin(2 * Mathf.PI * 55 * t) + .08f * Mathf.Sin(2 * Mathf.PI * 110 * t);
                hiss += ((float)noise.NextDouble() * 2 - 1 - hiss) * .3f;
                float wash = hiss * .1f * (.5f + .5f * Mathf.Sin(2 * Mathf.PI * 2 * t - 1.2f));
                data[i] = Mathf.Clamp(thump * .55f + hum + wash, -1, 1);
            }
            var clip = AudioClip.Create("Pumpe", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Update()
        {
            PumpSound();
            var freight = miner.Elevator.Freight;
            var ear = Camera.main;
            cannon.Update(miner.Elevator, ear ? ear.transform.position : miner.transform.position);
            // The loader arm starts with a container, drops it into the barrel; the arrival of a shot in orbit.
            if (freight.Flying != MaterialId.None && freight.Flying != lastFlight && !freight.Returning)
            {
                source.pitch = 1;
                source.PlayOneShot(launch, .2f);
            }
            if (freight.Returning && !returning)
            {
                source.pitch = 1;
                source.PlayOneShot(clunk, .3f);
            }
            if (arrivals >= 0 && freight.Arrivals > arrivals)
            {
                source.pitch = 1;
                source.PlayOneShot(arrival, .2f);
            }
            lastFlight = freight.Flying;
            returning = freight.Returning;
            arrivals = freight.Arrivals;
            // Siren while the platform warns and sinks.
            if (miner.Elevator.PlatformAlarm && Time.time >= nextSiren)
            {
                nextSiren = Time.time + .9f;
                source.pitch = 1;
                source.PlayOneShot(siren, .22f);
            }
        }

        private static AudioClip Tone(string name, float seconds, float start, float end, float grit)
        {
            const int rate = 22050;
            var data = new float[(int)(seconds * rate)];
            var noise = new System.Random(27);
            float phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length;
                phase += 2 * Mathf.PI * Mathf.Lerp(start, end, t) / rate;
                float envelope = Mathf.Min(t * 28, 1) * (1 - t) * (1 - t);
                float harmonic = .72f * Mathf.Sin(phase) + .24f * Mathf.Sin(2 * phase);
                data[i] = envelope * Mathf.Lerp(harmonic, 2 * (float)noise.NextDouble() - 1, grit);
            }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            Destroy(drill);
            Destroy(launch);
            Destroy(arrival);
            Destroy(siren);
            cannon?.Dispose();
            Destroy(clunk);
            Destroy(implosion);
            if (siteFreed) Destroy(siteFreed);
            Destroy(pumpLoop);
            foreach (var clip in alien) Destroy(clip);
            Destroy(rubble);
            Destroy(stream);
            Destroy(sizzle);
            Destroy(chime);
            Destroy(grind);
        }
    }
}
