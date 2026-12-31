using System.Collections;
using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Edge cases a player reaches with a vehicle (QA-035): getting off underground, over a shaft, on the cannon deck, beside
    /// another vehicle and on the teleporter, calling the collector into a cave, and states that must stay valid for saving.
    /// </summary>
    public class VehicleEdgeCasePlayTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        private static IEnumerator Own(GameDriver game, params VehicleKind[] kinds)
        {
            foreach (var kind in kinds) Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().UnlockVehicle(kind), kind.ToString());
            yield return new WaitForSeconds(.3f);
        }

        private static Vector3 Centre(EarthMining miner) => miner.Planet.transform.position;
        private static Vector3 Up(EarthMining miner, Vector3 world) => (world - Centre(miner)).normalized;
        private static float Height(EarthMining miner, Vector3 world) => Vector3.Distance(world, Centre(miner));
        private static Vector3 Cell(EarthMining miner, Vector3 world) => miner.Planet.transform.InverseTransformPoint(world) / miner.Planet.CellSize;

        /// <summary>Dry ground <paramref name="distance"/> metres from the base pad.</summary>
        private static Vector3 OpenGround(EarthMining miner, float distance, float turn = 0)
        {
            var pad = miner.BasePad.transform;
            Vector3 up = Up(miner, pad.position);
            for (int i = 0; i < 12; i++)
            {
                Vector3 side = Quaternion.AngleAxis(turn + i * 30, up) * Vector3.ProjectOnPlane(pad.right, up).normalized;
                Vector3 direction = miner.Planet.transform.InverseTransformDirection(pad.position + side * distance - Centre(miner));
                if (!miner.Placement.Surface(direction, out var point, out _)) continue;
                if (miner.Placement.Water != null && miner.Placement.Water(point)) continue;
                return point;
            }
            Assert.Fail("no dry ground near the base");
            return default;
        }

        private static int Dig(EarthMining miner, ExcavationShape shape)
        {
            var job = new ExcavationJob(shape, new HarvestInventory(1000000 * GameDriver.Unit), miner.IsFoundation);
            miner.Excavations.RunNow(job);
            return job.Mined;
        }

        /// <summary>A closed chamber 8 m wide and high and 16 m long whose floor lies <paramref name="depth"/> m below the ground.</summary>
        private static IEnumerator Chamber(EarthMining miner, Vector3 ground, float depth, System.Action<Vector3> floorFound)
        {
            Vector3 up = Up(miner, ground);
            Vector3 along = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 middle = ground - up * (depth - 4);
            int mined = Dig(miner, ExcavationShape.Box(Cell(miner, middle - along * 8), Cell(miner, middle + along * 8), 4,
                miner.Planet.transform.InverseTransformDirection(up)));
            Assert.Greater(mined, 500, "the chamber is dug");
            // The collider mesh follows the dig a few frames later.
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(miner.Placement.Ground.Cast(middle, -up, 8, out float below, out _), "the chamber has a floor");
            Assert.IsTrue(miner.Placement.Ground.Cast(middle + up * 6, -up, 30, out float roof, out _) && roof < 1.5f ||
                miner.Planet.Data.IsSolid(Vector3Int.FloorToInt(Cell(miner, middle + up * 6))), "and a roof of rock");
            floorFound(middle - up * below);
        }

        /// <summary>Parks an owned vehicle at a pose (the bay's own load path).</summary>
        private static void Park(VehicleBay bay, VehicleKind kind, Vector3 at, Quaternion turn)
        {
            var saved = bay.Capture(false);
            saved[(int)kind].owned = true;
            saved[(int)kind].rider = -1;
            saved[(int)kind].position = at;
            saved[(int)kind].rotation = turn;
            bay.Restore(saved, true);
        }

        private static Quaternion Facing(EarthMining miner, Vector3 at)
        {
            Vector3 up = Up(miner, at);
            return Quaternion.LookRotation(Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized, up);
        }

        /// <summary>Parks the vehicle at a ground point and puts the local player on it.</summary>
        private static IEnumerator Ride(GameDriver game, VehicleKind kind, Vector3 ground)
        {
            var miner = game.Miner;
            var turn = Facing(miner, ground);
            Park(miner.Vehicles, kind, ground, turn);
            miner.Place(Station.CrewLocation.Planet, ground + Up(miner, ground) * 1.2f, turn);
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(miner.Vehicles.TryMount(kind, miner.RiderId, miner.transform.position), "boards " + kind);
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual(kind, miner.Riding);
        }

        /// <summary>S2: E in a cave used to put the bike on the surface above, out of reach.</summary>
        [UnityTest]
        public IEnumerator Edge01_ABikeLeftInACaveStaysInTheCave()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.HoverBike);
            Vector3 ground = OpenGround(miner, 60), floor = default;
            yield return Chamber(miner, ground, 18, f => floor = f);
            yield return Ride(game, VehicleKind.HoverBike, floor);
            float rider = Height(miner, miner.transform.position);
            yield return game.Press(Key.E);
            yield return null;
            Assert.IsNull(miner.Riding, "E gets off");
            Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.HoverBike, out var parked));
            Debug.Log($"[QA-035] bike left in a cave: parked {Height(miner, parked) - rider:0.0} m above its rider, {Vector3.Distance(parked, miner.transform.position):0.0} m away; the ground above is {Height(miner, ground) - rider:0.0} m up");
            Assert.Less(Mathf.Abs(Height(miner, parked) - rider), 3, "the bike stays at its rider's height");
            Assert.Less(Vector3.Distance(parked, miner.transform.position), 5, "and beside its rider");
            Assert.AreEqual(VehicleKind.HoverBike, miner.Vehicles.Nearby(miner.transform.position), "so E boards it again");
        }

        /// <summary>S2: the collector called from a cave used to land on the surface above while the game said "on its way".</summary>
        [UnityTest]
        public IEnumerator Edge02_TheCollectorCalledIntoACaveLandsThereOrRefuses()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.DriftCollector);
            Vector3 ground = OpenGround(miner, 60), floor = default;
            yield return Chamber(miner, ground, 18, f => floor = f);
            miner.Place(Station.CrewLocation.Planet, floor + Up(miner, floor) * 1.2f, Facing(miner, floor));
            yield return new WaitForSeconds(.5f);
            bool called = miner.Vehicles.TryCall(miner.RiderId, miner.transform.position, miner.transform.rotation);
            Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.DriftCollector, out var parked));
            Debug.Log($"[QA-035] collector called into a cave: {(called ? "comes" : "refuses")}, lands {Height(miner, parked) - Height(miner, miner.transform.position):0.0} m above the caller, {Vector3.Distance(parked, miner.transform.position):0.0} m away");
            if (!called) yield break;
            Assert.Less(Vector3.Distance(parked, miner.transform.position), 9, "a collector that comes lands beside the caller");
            Assert.AreEqual(VehicleKind.DriftCollector, miner.Vehicles.Nearby(miner.transform.position), "within boarding reach");
        }

        /// <summary>S1: over a narrow deep shaft no candidate site had all its ground probes, and the bike took a pose without a rotation at the planet's heart.</summary>
        [UnityTest]
        public IEnumerator Edge03_GettingOffOverANarrowShaftKeepsAValidPlace()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.HoverBike);
            Vector3 ground = OpenGround(miner, 60, 90);
            Vector3 up = Up(miner, ground);
            Assert.Greater(Dig(miner, new ExcavationShape(Cell(miner, ground + up), Cell(miner, ground - up * 10), 1.3f)), 20, "the shaft is dug");
            yield return new WaitForSeconds(1.5f);
            Vector3 beside = ground + Facing(miner, ground) * Vector3.forward * 5;
            miner.Placement.Surface(miner.Planet.transform.InverseTransformDirection(beside - Centre(miner)), out beside, out _);
            foreach (float height in new[] { 1.2f, -8.5f })
            {
                yield return Ride(game, VehicleKind.HoverBike, beside);
                Vector3 over = ground + up * height;
                miner.Place(Station.CrewLocation.Planet, over, Facing(miner, ground));
                miner.Vehicles.Use(miner.RiderId, over, Facing(miner, ground));
                Assert.IsNull(miner.Riding, "gets off");
                Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.HoverBike, out var parked));
                var saved = miner.Vehicles.Capture(true)[(int)VehicleKind.HoverBike];
                Debug.Log($"[QA-035] bike left {height:0.0} m over the shaft mouth: parked {Vector3.Distance(parked, over):0.0} m from its rider, {Height(miner, parked):0.0} m from the planet centre, rotation {saved.rotation}");
                Assert.DoesNotThrow(() => VehicleBay.Validate(miner.Vehicles.Capture(true)), "the state can be saved");
                Assert.Less(Vector3.Distance(parked, over), 12, "the bike stays near its rider");
                yield return null;
            }
        }

        /// <summary>S3: on the cannon deck the bike used to be parked on the terrain under the deck.</summary>
        [UnityTest]
        public IEnumerator Edge04_ABikeLeftOnTheCannonDeckStaysOnTheDeck()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.HoverBike);
            var elevator = miner.Elevator;
            var root = elevator.transform;
            // A free place on the deck, away from the teleporter.
            Vector3 deck = default;
            for (int i = 0; i < 48 && deck == default; i++)
            {
                float radius = elevator.PlatformRadius - 1.5f - i / 16, angle = i % 16 * Mathf.PI / 8;
                Vector3 from = root.TransformPoint(new Vector3(Mathf.Cos(angle) * radius, elevator.Rig.DeckHeight + 2.5f, Mathf.Sin(angle) * radius));
                if (!Physics.Raycast(from, -root.up, out var hit, 3.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!hit.collider.transform.IsChildOf(root) || Mathf.Abs(hit.distance - 2.5f) > .3f) continue;
                if (Vector3.Distance(hit.point, miner.BasePad.transform.position) < 4 || Physics.CheckSphere(hit.point + root.up * 1.4f, .9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                deck = hit.point;
            }
            Assert.AreNotEqual(default(Vector3), deck, "a free place on the deck");
            yield return Ride(game, VehicleKind.HoverBike, deck);
            Assert.IsTrue(elevator.OnDeck(miner.transform.position), "the rider is on the deck");
            yield return game.Press(Key.E);
            yield return null;
            Assert.IsNull(miner.Riding, "E gets off");
            Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.HoverBike, out var parked));
            Debug.Log($"[QA-035] bike left on the cannon deck: parked {Height(miner, parked) - Height(miner, deck):0.0} m above the deck, {Vector3.Distance(parked, miner.transform.position):0.0} m from its rider");
            Assert.IsTrue(elevator.OnDeck(parked + root.up * .5f), "the bike stands on the deck");
            Assert.AreEqual(VehicleKind.HoverBike, miner.Vehicles.Nearby(miner.transform.position), "so E boards it again");
            yield return new WaitForSeconds(2.5f);
            Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.HoverBike, out parked) && elevator.OnDeck(parked + root.up * .5f), "and stays there");
        }

        /// <summary>S4: getting off right at a parked vehicle used to park the two inside each other.</summary>
        [UnityTest]
        public IEnumerator Edge05_GettingOffAtAParkedVehicleDoesNotPutThemIntoEachOther()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.HoverBike, VehicleKind.HoverHauler);
            Vector3 ground = OpenGround(miner, 50, 180);
            var turn = Facing(miner, ground);
            Park(miner.Vehicles, VehicleKind.HoverHauler, ground, turn);
            Vector3 beside = ground + turn * Vector3.right * 9;
            miner.Placement.Surface(miner.Planet.transform.InverseTransformDirection(beside - Centre(miner)), out beside, out _);
            yield return Ride(game, VehicleKind.HoverBike, beside);
            Vector3 over = ground + Up(miner, ground) * 1.4f;
            miner.Place(Station.CrewLocation.Planet, over, turn);
            miner.Vehicles.Use(miner.RiderId, over, turn);
            Assert.IsNull(miner.Riding, "gets off");
            Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.HoverBike, out var bike));
            Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.HoverHauler, out var hauler));
            var saved = miner.Vehicles.Capture(true);
            Vector3 offset = Quaternion.Inverse(saved[(int)VehicleKind.HoverHauler].rotation) * (bike - hauler);
            Vector2 a = VehicleBay.Spec(VehicleKind.HoverBike).Footprint, b = VehicleBay.Spec(VehicleKind.HoverHauler).Footprint;
            float reach = Mathf.Min(a.x, a.y) * .5f;
            Debug.Log($"[QA-035] bike left on top of the parked hauler: {offset.x:0.0} m beside, {offset.z:0.0} m along its middle");
            Assert.IsFalse(Mathf.Abs(offset.x) < b.x * .5f + reach - .1f && Mathf.Abs(offset.z) < b.y * .5f + reach - .1f, "the bike does not stand inside the hauler");
            Assert.Less(Vector3.Distance(bike, over), 9, "and stays near its rider");
        }

        /// <summary>S5: on the base teleporter E only said "get off first (E)" and never got off.</summary>
        [UnityTest]
        public IEnumerator Edge06_EGetsOffOnTheTeleporter()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.HoverBike);
            Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.HoverBike, out var home));
            yield return Ride(game, VehicleKind.HoverBike, home);
            var pad = miner.BasePad.transform;
            miner.Place(Station.CrewLocation.Planet, pad.position + Up(miner, pad.position) * 1.3f, miner.transform.rotation);
            yield return new WaitForSeconds(.5f);
            Assert.IsTrue(miner.AtPad, "the rider is on the teleporter");
            yield return game.Press(Key.E);
            yield return null;
            Debug.Log($"[QA-035] E on the teleporter while riding: {(miner.Riding == null ? "gets off" : "still riding")}, menu {miner.Menu}");
            Assert.IsNull(miner.Riding, "E gets off, as the hint says");
            Assert.AreEqual(Station.CrewLocation.Planet, miner.Location);
        }

        /// <summary>S6: every capture of the state (ten times a second with a guest, every save) used to cut the collector's flight short.</summary>
        [UnityTest]
        public IEnumerator Edge07_TheCollectorsFlightSurvivesACaptureOfTheState()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.DriftCollector);
            Vector3 ground = OpenGround(miner, 45, 270);
            miner.Place(Station.CrewLocation.Planet, ground + Up(miner, ground) * 1.2f, Facing(miner, ground));
            yield return new WaitForSeconds(.5f);
            Assert.IsTrue(miner.Vehicles.TryCall(miner.RiderId, miner.transform.position, miner.transform.rotation), "the collector comes");
            Assert.IsTrue(miner.Vehicles.Called(VehicleKind.DriftCollector));
            yield return new WaitForSeconds(.3f);
            miner.Vehicles.Capture(false);
            Assert.IsTrue(miner.Vehicles.Called(VehicleKind.DriftCollector), "it is still on its way after a capture of the state");
            miner.Vehicles.Capture(true);
            Assert.IsTrue(miner.Vehicles.Called(VehicleKind.DriftCollector), "and after a save");
            yield return new WaitForSeconds(VehicleBay.CallSeconds + .3f);
            var body = miner.Vehicles.Body(VehicleKind.DriftCollector);
            Assert.IsTrue(miner.Vehicles.ParkedPosition(VehicleKind.DriftCollector, out var parked));
            Assert.Less(Vector3.Distance(body.position, parked), 1.5f, "it has landed");
        }

        /// <summary>S9: a developer preset took a vehicle away but left its stage, and no save was valid any more.</summary>
        [UnityTest]
        public IEnumerator Edge08_APresetThatTakesAVehicleAwayLeavesAStateThatSaves()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.HoverBike);
            var saved = miner.Vehicles.Capture(false);
            saved[(int)VehicleKind.HoverBike].level = 2;
            miner.Vehicles.Restore(saved, true);
            Assert.AreEqual(2, miner.Vehicles.Level(VehicleKind.HoverBike));
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().ApplyPreset("start"), "preset start");
            yield return null;
            Debug.Log($"[QA-035] after preset start: bike owned {miner.Vehicles.Owned(VehicleKind.HoverBike)}, stage {miner.Vehicles.Level(VehicleKind.HoverBike)}");
            Assert.DoesNotThrow(() => VehicleBay.Validate(miner.Vehicles.Capture(true)), "the state can be saved");
        }

        // ------------------------------------------------------------------ heavy vehicles

        private static IEnumerator Board(GameDriver game, VehicleKind kind)
        {
            var body = game.Miner.Vehicles.Body(kind);
            Assert.NotNull(body);
            game.Miner.Place(Station.CrewLocation.Planet, body.position + body.up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(kind, game.Miner.Riding, "boarded with E");
        }

        private static bool InRock(EarthMining miner, Vector3 world) => miner.Planet.Data.IsSolid(Vector3Int.FloorToInt(Cell(miner, world)));

        /// <summary>How much of the figure (feet, middle, head) lies in rock.</summary>
        private static int Buried(EarthMining miner)
        {
            Vector3 at = miner.transform.position, up = Up(miner, at);
            return (InRock(miner, at - up * .9f) ? 1 : 0) + (InRock(miner, at) ? 1 : 0) + (InRock(miner, at + up * .9f) ? 1 : 0);
        }

        /// <summary>Gets off the heavy vehicle and reports where the figure is put before anything can move it.</summary>
        private static IEnumerator GetOff(GameDriver game, VehicleKind kind, System.Action<int, Vector3> placed)
        {
            var miner = game.Miner;
            miner.Excavations.CompleteAll();
            yield return null;
            Vector3 seat = miner.transform.position;
            miner.Vehicles.UseHeavy(miner.RiderId);
            Assert.IsNull(miner.Riding, "gets off");
            for (int i = 0; i < 4 && Vector3.Distance(miner.transform.position, seat) < .5f; i++) yield return null;
            placed(Buried(miner), miner.transform.position);
        }

        /// <summary>S16: behind a drill in its descending ramp tunnel the exit lies in the rising floor, and the roof fallback was never checked.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Edge09_GettingOffTheDrillInItsRampTunnelPutsTheRiderIntoFreeSpace()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            const VehicleKind kind = VehicleKind.GiantDrill;
            yield return Own(game, kind);
            var saved = miner.Vehicles.Capture(false);
            saved[(int)kind].level = 1;
            saved[(int)kind].pattern = (int)DigPattern.Ramp;
            miner.Vehicles.Restore(saved, true);
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().SetIgnoreHardness(true));
            yield return Board(game, kind);
            Assert.AreEqual(DigPattern.Ramp, miner.Vehicles.Pattern(kind));
            var body = miner.Vehicles.Body(kind);
            var cargo = miner.Vehicles.Cargo(kind);
            cargo.Expand(cargo.Capacity * 8);
            float top = Height(miner, body.position);
            yield return game.HoldFor(22, Key.F, Key.W, Key.C);
            int buried = 0;
            Vector3 exit = default;
            yield return GetOff(game, kind, (b, at) => { buried = b; exit = at; });
            float roof = miner.Placement.Ground.Cast(exit, Up(miner, exit), 30, out float above, out _) ? above : -1;
            yield return new WaitForSeconds(2);
            Debug.Log($"[QA-035] drill ramp tunnel {top - Height(miner, body.position):0.0} m deep: rider put {Vector3.Distance(exit, body.position):0.0} m from the machine, {buried} of 3 points in rock, roof {roof:0.0} m above; 2 s later {Vector3.Distance(miner.transform.position, body.position):0.0} m from the machine, {Buried(miner)} of 3 in rock");
            Assert.Greater(top - Height(miner, body.position), 5, "Test setup: the tunnel is deep enough for a roof");
            Assert.AreEqual(0, buried, "the rider is put into free space");
            Assert.AreEqual(kind, miner.Vehicles.Nearby(miner.transform.position), "and can board again");
        }

        /// <summary>S17: a leviathan that sank straight down lies in uncut rock behind its head; exit and roof were both rock.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Edge10_GettingOffASunkenLeviathanPutsTheRiderIntoFreeSpace()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            const VehicleKind kind = VehicleKind.Leviathan;
            yield return Own(game, kind);
            yield return Board(game, kind);
            var body = miner.Vehicles.Body(kind);
            float top = Height(miner, body.position);
            yield return game.HoldFor(9, Key.C, Key.F);
            int buried = 0;
            Vector3 exit = default;
            yield return GetOff(game, kind, (b, at) => { buried = b; exit = at; });
            yield return new WaitForSeconds(2.5f);
            Debug.Log($"[QA-035] leviathan sunk {top - Height(miner, body.position):0.0} m: rider put {Vector3.Distance(exit, body.position):0.0} m from the keel, {buried} of 3 points in rock; 2.5 s later {Vector3.Distance(miner.transform.position, body.position):0.0} m away, {Buried(miner)} of 3 in rock, boards again: {miner.Vehicles.Nearby(miner.transform.position) == kind}");
            Assert.Greater(top - Height(miner, body.position), 12, "Test setup: it has sunk");
            Assert.AreEqual(0, buried, "the rider is put into free space");
            Assert.AreEqual(kind, miner.Vehicles.Nearby(miner.transform.position), "and can board again");
        }

        /// <summary>S14: a leviathan left 30 m up hung there for good; over dug ground nobody could reach it again.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Edge11_ALeviathanLeftInTheAirComesDown()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            const VehicleKind kind = VehicleKind.Leviathan;
            yield return Own(game, kind);
            yield return Board(game, kind);
            var body = miner.Vehicles.Body(kind);
            float Clearance()
            {
                Vector3 up = Up(miner, body.position);
                return miner.Placement.Ground.Cast(body.position + up * 2, -up, 200, out float d, out _) ? d - 2 : -1;
            }
            float parked = Clearance();
            yield return game.HoldFor(9, Key.Space);
            float risen = Clearance();
            int buried = 0;
            Vector3 exit = default;
            yield return GetOff(game, kind, (b, at) => { buried = b; exit = at; });
            Vector3 exitUp = Up(miner, exit);
            float drop = miner.Placement.Ground.Cast(exit, -exitUp, 200, out float fall, out _) ? fall : -1;
            yield return new WaitForSeconds(12);
            Debug.Log($"[QA-035] leviathan left in the air: keel {parked:0.0} m over the ground when parked, {risen:0.0} m when left, {Clearance():0.0} m 12 s later; its rider was put {drop:0.0} m above the ground");
            Assert.Greater(risen, 15, "Test setup: it has risen");
            Assert.Less(Clearance(), parked + 4, "without a rider it comes down to the ground");
            Assert.Less(drop, 8, "and its rider is not dropped from the sky");
        }

        /// <summary>S18: at a harder layer the drill stood still with its head running and said nothing.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Edge12_TheDrillSaysWhenTheRockGetsTooHard()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            const VehicleKind kind = VehicleKind.GiantDrill;
            yield return Own(game, kind);
            yield return Board(game, kind);
            var body = miner.Vehicles.Body(kind);
            var driver = miner.Vehicles.Driver(kind);
            var cargo = miner.Vehicles.Cargo(kind);
            cargo.Expand(cargo.Capacity * 8);
            float top = Height(miner, body.position);
            game.Hold(Key.F, Key.W, Key.C);
            bool refusedLate = false, saidLate = false, saidEver = false;
            Vector3 before = body.position;
            float last = Time.time + 13;
            for (float end = Time.time + 16; Time.time < end;)
            {
                yield return null;
                saidEver |= driver.TooHard;
                if (Time.time < last) { before = body.position; continue; }
                saidLate |= driver.TooHard;
                refusedLate |= driver.LastRefused > 0 && driver.LastMined == 0;
            }
            game.Release();
            float moved = Vector3.Distance(before, body.position);
            Debug.Log($"[QA-035] stage-0 drill bored {top - Height(miner, body.position):0.0} m down; in the last 3 s it moved {moved:0.00} m, whole cuts refused: {refusedLate}, said too hard: {saidLate} (ever: {saidEver}), full: {driver.Full}, hardest refused {driver.HardestRefused}");
            Assert.IsFalse(driver.Full, "Test setup: the hold has room");
            Assert.IsTrue(moved < .5f && refusedLate, "Test setup: the drill stands at rock it cannot cut");
            Assert.IsTrue(saidLate, "it says that the rock is too hard");
        }

        /// <summary>S11: a save made while riding a heavy vehicle stored the figure at the seat; loaded, it stood inside the machine.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Edge13_AStateSavedInTheDrillLoadsWithTheRiderBesideIt()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            const VehicleKind kind = VehicleKind.GiantDrill;
            yield return Own(game, kind);
            yield return Board(game, kind);
            var body = miner.Vehicles.Body(kind);
            var cargo = miner.Vehicles.Cargo(kind);
            cargo.Expand(cargo.Capacity * 4);
            yield return game.HoldFor(5, Key.F, Key.W, Key.C);
            miner.Excavations.CompleteAll();
            yield return null;
            string path = System.IO.Path.Combine(Application.temporaryCachePath, "ph-edge13.json");
            try
            {
                miner.Crew.Save(path);
                Assert.IsFalse(miner.Crew.LastFailed, "saved");
                miner.Crew.Load(path);
                yield return null;
                yield return null;
                body = miner.Vehicles.Body(kind);
                var box = body.GetComponentInChildren<BoxCollider>();
                Assert.NotNull(box, "the machine has a body collider");
                Physics.SyncTransforms();
                bool inside = Vector3.Distance(box.ClosestPoint(miner.transform.position), miner.transform.position) < .01f;
                int buried = Buried(miner);
                Debug.Log($"[QA-035] loaded a save made in the drill: rider {Vector3.Distance(miner.transform.position, body.position):0.0} m from the machine, inside its body: {inside}, {buried} of 3 points in rock, riding: {miner.Riding}");
                Assert.IsNull(miner.Riding, "a save stores parked vehicles");
                Assert.IsFalse(inside, "the rider does not start inside the machine");
                Assert.AreEqual(0, buried, "nor in the rock");
                yield return new WaitForSeconds(1.5f);
                Assert.AreEqual(kind, miner.Vehicles.Nearby(miner.transform.position), "and can board again");
            }
            finally
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }

        // ------------------------------------------------------------------ crew

        private const int JoinPort = 24798;

        private static IEnumerator Until(TestWorld.GuestProbe guest, System.Func<bool> done, string what, System.Action each = null)
        {
            for (float end = Time.realtimeSinceStartup + 10; Time.realtimeSinceStartup < end && !done();)
            {
                each?.Invoke();
                guest.Tick();
                yield return null;
            }
            Assert.IsTrue(done(), what);
        }

        /// <summary>
        /// S12, S21: the host teleported a guest who was riding (only the guest's own game refused), and a guest whose hold
        /// was full got no word of it.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Edge14_AGuestOnAVehicleIsNotTeleportedAndHearsOfAFullHold()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return Own(game, VehicleKind.HoverBike, VehicleKind.CrystalCrawler);
            miner.Crew.Host(JoinPort);
            Assert.IsTrue(miner.Crew.Hosting);
            try
            {
                using var guest = new TestWorld.GuestProbe(miner.Planet, "fahrzeug-rand", miner.Beams.Settings);
                guest.Join(JoinPort);
                yield return Until(guest, () => guest.Ready, "the guest has the world");
                var member = ((CrewMember[])typeof(ExpeditionCrew).GetField("members", Any).GetValue(miner.Crew))[guest.Seat];
                var bay = miner.Vehicles;
                Assert.IsTrue(bay.ParkedPosition(VehicleKind.HoverBike, out var home));
                Vector3 up = Up(miner, home);
                guest.SendText("vehicle_mount", (int)VehicleKind.HoverBike, null, home, up);
                yield return Until(guest, () => bay.Rider(VehicleKind.HoverBike) == guest.Seat, "the guest rides the bike");
                // From the pad, on the bike: the host must say no, as the guest's own game does.
                var pad = miner.BasePad.transform;
                guest.SendText("teleport", (int)Station.CrewLocation.Station, null, pad.position, Up(miner, pad.position));
                for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;) { guest.Tick(); yield return null; }
                Debug.Log($"[QA-035] guest asks for the teleporter while riding: location {member.Location}, bike ridden by seat {bay.Rider(VehicleKind.HoverBike)}");
                Assert.AreEqual(Station.CrewLocation.Planet, member.Location, "nobody is teleported off a vehicle");
                Assert.AreEqual(guest.Seat, bay.Rider(VehicleKind.HoverBike));
                guest.SendText("vehicle_dismount", (int)VehicleKind.HoverBike, null, home, up);
                yield return Until(guest, () => bay.Rider(VehicleKind.HoverBike) < 0, "the guest gets off");

                // A full hold: the guest who asks to dig is told, like the host.
                const VehicleKind crawler = VehicleKind.CrystalCrawler;
                Assert.IsTrue(bay.ParkedPosition(crawler, out var at));
                var hold = bay.Cargo(crawler);
                hold.TryAdd(MaterialId.Stone, hold.Free);
                Assert.IsTrue(bay.Driver(crawler).Full);
                Vector3 crawlerUp = Up(miner, at);
                guest.SendText("vehicle_mount", (int)crawler, null, at, crawlerUp);
                yield return Until(guest, () => bay.Rider(crawler) == guest.Seat, "the guest rides the crawler");
                // choice = drive flags, target = axes (none), as ExpeditionCrew packs "vehicle_drive".
                float until = Time.realtimeSinceStartup + 3;
                yield return Until(guest, () => guest.Notice == "heavy.full" || Time.realtimeSinceStartup > until, "asked to dig",
                    () => guest.SendBeamNode("vehicle_drive", HeavyControl.DigFlag, 0, 0, 0, at, crawlerUp));
                Debug.Log($"[QA-035] guest digs with a full hold: last notice \"{guest.Notice}\"");
                Assert.AreEqual("heavy.full", guest.Notice, "the guest hears that the hold is full");
            }
            finally { miner.Crew.StopSession(); }
        }

        /// <summary>
        /// S20: a crawler that unloads is not parked. Its rider charged a pulse and left; the release that belongs to letting
        /// go of F then fired with nobody aboard.
        /// </summary>
        [UnityTest]
        public IEnumerator Edge15_ACrawlerWithoutARiderFiresNoPulse()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            const VehicleKind kind = VehicleKind.CrystalCrawler;
            yield return Own(game, kind);
            yield return Board(game, kind);
            var driver = miner.Vehicles.Driver(kind);
            for (int i = 0; i < 4 && driver.Pattern != DigPattern.Pulse; i++) yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Pulse, driver.Pattern);
            var hold = miner.Vehicles.Cargo(kind);
            // Unloading as E at a hopper starts it (no hopper stands here; the state is what counts).
            EarthEquipmentTests.Harvest(miner.Planet, hold, MaterialId.Stone, 5);
            long carried = hold.Amount;
            typeof(HeavyVehicleDriver).GetField("unloadIdleSince", Any).SetValue(driver, Time.time);
            typeof(HeavyVehicleDriver).GetProperty("Unloading").GetSetMethod(true).Invoke(driver, new object[] { true });
            game.Hold(Key.F);
            for (float end = Time.time + 1.5f; Time.time < end;) yield return null;
            Assert.IsTrue(driver.Charging, "F charges while it unloads");
            Assert.IsTrue(driver.Unloading);
            int before = miner.Planet.Data.RemovedCount;
            Assert.IsTrue(miner.Vehicles.Dismount(miner.RiderId, miner.transform.position, miner.transform.rotation));
            yield return new WaitForSeconds(.5f);
            game.Release();
            miner.Excavations.CompleteAll();
            yield return null;
            int cut = miner.Planet.Data.RemovedCount - before;
            Debug.Log($"[QA-035] rider leaves a charging crawler that unloads: {cut} m³ dissolved without a rider, hold {(hold.Amount - carried) / GameDriver.Unit:+0;-0;0} m³");
            Assert.AreEqual(0, cut, "nothing fires without a rider");
            Assert.AreEqual(carried, hold.Amount);
            Assert.IsFalse(driver.Charging);
        }

        /// <summary>
        /// S15: the sinking cannon platform puts heavy machines from under its slab onto the deck (B-09), but a heavy machine
        /// knew only the voxels as ground and dropped through the deck again half a second later.
        /// </summary>
        [UnityTest]
        public IEnumerator Edge16_AHeavyMachineOnTheCannonDeckStaysOnTheDeck()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var root = elevator.transform;
            yield return Own(game, VehicleKind.GiantDrill, VehicleKind.Leviathan);
            // Where LiftOutFromUnder puts a machine: on the deck between tower foot and rim.
            Vector3 spot = root.TransformPoint(new Vector3(rig.TowerFoot + 6, rig.DeckHeight + .15f, 0));
            Vector3 other = root.TransformPoint(new Vector3(-(rig.TowerFoot + 6), rig.DeckHeight + .15f, 0));
            Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward, Up(miner, spot)).normalized, Up(miner, spot));
            Park(miner.Vehicles, VehicleKind.GiantDrill, spot, turn);
            Park(miner.Vehicles, VehicleKind.Leviathan, other, turn);
            yield return new WaitForSeconds(3);
            float Over(VehicleKind kind) => root.InverseTransformPoint(miner.Vehicles.Body(kind).position).y - rig.DeckHeight;
            float drill = Over(VehicleKind.GiantDrill), leviathan = Over(VehicleKind.Leviathan);
            // And with a rider: the simulation runs every frame then.
            miner.Place(Station.CrewLocation.Planet, spot + Up(miner, spot) * 1.2f, turn);
            yield return new WaitForSeconds(.3f);
            bool boarded = miner.Vehicles.TryMount(VehicleKind.GiantDrill, miner.RiderId, miner.transform.position);
            yield return new WaitForSeconds(2);
            float ridden = Over(VehicleKind.GiantDrill);
            Debug.Log($"[QA-035] heavy machines parked on the cannon deck: 3 s later the drill is {drill:0.00} m over the deck, the leviathan {leviathan:0.00} m; boarded: {boarded}, 2 s later {ridden:0.00} m");
            Assert.AreEqual(0, drill, .4f, "the parked drill stays on the deck");
            Assert.AreEqual(0, leviathan, .4f, "the parked leviathan stays on the deck");
            Assert.IsTrue(boarded, "the drill on the deck can be boarded");
            Assert.AreEqual(0, ridden, .4f, "and stays on the deck under its rider");
            Assert.IsTrue(elevator.OnDeck(miner.Vehicles.Body(VehicleKind.GiantDrill).position));
            // Getting off there puts the rider onto the deck, not onto the roof and not into the plinth.
            miner.Vehicles.UseHeavy(miner.RiderId);
            yield return null;
            float feet = root.InverseTransformPoint(miner.transform.position).y - rig.DeckHeight;
            Debug.Log($"[QA-035] rider gets off the drill on the deck: capsule middle {feet:0.00} m over the deck");
            Assert.IsNull(miner.Riding);
            Assert.AreEqual(1.2f, feet, .6f, "the rider stands on the deck beside the machine");
        }

        /// <summary>Puts the builder well away from a building site (hall, apron and assembly zones stay free).</summary>
        private static IEnumerator Stand(EarthMining miner, Vector3 ground)
        {
            miner.Place(Station.CrewLocation.Planet, ground + Facing(miner, ground) * Vector3.right * 45 + Up(miner, ground) * 3, Facing(miner, ground));
            yield return new WaitForSeconds(.3f);
        }

        /// <summary>A grid building at a ground point through the host call a scenario builds with (no reach). Returns its id, 0 with the reason.</summary>
        private static int Build(EarthMining miner, Buildings.BuildingKind kind, Vector3 ground, out string reason)
        {
            var planet = miner.Planet.transform;
            Vector3 aim = planet.InverseTransformPoint(ground);
            var query = new Buildings.BuildQuery
            {
                Kind = kind, Aim = aim,
                Direction = Vector3.ProjectOnPlane(planet.InverseTransformDirection(Facing(miner, ground) * Vector3.forward), aim.normalized).normalized
            };
            var arguments = new object[] { query, ground + Up(miner, ground) * 1.6f, 0f, miner.RiderId, null };
            int id = (int)typeof(Buildings.BuildingRegistry).GetMethod("PlaceFor", Any).Invoke(miner.Buildings, arguments);
            reason = id > 0 ? null : ((Buildings.BuildCheck)arguments[4]).Reason;
            return id;
        }

        /// <summary>
        /// S10: an assembly zone in front of the workshop counted as free while a delivered machine still stood in it (only
        /// other orders were looked at, and heavy bodies are no blockers for the placement), so the next machine was built
        /// into the first one.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Edge17_ASecondMachineIsNotAssembledIntoAParkedOne()
        {
            const VehicleKind drill = VehicleKind.GiantDrill, wheel = VehicleKind.BucketWheel;
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(10000000));
            yield return null;
            var bay = miner.Vehicles;
            var saved = bay.Capture(false);
            saved[(int)drill].owned = saved[(int)wheel].owned = false;
            saved[(int)drill].level = saved[(int)wheel].level = 0;
            bay.Restore(saved, true);
            yield return null;
            Assert.IsFalse(bay.Owned(drill) || bay.Owned(wheel));

            int workshop = 0;
            string reason = null;
            for (int i = 0; i < 12 && workshop == 0; i++)
            {
                Vector3 ground = OpenGround(miner, 110, i * 30);
                yield return Stand(miner, ground);
                workshop = Build(miner, Buildings.BuildingKind.Workshop, ground, out reason);
            }
            Assert.Greater(workshop, 0, "a workshop stands: " + reason);
            yield return new WaitForSeconds(.5f);

            var wallet = miner.Elevator.Freight;
            Assert.IsTrue(bay.TryOrderAt(drill, wallet, true, workshop), "drill ordered: " + bay.OrderCheck(drill, wallet, true));
            for (float end = Time.time + 6; Time.time < end && !bay.OrderPlace(drill, out _, out _);) yield return null;
            Assert.IsTrue(bay.OrderPlace(drill, out Vector3 first, out _), "the drill got its zone: " + bay.OrderStatusKey(drill));
            for (float end = Time.time + 60; Time.time < end && !bay.Owned(drill);) yield return null;
            Assert.IsTrue(bay.Owned(drill), "the drill is delivered: " + bay.OrderStatusKey(drill));
            yield return null;
            yield return null;
            Vector3 parked = bay.LivePosition(drill);
            Assert.Less(Vector3.Distance(parked, first), 3, "and stands in its zone");

            Assert.IsTrue(bay.TryOrderAt(wheel, wallet, true, workshop), "wheel ordered: " + bay.OrderCheck(wheel, wallet, true));
            for (float end = Time.time + 6; Time.time < end && !bay.OrderPlace(wheel, out _, out _);) yield return null;
            bool placed = bay.OrderPlace(wheel, out Vector3 second, out _);
            float apart = placed ? Vector3.Distance(second, parked) : float.PositiveInfinity;
            float bodies = (VehicleBay.Spec(drill).Footprint.magnitude + VehicleBay.Spec(wheel).Footprint.magnitude) * .5f;
            Debug.Log($"[QA-035] second machine ordered while the first stands in its zone: {(placed ? $"built {apart:0.0} m from the parked drill" : "waits (" + bay.OrderStatusKey(wheel) + ")")}; the two bodies need {bodies:0.0} m");
            // Waiting for a free zone is fine; a zone inside the parked machine is not.
            if (placed) Assert.Greater(apart, bodies, "the second machine is not built into the first");
        }

        /// <summary>
        /// S19: a heavy machine looked for buildings only along its centre line. A building beside that line but within the
        /// width of the body did not stop it: the machine drove through its corner.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Edge18_AWideMachineDoesNotDriveThroughABuildingBesideItsCentreLine()
        {
            const VehicleKind kind = VehicleKind.GiantDrill;
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("end"));
            Assert.IsTrue(developer.SetCredits(10000000));
            yield return null;
            int store = 0;
            string reason = null;
            Vector3 ground = default;
            for (int i = 0; i < 12 && store == 0; i++)
            {
                ground = OpenGround(miner, 110, i * 30);
                yield return Stand(miner, ground);
                store = Build(miner, Buildings.BuildingKind.Buffer, ground, out reason);
            }
            Assert.Greater(store, 0, "a store stands: " + reason);
            yield return new WaitForSeconds(.5f);
            Physics.SyncTransforms();
            // What stands there, as the physics sees it.
            Bounds box = default;
            bool any = false;
            foreach (var marker in Object.FindObjectsByType<Buildings.BuildingMarker>(FindObjectsSortMode.None))
            {
                if (marker.Id != store) continue;
                foreach (var part in marker.GetComponentsInChildren<Collider>())
                {
                    if (part.isTrigger || (Planets.Placement.GroundLayer.BlockerMask & (1 << part.gameObject.layer)) == 0) continue;
                    if (any) box.Encapsulate(part.bounds);
                    else box = part.bounds;
                    any = true;
                }
            }
            Assert.IsTrue(any, "the store has a body");
            Vector3 up = Up(miner, box.center);
            Quaternion turn = Facing(miner, box.center);
            Vector3 ahead = turn * Vector3.forward, right = turn * Vector3.right;
            float reach = Mathf.Max(box.extents.x, box.extents.y, box.extents.z);
            Vector2 foot = VehicleBay.Spec(kind).Footprint;
            // The centre line passes the store by 0.9 m, the body is 2.75 m wide to each side.
            Vector3 line = box.center + right * (reach + .9f);
            Assert.IsTrue(miner.Placement.Surface(miner.Planet.transform.InverseTransformDirection(line - ahead * (reach + foot.y * .5f + 9) - Centre(miner)), out var start, out _));
            Park(miner.Vehicles, kind, start, turn);
            yield return null;
            miner.Place(Station.CrewLocation.Planet, start + up * 1.2f, turn);
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(miner.Vehicles.TryMount(kind, miner.RiderId, miner.transform.position));
            yield return new WaitForSeconds(.5f);
            var body = miner.Vehicles.Body(kind);
            var hits = new Collider[8];
            float deepest = 0, driven = 0;
            game.Hold(Key.W);
            for (float end = Time.time + 9; Time.time < end;)
            {
                yield return null;
                driven = Vector3.Dot(body.position - start, ahead);
                // The body as a box over the tracks, a little smaller than the footprint.
                int count = Physics.OverlapBoxNonAlloc(body.position + body.up * 2, new Vector3(foot.x * .5f - .3f, 1.2f, foot.y * .5f - .3f),
                    hits, body.rotation, Planets.Placement.GroundLayer.BlockerMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var marker = hits[i].GetComponentInParent<Buildings.BuildingMarker>();
                    if (!marker || marker.Id != store) continue;
                    // How far the nose is past the near face of the store.
                    deepest = Mathf.Max(deepest, driven + foot.y * .5f - (Vector3.Dot(box.center - start, ahead) - reach));
                }
            }
            game.Release();
            Debug.Log($"[QA-035] drill driven 0.9 m beside a store (r {reach:0.0} m): drove {driven:0.0} m, its body went {deepest:0.0} m into the store");
            Assert.Greater(driven, 3, "the drill drove up to the store");
            Assert.Less(deepest, .6f, "and stops in front of it instead of driving through its corner");
        }
    }
}
