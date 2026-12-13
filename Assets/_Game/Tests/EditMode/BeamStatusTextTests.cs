using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// HUD status lines of chains and robots (plan 5.3, 6.3, 8): status data → localization key and arguments
    /// (<see cref="MachineStatusText"/>), guest view, the renamed precision robot and the new placement reasons.
    /// </summary>
    public class BeamStatusTextTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private GameLanguage previous;

        [SetUp] public void German() { previous = Localization.Language; Localization.Language = GameLanguage.German; }
        [TearDown] public void Restore() => Localization.Language = previous;

        /// <summary>A connected stone chain with two masts that delivers 120 m³/min.</summary>
        private static BeamLineStatus Running(BeamBottleneck limit, int node = -1, int tier = -1) => new BeamLineStatus
        {
            Masts = 2, Port = 2, Material = MaterialId.Stone, Connected = true, CubicMetresPerMinute = 120,
            Bottleneck = limit, BottleneckNode = node, BottleneckTier = tier, BreakNode = -1
        };

        [Test]
        public void PlanExampleNamesTargetRateBottleneckAndBacklog()
        {
            var status = Running(BeamBottleneck.Section, 1, BeamTiers.MkI);
            status.Backlog = 136 * Unit;
            Assert.AreEqual("chain.limitSection", MachineStatusText.LimitKey(status, false, out var node, out var tier, out _));
            Assert.AreEqual("Mast 1", node);
            Assert.AreEqual("I", tier);
            Assert.AreEqual($"Kette {MaterialId.Stone.Name()} · 120 m³/min · Engpass Mast 1 (Mk I) · Rückstau 136 m³",
                MachineStatusText.ChainLine(status, false));
        }

        [Test]
        public void HopperIsNamedAsTheBottleneckNode()
        {
            var status = Running(BeamBottleneck.Section, 0, BeamTiers.MkII);
            Assert.AreEqual("chain.limitSection", MachineStatusText.LimitKey(status, false, out var node, out var tier, out _));
            Assert.AreEqual("Trichter", node);
            Assert.AreEqual("II", tier);
        }

        [Test]
        public void FullTargetAndMissingInflowAreNamed()
        {
            var full = Running(BeamBottleneck.Target, 2, 0);
            full.Backlog = 20 * Unit;
            Assert.AreEqual("chain.limitTarget", MachineStatusText.LimitKey(full, false, out _, out _, out _));
            StringAssert.EndsWith("Ziel voll · Rückstau 20 m³", MachineStatusText.ChainLine(full, false));
            var idle = Running(BeamBottleneck.NoInflow, 0, 0);
            idle.CubicMetresPerMinute = 0;
            Assert.AreEqual("chain.limitNoInflow", MachineStatusText.LimitKey(idle, false, out _, out _, out _));
            Assert.AreEqual($"Kette {MaterialId.Stone.Name()} · 0 m³/min · kein Zufluss", MachineStatusText.ChainLine(idle, false));
        }

        [Test]
        public void BreakBetweenMastsNamesSenderDistanceAndReach()
        {
            var status = Running(BeamBottleneck.Interrupted, 3, 0);
            status.Masts = 5;
            status.BreakNode = 3;
            status.BreakDistance = 11.2f;
            status.BreakRange = 8;
            Assert.AreEqual("chain.limitBreak", MachineStatusText.LimitKey(status, false, out var node, out var distance, out var range));
            Assert.AreEqual("Mast 3", node);
            Assert.AreEqual(11.2f, (float)distance, 1e-4f);
            Assert.AreEqual(8f, (float)range, 1e-4f);
            string line = MachineStatusText.ChainLine(status, false);
            StringAssert.Contains("unterbrochen bei Mast 3 (", line);
            StringAssert.Contains(" m > 8 m)", line);
        }

        [Test]
        public void BrokenHandOverNamesThePortOrAnOfflineTarget()
        {
            var port = Running(BeamBottleneck.Interrupted, 2, 0);
            port.BreakNode = 2;
            port.BreakDistance = 13.4f;
            port.BreakRange = 10;
            Assert.AreEqual("chain.limitPortRange", MachineStatusText.LimitKey(port, false, out var material, out _, out _));
            Assert.AreEqual(MaterialId.Stone.Name(), material);
            StringAssert.Contains($"Port {MaterialId.Stone.Name()} außer Reichweite", MachineStatusText.ChainLine(port, false));

            var endpoint = Running(BeamBottleneck.Interrupted, 2, 0);
            endpoint.Port = 0;
            endpoint.Material = MaterialId.None;
            endpoint.Endpoint = 4;
            endpoint.BreakNode = 2;
            endpoint.BreakDistance = float.PositiveInfinity;
            Assert.AreEqual("beam.endpointOffline", MachineStatusText.LimitKey(endpoint, false, out _, out _, out _));
            endpoint.BreakDistance = 14;
            endpoint.BreakRange = 10;
            Assert.AreEqual("chain.limitTargetRange", MachineStatusText.LimitKey(endpoint, false, out _, out _, out _));
            StringAssert.StartsWith("Kette zu Ziel 4", MachineStatusText.ChainLine(endpoint, false));
        }

        [Test]
        public void ChainWithoutTargetShowsNoRateButItsBacklog()
        {
            var status = new BeamLineStatus
            {
                Masts = 2, Bottleneck = BeamBottleneck.NoTarget, BottleneckNode = 2, BottleneckTier = 0, BreakNode = -1,
                Backlog = 5 * Unit + Unit / 2
            };
            Assert.IsFalse(MachineStatusText.ShowsRate(status, false));
            Assert.AreEqual("Kette im Bau · kein Ziel · Rückstau 5 m³", MachineStatusText.ChainLine(status, false));
            status.Backlog = Unit - 1;
            Assert.AreEqual("Kette im Bau · kein Ziel", MachineStatusText.ChainLine(status, false), "Below 1 m³ no backlog");
        }

        [Test]
        public void GuestShowsOnlyWhatTheReplicatedStateCarries()
        {
            // A guest's chain never steps: no throughput, no bottleneck section, no "no inflow".
            var section = Running(BeamBottleneck.Section, 1, 0);
            section.Backlog = 30 * Unit;
            Assert.IsNull(MachineStatusText.LimitKey(section, true, out _, out _, out _));
            Assert.IsFalse(MachineStatusText.ShowsRate(section, true));
            Assert.AreEqual($"Kette {MaterialId.Stone.Name()}", MachineStatusText.ChainLine(section, true));
            Assert.IsNull(MachineStatusText.LimitKey(Running(BeamBottleneck.NoInflow, 0, 0), true, out _, out _, out _));
            // Interruptions (replicated geometry) and a refusing target (replicated flag) stay visible.
            var full = Running(BeamBottleneck.Target, 2, 0);
            full.Backlog = 8 * Unit;
            Assert.AreEqual($"Kette {MaterialId.Stone.Name()} · Ziel voll · Rückstau 8 m³", MachineStatusText.ChainLine(full, true));
            var broken = Running(BeamBottleneck.Interrupted, 1, 0);
            broken.BreakNode = 1;
            broken.BreakDistance = 9;
            broken.BreakRange = 8;
            Assert.AreEqual("chain.limitBreak", MachineStatusText.LimitKey(broken, true, out _, out _, out _));
        }

        [Test]
        public void EveryRobotStateHasItsText()
        {
            Assert.AreEqual("robot.stopped", MachineStatusText.RobotKey(RobotStatus.Stopped));
            Assert.AreEqual("robot.working", MachineStatusText.RobotKey(RobotStatus.Working));
            Assert.AreEqual("robot.backlog", MachineStatusText.RobotKey(RobotStatus.Backlog));
            Assert.AreEqual("robot.noTaker", MachineStatusText.RobotKey(RobotStatus.NoTaker));
            Assert.AreEqual("robot.finished", MachineStatusText.RobotKey(RobotStatus.Finished));
            Assert.AreEqual("robot.finishedRest", MachineStatusText.RobotKey(RobotStatus.FinishedWithRest));
            Assert.AreEqual("robot.shared", MachineStatusText.RobotKey(RobotStatus.Shared));
            Assert.AreEqual("robot.atCore", MachineStatusText.RobotKey(RobotStatus.AtCore));
            foreach (RobotStatus status in System.Enum.GetValues(typeof(RobotStatus)))
                Assert.AreNotEqual(MachineStatusText.RobotKey(status), Localization.Text(MachineStatusText.RobotKey(status)), $"{status} has no text");
            StringAssert.Contains(MaterialId.Stone.Name(), MachineStatusText.Robot(RobotStatus.Backlog, MaterialId.Stone, 0, 0), "names what piles up");
            StringAssert.Contains(MaterialId.IronOre.Name(), MachineStatusText.Robot(RobotStatus.NoTaker, MaterialId.IronOre, 0, 0));
            Assert.AreEqual("Fertig · 12 Zellen zu hart (H3)", MachineStatusText.Robot(RobotStatus.FinishedWithRest, MaterialId.None, 12, 3));
            Assert.AreEqual(Localization.Text("robot.backlog"), MachineStatusText.Robot(RobotStatus.Backlog, MaterialId.None, 0, 0));
            Assert.AreEqual("gestoppt", MachineStatusText.Robot(RobotStatus.Stopped, MaterialId.None, 0, 0));
        }

        [Test]
        public void FleetLineCountsRobotsWithoutTakerOnlyWhenThereAreAny()
        {
            string calm = MachineStatusText.Fleet("Großroboter", 3, 2, 1, 0, 40);
            Assert.AreEqual("Großroboter 3: 2 graben, 1 voll · 40 m³ in Kisten", calm);
            // Robots load only into their box (#237): "no taker" now means a box no linked chain draws from.
            Assert.AreEqual(calm + " · 1 mit unverknüpfter Kiste", MachineStatusText.Fleet("Großroboter", 3, 2, 1, 1, 40));
        }

        [Test]
        public void DrillRobotIsCalledPrecisionRobotEverywhere()
        {
            Assert.AreEqual("Präzisionsroboter", Localization.Text("build.robot"));
            foreach (var entry in Localization.All)
            {
                StringAssert.DoesNotContain("Bohrroboter", entry.Value.de, entry.Key);
                StringAssert.DoesNotContain("rill robot", entry.Value.en, entry.Key);
            }
            Localization.Language = GameLanguage.English;
            Assert.AreEqual("Precision robot", Localization.Text("build.robot"));
        }

        [Test]
        public void NewPlacementReasonsExistInBothLanguages()
        {
            foreach (var key in new[] { "place.exitBlocked", "place.areaTaken", "place.noSupport", "place.siteEdge",
                "place.gridChanged", "place.limit", "place.needsDepot", "place.portRange", "place.lockedAfter", "place.credits" })
            {
                bool found = false;
                foreach (var entry in Localization.All)
                    if (entry.Key == key) { found = !string.IsNullOrEmpty(entry.Value.de) && !string.IsNullOrEmpty(entry.Value.en); break; }
                Assert.IsTrue(found, key);
            }
            StringAssert.Contains("4", Localization.Format("place.lockedAfter", 4));
            StringAssert.Contains("(6)", Localization.Format("place.limit", 6));
            StringAssert.Contains("> 10 m)", Localization.Format("place.portRange", 12.5f, 10));
        }
    }
}
