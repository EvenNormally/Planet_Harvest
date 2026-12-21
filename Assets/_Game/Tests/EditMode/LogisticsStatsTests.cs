using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Tests
{
    /// <summary>Logistics mode and overview (ENTSCHEIDUNGEN.md #301): chain states, networks, sums, problems, guest text.</summary>
    public sealed class LogisticsStatsTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static LineFacts Running(int id, float rate = 100, float capacity = 480, bool port = true) => new LineFacts
        {
            Id = id, Masts = 3, HasTarget = true, ToPort = port, Connected = true, Rate = rate, Capacity = capacity, Load = 10 * Unit
        };

        [Test]
        public void EveryStateHasItsCause()
        {
            Assert.AreEqual(LineState.Normal, LogisticsStats.Judge(Running(1)));
            Assert.AreEqual(LineState.Busy, LogisticsStats.Judge(Running(1, 440)), "90 % of the tier is busy");
            Assert.AreEqual(LineState.Normal, LogisticsStats.Judge(Running(1, 420)));
            var water = Running(1);
            water.Water = true;
            Assert.AreEqual(LineState.Water, LogisticsStats.Judge(water));
            var full = Running(1);
            full.TargetFull = true;
            Assert.AreEqual(LineState.Backlog, LogisticsStats.Judge(full));
            var broken = Running(1);
            broken.Broken = true;
            Assert.AreEqual(LineState.Broken, LogisticsStats.Judge(broken));
            var away = Running(1);
            away.Connected = false;
            Assert.AreEqual(LineState.Broken, LogisticsStats.Judge(away), "a target out of reach interrupts");
            var refused = Running(1);
            refused.SourceRefused = true;
            Assert.AreEqual(LineState.NoTaker, LogisticsStats.Judge(refused));
            var stopped = Running(1);
            stopped.TargetStopped = true;
            stopped.Broken = true;
            Assert.AreEqual(LineState.Off, LogisticsStats.Judge(stopped), "a switched-off target is a choice, not a fault");
            var open = Running(1);
            open.HasTarget = false;
            Assert.AreEqual(LineState.NoTaker, LogisticsStats.Judge(open), "load without a target has no taker");
            open.Load = 0;
            Assert.AreEqual(LineState.Off, LogisticsStats.Judge(open));
            Assert.AreEqual(LineState.Off, LogisticsStats.Judge(new LineFacts { Id = 1 }), "a hopper without masts");
        }

        [Test]
        public void ChainsJoinIntoNetworksAndSum()
        {
            var stats = new LogisticsStats();
            stats.Begin(5);
            stats.Set(0, Running(7, 100, 480, false));
            stats.Set(1, Running(3, 200));
            var full = Running(9, 50);
            full.TargetFull = true;
            stats.Set(2, full, true);
            stats.Set(3, Running(4, 120, 120));
            var water = Running(12, 600, 2400);
            water.Water = true;
            stats.Set(4, water);
            stats.Join(0, 1);
            stats.Join(2, 1);
            stats.Join(3, 3);
            stats.Finish();

            Assert.AreEqual(3, stats.Networks.Count);
            var first = stats.Networks[stats.NetworkOf(0)];
            Assert.AreEqual(3, first.Id, "the network is named after its smallest chain id");
            Assert.AreEqual(3, first.Lines);
            Assert.AreEqual(LineState.Backlog, first.Worst);
            Assert.AreEqual(250, first.Delivered, .01f, "only chains into a port deliver");
            Assert.AreEqual(1, first.Problems);
            Assert.AreEqual(2, first.Named, "the named chain gives the network its name");
            Assert.AreEqual(stats.NetworkOf(0), stats.NetworkOf(2));
            Assert.AreNotEqual(stats.NetworkOf(0), stats.NetworkOf(3));
            Assert.AreEqual(LineState.Busy, stats.Networks[stats.NetworkOf(3)].Worst);
            Assert.AreEqual(1f, stats.Networks[stats.NetworkOf(3)].Load, .001f);
            Assert.AreEqual(970, stats.Totals.Transport, .01f);
            Assert.AreEqual(50 * Unit, stats.Totals.InTransit);
            Assert.AreEqual(1, stats.Problems.Count);
            Assert.AreEqual(ProblemKind.LineBacklog, stats.Problems[0].Kind);
            Assert.AreEqual(9, stats.Problems[0].Id);
            Assert.AreEqual(2, stats.IndexOf(9));
            Assert.AreEqual(-1, stats.IndexOf(99));
        }

        [Test]
        public void ChainProblemsComeBeforeDeviceProblemsAndTheListIsBounded()
        {
            var stats = new LogisticsStats();
            stats.Begin(1);
            var broken = Running(5);
            broken.Broken = true;
            stats.Set(0, broken);
            stats.AddProblem(ProblemKind.StoreFull, 40);
            stats.AddProblem(ProblemKind.RobotFull, 2, 1);
            stats.Finish();
            Assert.AreEqual(ProblemKind.LineBroken, stats.Problems[0].Kind);
            Assert.AreEqual(ProblemKind.StoreFull, stats.Problems[1].Kind);
            Assert.AreEqual(1, stats.Problems[2].Fleet);

            stats.Begin(0);
            for (int i = 0; i < LogisticsStats.MaxProblems + 5; i++) stats.AddProblem(ProblemKind.StoreFull, i + 1);
            stats.Finish();
            Assert.AreEqual(LogisticsStats.MaxProblems, stats.Problems.Count);
            Assert.AreEqual(5, stats.MoreProblems);
        }

        [Test]
        public void RefreshesReuseTheirArrays()
        {
            var stats = new LogisticsStats();
            stats.Begin(40);
            for (int i = 0; i < 40; i++) stats.Set(i, Running(i + 1));
            stats.Finish();
            Assert.AreEqual(40, stats.Networks.Count);
            stats.Begin(2);
            stats.Set(0, Running(1));
            stats.Set(1, Running(2));
            stats.Join(0, 1);
            stats.Finish();
            Assert.AreEqual(1, stats.Networks.Count);
            Assert.AreEqual(2, stats.Networks[0].Lines);
            Assert.AreEqual(-1, stats.IndexOf(30), "ids of the last refresh are forgotten");
        }

        [Test]
        public void TheGuestTakesTheHostsStatesRatesAndTotals()
        {
            var host = new LogisticsStats();
            host.Begin(2);
            var full = Running(4, 333.3f);
            full.TargetFull = true;
            host.Set(0, full);
            host.Set(1, Running(8, 12.5f));
            host.Finish();
            host.Totals.Mined = 1234.5f;
            host.Totals.Orbit = 600;
            host.Totals.StoreFill = .615f;
            string text = host.Format();

            // The guest's replica measures nothing: every chain looks complete and still.
            var guest = new LogisticsStats();
            guest.Begin(3);
            guest.Set(0, Running(8, 0));
            guest.Set(1, Running(4, 0));
            guest.Set(2, Running(15, 0));
            guest.AddProblem(ProblemKind.StoreFull, 77);
            guest.Finish();
            Assert.IsTrue(guest.Apply(text));
            Assert.AreEqual(LineState.Backlog, guest.State(1));
            Assert.AreEqual(333.3f, guest.Facts(1).Rate, .05f);
            Assert.AreEqual(12.5f, guest.Facts(0).Rate, .05f);
            Assert.AreEqual(LineState.Normal, guest.State(2), "a chain the host did not name keeps the guest's view");
            Assert.AreEqual(1234.5f, guest.Totals.Mined, .05f);
            Assert.AreEqual(345.8f, guest.Totals.Transport, .05f);
            Assert.AreEqual(600, guest.Totals.Orbit, .05f);
            Assert.AreEqual(20 * Unit, guest.Totals.InTransit);
            Assert.AreEqual(.615f, guest.Totals.StoreFill, .001f);
            Assert.AreEqual(ProblemKind.LineBacklog, guest.Problems[0].Kind);
            Assert.AreEqual(ProblemKind.StoreFull, guest.Problems[1].Kind, "the guest keeps its device problems behind the chains");
            Assert.AreEqual(1, guest.Networks[guest.NetworkOf(1)].Problems);

            Assert.IsFalse(guest.Apply(null));
            Assert.IsFalse(guest.Apply("L0|1|2|3|4|5|"));
            Assert.IsFalse(guest.Apply("L1|x|2|3|4|5|"));
            Assert.IsTrue(guest.Apply("L1|1|2|3|4|5|4:9:10;bad;4:2"), "broken entries are skipped");
            Assert.AreEqual(LineState.Backlog, guest.State(1), "an unknown state number is skipped");
        }

        [Test]
        public void EveryStateHasItsOwnColourAndSeverity()
        {
            var seen = new System.Collections.Generic.HashSet<UnityEngine.Color>();
            var ranks = new System.Collections.Generic.HashSet<int>();
            for (int s = 0; s <= (int)LineState.Off; s++)
            {
                Assert.IsTrue(seen.Add(LogisticsStats.Colour((LineState)s)), ((LineState)s).ToString());
                Assert.IsTrue(ranks.Add(LogisticsStats.Severity((LineState)s)), ((LineState)s).ToString());
            }
            Assert.Greater(LogisticsStats.Severity(LineState.Broken), LogisticsStats.Severity(LineState.Backlog));
            Assert.Greater(LogisticsStats.Severity(LineState.Backlog), LogisticsStats.Severity(LineState.Normal));
        }
    }
}
