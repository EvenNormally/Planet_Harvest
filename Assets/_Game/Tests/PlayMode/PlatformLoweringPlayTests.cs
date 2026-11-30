using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>Paket 4: the platform sinks onto the mined ground and everything keeps working.</summary>
    public class PlatformLoweringPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>Mines every unprotected cell under the platform (and a ring around it) down to a depth below the origin.</summary>
        private static int DigUnder(EarthMining miner, float depth)
        {
            var elevator = miner.Elevator;
            var planet = miner.Planet;
            var root = elevator.transform;
            float radius = elevator.PlatformRadius + 1.5f;
            Vector3 low = planet.transform.InverseTransformPoint(root.position) - Vector3.one * (radius + depth + 2);
            Vector3 high = low + Vector3.one * 2 * (radius + depth + 2);
            var pack = new HarvestInventory(400000 * Unit);
            int mined = 0;
            using (planet.Batch())
            {
                for (int x = Mathf.FloorToInt(low.x); x <= high.x; x++)
                for (int y = Mathf.FloorToInt(low.y); y <= high.y; y++)
                for (int z = Mathf.FloorToInt(low.z); z <= high.z; z++)
                {
                    var cell = new Vector3Int(x, y, z);
                    Vector3 local = root.InverseTransformPoint(planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f));
                    if (local.y > elevator.Rig.SlabBottom || local.y < -depth) continue;
                    if (new Vector2(local.x, local.z).magnitude > radius) continue;
                    if (miner.IsFoundation(cell) || !planet.Data.IsSolid(cell)) continue;
                    if (planet.TryMine(pack, cell, out _)) mined++;
                }
            }
            // The test digs with an infinite backpack: hand the dug material to the elevator so the save balance holds.
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (pack.AmountOf((MaterialId)m) > 0 && elevator.Freight.Program.Contains((MaterialId)m))
                    elevator.Freight.DeliverDirect((MaterialId)m, pack.AmountOf((MaterialId)m));
            return mined;
        }

        private static IEnumerator WaitForSink(EarthMining miner, float minimumDrop, Rigidbody body, float deckHeight, float timeout = 30)
        {
            var elevator = miner.Elevator;
            float deadline = Time.time + timeout;
            bool sank = false;
            while (Time.time < deadline)
            {
                if (elevator.Platform != EarthElevator.PlatformState.Standing) sank = true;
                // The player on the deck rides along: never below the walking surface.
                Vector3 local = elevator.transform.InverseTransformPoint(body.position);
                Assert.Greater(local.y, deckHeight - .3f, $"Player fell through the deck at drop {elevator.PlatformDrop:F2}");
                if (sank && elevator.Platform == EarthElevator.PlatformState.Standing) break;
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(sank, "The platform started to sink");
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform, "and stands again");
            Assert.GreaterOrEqual(elevator.PlatformDrop, minimumDrop);
        }

        [UnityTest]
        public IEnumerator PlatformSinksInStagesCarriesThePlayerAndKeepsWorking()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var freight = elevator.Freight;
            var body = miner.GetComponent<Rigidbody>();
            Vector3 startPose = elevator.transform.position;
            Vector3 up = elevator.transform.up;
            // Player stands on the inner walkway.
            Vector3 deck = elevator.transform.TransformPoint(Vector3.forward * (rig.TowerFoot + 2.5f) + Vector3.up * (rig.DeckHeight + 1.15f));
            body.position = deck;
            body.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(EarthElevator.PlatformState.Standing, elevator.Platform);
            Assert.AreEqual(0, elevator.PlatformDrop);
            int planetBefore = miner.Planet.Data.SolidCount;

            // Stage 1: ground 4 m below the origin.
            Assert.Greater(DigUnder(miner, 4), 1000);
            yield return WaitForSink(miner, 3, body, rig.DeckHeight);
            float first = elevator.PlatformDrop;
            Assert.AreEqual(first, Vector3.Dot(startPose - elevator.transform.position, up), .05f, "Moved along its own up axis");
            Assert.Greater(elevator.AnchorDelivered, 0, "The pillar top went into orbit");

            // Stage 2: deeper.
            Assert.Greater(DigUnder(miner, first + 5), 1000);
            yield return WaitForSink(miner, first + 3, body, rig.DeckHeight);

            // Everything still works: the cabin ships, containers take material, ports moved with the deck.
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 3);
            Assert.AreEqual(3 * Unit, freight.Load(miner.Inventory, MaterialId.Stone));
            Assert.IsTrue(freight.Ship(MaterialId.Stone));
            Assert.AreEqual(MaterialId.Stone, freight.Flying, "The cabin leaves again");
            var port = rig.PortOf(1);
            Assert.AreEqual(rig.DeckHeight + 2.2f, elevator.transform.InverseTransformPoint(port.Root.position).y, .05f);
            foreach (var ramp in rig.Ramps) Assert.IsNotNull(ramp.Foot);
            Assert.Less(miner.Planet.Data.SolidCount, planetBefore);

            // Save in the deep position, change nothing, load: same depth, full material balance.
            yield return new WaitForSeconds(EarthFreight.LegSeconds * 2 + .5f);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                float depth = elevator.PlatformDrop;
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                var saved = Core.ExpeditionSnapshot.Read(path);
                Assert.AreEqual(depth, saved.platformDrop, .01f);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(depth, elevator.PlatformDrop, .01f);
                Assert.AreEqual(depth, Vector3.Dot(startPose - elevator.transform.position, up), .05f);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
