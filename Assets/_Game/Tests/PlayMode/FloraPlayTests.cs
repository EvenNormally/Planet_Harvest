using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Flora;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Clearing the forest in the running game: held tool, full backpack, save, co-op, building sites.</summary>
    public class FloraPlayTests
    {
        private const int Port = 24799;

        /// <summary>Feet and view direction in front of a plant that stands free from there.</summary>
        private struct Stand
        {
            public PlantInfo Plant;
            public Vector3 Feet, Up, Forward;
        }

        /// <summary>
        /// Plants one can walk up to: 2.4 m beside the foot, dry and nearly level ground, nothing else in between. The
        /// forest round the landing plateau first.
        /// </summary>
        private static IEnumerable<Stand> Stands(EarthMining miner, bool tree)
        {
            var map = miner.Flora.Map;
            var field = miner.Planet.Earth;
            var planet = miner.Planet.transform;
            var traits = FloraTraits.Defaults();
            var sectors = new List<int>();
            for (int s = 0; s < map.SectorCount; s++) sectors.Add(s);
            sectors.Sort((a, b) => Vector3.Dot(map.Centre(b), field.SpawnDirection).CompareTo(Vector3.Dot(map.Centre(a), field.SpawnDirection)));
            var plants = new List<PlantInfo>();
            foreach (int sector in sectors)
            {
                FloraField.Plants(map, sector, plants);
                foreach (var plant in plants.ToArray())
                {
                    if (traits[plant.Species].IsTree != tree || traits[plant.Species].Category == FloraCategory.Log ||
                        traits[plant.Species].Category == FloraCategory.Vine || miner.Flora.State.IsRemoved(plant.Id)) continue;
                    Vector3 n = plant.Position.normalized;
                    if (field.WaterBodyAt(n) >= 0) continue;
                    Vector3 side = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
                    for (int turn = 0; turn < 8; turn++)
                    {
                        Vector3 beside = (plant.Position + Quaternion.AngleAxis(turn * 45, n) * side * 2.4f).normalized;
                        float ground = field.SurfaceRadius(beside);
                        if (Mathf.Abs(ground - plant.Position.magnitude) > .8f) continue;
                        Vector3 feet = planet.TransformPoint(beside * ground), up = planet.TransformDirection(beside);
                        Vector3 eye = feet + up * 1.7f;
                        Vector3 aim = planet.TransformPoint(plant.Position + plant.Up * Mathf.Min(1.1f, plant.Height * .6f));
                        Vector3 forward = (aim - eye).normalized;
                        if (!miner.Flora.TryFindPlant(new Ray(eye, forward), 3.4f, .2f, out var seen) || seen.Id != plant.Id) continue;
                        yield return new Stand { Plant = plant, Feet = feet, Up = up, Forward = forward };
                        break;
                    }
                }
            }
        }

        /// <summary>Puts the player in front of a plant until the crosshair rests on one; the plant is <c>miner.AimedPlant</c>.</summary>
        private static IEnumerator WalkUpTo(GameDriver game, bool tree)
        {
            var miner = game.Miner;
            int tries = 0;
            foreach (var stand in Stands(miner, tree))
            {
                if (++tries > 12) break;
                miner.Place(Station.CrewLocation.Planet, stand.Feet + stand.Up * 1.15f,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(stand.Forward, stand.Up).normalized, stand.Up));
                yield return new WaitForSeconds(.5f);
                Vector3 aim = miner.Planet.transform.TransformPoint(stand.Plant.Position + stand.Plant.Up * Mathf.Min(1.1f, stand.Plant.Height * .6f));
                Vector3 to = aim - Camera.main.transform.position;
                game.Look(-Mathf.Asin(Vector3.Dot(to.normalized, miner.transform.up)) * Mathf.Rad2Deg);
                yield return null;
                yield return null;
                if (miner.AimingAtPlant && miner.AimedPlant.Id == stand.Plant.Id) yield break;
            }
            Assert.Fail($"no plant (tree {tree}) under the crosshair after {tries} places");
        }

        [UnityTest]
        public IEnumerator AHeldToolFellsAPlantAndBooksItsBiomass()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return WalkUpTo(game, true);
            var tree = miner.AimedPlant;
            var state = miner.Flora.State;
            float seconds = tree.Toughness / PlantCutting.Speed(miner.Equipment.Tools.Active, miner.Equipment.Tools.Level(miner.Equipment.Tools.Active));
            yield return game.PressMouse(MouseButton.Left);
            Assert.IsFalse(state.IsRemoved(tree.Id), "one click does not fell a tree");
            yield return game.HoldMouse(MouseButton.Left, seconds * .5f);
            Assert.IsFalse(state.IsRemoved(tree.Id), "half the time is not enough");
            Assert.Greater(miner.PlantProgress, .3f);
            yield return game.HoldMouse(MouseButton.Left, seconds * .5f + .3f);
            Assert.IsTrue(state.IsRemoved(tree.Id), "felled with the button held");
            Assert.GreaterOrEqual(miner.Inventory.AmountOf(MaterialId.Biomass), PlantCutting.Volume(tree.Yield));
            Assert.AreEqual(miner.Inventory.AmountOf(MaterialId.Biomass), miner.PlantBiomass, "every credited cm³ is in the balance");
            Assert.IsFalse(miner.Flora.TryGet(tree.Id, out _), "it no longer stands");
        }

        [UnityTest]
        public IEnumerator AFullBackpackStillClearsTheWay()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return WalkUpTo(game, false);
            var bush = miner.AimedPlant;
            var pack = miner.Inventory;
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, pack.FreeFor(MaterialId.Stone)));
            Assert.AreEqual(0, pack.FreeFor(MaterialId.Biomass), "precondition: full");
            yield return game.HoldMouse(MouseButton.Left, bush.Toughness + .4f);
            Assert.IsTrue(miner.Flora.State.IsRemoved(bush.Id), "a full backpack does not stop the clearing");
            Assert.AreEqual(0, pack.AmountOf(MaterialId.Biomass), "the yield is lost");
            Assert.AreEqual(0, miner.PlantBiomass, "and booked nowhere");
        }

        [UnityTest]
        public IEnumerator FelledPlantsAreInTheSaveAndLaterOnesStandAgainAfterLoading()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var stands = Stands(miner, true).GetEnumerator();
            Assert.IsTrue(stands.MoveNext());
            var first = stands.Current;
            Assert.IsTrue(miner.HarvestPlant(miner.Inventory, first.Plant, first.Feet));
            Assert.IsTrue(stands.MoveNext());
            var second = stands.Current;
            long biomass = miner.PlantBiomass;
            Assert.Greater(biomass, 0);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual("Expedition gespeichert", miner.Crew.Status, "the balance closes");
                Assert.IsTrue(miner.HarvestPlant(miner.Inventory, second.Plant, second.Feet));
                miner.Crew.Load(path);
                Assert.AreEqual("Expedition geladen", miner.Crew.Status);
                Assert.IsTrue(miner.Flora.State.IsRemoved(first.Plant.Id));
                Assert.IsFalse(miner.Flora.TryGet(first.Plant.Id, out _));
                Assert.IsTrue(miner.Flora.TryGet(second.Plant.Id, out _), "felled after the save: stands again");
                Assert.AreEqual(biomass, miner.PlantBiomass);
                Assert.AreEqual(biomass, miner.Inventory.AmountOf(MaterialId.Biomass));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AGuestSeesFelledPlantsAndFellsThroughTheHost()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var state = miner.Flora.State;
            var stands = Stands(miner, false).GetEnumerator();
            Stand Next()
            {
                Assert.IsTrue(stands.MoveNext());
                return stands.Current;
            }
            var before = Next();
            Assert.IsTrue(miner.HarvestPlant(miner.Inventory, before.Plant, before.Feet));
            miner.Crew.Host(Port);
            using (var guest = new GuestProbe(miner.Planet, "wald-probe", miner.Beams.Settings))
            {
                IEnumerator Until(Func<bool> condition, string what, Action act = null)
                {
                    float next = 0;
                    for (float end = Time.realtimeSinceStartup + 15; !condition() && Time.realtimeSinceStartup < end;)
                    {
                        if (act != null && Time.realtimeSinceStartup >= next)
                        {
                            next = Time.realtimeSinceStartup + .1f;
                            act();
                        }
                        guest.Tick();
                        yield return null;
                    }
                    Assert.IsTrue(condition(), what + " (" + guest.Notice + ")");
                }

                guest.Join(Port);
                yield return Until(() => guest.Ready, "the guest has the world");
                Assert.IsTrue(guest.Flora.IsRemoved(before.Plant.Id), "felled before the join: in the join snapshot");
                Assert.AreEqual(0, guest.PlantsReceived);

                var second = Next();
                Assert.IsTrue(miner.HarvestPlant(miner.Inventory, second.Plant, second.Feet));
                yield return Until(() => guest.Flora.IsRemoved(second.Plant.Id), "the guest hears of the felled plant");
                int received = guest.PlantsReceived;
                for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
                Assert.AreEqual(received, guest.PlantsReceived, "each plant travels once, not the whole list again");

                // The guest holds its tool at a bush; the host decides and books into the guest's pack.
                var third = Next();
                miner.Planet.EnsureLoadedAround(third.Feet, 24);
                yield return new WaitForSeconds(.3f);
                long booked = miner.PlantBiomass, own = miner.Inventory.AmountOf(MaterialId.Biomass);
                guest.SendPlant(third.Plant.Id, third.Feet, third.Up, -third.Forward);
                guest.SendPlant(new PlantId(third.Plant.Id.Sector, (third.Plant.Id.Index + 1) % FloraField.SlotsPerSector), third.Feet, third.Up, third.Forward);
                for (float end = Time.realtimeSinceStartup + .3f; Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
                Assert.IsFalse(state.IsRemoved(third.Plant.Id), "looking away or naming another plant cuts nothing");
                yield return Until(() => guest.Flora.IsRemoved(third.Plant.Id), "the guest's bush falls",
                    () => guest.SendPlant(third.Plant.Id, third.Feet, third.Up, third.Forward));
                Assert.IsTrue(state.IsRemoved(third.Plant.Id));
                Assert.AreEqual(booked + PlantCutting.Volume(third.Plant.Yield), miner.PlantBiomass);
                Assert.AreEqual(own, miner.Inventory.AmountOf(MaterialId.Biomass), "not into the host's backpack");
            }
            miner.Crew.StopSession();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ABuildingClearsItsGroundWithoutAYield()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<Core.DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            Assert.IsTrue(developer.SetCredits(1000000));
            yield return null;
            long booked = miner.PlantBiomass;
            var found = new List<PlantId>();
            int places = 0;
            string refused = null;
            foreach (var stand in Stands(miner, true))
            {
                if (++places > 12) break;
                yield return PumpDriver.PlaceNear(game, BuildingKind.Workshop, stand.Feet, 0, 3);
                refused = PumpDriver.Refused;
                if (PumpDriver.Built != 0) break;
            }
            Assert.Greater(PumpDriver.Built, 0, $"a workshop in the forest: {refused}");
            Vector3 centre = miner.Buildings.RootOf(PumpDriver.Built).Find("Modell").position;
            Assert.AreEqual(0, miner.Flora.Collect(centre, 3, false, found), "nothing grows through the floor");
            Assert.Greater(miner.Flora.State.RemovedCount, 0, "plants gave way");
            Assert.AreEqual(booked, miner.PlantBiomass, "without a yield");
        }

        /// <summary>The nearest tree of the primeval forest on dry, nearly level ground: a place beside it and the way to it.</summary>
        private static bool PrimevalStand(EarthMining miner, out Vector3 feet, out Vector3 normal, out Vector3 toTree)
        {
            feet = normal = toTree = default;
            var map = miner.Flora.Map;
            var field = miner.Planet.Earth;
            var planet = miner.Planet.transform;
            var sectors = new List<int>();
            for (int s = 0; s < map.SectorCount; s++) sectors.Add(s);
            sectors.Sort((x, y) => Vector3.Dot(map.Centre(y), field.SpawnDirection).CompareTo(Vector3.Dot(map.Centre(x), field.SpawnDirection)));
            var plants = new List<PlantInfo>();
            foreach (int sector in sectors)
            {
                FloraField.Plants(map, sector, plants);
                if (plants.Count < 120) continue;
                foreach (var plant in plants)
                {
                    Vector3 n = plant.Position.normalized;
                    if (plant.Height < 5 || field.BiomeAt(n) != Planets.SurfaceBiome.DeepForest || field.WaterBodyAt(n) >= 0) continue;
                    Vector3 side = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
                    Vector3 beside = (plant.Position + side * 2.6f).normalized;
                    float ground = field.SurfaceRadius(beside);
                    if (Mathf.Abs(ground - plant.Position.magnitude) > .5f) continue;
                    feet = planet.TransformPoint(beside * ground);
                    normal = planet.TransformDirection(beside);
                    toTree = Vector3.ProjectOnPlane(planet.TransformPoint(plant.Position) - feet, normal).normalized;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Measurement for the QA report, not a frame-rate limit (the editor on a development machine says little about the
        /// target hardware): main thread time and managed allocation per frame in the primeval forest, with the forest
        /// hidden, drawn while standing and drawn while turning. Fails only when drawing the forest allocates every frame.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheForestCostIsMeasured()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(PrimevalStand(miner, out Vector3 feet, out Vector3 normal, out Vector3 toTree), "a tree of the primeval forest on level ground");
            miner.Place(Station.CrewLocation.Planet, feet + normal * 1.2f, Quaternion.LookRotation(Quaternion.AngleAxis(70, normal) * toTree, normal));
            game.Look(0);
            yield return new WaitForSeconds(4);
            var renderer = miner.Flora.Renderer;
            var results = new System.Text.StringBuilder("Forest cost (ms main thread / bytes allocated per frame, median of 240 frames):");
            var player = miner.transform;
            Action turn = () => miner.Place(Station.CrewLocation.Planet, player.position, Quaternion.AngleAxis(1.5f, player.up) * player.rotation);
            renderer.enabled = false;
            yield return new WaitForSeconds(.5f);
            yield return Measure("Forest hidden, standing", results, null);
            long hiddenBytes = lastBytes;
            // Turning the player by hand costs something of its own: the comparison is turning without the forest.
            yield return Measure("Forest hidden, turning", results, turn);
            long hiddenTurningBytes = lastBytes;
            renderer.enabled = true;
            yield return new WaitForSeconds(1);
            // Drawing is measured, not loading: generating ahead (the preload setting, one sector a frame, each with its
            // own list of plants) has to be through first.
            float began = Time.realtimeSinceStartup;
            int left = renderer.AheadSectors;
            while (renderer.AheadSectors > 0 && Time.realtimeSinceStartup - began < 120) yield return null;
            Assert.AreEqual(0, renderer.AheadSectors, "the surroundings are generated within two minutes");
            results.Append($" [generated {left} sectors ahead in {Time.realtimeSinceStartup - began:0.0} s, {miner.Flora.LoadedSectors} in memory]");
            yield return Measure("Forest drawn, standing", results, null);
            long standingBytes = lastBytes;
            results.Append($" [{renderer.DrawnPlants} plants (+{renderer.BlendedPlants} at two levels), {renderer.DrawnShadows} shadows (+{renderer.BlendedShadows}), {renderer.DrawCalls} calls, renderer {renderer.LastFrameMs:0.00} ms]");
            yield return Measure("Forest drawn, turning", results, turn);
            long turningBytes = lastBytes;
            results.Append($" [{renderer.DrawnPlants} plants, {renderer.DrawCalls} calls, renderer {renderer.LastFrameMs:0.00} ms]");
            Debug.Log(results.ToString());
            TestContext.WriteLine(results.ToString());
            Assert.LessOrEqual(standingBytes - hiddenBytes, 64, "drawing the forest allocates nothing per frame");
            Assert.LessOrEqual(turningBytes - hiddenTurningBytes, 64, "turning in the forest allocates nothing per frame");
        }

        private static long lastBytes;

        private static IEnumerator Measure(string name, System.Text.StringBuilder into, Action eachFrame)
        {
            const int frames = 240;
            var times = new float[frames];
            var bytes = new long[frames];
            using var time = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread");
            using var allocated = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            yield return null;
            for (int i = 0; i < frames; i++)
            {
                eachFrame?.Invoke();
                yield return null;
                times[i] = time.LastValue / 1e6f;
                bytes[i] = allocated.LastValue;
            }
            Array.Sort(times);
            Array.Sort(bytes);
            lastBytes = bytes[frames / 2];
            into.Append($"\n  {name}: {times[frames / 2]:F2} ms (p95 {times[frames * 95 / 100]:F2}) / {bytes[frames / 2]} B (p95 {bytes[frames * 95 / 100]})");
        }

        /// <summary>The forest stands round the player and is drawn; with the evidence flag it also writes its pictures.</summary>
        [UnityTest]
        public IEnumerator TheForestStandsDenseRoundThePlayer()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return WalkUpTo(game, true);
            game.Look(0);
            yield return new WaitForSeconds(1.5f);
            var renderer = miner.Flora.Renderer;
            Assert.Greater(renderer.DrawnPlants, 150, "plants drawn round a tree in the forest");
            Assert.Greater(miner.Flora.SolidCapsules, 0, "trunks near the player are solid");
            Assert.LessOrEqual(renderer.DrawCalls, 400, "instanced: few draw calls for the whole forest");
            Debug.Log($"[Flora] forest view: {renderer.DrawnPlants} plants (+{renderer.BlendedPlants} at two levels), " +
                      $"{renderer.DrawnShadows} shadows (+{renderer.BlendedShadows}), {renderer.DrawCalls} calls, " +
                      $"{renderer.LastFrameMs:0.00} ms, {miner.Flora.LoadedSectors} sectors, {miner.Flora.SolidCapsules} capsules");
            yield return GameDriver.Evidence("wald_boden");
            var player = miner.transform;
            miner.Place(Station.CrewLocation.Planet, player.position, Quaternion.AngleAxis(120, player.up) * player.rotation);
            yield return new WaitForSeconds(.6f);
            yield return GameDriver.Evidence("wald_boden_2");
            game.Look(-38);
            yield return new WaitForSeconds(.3f);
            yield return GameDriver.Evidence("wald_kronen");
            Vector3 up = player.up, eye = player.position + up * 38 - player.forward * 30;
            yield return game.EvidenceFrom("wald_oben", eye, player.position + player.forward * 25);

            bool found = PrimevalStand(miner, out Vector3 feet, out Vector3 normal, out Vector3 toTree);
            Assert.IsTrue(found, "a tree of the primeval forest on level ground");
            miner.Place(Station.CrewLocation.Planet, feet + normal * 1.2f, Quaternion.LookRotation(Quaternion.AngleAxis(70, normal) * toTree, normal));
            game.Look(0);
            yield return new WaitForSeconds(3f);
            Debug.Log($"[Flora] primeval forest: {renderer.DrawnPlants} plants (+{renderer.BlendedPlants} at two levels), " +
                      $"{renderer.DrawnShadows} shadows (+{renderer.BlendedShadows}), {renderer.DrawCalls} calls, " +
                      $"{renderer.LastFrameMs:0.00} ms, {miner.Flora.LoadedSectors} sectors, {miner.Flora.SolidCapsules} capsules");
            Assert.Greater(renderer.DrawnPlants, 1500, "the primeval forest is dense");
            yield return GameDriver.Evidence("urwald_boden");
            miner.Place(Station.CrewLocation.Planet, player.position, Quaternion.AngleAxis(140, player.up) * player.rotation);
            yield return new WaitForSeconds(.6f);
            yield return GameDriver.Evidence("urwald_boden_2");
            yield return game.EvidenceFrom("urwald_oben", player.position + player.up * 45 - player.forward * 35, player.position + player.forward * 20);
        }

        /// <summary>
        /// The camera goes away from one tree and one bush: at every step the plant is in the arrays, always with the mesh of
        /// its own variant, and one of the levels that hold it draws it whole.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator APlantStaysTheSamePlantAtEveryDistance()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            // The later variants are the ones that would change their shape if levels shared fewer meshes.
            Assert.IsTrue(LateVariant(miner, true, out var tree), "a free tree of a late variant");
            Assert.IsTrue(LateVariant(miner, false, out var bush), "free undergrowth of a late variant");
            // Only the camera moves; the scene goes with the test, so nothing has to be put back.
            game.Player.enabled = false;
            miner.GetComponent<Rigidbody>().isKinematic = true;
            // Past the last change of level and short of where the first plants start to thin out at the middle range (110 m and 49 m).
            FloraQuality.Reach = FloraReach.Medium;
            yield return GoAway(miner, tree, true, 105, .7f);
            yield return GoAway(miner, bush, false, 46, .3f);
            FloraQuality.Reset();
        }

        private static bool LateVariant(EarthMining miner, bool tree, out Stand found)
        {
            int tries = 0;
            foreach (var stand in Stands(miner, tree))
            {
                found = stand;
                if (stand.Plant.Variant >= 3) return true;
                if (++tries > 200) break;
            }
            found = default;
            return false;
        }

        private static IEnumerator GoAway(EarthMining miner, Stand stand, bool tree, float farthest, float step)
        {
            var renderer = miner.Flora.Renderer;
            var view = miner.GetComponentInChildren<Camera>().transform;
            Vector3 foot = miner.Planet.transform.TransformPoint(stand.Plant.Position);
            Vector3 back = (stand.Up * .2f - Vector3.ProjectOnPlane(stand.Forward, stand.Up).normalized).normalized;
            var look = Quaternion.LookRotation(-back, stand.Up);
            view.SetPositionAndRotation(foot + back * 5, look);
            yield return new WaitForSecondsRealtime(1);
            int all = 0, blended = 0;
            for (float away = 5; away <= farthest; away += step)
            {
                view.SetPositionAndRotation(foot + back * away, look);
                yield return null;
                float distance = (view.position - foot).magnitude;
                int levels = renderer.LevelsOf(stand.Plant, out bool ownShape);
                int whole = 0;
                string where = $"species {stand.Plant.Species}, variant {stand.Plant.Variant}, {distance:0.0} m, levels {levels}";
                Assert.AreNotEqual(0, levels, "drawn: " + where);
                Assert.IsTrue(ownShape, "with its own mesh: " + where);
                for (int level = 0; level < FloraSight.SeenLevels; level++)
                    if ((levels & 1 << level) != 0 && FloraSight.LodSize(FloraSight.Lod(tree, level), distance) == 1) whole++;
                Assert.AreEqual(1, whole, "one whole copy: " + where);
                all |= levels;
                if ((levels & levels - 1) != 0) blended++;
            }
            Assert.AreEqual(7, all, "all three levels were passed");
            // Every level changes at once (#463): a plant is never drawn at two levels, so nothing grows inside another copy.
            Assert.AreEqual(0, blended, "never at two levels");
            Assert.Greater(renderer.DrawnPlants, 0);
            Debug.Log($"[Flora] level walk (tree {tree}): {blended} steps in a band, now {renderer.DrawnPlants} plants, " +
                      $"{renderer.BlendedPlants} at two levels, {renderer.DrawCalls} calls");
        }

        /// <summary>The enabled capsule of the pool that stands for a plant with one solid body, or null.</summary>
        // ------------------------------------------------------------------ saves from before the sea bed carried plants

        /// <summary>Giant kelps well below the original water line of the sea.</summary>
        private static IEnumerable<PlantInfo> KelpStands(EarthMining miner)
        {
            var map = miner.Flora.Map;
            var field = miner.Planet.Earth;
            var plants = new List<PlantInfo>();
            for (int sector = 0; sector < map.SectorCount; sector++)
            {
                FloraField.Plants(map, sector, plants);
                foreach (var plant in plants)
                {
                    if (plant.Species != (int)FloraSpecies.Kelp_Giant) continue;
                    Vector3 up = plant.Position.normalized;
                    if (field.WaterBodyAt(up) != field.SeaIndex || field.LevelOf(field.SeaIndex) - field.SurfaceRadius(up) < 5) continue;
                    yield return plant;
                }
            }
        }

        /// <summary>The ground a mast clears for itself (EarthMining.MastClearing).</summary>
        private const float MastClearing = 1.6f;

        private static int SeaPlantsAt(EarthMining miner, Vector3 world, float radius)
        {
            var found = new List<PlantId>();
            miner.Flora.Collect(world, radius, false, found);
            int sea = 0;
            foreach (var id in found)
                if (miner.Flora.TryGet(id, out var plant) && FloraField.OfTheSeabed(plant.Species)) sea++;
            return sea;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ASaveFromBeforeTheSeaPlantsFindsItsMastOnTheDrainedBedOnBareGround()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            // The bed falls dry, and a mast stands where a kelp grows: the network itself clears nothing, exactly like a
            // game of the version before, which knew no plant there. The first kelp on ground flat enough for a mast.
            DrillRobotPlayTests.FulfilContracts(miner, Progression.StageGate.RobotWorks);
            miner.Water.DeveloperSetFill(miner.Planet.Earth.SeaIndex, 0);
            yield return null;
            // Emptying the sea by the developer's hand books no water: like the menu, the save is marked as a developer's.
            Assert.IsTrue(miner.GetComponent<Core.DeveloperMode>().SetCredits(100000));
            Vector3 foot = default;
            string reason = "no kelp in the sea";
            bool built = false;
            int tried = 0;
            foreach (var kelp in KelpStands(miner))
            {
                foot = miner.Planet.transform.TransformPoint(kelp.Position);
                if (built = miner.Beams.TryBuild(foot, miner.Elevator.Freight, out reason)) break;
                if (++tried >= 20000) break;
            }
            Assert.IsTrue(built, $"precondition: a mast at one of {tried} kelps ({reason})");
            int sea = SeaPlantsAt(miner, foot, MastClearing);
            Assert.Greater(sea, 0, "precondition: the kelp stands in the mast");
            int land = miner.Flora.State.RemovedCount;

            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                // The running version loads it as it is: nothing is cleared behind the player's back.
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                yield return null;
                Assert.AreEqual(sea, SeaPlantsAt(miner, foot, MastClearing), "a save of this version keeps its plants");

                var state = Core.ExpeditionSnapshot.Read(path);
                state.version = 33;
                Core.ExpeditionSnapshot.Write(path, state);
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status, "the older save loads");
                yield return null;
                Assert.AreEqual(0, SeaPlantsAt(miner, foot, MastClearing), "the mast stands on bare ground");
                Assert.AreEqual(land + sea, miner.Flora.State.RemovedCount, "only the sea plants at the mast went");
                // And it stays that way: the cleared plants are part of the next save.
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status, "the balance closes");
                miner.Crew.Load(path);
                yield return null;
                Assert.AreEqual(0, SeaPlantsAt(miner, foot, MastClearing));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
                File.Delete(path + ".tmp");
            }
        }

        private static CapsuleCollider BodyOf(EarthMining miner, in PlantInfo plant)
        {
            FloraShape.Solid(miner.Flora.Map.TraitsOf(plant.Species), plant, 0, out var a, out var b, out _);
            Vector3 middle = miner.Flora.transform.TransformPoint((a + b) * .5f);
            foreach (var capsule in miner.Flora.GetComponentsInChildren<CapsuleCollider>())
                if (capsule.enabled && (capsule.transform.position - middle).sqrMagnitude < .01f) return capsule;
            return null;
        }

        [UnityTest]
        public IEnumerator BigUndergrowthIsSolidButNeverClosesRoundThePlayer()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            Assert.IsTrue(PrimevalStand(miner, out Vector3 feet, out Vector3 normal, out Vector3 toTree), "a tree of the primeval forest on level ground");
            var sectors = new List<int>();
            var plants = new List<PlantInfo>();
            miner.Flora.Map.SectorsAround(planet.InverseTransformPoint(feet), 20, sectors);
            bool found = false;
            PlantInfo bush = default;
            foreach (int sector in sectors)
            {
                FloraField.Plants(miner.Flora.Map, sector, plants);
                foreach (var plant in plants)
                    if (!found && plant.Solid && !plant.Blocks && miner.Flora.TryGet(plant.Id, out _)) { bush = plant; found = true; }
            }
            Assert.IsTrue(found, "big undergrowth in the primeval forest");
            Vector3 up = planet.TransformDirection(bush.Position.normalized), foot = planet.TransformPoint(bush.Position);
            Vector3 side = Vector3.ProjectOnPlane(toTree, up).normalized;
            var turn = Quaternion.LookRotation(side, up);

            // No frame in between: gravity and slopes must not decide the test.
            miner.Place(Station.CrewLocation.Planet, foot + up * 1.2f, turn);
            miner.Flora.RefreshColliders();
            Assert.IsNull(BodyOf(miner, bush), "the bush does not close round the player");
            Assert.Greater(miner.Flora.WaitingCapsules, 0, "it waits");
            miner.Place(Station.CrewLocation.Planet, foot + up * 1.2f + side * 4, turn);
            miner.Flora.RefreshColliders();
            var body = BodyOf(miner, bush);
            Assert.IsNotNull(body, "solid once the player has left");
            Assert.AreEqual(Planets.Placement.PhysicsLayers.IgnoreRaycast, body.gameObject.layer, "tools look through it");
            Assert.Greater(body.radius, .2f, "a body, not a twig");
            // Coming back into a body that stands already is the business of the physics.
            miner.Flora.RefreshColliders();
            Assert.AreSame(body, BodyOf(miner, bush), "it stays where it is");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AMouthfulOfForestIsGoneTreesIncludedWithoutAYield()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(PrimevalStand(miner, out Vector3 feet, out _, out _), "a tree of the primeval forest on level ground");
            const float radius = 6;
            var before = new List<PlantId>();
            Assert.Greater(miner.Flora.Collect(feet, radius - 1, false, before), 3, "precondition: a wood");
            int gone = miner.Flora.State.RemovedCount;
            int swallowed = miner.Flora.Swallow(feet, radius, feet);
            Assert.Greater(swallowed, 0);
            Assert.AreEqual(gone + swallowed, miner.Flora.State.RemovedCount);
            Vector3 centre = miner.Planet.transform.InverseTransformPoint(feet);
            var after = new List<PlantId>();
            miner.Flora.Collect(feet, radius, false, after);
            foreach (var id in after)
            {
                Assert.IsTrue(miner.Flora.TryGet(id, out var plant));
                Assert.Greater((plant.Position - centre).magnitude, radius, $"{id} stands inside the bite");
            }
            Assert.AreEqual(0, miner.Flora.Swallow(feet, radius, feet), "nothing is taken twice");
            Assert.AreEqual(0, miner.PlantBiomass, "without a yield");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AVehicleFlattensTheUndergrowthButNotTheTrees()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var stands = Stands(miner, true).GetEnumerator();
            var under = new List<PlantId>();
            var all = new List<PlantId>();
            bool mixed = false;
            Stand place = default;
            for (int i = 0; i < 400 && !mixed && stands.MoveNext(); i++)
            {
                place = stands.Current;
                under.Clear();
                all.Clear();
                mixed = miner.Flora.Collect(place.Feet, 4, true, under) > 0 && miner.Flora.Collect(place.Feet, 4, false, all) > under.Count;
            }
            Assert.IsTrue(mixed, "a tree with undergrowth round it");
            Assert.AreEqual(under.Count, miner.Flora.Clear(place.Feet, 4, true));
            foreach (var id in all) Assert.AreEqual(under.Contains(id), miner.Flora.State.IsRemoved(id), id.ToString());
            Assert.AreEqual(0, miner.PlantBiomass);
        }
    }
}
