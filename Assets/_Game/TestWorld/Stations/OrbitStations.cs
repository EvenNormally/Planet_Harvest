using System.Collections;
using PlanetHarvest.Core;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.TestWorld.Stations
{
    /// <summary>
    /// 15: the orbital station. Its rooms, fittings, teleporter show, tool wall and windows through the calls of the
    /// developer panel (<see cref="DeveloperMode"/>); the sign and the teleport of the station stay on the ground. It shares
    /// the plot of station 12 and owns nothing in it (15, not 13: the last digit places the sign beside the plot's own one).
    /// </summary>
    internal sealed class OrbitStation : TestStation
    {
        /// <summary>Seconds aboard before the way back: the show of the arrival ends first.</summary>
        private const float Stay = 3;
        /// <summary>Seconds between arriving at a place and the show there: the eye finds its way first.</summary>
        private const float Settle = .6f;

        public OrbitStation() : base("15", "12")
        {
            Scenario("aboard", () => Shown(Developer.BoardStation()));
            Scenario("tools", () => Shown(Developer.StandAtDesk(StationDesk.Tools, 0)));
            for (int i = 1; i < StationDesks.Count; i++)
            {
                var desk = (StationDesk)i;
                Scenario("desk" + i, () => Fittings(desk));
            }
            Scenario("jump", Jump);
            Scenario("travel", TravelBothWays);
            Scenario("wallLocked", () => Wall(0));
            Scenario("wallOffered", () => Wall(1));
            Scenario("wallOwned", () => Wall(2));
            Scenario("wallOff", () => Wall(-1));
            Scenario("limb", () => Cupola(.25f));
            Scenario("pond", () => Cupola(0));
            Scenario("plain", () => Textures(false));
            Scenario("textured", () => Textures(true));
            Scenario("ground", () => Shown(World.Teleport(this)));
        }

        private DeveloperMode Developer => Miner.GetComponent<DeveloperMode>();

        /// <summary>Closes the window so that the picture is seen; a refusal is noted instead.</summary>
        private bool Shown(bool done)
        {
            if (!done)
            {
                Notes.Add("Raumstation: abgelehnt (Fahrzeug, Finale oder Gast)");
                return false;
            }
            var panel = Miner.GetComponent<TestGroundPanel>();
            if (panel && panel.Open) panel.SetOpen(false);
            return true;
        }

        /// <summary>Every stage of a desk, each with the next thing the desk sells.</summary>
        private IEnumerator Fittings(StationDesk desk)
        {
            var developer = Developer;
            if (!Shown(developer.StandAtFitting(desk))) yield break;
            for (float until = Time.time + Settle; Time.time < until;) yield return null;
            if (!Shown(developer.PlayFittings(desk, -1))) yield break;
            while (developer.PlayingFittings) yield return null;
        }

        private IEnumerator Jump()
        {
            if (!Shown(Developer.StandAtPad())) yield break;
            for (float until = Time.time + Settle; Time.time < until;) yield return null;
            Shown(Developer.ShowTeleporter(CrewLocation.Station));
        }

        private IEnumerator TravelBothWays()
        {
            if (!Shown(Developer.BoardStation())) yield break;
            for (float until = Time.time + Stay; Time.time < until;) yield return null;
            Shown(Developer.LeaveStation());
        }

        /// <summary>In the middle of the tool room, along the aisle past the mounts.</summary>
        private void Wall(int state) => Shown(Developer.PreviewTools(state) && Developer.StandAtDesk(StationDesk.Tools, 7));

        private void Cupola(float phase) => Shown(Developer.SetOrbitPhase(phase) && Developer.StandAtWindow());

        /// <summary>The player stays where they are; from the ground they go aboard first.</summary>
        private void Textures(bool on) =>
            Shown(Developer.SetStationTextures(on) && (Miner.Location == CrewLocation.Station || Developer.StandAtDesk(StationDesk.Tools, 0)));

        /// <summary>Nothing of the shows outlives the station: real tool wall, detail textures on, player on the ground.</summary>
        internal override void OnClear()
        {
            var developer = Developer;
            if (!developer) return;
            developer.StopFittings();
            developer.PreviewTools(-1);
            developer.SetStationTextures(true);
            if (Miner.Location == CrewLocation.Station) World.Teleport(this);
        }

        internal override void Collect(StationReport report)
        {
            var hub = Miner.Hub;
            if (!hub) return;
            report.Check("testworld.row.stationModel", hub.Layout.FromModel);
            report.Info("testworld.row.aboard", Miner.Location == CrewLocation.Station ? 1 : 0, StationUnit.YesNo);
            report.Info("testworld.row.fitting", hub.Bay && hub.Bay.Running ? 1 : 0, StationUnit.YesNo);
            report.Info("testworld.row.orbit", hub.Phase);
        }

        /// <summary>Between the signs of stations 12 and 15, both in view.</summary>
        internal override Vector3? StandAt(StationKit kit) => kit.At(Place, 3, -Place.Radius - 7);
    }
}
