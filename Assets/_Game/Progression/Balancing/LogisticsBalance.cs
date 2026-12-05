using System;
using System.Collections.Generic;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;

namespace PlanetHarvest.Progression.Balancing
{
    /// <summary>What limits a robot field (plan section 5.2): the robot's raw rate, its beam chain or the elevator cabin.</summary>
    public enum LogisticsLimit
    {
        Robot,
        Chain,
        Cabin
    }

    /// <summary>Result of clearing one field with a robot whose output runs through a beam chain (minutes, m³/min).</summary>
    public readonly struct FieldClearance
    {
        /// <summary>Steady pace of the field: min(robot, chain, cabin) in m³/min.</summary>
        public readonly double Rate;
        /// <summary>Until the last cubic metre is delivered, relocations included (min).</summary>
        public readonly double Minutes;
        /// <summary>Until the robot has dug the field and may move on (a buffer store shortens it, min).</summary>
        public readonly double RobotFreeMinutes;
        /// <summary>Relocation time contained in <see cref="Minutes"/> (min).</summary>
        public readonly double RelocationMinutes;
        public readonly LogisticsLimit Limit;
        /// <summary>Share of its raw rate the robot really works at (0..1).</summary>
        public readonly double RobotUtilisation;

        public FieldClearance(double rate, double minutes, double robotFreeMinutes, double relocationMinutes, LogisticsLimit limit,
            double robotUtilisation)
        {
            Rate = rate;
            Minutes = minutes;
            RobotFreeMinutes = robotFreeMinutes;
            RelocationMinutes = relocationMinutes;
            Limit = limit;
            RobotUtilisation = robotUtilisation;
        }
    }

    /// <summary>
    /// Robots through beam chains (plan section 9.2: "Modell rechnet Roboter über Ketten statt daneben"). A robot unloads
    /// only into a hopper or buffer store, the chain carries it to a port, the cabin ships it: the field's pace is the
    /// smallest of robot raw rate, chain tier and cabin. Chain values come from <see cref="BeamTiers"/> (Mk I 120,
    /// Mk II 480, Mk III 1 920 m³/min at the 0.5 s step of TractorBeam.asset), robot values from <see cref="RobotCatalog"/>,
    /// the cabin from <see cref="CampaignModel.CabinRate"/> and the logistics tiers. Pure functions for EditMode tests and
    /// Docs/Balancing/LOGISTIK.md.
    /// </summary>
    public static class LogisticsBalance
    {
        /// <summary>Beam step of TractorBeam.asset (stepSeconds); checked against the asset by a test.</summary>
        public const double StepSeconds = .5;
        /// <summary>Time to recall and re-place a robot on the next field (plan section 5.2 assumption, s).</summary>
        public const double RelocationSeconds = 20;

        /// <summary>Throughput of one chain section sent by a node of this tier (m³/min).</summary>
        public static double ChainRate(int tier) => BeamTiers.CubicMetresPerMinute(tier, (float)StepSeconds);

        /// <summary>
        /// Throughput of a mixed chain: the smallest tier of its sending nodes (hopper and masts; the last mast's tier is
        /// the hand-over). An empty list carries nothing.
        /// </summary>
        public static double ChainRate(IReadOnlyList<int> nodeTiers)
        {
            if (nodeTiers == null || nodeTiers.Count == 0) return 0;
            double rate = double.PositiveInfinity;
            for (int i = 0; i < nodeTiers.Count; i++) rate = Math.Min(rate, ChainRate(nodeTiers[i]));
            return rate;
        }

        /// <summary>Index of the smallest tier in a mixed chain (first one on ties), -1 for an empty list.</summary>
        public static int BottleneckNode(IReadOnlyList<int> nodeTiers)
        {
            if (nodeTiers == null || nodeTiers.Count == 0) return -1;
            int best = 0;
            for (int i = 1; i < nodeTiers.Count; i++)
                if (BeamTiers.Clamp(nodeTiers[i]) < BeamTiers.Clamp(nodeTiers[best])) best = i;
            return best;
        }

