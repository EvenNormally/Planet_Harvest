using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Beam network in co-op: guests name chains by their stable id, also after other chains came and went.</summary>
    public class NetworkCoopPlayTests
    {
        private const int Port = 24797;

        [TearDown]
        public void End() => TestWorldDriver.End();

        private static IEnumerator Until(GuestProbe guest, System.Func<bool> condition, string what)
        {
            for (float end = Time.realtimeSinceStartup + 15; !condition() && Time.realtimeSinceStartup < end;)
            {
                guest.Tick();
                yield return null;
            }
            Assert.IsTrue(condition(), what + " (" + guest.Notice + ")");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator NetAGuestReachesItsChainByIdAfterAnotherOneIsGone()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var beams = game.Miner.Beams;
            var director = TestWorldDriver.Director;
            var planet = game.Miner.Planet.transform;
            var first = beams.Lines[0];
            var line = beams.Lines.Last(l => l.MastCount > 0 && l.Tier(1) < BeamTiers.MkIII);
            Assert.AreNotSame(first, line, "precondition");
            CollectionAssert.AllItemsAreUnique(beams.Lines.Select(l => l.Id).ToArray());

            game.Miner.Crew.Host(Port);
            Assert.IsTrue(game.Miner.Crew.Hosting);
            using (var guest = new GuestProbe(game.Miner.Planet, "netz-probe"))
            {
                guest.Join(Port);
                yield return Until(guest, () => guest.Ready, "the guest has the world");

                void Upgrade(int id, int nodes)
                {
                    Vector3 foot = planet.TransformPoint(line.NodeLocal(1)), up = (foot - planet.position).normalized;
                    guest.SendBeamNode("beam_upgrade", id, 1, nodes, -1, foot, up);
                }

                // The host removes the first chain: every index moves, the ids stay.
                int gone = first.Id, id = line.Id, tier = line.Tier(1);
                var bin = new HarvestInventory(long.MaxValue / 8);
                for (int node = first.MastCount; node >= 0; node--)
                    Assert.IsTrue(beams.TryRemoveNode(first, node, game.Miner.Elevator.Freight, bin, out string reason), reason);
                director.Ledger.Discard(bin);
                Assert.IsNull(beams.FindLine(gone));
                var others = beams.Lines.Where(l => l != line && l.MastCount > 0).Select(l => l.Tier(1)).ToArray();
                Upgrade(id, line.NodeCount);
                yield return Until(guest, () => line.Tier(1) == tier + 1, "the named chain is upgraded");
                CollectionAssert.AreEqual(others, beams.Lines.Where(l => l != line && l.MastCount > 0).Select(l => l.Tier(1)).ToArray(), "no other chain");

                // A chain that is gone or changed meanwhile is refused.
                Upgrade(gone, first.NodeCount);
                yield return Until(guest, () => guest.Notice == "place.gridChanged", "the removed chain is refused");
                Assert.AreEqual(tier + 1, line.Tier(1));
            }
            game.Miner.Crew.StopSession();

            // A guest keeps the chain objects by id, whatever happens to the others.
            var state = JsonUtility.FromJson<BeamNetworkSnapshot>(JsonUtility.ToJson(beams.Capture()));
            state.lines = state.lines.Skip(1).ToArray();
            state.active = -1;
            var kept = beams.Lines.Skip(1).ToArray();
            beams.Replica = true;
            try { beams.Restore(state); }
            finally { beams.Replica = false; }
            CollectionAssert.AreEqual(kept, beams.Lines, "the same objects");
            Assert.AreEqual(state.nextLine, beams.Capture().nextLine);
        }
    }
}
