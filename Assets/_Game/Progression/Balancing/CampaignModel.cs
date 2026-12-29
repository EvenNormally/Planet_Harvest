using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Planets;

namespace PlanetHarvest.Progression.Balancing
{
    /// <summary>What limits the shipping pace of one player or of a whole act (balancing model, plan section 4).</summary>
    public enum Bottleneck
    {
        /// <summary>The hand tool's raw rate: the backpack fills slower than the way takes, or the uplink keeps up.</summary>
        Mining,
        /// <summary>The way to the intake and back: the backpack fills faster than the way takes.</summary>
        Travel,
        /// <summary>The backpack uplink: the tool cuts faster than the uplink sends (the player stands or commutes).</summary>
        Uplink,
        /// <summary>Beam chains and large machines carry most of the volume.</summary>
        Machines,
        /// <summary>Devices that send their mass straight to orbit (singularity, leviathan).</summary>
        Direct,
        /// <summary>The terrain edit budget of the engine.</summary>
        Engine
    }

    /// <summary>Milestones of the player's path (plan section 4); one entry each in <see cref="CampaignEstimate.Milestones"/>.</summary>
    public enum MilestoneKind
    {
        FirstPurchase,
        FirstNewTool,
        FirstSuction,
        FirstMachine,
        Uplink,
        Hardness3,
        Ramp,
        OpenPit,
        Hardness4,
        Finale
    }

    /// <summary>One milestone: when it is reached, what it costs and what the wallet holds by then.</summary>
    public readonly struct Milestone
    {
        public readonly MilestoneKind Kind;
        public readonly string Name;
        /// <summary>Completed contracts it needs.</summary>
        public readonly int Contracts;
        public readonly double Price;
        /// <summary>Wall-clock minutes from the landing.</summary>
        public readonly double Minutes;
        /// <summary>Credits the contracts pay for sure by then (<see cref="ProgressionBalance.ContractFloor"/>); NaN without program.</summary>
        public readonly double ContractFloor;
        /// <summary>Credits the model earns by then (contracts and spoil, <see cref="ActPlan.CreditsPerCubicMetre"/>).</summary>
        public readonly double ModelCredits;

        public Milestone(MilestoneKind kind, string name, int contracts, double price, double minutes, double contractFloor,
            double modelCredits)
        {
            Kind = kind;
            Name = name;
            Contracts = contracts;
            Price = price;
            Minutes = minutes;
            ContractFloor = contractFloor;
            ModelCredits = modelCredits;
        }

        public bool Affordable => ModelCredits + 1e-9 >= Price;
    }

    /// <summary>
    /// Plan of one step of the campaign for the balancing model (Spieldesign §8): one stage of the cannon on the coast world
    /// (<see cref="Act"/> groups them), one whole act in <see cref="CampaignModel.Default"/>. Distances and search times are
    /// authored for the reference radius and scale with the planet; volumes are contract minimums plus the spoil that has to
    /// be dug (and shipped) to reach them, plus a share of the whole planet that the step clears.
    /// </summary>
    public sealed class ActPlan
    {
        public string Name;
        /// <summary>Act of the step (1–6); 0 = the step is an act of its own.</summary>
        public int Act;
        public int Contracts;
        /// <summary>Sum of the minimum deliveries of the act's contracts (m³), without water.</summary>
        public double ContractCubicMetres;
        /// <summary>Spoil per m³ of contract material that is dug out and shipped as well (rock above ores, cave walls).</summary>
        public double Overburden;
        /// <summary>Share of the planet volume the act clears on top of its contracts (planetary dismantling).</summary>
        public double ClearanceShare;
        public double BackpackCubicMetres;
        /// <summary>Raw cutting rate of one player's hand tool in this act (m³/min, plan section 3.3).</summary>
        public double MiningCubicMetresPerMinute;
        /// <summary>Backpack uplink stage of every player (0 = none; the rate comes from <see cref="PackUplink"/>).</summary>
        public int UplinkLevel;
        /// <summary>Hand tool and stage the act assumes (table text).</summary>
        public string Tool = string.Empty;
        /// <summary>Way of moving the act assumes (table text).</summary>
        public string Movement = string.Empty;
        /// <summary>Mean one-way distance dig site → intake at the reference radius (m).</summary>
        public double TripMetres;
        /// <summary>Movement speed including vehicles (m/s).</summary>
        public double MoveSpeed;
        /// <summary>Saturated tractor-beam chains (fed by players or robots).</summary>
        public int Chains;
        /// <summary>Large machines in operation (m³/min, all together).</summary>
        public double MachineCubicMetresPerMinute;
        /// <summary>Searching, uncovering deposits, caves and reservoirs at the reference radius (minutes, solo).</summary>
        public double ExploreMinutes;
        /// <summary>Building and moving chains, ports and machines (minutes, solo).</summary>
        public double BuildMinutes;
        /// <summary>Average credits per shipped m³ (volume credits plus bonuses, spread over the act's volume).</summary>
        public double CreditsPerCubicMetre;
        /// <summary>
        /// Devices that send their mass straight to orbit (singularity, leviathan, m³/min, all together): limited only by
        /// the terrain budget (ENTSCHEIDUNGEN.md #124).
        /// </summary>
        public double DirectCubicMetresPerMinute;
        /// <summary>Equipment that sets the pace of the act (for the table).</summary>
        public string Equipment = string.Empty;
        /// <summary>Water the step's contracts ask for (m³). Pumped beside digging and searching, no part of the planet's volume.</summary>
        public double WaterCubicMetres;
        /// <summary>Pumps of the step, all together with their hub (m³/min). The crew shares them.</summary>
        public double PumpCubicMetresPerMinute;
        /// <summary>
        /// What the step's contracts pay (volume credits and bonuses); <see cref="CreditsPerCubicMetre"/> then only counts the
        /// spoil. NaN (default) = every shipped m³ pays <see cref="CreditsPerCubicMetre"/>.
        /// </summary>
        public double ContractCredits = double.NaN;
        /// <summary>
        /// Beam tier of the act's chains when <see cref="CampaignModel.MachinesThroughChains"/> is set: -1 (default) takes
        /// the best licence the contracts completed before the act allow (<see cref="PlanetHarvest.Logistics.BeamTiers"/>).
        /// </summary>
        public int ChainTier = -1;

        /// <summary>Uplink rate of one player in m³/s (0 without uplink).</summary>
        public double UplinkCubicMetresPerSecond => UplinkLevel > 0 ? PackUplink.RateCubicMetresPerSecond(UplinkLevel) : 0;
    }

