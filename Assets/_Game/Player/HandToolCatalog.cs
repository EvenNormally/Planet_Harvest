using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Player
{
    /// <summary>
    /// How the mine button drives a hand tool (Plan 3.3, decision 2). Only <see cref="Continuous"/> repeats while the
    /// button is held; every other mode fires at most once per press.
    /// </summary>
    public enum ToolInput : byte
    {
        /// <summary>One use per click.</summary>
        Tap,
        /// <summary>Cuts while held, at a rate in m³/s (suction trunk, twin rotor).</summary>
        Continuous,
        /// <summary>Holding charges (heat), releasing fires once.</summary>
        Charge,
        /// <summary>Press marks the start, releasing fires from there to the released aim.</summary>
        Sweep,
        /// <summary>First click arms a preview, a second click confirms it.</summary>
        Plan,
        /// <summary>One throw per click.</summary>
        Throw
    }

    /// <summary>Special abilities of a tool stage (Plan 3.3). Stages keep every feature of the stages below them.</summary>
    [Flags]
    public enum ToolFeature
    {
        None = 0,
        /// <summary>Laser pick: the line grows by two cells when the aimed cell is ore.</summary>
        OreBonus = 1 << 0,
        /// <summary>Hand drill 4 "Formkopf": R chooses 7 (cross), 4 (deep) or 9 (disc) cells.</summary>
        FormHead = 1 << 1,
        /// <summary>Laser pick 2 "Durchschuss": aimed at rock, cuts only the ore behind up to 2 m of rock.</summary>
        ThroughShot = 1 << 2,
        /// <summary>Laser pick 4 "Doppelimpuls": the line is two cells wide.</summary>
        DoublePulse = 1 << 3,
        /// <summary>Drill glove 3 "Kettenriss": up to three rifts in a row before the recharge.</summary>
        ChainRift = 1 << 4,
        /// <summary>Suction trunk 4 "Sortierklappe": R filters on the aimed material.</summary>
        SortFlap = 1 << 5,
        /// <summary>Resonance fork 4 "Stimmgabel": R tunes the cone to the aimed material.</summary>
        TuningFork = 1 << 6,
        /// <summary>Plasma lash 3 "Bogenschlag": the trench follows the aim while the sweep is held (AlienToolRules.ArcShapes).</summary>
        ArcStrike = 1 << 7,
        /// <summary>Plasma drill 2: 30 % of the heat stays after a break.</summary>
        ResidualHeat = 1 << 8,
        /// <summary>Plasma drill 4 "Lanze": R chooses the bowl or a deep stab.</summary>
        Lance = 1 << 9,
        /// <summary>Gravity grapple 3 "Mehrfachgriff": up to three plugs per use, marked while charging (AlienToolRules.GrabTargets).</summary>
        MultiGrab = 1 << 10,
        /// <summary>Twin rotor 3 "Seitenführung": R keeps the cut above foot height.</summary>
        SideGuide = 1 << 11,
        /// <summary>Phase splitter 2 "Profilwahl": R chooses round / square / ramp ±20° (AlienToolRules.TunnelShape).</summary>
        ProfileChoice = 1 << 12,
        /// <summary>Nanite swarm 2 "Aderbrücke": jumps over one cell of other material (VeinJob.CanBridge).</summary>
        VeinBridge = 1 << 13,
        /// <summary>Nanite swarm 4: two swarms at once.</summary>
        TwinSwarm = 1 << 14,
        /// <summary>Singularity 2 "Zünder": a second press while the charge flies or sits implodes it at once.</summary>
        Detonator = 1 << 15
    }

    /// <summary>
    /// Absolute values of one stage of one hand tool (Plan 3.3). Stage 0 is the tool itself; its price and contract
    /// floor are the tool's purchase. The contract floor of a stage applies to the purchase only, never to loading.
    /// </summary>
    public readonly struct HandToolStage
    {
        /// <summary>Credits for this stage (stage 0: the tool).</summary>
        public readonly int Price;
        /// <summary>Fulfilled contracts before the bank sells this stage (at least the tool's own floor).</summary>
        public readonly int RequiredContracts;
        /// <summary>Reach of the aim (m); the singularity's throw range.</summary>
        public readonly float Reach;
        /// <summary>Seconds between two uses (continuous tools: none).</summary>
        public readonly float RepeatSeconds;
        /// <summary>Cell pattern of the stroke tools.</summary>
        public readonly StrokePattern Pattern;
        /// <summary>Stroke tools: line length of line patterns. Swarm: cells per swarm.</summary>
        public readonly int Cells;
        /// <summary>Continuous tools: m³ per second. Swarm: cells per second.</summary>
        public readonly float Rate;
        /// <summary>Excavations: length along the view (m), radius at the contact and at the far end (m). Singularity:
        /// crater radius in <see cref="RadiusNear"/>. Continuous tools: <see cref="RadiusNear"/> is the half front.</summary>
        public readonly float Length, RadiusNear, RadiusFar;
        /// <summary>Continuous tools: full opening angle of the cone (degrees).</summary>
        public readonly float Cone;
        /// <summary>Charge tools: seconds from cold to full heat.</summary>
        public readonly float ChargeSeconds;
        /// <summary>Highest hardness the stage cuts (charge tools: at full heat).</summary>
        public readonly Clearance Clearance;
        /// <summary>Special abilities (cumulative).</summary>
        public readonly ToolFeature Features;

        public HandToolStage(int price, int requiredContracts, float reach, float repeatSeconds, StrokePattern pattern, int cells,
            float rate, float length, float radiusNear, float radiusFar, float cone, float chargeSeconds, Clearance clearance,
            ToolFeature features)
        {
            Price = price;
            RequiredContracts = requiredContracts;
            Reach = reach;
            RepeatSeconds = repeatSeconds;
            Pattern = pattern;
            Cells = cells;
            Rate = rate;
            Length = length;
            RadiusNear = radiusNear;
            RadiusFar = radiusFar;
            Cone = cone;
            ChargeSeconds = chargeSeconds;
            Clearance = clearance;
            Features = features;
        }

        public bool Has(ToolFeature feature) => (Features & feature) != 0;
    }

    /// <summary>
    /// The hand tool table of Plan 3.3 in code (pure data, EditMode-testable): input mode and absolute values for every
    /// stage 0–4 of every <see cref="MiningTool"/>, the residue scanner's stages and the rules that read them (clearance by
    /// heat, stroke pattern by option, cheapest tool for a hardness). The stage index per tool is save data.
    /// </summary>
    public static class HandToolCatalog
    {
        public const int StageCount = 5;
        public const int MaxStage = StageCount - 1;

        /// <summary>Plasma drill: heat from which it breaks basalt (H3) and, from stage 3, deep rock (H4).</summary>
        public const float HeatForH3 = .75f, HeatForH4 = .95f;
        /// <summary>Plasma drill: heat share kept after a break from stage 2 ("Restwärme").</summary>
        public const float ResidualHeat = .3f;
        /// <summary>Plasma drill: cells by heat (below <see cref="HeatForSeven"/> one, then seven, from H3 heat 19).</summary>
        public const float HeatForSeven = .4f;
        /// <summary>Laser pick: extra cells of the line on ore; through-shot depth (m of rock).</summary>
        public const int OreBonusCells = 2, ThroughShotDepth = 2;
        /// <summary>Plasma drill lance: cells of the deep stab (about 3.4 m from the contact surface).</summary>
        public const int LanceCells = 4;
        /// <summary>Phase splitter: shortest planned tunnel (m).</summary>
        public const float PlanMinLength = 4;
        /// <summary>Dynamite and the drill robot (Plan 3.4): hardness 2.</summary>
        public static readonly Clearance Dynamite = new Clearance(2);

        /// <summary>Residue scanner (Plan 3.3): free from the alloy smelter stage, then three paid stages.</summary>
        public const int ScannerUnlockContracts = Gate.AlloySmelter, ScannerMaxLevel = 3;
        /// <summary>Search radius (m) of the scanner before it works planet-wide (all contracts or 90 % mined).</summary>
        public const int ScannerRadius = 120;
        private static readonly int[] ScannerPrices = { 0, 600, 1200, 2400 };

        /// <summary>
        /// Tools in the table. A constant from the enum, not <see cref="MiningTools.Count"/>: MiningTools builds its own
        /// catalog from this table, so reading it here would make the two static initialisers depend on each other.
        /// </summary>
        public const int ToolCount = (int)MiningTool.SingularityLauncher + 1;

        private static readonly ToolInput[] Inputs = new ToolInput[ToolCount];
        private static readonly HandToolStage[][] Stages = new HandToolStage[ToolCount][];

        /// <summary>Mutable draft while the table is written; every stage starts as a copy of the one below.</summary>
        private sealed class Draft
        {
            public int Price, Contracts, Cells = 1, Max = 1, Brittle = 1;
            public float Reach = 5, Repeat = .25f, Rate, Length, Near, Far, Cone, Charge;
            public StrokePattern Pattern = StrokePattern.Single;
            public ToolFeature Features;

            public Draft Next(int price, int contracts = 0)
            {
                var next = (Draft)MemberwiseClone();
                next.Price = price;
                next.Contracts = Math.Max(Contracts, contracts);
                return next;
            }

            public Draft Hard(int max)
            {
                Max = max;
                Brittle = Math.Max(Brittle, max);
                return this;
            }

            public HandToolStage Build() => new HandToolStage(Price, Contracts, Reach, Repeat, Pattern, Cells, Rate, Length, Near,
                Far, Cone, Charge, new Clearance(Max, Brittle), Features);
        }

        private static void Define(MiningTool tool, ToolInput input, params Draft[] stages)
        {
            if (stages.Length != StageCount) throw new ArgumentException($"{tool}: {StageCount} stages expected.");
            Inputs[(int)tool] = input;
            var built = new HandToolStage[StageCount];
            for (int i = 0; i < StageCount; i++) built[i] = stages[i].Build();
            Stages[(int)tool] = built;
        }

        static HandToolCatalog()
        {
            // Hand drill · Tap, 5 m: one cell (H1), then a 2-cell core, a 7-cell spread head, the H2 tip, the form head.
            var d0 = new Draft { Reach = 5, Repeat = .25f, Pattern = StrokePattern.Single, Cells = 1 }.Hard(1);
            var d1 = d0.Next(15, Gate.Landing);
            d1.Pattern = StrokePattern.Line;
            d1.Cells = 2;
            var d2 = d1.Next(40);
            d2.Pattern = StrokePattern.Cross;
            d2.Cells = 7;
            // H2 already while the tool forge stage runs: the only iron in H1 reach is one outcrop of about 25 m³, and a crew
            // that sold it for credits must still find a way to iron (no dead end).
            var d3 = d2.Next(200, Gate.Landing).Hard(2);
            var d4 = d3.Next(280, Gate.ToolForge);
            d4.Features |= ToolFeature.FormHead;
            Define(MiningTool.Pick, ToolInput.Tap, d0, d1, d2, d3, d4);

            // Laser pick · Tap, 10 m: line of 3 (5 on ore), H2; line 4 at 14 m; through-shot; H3 (resonator stage); double pulse.
            var l0 = new Draft { Price = 180, Contracts = Gate.ToolForge, Reach = 10, Repeat = .35f, Pattern = StrokePattern.Line, Cells = 3,
                Features = ToolFeature.OreBonus }.Hard(2);
            var l1 = l0.Next(120);
            l1.Cells = 4;
            l1.Reach = 14;
            var l2 = l1.Next(200);
            l2.Features |= ToolFeature.ThroughShot;
            var l3 = l2.Next(500, Gate.Resonator).Hard(3);
            var l4 = l3.Next(900);
            l4.Pattern = StrokePattern.WideLine;
            l4.Features |= ToolFeature.DoublePulse;
            Define(MiningTool.ProspectingPick, ToolInput.Tap, l0, l1, l2, l3, l4);

            // Drill glove · Tap, 3 m, follow-up within 1.2 s: rift 7, deep rift 19, wedge H3 (resonator stage), chain rift, shock wave 27.
            var g0 = new Draft { Price = 240, Contracts = Gate.ToolForge, Reach = 3, Repeat = 1.2f, Pattern = StrokePattern.Cross, Cells = 7 }.Hard(2);
            var g1 = g0.Next(160);
            g1.Pattern = StrokePattern.Ball;
            g1.Cells = 19;
            var g2 = g1.Next(600, Gate.Resonator).Hard(3);
            var g3 = g2.Next(1000);
            g3.Features |= ToolFeature.ChainRift;
            var g4 = g3.Next(1600);
            g4.Pattern = StrokePattern.Cube;
            g4.Cells = 27;
            Define(MiningTool.Drill, ToolInput.Tap, g0, g1, g2, g3, g4);

            // Suction trunk · Continuous, 3.5 m: 4 m³/s in a 35° cone (H1), turbine 6, loosening nozzle H2, wide cone 9 m³/s
            // at 5 m, sorting flap.
            var s0 = new Draft { Price = 450, Contracts = Gate.Suction, Reach = 3.5f, Repeat = 0, Rate = 4, Near = 1.5f, Cone = 35,
                Pattern = StrokePattern.Single }.Hard(1);
            var s1 = s0.Next(250);
            s1.Rate = 6;
            var s2 = s1.Next(420).Hard(2);
            var s3 = s2.Next(650);
            s3.Rate = 9;
            s3.Reach = 5;
            s3.Near = 2;
            s3.Cone = 50;
            var s4 = s3.Next(1000);
            s4.Features |= ToolFeature.SortFlap;
            Define(MiningTool.SuctionTrunk, ToolInput.Continuous, s0, s1, s2, s3, s4);

            // Plasma drill · Charge, 6 m: 1 / 7 / 19 cells by heat, H3 from 75 % heat; faster heating; residual heat;
            // H4 from 95 % (open-pit stage); lance.
            var p0 = new Draft { Price = 1100, Contracts = Gate.Resonator, Reach = 6, Repeat = .3f, Pattern = StrokePattern.Single, Cells = 1,
                Charge = 1.6f }.Hard(3);
            var p1 = p0.Next(1200);
            p1.Charge = 1.1f;
            var p2 = p1.Next(2000);
            p2.Features |= ToolFeature.ResidualHeat;
            var p3 = p2.Next(3500, Gate.OpenPit).Hard(4);
            var p4 = p3.Next(5500);
            p4.Features |= ToolFeature.Lance;
            Define(MiningTool.PlasmaDrill, ToolInput.Charge, p0, p1, p2, p3, p4);

            // Twin rotor · Continuous, 4 m: two lanes, 3 m front, 12 m³/s (H2); 4.5 m front 15 m³/s; H3; side guide; 22 m³/s.
            var r0 = new Draft { Price = 3000, Contracts = Gate.OpenPit, Reach = 4, Repeat = 0, Rate = 12, Near = 1.5f, Cone = 70 }.Hard(2);
            var r1 = r0.Next(2400);
            r1.Near = 2.25f;
            r1.Rate = 15;
            var r2 = r1.Next(3900).Hard(3);
            var r3 = r2.Next(5400);
            r3.Features |= ToolFeature.SideGuide;
            var r4 = r3.Next(8400);
            r4.Rate = 22;
            Define(MiningTool.TwinRotorDrill, ToolInput.Continuous, r0, r1, r2, r3, r4);

            // Resonance fork · Tap, 8 m: cone of about 6 m³ in brittle rock (3 normal, 1.5 soft), H2; about 12 m³;
            // H3; H4 for brittle rock (open-pit stage); tuning fork.
            var f0 = new Draft { Price = 900, Contracts = Gate.Resonator, Reach = 8, Repeat = .6f, Length = 2, Near = .5f, Far = 1f }.Hard(2);
            var f1 = f0.Next(1000);
            f1.Length = 2.6f;
            f1.Near = .6f;
            f1.Far = 1.3f;
            var f2 = f1.Next(1800, Gate.Resonator).Hard(3);
            var f3 = f2.Next(3300, Gate.OpenPit);
            f3.Brittle = 4;
            var f4 = f3.Next(5400);
            f4.Features |= ToolFeature.TuningFork;
            Define(MiningTool.ResonanceFork, ToolInput.Tap, f0, f1, f2, f3, f4);

            // Plasma lash · Sweep, 12 m: trench 8 m (about 9 m³), H2; 12 m; H3; arc strike; 16 m with r 0.9.
            var w0 = new Draft { Price = 1300, Contracts = Gate.Resonator, Reach = 12, Repeat = 1f, Length = 8, Near = .6f, Far = .6f }.Hard(2);
            var w1 = w0.Next(1500);
            w1.Length = 12;
            var w2 = w1.Next(2400, Gate.Resonator).Hard(3);
            var w3 = w2.Next(3800);
            w3.Features |= ToolFeature.ArcStrike;
            var w4 = w3.Next(5500);
            w4.Length = 16;
            w4.Near = w4.Far = .9f;
            Define(MiningTool.PlasmaLash, ToolInput.Sweep, w0, w1, w2, w3, w4);

            // Gravity grapple · Charge 0.8 s, 18 m: plug of about 14 m³ (H2); about 28; H3; multi grab; about 75 m³ at 24 m.
            var c0 = new Draft { Price = 1900, Contracts = Gate.Resonator, Reach = 18, Repeat = 1f, Charge = .8f, Length = 2.4f, Near = 1.1f,
                Far = 1.1f }.Hard(2);
            var c1 = c0.Next(2200);
            c1.Length = 3;
            c1.Near = c1.Far = 1.4f;
            var c2 = c1.Next(3500).Hard(3);
            var c3 = c2.Next(5500);
            c3.Features |= ToolFeature.MultiGrab;
            var c4 = c3.Next(9000);
            c4.Length = 4.5f;
            c4.Near = c4.Far = 2f;
            c4.Reach = 24;
            Define(MiningTool.GravityGrapple, ToolInput.Charge, c0, c1, c2, c3, c4);

            // Phase splitter · Plan, 12 m: tunnel r 1.4 × 4–8 m (H3); up to 12 m; profile choice; H4; r 2.2 × 16 m.
            var t0 = new Draft { Price = 4500, Contracts = Gate.AlloySmelter, Reach = 12, Repeat = 1.6f, Length = 8, Near = 1.4f, Far = 1.4f }.Hard(3);
            var t1 = t0.Next(6000);
            t1.Length = 12;
            var t2 = t1.Next(9000);
            t2.Features |= ToolFeature.ProfileChoice;
            var t3 = t2.Next(13500, Gate.AlloySmelter).Hard(4);
            var t4 = t3.Next(20000);
            t4.Length = 16;
            t4.Near = t4.Far = 2.2f;
            Define(MiningTool.PhaseSplitter, ToolInput.Plan, t0, t1, t2, t3, t4);

            // Nanite swarm · Tap, autonomous: 400 cells at 20/s, 45 s recharge (H3); 800 at 30/s; vein bridge;
            // 1 600 cells H4; two swarms, 30 s.
            var n0 = new Draft { Price = 9000, Contracts = Gate.AlloySmelter, Reach = 10, Repeat = 45, Cells = 400, Rate = 20 }.Hard(3);
            var n1 = n0.Next(12000);
            n1.Cells = 800;
            n1.Rate = 30;
            var n2 = n1.Next(18000);
            n2.Features |= ToolFeature.VeinBridge;
            var n3 = n2.Next(27000).Hard(4);
            n3.Cells = 1600;
            var n4 = n3.Next(40000);
            n4.Features |= ToolFeature.TwinSwarm;
            n4.Repeat = 30;
            Define(MiningTool.NaniteSwarm, ToolInput.Tap, n0, n1, n2, n3, n4);

            // Singularity · Throw: crater r 16, 8 s, H4, straight to orbit; r 20 H5; detonator; 6 s; r 24.
            var x0 = new Draft { Price = 12000, Contracts = Gate.AlloySmelter, Reach = 60, Repeat = 8, Near = 16, Far = 16 }.Hard(4);
            var x1 = x0.Next(30000).Hard(5);
            x1.Near = x1.Far = 20;
            var x2 = x1.Next(45000);
            x2.Features |= ToolFeature.Detonator;
            var x3 = x2.Next(60000);
            x3.Repeat = 6;
            var x4 = x3.Next(96000);
            x4.Near = x4.Far = 24;
            Define(MiningTool.SingularityLauncher, ToolInput.Throw, x0, x1, x2, x3, x4);
        }

        public static ToolInput Input(MiningTool tool) => (uint)tool < (uint)Inputs.Length ? Inputs[(int)tool] : ToolInput.Tap;

        /// <summary>Values of a stage (clamped to 0..<see cref="MaxStage"/>).</summary>
        public static HandToolStage Stage(MiningTool tool, int stage)
        {
            if ((uint)tool >= (uint)Stages.Length) throw new ArgumentOutOfRangeException(nameof(tool));
            return Stages[(int)tool][Math.Max(0, Math.Min(MaxStage, stage))];
        }

        public static bool Has(MiningTool tool, int stage, ToolFeature feature) => Stage(tool, stage).Has(feature);

        /// <summary>
        /// Contracts a crew has fulfilled at the latest when it can own this stage: the highest floor of the tool and every
        /// stage up to it (stages are bought in order).
        /// </summary>
        public static int EffectiveContracts(MiningTool tool, int stage)
        {
            int floor = 0;
            for (int i = 0; i <= Math.Max(0, Math.Min(MaxStage, stage)); i++) floor = Math.Max(floor, Stage(tool, i).RequiredContracts);
            return floor;
        }

        /// <summary>Uses in a row before the recharge (chain rift: three).</summary>
        public static int Charges(MiningTool tool, int stage) => Has(tool, stage, ToolFeature.ChainRift) ? 3 : 1;

        /// <summary>
        /// Clearance of a stage at a heat (0..1). Only the plasma drill depends on heat: H2 below 75 %, H3 from 75 %, H4
        /// from 95 % once stage 3 is bought. Every other tool ignores <paramref name="heat"/>.
        /// </summary>
        public static Clearance ClearanceAt(MiningTool tool, int stage, float heat = 1)
        {
            var spec = Stage(tool, stage);
            if (tool != MiningTool.PlasmaDrill) return spec.Clearance;
            int top = spec.Clearance.Max;
            int max = heat >= HeatForH4 && top >= 4 ? 4 : heat >= HeatForH3 ? Math.Min(3, top) : Math.Min(2, top);
            return new Clearance(max);
        }

        /// <summary>
        /// Stroke pattern and line length of a stroke tool's use. <paramref name="option"/> is the R choice (see
        /// <see cref="Options"/>), <paramref name="heat"/> the plasma drill's heat at the break, <paramref name="ore"/> true
        /// when the aimed cell is ore (laser pick bonus).
        /// </summary>
        public static StrokePattern PatternFor(MiningTool tool, int stage, int option, float heat, bool ore, out int length)
        {
            var spec = Stage(tool, stage);
            length = spec.Cells;
            int choice = Options(tool, stage) > 1 ? option % Options(tool, stage) : 0;
            switch (tool)
            {
                case MiningTool.Pick when spec.Has(ToolFeature.FormHead):
                    // R: 0 cross of 7 ("Mulde"), 1 deep line of 4 ("Tunnel"), 2 disc of 9 ("Scheibe").
                    if (choice == 1) { length = 4; return StrokePattern.Line; }
                    return choice == 2 ? StrokePattern.Disc : StrokePattern.Cross;
                case MiningTool.ProspectingPick:
                    if (ore && spec.Has(ToolFeature.OreBonus)) length += OreBonusCells;
                    return spec.Pattern;
                case MiningTool.PlasmaDrill:
                    if (choice == 1 && spec.Has(ToolFeature.Lance)) { length = LanceCells; return StrokePattern.Line; }
                    length = 1;
                    return heat >= HeatForH3 ? StrokePattern.Ball : heat >= HeatForSeven ? StrokePattern.Cross : StrokePattern.Single;
                default:
                    return spec.Pattern;
            }
        }

        /// <summary>Number of R choices of a stage (1: R does nothing for this tool).</summary>
        public static int Options(MiningTool tool, int stage)
        {
            var spec = Stage(tool, stage);
            if (tool == MiningTool.Pick && spec.Has(ToolFeature.FormHead)) return 3;
            // Phase splitter "Profilwahl": round, square, ramp (AlienToolRules.TunnelRound/TunnelSquare/TunnelRamp).
            if (spec.Has(ToolFeature.ProfileChoice)) return 3;
            if (spec.Has(ToolFeature.SortFlap) || spec.Has(ToolFeature.TuningFork) || spec.Has(ToolFeature.Lance) ||
                spec.Has(ToolFeature.SideGuide)) return 2;
            return 1;
        }

        /// <summary>Localization key of an R choice, or null for tools without choices.</summary>
        public static string OptionKey(MiningTool tool, int stage, int option)
        {
            int count = Options(tool, stage);
            return count <= 1 ? null : $"tool.option.{(int)tool}.{option % count}";
        }

        /// <summary>Nominal cells of a stroke pattern (the volume printed on the bank card).</summary>
        public static int PatternCells(StrokePattern pattern, int length) => pattern switch
        {
            StrokePattern.Single => 1,
            StrokePattern.Line => length,
            StrokePattern.WideLine => 2 * length,
            StrokePattern.Cross => 7,
            StrokePattern.Disc => 9,
            StrokePattern.Ball => 19,
            StrokePattern.Cube => 27,
            _ => 1
        };

        /// <summary>
        /// Cheapest tool and stage that may cut <paramref name="hardness"/> in <paramref name="material"/> (tool price plus
        /// every stage up to it, plasma drill at full heat). False if no hand tool can (the heart).
        /// </summary>
        public static bool CheapestFor(int hardness, MaterialId material, out MiningTool tool, out int stage)
        {
            tool = MiningTool.Pick;
            stage = 0;
            long best = long.MaxValue;
            for (int t = 0; t < ToolCount; t++)
            {
                long cost = 0;
                for (int s = 0; s < StageCount; s++)
                {
                    var spec = Stage((MiningTool)t, s);
                    cost += spec.Price;
                    if (spec.Clearance.For(material) < hardness) continue;
                    if (cost < best)
                    {
                        best = cost;
                        tool = (MiningTool)t;
                        stage = s;
                    }
                    break;
                }
            }
            return best < long.MaxValue;
        }

        /// <summary>Hardness class of a layer (0 for none, the heart never opens).</summary>
        public static int Hardness(Stratum stratum) => StrataMap.Hardness(stratum);

        // ------------------------------------------------------------------ residue scanner

        /// <summary>Credits for a scanner stage (stage 0 is free once unlocked).</summary>
        public static int ScannerPrice(int level) => level <= 0 || level > ScannerMaxLevel ? 0 : ScannerPrices[level];
    }
}
