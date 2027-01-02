using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Short function proofs of the buildings in the running game (plan §10): each test builds through the normal
    /// controls (V → category → card → "Platzieren" → grid preview → confirm), uses the building with E and checks a
    /// concrete effect. Developer presets prepare unlocks and credits; because they switch the save's own balance check
    /// off, <see cref="BalanceProbe"/> recomputes the material balance over the test's window.
    /// <para>Run one by one with a filter; no full PlayMode run.</para>
    /// </summary>
    public class BuildingFunctionPlayTests
    {
        private const long Unit = GameDriver.Unit;

        // ------------------------------------------------------------------ helpers

        private static IEnumerator Prepare(GameDriver game, string preset = "mid", long credits = 100000)
        {
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset(preset));
            Assert.IsTrue(developer.SetCredits(credits));
            yield return null;
        }

        /// <summary>V → category → card → "Platzieren", then looks for a valid grid site near home and confirms with E.</summary>
        private static IEnumerator Build(GameDriver game, string id, Ref<int> built = null, int skip = 0, Func<int> counter = null,
            float pitch = 35)
        {
            var miner = game.Miner;
            bool grid = BuildingCatalog.TryGet(id, out var catalogued) && catalogued.Kind != BuildingKind.None;
            counter ??= () => miner.Buildings.Ledger.Count;
            int before = counter();
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            GameDriver.ChooseBuild(id);
            yield return null;
            Assert.AreNotEqual(BuildChoice.None, miner.Planner.Active, id + ": preview after Platzieren");
            var planet = miner.Planet.transform;
            Vector3 home = planet.InverseTransformPoint(game.Player.transform.position).normalized;
            for (int i = skip; i < skip + 48; i++)
            {
                Vector3 side = Quaternion.AngleAxis(i * 77, home) * Vector3.Cross(home, Vector3.right).normalized;
                Vector3 n = (home * 150 + side * (6 + i * 1.5f)).normalized;
                Vector3 up = planet.TransformDirection(n);
                float ground = miner.Planet.Earth.SurfaceRadius(n);
                miner.Place(Station.CrewLocation.Planet, planet.TransformPoint(n * (ground + 1.2f)),
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.forward, up).normalized, up));
                yield return new WaitForSeconds(.2f);
                game.Look(pitch);
                yield return null;
                miner.Planner.Refresh();
                if (!miner.Planner.HasTarget || !miner.Planner.Preview.Valid) continue;
                yield return game.Press(Key.E);
                yield return null;
                if (counter() == before) continue;
                if (built != null && grid) built.Value = miner.Buildings.Ledger[miner.Buildings.Ledger.Count - 1].Id;
                if (miner.Planner.Active != BuildChoice.None) miner.Planner.Cancel();
                yield break;
            }
            Assert.Fail($"no valid site found for {id}: {miner.Planner.Status}");
        }

        private sealed class Ref<T> { public T Value; }

        /// <summary>
        /// V → card → "Platzieren", then the player walks behind a wanted ground spot, aims at it and confirms with E
        /// (spots around it are tried while the preview is red). False when none of them was accepted.
        /// </summary>
        private static IEnumerator BuildAt(GameDriver game, string id, Vector3 spot, Vector3 towards, Ref<int> built, Ref<string> refused = null)
        {
            var miner = game.Miner;
            int before = miner.Buildings.Ledger.Count;
            built.Value = 0;
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            GameDriver.ChooseBuild(id);
            yield return null;
            Assert.AreNotEqual(BuildChoice.None, miner.Planner.Active, id + ": preview after Platzieren");
            Vector3 up = (spot - miner.Planet.transform.position).normalized;
            Vector3 ahead = Vector3.ProjectOnPlane(towards - spot, up).normalized;
            Vector3 across = Vector3.Cross(up, ahead);
            for (int i = 0; i < 17 && miner.Buildings.Ledger.Count == before; i++)
            {
                Vector3 offset = i == 0 ? Vector3.zero : Quaternion.AngleAxis((i - 1) * 45, up) * across * (i <= 8 ? 2 : 4);
                Vector3 ground = GroundAt(miner, spot + offset);
                yield return AimAtPoint(game, GroundAt(miner, ground - ahead * 2.6f) + up * 1.2f, ground);
                miner.Planner.Refresh();
                if (!miner.Planner.HasTarget || !miner.Planner.Preview.Valid)
                {
                    if (refused != null) refused.Value = miner.Planner.Status;
                    continue;
                }
                yield return game.Press(Key.E);
                yield return null;
            }
            if (miner.Planner.Active != BuildChoice.None) miner.Planner.Cancel();
            if (miner.Buildings.Ledger.Count > before) built.Value = miner.Buildings.Ledger[miner.Buildings.Ledger.Count - 1].Id;
        }

        /// <summary>Stands in front of a building's operating side, looking at it.</summary>
        private static IEnumerator Face(GameDriver game, Transform building, float distance = 2.6f, float pitch = 30)
        {
            Vector3 up = building.up;
            Vector3 eye = building.position + building.forward * distance + up * 1.2f;
            game.Miner.Place(Station.CrewLocation.Planet, eye,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(building.position - eye, up).normalized, up));
            game.Look(pitch);
            yield return new WaitForSeconds(.4f);
        }

        /// <summary>
        /// Stands <paramref name="gap"/> metres outside a collider on the side <paramref name="outward"/> (feet at the
        /// height of <paramref name="foot"/>) and looks at its centre with the real camera.
        /// </summary>
        private static IEnumerator AimAt(GameDriver game, Collider target, Vector3 outward, Vector3 foot, float gap = 1.8f)
        {
            var miner = game.Miner;
            Vector3 centre = target.bounds.center;
            Vector3 up = (centre - miner.Planet.transform.position).normalized;
            Vector3 side = Vector3.ProjectOnPlane(outward, up).normalized;
            Vector3 e = target.bounds.extents;
            float reach = Mathf.Abs(side.x) * e.x + Mathf.Abs(side.y) * e.y + Mathf.Abs(side.z) * e.z;
            // The world bounds of a turned box are larger than the box: step back to its real surface at eye height.
            Vector3 far = centre + side * (reach + gap);
            far += up * (Vector3.Dot(foot - far, up) + 1.8f);
            Vector3 near = target.ClosestPoint(far);
            Vector3 stand = near + side * gap;
            stand += up * (Vector3.Dot(foot - stand, up) + 1.2f);
            yield return AimAtPoint(game, stand, Vector3.Lerp(near, centre, .2f));
        }

        /// <summary>Stands at <paramref name="stand"/> and turns the real camera onto a world point (yaw and pitch).</summary>
        private static IEnumerator AimAtPoint(GameDriver game, Vector3 stand, Vector3 aim)
        {
            var miner = game.Miner;
            Vector3 up = (stand - miner.Planet.transform.position).normalized;
            miner.Place(Station.CrewLocation.Planet, stand, Quaternion.LookRotation(Vector3.ProjectOnPlane(aim - stand, up).normalized, up));
            game.Look(0);
            yield return new WaitForSeconds(.4f);
            Vector3 eye = miner.GetComponentInChildren<Camera>().transform.position;
            float flat = Vector3.ProjectOnPlane(aim - eye, up).magnitude;
            game.Look(Mathf.Clamp(Mathf.Atan2(Vector3.Dot(eye - aim, up), flat) * Mathf.Rad2Deg, -70, 80));
            yield return null;
            yield return null;
        }

        /// <summary>What the crosshair rests on (failure messages).</summary>
        private static string Seen(GameDriver game)
        {
            var view = game.Miner.GetComponentInChildren<Camera>().transform;
            return Physics.Raycast(view.position, view.forward, out var hit, 40, ~0, QueryTriggerInteraction.Ignore)
                ? $"{hit.collider.name} at {hit.distance:F1} m, eye {view.position}, target {hit.point}" : $"nothing from {view.position} along {view.forward}";
        }

        /// <summary>
        /// Stands in front of a building and presses E once it is under the crosshair (open models have no front wall:
        /// their foremost solid parts are aimed at one after the other).
        /// </summary>
        private static IEnumerator Use(GameDriver game, Transform building)
        {
            var marker = building.GetComponentInChildren<BuildingMarker>();
            Assert.IsNotNull(marker, building.name + ": BuildingMarker");
            var parts = building.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger)
                .OrderByDescending(c => Vector3.Dot(c.bounds.center - building.position, building.forward)).Take(5).ToArray();
            Assert.IsNotEmpty(parts, building.name + " has solid parts");
            foreach (var part in parts)
            {
                yield return AimAt(game, part, building.forward, building.position);
                if (game.Miner.Buildings.Aimed == marker.Id) break;
            }
            Assert.AreEqual(marker.Id, game.Miner.Buildings.Aimed, $"{building.name} is under the crosshair (sees {Seen(game)})");
            yield return game.Press(Key.E);
            yield return null;
        }

        private static Transform Point(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.EndsWith("." + name, StringComparison.Ordinal) || t.name == name);

        /// <summary>
        /// The material balance over a window of a test: per program material the change of the booked volume (backpacks,
        /// containers, deliveries, chains, robots, vehicles, capsules, building stores, drones, the water tank) must equal
        /// what was really taken from the world in between (mined cells by their original material, pumped water,
        /// harvested plants). Read from a real save file, like the game's own full check.
        /// </summary>
        private sealed class BalanceProbe
        {
            private static readonly MethodInfo Original = typeof(VoxelData).GetMethod("OriginalMaterial",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            private readonly long[] booked = new long[HarvestInventory.MaterialSlots];
            private readonly long[] extracted = new long[HarvestInventory.MaterialSlots];
            public int Cells;

            public static BalanceProbe Take(GameDriver game)
            {
                Assert.IsNotNull(Original, "VoxelData.OriginalMaterial");
                var probe = new BalanceProbe();
                var miner = game.Miner;
                string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
                try
                {
                    miner.Crew.Save(path);
                    var state = ExpeditionSnapshot.Read(path);
                    var cells = state.Cells(miner.Planet);
                    var args = new object[1];
                    if (cells != null)
                        foreach (var cell in cells)
                        {
                            args[0] = cell;
                            int m = (int)(MaterialId)Original.Invoke(miner.Planet.Data, args);
                            if (m >= 0 && m < probe.extracted.Length) probe.extracted[m] += Unit;
                        }
                    probe.Cells = cells?.Length ?? 0;
                    var water = miner.Elevator.WaterSettings;
                    if (water) probe.extracted[(int)MaterialId.Water] += WaterWorks.Drawn(state.waterWorks);
                    probe.extracted[(int)MaterialId.Biomass] += state.plantBiomass;
                    foreach (var spec in miner.Elevator.Freight.Program.Materials) probe.booked[(int)spec.Id] = state.Booked(spec.Id);
                }
                finally
                {
                    File.Delete(path);
                    File.Delete(path + ".bak");
                }
                return probe;
            }

            /// <summary>Volume of a material taken from the world between two probes.</summary>
            public long ExtractedSince(BalanceProbe earlier, MaterialId material) => extracted[(int)material] - earlier.extracted[(int)material];

            public long TotalExtractedSince(BalanceProbe earlier, GameDriver game)
            {
                long total = 0;
                foreach (var spec in game.Miner.Elevator.Freight.Program.Materials) total += ExtractedSince(earlier, spec.Id);
                return total;
            }

            /// <summary>Every cubic metre taken since <paramref name="earlier"/> is booked exactly once.</summary>
            public void AssertBalancedSince(BalanceProbe earlier, GameDriver game, string what)
            {
                foreach (var spec in game.Miner.Elevator.Freight.Program.Materials)
                {
                    int m = (int)spec.Id;
                    Assert.AreEqual(extracted[m] - earlier.extracted[m], booked[m] - earlier.booked[m],
                        $"{what}: balance of {spec.Id} (taken {(extracted[m] - earlier.extracted[m]) / Unit} m³, booked {(booked[m] - earlier.booked[m]) / Unit} m³)");
                }
            }
        }

        private static float BearingTo(GameDriver game, Vector3 eye, Vector3 world)
        {
            var planet = game.Miner.Planet.transform;
            Vector3 up = (eye - planet.position).normalized;
            Vector3 north = Vector3.ProjectOnPlane(planet.up, up);
            return Vector3.SignedAngle(north, Vector3.ProjectOnPlane(world - eye, up), up);
        }

        // ------------------------------------------------------------------ survey station

        [UnityTest]
        public IEnumerator Fn01_TheSurveyStationMarksItsFindInTheWorldAndInTheCompassUntilTheDepositIsMined()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var hud = Object.FindFirstObjectByType<UI.EarthHud>();
            Assert.IsNotNull(hud.SurveyMarker, "Vermessungsmarke fehlt");
            Assert.IsFalse(miner.SurveyMarks.Current.Valid, "no mark before a survey");
            Assert.IsFalse(hud.SurveyMarker.Visible);
            var id = new Ref<int>();
            yield return Build(game, "survey", id);
            var station = miner.Buildings.RootOf(id.Value);
            yield return Use(game, station);
            yield return game.Press(Key.E);
            yield return null;
            yield return game.Press(Key.Escape);
            var target = miner.SurveyMarks.Current;
            Assert.IsTrue(target.Valid, $"E at the station marks a find: {miner.BuildMessage}");
            StringAssert.Contains(target.Material.Name(), miner.BuildMessage, "the message names the same material");
            var planet = miner.Planet;
            Assert.AreEqual(target.Material, planet.Data.MaterialAt(target.Cell), "the marked cell holds that material");
            yield return null;
            yield return null;

            // One target feeds the world column and the compass marker.
            var marker = hud.SurveyMarker;
            Assert.IsTrue(marker.Visible);
            Assert.AreEqual(target.Id, marker.ShownId, "the same target id");
            Assert.AreEqual(target.Material, marker.ShownMaterial, "the same material");
            var column = GameDriver.Require(UI.SurveyMarkerView.WorldName);
            var compass = GameDriver.Require(UI.SurveyMarkerView.CompassName);
            yield return GameDriver.Evidence("vermessung_marke_und_kompass", .3f);
            Vector3 find = planet.transform.TransformPoint(target.Centre);
            Assert.Less(Vector3.Distance(find, marker.TargetWorld), .05f, "the mark stands at the find");
            Vector3 radial = (find - planet.transform.position).normalized;
            Assert.Less(Vector3.Cross(radial, (marker.ColumnFoot - planet.transform.position).normalized).magnitude, 1e-3f,
                "the column stands on the vertical through the find");
            Assert.Less(Vector3.Angle(column.transform.up, radial), .5f, "the column points away from the planet centre");
            // Look towards the find: the compass marker sits at the bearing of the world marker.
            Vector3 eye = Camera.main.transform.position;
            Vector3 up = (eye - planet.transform.position).normalized;
            Vector3 towards = Vector3.ProjectOnPlane(find - eye, up);
            if (towards.sqrMagnitude > .25f)
            {
                miner.Place(Station.CrewLocation.Planet, game.Player.transform.position, Quaternion.LookRotation(towards.normalized, up));
                game.Look(0);
                yield return new WaitForSeconds(.3f);
                eye = Camera.main.transform.position;
                float expected = BearingTo(game, eye, marker.ColumnFoot);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(expected, marker.CompassBearing)), 3f, "bearing of the compass marker and of the world marker");
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(marker.CompassHeading, marker.CompassBearing)), 3f, "looking at it: the marker sits in the middle");
                Assert.IsFalse(marker.CompassClamped);
                var strip = (RectTransform)compass.transform.parent;
                Assert.Less(Mathf.Abs(((RectTransform)compass.transform).anchoredPosition.x - strip.rect.width * .5f), strip.rect.width * .06f,
                    "the marker is drawn in the middle of the strip");
                // Turned away it is clamped to the edge, still the same target.
                miner.Place(Station.CrewLocation.Planet, game.Player.transform.position, Quaternion.LookRotation(-towards.normalized, up));
                yield return new WaitForSeconds(.3f);
                Assert.IsTrue(marker.CompassClamped, "behind the view: clamped to the edge");
                Assert.AreEqual(target.Id, marker.ShownId);
            }
            string label = compass.GetComponentInChildren<TMPro.TextMeshProUGUI>().text;
            StringAssert.Contains(target.Material.Name(), label, "the compass names the material");
            StringAssert.Contains(" m", label, "and the distance");

            // Mining the marked cell moves the target within the deposit; mining the deposit clears both markers.
            var before = BalanceProbe.Take(game);
            miner.Inventory.Resize(100000 * Unit);
            var material = target.Material;
            int firstId = target.Id, mined = 0;
            bool followed = false;
            for (int round = 0; round < 40 && miner.SurveyMarks.Current.Valid; round++)
            {
                var cell = miner.SurveyMarks.Current.Cell;
                Assert.AreEqual(material, miner.SurveyMarks.Current.Material, "the target stays in its deposit");
                Assert.AreEqual(firstId, miner.SurveyMarks.Current.Id, "the same target follows");
                using (planet.Batch())
                {
                    if (round == 0) { if (planet.TryMine(miner.Inventory, cell, out _)) mined++; }
                    else
                        for (int x = -6; x <= 6; x++)
                        for (int y = -6; y <= 6; y++)
                        for (int z = -6; z <= 6; z++)
                        {
                            var c = cell + new Vector3Int(x, y, z);
                            if (planet.Data.MaterialAt(c) == material && planet.TryMine(miner.Inventory, c, out _)) mined++;
                        }
                }
                yield return new WaitForSeconds(.35f);
                if (round == 0 && miner.SurveyMarks.Current.Valid)
                {
                    followed = miner.SurveyMarks.Current.Cell != cell;
                    Assert.IsTrue(followed, "the mined cell is no longer the target");
                    Assert.AreEqual(material, planet.Data.MaterialAt(miner.SurveyMarks.Current.Cell), "the next cell of the deposit");
                }
            }
            Assert.IsFalse(miner.SurveyMarks.Current.Valid, "the deposit is mined: no target");
            yield return null;
            yield return null;
            Assert.IsFalse(marker.Visible, "both markers are gone");
            Assert.AreEqual(0, marker.ShownId);
            Assert.IsNull(GameDriver.Find(UI.SurveyMarkerView.WorldName), "no column");
            Assert.IsNull(GameDriver.Find(UI.SurveyMarkerView.CompassName), "no compass marker");
            Assert.Greater(mined, 0);
            var after = BalanceProbe.Take(game);
            Assert.AreEqual(mined, after.Cells - before.Cells, "the save holds exactly the mined cells");
            after.AssertBalancedSince(before, game, "survey");
            TestContext.WriteLine($"survey: target {firstId} {material}, followed inside the deposit: {followed}, mined {mined} cells until cleared");
        }

        // ------------------------------------------------------------------ field teleporter

        [UnityTest]
        public IEnumerator Fn02_TheBaseTeleporterListsTheFieldTeleportersAndCarriesThePlayerToTheChosenOne()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game, "end");
            var miner = game.Miner;
            var first = new Ref<int>();
            var second = new Ref<int>();
            yield return Build(game, "teleporter", first);
            yield return Build(game, "teleporter", second, 6);
            Assert.AreNotEqual(first.Value, second.Value, "two field teleporters");
            Assert.AreEqual(2, miner.Buildings.Ledger.CountOf(BuildingKind.Teleporter));

            // E on the base pad opens the destination list: the station and both pads.
            yield return ToBasePad(game);
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(FieldMenu.Teleport, miner.Menu, "E at the base teleporter opens the list");
            var hud = Object.FindFirstObjectByType<UI.EarthHud>();
            GameDriver.Require(UI.TeleportScreen.ObjectName);
            yield return GameDriver.Evidence("teleporter_zielliste", .3f);
            Assert.AreEqual(3, hud.Teleports.RowCount, "station + two field teleporters");
            GameDriver.Require(UI.TeleportScreen.RowPrefix + "station");
            var row = GameDriver.Require(UI.TeleportScreen.RowPrefix + second.Value);
            StringAssert.Contains(" m", row.GetComponentInChildren<TMPro.TextMeshProUGUI>().text, "the row names the distance");

            // Choosing no. 2 and the yellow key lands at its arrival point.
            var pad = miner.Buildings.RootOf(second.Value);
            var arrival = Point(pad, BuildingModels.ArrivalName);
            Vector3 expected = arrival ? arrival.position : pad.position - pad.forward * 2;
            GameDriver.Click(UI.TeleportScreen.RowPrefix + second.Value);
            Assert.AreEqual(FieldMenu.Teleport, miner.Menu, "a click on a row only chooses it");
            GameDriver.Click(UI.TeleportScreen.TravelName);
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu, "the list closed");
            Assert.AreEqual(Station.CrewLocation.Planet, miner.Location);
            Assert.Less(Vector3.Distance(game.Player.transform.position, expected), 3f, "arrived at field teleporter 2");
            Assert.Greater(Vector3.Distance(game.Player.transform.position, miner.BasePad.transform.position), 5f, "away from the base");

            // E at the field teleporter opens its window, E again goes back to the base.
            yield return Use(game, pad);
            Assert.AreEqual(FieldMenu.Building, miner.Menu);
            var socket = GameDriver.Require(UI.TeleportPanel.RowPrefix + "basis");
            var primary = GameDriver.Require(UI.BuildingScreen.MainButton);
            Assert.AreSame(primary, socket.GetComponentInParent<UnityEngine.UI.Button>().gameObject, "the base socket and E are one control");
            var other = GameDriver.Require(UI.TeleportPanel.RowPrefix + first.Value);
            Assert.IsNotNull(GameDriver.Child(other, "Fassung"));
            Assert.IsNotNull(GameDriver.Child(other, "Bild"));
            Assert.IsNotNull(other.GetComponent<UnityEngine.UI.Button>());
            var arch = GameDriver.Child(GameDriver.Require(UI.TeleportPanel.PartName), "Tor");
            Assert.IsTrue(arch.GetComponent<UnityEngine.UI.Image>().sprite);
            yield return game.Press(Key.E);
            yield return new WaitForSeconds(.4f);
            Assert.Less(Vector3.Distance(game.Player.transform.position, miner.BasePad.transform.position), 4f, "back at the base teleporter");

            // Demolish no. 2 through the demolish mode; the list has one field row left.
            yield return Face(game, pad);
            long credits = miner.Elevator.Freight.Credits;
            yield return game.Press(Key.N);
            Assert.IsTrue(miner.Demolishing);
            yield return null;
            Assert.AreEqual(DemolishKind.Building, miner.DemolishAim.Kind);
            Assert.AreEqual(second.Value, miner.DemolishAim.Id, "pad 2 is marked");
            yield return game.PressMouse(MouseButton.Left);
            Assert.IsNull(miner.Buildings.Ledger.Find(second.Value), "pad 2 is dismantled");
            Assert.Greater(miner.Elevator.Freight.Credits, credits, "refunded");
            yield return game.PressMouse(MouseButton.Right);
            Assert.IsFalse(miner.Demolishing);
            yield return ToBasePad(game);
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(FieldMenu.Teleport, miner.Menu);
            Assert.AreEqual(2, hud.Teleports.RowCount, "station + the one pad left");
            Assert.IsNull(GameDriver.Find(UI.TeleportScreen.RowPrefix + second.Value), "pad 2 left the list");
            GameDriver.Require(UI.TeleportScreen.RowPrefix + first.Value);

            // The last pad disappears while the list is open: the row goes, a late choice keeps the player at the base.
            Vector3 here = game.Player.transform.position;
            Assert.IsTrue(miner.Buildings.TryRemove(first.Value));
            yield return null;
            yield return null;
            Assert.AreEqual(1, hud.Teleports.RowCount, "only the station is left");
            Assert.IsNull(GameDriver.Find(UI.TeleportScreen.RowPrefix + first.Value));
            Assert.IsFalse(miner.TeleportToField(first.Value), "the vanished target is refused");
            Assert.AreEqual(UI.Localization.Text("teleport.gone"), miner.BuildMessage);
            yield return null;
            Assert.Less(Vector3.Distance(here, game.Player.transform.position), .5f, "the player stays at the base");
            yield return game.Press(Key.Escape);
            Assert.AreEqual(FieldMenu.Closed, miner.Menu);
        }

        // ------------------------------------------------------------------ robots, depot

        /// <summary>Stands beside a robot's body and looks at its collider.</summary>
        private static IEnumerator AimAtRobot(GameDriver game, Transform body)
        {
            var hit = body.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger)
                .OrderByDescending(c => c.bounds.size.sqrMagnitude).FirstOrDefault();
            Assert.IsNotNull(hit, body.name + " has a collider");
            yield return AimAt(game, hit, body.right, body.position, 1.6f);
        }

        private static int RemovedCells(GameDriver game) => game.Miner.Planet.Data.Removed.Count();

        private static IEnumerator WaitForDigging(GameDriver game, int before, float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end && RemovedCells(game) <= before;) yield return new WaitForSeconds(.5f);
        }

        [UnityTest]
        public IEnumerator Fn03_ARobotPlacedFromTheBuildPlanDigsAtOnceAndKeepsTheBalance([Values("robot", "giant")] string id)
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game, "end");
            var miner = game.Miner;
            RobotFleet fleet = id == "giant" ? RobotFleet.Giant : RobotFleet.Precision;
            int Count() => miner.RobotCount(fleet);
            int robots = Count();
            long credits = miner.Elevator.Freight.Credits;
            var before = BalanceProbe.Take(game);
            int cells = RemovedCells(game);
            yield return Build(game, id, null, 4, Count, id == "giant" ? 14 : 35);
            Assert.Less(miner.Elevator.Freight.Credits, credits, "the robot costs credits");
            Assert.AreEqual(robots + 1, Count(), "exactly one robot more");
            int index = Count() - 1;
            Assert.IsTrue(miner.TryRobotStand(fleet, index, out _));
            Transform body = miner.FleetOf(fleet).Body(index);
            var robot = miner.FleetOf(fleet).Robot(index);
            Assert.IsTrue(robot.State == Machines.RobotState.Working || robot.State == Machines.RobotState.Full, $"a placed robot starts at once: {robot.Status}");
            yield return WaitForDigging(game, cells, 25);
            int dug = RemovedCells(game) - cells;
            Assert.Greater(dug, 0, "the robot removed terrain");
            // E opens the window of the robot, E again stops it, so the probe reads a quiet state.
            yield return AimAtRobot(game, body);
            yield return game.UseDevice();
            Assert.AreEqual(Machines.RobotState.Stopped, robot.State, $"E stops the robot: {miner.BuildMessage} (sees {Seen(game)}; body at {body.position})");
            var after = BalanceProbe.Take(game);
            Assert.Greater(after.Cells - before.Cells, 0);
            after.AssertBalancedSince(before, game, id);
            TestContext.WriteLine($"{id} ({fleet}): {after.Cells - before.Cells} cells dug, balance holds");
        }

        [UnityTest]
        public IEnumerator Fn04_TheDepotAllowsASweeperSetsItsZoneInTheDepotScreenAndTheSweeperDigs()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game, "end");
            var miner = game.Miner;
            int Sweepers() => miner.RobotCount(RobotFleet.Sweeper);
            Assert.AreEqual(0, miner.Buildings.Ledger.CountOf(BuildingKind.Depot));

            // Without a depot the card names the lock and no preview starts.
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            GameDriver.ChooseBuild("sweeper");
            yield return null;
            Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "no sweeper preview without a depot");
            Assert.IsNotNull(GameDriver.Find("Baupanel"), "the panel stays open");
            yield return game.Press(Key.Escape);
            Assert.AreEqual(0, Sweepers());

            var depot = new Ref<int>();
            yield return Build(game, "depot", depot);
            yield return game.EvidenceOfBuilding("modell_depot", miner.Buildings.RootOf(depot.Value));
            var before = BalanceProbe.Take(game);
            int cells = RemovedCells(game);
            yield return Build(game, "sweeper", null, 8, Sweepers);
            Assert.AreEqual(1, Sweepers(), "the depot allows the sweeper");
            var fleet = miner.FleetOf(RobotFleet.Sweeper);
            var robot = fleet.Robot(0);
            var zone = robot.Zone;
            Assert.IsTrue(zone.Valid, "placed with a zone");

            // E at the depot opens its list; the sweeper's row opens the sweeper, whose zone row changes its zone while it works.
            yield return Use(game, miner.Buildings.RootOf(depot.Value));
            yield return null;
            GameDriver.Require(UI.DepotScreen.PartName);
            GameDriver.Click(UI.DepotScreen.RowPrefix + 0);
            yield return null;
            yield return null;
            Assert.AreEqual(DeviceKind.Robot, miner.Device.Kind, "the row opens the window of the robot");
            var size = GameDriver.Require(UI.DepotScreen.AreaRow);
            string shown = GameDriver.TextOf(size, "Wert");
            var sides = robot.Spec.Sides;
            Assert.Greater(sides.Count, 1, "a sweeper has a choice of zones");
            GameDriver.Click(UI.DepotScreen.AreaRow);
            yield return null;
            GameDriver.Click(UI.CasingDropdown.OptionName + (sides[0] == zone.Side ? 1 : 0));
            yield return null;
            yield return null;
            string changed = GameDriver.TextOf(size, "Wert");
            Assert.AreNotEqual(shown, changed, "the window shows the new area");
            Assert.AreNotEqual(zone.Side, fleet.Robot(0).Zone.Side, $"the robot's zone changed ({zone} → {fleet.Robot(0).Zone})");
            yield return game.Press(Key.Escape);
            Assert.IsNull(GameDriver.Find(UI.BuildingScreen.ObjectName), "Esc closes the window");

            yield return WaitForDigging(game, cells, 25);
            Assert.Greater(RemovedCells(game) - cells, 0, "the sweeper removed terrain");
            yield return AimAtRobot(game, fleet.Body(0));
            yield return game.UseDevice();
            Assert.AreEqual(Machines.RobotState.Stopped, robot.State, $"E stops the sweeper: {miner.BuildMessage} (sees {Seen(game)})");
            var after = BalanceProbe.Take(game);
            after.AssertBalancedSince(before, game, "sweeper");
            TestContext.WriteLine($"sweeper: {after.Cells - before.Cells} cells dug, balance holds");
        }

        // ------------------------------------------------------------------ water pump, pump hub

        [UnityTest]
        public IEnumerator Fn05_TheWaterPumpFillsItsTankHandsOverWaterAndThePumpHubRaisesTheVolume()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var works = miner.Water;
            var registry = miner.Buildings;
            miner.Inventory.Resize(1000 * Unit);
            var start = BalanceProbe.Take(game);
            long credits = miner.Elevator.Freight.Credits;
            yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
            int id = PumpDriver.Built;
            Assert.Greater(id, 0, $"a shore pump at the mountain lake: {PumpDriver.Refused}");
            var pump = registry.Ledger.Find(id);
            Assert.AreEqual(credits - BuildingCatalog.Get(BuildingKind.ShorePump).Price(0), miner.Elevator.Freight.Credits, "paid once");
            Assert.AreEqual(0, registry.IntakeOf(id).Body, "its intake reaches the mountain lake");
            yield return null;
            Assert.AreEqual(PumpStatus.Pumping, registry.PumpStatusOf(id), "a built pump runs");

            // A measured window without a hub. The pump fills its 10 m³ tank in six seconds, so the tank is emptied all
            // the time: the window measures the pump's rate, not the size of its tank.
            const float window = 9;
            IEnumerator Window()
            {
                for (float until = Time.time + window; Time.time < until;)
                {
                    pump.Content.TransferTo(miner.Inventory, MaterialId.Water);
                    yield return null;
                }
            }
            long drawn = works.Drawn(0), held = pump.Content.Amount + miner.Inventory.AmountOf(MaterialId.Water);
            yield return Window();
            long plain = works.Drawn(0) - drawn;
            Assert.GreaterOrEqual(plain, 10 * Unit, "the pump delivers");
            Assert.AreEqual(plain, pump.Content.Amount + miner.Inventory.AmountOf(MaterialId.Water) - held, "what left the lake is in the tank or was taken");
            // Its window hands the tank over.
            yield return new WaitForSeconds(3);
            long water = miner.Inventory.AmountOf(MaterialId.Water), full = pump.Content.Amount;
            yield return PumpDriver.Use(game, id);
            long taken = miner.Inventory.AmountOf(MaterialId.Water) - water;
            Assert.GreaterOrEqual(taken, Unit, $"at least one cubic metre of water taken: {miner.BuildMessage}");
            Assert.GreaterOrEqual(taken, full, "the whole tank went into the backpack");

            // The pump hub: the same window delivers clearly more.
            Assert.AreEqual(-1, registry.HubLevel);
            yield return Build(game, "pumphub");
            yield return null;
            Assert.AreEqual(0, registry.HubLevel, "the hub raises the rate of every pump");
            pump.Content.TransferTo(miner.Inventory, MaterialId.Water);
            yield return null;
            Assert.AreEqual(PumpStatus.Pumping, registry.PumpStatusOf(id), miner.BuildMessage);
            drawn = works.Drawn(0);
            yield return Window();
            long boosted = works.Drawn(0) - drawn;
            Assert.Greater(boosted, plain * 1.2f, $"with the hub {boosted / Unit} m³ instead of {plain / Unit} m³ in {window} s");
            Assert.Less(miner.Landscape.Water.Level(0), miner.Planet.Earth.LevelOf(0), "the lake's water line sank");
            var end = BalanceProbe.Take(game);
            Assert.Greater(end.ExtractedSince(start, MaterialId.Water), 0);
            end.AssertBalancedSince(start, game, "pump");
            TestContext.WriteLine($"pump: {plain / Unit} m³ in {window} s without the hub, {boosted / Unit} m³ with it; {taken / Unit} m³ handed over");
        }

        [UnityTest]
        public IEnumerator Fn13_ACourierDroneFliesTheSendersLoadToTheReceiverAndNothingIsLost()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game, "end");
            var miner = game.Miner;
            var registry = miner.Buildings;
            var ledger = registry.Ledger;
            var sender = new Ref<int>();
            var receiver = new Ref<int>();
            yield return Build(game, "dronesender", sender);
            Assert.Greater(sender.Value, 0, miner.BuildMessage);
            yield return Build(game, "dronereceiver", receiver, 6);
            Assert.Greater(receiver.Value, 0, miner.BuildMessage);
            Assert.IsNotNull(miner.Beams.FindEndpoint(sender.Value), "the sender takes chains (#240)");
            Assert.IsTrue(miner.Beams.Sources.Any(x => x.Device == BeamDevice.Building && x.SourceId == receiver.Value),
                "the receiver hands out to chains");
            Assert.IsTrue(registry.PadOf(sender.Value).HasValue && registry.PadOf(receiver.Value).HasValue, "both have a landing pad");

            // The route screen opens from the elevator's terminal; the route goes through EarthMining like a guest's.
            if (miner.Planner.Active != BuildChoice.None) yield return game.Press(Key.Escape);
            registry.OpenCourierRoutes();
            yield return null;
            yield return null;
            Assert.AreEqual(FieldMenu.Building, miner.Menu, "the sender's window opens");
            Assert.IsTrue(miner.Device.Same(DeviceTarget.Building(sender.Value)), "the first sender is chosen");
            GameDriver.Require(UI.CourierScreen.PartName);
            miner.CloseMenu();
            var route = CourierRules.With(CourierRules.Default(), CourierRules.TargetField, receiver.Value);
            route = CourierRules.With(route, CourierRules.StartField, (int)CourierStart.MinLoad);
            route = CourierRules.With(route, CourierRules.ThresholdField, 5);
            Assert.IsTrue(miner.ConfigureCourier(sender.Value, route));
            CollectionAssert.AreEqual(route, ledger.Find(sender.Value).Config);

            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 8);
            var after = BalanceProbe.Take(game);
            long stone = miner.Inventory.AmountOf(MaterialId.Stone);
            Assert.AreEqual(8 * Unit, stone);
            // Into the sender's store as a chain would bring it (backpack → building is a booked move).
            Assert.AreEqual(stone, miner.Inventory.TransferTo(ledger.Find(sender.Value).Content, MaterialId.Stone, stone));
            Assert.AreEqual(1, registry.CouriersAtHome, "the sender's drone stands on its open deck (#639)");
            Assert.IsNotNull(GameObject.Find("Heimdrohne:0"));
            bool seen = false, loaded = false, unloaded = false, held = false;
            for (float end = Time.time + 60; Time.time < end && ledger.Find(receiver.Value).Content.AmountOf(MaterialId.Stone) < stone;)
            {
                seen |= registry.CouriersShown > 0 && GameObject.Find("Kurier:0") != null;
                if (ledger.Couriers.Count > 0)
                {
                    // Loading and unloading happen before one's eyes: arm at the crate, material running, drone held.
                    var courier = ledger.Couriers[0];
                    var pose = CourierDock.At(courier.Phase, courier.Progress);
                    bool loading = courier.Phase == CourierPhase.Loading;
                    if (pose.Flow && (loading ? !loaded : courier.Phase == CourierPhase.Unloading && !unloaded))
                    {
                        int at = loading ? sender.Value : receiver.Value;
                        var stream = Art.ModelLibrary.Find(registry.RootOf(at), "Strom");
                        Assert.IsNotNull(stream, "the coupling of the arm");
                        yield return null;
                        yield return null;
                        held |= stream.gameObject.activeInHierarchy;
                        if (loading) loaded = true;
                        else unloaded = true;
                        yield return game.EvidenceOfBuilding(loading ? "drohne_laden" : "drohne_entladen", registry.RootOf(at), .62f);
                    }
                }
                yield return new WaitForSeconds(.1f);
            }
            Assert.IsTrue(seen, "a courier drone was shown under way");
            Assert.IsTrue(loaded, "the crate was filled on the sender's deck");
            Assert.IsTrue(unloaded, "and emptied on the receiver's deck");
            Assert.IsTrue(held, "material ran through the coupling");
            Assert.AreEqual(stone, ledger.Find(receiver.Value).Content.AmountOf(MaterialId.Stone), "the load arrived");
            for (float end = Time.time + 30; Time.time < end && ledger.Couriers.Count > 0;) yield return new WaitForSeconds(.25f);
            Assert.AreEqual(0, ledger.Couriers.Count, "the drone flew home");
            BalanceProbe.Take(game).AssertBalancedSince(after, game, "courier flight");
            TestContext.WriteLine($"courier: 8 m³ stone from sender {sender.Value} to receiver {receiver.Value}");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Fn12_PumpedWaterGoesOverWaterBeamsThroughBallTanksToTheWaterPortAndNothingIsLost()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var registry = miner.Buildings;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            const MaterialId water = MaterialId.Water;
            int port = freight.Program.IndexOf(water) + 1;
            Assert.Greater(port, 0, "water has a port");
            Assert.IsTrue(freight.Unlocks.IsUnlocked(water), "water is unlocked in the mid preset");
            Assert.IsNull(beams.PortProblem(null, port), "the water port is free");
            miner.Inventory.Resize(1000 * Unit);
            var before = BalanceProbe.Take(game);

            // A shore pump at the mountain lake and a ball tank beside it: nothing moves by itself any more (#239).
            yield return PumpDriver.Place(game, BuildingKind.ShorePump, 0);
            int pumpId = PumpDriver.Built;
            Assert.Greater(pumpId, 0, $"a shore pump at the mountain lake: {PumpDriver.Refused}");
            var pump = registry.Ledger.Find(pumpId);
            yield return PumpDriver.PlaceNear(game, BuildingKind.BallTank, registry.RootOf(pumpId).position, 9, 15);
            int nearId = PumpDriver.Built;
            Assert.Greater(nearId, 0, $"a ball tank beside the pump: {PumpDriver.Refused}");
            var near = registry.Ledger.Find(nearId);
            yield return new WaitForSeconds(3);
            Assert.AreEqual(0, near.Content.Amount, "no hand-over without a water beam");

            // A water beam: a mast that draws from the pump's outlet and ends at the tank's inlet, both chosen by hand.
            var pumpOut = beams.Sources.First(x => x.SourceId == pumpId);
            Assert.IsTrue(pumpOut.Water, "a pump feeds water beams");
            var tankIn = beams.FindEndpoint(nearId);
            Assert.IsNotNull(tankIn, "the ball tank takes water beams");
            Vector3 pumpOutlet = GroundAt(miner, pumpOut.OutletPosition), tankInlet = GroundAt(miner, tankIn.InletPosition);
            Vector3 along = Flat(miner, pumpOutlet, tankInlet).normalized;
            yield return ChooseBeam(game, "mast");
            // Planner: the chosen source starts the chain, its water makes it a water line (there is no water card).
            Assert.IsTrue(miner.Planner.ChooseSource(BeamNetwork.LinkOf(pumpOut)), miner.BuildMessage);
            yield return PlaceBeamPart(game, pumpOutlet + along * 2.5f, tankInlet);
            var feed = beams.Active;
            Assert.IsNotNull(feed, "the chain stays open for the next mast");
            Assert.IsTrue(feed.MastStart, "the chain starts with a mast");
            Assert.IsTrue(feed.Water, "a water line: its first source gives the medium");
            Assert.IsTrue(feed.Feeds(BeamNetwork.LinkOf(pumpOut)), "the mast draws from the chosen pump");
            Assert.AreEqual(0, feed.EndpointId, "the tank beside it was not chosen");
            // Planner: a chosen target ends the chain at once, or as soon as a mast reaches it.
            Assert.IsTrue(miner.Planner.ChooseTarget(0, nearId), miner.BuildMessage);
            if (feed.EndpointId == 0)
            {
                Vector3 beside = tankInlet + Vector3.Cross((tankInlet - miner.Planet.transform.position).normalized, along).normalized * 3;
                yield return PlaceBeamPart(game, beside, tankInlet);
            }
            if (miner.Planner.Active != BuildChoice.None) yield return game.Press(Key.Escape);
            Assert.AreEqual(nearId, feed.EndpointId, $"the water beam ends at the ball tank: {miner.BuildMessage}");
            for (float end = Time.time + 90; Time.time < end && near.Content.Amount < 12 * Unit;) yield return new WaitForSeconds(.5f);
            Assert.GreaterOrEqual(near.Content.Amount, 12 * Unit, "more than one pump tank arrived in the ball tank");
            Assert.Less(pump.Content.Amount, pump.Content.Capacity, "the beam keeps the pump from running full");
            Assert.AreEqual(PumpStatus.Pumping, registry.PumpStatusOf(pumpId));
            Assert.IsTrue(registry.TrySwitch(pumpId, true));
            yield return new WaitForSeconds(.5f);
            for (float end = Time.time + 30; Time.time < end && (feed.Chain.Volume > 0 || feed.Chain.Hopper.Amount > 0);) yield return new WaitForSeconds(.5f);
            Assert.AreEqual(miner.Water.Drawn(0), pump.Content.Amount + near.Content.Amount + feed.Chain.Hopper.Amount + feed.Chain.Volume,
                "lake = pump tank + water beam + ball tank");

            // E at the ball tank: its water into the backpack.
            yield return PumpDriver.Use(game, nearId);
            long carried = miner.Inventory.AmountOf(water);
            Assert.GreaterOrEqual(carried, 12 * Unit, miner.BuildMessage);
            Assert.AreEqual(0, near.Content.Amount);

            // A second ball tank about 35 m beyond the water port takes the backpack and feeds a chain to the port.
            Vector3 ring = beams.PortPoint(port);
            Vector3 site = BeyondPort(miner, port, 35);
            Vector3 up = (site - miner.Planet.transform.position).normalized;
            miner.Place(Station.CrewLocation.Planet, site + up * 1.2f, Quaternion.LookRotation(Vector3.ProjectOnPlane(ring - site, up).normalized, up));
            yield return new WaitForSeconds(.4f);
            yield return PumpDriver.PlaceNear(game, BuildingKind.BallTank, site, 0, 9);
            int farId = PumpDriver.Built;
            Assert.Greater(farId, 0, $"a ball tank near the port: {PumpDriver.Refused}");
            var far = registry.Ledger.Find(farId);
            yield return PumpDriver.Use(game, farId);
            Assert.AreEqual(carried, far.Content.AmountOf(water), $"an empty ball tank takes the backpack's water: {miner.BuildMessage}");
            Assert.AreEqual(0, miner.Inventory.AmountOf(water));
            var source = beams.Sources.FirstOrDefault(x => x.SourceId == farId);
            Assert.IsNotNull(source, "the ball tank feeds water beams");
            Vector3 outlet = GroundAt(miner, source.OutletPosition);

            long arrived = AtElevator(freight, water), wanted = freight.NeededForContract(water), delivered = freight.Delivered(water);
            yield return StartAtSource(game, source, outlet + Flat(miner, outlet, ring).normalized * 5, ring);
            var drain = beams.Active;
            yield return MastsToPort(game, drain, port);
            if (miner.Planner.Active != BuildChoice.None) yield return game.Press(Key.Escape);
            Assert.AreEqual(port, drain.Port, $"the chain ends at the water port: {miner.BuildMessage}");
            Assert.IsTrue(drain.Water);
            for (float end = Time.time + 120; Time.time < end && AtElevator(freight, water) - arrived < carried;)
            {
                Assert.AreEqual(carried, far.Content.AmountOf(water) + drain.Chain.Hopper.AmountOf(water) + drain.Chain.Volume + AtElevator(freight, water) - arrived,
                    "tank + chain + elevator stays what was carried");
                yield return null;
            }
            Assert.AreEqual(carried, AtElevator(freight, water) - arrived, "all the water reached the port");
            Assert.AreEqual(0, far.Content.Amount, "the ball tank is empty");
            var after = BalanceProbe.Take(game);
            Assert.AreEqual(miner.Water.Drawn(0), after.ExtractedSince(before, water));
            after.AssertBalancedSince(before, game, "water chain");
            // Water is an ordinary stage material now: the running stage keeps what it needs, the rest is sold on arrival.
            Assert.AreEqual(Math.Max(0, carried - wanted), freight.Delivered(water) - delivered, "what the stage does not need is sold at once");
            TestContext.WriteLine($"water: {carried / Unit} m³ pump → water beam → ball tank → backpack → ball tank → {drain.Masts} masts → port {port}");
        }

        // ------------------------------------------------------------------ tractor beam chains, buffer, sorter

        private static int Nodes(GameDriver game)
        {
            int nodes = 0;
            foreach (var line in game.Miner.Beams.Lines) nodes += line.NodeCount;
            return nodes;
        }

        /// <summary>Ground (terrain or deck) under a world point.</summary>
        private static Vector3 GroundAt(EarthMining miner, Vector3 world)
        {
            Vector3 centre = miner.Planet.transform.position;
            Vector3 up = (world - centre).normalized;
            if (Physics.Raycast(world + up * 14, -up, out var hit, 40, Planets.Placement.GroundLayer.GroundMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            Vector3 n = miner.Planet.transform.InverseTransformDirection(up);
            return miner.Planet.transform.TransformPoint(n * miner.Planet.Earth.SurfaceRadius(n));
        }

        /// <summary>World point <paramref name="distance"/> metres beyond a port, straight away from the tower.</summary>
        private static Vector3 BeyondPort(EarthMining miner, int port, float distance)
        {
            var dock = miner.Elevator.transform;
            Vector3 local = dock.InverseTransformPoint(miner.Beams.PortPoint(port));
            Vector3 flat = new Vector3(local.x, 0, local.z);
            return GroundAt(miner, dock.TransformPoint(flat + flat.normalized * distance));
        }

        private static Vector3 Flat(EarthMining miner, Vector3 from, Vector3 to)
        {
            Vector3 up = (from - miner.Planet.transform.position).normalized;
            return Vector3.ProjectOnPlane(to - from, up);
        }

        /// <summary>V → card → "Platzieren": the preview of the hopper card (a funnel) or the mast card (the mast tool) runs.</summary>
        private static IEnumerator ChooseBeam(GameDriver game, string card)
        {
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            GameDriver.ChooseBuild(card);
            yield return null;
            // Planner: the card decides the part; no card builds a funnel first any more.
            Assert.AreEqual(BuildChoice.Beam, game.Miner.Planner.Active, card + ": chain preview after Platzieren");
            Assert.AreEqual(card == "hopper" ? BeamPart.Funnel : BeamPart.Mast, game.Miner.Planner.Part, card + ": part");
        }

        /// <summary>The mast card, then the standing chain is chosen: a funnel is never extended by itself.</summary>
        private static IEnumerator ContinueWithMasts(GameDriver game, BeamLine line)
        {
            yield return ChooseBeam(game, "mast");
            // Planner: like a click on the chain's last node.
            Assert.IsTrue(game.Miner.Planner.ContinueChain(line), game.Miner.BuildMessage);
            Assert.AreSame(line, game.Miner.Beams.Active, "the chosen chain is open");
        }

        /// <summary>The mast card, a source and the first mast at <paramref name="spot"/>: a chain that draws from this source only.</summary>
        private static IEnumerator StartAtSource(GameDriver game, IBeamSource source, Vector3 spot, Vector3 towards)
        {
            var miner = game.Miner;
            var link = BeamNetwork.LinkOf(source);
            yield return ChooseBeam(game, "mast");
            // Planner: like a click on the source; the next mast starts the chain there.
            Assert.IsTrue(miner.Planner.ChooseSource(link), miner.BuildMessage);
            yield return PlaceBeamPart(game, spot, towards);
            var line = miner.Beams.Active;
            Assert.IsNotNull(line, "the new chain stays open for the next mast");
            Assert.IsTrue(line.MastStart, "the chain starts with a mast");
            Assert.AreEqual(1, line.FeederList.Count, "only the chosen source is linked");
            Assert.IsTrue(line.Feeds(link), "the first mast draws from the chosen source");
            Assert.LessOrEqual(Vector3.Distance(miner.Beams.Orb(line, 0), source.OutletPosition), source.SupplyRange,
                "the first mast stands in the outlet's range");
        }

        /// <summary>
        /// With the mast tool in hand: walks around a building until a click on it would do <paramref name="expected"/>, then
        /// clicks (E).
        /// </summary>
        private static IEnumerator ClickBuilding(GameDriver game, int id, BeamClick expected)
        {
            var miner = game.Miner;
            var root = miner.Buildings.RootOf(id);
            var parts = root.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger)
                .OrderByDescending(c => c.bounds.size.sqrMagnitude).Take(4).ToArray();
            Assert.IsNotEmpty(parts, root.name + " has solid parts");
            bool aimed = false;
            foreach (var side in new[] { root.forward, root.right, -root.right, -root.forward })
            {
                foreach (var part in parts)
                {
                    yield return AimAt(game, part, side, root.position);
                    // Planner: a building under the crosshair is the source of a new chain or the target of the open one.
                    miner.Planner.Refresh();
                    aimed = miner.Planner.HasTarget && miner.Planner.Preview.Valid && miner.Planner.Click == expected;
                    if (aimed) break;
                }
                if (aimed) break;
            }
            Assert.IsTrue(aimed, $"{root.name}: a click would {miner.Planner.Click}, not {expected}: {miner.Planner.Status} (sees {Seen(game)})");
            yield return game.Press(Key.E);
            yield return null;
        }

        /// <summary>
        /// With the chain preview running: walks behind a ground spot, aims at it and builds the next chain part with E
        /// (a few spots around it are tried when the first one is refused).
        /// </summary>
        private static IEnumerator PlaceBeamPart(GameDriver game, Vector3 spot, Vector3 towards)
        {
            var miner = game.Miner;
            int before = Nodes(game);
            Assert.AreEqual(BuildChoice.Beam, miner.Planner.Active, "chain preview is running");
            Vector3 up = (spot - miner.Planet.transform.position).normalized;
            Vector3 ahead = Vector3.ProjectOnPlane(towards - spot, up).normalized;
            Vector3 across = Vector3.Cross(up, ahead);
            string refused = null;
            for (int i = 0; i < 9 && Nodes(game) == before; i++)
            {
                Vector3 ground = GroundAt(miner, i == 0 ? spot : spot + Quaternion.AngleAxis((i - 1) * 45, up) * across * 1.4f);
                yield return AimAtPoint(game, GroundAt(miner, ground - ahead * 2.4f) + up * 1.2f, ground);
                // Planner: only a click on free ground builds; a device or mast under the crosshair means that one.
                miner.Planner.Refresh();
                if (!miner.Planner.HasTarget || !miner.Planner.Preview.Valid || miner.Planner.Click != BeamClick.Place)
                {
                    refused = miner.Planner.Status;
                    continue;
                }
                yield return game.Press(Key.E);
                yield return null;
            }
            Assert.AreEqual(before + 1, Nodes(game), $"chain part near {spot}: {refused} (sees {Seen(game)})");
        }

        /// <summary>
        /// The end of the open chain: the player stands beside its last mast, aims at the port ring and confirms. A mast that
        /// reaches the port is linked, else one more is set in front of it.
        /// </summary>
        private static IEnumerator LinkToPort(GameDriver game, BeamLine line, int port)
        {
            var miner = game.Miner;
            var beams = miner.Beams;
            Vector3 foot = beams.LastFoot;
            Vector3 up = (foot - miner.Planet.transform.position).normalized;
            Vector3 point = beams.PortPoint(port);
            Vector3 side = Vector3.Cross(up, Vector3.ProjectOnPlane(point - foot, up).normalized);
            yield return AimAtPoint(game, GroundAt(miner, foot + side * 1.3f) + up * 1.2f, point);
            // Planner: a click on the ring: Target when the last mast reaches it, else Place in front of it.
            miner.Planner.Refresh();
            Assert.AreEqual(port, miner.Planner.AimedPort, $"the preview names the aimed port (sees {Seen(game)})");
            Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);
            yield return game.Press(Key.E);
            yield return null;
            Assert.AreEqual(port, line.Port, $"linked to the aimed port: {miner.BuildMessage}");
            Assert.IsTrue(beams.IsConnected(line));
        }

        /// <summary>Masts from the chain's end towards a port, then the link (the chain preview of the mast card runs).</summary>
        private static IEnumerator MastsToPort(GameDriver game, BeamLine line, int port)
        {
            var miner = game.Miner;
            var beams = miner.Beams;
            Vector3 point = beams.PortPoint(port);
            for (int i = 0; i < 12 && line.Port == 0 && line.EndpointId == 0; i++)
            {
                Vector3 foot = beams.LastFoot;
                Vector3 way = Flat(miner, foot, point);
                if (way.magnitude <= 10.5f) { yield return LinkToPort(game, line, port); break; }
                yield return PlaceBeamPart(game, foot + way.normalized * Mathf.Clamp(way.magnitude - 10, 3.5f, 6.5f), point);
            }
            Assert.AreEqual(port, line.Port, "the chain ends at the port");
        }

        /// <summary>A free port whose material lies in the terrain and is unlocked.</summary>
        private static int FreePort(GameDriver game, out MaterialId material)
        {
            var freight = game.Miner.Elevator.Freight;
            foreach (var candidate in new[] { MaterialId.Stone, MaterialId.Soil, MaterialId.IronOre })
            {
                int port = freight.Program.IndexOf(candidate) + 1;
                if (port <= 0 || !freight.Unlocks.IsUnlocked(candidate) || game.Miner.Beams.PortProblem(null, port) != null) continue;
                material = candidate;
                return port;
            }
            material = MaterialId.None;
            Assert.Fail("no free port for stone, soil or iron");
            return 0;
        }

        /// <summary>Volume of a material that reached the cannon: stage container, arm, barrel, delivered or sold.</summary>
        private static long AtElevator(EarthFreight freight, MaterialId material) => CannonDriver.Arrived(freight, material);

        /// <summary>E at the chain's hopper: the backpack's matching material goes in.</summary>
        private static IEnumerator LoadHopper(GameDriver game, BeamLine line, Vector3 awayFrom)
        {
            var miner = game.Miner;
            if (miner.Planner.Active != BuildChoice.None)
            {
                yield return game.Press(Key.Escape);
                Assert.AreEqual(BuildChoice.None, miner.Planner.Active, "Esc ends the preview");
            }
            var hopper = Object.FindObjectsByType<BeamHopper>(FindObjectsSortMode.None).FirstOrDefault(h => h.Line == line);
            Assert.IsNotNull(hopper, "the chain's hopper stands in the scene");
            yield return AimAt(game, hopper.GetComponent<Collider>(), hopper.transform.position - awayFrom, hopper.transform.position, 1.6f);
            Assert.AreSame(line, miner.AimedHopper, $"the hopper is under the crosshair (sees {Seen(game)})");
            yield return game.UseDevice();
            yield return null;
        }

        private static long InChain(BeamLine line, MaterialId material) =>
            line.Chain.Hopper.AmountOf(material) + line.Chain.LumpCount * BeamChain.Lump;

        [UnityTest]
        public IEnumerator Fn06_AHopperAndMastsFromTheBuildPlanCarryTheBackpackToTheElevatorPort()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            int port = FreePort(game, out var material);
            Vector3 ring = beams.PortPoint(port);
            int lines = beams.Lines.Count;
            var before = BalanceProbe.Take(game);

            // The hopper card sets a funnel 30 m out for loading by hand; the mast card goes on from it to the aimed port.
            yield return ChooseBeam(game, "hopper");
            yield return PlaceBeamPart(game, BeyondPort(miner, port, 30), ring);
            Assert.AreEqual(lines + 1, beams.Lines.Count, "one chain more");
            var line = beams.LastBuilt;
            Assert.IsNotNull(line);
            Assert.IsTrue(line.IsFunnel(0), "the first part is the hopper");
            Assert.AreEqual(0, line.MastCount);
            Assert.IsNull(beams.Active, "the hopper card builds only the hopper");
            yield return ContinueWithMasts(game, line);
            yield return MastsToPort(game, line, port);
            Assert.GreaterOrEqual(line.MastCount, 2);

            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, material, 5);
            long arrived = AtElevator(freight, material);
            yield return LoadHopper(game, line, ring);
            Assert.AreEqual(0, miner.Inventory.AmountOf(material), "E at the hopper takes the backpack's material");
            int pieces = 0;
            for (float end = Time.time + 60; Time.time < end && AtElevator(freight, material) - arrived < 5 * Unit;)
            {
                yield return new WaitForSeconds(.5f);
                pieces = Mathf.Max(pieces, beams.CargoShown);
            }
            Assert.Greater(pieces, 0, "the cargo is seen in the beam (#247)");
            Assert.AreEqual(5 * Unit, AtElevator(freight, material) - arrived, $"all five cubic metres of {material} reached port {port}");
            Assert.AreEqual(0, InChain(line, material), "nothing is left in the chain");
            var after = BalanceProbe.Take(game);
            Assert.AreEqual(5 * Unit, after.ExtractedSince(before, material));
            after.AssertBalancedSince(before, game, "chain");
            TestContext.WriteLine($"chain: hopper + {line.MastCount} masts to port {port}, 5 m³ {material} booked at the elevator");
        }

        [UnityTest]
        public IEnumerator Fn07_ABufferFedByAChainFeedsASecondChainToThePortAndNothingIsLost()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            int port = FreePort(game, out var material);
            Vector3 ring = beams.PortPoint(port);
            var before = BalanceProbe.Take(game);

            // The buffer store about 35 m beyond the port.
            Vector3 site = BeyondPort(miner, port, 35);
            Vector3 up = (site - miner.Planet.transform.position).normalized;
            miner.Place(Station.CrewLocation.Planet, site + up * 1.2f, Quaternion.LookRotation(Vector3.ProjectOnPlane(ring - site, up).normalized, up));
            yield return new WaitForSeconds(.4f);
            var id = new Ref<int>();
            yield return Build(game, "buffer", id);
            var buffer = miner.Buildings.Ledger.Find(id.Value);
            var endpoint = beams.FindEndpoint(id.Value);
            var source = beams.Sources.FirstOrDefault(x => x.SourceId == id.Value);
            Assert.IsNotNull(endpoint, "the buffer is a chain target");
            Assert.IsNotNull(source, "the buffer feeds masts");
            Vector3 inlet = GroundAt(miner, endpoint.InletPosition), outlet = GroundAt(miner, source.OutletPosition);
            Vector3 away = -Flat(miner, inlet, ring).normalized;

            // Chain 1: hopper behind the buffer, one mast within reach of the inlet, the buffer chosen as its target.
            yield return ChooseBeam(game, "hopper");
            yield return PlaceBeamPart(game, inlet + away * 13, inlet);
            var feed = beams.LastBuilt;
            yield return ContinueWithMasts(game, feed);
            yield return PlaceBeamPart(game, inlet + away * 6.5f, inlet);
            Assert.AreEqual(0, feed.EndpointId, "a mast beside an inlet links nothing by itself");
            // Planner: like a click on the buffer with the chain open.
            Assert.IsTrue(miner.Planner.ChooseTarget(0, id.Value), miner.BuildMessage);
            Assert.AreEqual(id.Value, feed.EndpointId, $"the chosen buffer is the chain's target: {miner.BuildMessage}");

            // 7 m³ in two loads (the hopper holds 6 m³).
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, material, 7);
            for (int load = 0; load < 6 && miner.Inventory.AmountOf(material) > 0; load++)
            {
                yield return LoadHopper(game, feed, inlet);
                yield return new WaitForSeconds(1.5f);
            }
            Assert.AreEqual(0, miner.Inventory.AmountOf(material), "the whole load went into the hopper");
            for (float end = Time.time + 60; Time.time < end && buffer.Content.AmountOf(material) < 7 * Unit;) yield return new WaitForSeconds(.5f);
            Assert.AreEqual(7 * Unit, buffer.Content.AmountOf(material), "the buffer holds the 7 m³ that came through the chain");
            Assert.AreEqual(0, InChain(feed, material));

            // Chain 2: masts straight from the buffer to the port, no hopper in between. The buffer hands over by itself.
            long arrived = AtElevator(freight, material);
            yield return StartAtSource(game, source, outlet + Flat(miner, outlet, ring).normalized * 5, ring);
            var drain = beams.Active;
            Assert.AreNotSame(feed, drain);
            yield return MastsToPort(game, drain, port);
            if (miner.Planner.Active != BuildChoice.None) yield return game.Press(Key.Escape);
            bool between = false;
            for (float end = Time.time + 90; Time.time < end && AtElevator(freight, material) - arrived < 7 * Unit;)
            {
                long stored = buffer.Content.AmountOf(material), there = AtElevator(freight, material) - arrived;
                // Rest = inflow − outflow: what left the buffer is in the chain or at the elevator, nothing twice.
                Assert.AreEqual(7 * Unit, stored + InChain(drain, material) + there, "buffer + chain + elevator stays 7 m³");
                between |= stored > 0 && stored < 7 * Unit;
                yield return null;
            }
            Assert.AreEqual(7 * Unit, AtElevator(freight, material) - arrived, "all 7 m³ reached the port through the outlet");
            Assert.AreEqual(0, buffer.Content.AmountOf(material), "the buffer is empty");
            Assert.IsTrue(between, "the buffer was seen partly emptied on the way");
            var after = BalanceProbe.Take(game);
            Assert.AreEqual(7 * Unit, after.ExtractedSince(before, material));
            after.AssertBalancedSince(before, game, "buffer chains");
            TestContext.WriteLine($"buffer: 7 m³ {material} in through a chain, out through {drain.Masts} masts to port {port}");
        }

        [UnityTest]
        public IEnumerator Fn14_NothingLinksByItselfClicksOnSourceAndTargetDoAndADemolishedBuildingIsLetGo()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            int port = FreePort(game, out _);
            Vector3 ring = beams.PortPoint(port);
            Vector3 site = BeyondPort(miner, port, 35);
            Vector3 up = (site - miner.Planet.transform.position).normalized;
            miner.Place(Station.CrewLocation.Planet, site + up * 1.2f, Quaternion.LookRotation(Vector3.ProjectOnPlane(ring - site, up).normalized, up));
            yield return new WaitForSeconds(.4f);
            var id = new Ref<int>();
            yield return Build(game, "buffer", id);
            var source = beams.Sources.First(x => x.SourceId == id.Value);
            var link = BeamNetwork.LinkOf(source);
            Vector3 outlet = GroundAt(miner, source.OutletPosition), inlet = GroundAt(miner, beams.FindEndpoint(id.Value).InletPosition);
            Vector3 away = -Flat(miner, inlet, ring).normalized;

            // A free mast beside the inlet links nothing; a click on the buffer makes it the target of the open chain.
            yield return ChooseBeam(game, "mast");
            yield return PlaceBeamPart(game, inlet + away * 6.5f, inlet);
            var feed = beams.Active;
            Assert.IsNotNull(feed, "the chain stays open for the next mast");
            Assert.IsTrue(feed.MastStart, "a chain starts with a mast");
            Assert.AreEqual(0, feed.EndpointId, "a mast beside an inlet has no target by itself");
            Assert.AreEqual(0, feed.FeederList.Count, "and no source");
            Assert.AreEqual(0, beams.LastProposal, "nothing is proposed");
            yield return ClickBuilding(game, id.Value, BeamClick.Target);
            Assert.AreEqual(id.Value, feed.EndpointId, miner.BuildMessage);
            Assert.AreEqual(0, feed.FeederList.Count, "the click gave a target, not a source");

            // A free mast beside the outlet links nothing either.
            Vector3 beside = outlet + Flat(miner, outlet, ring).normalized * 5;
            yield return PlaceBeamPart(game, beside, ring);
            var drain = beams.Active;
            Assert.AreNotSame(feed, drain, "the first chain ended at its target");
            Assert.AreEqual(0, drain.FeederList.Count, "a mast beside an outlet has no source by itself");
            Assert.AreEqual(0, drain.EndpointId);
            Assert.AreEqual(0, beams.LastProposal);

            // A click on the buffer (no chain open) takes it as the source, a click on the mast links it.
            miner.Planner.EndChain();
            Assert.IsNull(beams.Active);
            yield return ClickBuilding(game, id.Value, BeamClick.Source);
            Assert.AreEqual(link, miner.Planner.Source, miner.BuildMessage);
            Assert.AreEqual(0, drain.FeederList.Count, "choosing a source links nothing yet");
            Vector3 foot = miner.Planet.transform.TransformPoint(drain.NodeLocal(0));
            yield return AimAtPoint(game, GroundAt(miner, foot + Flat(miner, outlet, ring).normalized * 2.4f) + (foot - miner.Planet.transform.position).normalized * 1.2f, foot);
            // Planner: a remembered source and the first mast of a chain: Feed.
            miner.Planner.Refresh();
            Assert.AreEqual(BeamClick.Feed, miner.Planner.Click, $"{miner.Planner.Status} (sees {Seen(game)})");
            Assert.IsTrue(miner.Planner.Preview.Valid, miner.Planner.Status);
            yield return game.Press(Key.E);
            yield return null;
            Assert.IsTrue(drain.Feeds(link), $"the clicked source is linked: {miner.BuildMessage}");
            Assert.AreEqual(1, drain.FeederList.Count);

            // The chain has no target yet; its empty source keeps a visible beam.
            if (miner.Planner.Active != BuildChoice.None) yield return game.Press(Key.Escape);
            Assert.AreEqual(BeamLinkState.NoTarget, beams.FeedState(drain, link));
            yield return new WaitForSeconds(.5f);
            Assert.IsTrue(beams.GetComponentsInChildren<Transform>().Any(x => x.name.StartsWith("Zuleitung")), "a link to an empty source is visible");

            // The link mode marks the partners; unlinking makes the buffer a possible source again.
            Assert.IsTrue(miner.StartLinking());
            yield return new WaitForSeconds(.4f);
            Assert.Greater(miner.LinkMarks.Shown, 0, "the chains are marked");
            // A single mast is both ends of its chain: its sources are asked for by name.
            Assert.IsTrue(miner.ChooseLinkLine(drain, 0, true));
            yield return new WaitForSeconds(.4f);
            int possible = miner.LinkMarks.Possible;
            Assert.IsTrue(miner.LinkSource(drain, link, true));
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(possible + 1, miner.LinkMarks.Possible, "the unlinked buffer is offered");
            Assert.IsTrue(miner.LinkSource(drain, link, false), miner.BuildMessage);
            miner.StopLinking();
            Assert.AreEqual(0, miner.LinkMarks.Shown);

            // Demolishing the buffer clears the first chain's target and the second one's source.
            Assert.IsTrue(miner.Buildings.TryRemove(id.Value), miner.BuildMessage);
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(0, feed.EndpointId, "the chain lets go of a demolished target");
            Assert.IsFalse(feed.HasTarget);
            Assert.AreEqual(0, drain.FeederList.Count, "and of a demolished source");
        }

        [UnityTest]
        public IEnumerator Fn08_ASorterSendsItsFilterMaterialOnAndKeepsTheRestForAnotherOutlet()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            int port = FreePort(game, out var sorted);
            var other = sorted == MaterialId.Soil ? MaterialId.Stone : MaterialId.Soil;
            Vector3 ring = beams.PortPoint(port);
            var before = BalanceProbe.Take(game);

            // The sorter about 35 m beyond the port (#238: no reserve port, no coupling).
            Vector3 site = BeyondPort(miner, port, 35);
            Vector3 up = (site - miner.Planet.transform.position).normalized;
            miner.Place(Station.CrewLocation.Planet, site + up * 1.2f, Quaternion.LookRotation(Vector3.ProjectOnPlane(ring - site, up).normalized, up));
            yield return new WaitForSeconds(.4f);
            var id = new Ref<int>();
            yield return Build(game, "sorter", id);
            Assert.Greater(id.Value, 0, miner.BuildMessage);
            var sorter = miner.Buildings.Ledger.Find(id.Value);
            var endpoint = beams.FindEndpoint(id.Value);
            Assert.IsNotNull(endpoint);
            Assert.IsTrue(endpoint.Available, "a sorter works on its own");
            var outlets = beams.Sources.Where(x => x.Device == BeamDevice.Building && x.SourceId == id.Value).OrderBy(x => x.Outlet).ToArray();
            Assert.AreEqual(SorterRules.Outlets, outlets.Length, "outlets A, B and C");

            // Rules: A filters the port's material, B takes the rest (and stays unlinked).
            var rules = SorterRules.With(SorterRules.Default(), 0, SorterMode.Filter, SorterRules.Bit(sorted), 1);
            rules = SorterRules.With(rules, 1, SorterMode.Rest, 0, 1);
            Assert.IsTrue(miner.ConfigureSorter(id.Value, rules));
            CollectionAssert.AreEqual(rules, sorter.Config);

            // Chain in: hopper behind the sorter, one mast within reach of the inlet, the sorter chosen as its target.
            Vector3 inlet = GroundAt(miner, endpoint.InletPosition), outlet = GroundAt(miner, outlets[0].OutletPosition);
            Vector3 away = -Flat(miner, inlet, ring).normalized;
            yield return ChooseBeam(game, "hopper");
            yield return PlaceBeamPart(game, inlet + away * 13, inlet);
            var feed = beams.LastBuilt;
            yield return ContinueWithMasts(game, feed);
            yield return PlaceBeamPart(game, inlet + away * 6.5f, inlet);
            Assert.AreEqual(0, feed.EndpointId, "a mast beside an inlet links nothing by itself");
            // Planner: like a click on the sorter with the chain open.
            Assert.IsTrue(miner.Planner.ChooseTarget(0, id.Value), miner.BuildMessage);
            Assert.AreEqual(id.Value, feed.EndpointId, $"the chosen sorter is the chain's target: {miner.BuildMessage}");

            // Chain out: masts from outlet A to the port; B and C stay unlinked although they are in reach.
            yield return StartAtSource(game, outlets[0], outlet + Flat(miner, outlet, ring).normalized * 5, ring);
            var drain = beams.Active;
            Assert.AreNotSame(feed, drain);
            yield return MastsToPort(game, drain, port);
            if (miner.Planner.Active != BuildChoice.None) yield return game.Press(Key.Escape);

            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, sorted, 3);
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, other, 2);
            long arrived = AtElevator(freight, sorted), otherArrived = AtElevator(freight, other);
            yield return LoadHopper(game, feed, inlet);
            Assert.AreEqual(0, miner.Inventory.AmountOf(sorted) + miner.Inventory.AmountOf(other), "both materials went into the hopper");
            for (float end = Time.time + 90; Time.time < end &&
                 (AtElevator(freight, sorted) - arrived < 3 * Unit || sorter.Content.AmountOf(other) < 2 * Unit);) yield return new WaitForSeconds(.5f);
            Assert.AreEqual(3 * Unit, AtElevator(freight, sorted) - arrived, "outlet A sent its material to the port");
            Assert.AreEqual(2 * Unit, sorter.Content.AmountOf(other), "the rest waits for outlet B");
            Assert.AreEqual(otherArrived, AtElevator(freight, other), "nothing else reached the elevator");
            Assert.AreEqual(0, InChain(drain, other), "A never handed out the rest");
            var after = BalanceProbe.Take(game);
            after.AssertBalancedSince(before, game, "sorter chain");
            TestContext.WriteLine($"sorter: 3 m³ {sorted} through outlet A to port {port}, 2 m³ {other} wait for outlet B");
        }

        [UnityTest]
        public IEnumerator Fn11_TwoRobotZonesSnapFlushSideBySideAndShareNoCell()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game, "end");
            var miner = game.Miner;
            var fleet = miner.FleetOf(RobotFleet.Precision);
            yield return Build(game, "depot");
            var before = BalanceProbe.Take(game);
            var untouched = new HashSet<Vector3Int>(miner.Planet.Data.Removed);
            yield return Build(game, "robot", null, 10, () => fleet.Count);
            var zone = fleet.Robot(0).Zone;

            // The aim still rests on the first zone, half a metre inside its edge: the preview jumps to the free neighbour.
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            GameDriver.ChooseBuild("robot");
            yield return null;
            Assert.AreEqual(BuildChoice.Robot, miner.Planner.Active);
            var planet = miner.Planet.transform;
            var next = default(Machines.RobotZone);
            string seen = "";
            foreach (var step in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
            {
                var neighbour = fleet.Grid.Neighbour(in zone, step.x, step.y);
                float radius = miner.Planet.Earth.Radius, inside = .5f - .5f / fleet.Grid.Width(in zone, radius);
                Vector3 Ground(float u, float v) => GroundAt(miner, planet.TransformPoint(fleet.Grid.Direction(in zone, .5f + u, .5f + v) * radius));
                // The player stands beside the zone and looks along its edge.
                Vector3 aim = Ground(step.x * inside, step.y * inside);
                Vector3 beside = Ground(step.x * inside + step.y * .6f, step.y * inside + step.x * .6f);
                yield return AimAtPoint(game, beside + (beside - planet.position).normalized * 1.2f, aim);
                miner.Planner.Refresh();
                seen += $"{step}: {miner.Planner.RobotOrder.Zone} {miner.Planner.Status}, sees {Seen(game)}; ";
                if (miner.Planner.RobotOrder.Zone != neighbour || !miner.Planner.Preview.Valid) continue;
                yield return game.Press(Key.E);
                yield return null;
                if (fleet.Count < 2) continue;
                next = neighbour;
                break;
            }
            Assert.IsTrue(next.Valid, $"the second zone beside {zone}: {seen}");
            Assert.AreEqual(next, fleet.Robot(1).Zone);
            Assert.IsFalse(next.Overlaps(in zone));
            Assert.AreEqual(BuildChoice.Robot, miner.Planner.Active, "the mode stays open for the next robot");
            miner.Planner.Cancel();

            for (float end = Time.time + 25; Time.time < end && (fleet.Robot(0).Strokes < 2 || fleet.Robot(1).Strokes < 2);) yield return null;
            for (int i = 0; i < 2; i++)
                for (int use = 0; use < 4 && fleet.Robot(i).State != Machines.RobotState.Stopped; use++) fleet.Switch(i);
            yield return null;
            int left = 0, right = 0;
            foreach (var cell in miner.Planet.Data.Removed)
            {
                if (untouched.Contains(cell)) continue;
                bool a = fleet.Grid.Contains(in zone, cell), b = fleet.Grid.Contains(in next, cell);
                Assert.IsTrue(a ^ b, $"{cell} belongs to exactly one zone");
                if (a) left++; else right++;
            }
            Assert.Greater(left, 0, "the first robot digs");
            Assert.Greater(right, 0, "the second robot digs");
            BalanceProbe.Take(game).AssertBalancedSince(before, game, "two robots");
            TestContext.WriteLine($"zones {zone} and {next}: {left} and {right} cells");
        }

        // ------------------------------------------------------------------ demolish mode: chain parts and robots

        [UnityTest]
        public IEnumerator Fn10_TheDemolishModeRemovesMastHopperAndRobotOnceEachWithTheirRefunds()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game);
            var miner = game.Miner;
            var beams = miner.Beams;
            var freight = miner.Elevator.Freight;
            int port = FreePort(game, out _);
            Vector3 ring = beams.PortPoint(port);
            int lines = beams.Lines.Count;

            // A hopper with one mast (not connected) and a robot, all from the build plan.
            yield return ChooseBeam(game, "hopper");
            yield return PlaceBeamPart(game, BeyondPort(miner, port, 30), ring);
            var line = beams.LastBuilt;
            yield return ContinueWithMasts(game, line);
            yield return PlaceBeamPart(game, BeyondPort(miner, port, 23), ring);
            Assert.AreEqual(1, line.MastCount);
            Vector3 mastFoot = beams.LastFoot;
            const RobotFleet fleet = RobotFleet.Precision;
            int Robots() => miner.RobotCount(fleet);
            int robots = Robots();
            yield return Build(game, "robot", null, 4, Robots);
            Assert.AreEqual(robots + 1, Robots());
            // A placed robot digs at once: stopped here, so no terrain changes below.
            miner.FleetOf(fleet).Robot(robots).Toggle();
            yield return new WaitForSeconds(1);
            int cells = RemovedCells(game);
            Transform body = miner.FleetOf(fleet).Body(robots);
            long credits = freight.Credits;

            // N on foot starts the mode.
            yield return game.Press(Key.N);
            Assert.IsTrue(miner.Demolishing, "N starts the demolish mode");
            var hopper = Object.FindObjectsByType<BeamHopper>(FindObjectsSortMode.None).First(h => h.Line == line);
            var hopperBody = hopper.GetComponent<Collider>();

            // The hopper still carries a mast: named with the lock, a click keeps it.
            yield return AimAt(game, hopperBody, hopper.transform.position - ring, hopper.transform.position, 1.6f);
            var aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.BeamNode, aim.Kind, $"the hopper is the target (sees {Seen(game)})");
            Assert.AreEqual(0, aim.Node);
            Assert.IsFalse(aim.Allowed, "a hopper with masts is locked");
            Assert.AreEqual(DemolishRules.RemoveMastsFirstKey, aim.LockReason);
            yield return game.PressMouse(MouseButton.Left);
            yield return null;
            Assert.AreEqual(2, line.NodeCount, "the locked hopper stays");
            Assert.AreEqual(credits, freight.Credits, "nothing refunded");

            // The mast: marked, removed with one click and one refund; a second click removes nothing.
            Vector3 up = (mastFoot - miner.Planet.transform.position).normalized;
            Vector3 side = Vector3.Cross(up, Flat(miner, mastFoot, ring).normalized);
            // Aiming at its foot on the ground names it ...
            yield return AimAtPoint(game, GroundAt(miner, mastFoot + side * 2.4f) + up * 1.2f, mastFoot);
            aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.BeamNode, aim.Kind, $"the mast's foot is the target (sees {Seen(game)})");
            Assert.AreEqual(1, aim.Node);
            // ... and so does the crosshair on the pole (the mast has no collider; the ground behind it is metres away).
            yield return AimAtPoint(game, GroundAt(miner, mastFoot + side * 2.4f) + up * 1.2f, mastFoot + up * 1.8f);
            aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.BeamNode, aim.Kind, $"the mast's pole is the target (sees {Seen(game)})");
            yield return GameDriver.Evidence("abbau_mast_markiert", .3f);
            Assert.AreEqual(1, aim.Node);
            Assert.IsTrue(aim.Allowed);
            int mastRefund = aim.Refund;
            Assert.Greater(mastRefund, 0);
            Assert.IsNotNull(miner.DemolishMarked, "the mast is marked");
            yield return game.PressMouse(MouseButton.Left);
            yield return null;
            Assert.AreEqual(0, line.MastCount, "the mast is gone");
            Assert.AreEqual(credits + mastRefund, freight.Credits, "its price is back");
            yield return game.PressMouse(MouseButton.Left);
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(1, line.NodeCount, "the second click removed nothing");
            Assert.AreEqual(credits + mastRefund, freight.Credits);
            Assert.IsTrue(miner.Demolishing, "the mode stays on");

            // Now the hopper is free (the chain's scene objects were rebuilt without the mast).
            hopper = Object.FindObjectsByType<BeamHopper>(FindObjectsSortMode.None).First(h => h.Line == line);
            hopperBody = hopper.GetComponent<Collider>();
            yield return AimAt(game, hopperBody, hopper.transform.position - ring, hopper.transform.position, 1.6f);
            aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.BeamNode, aim.Kind, $"the hopper again (sees {Seen(game)})");
            Assert.IsTrue(aim.Allowed, "without masts the hopper can go");
            int hopperRefund = aim.Refund;
            Assert.Greater(hopperRefund, 0);
            yield return game.PressMouse(MouseButton.Left);
            yield return null;
            Assert.AreEqual(lines, beams.Lines.Count, "the chain is gone");
            Assert.AreEqual(credits + mastRefund + hopperRefund, freight.Credits);

            // The robot: two triggers in one frame remove exactly one.
            yield return AimAtRobot(game, body);
            aim = miner.DemolishAim;
            Assert.AreEqual(DemolishKind.Robot, aim.Kind, $"the robot is the target (sees {Seen(game)}, mode {miner.Demolishing}, menu {miner.Menu}, " +
                $"{miner.Location}, robot {Robots()}/{robots} {miner.BuildMessage})");
            Assert.IsTrue(aim.Allowed);
            int robotRefund = aim.Refund;
            Assert.Greater(robotRefund, 0);
            Assert.IsTrue(miner.DemolishAimed(), "removed");
            Assert.IsFalse(miner.DemolishAimed(), "the second trigger of the same frame does nothing");
            Assert.AreEqual(robots, Robots(), "exactly one robot less");
            Assert.AreEqual(credits + mastRefund + hopperRefund + robotRefund, freight.Credits, "one refund each");

            // RMB ends the mode.
            yield return game.PressMouse(MouseButton.Right);
            yield return null;
            Assert.IsFalse(miner.Demolishing, "RMB ends the mode");
            Assert.AreEqual(cells, RemovedCells(game), "no terrain was touched");
            TestContext.WriteLine($"demolish: mast +{mastRefund} Cr, hopper +{hopperRefund} Cr, robot ({fleet}) +{robotRefund} Cr");
        }

        // ------------------------------------------------------------------ drone hangar

        [UnityTest]
        public IEnumerator Fn09_TheDroneHangarSalvagesAFreeCutBlockOf27CubicMetres()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Prepare(game, "end");
            var miner = game.Miner;
            var planet = miner.Planet;
            var frame = planet.transform;
            var freight = miner.Elevator.Freight;
            miner.Inventory.Resize(5000 * Unit);
            var before = BalanceProbe.Take(game);

            var id = new Ref<int>();
            yield return Build(game, "hangar", id);
            var root = miner.Buildings.RootOf(id.Value);
            Assert.IsNotNull(miner.Drones, "the drone fleet runs");
            yield return game.EvidenceOfBuilding("modell_hangar", root);

            // A 3 × 3 × 3 m block 45 m from the hangar, 5 m under the surface: everything around it is dug away.
            Vector3 home = frame.InverseTransformPoint(root.position);
            Vector3 n = (home + Vector3.Cross(home.normalized, Vector3.right).normalized * 45).normalized;
            Vector3Int centre = Vector3Int.FloorToInt(n * (planet.Earth.SurfaceRadius(n) - 5));
            Vector3 middle = (Vector3)centre + Vector3.one * .5f;
            Vector3 world = frame.TransformPoint(middle);
            planet.EnsureLoadedAround(world, 32);
            yield return new WaitForSeconds(1);
            var block = new HashSet<Vector3Int>();
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
                block.Add(centre + new Vector3Int(x, y, z));
            foreach (var cell in block)
            {
                Assert.IsFalse(planet.Data.IsRemoved(cell), "the block is untouched terrain");
                Assert.AreNotEqual(MaterialId.None, planet.Data.MaterialAt(cell), "the block is solid");
                Assert.IsFalse(miner.IsFoundation(cell));
            }
            int cut = 0;
            using (planet.Batch())
            {
                for (int x = -12; x <= 12; x++)
                for (int y = -12; y <= 12; y++)
                for (int z = -12; z <= 12; z++)
                {
                    var cell = centre + new Vector3Int(x, y, z);
                    if (block.Contains(cell)) continue;
                    Vector3 d = new Vector3(x, y, z);
                    float height = Vector3.Dot(d, n);
                    if (height < -4.6f || (d - n * height).magnitude > 4.6f || miner.IsFoundation(cell)) continue;
                    if (planet.TryMine(miner.Inventory, cell, out _)) cut++;
                }
            }
            Assert.Greater(cut, 200, "the pit around the block was dug");
            Assert.IsTrue(block.All(c => !planet.Data.IsRemoved(c)), "the block still stands");
            // The player waits at the hangar; only the drones work.
            miner.Place(Station.CrewLocation.Planet, root.position + root.forward * 4 + root.up * 1.2f, Quaternion.LookRotation(-root.forward, root.up));
            yield return new WaitForSeconds(.5f);
            long pack = miner.Inventory.Amount, elevator = freight.AtDock + freight.InFlight + freight.TotalDelivered;
            int cells = RemovedCells(game);

            bool droneSeen = false;
            for (float end = Time.time + 120; Time.time < end && block.Any(c => !planet.Data.IsRemoved(c));)
            {
                if (!droneSeen)
                    foreach (var body in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                        if (body.name.StartsWith("Drohne:" + id.Value + ":") && body.gameObject.activeInHierarchy &&
                            Vector3.Distance(body.position, world) < 12) { droneSeen = true; break; }
                yield return new WaitForSeconds(.5f);
            }
            string status = miner.Drones.HangarStatus(id.Value);
            Assert.IsTrue(block.All(c => planet.Data.IsRemoved(c)), $"the drones took the whole block ({block.Count(c => planet.Data.IsRemoved(c))} of 27): {status}");
            Assert.IsTrue(droneSeen, "a drone of this hangar worked at the block");
            Assert.AreEqual(27, RemovedCells(game) - cells, "exactly the 27 cells of the block were removed");
            // The drone buffers hand over to the elevator.
            long Held()
            {
                long held = 0;
                foreach (var spec in freight.Program.Materials) held += miner.Drones.Holding(spec.Id);
                return held;
            }
            for (float end = Time.time + 60; Time.time < end && Held() > 0;) yield return new WaitForSeconds(.5f);
            Assert.AreEqual(0, Held(), $"the drone buffers are empty: {miner.Drones.HangarStatus(id.Value)}");
            long arrived = freight.AtDock + freight.InFlight + freight.TotalDelivered - elevator;
            long fromPack = pack - miner.Inventory.Amount;
            Assert.GreaterOrEqual(fromPack, 0, "drones never fill the backpack");
            Assert.AreEqual(27 * Unit, arrived - fromPack, "the elevator took the block's 27 m³ from the drones");
            var after = BalanceProbe.Take(game);
            Assert.AreEqual(cut + 27, after.Cells - before.Cells);
            after.AssertBalancedSince(before, game, "hangar");
            TestContext.WriteLine($"hangar: block of 27 m³ salvaged, {arrived / Unit} m³ arrived at the elevator ({fromPack / Unit} m³ of them from the backpack uplink)");
        }

        private static IEnumerator ToBasePad(GameDriver game)
        {
            var pad = game.Miner.BasePad.transform;
            game.Miner.Place(Station.CrewLocation.Planet, pad.position + pad.up * 1.15f, pad.rotation);
            yield return new WaitForSeconds(.5f);
            Assert.IsTrue(game.Miner.BasePad.Contains(game.Miner.transform.position) || game.Miner.BasePad.Contains(game.Player.transform.position),
                "standing on the base teleporter");
        }
    }
}