    /// <summary>Estimated duration of one act.</summary>
    public readonly struct ActEstimate
    {
        public readonly string Name;
        public readonly double CubicMetres, Throughput, HaulMinutes, ManualMinutes, OtherMinutes, Minutes, Credits;
        /// <summary>What one player delivers to the orbital cannon per minute (backpack and uplink).</summary>
        public readonly double PlayerRate;
        /// <summary>What limits the act's throughput.</summary>
        public readonly Bottleneck Limit;
        /// <summary>Chains and machines together (m³/min).</summary>
        public readonly double Automated;
        /// <summary>
        /// What the act's chains can carry at their tier (m³/min); NaN in the old rule (machines beside the chains), see
        /// <see cref="CampaignModel.MachinesThroughChains"/>.
        /// </summary>
        public readonly double ChainCapacity;
        /// <summary>Beam tier the act's chains were computed with (-1 in the old rule).</summary>
        public readonly int ChainTier;
        /// <summary>Minutes the pumps run for the step's water, and the part of it nothing else fills.</summary>
        public readonly double WaterMinutes, WaitMinutes;

        public ActEstimate(string name, double cubicMetres, double throughput, double haulMinutes, double manualMinutes,
            double otherMinutes, double credits, double playerRate = 0, Bottleneck limit = Bottleneck.Mining,
            double automated = 0, double chainCapacity = double.NaN, int chainTier = -1, double waterMinutes = 0, double waitMinutes = 0)
        {
            Automated = automated;
            ChainCapacity = chainCapacity;
            ChainTier = chainTier;
            Name = name;
            CubicMetres = cubicMetres;
            Throughput = throughput;
            HaulMinutes = haulMinutes;
            ManualMinutes = manualMinutes;
            OtherMinutes = otherMinutes;
            WaterMinutes = waterMinutes;
            WaitMinutes = waitMinutes;
            Minutes = haulMinutes + otherMinutes + waitMinutes;
            Credits = credits;
            PlayerRate = playerRate;
            Limit = limit;
        }

        /// <summary>Share of the act spent carrying by hand (the "farming" share).</summary>
        public double ManualShare => Minutes > 0 ? ManualMinutes / Minutes : 0;
    }

    public sealed class CampaignEstimate
    {
        public double Radius, PlanetCubicMetres;
        public int Players;
        public readonly List<ActEstimate> Acts = new List<ActEstimate>();
        /// <summary>
        /// Minutes until the first purchase (hand drill stage 1, on sale once the landing contract has been fired), active
        /// digging minutes until the first locked layer, minutes until the first larger machine. NaN without a contract program.
        /// </summary>
        public double FirstUpgradeMinutes = double.NaN, FirstLockedLayerMinutes = double.NaN, FirstMachineMinutes;
        /// <summary>Minutes from the landing until each stage's shot (index = completed stages, 0 = the landing).</summary>
        public double[] StageMinutes = { 0 };
        public readonly List<Milestone> Milestones = new List<Milestone>();
        public double TotalMinutes
        {
            get
            {
                double sum = 0;
                foreach (var act in Acts) sum += act.Minutes;
                return sum;
            }
        }
        public double TotalHours => TotalMinutes / 60;

        /// <summary>The milestone of a kind; throws if the estimate has none (no acts).</summary>
        public Milestone MilestoneOf(MilestoneKind kind)
        {
            foreach (var milestone in Milestones)
                if (milestone.Kind == kind) return milestone;
            throw new InvalidOperationException($"Kein Meilenstein {kind}.");
        }
    }

    /// <summary>One worked example of plan section 4 (early / middle / end), evaluated with the model's formulas.</summary>
    public readonly struct ThroughputExample
    {
        public readonly string Name, Equipment;
        public readonly double BackpackCubicMetres, MiningCubicMetresPerMinute, TripMetres, MoveSpeed;
        public readonly int UplinkLevel;
        /// <summary>Large machines that work alongside the crew (not multiplied by the players), m³/min.</summary>
        public readonly double MachineCubicMetresPerMinute;

        public ThroughputExample(string name, string equipment, double backpack, double miningPerMinute, double tripMetres,
            double moveSpeed, int uplinkLevel, double machinesPerMinute = 0)
        {
            Name = name;
            Equipment = equipment;
            BackpackCubicMetres = backpack;
            MiningCubicMetresPerMinute = miningPerMinute;
            TripMetres = tripMetres;
            MoveSpeed = moveSpeed;
            UplinkLevel = uplinkLevel;
            MachineCubicMetresPerMinute = machinesPerMinute;
        }

        public double UplinkCubicMetresPerSecond => UplinkLevel > 0 ? PackUplink.RateCubicMetresPerSecond(UplinkLevel) : 0;
    }

    /// <summary>Result of a <see cref="ThroughputExample"/> (all rates in m³/min, times in seconds).</summary>
    public readonly struct ExampleResult
    {
        public readonly double Solo, SoloWithoutUplink, SoloStanding, FillSeconds, FillSecondsWithUplink;
        public readonly double CrewHands, CrewTotal;
        public readonly Bottleneck SoloLimit, CrewLimit;
        public readonly int Crew;

        public ExampleResult(double solo, double soloWithoutUplink, double soloStanding, double fillSeconds,
            double fillSecondsWithUplink, int crew, double crewHands, double crewTotal, Bottleneck soloLimit, Bottleneck crewLimit)
        {
            Solo = solo;
            SoloWithoutUplink = soloWithoutUplink;
            SoloStanding = soloStanding;
            FillSeconds = fillSeconds;
            FillSecondsWithUplink = fillSecondsWithUplink;
            Crew = crew;
            CrewHands = crewHands;
            CrewTotal = crewTotal;
            SoloLimit = soloLimit;
            CrewLimit = crewLimit;
        }
    }

