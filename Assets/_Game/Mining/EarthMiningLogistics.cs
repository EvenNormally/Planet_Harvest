using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Logistics mode and overview data (ENTSCHEIDUNGEN.md #301, LOGISTIKNETZ_PLAN.md 6.3, 7.2, 7.5). Once a second the
    /// host (and solo) fills <see cref="LogisticsStats"/> from the beam network, the buildings and the robots; a guest
    /// fills it from its replica and then takes the host's states, rates and totals (<see cref="CrewPacket.logistics"/>).
    /// P switches the world view on and off; while it is on, Tab opens the overview instead of the inventory.
    /// </summary>
    public sealed partial class EarthMining
    {
        /// <summary>Seconds between two refreshes of the statistic.</summary>
        public const float LogisticsSeconds = 1;
        /// <summary>Window of the mined and delivered rates (whole seconds).</summary>
        private const int RateWindow = 10;

        private readonly LogisticsStats logistics = new LogisticsStats();
        private readonly Dictionary<long, int> logisticsTouch = new Dictionary<long, int>();
        private readonly long[] minedSamples = new long[RateWindow + 1], deliveredSamples = new long[RateWindow + 1];
        private int rateSamples, rateHead;
        private float logisticsAt;
        private LogisticsOverlay logisticsOverlay;
        private string logisticsHost;

        /// <summary>States, networks, problems and totals of the last refresh.</summary>
        public LogisticsStats LogisticsStatus => logistics;
        /// <summary>The logistics mode shows states, symbols and rates in the world (P).</summary>
        public bool LogisticsMode { get; private set; }

        /// <summary>Switches the logistics mode in the world.</summary>
        public void SetLogisticsMode(bool on)
        {
            if (LogisticsMode == on) return;
            LogisticsMode = on;
            logisticsAt = 0;
            if (Beams) Beams.ShowStates(on ? logistics : null);
            if (!on && logisticsOverlay) logisticsOverlay.Hide();
        }

        /// <summary>Guest: the host's statistic text of the last update (<see cref="LogisticsStats.Format"/>).</summary>
        internal void TakeHostLogistics(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            logisticsHost = text;
        }

        /// <summary>Host: the statistic as text for the guests, refreshed once a second.</summary>
        internal string HostLogistics => logistics.Count > 0 || logistics.Revision > 0 ? logistics.Format() : null;

        /// <summary>Recomputes the statistic now (tests, opening the overview).</summary>
        public void RefreshLogistics()
        {
            logisticsAt = Time.unscaledTime + LogisticsSeconds;
            SampleRates();
            CollectLogistics();
            if (LogisticsMode && Beams) Beams.ShowStates(logistics);
        }

        private void StepLogistics()
        {
            if (Time.unscaledTime >= logisticsAt) RefreshLogistics();
            if (!LogisticsMode) return;
            if (Location != Station.CrewLocation.Planet) { SetLogisticsMode(false); return; }
            if (!logisticsOverlay) logisticsOverlay = LogisticsOverlay.Create(this);
            logisticsOverlay.Show();
        }

        private void SampleRates()
        {
            if (!planet || !Elevator) return;
            rateHead = (rateHead + 1) % minedSamples.Length;
            minedSamples[rateHead] = planet.Data.RemovedCount;
            deliveredSamples[rateHead] = Elevator.Freight.TotalDelivered;
            if (rateSamples < minedSamples.Length) rateSamples++;
        }

        /// <summary>Change per minute over the sampled window (one sample a second).</summary>
        private float PerMinute(long[] samples, float unit)
        {
            if (rateSamples < 2) return 0;
            int span = rateSamples - 1;
            int oldest = (rateHead - span + samples.Length) % samples.Length;
            return Mathf.Max(0, (samples[rateHead] - samples[oldest]) / unit / (span * LogisticsSeconds) * 60);
        }

        private void CollectLogistics()
        {
            const long unit = HarvestInventory.CubicMetre;
            var lines = Beams ? Beams.Lines : null;
            int count = lines?.Count ?? 0;
            logistics.Begin(count);
            logisticsTouch.Clear();
            for (int i = 0; i < count; i++)
            {
                var line = lines[i];
                logistics.Set(i, FactsFor(line), !string.IsNullOrEmpty(line.Name));
                // Buildings join the chains that end at them and the chains that draw from them; so does a shared robot box.
                if (line.EndpointId > 0) Touch(LinkKey(BeamDevice.Building, line.EndpointId), i);
                var feeders = line.FeederList;
                for (int f = 0; f < feeders.Count; f++) Touch(LinkKey(feeders[f].Device, feeders[f].id), i);
            }
            if (Beams)
                foreach (var junction in Beams.Junctions)
                {
                    int first = -1;
                    foreach (var arriving in junction.ArrivingLines) Join(ref first, arriving);
                    foreach (var leaving in junction.LeavingLines) Join(ref first, leaving);
                }
            long stored = 0, capacity = 0;
            if (Buildings)
            {
                var ledger = Buildings.Ledger;
                for (int i = 0; i < ledger.Count; i++)
                {
                    var building = ledger[i];
                    if (!IsStore(building.Kind) || building.Content == null) continue;
                    stored += building.Content.Amount;
                    capacity += building.Content.Capacity;
                    if (building.Content.Capacity > 0 && building.Content.Amount >= building.Content.Capacity)
                        logistics.AddProblem(ProblemKind.StoreFull, building.Id);
                }
            }
            AddRobotProblems(RobotFleet.Precision);
            AddRobotProblems(RobotFleet.Sweeper);
            AddRobotProblems(RobotFleet.Giant);
            logistics.Finish();
            logistics.Totals.Mined = PerMinute(minedSamples, 1);
            logistics.Totals.Orbit = PerMinute(deliveredSamples, unit);
            logistics.Totals.StoreFill = capacity > 0 ? (float)((double)stored / capacity) : 0;
            if (Crew != null && Crew.IsGuest && logisticsHost != null) logistics.Apply(logisticsHost);
            if (logisticsOverlay) logisticsOverlay.Touch();
        }

        private void Join(ref int first, BeamLine line)
        {
            int index = logistics.IndexOf(line.Id);
            if (index < 0) return;
            if (first < 0) first = index;
            else logistics.Join(first, index);
        }

        private static long LinkKey(BeamDevice device, int id) => ((long)device << 32) | (uint)id;

        private void Touch(long key, int index)
        {
            if (logisticsTouch.TryGetValue(key, out int other)) logistics.Join(other, index);
            else logisticsTouch[key] = index;
        }

        /// <summary>Stores whose filling counts in the footer and whose full state is a problem.</summary>
        public static bool IsStore(BuildingKind kind) =>
            kind == BuildingKind.Buffer || kind == BuildingKind.Silo || kind == BuildingKind.GreatStore || kind == BuildingKind.BallTank ||
            kind == BuildingKind.DroneReceiver;

        private void AddRobotProblems(RobotFleet kind)
        {
            var fleet = FleetOf(kind);
            if (!fleet) return;
            for (int i = 0; i < fleet.Count; i++)
                if (fleet.Robot(i).State == RobotState.Full) logistics.AddProblem(ProblemKind.RobotFull, fleet.Robot(i).Id, (int)kind);
        }

        private LineFacts FactsFor(BeamLine line)
        {
            var status = Beams.Status(line);
            var chain = line.Chain;
            var facts = new LineFacts
            {
                Id = line.Id, Masts = line.MastCount, Water = line.Water, HasTarget = line.HasTarget, ToPort = line.Port > 0 && line.Into == null,
                Connected = status.Connected || line.Into != null, Broken = status.Bottleneck == BeamBottleneck.Interrupted,
                TargetFull = status.Bottleneck == BeamBottleneck.Target, Rate = status.CubicMetresPerMinute,
                Capacity = BeamTiers.CubicMetresPerMinute(BeamTiersOf(line), Beams.Settings.StepSeconds, line.Water),
                Load = chain.Hopper.Amount + chain.Volume
            };
            if (line.EndpointId > 0 && Buildings)
            {
                var target = Buildings.Ledger.Find(line.EndpointId);
                facts.TargetStopped = target != null && (target.Paused || IsSwitchedOff(target));
            }
            var feeders = line.FeederList;
            for (int f = 0; f < feeders.Count; f++)
                if (Beams.FeedState(line, feeders[f]) == BeamLinkState.Refused) facts.SourceRefused = true;
            return facts;
        }

        /// <summary>Slowest tier of a chain's nodes (its capacity).</summary>
        private static int BeamTiersOf(BeamLine line)
        {
            int slowest = int.MaxValue;
            for (int node = 0; node < line.NodeCount; node++) slowest = Mathf.Min(slowest, line.Tier(node));
            return slowest == int.MaxValue ? 0 : slowest;
        }
    }
}
