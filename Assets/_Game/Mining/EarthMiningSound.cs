using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;
using VehicleBay = PlanetHarvest.Vehicles.VehicleBay;
using VehicleKind = PlanetHarvest.Vehicles.VehicleKind;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// What the sounds of the player read from the game, and the answers its actions give by ear (Audio/PlayerSound,
    /// ToolSound). Display only: nothing here changes, saves or sends anything.
    /// </summary>
    public sealed partial class EarthMining
    {
        /// <summary>The hand tool took its input in this frame: no window, build mode, vehicle or lift in the way.</summary>
        internal bool ToolLive => lastToolFrame == Time.frameCount;
        /// <summary>A running, charging or sweeping tool is held down in this frame.</summary>
        internal bool ToolHeld => ToolLive && trigger.Holding;
        /// <summary>A filtered or multi-mark scan is still searching; <see cref="ScanFound"/> follows.</summary>
        internal bool Searching => residueSearch.Running;
        /// <summary>The hands are on something else than the tool: a vehicle, the lift, the build plan, dismantling, linking.</summary>
        internal bool HandsBusy => Riding != null || lift != null || demolishing || linking || Menu == FieldMenu.Build ||
            (Planner != null && Planner.Active != BuildChoice.None);

        /// <summary>Places for swarms (host and solo; a guest does not know where they are).</summary>
        internal const int SwarmPlaces = 2 * Core.CrewRoster.MaxPlayers;

        /// <summary>Where the swarm of a place eats right now; false when none is out.</summary>
        internal bool SwarmAt(int place, out Vector3 world)
        {
            world = default;
            var swarm = swarms[place];
            if (swarm == null || !swarm.Running) return false;
            world = planet.transform.TransformPoint(AlienToolRules.Centre(swarm.Head));
            return true;
        }

        /// <summary>The last swarm of a place came to its end (false after a load took it away).</summary>
        internal bool SwarmEnded(int place) => swarms[place] != null && !swarms[place].Running;

        /// <summary>
        /// Everything bought so far as one number, skills apart: a guest hears its purchase when the host's answer raises it.
        /// </summary>
        internal int Holdings(bool skills)
        {
            int sum = 0;
            if (skills)
            {
                for (int i = 0; i < SkillCatalog.Count; i++) sum += Equipment.Upgrades.Skills.Level(i);
                return sum;
            }
            for (int i = 0; i < MiningTools.Count; i++)
                if (Equipment.Tools.Owns((MiningTool)i)) sum += 1 + Equipment.Tools.Level((MiningTool)i);
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++) sum += Equipment.Upgrades.Level((UpgradeAxis)i);
            for (int i = 0; i < Consumables.KindCount; i++) sum += Equipment.Consumables.Count((ConsumableKind)i);
            sum += Equipment.Tools.ScannerLevel + Equipment.Consumables.BlastLevel;
            for (int i = 0; Vehicles && i < VehicleBay.Count; i++) sum += Vehicles.Level((VehicleKind)i);
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; Licenses != null && i < lines.Count; i++) sum += Licenses.Level(lines[i]);
            return sum;
        }

        /// <summary>A purchase decided here: bought or refused.</summary>
        private static bool HeardPurchase(bool bought, SoundId sound = SoundId.Purchase)
        {
            SoundBoard.Play(bought ? sound : SoundId.UiDenied);
            return bought;
        }

        /// <summary>A guest asked the host to buy something.</summary>
        private void AwaitPurchase(bool skill = false)
        {
            if (feedback) feedback.Tools.AwaitPurchase(skill);
        }

        /// <summary>An action that took hold, or was refused.</summary>
        private static bool HeardAnswer(bool done, SoundId sound)
        {
            SoundBoard.Play(done ? sound : SoundId.UiDenied);
            return done;
        }
    }
}