    /// <summary>
    /// Small, testable balancing model (Spieldesign §8: "Ein Tabellenmodell soll schätzen, wie viel Material vorhanden
    /// ist, wie schnell jedes Werkzeug arbeitet und wie lange die Kampagne solo und im Viererteam dauert"). An act lasts
    /// as long as shipping its volume at backpacks + chains + machines + orbit-direct devices, capped by the engine edit
    /// budget, takes, plus searching and building. The orbital cannon takes whatever arrives (stage container or sale on
    /// the spot, ENTSCHEIDUNGEN.md #362 ff.), so it never limits the pace.
    /// Since the progression overhaul (plan "Gameplay, Abbau und Progression", section 4) mining is no longer assumed to
    /// be free: one player's backpack round trip is fill time (capacity / raw tool rate) + way there and back + unloading,
    /// and the backpack uplink sends a fixed rate from anywhere (standing: min(R, U); commuting: R·C / (C + (R − U)·T)).
    /// Early on the tool or the way limits, in acts 2–4 chains and machines (a crew in act 2: the uplink), in the endgame
    /// the devices that send straight to orbit.
    /// "Four players" is a model figure only: the game has a host and one guest.
    /// All inputs are plain data so the model runs in EditMode tests and writes its tables to Docs/Balancing.
    /// </summary>
    public sealed class CampaignModel
    {
        /// <summary>Radius the act distances and search times were authored for (m).</summary>
        public const double ReferenceRadius = 120;
        /// <summary>
        /// Mined share of the minable planet that starts the finale (ExpeditionEnding, ENTSCHEIDUNGEN.md #104). The model
        /// assumes everything mined is hauled, so it also stands for the hauled share here.
        /// </summary>
        public const double FinaleShare = .99;
        /// <summary>
        /// Unloading a full backpack at the intake: E held 0.35 s plus 1.2 s × fill (DURCHSATZ.md §2). Mining itself is
        /// no longer part of the handling time; it is the fill time capacity / raw rate.
        /// </summary>
        public const double UnloadSeconds = .35 + 1.2;
        public const double ChainCubicMetresPerMinute = 60 / .5; // one 1-m³ lump per 0.5 s step
        /// <summary>Leviathan pace measured in the build (QA-008: 81 582 m³ in 20 s while circling), m³/min.</summary>
        public const double MeasuredLeviathanCubicMetresPerMinute = 245000;
        /// <summary>Leviathan pace the coast-world plan assumed (m³/min).</summary>
        public const double PlannedLeviathanCubicMetresPerMinute = 450000;

        /// <summary>
        /// Terrain cells the game can remove, remesh and replicate per minute without frame drops (QA-006 measures it;
        /// the endgame machines are capped here).
        /// </summary>
        public double EngineCubicMetresPerMinute = 20000;
        public double OnboardingMinutes = 9;
        /// <summary>Teleport to the station, buy and return.</summary>
        public double BankTripMinutes = 1;
        /// <summary>First large machine (drill robot): unlocked after this many contracts, price in credits.</summary>
        public readonly int MachineUnlockContracts = ProgressionBalance.DrillRobotContracts;
        public readonly double MachinePrice = ProgressionBalance.DrillRobotPrice;
        /// <summary>
        /// Contract program for the milestones (first purchase, contract floors); null leaves the program-based milestones
        /// out. Tests pass the shipped ElevatorContracts_Akt1 asset.
        /// </summary>
        public FreightProgram Program;
        /// <summary>
        /// Plan section 9.2: machines unload through the act's beam chains instead of beside them. Off (default) keeps the
        /// rule the corridor tests were written for (chains × 120 + machines); on, the automated rate of an act is
        /// <see cref="LogisticsBalance.ChainedAutomation"/> with the act's chain tier (<see cref="ActPlan.ChainTier"/>).
        /// </summary>
        public bool MachinesThroughChains;

        public readonly List<ActPlan> Acts = new List<ActPlan>();

        /// <summary>Completed contracts at the start of act <paramref name="index"/> (sum of the earlier acts).</summary>
        public int ContractsBefore(int index)
        {
            int contracts = 0;
            for (int i = 0; i < index && i < Acts.Count; i++) contracts += Acts[i].Contracts;
            return contracts;
        }

        /// <summary>Beam tier of an act's chains: its own <see cref="ActPlan.ChainTier"/> or the best licence by then.</summary>
        public int ChainTierOf(int index) => Acts[index].ChainTier >= 0
            ? PlanetHarvest.Logistics.BeamTiers.Clamp(Acts[index].ChainTier)
            : LogisticsBalance.LicensedTier(ContractsBefore(index));

        /// <summary>Volume of the solid planet for a radius (hills average out).</summary>
        public static double PlanetVolume(double radius) => 4.0 / 3.0 * Math.PI * radius * radius * radius;

        /// <summary>
        /// What one player delivers to the orbital cannon (m³/min) with a backpack of <paramref name="backpack"/> m³, a tool of
        /// <paramref name="miningPerMinute"/> m³/min raw rate, a one-way distance and speed and an uplink of
        /// <paramref name="uplinkPerSecond"/> m³/s (0 = none). Without uplink: C / (C/R + T) with the way
        /// T = 2d/v + unloading. With uplink: R if the uplink keeps up, otherwise the better of standing (U) and commuting
        /// (R·C / (C + (R − U)·T)); commuting pays when C &gt; U·T.
        /// </summary>
        public static double DeliveryRate(double backpack, double miningPerMinute, double tripMetres, double speed,
            double uplinkPerSecond, out Bottleneck limit)
        {
            limit = Bottleneck.Mining;
            if (!(backpack > 0) || !(miningPerMinute > 0) || !(speed > 0)) return 0;
            double rate = miningPerMinute / 60;
            double way = WaySeconds(tripMetres, speed);
            if (!(uplinkPerSecond > 0))
            {
                double fill = backpack / rate;
                limit = fill >= way ? Bottleneck.Mining : Bottleneck.Travel;
                return backpack / (fill + way) * 60;
            }
            if (rate <= uplinkPerSecond) return rate * 60;
            limit = Bottleneck.Uplink;
            double commuting = rate * backpack / (backpack + (rate - uplinkPerSecond) * way);
            return Math.Max(uplinkPerSecond, commuting) * 60;
        }

        /// <summary>Backpack round trip throughput of one player without uplink (m³/min).</summary>
        public static double CarryRate(double backpack, double tripMetres, double speed, double miningPerMinute) =>
            DeliveryRate(backpack, miningPerMinute, tripMetres, speed, 0, out _);

        /// <summary>Way to the intake and back plus unloading (s).</summary>
        public static double WaySeconds(double tripMetres, double speed) => 2 * Math.Max(0, tripMetres) / speed + UnloadSeconds;

        /// <summary>
        /// Seconds until the backpack is full while mining: C / R without uplink, C / (R − U) with an uplink slower than the
        /// tool, infinite if the uplink keeps up.
        /// </summary>
        public static double FillSeconds(double backpack, double miningPerMinute, double uplinkPerSecond)
        {
            double net = miningPerMinute / 60 - Math.Max(0, uplinkPerSecond);
            return net > 0 ? backpack / net : double.PositiveInfinity;
        }