        /// <summary>Highest beam tier whose licence can be owned after <paramref name="completedContracts"/> (0 = Mk I).</summary>
        public static int LicensedTier(int completedContracts)
        {
            int tier = BeamTiers.MkI;
            for (int t = BeamTiers.MkII; t <= BeamTiers.Highest; t++)
                if (completedContracts >= BeamTiers.LicenseContracts(t)) tier = t;
            return tier;
        }

        /// <summary>Raw rate of a robot type at equal hardness (m³/min, <see cref="RobotSpec.CubicMetresPerMinute"/>).</summary>
        public static double RobotRate(RobotClass robotClass) => RobotCatalog.Spec(robotClass).CubicMetresPerMinute;

        /// <summary>
        /// Stone cabin of the elevator after <paramref name="completedContracts"/> (m³/min, 12 m³ × logistics factor ×
        /// 10 trips). Other materials scale with their container size (<see cref="CabinRate(double, int)"/>).
        /// </summary>
        public static double StoneCabinRate(int completedContracts) => CampaignModel.CabinRate(LogisticsTiers.Factor(completedContracts));

        /// <summary>Cabin of one material whose base container holds <paramref name="containerCubicMetres"/> m³ (m³/min).</summary>
        public static double CabinRate(double containerCubicMetres, int completedContracts) =>
            Math.Max(0, containerCubicMetres) * LogisticsTiers.Factor(completedContracts) * CampaignModel.CabinTripsPerMinute;

        /// <summary>
        /// Steady pace of a robot unloading into a chain that ships through the cabin: min(robot, chain, cabin). The
        /// limit names the smallest (robot first, then chain on ties: the cheaper fix comes last).
        /// </summary>
        public static double Throughput(double robotRate, double chainRate, double cabinRate, out LogisticsLimit limit)
        {
            robotRate = Math.Max(0, robotRate);
            chainRate = Math.Max(0, chainRate);
            cabinRate = double.IsNaN(cabinRate) ? double.PositiveInfinity : Math.Max(0, cabinRate);
            double rate = robotRate;
            limit = LogisticsLimit.Robot;
            if (chainRate < rate)
            {
                rate = chainRate;
                limit = LogisticsLimit.Chain;
            }
            if (cabinRate < rate)
            {
                rate = cabinRate;
                limit = LogisticsLimit.Cabin;
            }
            return rate;
        }

        /// <summary>
        /// Clears a field of <paramref name="cubicMetres"/> with one robot (plan section 5.2). The robot digs at
        /// min(robot, chain, cabin) because a full robot stops (backlog); every relocation adds
        /// <paramref name="relocationSeconds"/>. Storage between robot and chain (robot hopper, buffer store) lets the robot
        /// finish earlier: it is free once it has dug everything and the rest fits into the storage while the chain drains,
        /// i.e. after max(volume / robot, (volume − storage) / pace). Transport time of the last packet is left out like
        /// in the plan (about 8.5 s, below the rounding of the examples). Pass infinity as cabin to leave it out.
        /// </summary>
        public static FieldClearance Clear(double cubicMetres, double robotRate, double chainRate, double cabinRate,
            int relocations = 0, double relocationSeconds = RelocationSeconds, double storageCubicMetres = 0)
        {
            if (cubicMetres < 0) throw new ArgumentOutOfRangeException(nameof(cubicMetres));
            if (relocations < 0) throw new ArgumentOutOfRangeException(nameof(relocations));
            double rate = Throughput(robotRate, chainRate, cabinRate, out var limit);
            double relocation = relocations * Math.Max(0, relocationSeconds) / 60;
            if (!(rate > 0))
                return new FieldClearance(0, cubicMetres > 0 ? double.PositiveInfinity : relocation,
                    cubicMetres > 0 ? double.PositiveInfinity : relocation, relocation, limit, 0);
            double minutes = cubicMetres / rate + relocation;
            double dig = robotRate > 0 ? cubicMetres / robotRate : double.PositiveInfinity;
            double drain = Math.Max(0, cubicMetres - Math.Max(0, storageCubicMetres)) / rate;
            double free = Math.Min(minutes, Math.Max(dig, drain) + relocation);
            return new FieldClearance(rate, minutes, free, relocation, limit, robotRate > 0 ? rate / robotRate : 0);
        }

