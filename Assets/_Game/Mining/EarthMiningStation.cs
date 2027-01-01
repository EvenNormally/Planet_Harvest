using PlanetHarvest.Audio;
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

        private void PrepareLicenses() =>
            Licenses = new UpgradeLicenses { BeamLicence = () => Beams ? Beams.License : BeamTiers.MkI };

        /// <summary>Opens the station menu at a desk of the upgrade room. It shows the areas of all desks within reach and starts with this one.</summary>
        public void OpenDesk(StationDesk desk)
        {
            // The tool wall has no window (#524): its mounts are used directly (UseMount).
            if (Location != CrewLocation.Station || desk == StationDesk.Tools) return;
            SetMenu(FieldMenu.Workshop);
            Desk = desk;
        }

        /// <summary>
        /// The interaction key at a mount of the tool wall: buys what hangs there, equips it when it is owned, buys the next
        /// scanner stage or a bundle of dynamite (<see cref="ToolOffer"/>). No window; what does not work says why. A guest
        /// asks the host, who checks with the same offer and answers.
        /// </summary>
        public bool UseMount(int place)
        {
            if (Location != CrewLocation.Station || (uint)place >= StationLayout.ToolPlaces) return false;
            var tools = Equipment.Tools;
            var offer = ToolOffer.For(place, tools, Equipment.Consumables, Elevator.Freight);
            if (!offer.Possible)
            {
                string reason = offer.Reason();
                if (reason != null)
                {
                    SoundBoard.Play(SoundId.UiDenied);
                    Notify(reason);
                }
                return false;
            }
            if (!BuysAt(StationDesk.Tools)) return false;
            if (place == ToolRoom.ScannerPlace) return ChooseScannerLevel();
            if (place == ToolRoom.ExplosivePlace) return ChooseConsumable(Player.ConsumableKind.Dynamite);
            bool done = EquipTool((Player.MiningTool)place);
            if (done && offer.Action == MountAction.Buy && !Crew.IsGuest) Notify(Localization.Format("station.bought", ToolRoom.NameOf(place)));
            return done;
        }

        /// <summary>The red switch of the cupola shutters is under the crosshair and within reach.</summary>
        public bool AtShutterSwitch { get; private set; }

        /// <summary>
        /// The interaction key at the red switch on the rail of the cupola: shuts the shutters or opens them, for the whole
        /// crew (#636). A guest asks the host. While they are on their way the switch does nothing.
        /// </summary>
        public bool UseShutterSwitch()
        {
            if (Location != CrewLocation.Station || !Hub || !Hub.HasShutters) return false;
            if (Hub.ShuttersBusy)
            {
                SoundBoard.Play(SoundId.UiDenied);
                return false;
            }
            bool shut = !Hub.ShuttersShut;
            if (Crew.IsGuest) Crew.Request("cupola", shut ? 1 : 0);
            else Hub.ShutCupola(shut);
            return true;
        }

        /// <summary>
        /// A crew member stands at <paramref name="desk"/>: the one rule for purchases of solo, host and guests. Position in
        /// save convention (<see cref="CrewPosition"/>: station-local aboard).
        /// </summary>
        public bool NearDesk(StationDesk desk, CrewLocation location, Vector3 position) =>
            location == CrewLocation.Station && Hub && Hub.NearDesk(desk, position);

        /// <summary>The local player stands at <paramref name="desk"/>.</summary>
        public bool NearDesk(StationDesk desk) => NearDesk(desk, Location, CrewPosition);

        /// <summary>
        /// The local player may buy at <paramref name="desk"/>: the desk is within reach (says so if not) and its menu open.
        /// The tool wall has no menu: there the place alone counts.
        /// </summary>
        private bool BuysAt(StationDesk desk)
        {
            if (desk != StationDesk.Tools && Menu != FieldMenu.Workshop) return false;
            if (NearDesk(desk)) return true;
            SoundBoard.Play(SoundId.UiDenied);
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
                if (BeamTiers.Hovers(Beams.License)) NoticeTo(owner, "beam.licenseHover", BeamTiers.Numeral(Beams.License));
                else NoticeTo(owner, "beam.licenseBought", BeamTiers.Numeral(Beams.License) + "|" + Beams.LastRaised);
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
            if (Crew.IsGuest)
            {
                Crew.RequestLicense(line, owned + 1, owned);
                AwaitPurchase();
                return true;
            }
            return HeardPurchase(BuyLicense(line, owned + 1, owned, Location, CrewPosition, RiderId));
        }
    }
}
