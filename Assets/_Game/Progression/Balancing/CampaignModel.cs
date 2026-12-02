using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PlanetHarvest.Progression.Balancing
{
    /// <summary>
    /// Plan of one campaign act for the balancing model (Spieldesign §8). Distances and search times are authored for
    /// the reference radius and scale with the planet; volumes are contract minimums plus the spoil that has to be dug
    /// (and shipped) to reach them, plus a share of the whole planet that the act clears.
    /// </summary>
    public sealed class ActPlan
    {
        public string Name;
        public int Contracts;
        /// <summary>Sum of the minimum deliveries of the act's contracts (m³).</summary>
        public double ContractCubicMetres;
        /// <summary>Spoil per m³ of contract material that is dug out and shipped as well (rock above ores, cave walls).</summary>
        public double Overburden;
        /// <summary>Share of the planet volume the act clears on top of its contracts (planetary dismantling).</summary>
        public double ClearanceShare;
        public double BackpackCubicMetres;
        /// <summary>Mean one-way distance dig site → intake at the reference radius (m).</summary>
        public double TripMetres;
        /// <summary>Movement speed including vehicles (m/s).</summary>
        public double MoveSpeed;
        /// <summary>Saturated tractor-beam chains (fed by players or robots).</summary>
        public int Chains;
        /// <summary>Large machines in operation (m³/min, all together).</summary>
        public double MachineCubicMetresPerMinute;
        /// <summary>What the elevator ships per minute in this act (all materials together, m³/min).</summary>
        public double CabinCubicMetresPerMinute;
        /// <summary>Searching, uncovering deposits, caves and reservoirs at the reference radius (minutes, solo).</summary>
        public double ExploreMinutes;
        /// <summary>Building and moving chains, ports and machines (minutes, solo).</summary>
        public double BuildMinutes;
        /// <summary>Average credits per shipped m³ (volume credits plus bonuses, spread over the act's volume).</summary>
        public double CreditsPerCubicMetre;
        /// <summary>
        /// Devices that send their mass straight to orbit (singularity, leviathan, m³/min, all together): not limited by
        /// the cabin, only by the terrain budget (ENTSCHEIDUNGEN.md #124).
        /// </summary>
        public double DirectCubicMetresPerMinute;
        /// <summary>Equipment that sets the pace of the act (for the table).</summary>
        public string Equipment = string.Empty;
    }

    /// <summary>Estimated duration of one act.</summary>
    public readonly struct ActEstimate
    {
        public readonly string Name;
        public readonly double CubicMetres, Throughput, HaulMinutes, ManualMinutes, OtherMinutes, Minutes, Credits;

        public ActEstimate(string name, double cubicMetres, double throughput, double haulMinutes, double manualMinutes,
            double otherMinutes, double credits)
        {
            Name = name;
            CubicMetres = cubicMetres;
            Throughput = throughput;
            HaulMinutes = haulMinutes;
            ManualMinutes = manualMinutes;
            OtherMinutes = otherMinutes;
            Minutes = haulMinutes + otherMinutes;
            Credits = credits;
        }

        /// <summary>Share of the act spent carrying by hand (the "farming" share).</summary>
        public double ManualShare => Minutes > 0 ? ManualMinutes / Minutes : 0;
    }

    public sealed class CampaignEstimate
    {
        public double Radius, PlanetCubicMetres;
        public int Players;
        public readonly List<ActEstimate> Acts = new List<ActEstimate>();
        public double FirstUpgradeMinutes, FirstMachineMinutes;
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
    }

    /// <summary>
    /// Small, testable balancing model (Spieldesign §8: "Ein Tabellenmodell soll schätzen, wie viel Material vorhanden
    /// ist, wie schnell jedes Werkzeug arbeitet und wie lange die Kampagne solo und im Viererteam dauert"). Mining is
    /// never the bottleneck (Docs/Balancing/DURCHSATZ.md): an act lasts as long as hauling its volume at
    /// min(backpacks + chains + machines, elevator, engine edit budget) takes, plus searching and building.
    /// All inputs are plain data so the model runs in EditMode tests and writes its table to Docs/Balancing.
    /// </summary>
    public sealed class CampaignModel
    {
        /// <summary>Radius the act distances and search times were authored for (m).</summary>
        public const double ReferenceRadius = 120;
        /// <summary>
        /// Mined share of the minable planet that starts the finale (ExpeditionEnding, ENTSCHEIDUNGEN.md #104). The model
        /// assumes everything mined is hauled, so it also stands for the hauled share here.
        /// </summary>
        public const double FinaleShare = .995;
        /// <summary>Unload hold at the intake for a full backpack (EarthMining.UnloadSeconds) plus two strokes.</summary>
        public const double HandlingSeconds = .35 + 1.2 + 2 * .65;
        public const double ChainCubicMetresPerMinute = 60 / .5; // one 1-m³ lump per 0.5 s step

        /// <summary>
        /// Terrain cells the game can remove, remesh and replicate per minute without frame drops (QA-006 measures it;
        /// the endgame machines are capped here).
        /// </summary>
        public double EngineCubicMetresPerMinute = 20000;
        public double OnboardingMinutes = 9;
        public double BankTripMinutes = 2;
        public double CheapestUpgradeCredits = 20;
        /// <summary>First large machine (drill robot): unlocked after this many contracts, price in credits.</summary>
        public int MachineUnlockContracts = 4;
        public double MachinePrice = 150;
        public double FirstContractCubicMetres = 50, FirstContractCredits = 90;

        public readonly List<ActPlan> Acts = new List<ActPlan>();

        /// <summary>Volume of the solid planet for a radius (hills average out).</summary>
        public static double PlanetVolume(double radius) => 4.0 / 3.0 * Math.PI * radius * radius * radius;

        /// <summary>Backpack round trip throughput of one player (m³/min).</summary>
        public static double CarryRate(double backpack, double tripMetres, double speed) =>
            backpack / (2 * tripMetres / speed + HandlingSeconds) * 60;

        public CampaignEstimate Estimate(double radius, int players, double planetCubicMetres = 0)
        {
            if (radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
            if (players < 1 || players > 4) throw new ArgumentOutOfRangeException(nameof(players));
            double volume = planetCubicMetres > 0 ? planetCubicMetres : PlanetVolume(radius);
            double scale = radius / ReferenceRadius;
            // More players carry in parallel and split searching and building, but share one elevator and machines
            // that need tending (each extra player adds half a machine operator).
            double searchSplit = 1 + .5 * (players - 1), machineFactor = 1 + .5 * (players - 1);
            var estimate = new CampaignEstimate { Radius = radius, Players = players, PlanetCubicMetres = volume };
            double shipped = 0, elapsed = 0;
            for (int i = 0; i < Acts.Count; i++)
            {
                var act = Acts[i];
                double cubicMetres = act.ContractCubicMetres * (1 + act.Overburden) + act.ClearanceShare * volume;
                // The last act clears whatever is left up to the finale share.
                if (i == Acts.Count - 1) cubicMetres = Math.Max(cubicMetres, FinaleShare * volume - shipped);
                double manual = players * CarryRate(act.BackpackCubicMetres, act.TripMetres * scale, act.MoveSpeed);
                double automated = act.Chains * ChainCubicMetresPerMinute + act.MachineCubicMetresPerMinute * machineFactor;
                double throughput = Math.Min(Math.Min(manual + automated, act.CabinCubicMetresPerMinute)
                    + act.DirectCubicMetresPerMinute, EngineCubicMetresPerMinute);
                double haul = cubicMetres / throughput;
                // Hand carrying moves its share of the volume; that time is what feels like farming.
                double manualMinutes = haul * Math.Min(1, manual / (manual + automated));
                double other = (act.ExploreMinutes * scale + act.BuildMinutes) / searchSplit + (i == 0 ? OnboardingMinutes : 0);
                var result = new ActEstimate(act.Name, cubicMetres, throughput, haul, manualMinutes, other,
                    cubicMetres * act.CreditsPerCubicMetre);
                estimate.Acts.Add(result);
                shipped += cubicMetres;
                elapsed += result.Minutes;
            }
            // Milestones of Spieldesign §8 (solo pace of act 1).
            if (Acts.Count > 0)
            {
                var first = Acts[0];
                double rate = players * CarryRate(first.BackpackCubicMetres, first.TripMetres * scale, first.MoveSpeed);
                estimate.FirstUpgradeMinutes = FirstContractCredits >= CheapestUpgradeCredits
                    ? OnboardingMinutes + FirstContractCubicMetres / rate + BankTripMinutes : double.PositiveInfinity;
                estimate.FirstMachineMinutes = ContractCompleted(estimate, MachineUnlockContracts) + BankTripMinutes;
                if (CreditsUntil(estimate, MachineUnlockContracts) < MachinePrice) estimate.FirstMachineMinutes = double.PositiveInfinity;
            }
            return estimate;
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

        /// <summary>Markdown table of one estimate (Docs/Balancing/KAMPAGNE.md).</summary>
        public static string Table(CampaignEstimate estimate)
        {
            var c = CultureInfo.GetCultureInfo("de-DE");
            var text = new StringBuilder();
            text.AppendLine(string.Format(c, "Radius {0:0} m · Planetenvolumen {1:N0} m³ · {2} Spieler · **{3:0.0} h**",
                estimate.Radius, estimate.PlanetCubicMetres, estimate.Players, estimate.TotalHours));
            text.AppendLine();
            text.AppendLine("| Akt | Volumen m³ | Durchsatz m³/min | Fördern min | davon von Hand | Suchen/Bauen min | Summe min | Credits |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var act in estimate.Acts)
                text.AppendLine(string.Format(c, "| {0} | {1:N0} | {2:N0} | {3:N0} | {4:P0} | {5:N0} | {6:N0} | {7:N0} |", act.Name,
                    act.CubicMetres, act.Throughput, act.HaulMinutes, act.ManualShare, act.OtherMinutes, act.Minutes, act.Credits));
            text.AppendLine(string.Format(c, "\nErstes Upgrade nach {0:0.0} min, erste größere Maschine nach {1:0} min.",
                estimate.FirstUpgradeMinutes, estimate.FirstMachineMinutes));
            return text.ToString();
        }

        /// <summary>Solid cells of the coast world (StarterEarth, r 340 m, ENTSCHEIDUNGEN.md #96/#101/#115), 1 m³ each.</summary>
        public const double CoastWorldCubicMetres = 171.6e6;
        public const double CoastWorldRadius = 340;
        /// <summary>Cabin round trip (2 × EarthFreight.LegSeconds): one container per trip.</summary>
        public const double CabinTripsPerMinute = 60 / 6.0;

        /// <summary>Cabin throughput when stone containers ship back to back at a logistics factor (m³/min).</summary>
        public static double CabinRate(int factor) => 12 * factor * CabinTripsPerMinute;

        /// <summary>
        /// The coast world as it is built (ENTSCHEIDUNGEN.md #124): r 340 m, 18 contracts in six acts, cabin from the
        /// logistics tiers. Distances and search times are authored at the reference radius like Default() and scale
        /// with the planet (factor 2.83). Search times are shorter than in Default(): the baked world places the act-1 veins
        /// round the base and the alien tools (resonance fork, grapple) and vehicles reach deposits from afar.
        /// Logistics tiers: LogisticsTiers 1 / 4 / 10 / 25 / 100 / 250, alien tools and vehicles from their catalogues.
        /// Act 6 is carried by the singularity launcher and the leviathan, which send their mass straight to orbit; the
        /// engine budget is the leviathan's planned pace and is checked against QA-008.
        /// </summary>
        public static CampaignModel CoastWorld()
        {
            var model = new CampaignModel { EngineCubicMetresPerMinute = 1.2e6, MachineUnlockContracts = 1, MachinePrice = 80 };
            model.Acts.Add(new ActPlan { Name = "1 Landung und Prüfung", Contracts = 4, ContractCubicMetres = 68, Overburden = 2,
                Equipment = "Handbohrer, Resonanzgabel", BackpackCubicMetres = 24, TripMetres = 25, MoveSpeed = 4,
                CabinCubicMetresPerMinute = CabinRate(1), ExploreMinutes = 20, BuildMinutes = 4, CreditsPerCubicMetre = 4 });
            model.Acts.Add(new ActPlan { Name = "2 Logistik aufbauen", Contracts = 2, ContractCubicMetres = 144, Overburden = 4,
                ClearanceShare = 5e-5, Equipment = "Plasma-Peitsche, Schwebe-Sammler, Ketten", BackpackCubicMetres = 44,
                TripMetres = 45, MoveSpeed = 9.6, Chains = 1, CabinCubicMetresPerMinute = CabinRate(4),
                ExploreMinutes = 25, BuildMinutes = 15, CreditsPerCubicMetre = 1.6 });
            model.Acts.Add(new ActPlan { Name = "3 Flüssigkeiten erschließen", Contracts = 3, ContractCubicMetres = 70, Overburden = 10,
                ClearanceShare = 5e-4, Equipment = "Gravitationsgreifer, Phasen-Zerleger, Riesenbohrer", BackpackCubicMetres = 60,
                TripMetres = 60, MoveSpeed = 9.6, Chains = 3, MachineCubicMetresPerMinute = 600,
                CabinCubicMetresPerMinute = CabinRate(10), ExploreMinutes = 40, BuildMinutes = 25, CreditsPerCubicMetre = 2.5 });
            model.Acts.Add(new ActPlan { Name = "4 Industrielle Expansion", Contracts = 3, ContractCubicMetres = 76, Overburden = 30,
                ClearanceShare = 2e-3, Equipment = "Kristall-Krabbler, Nanit-Schwarm, Großroboter", BackpackCubicMetres = 60,
                TripMetres = 70, MoveSpeed = 9.6, Chains = 5, MachineCubicMetresPerMinute = 2400,
                CabinCubicMetresPerMinute = CabinRate(25), ExploreMinutes = 45, BuildMinutes = 40, CreditsPerCubicMetre = 1.2 });
            model.Acts.Add(new ActPlan { Name = "5 Alien-Technik", Contracts = 3, ContractCubicMetres = 74800, Overburden = 1,
                ClearanceShare = .03, Equipment = "Singularitäts-Werfer, Krabbler-Stufen", BackpackCubicMetres = 60,
                TripMetres = 80, MoveSpeed = 9.6, Chains = 8, MachineCubicMetresPerMinute = 6000,
                CabinCubicMetresPerMinute = CabinRate(100), DirectCubicMetresPerMinute = 60000,
                ExploreMinutes = 35, BuildMinutes = 40, CreditsPerCubicMetre = .3 });
            model.Acts.Add(new ActPlan { Name = "6 Planetenvernichtung", Contracts = 3, ContractCubicMetres = 557000, Overburden = 0,
                Equipment = "Leviathan, Singularitäts-Werfer", BackpackCubicMetres = 60, TripMetres = 80, MoveSpeed = 9.6,
                Chains = 8, MachineCubicMetresPerMinute = 9000, CabinCubicMetresPerMinute = CabinRate(250),
                DirectCubicMetresPerMinute = 450000, ExploreMinutes = 20, BuildMinutes = 30, CreditsPerCubicMetre = .02 });
            return model;
        }

        /// <summary>
        /// The campaign plan of the large world (radius 120 m, ENTSCHEIDUNGEN.md #67): six acts with the contract
        /// volumes of ElevatorContracts_Kampagne, tools, vehicles, chains, machines and elevator stages as designed.
        /// </summary>
        public static CampaignModel Default()
        {
            var model = new CampaignModel();
            model.Acts.Add(new ActPlan { Name = "1 Landung und Prüfung", Contracts = 4, ContractCubicMetres = 200, Overburden = 1,
                BackpackCubicMetres = 24, TripMetres = 45, MoveSpeed = 4, CabinCubicMetresPerMinute = 100,
                ExploreMinutes = 32, BuildMinutes = 4, CreditsPerCubicMetre = 4 });
            model.Acts.Add(new ActPlan { Name = "2 Logistik aufbauen", Contracts = 4, ContractCubicMetres = 1810, Overburden = .5,
                BackpackCubicMetres = 44, TripMetres = 70, MoveSpeed = 10.4, Chains = 1, CabinCubicMetresPerMinute = 400,
                ExploreMinutes = 55, BuildMinutes = 15, CreditsPerCubicMetre = 1.6 });
            model.Acts.Add(new ActPlan { Name = "3 Flüssigkeiten erschließen", Contracts = 4, ContractCubicMetres = 1370, Overburden = 1.5,
                BackpackCubicMetres = 60, TripMetres = 90, MoveSpeed = 10.4, Chains = 3, CabinCubicMetresPerMinute = 600,
                ExploreMinutes = 95, BuildMinutes = 25, CreditsPerCubicMetre = 2.5 });
            model.Acts.Add(new ActPlan { Name = "4 Industrielle Expansion", Contracts = 4, ContractCubicMetres = 4150, Overburden = 3,
                BackpackCubicMetres = 60, TripMetres = 110, MoveSpeed = 10.4, Chains = 5, MachineCubicMetresPerMinute = 1500,
                CabinCubicMetresPerMinute = 2500, ExploreMinutes = 110, BuildMinutes = 40, CreditsPerCubicMetre = 1.2 });
            model.Acts.Add(new ActPlan { Name = "5 Planetarer Rückbau", Contracts = 4, ContractCubicMetres = 380000, Overburden = 0,
                ClearanceShare = .25, BackpackCubicMetres = 60, TripMetres = 120, MoveSpeed = 10.4, Chains = 8,
                MachineCubicMetresPerMinute = 9000, CabinCubicMetresPerMinute = 12000, ExploreMinutes = 70, BuildMinutes = 60,
                CreditsPerCubicMetre = .05 });
            model.Acts.Add(new ActPlan { Name = "6 Der letzte Brocken", Contracts = 4, ContractCubicMetres = 600000, Overburden = 0,
                BackpackCubicMetres = 60, TripMetres = 120, MoveSpeed = 10.4, Chains = 8, MachineCubicMetresPerMinute = 16000,
                CabinCubicMetresPerMinute = 20000, ExploreMinutes = 45, BuildMinutes = 40, CreditsPerCubicMetre = .02 });
            return model;
        }
    }
}
