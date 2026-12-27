using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// One other crew member as this machine keeps it. On the host: a guest seat (1–3) with everything the host decides
    /// for it (backpack, tools, upgrades, consumables, pins, recharge, continuous cut, uplink) and its link state. On a
    /// guest: the host or a fellow guest, shown as an avatar from the poses of the host's updates. The backpack exists
    /// also while the member is away, so the host saves it and counts it in the material balance.
    /// </summary>
    public sealed class CrewMember
    {
        public readonly int Seat;
        /// <summary>Host: transport peer of the connected member, -1 while away.</summary>
        public int Peer = -1;
        /// <summary>Host: the member passed the handshake and got its world. Guest: the host lists it as connected.</summary>
        public bool Ready;
        /// <summary>Host: epoch of the world this member got; its intents must carry it.</summary>
        public int Epoch;
        /// <summary>Host: when an unanswered link is given up, and when a refused link is dropped (-1 none).</summary>
        public float HandshakeDeadline, RejectDropAt = -1;
        public string RejectMessage;
        public string Id = string.Empty, Name = string.Empty;

        public readonly HarvestInventory Pack = new HarvestInventory(EarthMining.PackCapacity);
        public readonly MiningTools Tools = new MiningTools();
        public ToolUpgrades Upgrades;
        public readonly Consumables Consumables = new Consumables();
        public readonly HotbarPins Pins = new HotbarPins();
        public readonly ToolCooldowns Cooldowns = new ToolCooldowns();
        public readonly ContinuousCut Cut = new ContinuousCut();
        public readonly PackUplinkDriver Uplink = new PackUplinkDriver();
        /// <summary>Checked arc bends or multi grab marks of the last "cut" (reused buffer).</summary>
        public readonly Vector3Int[] Points = new Vector3Int[AlienToolRules.ShotPoints];
        public float SuckUntil = -1, ChargeBegan = -1, HeatStart;
        public float NextThrow, NextCut;
        public Vector3 Eye, Forward;
        /// <summary>Host: cuts of this guest into plants (volatile, never saved) and when it last aimed at one.</summary>
        public readonly PlantCutting PlantCuts = new PlantCutting();
        private float plantAt = -10;

        public Vector3 Position;
        public Quaternion Rotation = Quaternion.identity;
        /// <summary>Display only: the way of the avatar between the poses that arrive ten times a second.</summary>
        public PoseBuffer Shown;
        /// <summary>Display only: the place <see cref="Shown"/> was last filled for (a change of place is never eased).</summary>
        public int ShownLocation = -1;
        public Station.CrewLocation Location;
        public DrillProfile Profile;
        /// <summary>Teleport the host granted; stale pose packets from before it are ignored until it lands.</summary>
        public int GrantedLocation = -1;
        public float GrantedUntil;

        public Transform Avatar;
        /// <summary>The visible miner on <see cref="Avatar"/> (null while the avatar is the old fallback figure).</summary>
        public Characters.CharacterAvatar Figure;
        /// <summary>Cosmetic look of this member (CharacterLook text, validated); null until the member sent one.</summary>
        public string Look;
        /// <summary>When the host last accepted a look from this member (spam guard).</summary>
        public float LookAt = -10;
        /// <summary>Display flags of the member (network only, <see cref="ExpeditionCrew.ActMask"/>): hands, swimming,
        /// riding, and the last one-shot gesture with its counter.</summary>
        public int Act;
        /// <summary>Gesture counter last played on this member's figure (-1: none seen yet, the first one only syncs).</summary>
        public int GestureSeen = -1;
        /// <summary>Last gesture played on this member's figure and when (unscaled seconds): the high-five rule reads it.</summary>
        public int GestureCode;
        public float GestureAt = float.NegativeInfinity;
        /// <summary>Host: when this member last nudged somebody (spam guard).</summary>
        public float NudgeAt = -10;
        public TMPro.TextMeshPro Tag;

        public CrewMember(int seat, UpgradeCatalog catalog)
        {
            Seat = seat;
            Upgrades = new ToolUpgrades(catalog);
            Pack.Resize(Upgrades.Capacity);
        }

        public bool Connected => Peer >= 0;

        /// <summary>
        /// Host: cutting time a "plant" intent stands for, measured with the host's clock. Intents come about every tenth of
        /// a second while the guest holds its tool; a pause counts as a new start, more packets never cut faster.
        /// </summary>
        public float PlantSeconds(float now)
        {
            float passed = now - plantAt;
            plantAt = now;
            return passed > PlantPause ? PlantFirst : Mathf.Max(0, passed);
        }

        private const float PlantPause = .35f, PlantFirst = .05f;

        /// <summary>Running tool holds and recharges end (load, leave, back to solo).</summary>
        public void ResetActions()
        {
            Cooldowns.Reset();
            Cut.Release();
            PlantCuts.Clear();
            SuckUntil = -1;
            ChargeBegan = -1;
            HeatStart = 0;
            Uplink.Reset();
        }

        /// <summary>Starter state of a seat nobody held (empty pack, first tool, no skills, starter stock, no pins).</summary>
        public void ResetToStarter(UpgradeCatalog catalog)
        {
            Upgrades = new ToolUpgrades(catalog);
            var starter = new MinerSnapshot();
            starter.Apply(Pack, Tools, Upgrades);
            Pack.Resize(Upgrades.Capacity);
            Consumables.Restore(null);
            Pins.Restore(null);
            Profile = default;
            Location = Station.CrewLocation.Planet;
            GrantedLocation = -1;
            ResetActions();
        }
    }
}