        /// <summary>One player's delivery in an act at a planet scale (distances × scale).</summary>
        public static double PlayerRate(ActPlan act, double scale, out Bottleneck limit) => DeliveryRate(act.BackpackCubicMetres,
            act.MiningCubicMetresPerMinute, act.TripMetres * scale, act.MoveSpeed, act.UplinkCubicMetresPerSecond, out limit);

        /// <summary>Evaluates a worked example for one player and a crew.</summary>
        public static ExampleResult Evaluate(ThroughputExample example, int crew = 4)
        {
            if (crew < 1) throw new ArgumentOutOfRangeException(nameof(crew));
            double uplink = example.UplinkCubicMetresPerSecond;
            double solo = DeliveryRate(example.BackpackCubicMetres, example.MiningCubicMetresPerMinute, example.TripMetres,
                example.MoveSpeed, uplink, out var limit);
            double without = DeliveryRate(example.BackpackCubicMetres, example.MiningCubicMetresPerMinute, example.TripMetres,
                example.MoveSpeed, 0, out _);
            double standing = uplink > 0 ? Math.Min(example.MiningCubicMetresPerMinute, uplink * 60) : 0;
            double hands = crew * solo;
            double total = hands + example.MachineCubicMetresPerMinute;
            var crewLimit = hands >= example.MachineCubicMetresPerMinute ? limit : Bottleneck.Machines;
            return new ExampleResult(solo, without, standing,
                FillSeconds(example.BackpackCubicMetres, example.MiningCubicMetresPerMinute, 0),
                FillSeconds(example.BackpackCubicMetres, example.MiningCubicMetresPerMinute, uplink),
                crew, hands, total, limit, crewLimit);
        }

        /// <summary>
        /// Three worked examples. The middle and the end carry the equipment of the coast world's stages 9 and 12 (distances at
        /// r 340 m); the early one is the near case of the landing (25 m to the intake).
        /// </summary>
        public static ThroughputExample[] PlanExamples() => new[]
        {
            new ThroughputExample("Früh (Stufe 1)", "Handbohrer St. 0, Rucksack 24, zu Fuß 25 m", 24,
                ProgressionBalance.HandDrillRate, 25, ProgressionBalance.WalkSpeed, 0),
            new ThroughputExample("Mittel (Stufe 9)", "Doppelrotor St. 1, Rucksack 400, U3, HoverBike 170 m", 400,
                ProgressionBalance.TwinRotorStage1Rate, 60 * CoastWorldRadius / ReferenceRadius, ProgressionBalance.HoverBikeSpeed, 3),
            new ThroughputExample("Ende (Stufe 12)", "Doppelrotor St. 4, Rucksack 1 100, U5, Schaufelradbagger", 1100,
                ProgressionBalance.TwinRotorStage4Rate, 80 * CoastWorldRadius / ReferenceRadius, ProgressionBalance.HoverBikeSpeed, 5,
                ProgressionBalance.BucketWheelCubicMetresPerMinute)
        };

