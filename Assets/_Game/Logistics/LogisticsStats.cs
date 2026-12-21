using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// What the logistics mode shows for a chain (LOGISTIKNETZ_PLAN.md 7.5, ENTSCHEIDUNGEN.md #301). Each state has a colour
    /// and a symbol that reads without the colour. The numbers travel to guests: append only.
    /// </summary>
    public enum LineState : byte
    {
        /// <summary>Runs: green, tick.</summary>
        Normal = 0,
        /// <summary>At least <see cref="LogisticsStats.BusyShare"/> of its tier: yellow, triangle.</summary>
        Busy = 1,
        /// <summary>The target is full, the chain backs up: orange, hourglass.</summary>
        Backlog = 2,
        /// <summary>Gap, out of reach, target gone: red, cross.</summary>
        Broken = 3,
        /// <summary>Water line that runs: blue, drop.</summary>
        Water = 4,
        /// <summary>Material without a taker (a linked source holds what nothing takes, a load without target): violet, question mark.</summary>
        NoTaker = 5,
        /// <summary>Not working: no mast yet, no target and empty, target switched off: grey, ring.</summary>
        Off = 6
    }

    /// <summary>What the scene knows about one chain; <see cref="LogisticsStats.Judge"/> turns it into a <see cref="LineState"/>.</summary>
    public struct LineFacts
    {
        public int Id;
        public int Masts;
        public bool Water, HasTarget, ToPort, Connected, Broken, TargetFull, TargetStopped, SourceRefused;
        /// <summary>Measured and possible throughput (m³ per minute).</summary>
        public float Rate, Capacity;
        /// <summary>Volume in the hopper and on the beams (cm³).</summary>
        public long Load;
    }

    /// <summary>Something the player has to look at (the overview's problem list).</summary>
    public enum ProblemKind : byte { LineBroken, LineBacklog, LineNoTaker, RobotFull, StoreFull }

    public struct LogisticsProblem
    {
        public ProblemKind Kind;
        /// <summary>Chain id, building id or robot id.</summary>
        public int Id;
        /// <summary>Robot fleet (robots only).</summary>
        public int Fleet;
    }

    /// <summary>A connected group of chains: joined at junction masts, through a building one ends at and another draws from, or a shared source.</summary>
    public struct NetworkSummary
    {
        /// <summary>Smallest chain id: stable while the network keeps that chain.</summary>
        public int Id;
        public int Lines;
        /// <summary>Index of the first chain of the group with a name the player gave, -1 = none.</summary>
        public int Named;
        public LineState Worst;
        /// <summary>Throughput into the elevator ports (m³ per minute).</summary>
        public float Delivered;
        /// <summary>Highest share of a chain's tier in use (0..1).</summary>
        public float Load;
        public int Problems;
    }

    /// <summary>Totals of the footer line (m³ per minute, m³ and share).</summary>
    public struct LogisticsTotals
    {
        public float Mined, Transport, Orbit;
        public long InTransit;
        public float StoreFill;
    }

    /// <summary>
    /// Pure core of the logistics mode and the overview (ENTSCHEIDUNGEN.md #301): judges every chain, groups chains into
    /// networks (union by index), sums them and lists what needs the player. The scene fills it once a second
    /// (<see cref="Begin"/>, <see cref="Set"/>, <see cref="Join"/>, <see cref="Finish"/>). Arrays grow, they are never
    /// rebuilt per refresh. Guests do not simulate: the host's states, rates and totals reach them as text
    /// (<see cref="Format"/>, <see cref="Apply"/>) and replace what the guest worked out itself.
    /// </summary>
    public sealed class LogisticsStats
    {
        /// <summary>A chain that uses this share of its tier counts as busy.</summary>
        public const float BusyShare = .9f;
        /// <summary>Most entries of the problem list.</summary>
        public const int MaxProblems = 64;
        private const string FormatTag = "L1";

        private LineFacts[] facts = new LineFacts[16];
        private LineState[] states = new LineState[16];
        private int[] parent = new int[16];
        private int[] group = new int[16];
        private bool[] named = new bool[16];
        private readonly List<NetworkSummary> networks = new List<NetworkSummary>();
        private readonly List<LogisticsProblem> problems = new List<LogisticsProblem>(MaxProblems);
        private readonly Dictionary<int, int> byId = new Dictionary<int, int>();
        private readonly StringBuilder text = new StringBuilder(256);
        private readonly LogisticsProblem[] kept = new LogisticsProblem[MaxProblems];

        public int Count { get; private set; }
        public LogisticsTotals Totals;
        public IReadOnlyList<NetworkSummary> Networks => networks;
        public IReadOnlyList<LogisticsProblem> Problems => problems;
        /// <summary>Count of entries that did not fit into the problem list.</summary>
        public int MoreProblems { get; private set; }
        /// <summary>Raised by every <see cref="Finish"/> and <see cref="Apply"/>.</summary>
        public int Revision { get; private set; }

        public ref readonly LineFacts Facts(int index) => ref facts[index];
        public LineState State(int index) => states[index];
        /// <summary>Index into <see cref="Networks"/> of a chain.</summary>
        public int NetworkOf(int index) => group[index];
        /// <summary>Index of a chain id, -1 = unknown.</summary>
        public int IndexOf(int id) => byId.TryGetValue(id, out int index) ? index : -1;

        /// <summary>Order of severity: the worst state of a network is the one with the highest number.</summary>
        public static int Severity(LineState state) => state switch
        {
            LineState.Off => 0, LineState.Normal => 1, LineState.Water => 2, LineState.Busy => 3, LineState.Backlog => 4,
            LineState.NoTaker => 5, LineState.Broken => 6, _ => 0
        };

        /// <summary>The state of a chain: the first thing that is wrong, from the target back to the sources.</summary>
        public static LineState Judge(in LineFacts f)
        {
            if (f.Masts == 0) return f.Load > 0 && !f.HasTarget ? LineState.NoTaker : LineState.Off;
            if (!f.HasTarget) return f.Load > 0 ? LineState.NoTaker : LineState.Off;
            if (f.TargetStopped) return LineState.Off;
            if (f.Broken || !f.Connected) return LineState.Broken;
            if (f.SourceRefused) return LineState.NoTaker;
            if (f.TargetFull) return LineState.Backlog;
            if (f.Capacity > 0 && f.Rate >= BusyShare * f.Capacity) return LineState.Busy;
            return f.Water ? LineState.Water : LineState.Normal;
        }

        /// <summary>Colour of a state (plan 7.5): green, yellow, orange, red, blue, violet, grey.</summary>
        public static Color Colour(LineState state) => state switch
        {
            LineState.Normal => new Color(.36f, .9f, .45f), LineState.Busy => new Color(1f, .86f, .25f),
            LineState.Backlog => new Color(1f, .55f, .15f), LineState.Broken => new Color(1f, .27f, .25f),
            LineState.Water => new Color(.2f, .62f, .98f), LineState.NoTaker => new Color(.72f, .4f, 1f),
            _ => new Color(.5f, .54f, .6f)
        };

        public static bool IsProblem(LineState state) => state == LineState.Broken || state == LineState.Backlog || state == LineState.NoTaker;

        /// <summary>Starts a refresh for <paramref name="lines"/> chains.</summary>
        public void Begin(int lines)
        {
            if (facts.Length < lines)
            {
                int size = Math.Max(lines, facts.Length * 2);
                Array.Resize(ref facts, size);
                Array.Resize(ref states, size);
                Array.Resize(ref parent, size);
                Array.Resize(ref group, size);
                Array.Resize(ref named, size);
            }
            Count = lines;
            byId.Clear();
            for (int i = 0; i < lines; i++) parent[i] = i;
            problems.Clear();
            MoreProblems = 0;
            Totals = default;
        }

        /// <summary>The facts of chain <paramref name="index"/>; <paramref name="hasName"/>: the player named it.</summary>
        public void Set(int index, in LineFacts f, bool hasName = false)
        {
            facts[index] = f;
            states[index] = Judge(f);
            named[index] = hasName;
            byId[f.Id] = index;
        }

        /// <summary>Chains <paramref name="a"/> and <paramref name="b"/> belong to one network.</summary>
        public void Join(int a, int b)
        {
            if ((uint)a >= (uint)Count || (uint)b >= (uint)Count) return;
            a = Root(a);
            b = Root(b);
            if (a == b) return;
            // The smaller index is the root: the network id stays the smallest chain id when chains are listed by id.
            if (a < b) parent[b] = a;
            else parent[a] = b;
        }

        private int Root(int i)
        {
            while (parent[i] != i) i = parent[i] = parent[parent[i]];
            return i;
        }

        /// <summary>Adds a problem of a building or robot (chains are listed by <see cref="Finish"/>).</summary>
        public void AddProblem(ProblemKind kind, int id, int fleet = 0)
        {
            if (problems.Count >= MaxProblems) { MoreProblems++; return; }
            problems.Add(new LogisticsProblem { Kind = kind, Id = id, Fleet = fleet });
        }

        /// <summary>Groups the chains, sums the networks and puts the chain problems in front of the list.</summary>
        public void Finish()
        {
            networks.Clear();
            for (int i = 0; i < Count; i++) group[i] = -1;
            for (int i = 0; i < Count; i++)
            {
                int root = Root(i);
                if (group[root] < 0)
                {
                    group[root] = networks.Count;
                    networks.Add(new NetworkSummary { Id = facts[root].Id, Named = -1, Worst = LineState.Off });
                }
                group[i] = group[root];
            }
            int chainProblems = 0;
            for (int i = 0; i < Count; i++)
            {
                var summary = networks[group[i]];
                summary.Lines++;
                summary.Id = Math.Min(summary.Id, facts[i].Id);
                if (summary.Named < 0 && named[i]) summary.Named = i;
                if (Severity(states[i]) > Severity(summary.Worst)) summary.Worst = states[i];
                if (facts[i].ToPort && states[i] != LineState.Broken) summary.Delivered += facts[i].Rate;
                if (facts[i].Capacity > 0) summary.Load = Math.Max(summary.Load, Math.Min(1, facts[i].Rate / facts[i].Capacity));
                if (IsProblem(states[i])) summary.Problems++;
                networks[group[i]] = summary;
                if (facts[i].ToPort) Totals.Transport += facts[i].Rate;
                Totals.InTransit += facts[i].Load;
                if (!IsProblem(states[i])) continue;
                var problem = new LogisticsProblem { Kind = Kind(states[i]), Id = facts[i].Id };
                if (problems.Count < MaxProblems) problems.Insert(chainProblems++, problem);
                else MoreProblems++;
            }
            Revision++;
        }

        private static ProblemKind Kind(LineState state) =>
            state == LineState.Broken ? ProblemKind.LineBroken : state == LineState.Backlog ? ProblemKind.LineBacklog : ProblemKind.LineNoTaker;

        // ------------------------------------------------------------------ guests

        /// <summary>
        /// Host: states, rates and totals as text for guests ("L1|mined|transport|orbit|transit|fill|id:state:rate…", rates in
        /// tenths of m³ per minute). About 12 characters per chain.
        /// </summary>
        public string Format()
        {
            var inv = CultureInfo.InvariantCulture;
            text.Clear();
            text.Append(FormatTag).Append('|').Append(Tenths(Totals.Mined)).Append('|').Append(Tenths(Totals.Transport)).Append('|')
                .Append(Tenths(Totals.Orbit)).Append('|').Append((Totals.InTransit / HarvestInventory.CubicMetre).ToString(inv)).Append('|')
                .Append(Whole(Totals.StoreFill * 1000)).Append('|');
            for (int i = 0; i < Count; i++)
            {
                if (i > 0) text.Append(';');
                text.Append(facts[i].Id.ToString(inv)).Append(':').Append(((int)states[i]).ToString(inv)).Append(':').Append(Tenths(facts[i].Rate));
            }
            return text.ToString();
        }

        private static string Tenths(float value) => Whole(value * 10);
        private static string Whole(float value) => ((int)Math.Round(Math.Max(0, Math.Min(int.MaxValue / 2f, value)))).ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Guest: takes the host's states, rates and totals for every chain it knows (after its own <see cref="Finish"/>) and
        /// sums the networks again. Unknown chains and broken text are skipped; false when the text is no statistic.
        /// </summary>
        public bool Apply(string host)
        {
            if (string.IsNullOrEmpty(host) || host.Length > 1 << 20) return false;
            var parts = host.Split('|');
            if (parts.Length != 7 || parts[0] != FormatTag) return false;
            var inv = CultureInfo.InvariantCulture;
            if (!int.TryParse(parts[1], NumberStyles.Integer, inv, out int mined) || !int.TryParse(parts[2], NumberStyles.Integer, inv, out int transport) ||
                !int.TryParse(parts[3], NumberStyles.Integer, inv, out int orbit) || !long.TryParse(parts[4], NumberStyles.Integer, inv, out long transit) ||
                !int.TryParse(parts[5], NumberStyles.Integer, inv, out int fill))
                return false;
            if (parts[6].Length > 0)
                foreach (string entry in parts[6].Split(';'))
                {
                    var fields = entry.Split(':');
                    if (fields.Length != 3 || !int.TryParse(fields[0], NumberStyles.Integer, inv, out int id) ||
                        !int.TryParse(fields[1], NumberStyles.Integer, inv, out int state) || !int.TryParse(fields[2], NumberStyles.Integer, inv, out int rate))
                        continue;
                    int index = IndexOf(id);
                    if (index < 0 || state < 0 || state > (int)LineState.Off) continue;
                    states[index] = (LineState)state;
                    facts[index].Rate = rate / 10f;
                }
            // Device problems were added after the chain problems; keep them behind the host's chain problems.
            int devices = 0;
            for (int i = 0; i < problems.Count; i++)
                if (problems[i].Kind == ProblemKind.RobotFull || problems[i].Kind == ProblemKind.StoreFull) kept[devices++ % kept.Length] = problems[i];
            problems.Clear();
            MoreProblems = 0;
            Finish();
            for (int i = 0; i < Math.Min(devices, kept.Length); i++) AddProblem(kept[i].Kind, kept[i].Id, kept[i].Fleet);
            Totals = new LogisticsTotals
            {
                Mined = mined / 10f, Transport = transport / 10f, Orbit = orbit / 10f, InTransit = transit * HarvestInventory.CubicMetre,
                StoreFill = fill / 1000f
            };
            return true;
        }
    }
}