        /// <summary>
        /// Clears a field with a robot type and a uniform chain tier (plan section 5.2 table). <paramref name="relocations"/>
        /// counts the moves between fields (Feld B with a precision robot: 2 048 / 128 = 16).
        /// </summary>
        public static FieldClearance Clear(double cubicMetres, RobotClass robotClass, int chainTier, double cabinRate,
            int relocations = 0, double storageCubicMetres = 0) =>
            Clear(cubicMetres, RobotRate(robotClass), ChainRate(chainTier), cabinRate, relocations, RelocationSeconds,
                storageCubicMetres + RobotCatalog.Spec(robotClass).HopperCubicMetres);

        /// <summary>Work areas of <paramref name="areaCubicMetres"/> needed for a field (ceiling), at least one.</summary>
        public static int Areas(double fieldCubicMetres, double areaCubicMetres) =>
            areaCubicMetres > 0 ? Math.Max(1, (int)Math.Ceiling(fieldCubicMetres / areaCubicMetres - 1e-9)) : 1;

        /// <summary>
        /// Automated throughput of an act when machines unload through the act's chains (m³/min): the chains carry at most
        /// <paramref name="chains"/> × tier rate; they are fed by the machines, or (as the model assumed before) kept
        /// saturated at the Mk I pace by players and small robots, whichever is more. Machines no longer add on top of the
        /// chains (<see cref="CampaignModel.MachinesThroughChains"/>).
        /// </summary>
        public static double ChainedAutomation(int chains, int tier, double machineCubicMetresPerMinute)
        {
            if (chains <= 0) return 0;
            double capacity = chains * ChainRate(tier);
            double fed = Math.Max(chains * CampaignModel.ChainCubicMetresPerMinute, Math.Max(0, machineCubicMetresPerMinute));
            return Math.Min(capacity, fed);
        }

        /// <summary>Old model rule (machines beside the chains): chains × 120 + machines.</summary>
        public static double BesideAutomation(int chains, double machineCubicMetresPerMinute) =>
            Math.Max(0, chains) * CampaignModel.ChainCubicMetresPerMinute + Math.Max(0, machineCubicMetresPerMinute);

        /// <summary>
        /// Markdown table (German) comparing both rules per act for one model, radius and crew: chains, tier, automated
        /// rate beside and through the chains, throughput and act minutes. The model's flag is restored afterwards.
        /// </summary>
        public static string ActComparisonTable(CampaignModel model, double radius, int players)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            bool flag = model.MachinesThroughChains;
            try
            {
                model.MachinesThroughChains = false;
                var beside = model.Estimate(radius, players);
                model.MachinesThroughChains = true;
                var through = model.Estimate(radius, players);
                var c = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
                var text = new System.Text.StringBuilder();
                text.AppendLine("| Akt | Ketten | Stufe | Automatik daneben m³/min | Automatik über Ketten m³/min | Durchsatz alt | Durchsatz neu | Engpass neu | Akt alt min | Akt neu min |");
                text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
                for (int i = 0; i < model.Acts.Count; i++)
                {
                    var a = beside.Acts[i];
                    var b = through.Acts[i];
                    text.AppendLine(string.Format(c, "| {0} | {1} | Mk {2} | {3:N0} | {4:N0} | {5:N0} | {6:N0} | {7} | {8:N0} | {9:N0} |",
                        model.Acts[i].Name, model.Acts[i].Chains, BeamTiers.Numeral(b.ChainTier), a.Automated, b.Automated,
                        a.Throughput, b.Throughput, CampaignModel.Label(b.Limit), a.Minutes, b.Minutes));
                }
                text.AppendLine(string.Format(c, "\nSumme alt {0:0.0} h · neu {1:0.0} h [Sim]", beside.TotalHours, through.TotalHours));
                return text.ToString();
            }
            finally
            {
                model.MachinesThroughChains = flag;
            }
        }
    }
}
