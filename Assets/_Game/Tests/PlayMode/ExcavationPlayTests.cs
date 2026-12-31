using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Excavation sites in the running game: digging a ruin free pays and plays exactly once, a save brings it back awake
    /// without repeating anything, a guest gets animation and list from the host.
    /// </summary>
    public class ExcavationPlayTests
    {
        private const int Port = 24799;

        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        /// <summary>The open sites that stand alone (their dig touches no other one), smallest first.</summary>
        private static List<int> LonelySites(EarthMining miner)
        {
            var digs = miner.Digs;
            float Reach(int id)
            {
                Assert.IsTrue(StructureSpecs.TryGet(digs.ModelOf(id), out var spec));
                return new Vector3(spec.HalfX + 1, spec.Height + 1, spec.HalfZ + 1).magnitude;
            }
            var ids = Enumerable.Range(0, digs.Count).Select(digs.IdAt).ToArray();
            return ids.Where(id => !digs.IsDone(id) &&
                    ids.All(other => other == id || (digs.PlaceOf(other) - digs.PlaceOf(id)).magnitude > Reach(id) + Reach(other)))
                .OrderBy(Reach).ToList();
        }

        private static IEnumerator StandAt(GameDriver game, int site)
        {
            var planet = game.Miner.Planet;
            Vector3 place = game.Miner.Digs.PlaceOf(site), up = place.normalized;
            StructureSpecs.TryGet(game.Miner.Digs.ModelOf(site), out var spec);
            Vector3 aside = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 spot = (place + aside * (spec.HalfX + spec.HalfZ + 6)).normalized;
            spot *= planet.Earth.SurfaceRadius(spot) + 1.3f;
            game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(spot),
                Quaternion.LookRotation(planet.transform.TransformDirection(-aside), planet.transform.TransformDirection(up)));
            yield return new WaitForSeconds(1.2f);
        }

        /// <summary>Mines the whole hull of a site and hands everything to the cannon, so the material balance holds.</summary>
        private static void DigFree(EarthMining miner, int site)
        {
            var digs = miner.Digs;
            var planet = miner.Planet;
            digs.Approach(digs.PlaceOf(site));
            digs.Complete();
            Assert.IsTrue(digs.IsKnown(site));
            Assert.Greater(digs.Volume(site), 0, "the ruin is buried");
            StructureSpecs.TryGet(digs.ModelOf(site), out var spec);
            int reach = Mathf.CeilToInt(new Vector3(spec.HalfX + 1, spec.Height + 1, spec.HalfZ + 1).magnitude);
            var centre = Vector3Int.FloorToInt(digs.PlaceOf(site));
            var pack = new HarvestInventory(long.MaxValue / 8);
            using (planet.Batch())
                for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = centre + new Vector3Int(x, y, z);
                    if (digs.SiteAt((Vector3)cell + Vector3.one * .5f) == site) planet.TryMine(pack, cell, out _);
                }
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (pack.AmountOf((MaterialId)m) > 0) miner.Elevator.Freight.Load(pack, (MaterialId)m);
            Assert.AreEqual(0, pack.Amount, "everything is booked");
        }

        /// <summary>
        /// For the pictures only: digs a pit round the ruin above its ground line (a player digs wider than the hull) and
        /// books the earth like <see cref="DigFree"/>.
        /// </summary>
        private static void DigAPit(EarthMining miner, int site, in StructureSpec spec, float margin)
        {
            var planet = miner.Planet;
            var structure = planet.Earth.Baked.Structures[site];
            float scale = structure.Scale > 0 ? structure.Scale : 1;
            var pack = new HarvestInventory(long.MaxValue / 8);
            var seen = new HashSet<Vector3Int>();
            using (planet.Batch())
                for (float x = -spec.HalfX - margin; x <= spec.HalfX + margin; x += .7f)
                for (float z = -spec.HalfZ - margin; z <= spec.HalfZ + margin; z += .7f)
                for (float y = .4f; y <= spec.Height + 3; y += .7f)
                {
                    var cell = Vector3Int.FloorToInt(structure.Position + structure.Rotation * (new Vector3(x, y, z) * scale));
                    if (seen.Add(cell)) planet.TryMine(pack, cell, out _);
                }
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (pack.AmountOf((MaterialId)m) > 0) miner.Elevator.Freight.Load(pack, (MaterialId)m);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator DiggingARuinFreePaysAndPlaysOnceAlsoAfterALoad()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var digs = miner.Digs;
            Assert.Greater(digs.Count, 0, "the baked world has excavation sites");
            var lonely = LonelySites(miner);
            Assert.IsNotEmpty(lonely, "a ruin that stands alone");
            int site = lonely[0];
            yield return StandAt(game, site);
            var reveal = miner.DigStage.RevealOf(site);
            Assert.IsNotNull(reveal, "the ruin stands in the scene");
            Assert.IsFalse(reveal.IsAwake);

            DigFree(miner, site);
            long credits = miner.Elevator.Freight.Credits, marks = miner.MarkCreditsPaid;
            int reward = miner.DigRewards.ForSite(digs.Volume(site));
            Assert.Greater(reward, 0);
            yield return null;
            yield return null;
            Assert.IsTrue(digs.IsDone(site));
            Assert.AreEqual(1, miner.SitesPaid);
            // The earth of the ruin also passes marks of the planet (EarthMiningMarks); they pay beside the dig.
            Assert.AreEqual(credits + reward + miner.MarkCreditsPaid - marks, miner.Elevator.Freight.Credits);
            Assert.IsTrue(reveal.Playing, "the animation runs");
            yield return new WaitForSeconds(RevealTimeline.Seconds + .5f);
            Assert.IsFalse(reveal.Playing);
            Assert.IsTrue(reveal.IsAwake);
            Assert.AreEqual(1, reveal.Plays);
            Assert.AreEqual(1, miner.SitesPaid);

            string path = Path.Combine(Application.temporaryCachePath, "ph-grabung-test.json");
            try
            {
                miner.Crew.Save(path);
                Assert.IsTrue(File.Exists(path), miner.Crew.Status);
                credits = miner.Elevator.Freight.Credits;
                miner.Crew.Load(path);
                yield return new WaitForSeconds(1);
                Assert.IsTrue(digs.IsDone(site), miner.Crew.Status);
                Assert.AreEqual(credits, miner.Elevator.Freight.Credits, "nothing is paid again");
                Assert.AreEqual(1, miner.SitesPaid);
                reveal = miner.DigStage.RevealOf(site);
                Assert.IsTrue(reveal.IsAwake, "awake at once");
                Assert.IsFalse(reveal.Playing);
                Assert.AreEqual(1, reveal.Plays, "no second animation");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        /// <summary>
        /// One ruin of every family is buried, can be dug free to the threshold and wakes. With the evidence flag it writes a
        /// picture of each before and after.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator ARuinOfEveryFamilyIsBuriedCanBeFreedAndWakes()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var digs = miner.Digs;
            var planet = miner.Planet;
            var ids = Enumerable.Range(0, digs.Count).Select(digs.IdAt).ToArray();
            foreach (string model in new[] { "Harbor_Lighthouse", "Harbor_Workshop", "Lock_Basin", "Lock_ControlTower", "High_Observatory", "High_Temple", "Wild_Shrine", "Wild_SignalTower" })
            {
                int site = ids.Where(id => digs.ModelOf(id) == model && !digs.IsDone(id)).DefaultIfEmpty(-1).First();
                Assert.GreaterOrEqual(site, 0, model + " stands in the world as a site");
                Assert.IsTrue(StructureSpecs.TryGet(model, out var spec));
                yield return StandAt(game, site);
                yield return new WaitForSeconds(2);
                var reveal = miner.DigStage.RevealOf(site);
                Assert.IsNotNull(reveal, model + " stands in the scene");
                Assert.IsFalse(reveal.IsAwake, model);
                var structure = planet.Earth.Baked.Structures[site];
                Vector3 place = digs.PlaceOf(site), up = place.normalized;
                float reach = Mathf.Max(spec.HalfX, spec.HalfZ) + spec.Height * .55f + 7;
                Vector3 eye = planet.transform.TransformPoint(place + structure.Rotation * new Vector3(.55f, 0, 1).normalized * reach + up * (spec.Height * .45f + 3));
                Vector3 target = planet.transform.TransformPoint(place + up * spec.Height * .3f);
                if (GameDriver.EvidenceOn)
                {
                    // A free line of sight: the plants round the camera and in front of the ruin give way.
                    miner.Flora.Clear(eye, 7, false);
                    miner.Flora.Clear(Vector3.Lerp(eye, target, .5f), 7, false);
                    yield return new WaitForSeconds(.5f);
                }
                yield return game.EvidenceFrom(model + "_1_vergraben", eye, target);

                if (GameDriver.EvidenceOn) DigAPit(miner, site, spec, 3.5f);
                DigFree(miner, site);
                Assert.Greater(digs.Volume(site), 20, model + ": a real dig");
                yield return null;
                yield return null;
                Assert.IsTrue(digs.IsDone(site), $"{model}: freed at {digs.Progress(site):P0} of {digs.Volume(site)} m³");
                Assert.IsTrue(reveal.Playing, model + ": the animation runs");
                yield return new WaitForSeconds(RevealTimeline.Seconds + .5f);
                Assert.IsTrue(reveal.IsAwake, model);
                yield return new WaitForSeconds(GameDriver.EvidenceOn ? 1.5f : 0);
                yield return game.EvidenceFrom(model + "_2_frei", eye, target);
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AGuestGetsTheAnimationOnceAndTheListWithTheWorld()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            int site = LonelySites(miner)[0];
            miner.Crew.Host(Port);
            Assert.IsTrue(miner.Crew.Hosting);
            try
            {
                using (var guest = new GuestProbe(miner.Planet, "grabung-1", miner.Beams.Settings))
                {
                    guest.Join(Port);
                    yield return Until(guest, () => guest.Ready, "the guest has the world");
                    CollectionAssert.IsEmpty(guest.Excavated);
                    DigFree(miner, site);
                    yield return Until(guest, () => guest.Excavated.Contains(site), "the list arrives");
                    for (float end = Time.realtimeSinceStartup + 2; Time.realtimeSinceStartup < end;)
                    {
                        guest.Tick();
                        yield return null;
                    }
                    CollectionAssert.AreEqual(new[] { site }, guest.SitesShown, "announced exactly once");
                }
                using (var late = new GuestProbe(miner.Planet, "grabung-2", miner.Beams.Settings))
                {
                    late.Join(Port);
                    yield return Until(late, () => late.Ready, "the second guest has the world");
                    CollectionAssert.AreEqual(new[] { site }, late.Excavated, "finished sites come with the world");
                    CollectionAssert.IsEmpty(late.SitesShown, "no animation for what was finished before");
                }
            }
            finally { miner.Crew.StopSession(); }
        }

        private static IEnumerator Until(GuestProbe guest, System.Func<bool> condition, string what)
        {
            for (float end = Time.realtimeSinceStartup + 30; !condition() && Time.realtimeSinceStartup < end;)
            {
                guest.Tick();
                yield return null;
            }
            Assert.IsTrue(condition(), what + " (" + guest.Notice + ")");
        }
    }
}
