using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The desks aboard the station: every purchase belongs to one, and solo, host and guest check that the buyer stands
    /// there (<see cref="SpaceStationHub.NearDesk"/>). The tool room has <see cref="Tools"/>, the upgrade room the others.
    /// The station model names its desks by these numbers: only append.
    /// </summary>
    public enum StationDesk
    {
        /// <summary>Tool wall: buy and equip hand tools, residue scanner, dynamite and blast charge.</summary>
        Tools = 0,
        /// <summary>Stages of the owned hand tools.</summary>
        ToolStages = 1,
        /// <summary>Backpack sizes.</summary>
        Pack = 2,
        /// <summary>Stages of the owned vehicles.</summary>
        Vehicles = 3,
        /// <summary>Licences for the stages of buildings and machines (<see cref="Progression.UpgradeLicenses"/>).</summary>
        Machines = 4,
        /// <summary>Tractor beam licences.</summary>
        Beam = 5
    }

    public static class StationDesks
    {
        public const int Count = (int)StationDesk.Beam + 1;

        private static readonly string[] NameKeys = { "bank.tools", "bank.toolStages", "bank.pack", "bank.vehicles", "bank.machines", "bank.beam" };

        /// <summary>Text key of a desk's name (its sign aboard and its tab in the station menu).</summary>
        public static string NameKey(StationDesk desk) => NameKeys[Mathf.Clamp((int)desk, 0, NameKeys.Length - 1)];

        /// <summary>Desk that sells the licences of an upgrade line (<see cref="Buildings.BuildingCatalog.UpgradeLines"/>).</summary>
        public static StationDesk ForLicence(string line) =>
            line == Progression.UpgradeLicenses.BeamLine ? StationDesk.Beam : StationDesk.Machines;
    }
}