        public CampaignEstimate Estimate(double radius, int players, double planetCubicMetres = 0)
        {
            if (radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
            if (players < 1 || players > 4) throw new ArgumentOutOfRangeException(nameof(players));
            double volume = planetCubicMetres > 0 ? planetCubicMetres : PlanetVolume(radius);
            double scale = radius / ReferenceRadius;
            // More players carry in parallel and split searching and building, but share chains and machines that need
            // tending (each extra player adds half a machine operator).
            double searchSplit = 1 + .5 * (players - 1), machineFactor = 1 + .5 * (players - 1);
            var estimate = new CampaignEstimate { Radius = radius, Players = players, PlanetCubicMetres = volume };
            double shipped = 0;
            for (int i = 0; i < Acts.Count; i++)
            {
                var act = Acts[i];
                double cubicMetres = act.ContractCubicMetres * (1 + act.Overburden) + act.ClearanceShare * volume;
                // The last act clears whatever is left up to the finale share.
                if (i == Acts.Count - 1) cubicMetres = Math.Max(cubicMetres, FinaleShare * volume - shipped);
                double player = PlayerRate(act, scale, out var playerLimit);
                double manual = players * player;
                double machines = act.MachineCubicMetresPerMinute * machineFactor;
                int chainTier = MachinesThroughChains ? ChainTierOf(i) : -1;
                double chainCapacity = MachinesThroughChains ? act.Chains * LogisticsBalance.ChainRate(chainTier) : double.NaN;
                double automated = MachinesThroughChains
                    ? LogisticsBalance.ChainedAutomation(act.Chains, chainTier, machines)
                    : act.Chains * ChainCubicMetresPerMinute + machines;
                double handsAndMachines = manual + automated;
                double total = handsAndMachines + act.DirectCubicMetresPerMinute;
                double throughput = Math.Min(total, EngineCubicMetresPerMinute);
                var limit = total > EngineCubicMetresPerMinute ? Bottleneck.Engine
                    : act.DirectCubicMetresPerMinute > handsAndMachines ? Bottleneck.Direct
                    : manual >= automated ? playerLimit : Bottleneck.Machines;
                double haul = throughput > 0 ? cubicMetres / throughput : double.PositiveInfinity;
                // Hand carrying moves its share of the volume; that time is what feels like farming.
                double manualMinutes = handsAndMachines > 0 ? haul * Math.Min(1, manual / handsAndMachines) : 0;
                double other = (act.ExploreMinutes * scale + act.BuildMinutes) / searchSplit + (i == 0 ? OnboardingMinutes : 0);
                // The pumps run while the crew digs and searches; building the water line comes before that.
                double water = act.WaterCubicMetres > 0
                    ? act.PumpCubicMetresPerMinute > 0 ? act.WaterCubicMetres / act.PumpCubicMetresPerMinute : double.PositiveInfinity : 0;
                double wait = Math.Max(0, water - haul - act.ExploreMinutes * scale / searchSplit);
                double credits = double.IsNaN(act.ContractCredits) ? cubicMetres * act.CreditsPerCubicMetre
                    : act.ContractCredits + Math.Max(0, cubicMetres - act.ContractCubicMetres) * act.CreditsPerCubicMetre;
                var result = new ActEstimate(act.Name, cubicMetres, throughput, haul, manualMinutes, other, credits, player, limit,
                    automated, chainCapacity, chainTier, water, wait);
                estimate.Acts.Add(result);
                shipped += cubicMetres;
            }
            int all = ContractsBefore(Acts.Count);
            estimate.StageMinutes = new double[all + 1];
            for (int stage = 1; stage <= all; stage++) estimate.StageMinutes[stage] = ContractCompleted(estimate, stage);
            if (Acts.Count > 0) AddMilestones(estimate, radius, scale);
            return estimate;
        }

        /// <summary>Milestones of plan section 4 (Spieldesign §8: first upgrade, first larger machine and the rest).</summary>
        private void AddMilestones(CampaignEstimate estimate, double radius, double scale)
        {
            double solo = PlayerRate(Acts[0], scale, out _);
            if (Program != null && solo > 0)
            {
                // Surplus of the landing stage already sells on the spot, but the bank opens the first drill stage with the shot.
                estimate.FirstUpgradeMinutes = ContractCompleted(estimate, ProgressionBalance.FirstPurchaseContracts) + BankTripMinutes;
                if (ProgressionBalance.ContractFloor(Program, ProgressionBalance.FirstPurchaseContracts) < ProgressionBalance.FirstPurchaseCredits)
                    estimate.FirstUpgradeMinutes = double.PositiveInfinity;
                // A funnel pit with 45° walls down to the first layer bound: there the topsoil ends (plan section 4).
                double floor1 = StrataProfile.For((float)radius).Floor1;
                estimate.FirstLockedLayerMinutes = Math.PI / 3 * floor1 * floor1 * floor1 / solo;
                AddContractMilestone(estimate, MilestoneKind.FirstPurchase, "Erster Kauf: Handbohrer Stufe 1",
                    ProgressionBalance.FirstPurchaseContracts, ProgressionBalance.FirstPurchaseCredits);
                AddContractMilestone(estimate, MilestoneKind.FirstNewTool, "Erstes neues Werkzeug: Laserpickel",
                    ProgressionBalance.LaserPickContracts, ProgressionBalance.LaserPickPrice);
            }
            estimate.FirstMachineMinutes = ContractCompleted(estimate, MachineUnlockContracts) + BankTripMinutes;
            if (CreditsUntil(estimate, MachineUnlockContracts) < MachinePrice) estimate.FirstMachineMinutes = double.PositiveInfinity;

            var uplink = SkillCatalog.Nodes[SkillCatalog.CarryRemote];
            AddContractMilestone(estimate, MilestoneKind.FirstSuction, "Erstes Dauersaugen: Saugrüssel",
                ProgressionBalance.SuctionTrunkContracts, ProgressionBalance.SuctionTrunkPrice);
            AddContractMilestone(estimate, MilestoneKind.FirstMachine, "Erste größere Maschine: Bohrroboter",
                MachineUnlockContracts, MachinePrice);
            AddContractMilestone(estimate, MilestoneKind.Uplink, "Automatischer Transfer: Uplink U1", uplink.ContractsFor(1), uplink.Prices[0]);
            AddHardnessMilestone(estimate, MilestoneKind.Hardness3, 3, "Härte 3 fällt");
            AddContractMilestone(estimate, MilestoneKind.Ramp, "Rampe: Riesenbohrer Stufe 1",
                ProgressionBalance.RampContracts, ProgressionBalance.RampPrice);
            AddContractMilestone(estimate, MilestoneKind.OpenPit, "Tagebau: Schaufelradbagger",
                ProgressionBalance.BucketWheelContracts, ProgressionBalance.BucketWheelPrice);
            AddHardnessMilestone(estimate, MilestoneKind.Hardness4, 4, "Härte 4 (Gold, Alien-Legierung)");
            int all = 0;
            foreach (var act in Acts) all += act.Contracts;
            estimate.Milestones.Add(new Milestone(MilestoneKind.Finale, string.Format(German, "Finale ({0:0.#} % entfernt)", FinaleShare * 100), all, 0, estimate.TotalMinutes,
                Program != null ? ProgressionBalance.ContractFloor(Program, all) : double.NaN, CreditsUntil(estimate, all)));
        }

        private void AddContractMilestone(CampaignEstimate estimate, MilestoneKind kind, string name, int contracts, double price)
        {
            double minutes = ContractCompleted(estimate, contracts) + BankTripMinutes;
            double floor = Program != null ? ProgressionBalance.ContractFloor(Program, contracts) : double.NaN;
            estimate.Milestones.Add(new Milestone(kind, name, contracts, price, minutes, floor, CreditsUntil(estimate, contracts)));
        }

        /// <summary>The cheapest way to cut a hardness class in ore (not brittle) at its hard lower bound.</summary>
        private void AddHardnessMilestone(CampaignEstimate estimate, MilestoneKind kind, int hardness, string name)
        {
            int contracts = ProgressionBalance.MinimumContracts(hardness);
            if (!ProgressionBalance.CheapestPath(hardness, false, contracts, out var path))
            {
                estimate.Milestones.Add(new Milestone(kind, name + ": nicht kaufbar", contracts, double.PositiveInfinity,
                    double.PositiveInfinity, double.NaN, 0));
                return;
            }
            string label = path.Stage > 0 ? $"{name}: {path.Name} Stufe {path.Stage}" : $"{name}: {path.Name}";
            AddContractMilestone(estimate, kind, label, Math.Max(contracts, path.Contracts), path.CumulativePrice);
        }

        /// <summary>Minutes until the given number of contracts is done (contracts spread evenly over their act).</summary>
        private double ContractCompleted(CampaignEstimate estimate, int contracts)
        {
            double time = 0;
            for (int i = 0; i < Acts.Count && contracts > 0; i++)
            {
                int inAct = Math.Min(contracts, Acts[i].Contracts);
                time += estimate.Acts[i].Minutes * inAct / Math.Max(1, Acts[i].Contracts);
                contracts -= inAct;
            }
            return time;
        }

        private double CreditsUntil(CampaignEstimate estimate, int contracts)
        {
            double credits = 0;
            for (int i = 0; i < Acts.Count && contracts > 0; i++)
            {
                int inAct = Math.Min(contracts, Acts[i].Contracts);
                credits += estimate.Acts[i].Credits * inAct / Math.Max(1, Acts[i].Contracts);
                contracts -= inAct;
            }
            return credits;
        }

        // ---------- tables (German, for Docs/Balancing) ----------

        private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        public static string Label(Bottleneck limit) => limit switch
        {
            Bottleneck.Mining => "Abbau",
            Bottleneck.Travel => "Weg",
            Bottleneck.Uplink => "Uplink",
            Bottleneck.Machines => "Ketten/Maschinen",
            Bottleneck.Direct => "Orbit-direkt",
            _ => "Terrain-Budget"
        };

        private static string Minutes(double minutes)
        {
            if (double.IsNaN(minutes)) return "–";
            if (double.IsInfinity(minutes)) return "nie";
            return minutes < 120 ? string.Format(German, "{0:0.0} min", minutes) : string.Format(German, "{0:0.00} h", minutes / 60);
        }

        private static string Water(ActEstimate act) => act.WaterMinutes > 0 ? string.Format(German, "{0:N0}", act.WaterMinutes) : "–";

        private static string Credits(double credits) =>
            double.IsNaN(credits) ? "–" : double.IsInfinity(credits) ? "∞" : string.Format(German, "{0:N0}", credits);

        /// <summary>Markdown table of one estimate (Docs/Balancing/KAMPAGNE.md) with its milestones.</summary>
        public static string Table(CampaignEstimate estimate)
        {
            var c = German;
            var text = new StringBuilder();
            text.AppendLine(string.Format(c, "Radius {0:0} m · Planetenvolumen {1:N0} m³ · {2} Spieler{3} · **{4:0.0} h** [Sim]",
                estimate.Radius, estimate.PlanetCubicMetres, estimate.Players,
                estimate.Players > 2 ? " (Modellrechnung; das Spiel hat Host + einen Gast)" : string.Empty, estimate.TotalHours));
            text.AppendLine();
            text.AppendLine("| Schritt | Volumen m³ | je Spieler m³/min | Durchsatz m³/min | Engpass | Fördern min | davon von Hand | Suchen/Bauen min | Pumpen min | Summe min | kumuliert | Credits |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            double elapsed = 0;
            foreach (var act in estimate.Acts)
            {
                elapsed += act.Minutes;
                text.AppendLine(string.Format(c, "| {0} | {1:N0} | {2:N0} | {3:N0} | {4} | {5:N0} | {6:P0} | {7:N0} | {8} | {9:N0} | {10} | {11:N0} |",
                    act.Name, act.CubicMetres, act.PlayerRate, act.Throughput, Label(act.Limit), act.HaulMinutes, act.ManualShare,
                    act.OtherMinutes, Water(act), act.Minutes, Minutes(elapsed), act.Credits));
            }
            if (estimate.Milestones.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("| Meilenstein | ab Auftrag | Kosten Cr | Vertragsboden Cr | Modell-Credits | Zeit |");
                text.AppendLine("| --- | --- | --- | --- | --- | --- |");
                foreach (var m in estimate.Milestones)
                    text.AppendLine(string.Format(c, "| {0} | {1} | {2} | {3} | {4} | {5} |", m.Name, m.Contracts, Credits(m.Price),
                        Credits(m.ContractFloor), Credits(m.ModelCredits), Minutes(m.Minutes)));
            }
            text.AppendLine(string.Format(c, "\nErster Kauf nach {0}, erste gesperrte Schicht nach {1} aktivem Abbau, erste größere Maschine nach {2}.",
                Minutes(estimate.FirstUpgradeMinutes), Minutes(estimate.FirstLockedLayerMinutes), Minutes(estimate.FirstMachineMinutes)));
            return text.ToString();
        }

        /// <summary>Markdown table of the equipment each act assumes, at a planet radius.</summary>
        public string EquipmentTable(double radius)
        {
            var c = German;
            double scale = radius / ReferenceRadius;
            var text = new StringBuilder();
            text.AppendLine("| Schritt | Werkzeug | Rohrate m³/min | Rucksack m³ | Uplink | Bewegung | Weg m | je Spieler m³/min | Engpass Spieler |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var act in Acts)
            {
                double rate = PlayerRate(act, scale, out var limit);
                text.AppendLine(string.Format(c, "| {0} | {1} | {2:N0} | {3:N0} | {4} | {5} | {6:N0} | {7:N0} | {8} |", act.Name, act.Tool,
                    act.MiningCubicMetresPerMinute, act.BackpackCubicMetres,
                    act.UplinkLevel > 0 ? string.Format(c, "U{0} ({1:0.#} m³/s)", act.UplinkLevel, act.UplinkCubicMetresPerSecond) : "–",
                    act.Movement, act.TripMetres * scale, rate, Label(limit)));
            }
            return text.ToString();
        }

        /// <summary>Markdown table of the worked examples of plan section 4.</summary>
        public static string ExampleTable(ThroughputExample[] examples, int crew = 4)
        {
            var c = German;
            var text = new StringBuilder();
            text.AppendLine(string.Format(c, "| Beispiel | Ausrüstung | Rohabbau m³/min | Füllzeit s (ohne / mit Uplink) | solo ohne Uplink | solo stehend | solo | Engpass solo | zu {0} (Modell) | Engpass zu {0} |", crew));
            text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var example in examples)
            {
                var r = Evaluate(example, crew);
                string withUplink = double.IsInfinity(r.FillSecondsWithUplink) ? "Uplink hält mit" : string.Format(c, "{0:0}", r.FillSecondsWithUplink);
                text.AppendLine(string.Format(c, "| {0} | {1} | {2:N0} | {3:0} / {4} | {5:N0} | {6} | {7:N0} | {8} | {9:N0} | {10} |",
                    example.Name, example.Equipment, example.MiningCubicMetresPerMinute, r.FillSeconds, example.UplinkLevel > 0 ? withUplink : "–",
                    r.SoloWithoutUplink, example.UplinkLevel > 0 ? string.Format(c, "{0:N0}", r.SoloStanding) : "–", r.Solo, Label(r.SoloLimit),
                    r.CrewTotal, Label(r.CrewLimit)));
            }
            return text.ToString();
        }

        // ---------- the coast world ----------

        /// <summary>Solid cells of the coast world (StarterEarth, r 340 m, ENTSCHEIDUNGEN.md #96/#101/#115), 1 m³ each.</summary>
        public const double CoastWorldCubicMetres = 170.8e6;
        public const double CoastWorldRadius = 340;

        /// <summary>
        /// The coast world as it is built (r 340 m): one step per stage of the cannon (<see cref="StageGate"/>), grouped into
        /// six acts, then the dismantling of the rest with the Leviathan, which only comes with the last stage. Material and
        /// credits of a stage come from the shipped program. Distances and search times are authored at the reference radius
        /// and scale with the planet (factor 2.83).
        /// Equipment per stage: what is on sale when the stage starts and its shots so far have paid for. In stages 1–5 a beam
        /// chain shortens the way (the player digs beside its funnel) instead of adding throughput, because nothing else feeds it;
        /// from the robots on, chains and machines add theirs. The water of the three sea stages runs beside digging and
        /// searching at the pumps that are allowed then. Stages 11 and 12 clear part of the planet with the singularity
        /// launcher, the rest falls to the Leviathan; with <paramref name="measuredLeviathan"/> at the pace measured in QA-008.
        /// </summary>
        public static CampaignModel CoastWorld(FreightProgram program, bool measuredLeviathan = false)
        {
            if (program == null) throw new ArgumentNullException(nameof(program));
            if (program.Contracts.Count != StageGate.Count)
                throw new ArgumentException($"Das Modell kennt {StageGate.Count} Stufen, das Programm {program.Contracts.Count}.", nameof(program));
            const double walk = ProgressionBalance.WalkSpeed, bike = ProgressionBalance.HoverBikeSpeed;
            var model = new CampaignModel { EngineCubicMetresPerMinute = 1.2e6, Program = program, OnboardingMinutes = 5 };
            ActPlan Step(int stage, double overburden, double clearance, double explore, double build, double spoilCredits)
            {
                var plan = new ActPlan
                {
                    Name = $"{stage} {program.Contracts[stage - 1].Title}", Contracts = 1, Overburden = overburden, ClearanceShare = clearance,
                    ExploreMinutes = explore, BuildMinutes = build, CreditsPerCubicMetre = spoilCredits,
                    ContractCredits = ProgressionBalance.StagePay(program, stage)
                };
                while (plan.Act < StageGate.ActStarts.Length && StageGate.ActStarts[plan.Act] < stage) plan.Act++;
                foreach (var need in program.Contracts[stage - 1].Requirements)
                {
                    double volume = need.Volume / (double)Mining.HarvestInventory.CubicMetre;
                    if (need.Material == Mining.MaterialId.Water) plan.WaterCubicMetres += volume;
                    else plan.ContractCubicMetres += volume;
                }
                model.Acts.Add(plan);
                return plan;
            }
            void Hands(ActPlan plan, string tool, double rate, double pack, int uplink, string movement, double speed, double trip)
            {
                plan.Tool = tool;
                plan.MiningCubicMetresPerMinute = rate;
                plan.BackpackCubicMetres = pack;
                plan.UplinkLevel = uplink;
                plan.Movement = movement;
                plan.MoveSpeed = speed;
                plan.TripMetres = trip;
            }
            void Machines(ActPlan plan, string equipment, int chains, double machines, double direct = 0)
            {
                plan.Equipment = equipment;
                plan.Chains = chains;
                plan.MachineCubicMetresPerMinute = machines;
                plan.DirectCubicMetresPerMinute = direct;
            }

            // Act 1: hand drill on foot. Stage 2 takes the stages the landing contract opened; its ores and the copper of
            // stage 3 show in the walls of the cave beside the base (StarterOre, #563), so the search is a short walk.
            var step = Step(StageGate.Landing, .1, 0, 0, .5, 1.5);
            Hands(step, "Handbohrer St. 0", ProgressionBalance.HandDrillRate, 24, 0, "zu Fuß", walk, 25);
            step = Step(StageGate.ToolForge, 1, 0, 2, 5, 1.5);
            Hands(step, "Handbohrer St. 1", ProgressionBalance.HandDrillStage1Rate, 32, 0, "zu Fuß", walk, 25);

            // Act 2: the first chain stands beside the pit.
            step = Step(StageGate.Suction, .6, 0, 4, 12, 1.5);
            Hands(step, "Handbohrer St. 3", ProgressionBalance.HandDrillStage3Rate, 60, 0, "zu Fuß, Kette", walk, 12);
            step = Step(StageGate.Workshop, 8, 0, 11, 16, 1.5);
            Hands(step, "Saugrüssel St. 0", ProgressionBalance.SuctionTrunkRate, 120, 0, "zu Fuß, Kette", walk, 12);
            step = Step(StageGate.FirstEbb, 8, 0, 6, 8, 1.5);
            Hands(step, "Saugrüssel St. 0", ProgressionBalance.SuctionTrunkRate, 120, 0, "HoverBike, Kette", bike, 30);
            step.PumpCubicMetresPerMinute = Pumps(StageGate.Workshop, 0, 0, 0, -1);

            // Act 3: robots feed the chains.
            step = Step(StageGate.RobotWorks, 9, 0, 13, 15, 2);
            Hands(step, "Saugrüssel St. 3", ProgressionBalance.SuctionTrunkStage3Rate, 170, 0, "HoverBike", bike, 45);
            step = Step(StageGate.Resonator, 25, 0, 16, 20, 2);
            Hands(step, "Saugrüssel St. 3", ProgressionBalance.SuctionTrunkStage3Rate, 250, 2, "HoverBike", bike, 60);
            Machines(step, "Bohrroboter, Sweeper", 1, 400);

            // Act 4: open pit.
            step = Step(StageGate.OpenPit, 17, 0, 11, 25, 2);
            Hands(step, "Saugrüssel St. 3", ProgressionBalance.SuctionTrunkStage3Rate, 250, 2, "HoverBike", bike, 60);
            Machines(step, "Großroboter, Kristall-Krabbler", 2, 900);
            step = Step(StageGate.GreatEbb, 60, 2e-4, 10, 55, 2);
            Hands(step, "Doppelrotor St. 1", ProgressionBalance.TwinRotorStage1Rate, 400, 3, "HoverBike", bike, 60);
            Machines(step, "Riesenbohrer, Schaufelradbagger", 3, 950);
            step.PumpCubicMetresPerMinute = Pumps(StageGate.OpenPit, 3, 0, 0, 0);

            // Act 5: alien technology; the singularity sends its mass straight to orbit, which pays no volume credits.
            step = Step(StageGate.AlloySmelter, 100, 2e-3, 18, 40, 2);
            Hands(step, "Doppelrotor St. 1", ProgressionBalance.TwinRotorStage1Rate, 650, 4, "HoverBike", bike, 70);
            Machines(step, "Schaufelradbagger, Krabbler-Stufen", 5, 5000);
            step = Step(StageGate.DrySea, 0, .03, 8, 60, .05);
            Hands(step, "Doppelrotor St. 4", ProgressionBalance.TwinRotorStage4Rate, 650, 4, "HoverBike", bike, 80);
            Machines(step, "Singularitäts-Werfer, Saugturm", 8, 3800, 60000);
            step.PumpCubicMetresPerMinute = Pumps(StageGate.AlloySmelter, 3, 1, 1, 1);

            // Act 6: down to the core, then the rest of the planet.
            step = Step(StageGate.CoreBore, 0, .025, 14, 40, .05);
            Hands(step, "Doppelrotor St. 4", ProgressionBalance.TwinRotorStage4Rate, 1100, 5, "HoverBike", bike, 80);
            Machines(step, "Riesenbohrer St. 4, Singularitäts-Werfer", 8, 9000, 60000);
            var rest = new ActPlan { Name = "Rückbau bis zum Finale", Act = 6, BuildMinutes = 20, CreditsPerCubicMetre = .02 };
            Hands(rest, "Doppelrotor St. 4", ProgressionBalance.TwinRotorStage4Rate, 2000, 5, "HoverBike", bike, 80);
            Machines(rest, "Leviathan, Singularitäts-Werfer", 8, 9000,
                measuredLeviathan ? MeasuredLeviathanCubicMetresPerMinute : PlannedLeviathanCubicMetresPerMinute);
            model.Acts.Add(rest);
            return model;
        }

        /// <summary>
        /// Water a crew pumps (m³/min) with every shore pump allowed after <paramref name="completed"/> stages, the given
        /// floating pumps and suction towers and a pump hub (level -1 = none).
        /// </summary>
        private static double Pumps(int completed, int floats, int floatLevel, int towers, int hubLevel) =>
            PumpRules.ShoreLimit(completed) * PumpRules.CubicMetresPerMinute(BuildingKind.ShorePump, 0, hubLevel)
            + floats * PumpRules.CubicMetresPerMinute(BuildingKind.FloatPump, floatLevel, hubLevel)
            + towers * PumpRules.CubicMetresPerMinute(BuildingKind.SuctionTower, 0, hubLevel);

        /// <summary>
        /// The campaign plan of the large world (radius 120 m, ENTSCHEIDUNGEN.md #67): six acts with the contract
        /// volumes of ElevatorContracts_Kampagne, tools, vehicles, chains and machines as designed. Kept as the
        /// comparison model of the radius choice with its own 24 contracts; its stage numbers are not the game's.
        /// </summary>
        public static CampaignModel Default(FreightProgram program = null)
        {
            var model = new CampaignModel { Program = program };
            model.Acts.Add(new ActPlan { Name = "1 Landung und Prüfung", Contracts = 4, ContractCubicMetres = 200, Overburden = 1,
                BackpackCubicMetres = 24, TripMetres = 45, MoveSpeed = 4,
                ExploreMinutes = 32, BuildMinutes = 4, CreditsPerCubicMetre = 4 });
            model.Acts.Add(new ActPlan { Name = "2 Logistik aufbauen", Contracts = 4, ContractCubicMetres = 1810, Overburden = .5,
                BackpackCubicMetres = 85, TripMetres = 70, MoveSpeed = 10.4, Chains = 1,
                ExploreMinutes = 55, BuildMinutes = 15, CreditsPerCubicMetre = 1.6 });
            model.Acts.Add(new ActPlan { Name = "3 Flüssigkeiten erschließen", Contracts = 4, ContractCubicMetres = 1370, Overburden = 1.5,
                BackpackCubicMetres = 250, TripMetres = 90, MoveSpeed = 10.4, Chains = 3,
                ExploreMinutes = 95, BuildMinutes = 25, CreditsPerCubicMetre = 2.5 });
            model.Acts.Add(new ActPlan { Name = "4 Industrielle Expansion", Contracts = 4, ContractCubicMetres = 4150, Overburden = 3,
                BackpackCubicMetres = 650, TripMetres = 110, MoveSpeed = 10.4, Chains = 5, MachineCubicMetresPerMinute = 1500,
                ExploreMinutes = 110, BuildMinutes = 40, CreditsPerCubicMetre = 1.2 });
            model.Acts.Add(new ActPlan { Name = "5 Planetarer Rückbau", Contracts = 4, ContractCubicMetres = 380000, Overburden = 0,
                ClearanceShare = .25, BackpackCubicMetres = 1100, TripMetres = 120, MoveSpeed = 10.4, Chains = 8,
                MachineCubicMetresPerMinute = 9000, ExploreMinutes = 70, BuildMinutes = 60,
                CreditsPerCubicMetre = .05 });
            model.Acts.Add(new ActPlan { Name = "6 Der letzte Brocken", Contracts = 4, ContractCubicMetres = 600000, Overburden = 0,
                BackpackCubicMetres = 2000, TripMetres = 120, MoveSpeed = 10.4, Chains = 8, MachineCubicMetresPerMinute = 16000,
                ExploreMinutes = 45, BuildMinutes = 40, CreditsPerCubicMetre = .02 });
            ApplyHandEquipment(model);
            return model;
        }

        /// <summary>
        /// Hand tool, raw rate, uplink stage and movement per act (plan sections 3.2–3.4 and 4): act 1 hand drill stage 0
        /// on foot without uplink, act 2 suction trunk with U1 on the HoverBike, act 3 suction trunk stage 3 with U3,
        /// act 4 twin rotor stage 1 with U4, acts 5–6 twin rotor stage 4 with U5. Backpacks are set per act above.
        /// </summary>
        private static void ApplyHandEquipment(CampaignModel model)
        {
            (string tool, double rate, int uplink, string movement)[] equipment =
            {
                ("Handbohrer St. 0", ProgressionBalance.HandDrillRate, 0, "zu Fuß"),
                ("Saugrüssel St. 0", ProgressionBalance.SuctionTrunkRate, 1, "HoverBike"),
                ("Saugrüssel St. 3", ProgressionBalance.SuctionTrunkStage3Rate, 3, "HoverBike"),
                ("Doppelrotor St. 1", ProgressionBalance.TwinRotorStage1Rate, 4, "HoverBike"),
                ("Doppelrotor St. 4", ProgressionBalance.TwinRotorStage4Rate, 5, "HoverBike"),
                ("Doppelrotor St. 4", ProgressionBalance.TwinRotorStage4Rate, 5, "HoverBike")
            };
            for (int i = 0; i < model.Acts.Count; i++)
            {
                var (tool, rate, uplink, movement) = equipment[Math.Min(i, equipment.Length - 1)];
                model.Acts[i].Tool = tool;
                model.Acts[i].MiningCubicMetresPerMinute = rate;
                model.Acts[i].UplinkLevel = uplink;
                model.Acts[i].Movement = movement;
            }
        }
    }
}
