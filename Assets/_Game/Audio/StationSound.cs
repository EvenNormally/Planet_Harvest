using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// The space station and its teleporter pads (<see cref="StationTone"/>): fans, the tool wall, desks that wake, the crew
    /// that cheers, crew members who come and go. Doors and the upgrade room sound where they move (<see cref="SpaceStationHub"/>,
    /// <see cref="UpgradeBay"/>). Driven by <see cref="LogisticsSound"/>.
    /// </summary>
    internal sealed class StationSound
    {
        private const int FanVoices = 2;
        private const float FanReach = 15;

        private readonly SoundVoices fans = new SoundVoices(FanVoices, .4f);
        private readonly bool[] open = new bool[StationLayout.ToolPlaces];
        private readonly Vector3[] seen = new Vector3[CrewRoster.MaxPlayers];
        private readonly bool[] present = new bool[CrewRoster.MaxPlayers];
        private int owned, scanner, dynamite, cheers, desk = -1;
        private MiningTool active;

        /// <summary>One frame. <paramref name="quiet"/>: take over what stands without a sound (loaded, joined).</summary>
        public void Step(EarthMining miner, Vector3 ear, bool quiet)
        {
            var hub = miner.Hub;
            var layout = hub.Layout;
            bool aboard = miner.Location == CrewLocation.Station;
            fans.Begin(ear);
            for (int i = 0; i < layout.Fans.Length; i++)
                if (layout.Fans[i]) fans.Offer(i, SoundId.StationFanLoop, layout.Fans[i].position, .8f, 1 + (i % 3 - 1) * .04f, FanReach);
            fans.End();
            if (miner.Equipment) ToolWall(miner, hub, layout, aboard, quiet);
            Desks(miner, layout, aboard, quiet);
            if (hub.Cheers != cheers && !quiet)
                CarriedSound.Play(SoundId.CrewCheer, hub.ToWorld((layout.Crew[0].position + layout.Crew[1].position) * .5f + Vector3.up));
            cheers = hub.Cheers;
            Pads(miner, hub, quiet);
        }

        /// <summary>Everything silent (the owner goes).</summary>
        public void Stop() => fans.Stop();

        /// <summary>Bars that swing away, and what the player takes off the wall or buys there.</summary>
        private void ToolWall(EarthMining miner, SpaceStationHub hub, StationLayout layout, bool aboard, bool quiet)
        {
            var tools = miner.Equipment.Tools;
            int bar = -1;
            for (int i = 0; i < open.Length; i++)
            {
                if (quiet)
                {
                    // The wall itself is only brought up to date while somebody looks at it.
                    open[i] = ToolRoom.State(i, tools, miner.Elevator.Freight, out _, out _) != MountState.Locked;
                    continue;
                }
                if (open[i] || !hub.Tools || hub.Tools.Shown(i) < MountState.Offered) continue;
                open[i] = true;
                bar = i;
            }
            if (bar >= 0 && aboard) CarriedSound.Play(SoundId.ToolWallBar, hub.ToWorld(layout.Tools[bar].position));

            int nowOwned = tools.Ownership, nowScanner = tools.ScannerLevel, nowDynamite = miner.Equipment.Consumables.Count(ConsumableKind.Dynamite);
            var nowActive = tools.Active;
            int taken = -1;
            if ((nowOwned & ~owned) != 0) taken = Lowest(nowOwned & ~owned);
            else if (nowScanner > scanner) taken = ToolRoom.ScannerPlace;
            else if (nowDynamite > dynamite) taken = ToolRoom.ExplosivePlace;
            else if (nowActive != active && miner.Spot && miner.Spot.Desk == StationDesk.Tools && miner.Spot.Place == (int)nowActive) taken = (int)nowActive;
            owned = nowOwned;
            scanner = nowScanner;
            dynamite = nowDynamite;
            active = nowActive;
            if (taken >= 0 && taken < layout.Tools.Length && aboard && !quiet)
                CarriedSound.Play(SoundId.ToolWallTake, hub.ToWorld(layout.Tools[taken].position));
        }

        private static int Lowest(int bits)
        {
            int at = 0;
            while ((bits >> at & 1) == 0) at++;
            return at;
        }

        /// <summary>The desk in front of the player wakes.</summary>
        private void Desks(EarthMining miner, StationLayout layout, bool aboard, bool quiet)
        {
            int nearest = -1;
            float distance = float.PositiveInfinity, awake = float.PositiveInfinity;
            if (aboard)
            {
                Vector3 body = miner.CrewPosition;
                for (int i = (int)StationDesk.ToolStages; i < layout.Desks.Length; i++)
                {
                    Vector3 way = layout.Desks[i].position - body;
                    way.y = 0;
                    float metres = way.magnitude;
                    if (i == desk) awake = metres;
                    if (metres >= distance) continue;
                    distance = metres;
                    nearest = i;
                }
            }
            int now = StationTone.Desk(desk, awake, nearest, distance);
            if (now >= 0 && now != desk && !quiet) SoundBoard.Play(SoundId.DeskWake);
            desk = now;
        }

        /// <summary>
        /// Other crew members who jump: on this machine their figure is suddenly somewhere else. The own jump has sounds of its
        /// own.
        /// </summary>
        private void Pads(EarthMining miner, SpaceStationHub hub, bool quiet)
        {
            var crew = miner.Crew;
            if (!crew) return;
            for (int seat = 0; seat < present.Length; seat++)
            {
                var figure = crew.AvatarOf(seat);
                bool known = present[seat] && !quiet;
                present[seat] = figure;
                if (!figure) continue;
                Vector3 before = seen[seat], now = figure.position;
                seen[seat] = now;
                if (!known) continue;
                if (hub.Pad && StationTone.Jumped(before, now, hub.Pad.transform.position)) CarriedSound.Play(SoundId.PadShow, hub.Pad.transform.position);
                if (miner.BasePad && StationTone.Jumped(before, now, miner.BasePad.transform.position))
                    SoundBoard.PlayAt(SoundId.PadShow, miner.BasePad.transform.position);
            }
        }
    }
}
