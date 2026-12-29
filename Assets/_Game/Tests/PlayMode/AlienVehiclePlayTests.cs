using System.Collections;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The alien vehicles in the real world: the crawler's dissolving field and the drift collector's loop.</summary>
    public class AlienVehiclePlayTests
    {
        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        [UnityTest]
        public IEnumerator Avh01_TheCrawlerDissolvesAWideSwathIntoItsHold()
        {
            using var game = new GameDriver();
            yield return game.Load();
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.CrystalCrawler));
            yield return null;
            var body = game.Miner.Vehicles.Body(VehicleKind.CrystalCrawler);
            Assert.NotNull(body);
            game.Miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, game.Miner.Vehicles.Rider(VehicleKind.CrystalCrawler), "boarded with E");
            var cargo = game.Miner.Vehicles.Cargo(VehicleKind.CrystalCrawler);
            var planet = game.Miner.Planet;
            var before = new System.Collections.Generic.HashSet<Vector3Int>(planet.Data.Removed);
            var leg = body.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Bein"));
            Vector3 start = body.position, right = body.right;
            float swing = 0;
            game.Hold(Key.F, Key.W);
            for (float end = Time.time + 6; Time.time < end;)
            {
                swing = Mathf.Max(swing, Quaternion.Angle(Quaternion.identity, leg.localRotation));
                yield return null;
            }
            game.Release();
            yield return new WaitForSeconds(.5f);
            var cut = planet.Data.Removed.Where(c => !before.Contains(c)).ToList();
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var cell in cut)
            {
                float across = Vector3.Dot(planet.transform.TransformPoint(((Vector3)cell + Vector3.one * .5f) * planet.CellSize) - start, right);
                lo = Mathf.Min(lo, across);
                hi = Mathf.Max(hi, across);
            }
            float width = cut.Count > 0 ? hi - lo : 0;
            Debug.Log($"[QA] crawler: {cut.Count} m³ in 6 s, swath {width:0.0} m wide, moved {Vector3.Distance(start, body.position):0.0} m, hold {cargo.Amount / GameDriver.Unit} m³");
            // Flat meadow: the 5-m field starts 2.5 m below the legs, so about 14 × 2.5 m per metre walked.
            Assert.Greater(cut.Count, 600, "a wide swath, not a tunnel");
            Assert.GreaterOrEqual(width, 12, "the dissolving field is about 14 m wide");
            Assert.AreEqual(cut.Count * GameDriver.Unit, cargo.Amount, "every dissolved cell is booked into the hold once");
            Assert.Greater(Vector3.Distance(start, body.position), 3, "it walks while it digs");
            Assert.Greater(swing, 5, "the legs swing while it walks");
        }

        [UnityTest]
        public IEnumerator Avh02_TheCollectorComesWhenCalledGathersTheFullPackAndUnloadsAtTheElevator()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.DriftCollector));
            yield return null;
            var body = miner.Vehicles.Body(VehicleKind.DriftCollector);
            Assert.NotNull(body);
            // Walk-free test: stand 60 m from the base on the landing meadow.
            var planet = miner.Planet;
            Vector3 n = Quaternion.AngleAxis(10, Vector3.right) * planet.Earth.SpawnDirection;
            Vector3 up = planet.transform.TransformDirection(n);
            miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(n * (planet.Earth.SurfaceRadius(n) + 1.2f)),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            yield return new WaitForSeconds(.5f);
            Assert.Greater(Vector3.Distance(body.position, miner.transform.position), VehicleBay.CollectRange, "starts out of reach");
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Stone, miner.Inventory.Free - 2 * GameDriver.Unit));
            long carried = miner.Inventory.Amount;
            yield return new WaitForSeconds(1);
            Assert.AreEqual(carried, miner.Inventory.Amount, "nothing is gathered out of reach");
            // L calls the drift collector (Player/CallCollector; V opens the build plan since ENTSCHEIDUNGEN.md #174).
            yield return game.Press(Key.L);
            yield return new WaitForSeconds(VehicleBay.CallSeconds + VehicleBay.CollectInterval + .5f);
            Assert.Less(Vector3.Distance(body.position, miner.transform.position), 9, "the collector flew to the player");
            var hold = miner.Vehicles.Cargo(VehicleKind.DriftCollector);
            Assert.AreEqual(0, miner.Inventory.Amount, "the full pack emptied into the hold");
            Assert.AreEqual(carried, hold.Amount);

            Assert.AreEqual(VehicleKind.DriftCollector, miner.Vehicles.Nearby(miner.transform.position));
            yield return game.Press(Key.E);
            Assert.AreEqual(VehicleKind.DriftCollector, miner.Riding, "boarded with E");
            // Ride to the elevator (placed beside the platform) and unload with E: the intake sorts the hold.
            Vector3 toBase = planet.transform.InverseTransformDirection(miner.Elevator.transform.position - planet.transform.position).normalized;
            Vector3 beside = Quaternion.AngleAxis(3.8f, Vector3.Cross(toBase, n).normalized) * toBase;
            Vector3 besideUp = planet.transform.TransformDirection(beside);
            miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(beside * (planet.Earth.SurfaceRadius(beside) + 1.2f)),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(miner.Elevator.transform.position - miner.transform.position, besideUp).normalized, besideUp));
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            yield return null;
            Assert.Less(hold.Amount, carried, "the intake took cargo from the hold");
            Assert.AreEqual(VehicleKind.DriftCollector, miner.Riding, "unloading does not get the rider off");
            // The body shows it: the tail valve swings open (Unload signal, read from the shrinking hold).
            yield return new WaitForSeconds(.5f);
            var valve = PlanetHarvest.Art.ModelLibrary.Find(body, "Ventil0");
            Assert.NotNull(valve, "tail valve");
            Assert.Greater(Quaternion.Angle(Quaternion.identity, valve.localRotation), 15, "the valve opens while the hold empties");
        }

        /// <summary>
        /// The hover hauler's hold by hand (#475): next to it and in the saddle a held E stows the backpack and a short E gets
        /// on and off; the inventory shows the hold and takes material out again. Nothing is lost on the way.
        /// </summary>
        [UnityTest]
        public IEnumerator Avh07_TheHaulersHoldIsReachedByHand()
        {
            const VehicleKind hauler = VehicleKind.HoverHauler;
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(hauler));
            yield return null;
            var body = miner.Vehicles.Body(hauler);
            Assert.NotNull(body);
            var hold = miner.Vehicles.Cargo(hauler);
            Assert.NotNull(hold, "the hauler has a hold");
            miner.Place(Station.CrewLocation.Planet, body.position + body.right * 2.5f + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(hauler, miner.NearVehicle);
            Assert.AreEqual(hauler, miner.HoldInReach, "in reach on foot");

            // On foot: holding E stows the backpack and does not get on.
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Stone, 12 * GameDriver.Unit));
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.IronOre, 6 * GameDriver.Unit));
            long total = miner.Inventory.Amount + hold.Amount;
            yield return game.HoldFor(HoldAccess.HoldSeconds + .25f, Key.E);
            Assert.AreEqual(0, miner.Inventory.Amount, "the backpack went into the hold");
            Assert.AreEqual(total, hold.Amount);
            Assert.IsNull(miner.Riding, "holding does not get on");

            // The inventory shows the hold next to the backpack; a material comes back out.
            yield return game.Press(Key.Tab);
            var screen = Object.FindAnyObjectByType<PlanetHarvest.UI.InventoryScreen>();
            Assert.NotNull(screen);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(screen.HoldShown, "the hold is shown while the hauler is in reach");
            yield return GameDriver.Evidence("laderaum-inventar", .3f);
            miner.MoveHold(MaterialId.IronOre, false);
            Assert.AreEqual(6 * GameDriver.Unit, miner.Inventory.AmountOf(MaterialId.IronOre), "taken out by material");
            Assert.AreEqual(total, miner.Inventory.Amount + hold.Amount, "nothing lost, nothing doubled");
            miner.CloseMenu();
            yield return null;

            // A short E gets on; in the saddle holding E stows again, a short E gets off.
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(hauler, miner.Riding, "a short press gets on");
            Assert.AreEqual(hauler, miner.HoldInReach, "in reach from the saddle");
            yield return game.HoldFor(HoldAccess.HoldSeconds + .25f, Key.E);
            Assert.AreEqual(hauler, miner.Riding, "holding does not get off");
            Assert.AreEqual(0, miner.Inventory.Amount, "stowed from the saddle");
            Assert.AreEqual(total, hold.Amount);

            // Taken out from the saddle it stays out: the hauler would stow a pack that is three quarters full, but not one
            // its rider has just filled by hand. Once that pack was emptied the automatic is back.
            Assert.IsTrue(hold.TryAdd(MaterialId.Stone, miner.Inventory.Capacity));
            miner.MoveHold(MaterialId.None, false);
            Assert.AreEqual(miner.Inventory.Capacity, miner.Inventory.Amount, "the pack is full from the hold");
            yield return new WaitForSeconds(VehicleBay.CollectInterval * 3);
            Assert.AreEqual(miner.Inventory.Capacity, miner.Inventory.Amount, "and is not stowed again behind the rider's back");
            miner.MoveHold(MaterialId.None, true);
            Assert.AreEqual(0, miner.Inventory.Amount);
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Stone, miner.Inventory.Capacity));
            yield return new WaitForSeconds(VehicleBay.CollectInterval * 3);
            Assert.AreEqual(0, miner.Inventory.Amount, "a pack filled by mining is stowed as before");
            total = hold.Amount;

            // Getting off with E still down from something else is no press at the hauler: nothing is stowed, nobody gets on.
            yield return null;
            yield return game.Press(Key.E);
            yield return null;
            Assert.IsNull(miner.Riding, "a short press gets off");
            Assert.AreEqual(hauler, miner.NearVehicle, "still next to the hauler");
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Stone, 4 * GameDriver.Unit));
            game.Hold(Key.E);
            yield return null;
            miner.OpenMenu(FieldMenu.Inventory);
            yield return new WaitForSecondsRealtime(.2f);
            game.Release();
            yield return null;
            miner.CloseMenu();
            yield return null;
            yield return null;
            Assert.IsNull(miner.Riding, "a press that ended in a menu does not get on afterwards");
            Assert.AreEqual(4 * GameDriver.Unit, miner.Inventory.Amount);

            // Out of reach there is no hold to move to.
            miner.Place(Station.CrewLocation.Planet, body.position + body.right * 30 + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.3f);
            Assert.IsNull(miner.HoldInReach);
            miner.MoveHold(MaterialId.None, false);
            Assert.AreEqual(total, hold.Amount, "nothing moves from far away");
        }

        [UnityTest]
        public IEnumerator Avh04_TheLeviathanDivesIntoTheRockAndItsMawSendsEveryCellToOrbit()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.Leviathan));
            yield return null;
            var body = miner.Vehicles.Body(VehicleKind.Leviathan);
            Assert.NotNull(body);
            miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, miner.Vehicles.Rider(VehicleKind.Leviathan), "boarded with E");
            var driver = miner.Vehicles.Driver(VehicleKind.Leviathan);
            var planet = miner.Planet;
            var freight = miner.Elevator.Freight;
            float Radius() => Vector3.Distance(body.position, planet.transform.position);
            float start = Radius();
            // Eats its way down (C with the maw open).
            game.Hold(Key.C, Key.F);
            yield return new WaitForSeconds(3);
            game.Release();
            miner.Excavations.CompleteAll();
            yield return null;
            Assert.Greater(start - Radius(), 8, "it eats its way into solid rock");
            long swallowedBefore = driver.SwallowedTotal;
            Assert.Greater(driver.SwimDepth, 5);
            int removedBefore = planet.Data.RemovedCount;
            long arrivedBefore = freight.AtDock + freight.InFlight + freight.TotalDelivered, creditsBefore = freight.Credits;
            int completedBefore = freight.CompletedContracts;
            float worst = 0;
            game.Hold(Key.F, Key.W);
            for (float end = Time.time + 5; Time.time < end;)
            {
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                yield return null;
            }
            game.Release();
            miner.Excavations.CompleteAll();
            yield return null;
            long swallowed = driver.SwallowedTotal - swallowedBefore;
            int cut = planet.Data.RemovedCount - removedBefore;
            Debug.Log($"[QA] leviathan: {cut} m³ in 5 s, {swallowed / GameDriver.Unit} m³ to orbit, depth {driver.SwimDepth:0} m, worst frame {worst * 1000:0} ms");
            Assert.Greater(cut, 5000, "the maw eats a tube about 32 m wide");
            Assert.AreEqual(0, driver.Cargo.Amount, "the suction buffer is empty after every bite");
            Assert.AreEqual(cut * GameDriver.Unit, swallowed, "every swallowed cell goes to orbit exactly once");
            Assert.AreEqual(arrivedBefore + swallowed, freight.AtDock + freight.InFlight + freight.TotalDelivered, "and is booked at the cannon (stage containers first)");
            if (freight.CompletedContracts == completedBefore)
                Assert.AreEqual(creditsBefore, freight.Credits, "orbit suction pays no volume credits (B-06)");
        }

        /// <summary>
        /// #551, #579: the picture must not flicker while the leviathan eats its way through the ground. Its rider's eye
        /// used to jump between the tunnel, the rock and the surface from frame to frame, and under a lake the underwater
        /// look came and went with it. Now the eye stays in the tunnel with the body, never in the rock.
        /// </summary>
        [UnityTest]
        public IEnumerator Avh08_TheLeviathansViewDoesNotFlickerUnderALake()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.Leviathan));
            yield return null;
            var body = miner.Vehicles.Body(VehicleKind.Leviathan);
            miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, miner.Vehicles.Rider(VehicleKind.Leviathan), "boarded with E");
            var planet = miner.Planet;
            var field = planet.Earth;
            // A lake (not the sea): the leviathan is set 70 m beside its middle, 20 m below the bed, heading under it.
            Vector3 lake = default;
            for (int i = 0; i < 40000 && lake == default; i++)
            {
                Vector3 d = Planets.CoastWorldSurvey.Fibonacci(i, 40000);
                int at = field.WaterBodyAt(d);
                if (at >= 0 && at != field.SeaIndex && field.LevelOf(at) - field.SurfaceRadius(d) > 2) lake = d;
            }
            Assert.AreNotEqual(default(Vector3), lake, "a lake");
            Vector3 side = Vector3.Cross(lake, Vector3.up).normalized;
            float bed = field.SurfaceRadius(lake);
            Vector3 start = (lake * bed + side * 70).normalized * (bed - 20);
            // The bay's own pose setter (internal): the machine and its rider are there at once. The view gets a moment
            // to arrive before it is watched.
            typeof(VehicleBay).GetMethod("SetPose", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                .Invoke(miner.Vehicles, new object[] { VehicleKind.Leviathan, planet.transform.TransformPoint(start),
                    Quaternion.LookRotation(planet.transform.TransformDirection(-side), planet.transform.TransformDirection(start.normalized)) });
            // It lies in solid rock there: it has to eat itself free first.
            game.Hold(Key.W, Key.F);
            yield return new WaitForSeconds(6);
            var eyes = Camera.main.transform;
            var view = Camera.main.GetComponent<Art.UnderwaterView>();
            bool InRock() => planet.Data.IsSolid(Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(eyes.position) / planet.CellSize));
            int inRock = 0, looks = 0, frames = 0;
            bool wet = view.Blend > .5f, fog = RenderSettings.fog;
            Assert.IsTrue(fog, "the fog is on");
            for (float end = Time.time + 12; Time.time < end; frames++)
            {
                yield return new WaitForEndOfFrame();
                if (InRock()) inRock++;
                if (view.Blend > .5f != wet) { wet = !wet; looks++; }
                Assert.IsTrue(RenderSettings.fog, "the fog is never switched (#553)");
            }
            game.Release();
            miner.Excavations.CompleteAll();
            Debug.Log($"[QA] leviathan view: {frames} frames, eye in the rock in {inRock} of them, underwater look changed {looks} times");
            Assert.AreEqual(0, inRock, "the eye never lies in the rock");
            Assert.LessOrEqual(looks, 2, "the underwater look does not come and go");
        }

        /// <summary>
        /// #579: without eating the leviathan cannot enter the ground, whatever the keys say, and glides over hills instead.
        /// It eats its way in, stays free to leave, and its rider's eye is never in the rock on the whole way.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Avh09_TheLeviathanEntersTheGroundOnlyByEatingAndTheEyeStaysOutOfTheRock()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.Leviathan));
            yield return null;
            var body = miner.Vehicles.Body(VehicleKind.Leviathan);
            miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, miner.Vehicles.Rider(VehicleKind.Leviathan), "boarded with E");
            yield return new WaitForSeconds(1);
            var planet = miner.Planet;
            var eyes = Camera.main.transform;
            Vector3 size = VehicleBay.Spec(VehicleKind.Leviathan).Size;
            bool Rock(Vector3 world) => planet.Data.IsSolid(Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(world) / planet.CellSize));
            float Radius() => Vector3.Distance(body.position, planet.transform.position);
            // The middle of the body, well inside its skin: nose, tail, both flanks, belly.
            bool Buried()
            {
                for (int z = -2; z <= 2; z++)
                {
                    Vector3 spine = body.position + body.up * (size.y * .5f) + body.forward * (z * size.z * .2f);
                    if (Rock(spine) || Rock(spine - body.up * 5) || Rock(spine + body.right * 8) || Rock(spine - body.right * 8)) return true;
                }
                return false;
            }
            int buried = 0, blind = 0, frames = 0, jumps = 0;
            float nearest = float.MaxValue, jump = 0;
            IEnumerator Watch(float seconds, bool whole, params Key[] keys)
            {
                game.Hold(keys);
                Vector3 last = eyes.position - body.position;
                for (float end = Time.time + seconds; Time.time < end; frames++)
                {
                    yield return new WaitForEndOfFrame();
                    if (whole && Buried()) buried++;
                    if (Rock(eyes.position)) blind++;
                    Vector3 now = eyes.position - body.position;
                    float step = Vector3.Distance(now, last);
                    if (step > 4)
                    {
                        jumps++;
                        Debug.Log($"[QA] leviathan eye: {step:0.0} m in one frame, {last.magnitude:0.0} to {now.magnitude:0.0} m from the body, height {Radius():0.0}, boom keys {string.Join("+", keys)}, dt {Time.deltaTime * 1000:0} ms");
                    }
                    jump = Mathf.Max(jump, step);
                    last = now;
                    nearest = Mathf.Min(nearest, Vector3.Distance(eyes.position, body.position));
                }
                game.Release();
            }
            float start = Radius();
            int removed = planet.Data.RemovedCount;
            yield return Watch(4, true, Key.C);
            Debug.Log($"[QA] leviathan ground: sank {start - Radius():0.0} m on C, buried {buried}, eye in rock {blind}, {frames} frames");
            Assert.Less(start - Radius(), 3, "C alone does not press it into the ground");
            Vector3 before = body.position;
            yield return Watch(8, true, Key.W, Key.C);
            Debug.Log($"[QA] leviathan ground: glided {Vector3.Distance(before, body.position):0.0} m, height {Radius() - start:0.0} m, buried {buried}, largest jump of the eye {jump:0.0} m");
            Assert.Greater(Vector3.Distance(before, body.position), 25, "it glides on over the ground");
            yield return Watch(3, true, Key.D, Key.C);
            Assert.AreEqual(0, buried, "never inside the ground");
            Assert.AreEqual(removed, planet.Data.RemovedCount, "nothing was eaten");
            Assert.AreEqual(0, blind, "gliding: the eye never lies in the rock");
            yield return GameDriver.Evidence("leviathan-1-am-boden", 0);
            // Down and on with the maw open.
            float high = Radius();
            yield return Watch(1.5f, false, Key.F, Key.W, Key.C);
            yield return GameDriver.Evidence("leviathan-2-taucht-ein", 0);
            yield return Watch(2.5f, false, Key.F, Key.W, Key.C);
            yield return GameDriver.Evidence("leviathan-3-im-krater", 0);
            yield return Watch(5, false, Key.F, Key.W);
            yield return GameDriver.Evidence("leviathan-4-im-tunnel", 0);
            Debug.Log($"[QA] leviathan ground: ate {high - Radius():0.0} m down, eye in rock {blind}, nearest eye {nearest:0.0} m, largest jump of the eye {jump:0.0} m, {frames} frames");
            Assert.Greater(high - Radius(), 10, "eating it gets in");
            // The maw shut: the rock ahead stops it, and it comes out again the way it came.
            miner.Excavations.CompleteAll();
            yield return Watch(3, false, Key.W);
            before = body.position;
            yield return Watch(3, false, Key.W);
            Assert.Less(Vector3.Distance(before, body.position), 1.5f, "the end of its tunnel holds it");
            yield return Watch(3, false, Key.W, Key.F);
            Assert.Greater(Vector3.Distance(before, body.position), 5, "and the maw opens the way again");
            miner.Excavations.CompleteAll();
            Assert.AreEqual(0, blind, "the eye never lies in the rock");
            Assert.LessOrEqual(jumps, 2, "the eye glides with the body instead of jumping");
            Assert.Less(jump, 15, "and never across the whole boom");
        }

        /// <summary>
        /// The ground must not flicker while the maw eats: as long as a bite waits, none of its chunks shows a new mesh, and
        /// then all of them do in the same frame. Developer flush: nothing waits afterwards.
        /// </summary>
        [UnityTest]
        public IEnumerator Avh06_ABiteOfTheLeviathanAppearsInOnePiece()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.Leviathan));
            yield return null;
            var body = miner.Vehicles.Body(VehicleKind.Leviathan);
            miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, miner.Vehicles.Rider(VehicleKind.Leviathan), "boarded with E");
            var driver = miner.Vehicles.Driver(VehicleKind.Leviathan);
            var planet = miner.Planet;
            game.Hold(Key.C, Key.F);
            yield return new WaitForSeconds(3);
            game.Release();
            miner.Excavations.CompleteAll();
            planet.FlushAllNow();
            yield return null;
            int removedBefore = planet.Data.RemovedCount;
            long swallowedBefore = driver.SwallowedTotal;
            // The mesh every waiting chunk shows (null: none yet), as of the frame before.
            var waiting = new System.Collections.Generic.Dictionary<Vector3Int, Mesh>();
            var shown = new System.Collections.Generic.Dictionary<Vector3Int, Mesh>();
            int cuts = planet.CutsShown, timeouts = planet.CutTimeouts, whole = 0, most = 0, late = 0;
            game.Hold(Key.F, Key.W);
            for (float end = Time.time + 5; Time.time < end;)
            {
                yield return null;
                shown.Clear();
                planet.ForEachChunkMesh((key, mesh) => { if (waiting.ContainsKey(key) || planet.WaitsForCut(key)) shown[key] = mesh; });
                bool swapped = planet.CutsShown != cuts, timedOut = planet.CutTimeouts != timeouts;
                int changed = 0, same = 0;
                foreach (var pair in waiting)
                {
                    shown.TryGetValue(pair.Key, out var mesh);
                    if (!pair.Value || !mesh) continue;
                    if (ReferenceEquals(pair.Value, mesh)) same++;
                    else changed++;
                }
                if (!swapped) Assert.AreEqual(0, changed, "no chunk of a waiting bite changes its picture");
                else if (timedOut) late++;
                else
                {
                    Assert.AreEqual(0, same, "all chunks of the bite change in the same frame");
                    if (changed > 0) whole++;
                    most = Mathf.Max(most, changed);
                }
                cuts = planet.CutsShown;
                timeouts = planet.CutTimeouts;
                waiting.Clear();
                foreach (var pair in shown) if (planet.WaitsForCut(pair.Key)) waiting[pair.Key] = pair.Value;
            }
            Debug.Log($"[QA] leviathan picture: {whole} bites in one piece (up to {most} chunks at once), {late} out of time");
            Assert.Greater(whole, 2, "it bites on, each bite in one piece");
            Assert.Greater(most, 3, "a bite touches several chunks");

            for (float limit = Time.realtimeSinceStartup + 5; !planet.CutsPending && Time.realtimeSinceStartup < limit;) yield return null;
            Assert.IsTrue(planet.CutsPending, "the next bite waits");
            planet.FlushAllNow();
            Assert.IsFalse(planet.CutsPending, "nothing waits after FlushAllNow");
            Assert.AreEqual(0, planet.PendingRebuilds);
            game.Release();
            miner.Excavations.CompleteAll();
            yield return null;
            Assert.AreEqual((planet.Data.RemovedCount - removedBefore) * GameDriver.Unit, driver.SwallowedTotal - swallowedBefore, "every cell still goes to orbit once");
        }

        /// <summary>
        /// QA-008 and B-03 in the game: the editor hosts, a raw guest client joins over TCP before and after the leviathan
        /// swallowed tens of thousands of cells. Measures the join snapshot and the stream while it digs; the second join
        /// must complete.
        /// </summary>
        [UnityTest]
        public IEnumerator Avh05_AGuestJoinsAfterTheLeviathanAndTheStreamStaysSmall()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var crew = miner.Crew;
            var planet = miner.Planet;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.Leviathan));
            yield return null;
            var body = miner.Vehicles.Body(VehicleKind.Leviathan);
            miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, miner.Vehicles.Rider(VehicleKind.Leviathan), "boarded with E");
            string hello = "{\"kind\":\"hello\",\"world\":\"" + planet.WorldKey.Replace("\\", "\\\\").Replace("\"", "\\\"") +
                "\",\"version\":" + ExpeditionSnapshot.CurrentVersion + "}";
            CrewConnection guest = null;
            // received: everything the guest gets in the join window (snapshot plus the running stream, QA figure);
            // joined: only the join itself (terrain parts and the world packet), which must carry the mined cells.
            long received = 0, joined = 0;
            IEnumerator Join()
            {
                guest?.Dispose();
                for (float limit = Time.realtimeSinceStartup + 5; crew.Paired && Time.realtimeSinceStartup < limit;) yield return null;
                guest = new CrewConnection();
                var link = guest;
                received = 0;
                joined = 0;
                link.Opened += () => link.Send(hello);
                link.Received += json =>
                {
                    long bytes = System.Text.Encoding.UTF8.GetByteCount(json) + 4;
                    received += bytes;
                    if (json.StartsWith("{\"kind\":\"terrain\"") || json.StartsWith("{\"kind\":\"world\"")) joined += bytes;
                };
                link.Join("127.0.0.1", ExpeditionCrew.Port, Time.unscaledTime);
                for (float limit = Time.realtimeSinceStartup + 30; !crew.Paired && Time.realtimeSinceStartup < limit;)
                {
                    link.Tick(Time.unscaledTime);
                    yield return null;
                }
                // The snapshot follows the pairing: read until the stream has been quiet for half a second.
                long last = -1;
                for (float quiet = Time.realtimeSinceStartup + .5f, limit = Time.realtimeSinceStartup + 30; Time.realtimeSinceStartup < quiet &&
                     Time.realtimeSinceStartup < limit;)
                {
                    link.Tick(Time.unscaledTime);
                    if (received != last) { last = received; quiet = Time.realtimeSinceStartup + .5f; }
                    yield return null;
                }
            }
            try
            {
                crew.Host();
                yield return Join();
                Assert.IsTrue(crew.Paired, crew.Status);
                long firstJoin = received, firstWorld = joined;
                // Eats its way down first (#579), the guest listens on.
                game.Hold(Key.C, Key.F);
                for (float end = Time.time + 3; Time.time < end;)
                {
                    guest.Tick(Time.unscaledTime);
                    yield return null;
                }
                game.Release();
                miner.Excavations.CompleteAll();
                for (int i = 0; i < 30; i++) { guest.Tick(Time.unscaledTime); yield return null; }
                int removedBefore = planet.Data.RemovedCount;
                long streamStart = received;
                game.Hold(Key.F, Key.W);
                for (float end = Time.time + 5; Time.time < end;)
                {
                    guest.Tick(Time.unscaledTime);
                    yield return null;
                }
                game.Release();
                miner.Excavations.CompleteAll();
                for (int i = 0; i < 30; i++) { guest.Tick(Time.unscaledTime); yield return null; }
                long stream = received - streamStart;
                int cut = planet.Data.RemovedCount - removedBefore;
                Assert.Greater(cut, 5000, "the maw swallowed a tube");
                Assert.IsTrue(guest.Connected, "the guest stayed connected while the maw streamed its edits");

                yield return Join();
                Assert.IsTrue(crew.Paired, "a second guest joins the mined world (B-03): " + crew.Status);
                Assert.IsTrue(guest.Connected);
                Debug.Log($"[QA] leviathan coop: join {firstJoin / 1024} KB fresh, stream {stream / 1024} KB for {cut} m³ in 5 s " +
                    $"({stream / 5 / 1024} KB/s), join {received / 1024} KB after {planet.Data.RemovedCount} removed cells");
                Debug.Log($"[QA] leviathan coop: join packets {firstWorld / 1024} KB fresh, {joined / 1024} KB after the maw");
                Assert.Greater(joined, firstWorld + cut / 64, "the second join carries the mined cells");
            }
            finally
            {
                guest?.Dispose();
                if (miner && miner.Crew) miner.Crew.StopSession();
            }
        }

        [UnityTest]
        public IEnumerator Avh03_AParkedHoverVehicleSinksWhenItsGroundIsDugAway()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.HoverBike));
            yield return new WaitForSeconds(.3f);
            var planet = miner.Planet;
            var body = miner.Vehicles.Body(VehicleKind.HoverBike);
            float Height() => Vector3.Distance(body.position, planet.transform.position);
            float parked = Height();
            // A pit about 3 m deep right under the parked bike (B-17).
            Vector3 local = planet.transform.InverseTransformPoint(body.position) / planet.CellSize;
            var pit = new ExcavationJob(ExcavationShape.Sphere(local - local.normalized * 1.5f, 3.5f),
                new HarvestInventory(400 * GameDriver.Unit), miner.IsFoundation);
            miner.Excavations.RunNow(pit);
            Assert.Greater(pit.Mined, 20);
            yield return new WaitForSeconds(2.5f);
            Debug.Log($"[QA] parked bike sank {parked - Height():0.00} m");
            Assert.Greater(parked - Height(), 1.5f, "it no longer hovers over the pit");
        }
    }
}
