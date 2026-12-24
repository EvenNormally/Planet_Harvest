using PlanetHarvest.Logistics;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    // Desks of the station: where a purchase is allowed, the menu of a desk and the licences.
    public sealed partial class EarthMining
    {
        /// <summary>Licences for the stages of buildings and machines, shared by the crew (saved and replicated).</summary>
        public UpgradeLicenses Licenses { get; private set; }

        /// <summary>Desk whose menu is open; null = no desk (the menu was opened without one and shows every area).</summary>
        public StationDesk? Desk { get; private set; }

        /// <summary>Card the desk menu opens on (index in its area, e.g. the <see cref="Player.MiningTool"/>); -1 = the first.</summary>
        public int DeskOffer { get; private set; } = -1;

        private void PrepareLicenses() =>
            Licenses = new UpgradeLicenses { BeamLicence = () => Beams ? Beams.License : BeamTiers.MkI };

        /// <summary>
        /// Opens the station menu at a desk. It shows the areas of all desks within reach and starts with this one;
        /// <paramref name="offer"/> picks a card of it (tool wall: the tool looked at).
        /// </summary>
        public void OpenDesk(StationDesk desk, int offer = -1)
        {
            if (Location != CrewLocation.Station) return;
            SetMenu(FieldMenu.Workshop);
            Desk = desk;
            DeskOffer = offer;
        }

        /// <summary>
        /// A crew member stands at <paramref name="desk"/>: the one rule for purchases of solo, host and guests. Position in
        /// save convention (<see cref="CrewPosition"/>: station-local aboard).
        /// </summary>
        public bool NearDesk(StationDesk desk, CrewLocation location, Vector3 position) =>
            location == CrewLocation.Station && Hub && Hub.NearDesk(desk, position);

        /// <summary>The local player stands at <paramref name="desk"/>.</summary>
        public bool NearDesk(StationDesk desk) => NearDesk(desk, Location, CrewPosition);

        /// <summary>The local player may buy at <paramref name="desk"/>: its menu is open and the desk within reach (says so if not).</summary>
        private bool BuysAt(StationDesk desk)
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (NearDesk(desk)) return true;
            Notify(Localization.Text("station.deskFar"));
            return false;
        }

        // ------------------------------------------------------------------ licences

        /// <summary>
        /// Buys the licence (<paramref name="line"/>, <paramref name="level"/>) for the crew (host and solo; the result goes to
        /// crew member <paramref name="owner"/>). Only the next stage of a line is on sale: an older or repeated request
        /// (<paramref name="seen"/> = the stage the buyer saw as owned) buys nothing.
        /// </summary>
        public bool BuyLicense(string line, int level, int seen, CrewLocation location, Vector3 position, int owner)
        {
            if (!UpgradeLicenses.IsLine(line)) return false;
            var desk = StationDesks.ForLicence(line);
            if (!NearDesk(desk, location, position)) { NoticeTo(owner, "station.deskFar"); return false; }
            int owned = Licenses.Level(line);
            if (seen != owned || level != owned + 1) return false;
            if (line == UpgradeLicenses.BeamLine)
            {
                if (!Beams.TryBuyLicense(Elevator.Freight, out string reason)) { SayTo(owner, reason); return false; }
                NoticeTo(owner, "beam.licenseBought", BeamTiers.Numeral(Beams.License));
            }
            else
            {
                if (!Licenses.TryBuy(line, Elevator.Freight, out string problem, out object argument))
                {
                    NoticeTo(owner, problem, argument?.ToString());
                    return false;
                }
                NoticeTo(owner, "license.bought", Localization.Text("building." + line) + "|" + (level + 1));
            }
            Hub.PlayUpgrade(desk, level, desk == StationDesk.Beam ? level : UpgradeBay.LineIndex(line));
            return true;
        }

        /// <summary>Station menu: the next licence of a line (a guest asks the host with the stage it saw).</summary>
        public bool ChooseLicense(string line)
        {
            if (!BuysAt(StationDesks.ForLicence(line))) return false;
            int owned = Licenses.Level(line);
            if (Crew.IsGuest) { Crew.RequestLicense(line, owned + 1, owned); return true; }
            return BuyLicense(line, owned + 1, owned, Location, CrewPosition, RiderId);
        }
    }
}
