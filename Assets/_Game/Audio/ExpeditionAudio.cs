using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The sound of an expedition, on the player: opens the <see cref="SoundBoard"/> with the bank of the model library
    /// and starts the parts that listen to the game (body, tools, crew, machines, logistics, vehicles, ambience). Sound is display
    /// only: it follows from state that host and guest already have, and is never saved or sent. Without a bank the game
    /// is silent but for the synthesized cannon, finale and site chime.
    /// </summary>
    public sealed class ExpeditionAudio : MonoBehaviour
    {
        private EarthMining miner;
        private CannonVoice cannon;
        private AudioSource fallback;
        private AudioClip siteFreed;

        public PlayerSound Body { get; private set; }
        public ToolSound Tools { get; private set; }
        public CrewSound Crew { get; private set; }
        public MachineSound Machines { get; private set; }
        public LogisticsSound Logistics { get; private set; }
        public VehicleSound Vehicles { get; private set; }
        public AmbienceSound Ambience { get; private set; }

        /// <summary>Pump voices sounding right now (tests).</summary>
        public int PumpsHeard => Machines ? Machines.PumpsHeard : 0;

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            var models = owner.Elevator ? owner.Elevator.Models : null;
            SoundBoard.Open(models ? models.Sounds : null);
            cannon = new CannonVoice(transform);
            Body = gameObject.AddComponent<PlayerSound>();
            Body.Initialize(owner);
            Tools = gameObject.AddComponent<ToolSound>();
            Tools.Initialize(owner);
            Crew = gameObject.AddComponent<CrewSound>();
            Crew.Initialize(owner);
            Machines = gameObject.AddComponent<MachineSound>();
            Machines.Initialize(owner);
            Logistics = gameObject.AddComponent<LogisticsSound>();
            Logistics.Initialize(owner);
            Vehicles = gameObject.AddComponent<VehicleSound>();
            Vehicles.Initialize(owner);
            Ambience = gameObject.AddComponent<AmbienceSound>();
            Ambience.Initialize(owner);
        }

        /// <summary>The impact sound of a material under a tool (None for what gives no sound, like water).</summary>
        public static SoundId ImpactOf(MaterialId material)
        {
            switch (material)
            {
                case MaterialId.Regolith: return SoundId.ImpactRegolith;
                case MaterialId.Stone: return SoundId.ImpactStone;
                case MaterialId.Soil: return SoundId.ImpactSoil;
                case MaterialId.IronOre:
                case MaterialId.CopperOre:
                case MaterialId.Gold:
                case MaterialId.Titanium:
                case MaterialId.AlienAlloy: return SoundId.ImpactOre;
                case MaterialId.Quartz:
                case MaterialId.Crystal: return SoundId.ImpactCrystal;
                case MaterialId.Biomass: return SoundId.ImpactBiomass;
                case MaterialId.CoreMaterial:
                case MaterialId.PlanetHeart: return SoundId.ImpactHeart;
                default: return SoundId.None;
            }
        }

        /// <summary>The cue of an alien tool when it is used (no cue for the classic tools).</summary>
        public void AlienCue(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.ResonanceFork: SoundBoard.Play(SoundId.HitFork); break;
                case MiningTool.PlasmaLash: SoundBoard.Play(SoundId.HitLash); break;
                case MiningTool.GravityGrapple: SoundBoard.Play(SoundId.HitGrapple); break;
                case MiningTool.PhaseSplitter: SoundBoard.Play(SoundId.HitSplitter); break;
                case MiningTool.NaniteSwarm: SoundBoard.Play(SoundId.SwarmOut); break;
                case MiningTool.SingularityLauncher: SoundBoard.Play(SoundId.SingularityThrow); break;
            }
        }

        /// <summary>The singularity's collapse, quieter with distance (0 beyond <paramref name="reach"/>).</summary>
        public void Implosion(float distance, float reach)
        {
            float volume = 1 - Mathf.Clamp01(distance / reach);
            if (volume > .02f) SoundBoard.Play(SoundId.Implosion, volume);
        }

        /// <summary>Distance (m) up to which breaking ground is heard.</summary>
        public const float BreakReach = 90;

        /// <summary>
        /// Ground breaks in this frame: <paramref name="lumps"/> shown cells of a style, the nearest <paramref name="distance"/>
        /// metres away. Louder for larger breaks, quieter with distance; the bank keeps the pause between two of a kind.
        /// </summary>
        public void GroundBreaks(BreakStyle style, int lumps, float distance)
        {
            float volume = SoundRules.Rolloff(distance, BreakReach) * Mathf.Lerp(.4f, 1, Mathf.Clamp01(lumps / 60f));
            if (volume <= .02f) return;
            SoundId id;
            float pitch = 1;
            switch (style)
            {
                case BreakStyle.Suction: id = SoundId.BreakStream; pitch = 1.15f; break;
                case BreakStyle.Lift: id = SoundId.BreakStream; pitch = .75f; break;
                case BreakStyle.Vortex: id = SoundId.BreakStream; pitch = .5f; break;
                case BreakStyle.Maw: id = SoundId.BreakGrind; pitch = .7f; break;
                case BreakStyle.Plasma: id = SoundId.BreakSizzle; break;
                case BreakStyle.Slabs: id = SoundId.BreakSizzle; pitch = 1.3f; break;
                case BreakStyle.Blast: id = SoundId.BreakRubble; pitch = .6f; break;
                case BreakStyle.Resonance: id = SoundId.BreakRubble; pitch = 1.5f; break;
                case BreakStyle.Dissolve: id = SoundId.BreakChime; break;
                case BreakStyle.Crystal: id = SoundId.BreakChime; pitch = .8f; break;
                case BreakStyle.Nanites: id = SoundId.BreakChime; pitch = 1.7f; volume *= .5f; break;
                case BreakStyle.Auger: id = SoundId.BreakGrind; break;
                case BreakStyle.Wheel: id = SoundId.BreakGrind; pitch = 1.35f; break;
                case BreakStyle.Shards: id = SoundId.BreakRubble; pitch = 1.25f; break;
                default: id = SoundId.BreakRubble; break;
            }
            SoundBoard.Play(id, volume, pitch);
        }

        /// <summary>Distance (m) up to which a finished excavation site is heard.</summary>
        public const float SiteReach = 220;

        /// <summary>A ruin was dug free: earth runs off, three rising tones, a deep chord. Quieter with distance.</summary>
        public void SiteFreed(float distance)
        {
            float volume = 1 - Mathf.Clamp01(distance / SiteReach);
            if (volume <= .02f) return;
            if (SoundBoard.Play(SoundId.SiteFreed, volume)) return;
            if (SoundBoard.Has(SoundId.SiteFreed)) return;
            // No bank: the synthesized chime of old.
            if (!fallback) fallback = SynthClip.Source(transform, "Grabungsklang");
            if (!siteFreed) siteFreed = SiteChime.Create();
            fallback.PlayOneShot(siteFreed, .5f * volume);
        }

        /// <summary>A tool touches material.</summary>
        public void Contact(MaterialId material)
        {
            var id = ImpactOf(material);
            if (id != SoundId.None) SoundBoard.Play(id);
        }

        /// <summary>Moves the pump voices to the nearest working pumps (name and shape are read by a test).</summary>
        private void PumpSound()
        {
            if (Machines) Machines.Pumps();
        }

        private void Update()
        {
            PumpSound();
            var elevator = miner.Elevator;
            if (elevator) cannon.Update(elevator, SoundBoard.EarPosition(miner.transform.position));
        }

        private void OnDestroy()
        {
            cannon?.Dispose();
            if (siteFreed) Destroy(siteFreed);
        }
    }
}
