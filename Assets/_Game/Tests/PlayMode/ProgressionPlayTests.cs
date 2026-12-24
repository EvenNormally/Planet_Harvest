using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Acceptance tests of the progression work (Plan 3.1–3.4) on the loaded game: hand tool input and hardness gate
    /// (PRG), backpack uplink (UPL), dash and thrusters (MOV) and the bucket-wheel excavator's working level (BWE).
    /// Material is set up through real terrain (<see cref="EarthEquipmentTests.Harvest"/>) wherever a save is checked,
    /// so the full material balance of the save stays valid; developer switches are used only where no save follows.
    /// </summary>
    public class ProgressionPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        // ------------------------------------------------------------------ helpers (test assembly only)

        /// <summary>A fresh spot on the landing meadow (pattern of Tls03), looking down by <paramref name="pitch"/> degrees.</summary>
        private static IEnumerator Meadow(GameDriver game, int index, float pitch)
        {
            var planet = game.Miner.Planet;
            Vector3 n = Quaternion.AngleAxis(index * 31, planet.Earth.SpawnDirection) *
                (Quaternion.AngleAxis(12, Vector3.right) * planet.Earth.SpawnDirection);
            Vector3 up = planet.transform.TransformDirection(n);
            game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(n * (planet.Earth.SurfaceRadius(n) + 1.2f)),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            yield return new WaitForSeconds(.5f);
            game.Look(pitch);
            yield return null;
            yield return null;
        }

        /// <summary>Dry planet-local direction at least <paramref name="metres"/> (arc) away from the elevator.</summary>
        private static Vector3 FarDryDirection(EarthMining miner, float metres)
        {
            var planet = miner.Planet;
            var field = planet.Earth;
            Vector3 baseDir = planet.transform.InverseTransformPoint(miner.Elevator.transform.position).normalized;
            Vector3 side = Vector3.Cross(baseDir, Mathf.Abs(baseDir.y) < .9f ? Vector3.up : Vector3.right).normalized;
            float first = metres / field.Radius * Mathf.Rad2Deg + 4;
            for (float angle = first; angle < first + 40; angle += 2)
            for (int k = 0; k < 12; k++)
            {
                Vector3 axis = Quaternion.AngleAxis(k * 30, baseDir) * side;
                Vector3 dir = Quaternion.AngleAxis(angle, axis) * baseDir;
                if (field.WaterBodyAt(dir) >= 0 || field.SurfaceRadius(dir) < field.WaterLevel + 2) continue;
                return dir;
            }
            Assert.Fail("Kein trockener Ort in mindestens " + metres + " m Entfernung gefunden.");
            return Vector3.zero;
        }

        /// <summary>Puts the player on dry land at least 150 m from the elevator.</summary>
        private static IEnumerator StandFar(GameDriver game)
        {
            var miner = game.Miner;
            var planet = miner.Planet;
            Vector3 n = FarDryDirection(miner, 150);
            Vector3 world = planet.transform.TransformPoint(n * (planet.Earth.SurfaceRadius(n) + 1.2f));
            planet.EnsureLoadedAround(world, 24);
            Vector3 up = planet.transform.TransformDirection(n);
            miner.Place(Station.CrewLocation.Planet, world,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            yield return new WaitForSeconds(1);
            Assert.AreEqual(Station.CrewLocation.Planet, miner.Location);
            Assert.GreaterOrEqual(Vector3.Distance(miner.transform.position, miner.Elevator.transform.position), 150f,
                "the player stands at least 150 m from the elevator");
        }

        /// <summary>Sets skill levels without cheats (index, level pairs); predecessors must be included.</summary>
        private static void SetSkills(EarthMining miner, params int[] pairs)
        {
            var skills = miner.Equipment.Upgrades.Skills;
            var levels = skills.Capture();
            for (int i = 0; i + 1 < pairs.Length; i += 2) levels[pairs[i]] = pairs[i + 1];
            skills.Restore(levels);
        }

        /// <summary>Everything the cannon holds or has taken: stage containers, loader arm, barrel, sold or in orbit.</summary>
        private static long Shipped(EarthFreight freight) => freight.AtDock + freight.InFlight + freight.TotalDelivered;

        /// <summary>The own backpack plus <see cref="Shipped"/>: constant while only the uplink or the hopper moves material.</summary>
        private static long Booked(EarthMining miner) => miner.Inventory.Amount + Shipped(miner.Elevator.Freight);

        private static string NewSavePath() => Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");

        private static void DeleteSave(string path)
        {
            File.Delete(path);
            File.Delete(path + ".bak");
        }

        /// <summary>One short press of the attack button (gamepad West = left mouse button).</summary>
        private static IEnumerator Click(Gamepad pad)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
        }

        private static List<Vector3Int> NewCells(VoxelPlanet planet, HashSet<Vector3Int> before) =>
            planet.Data.Removed.Where(c => !before.Contains(c)).ToList();

        /// <summary>
        /// Buys the tool if needed and its stages up to <paramref name="stage"/> at the desks of the station, then stands where it
        /// was (all within one frame).
        /// </summary>
        private static void BuyToolStage(EarthMining miner, MiningTool tool, int stage)
        {
            // New tools hang in the tool room, their stages are sold in the upgrade room.
            var back = StandAtDesk(miner);
            miner.OpenDesk(Station.StationDesk.Tools);
            try
            {
                var tools = miner.Equipment.Tools;
                if (!tools.Owns(tool)) Assert.IsTrue(miner.ChooseTool(tool), $"{tool} kaufen");
                EarthEquipmentTests.StandAt(miner, Station.StationDesk.ToolStages);
                miner.OpenDesk(Station.StationDesk.ToolStages);
                for (int i = 0; i < HandToolCatalog.StageCount && tools.Level(tool) < stage; i++)
                    Assert.IsTrue(miner.ChooseToolLevel(tool), $"{tool} Stufe {tools.Level(tool) + 1} kaufen");
                Assert.AreEqual(stage, tools.Level(tool));
            }
            finally
            {
                miner.CloseMenu();
                miner.Place(back.location, back.position, back.rotation);
            }
        }

        /// <summary>Puts the player in front of the station's desks and returns where it stood.</summary>
        private static (Station.CrewLocation location, Vector3 position, Quaternion rotation) StandAtDesk(EarthMining miner,
            Station.StationDesk desk = Station.StationDesk.Tools)
        {
            var back = (miner.Location, miner.transform.position, miner.transform.rotation);
            EarthEquipmentTests.StandAt(miner, desk);
            return back;
        }

        // ------------------------------------------------------------------ PRG: hand tools

        [UnityTest]
        public IEnumerator Prg01_HoldBeforeSuction()
        {
            using var game = new GameDriver();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return game.Load();
                var miner = game.Miner;
                var planet = miner.Planet;
                var developer = miner.GetComponent<DeveloperMode>();
                int tested = 0;
                for (int i = 0; i < MiningTools.Count; i++)
                {
                    var tool = (MiningTool)i;
                    var stage = HandToolCatalog.Stage(tool, 0);
                    // Every tool the player can have before the suction stage (the suction trunk is the first continuous one).
                    if (stage.RequiredContracts >= StageGate.Suction) continue;
                    Assert.AreEqual(ToolInput.Tap, HandToolCatalog.Input(tool), $"{tool}: before the suction trunk every tool is a tap tool");
                    if (!miner.Equipment.Tools.Owns(tool)) Assert.IsTrue(developer.SetToolOwned(tool, true), tool.ToString());
                    Assert.IsTrue(miner.EquipTool(tool), tool.ToString());
                    yield return Meadow(game, 20 + i, 70);
                    var before = new HashSet<Vector3Int>(planet.Data.Removed);
                    long pack = miner.Inventory.Amount;
                    var eye = Camera.main.transform;
                    string seen = Physics.Raycast(eye.position, eye.forward, out var hit, 12)
                        ? $"{hit.collider.name} ({LayerMask.LayerToName(hit.collider.gameObject.layer)}) at {hit.distance:0.0} m" : "nothing within 12 m";
                    int pops = miner.Landscape.ConfettiPops;
                    long plants = miner.Inventory.AmountOf(MaterialId.Biomass);
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                    yield return new WaitForSeconds(3);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return new WaitForSeconds(.3f);
                    if (miner.Landscape.ConfettiPops > pops || miner.Inventory.AmountOf(MaterialId.Biomass) > plants)
                    {
                        // A plant or a confetti mushroom stood in the line (the long tools reach it): that press took it,
                        // the next is the tool's on the ground.
                        seen += "; the first press took a plant";
                        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                        yield return new WaitForSeconds(3);
                        InputSystem.QueueStateEvent(pad, new GamepadState());
                        yield return new WaitForSeconds(.3f);
                    }
                    var cut = NewCells(planet, before);
                    int most = stage.Cells + (stage.Has(ToolFeature.OreBonus) ? HandToolCatalog.OreBonusCells : 0);
                    Debug.Log($"[QA] {tool}: {cut.Count} cells in 3 s held (one use cuts at most {most})");
                    Assert.GreaterOrEqual(cut.Count, 1, $"{tool}: the press uses the tool (look: {seen}; {miner.BuildMessage})");
                    Assert.LessOrEqual(cut.Count, most, $"{tool}: holding 3 s is exactly one use, no repeat");
                    Assert.AreEqual(pack + cut.Count * Unit, miner.Inventory.Amount - (miner.Inventory.AmountOf(MaterialId.Biomass) - plants),
                        $"{tool}: every cell booked once");
                    tested++;
                }
                Assert.GreaterOrEqual(tested, 3, "hand drill, laser pick and drill glove come before the suction trunk");
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator Prg02_StartCutIsOneCubicMetre()
        {
            using var game = new GameDriver();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return game.Load();
                var miner = game.Miner;
                Assert.AreEqual(0, miner.Equipment.Tools.Level(MiningTool.Pick), "the hand drill starts at stage 0");
                Assert.IsTrue(miner.EquipTool(MiningTool.Pick));
                yield return Meadow(game, 1, 70);
                var before = new HashSet<Vector3Int>(miner.Planet.Data.Removed);
                long pack = miner.Inventory.Amount;
                yield return Click(pad);
                yield return new WaitForSeconds(.3f);
                Assert.AreEqual(1, NewCells(miner.Planet, before).Count, "one click = one cell");
                Assert.AreEqual(pack + Unit, miner.Inventory.Amount, "one click = 1 m³");
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator Prg03_SuctionHoldMinesContinuously()
        {
            using var game = new GameDriver();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return game.Load();
                var miner = game.Miner;
                var planet = miner.Planet;
                Assert.IsTrue(miner.GetComponent<DeveloperMode>().SetToolOwned(MiningTool.SuctionTrunk, true));
                Assert.IsTrue(miner.EquipTool(MiningTool.SuctionTrunk));
                yield return Meadow(game, 2, 70);
                var before = new HashSet<Vector3Int>(planet.Data.Removed);
                float rate = HandToolCatalog.Stage(MiningTool.SuctionTrunk, 0).Rate;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                float start = Time.time;
                // Standing still the trunk empties its reach (3.5 m from the eye) after about 2 s; the stage rate is
                // measured while there is rock in reach, the full 3 s only have to keep cutting or idle without a burst.
                yield return new WaitForSeconds(1.5f);
                float early = Time.time - start;
                int cutEarly = NewCells(planet, before).Count;
                yield return new WaitForSeconds(1.5f);
                float held = Time.time - start;
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                yield return null;
                int cut = NewCells(planet, before).Count;
                Debug.Log($"[QA] suction trunk: {cutEarly} m³ in {early:F2} s, {cut} m³ in {held:F2} s (rate {rate} m³/s)");
                Assert.AreEqual(rate * early, cutEarly, rate * early * .25f + 1, "continuous cut at the stage rate while rock is in reach");
                Assert.Greater(cutEarly, 2, "holding mines repeatedly, not once");
                Assert.GreaterOrEqual(cut, cutEarly);
                Assert.LessOrEqual(cut, rate * held + 1, "never more than the stage rate");
                int afterRelease = planet.Data.RemovedCount;
                yield return new WaitForSeconds(1);
                Assert.AreEqual(afterRelease, planet.Data.RemovedCount, "release stops the cut: no new cell for 1 s");
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        /// <summary>
        /// Digs a shaft (test helper, raw removal into a sink) at the landing meadow down to the last cell above the first
        /// layer the hand drill (H1) cannot break. Returns that hard cell; <paramref name="soft"/> is the cell above it.
        /// </summary>
        private static Vector3Int DigShaftToHardLayer(EarthMining miner, Vector3 n, out Vector3Int soft)
        {
            var planet = miner.Planet;
            float surface = planet.Earth.SurfaceRadius(n);
            var hard = Vector3Int.zero;
            soft = Vector3Int.zero;
            bool found = false;
            for (float depth = 0; depth < 24 && !found; depth += .5f)
            {
                var cell = Vector3Int.FloorToInt(n * (surface - depth) / planet.CellSize);
                if (!planet.Data.IsSolid(cell) || StrataMap.Hardness(planet.Strata.At(cell)) < 2) continue;
                hard = cell;
                found = true;
            }
            Assert.IsTrue(found, "no layer of hardness 2+ within 24 m below the meadow");
            float hardRadius = (((Vector3)hard + Vector3.one * .5f) * planet.CellSize).magnitude;
            // The cell right above the hard one on the shaft axis.
            for (float lift = .5f; lift < 3; lift += .25f)
            {
                var above = Vector3Int.FloorToInt(n * (hardRadius + lift) / planet.CellSize);
                if (above != hard) { soft = above; break; }
            }
            float softRadius = (((Vector3)soft + Vector3.one * .5f) * planet.CellSize).magnitude;
            var sink = new HarvestInventory(100000 * Unit);
            int reach = Mathf.CeilToInt(surface - softRadius) + 6;
            var centre = Vector3Int.FloorToInt(n * ((surface + softRadius) * .5f) / planet.CellSize);
            using (planet.Batch())
                for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = centre + new Vector3Int(x, y, z);
                    Vector3 p = ((Vector3)cell + Vector3.one * .5f) * planet.CellSize;
                    float along = Vector3.Dot(p, n);
                    if ((p - along * n).magnitude > 1.6f || along <= softRadius + .5f || along > surface + 4) continue;
                    if (cell == soft || cell == hard || !planet.Data.IsSolid(cell)) continue;
                    planet.TryMine(sink, cell, out _);
                }
            planet.FlushAllNow();
            return hard;
        }

        [UnityTest]
        public IEnumerator Prg04_LockedLayerRefusesAndTellsWhy()
        {
            using var game = new GameDriver();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return game.Load();
                var miner = game.Miner;
                var planet = miner.Planet;
                var developer = miner.GetComponent<DeveloperMode>();
                Assert.IsTrue(developer.SetCampaignStage(StageGate.Count));
                Assert.IsTrue(developer.SetCredits(1000000));
                miner.Inventory.Resize(System.Math.Max(miner.Inventory.Capacity, 2000 * Unit));
                BuyToolStage(miner, MiningTool.Pick, 2);
                Assert.AreEqual(StrokePattern.Cross, HandToolCatalog.Stage(MiningTool.Pick, 2).Pattern);
                Assert.IsTrue(miner.EquipTool(MiningTool.Pick));

                Vector3 n = Quaternion.AngleAxis(5 * 31, planet.Earth.SpawnDirection) *
                    (Quaternion.AngleAxis(12, Vector3.right) * planet.Earth.SpawnDirection);
                var hard = DigShaftToHardLayer(miner, n, out var soft);
                float softTop = (((Vector3)soft + Vector3.one * .5f) * planet.CellSize).magnitude + .5f;
                Vector3 up = planet.transform.TransformDirection(n);
                miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(n * (softTop + 1.2f)),
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
                yield return new WaitForSeconds(.8f);
                game.Look(89);
                yield return new WaitForSeconds(.3f);

                // Cut across the boundary: the cross of the H1 drill removes the soft cells and leaves every H2+ cell.
                var before = new HashSet<Vector3Int>(planet.Data.Removed);
                yield return Click(pad);
                yield return new WaitForSeconds(.3f);
                var cross = NewCells(planet, before);
                Assert.Greater(cross.Count, 0, "the cross reaches soft cells at the boundary");
                foreach (var cell in cross)
                    Assert.LessOrEqual(StrataMap.Hardness(planet.Strata.At(cell)), 1, $"{cell}: only allowed cells are cut");
                Assert.IsTrue(planet.Data.IsSolid(hard), "the hard cell below the boundary stays");

                // Clear the remaining soft floor above the hard cell (test helper), so the drill aims at the locked layer.
                var sink = new HarvestInventory(1000 * Unit);
                float hardRadius = (((Vector3)hard + Vector3.one * .5f) * planet.CellSize).magnitude;
                using (planet.Batch())
                    for (int x = -3; x <= 3; x++)
                    for (int y = -3; y <= 3; y++)
                    for (int z = -3; z <= 3; z++)
                    {
                        var cell = hard + new Vector3Int(x, y, z);
                        Vector3 p = ((Vector3)cell + Vector3.one * .5f) * planet.CellSize;
                        float along = Vector3.Dot(p, n);
                        if ((p - along * n).magnitude > 1.6f || along < hardRadius + .5f || !planet.Data.IsSolid(cell)) continue;
                        if (StrataMap.Hardness(planet.Strata.At(cell)) <= 1) planet.TryMine(sink, cell, out _);
                    }
                planet.FlushAllNow();
                yield return new WaitForSeconds(.8f);
                game.Look(89);
                yield return new WaitForSeconds(.3f);

                Assert.IsTrue(miner.TargetLocked, "the drill aims at a layer above its clearance");
                Assert.GreaterOrEqual(miner.TargetHardness, 2);
                string line = miner.GetComponent<UI.EarthHud>().TargetLine();
                StringAssert.Contains(UI.Localization.Text("stratum." + (int)miner.TargetStratum), line, "HUD names the layer");
                StringAssert.Contains(miner.TargetHardness.ToString(), line, "HUD names the hardness");
                Assert.IsTrue(miner.TargetNeedsKnown, "a hand tool breaks this layer");
                StringAssert.Contains(MiningTools.Spec(miner.TargetNeeds).Name, line, "HUD names the needed tool");
                var needs = miner.TargetNeeds;
                int needsStage = miner.TargetNeedsStage;

                before = new HashSet<Vector3Int>(planet.Data.Removed);
                long pack = miner.Inventory.Amount;
                yield return Click(pad);
                yield return new WaitForSeconds(.3f);
                Assert.AreEqual(0, NewCells(planet, before).Count, "a locked click removes no cell");
                Assert.AreEqual(pack, miner.Inventory.Amount);

                // With the matching clearance the cell is mined.
                Assert.AreEqual(ToolInput.Tap, HandToolCatalog.Input(needs), $"needed tool {needs} is a tap tool for H{miner.TargetHardness}");
                BuyToolStage(miner, needs, needsStage);
                Assert.IsTrue(miner.EquipTool(needs));
                game.Look(89);
                yield return new WaitForSeconds(.5f);
                Assert.IsFalse(miner.TargetLocked, "the needed tool and stage clear the layer");
                before = new HashSet<Vector3Int>(planet.Data.Removed);
                yield return Click(pad);
                yield return new WaitForSeconds(.3f);
                // The view ray picks one cell of the exposed hard floor (not necessarily the probed one).
                int hardMined = 0;
                foreach (var cell in NewCells(planet, before))
                    if (StrataMap.Hardness(planet.Strata.At(cell)) >= 2) hardMined++;
                Assert.Greater(hardMined, 0, "with the matching clearance the hard layer is mined");
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator Prg05_SaveLoadKeepsPerToolStages()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var developer = miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.SetCampaignStage(HandToolCatalog.ScannerUnlockContracts));
            Assert.IsTrue(developer.SetCredits(1000000));
            BuyToolStage(miner, MiningTool.Pick, 2);
            BuyToolStage(miner, MiningTool.ProspectingPick, 1);
            var back = StandAtDesk(miner);
            miner.OpenDesk(Station.StationDesk.Tools);
            Assert.IsTrue(miner.ChooseScannerLevel(), "scanner stage 1");
            miner.CloseMenu();
            miner.Place(back.location, back.position, back.rotation);
            var tools = miner.Equipment.Tools;
            var levels = new int[MiningTools.Count];
            for (int i = 0; i < levels.Length; i++) levels[i] = tools.Level((MiningTool)i);
            int scanner = tools.ScannerLevel;
            Assert.AreEqual(2, levels[(int)MiningTool.Pick]);
            Assert.AreEqual(1, levels[(int)MiningTool.ProspectingPick]);
            Assert.AreEqual(1, scanner);
            string path = NewSavePath();
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                yield return game.Load();
                game.Miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), game.Miner.Crew.Status);
                var loaded = game.Miner.Equipment.Tools;
                for (int i = 0; i < levels.Length; i++)
                    Assert.AreEqual(levels[i], loaded.Level((MiningTool)i), $"{(MiningTool)i}: stage survives save and load");
                Assert.AreEqual(scanner, loaded.ScannerLevel, "scanner stage survives save and load");
                for (int i = 0; i < levels.Length; i++)
                    if ((MiningTool)i != MiningTool.Pick && (MiningTool)i != MiningTool.ProspectingPick)
                        Assert.AreEqual(0, loaded.Level((MiningTool)i), $"{(MiningTool)i}: other tools stay at 0");
            }
            finally { DeleteSave(path); }
        }

        // ------------------------------------------------------------------ UPL: backpack uplink

        [UnityTest]
        public IEnumerator Upl01_FarFromTheElevatorThePackFlowsAtTheStageRate()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var freight = miner.Elevator.Freight;
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Soil, 6);
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 6);
            yield return StandFar(game);
            const int level = 1;
            SetSkills(miner, SkillCatalog.CarryRemote, level);
            yield return null;
            yield return null;
            long pack = miner.Inventory.Amount, shipped = Shipped(freight);
            float start = Time.time;
            yield return new WaitForSeconds(4);
            float elapsed = Time.time - start;
            long moved = pack - miner.Inventory.Amount;
            Assert.AreEqual(moved, Shipped(freight) - shipped, "the elevator gains exactly what the pack loses");
            double expected = PackUplink.RateCubicMetresPerSecond(level) * elapsed * Unit;
            Debug.Log($"[QA] uplink U{level}: {moved / (double)Unit:F2} m³ in {elapsed:F2} s");
            Assert.AreEqual(expected, moved, expected * .25, "uplink rate of the stage (±25 %)");
            Assert.AreEqual(UplinkStatus.Conveying, miner.UplinkStatus);
        }

        [UnityTest]
        public IEnumerator Upl02_WhatAFullContainerNoLongerTakesIsSoldAndNothingBacksUp()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var pack = miner.Inventory;
            var freight = miner.Elevator.Freight;
            // The soil container is full (the loader has it); stone still has room for more than 3 m³.
            CannonDriver.Sell(miner, MaterialId.Soil, freight.StageCapacity(MaterialId.Soil) / Unit);
            Assert.AreEqual(0, freight.NeededForContract(MaterialId.Soil));
            Assert.AreEqual(0, freight.Credits);
            EarthEquipmentTests.Harvest(miner.Planet, pack, MaterialId.Soil, 3);
            EarthEquipmentTests.Harvest(miner.Planet, pack, MaterialId.Stone, 3);
            yield return StandFar(game);
            long booked = Booked(miner);
            SetSkills(miner, SkillCatalog.CarryRemote, 5);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(0, pack.Amount, "both materials flow");
            Assert.AreEqual(3 * Unit, freight.StageLoad(MaterialId.Stone), "stone fills its container");
            Assert.AreEqual(3 * Unit, freight.Delivered(MaterialId.Soil), "the surplus soil is sold");
            Assert.AreEqual(freight.Program.Material(MaterialId.Soil).CreditsFor(3 * Unit), freight.Credits, "and paid at once");
            Assert.AreEqual(booked, Booked(miner), "nothing lost or doubled");
            Assert.AreEqual(UplinkStatus.NothingDeliverable, miner.UplinkStatus, "an empty pack, no backlog");
            Assert.AreEqual(MaterialId.None, miner.UplinkBlocked);
        }

        /// <summary>Stands on the deck at a local elevator point and turns towards a world target (as ShippingPlayTests).</summary>
        private static IEnumerator StandAndLook(EarthMining mining, Vector3 local, Vector3 target)
        {
            var root = mining.Elevator.transform;
            var body = mining.GetComponent<Rigidbody>();
            Vector3 feet = root.TransformPoint(local);
            Vector3 up = root.up;
            Vector3 facing = Vector3.ProjectOnPlane(target - feet, up).normalized;
            body.position = feet + up * 1.15f;
            body.rotation = Quaternion.LookRotation(facing, up);
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Upl03_ManualUnloadDuringTheUplinkConservesVolumeAndPaysTheBonusOnce()
        {
            using var game = new GameDriver();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return game.Load();
                var miner = game.Miner;
                var pack = miner.Inventory;
                var elevator = miner.Elevator;
                var freight = elevator.Freight;
                var contract = freight.Contracts.Current;
                Assert.IsNotNull(contract);
                int rewarded = freight.Contracts.Rewarded;
                long credits = freight.Credits;
                var materials = freight.Program.Materials;
                var deliveredBefore = new long[HarvestInventory.MaterialSlots];
                for (int i = 0; i < materials.Count; i++) deliveredBefore[(int)materials[i].Id] = freight.Delivered(materials[i].Id);
                // Slow stage, so the uplink and the hopper work on the same pack at the same time.
                SetSkills(miner, SkillCatalog.CarryRemote, 1);
                var intake = elevator.Rig.IntakeSlot.Value;
                Vector3 stand = intake.Rotation * Vector3.forward * (elevator.Rig.TowerFoot + 4f) + Vector3.up * elevator.Rig.DeckHeight;
                foreach (var requirement in contract.Requirements)
                {
                    long missing = freight.NeededForContract(requirement.Material);
                    int need = (int)((missing + Unit - 1) / Unit);
                    for (int round = 0; round < 20 && need > 0; round++)
                    {
                        int step = (int)System.Math.Min(need, pack.FreeFor(requirement.Material) / Unit);
                        Assert.Greater(step, 0);
                        EarthEquipmentTests.Harvest(miner.Planet, pack, requirement.Material, step);
                        need -= step;
                        yield return StandAndLook(miner, stand, elevator.IntakePoint);
                        Assert.IsTrue(miner.AtIntake, "the crosshair rests on the intake hopper");
                        long booked = Booked(miner);
                        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                        for (float until = Time.time + 2.5f; Time.time < until && pack.Amount > 0;)
                        {
                            yield return null;
                            Assert.AreEqual(booked, Booked(miner), "hopper and uplink never lose or double a cubic metre");
                        }
                        InputSystem.QueueStateEvent(pad, new GamepadState());
                        yield return null;
                        Assert.AreEqual(booked, Booked(miner));
                    }
                }
                // Let the loader fill the barrel, then fire once.
                float loading = contract.Requirements.Count * (EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds) + 3;
                for (float until = Time.time + loading; Time.time < until && freight.CheckFire() != FireCheck.Ready;) yield return null;
                Assert.AreEqual(rewarded, freight.Contracts.Rewarded, "no bonus before the shot");
                Assert.IsTrue(miner.RequestFire(), $"the stage is loaded ({freight.CheckFire()})");
                for (float until = Time.time + EarthFreight.ShotSeconds + 1; Time.time < until && freight.ShotFlying;) yield return null;
                Assert.AreEqual(rewarded + 1, freight.Contracts.Rewarded, "the contract is rewarded");
                for (float until = Time.time + 20; Time.time < until && freight.Flying != MaterialId.None;) yield return null;
                yield return new WaitForSeconds(1);
                Assert.AreEqual(rewarded + 1, freight.Contracts.Rewarded, "the bonus is paid exactly once");
                long expected = credits + contract.BonusCredits;
                for (int i = 0; i < materials.Count; i++)
                {
                    var spec = materials[i];
                    expected += spec.CreditsFor(freight.Delivered(spec.Id)) - spec.CreditsFor(deliveredBefore[(int)spec.Id]);
                }
                Assert.AreEqual(expected, freight.Credits, "volume credits plus one contract bonus");
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest]
        public IEnumerator Upl04_SaveAndLoadMidStreamNeitherLosesNorDuplicates()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 10);
            yield return StandFar(game);
            SetSkills(miner, SkillCatalog.CarryRemote, 1);
            yield return new WaitForSeconds(2);
            Assert.Less(miner.Inventory.Amount, 10 * Unit, "the stream runs");
            string path = NewSavePath();
            try
            {
                long booked = Booked(miner);
                long pack = miner.Inventory.Amount;
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                yield return game.Load();
                miner = game.Miner;
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(booked, Booked(miner), "the save holds every cubic metre exactly once");
                Assert.AreEqual(pack, miner.Inventory.Amount);
                Assert.AreEqual(1, miner.UplinkLevel, "the uplink stage is saved");
                yield return new WaitForSeconds(2);
                Assert.AreEqual(booked, Booked(miner), "the stream continues without loss or duplication");
                Assert.Less(miner.Inventory.Amount, pack, "the stream continues after loading");
            }
            finally { DeleteSave(path); }
        }

        [UnityTest]
        public IEnumerator Upl05_TheStationPausesTheUplink()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var freight = miner.Elevator.Freight;
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 6);
            yield return EarthEquipmentTests.TeleportToBank(miner);
            Assert.AreEqual(Station.CrewLocation.Station, miner.Location);
            SetSkills(miner, SkillCatalog.CarryRemote, 2);
            yield return null;
            long pack = miner.Inventory.Amount, shipped = Shipped(freight);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(UplinkStatus.Paused, miner.UplinkStatus);
            Assert.AreEqual(pack, miner.Inventory.Amount, "nothing leaves the pack on the station");
            Assert.AreEqual(shipped, Shipped(freight));
        }

        [UnityTest]
        public IEnumerator Upl06_TheUplinkRunsWhileRiding()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var freight = miner.Elevator.Freight;
            Assert.IsTrue(miner.GetComponent<DeveloperMode>().UnlockVehicle(VehicleKind.HoverBike));
            yield return null;
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 10);
            var bike = miner.Vehicles.Body(VehicleKind.HoverBike);
            Assert.NotNull(bike);
            Vector3 up = (bike.position - miner.Planet.transform.position).normalized;
            miner.Place(Station.CrewLocation.Planet, bike.position + up * 1.3f + bike.forward * .5f, Quaternion.LookRotation(bike.forward, up));
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue(miner.Vehicles.TryMount(VehicleKind.HoverBike, miner.RiderId, miner.transform.position));
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(VehicleKind.HoverBike, miner.Riding);
            const int level = 1;
            SetSkills(miner, SkillCatalog.CarryRemote, level);
            yield return null;
            long Held() => miner.Inventory.Amount + (miner.Vehicles.Cargo(VehicleKind.HoverBike)?.Amount ?? 0);
            long total = Held() + Shipped(freight);
            long shipped = Shipped(freight);
            float start = Time.time;
            yield return new WaitForSeconds(4);
            float elapsed = Time.time - start;
            Assert.AreEqual(VehicleKind.HoverBike, miner.Riding, "still riding");
            long moved = Shipped(freight) - shipped;
            double expected = PackUplink.RateCubicMetresPerSecond(level) * elapsed * Unit;
            Assert.AreEqual(expected, moved, expected * .25, "the uplink keeps its rate while riding (±25 %)");
            Assert.AreEqual(total, Held() + Shipped(freight), "nothing lost or doubled");
        }

        /// <summary>
        /// Moves the host's harvested pack into the guest slot of a save, with the given uplink stage for the guest on the
        /// planet. The total of both packs stays the same, so the material balance of the save stays valid.
        /// </summary>
        private static void MovePackToGuest(string path, MaterialId material, int uplinkLevel)
        {
            var state = ExpeditionSnapshot.Read(path);
            // Version 23: a solo save holds no guest seat; the guest who joins later gets seat 1 (no id: anyone may take it).
            var guest = state.GuestAt(1);
            if (guest == null)
            {
                guest = new MinerSnapshot { seat = 1, id = string.Empty, name = string.Empty };
                state.guests = new[] { guest };
            }
            guest.amounts[(int)material] += state.host.amounts[(int)material];
            state.host.amounts[(int)material] = 0;
            var skills = new int[SkillCatalog.Count];
            if (guest.skills != null) Array.Copy(guest.skills, skills, Math.Min(skills.Length, guest.skills.Length));
            skills[SkillCatalog.CarryRemote] = uplinkLevel;
            guest.skills = skills;
            guest.location = (int)Station.CrewLocation.Planet;
            ExpeditionSnapshot.Write(path, state);
        }

        /// <summary>Loopback guest (like Avh05): hello with world and version, ticks until paired and the snapshot is read.</summary>
        private static IEnumerator JoinLoopback(EarthMining miner, Action<CrewConnection> joined)
        {
            var crew = miner.Crew;
            string hello = "{\"kind\":\"hello\",\"world\":\"" + miner.Planet.WorldKey.Replace("\\", "\\\\").Replace("\"", "\\\"") +
                "\",\"version\":" + ExpeditionSnapshot.CurrentVersion + "}";
            var link = new CrewConnection();
            joined(link);
            link.Opened += () => link.Send(hello);
            link.Join("127.0.0.1", ExpeditionCrew.Port, Time.unscaledTime);
            for (float limit = Time.realtimeSinceStartup + 30; !crew.Paired && Time.realtimeSinceStartup < limit;)
            {
                link.Tick(Time.unscaledTime);
                yield return null;
            }
            for (int i = 0; i < 30; i++)
            {
                link.Tick(Time.unscaledTime);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Upl07_HostEmptiesTheGuestPackExactlyOnce()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 6);
            string path = NewSavePath();
            CrewConnection guest = null;
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                MovePackToGuest(path, MaterialId.Stone, 2);
                yield return game.Load();
                miner = game.Miner;
                var crew = miner.Crew;
                crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), crew.Status);
                var freight = miner.Elevator.Freight;
                Assert.AreEqual(6 * Unit, crew.PartnerLoad, "the guest pack holds the harvested stone");
                long hostPack = miner.Inventory.Amount;
                long shipped = Shipped(freight);
                yield return new WaitForSeconds(1);
                Assert.AreEqual(6 * Unit, crew.PartnerLoad, "no guest connected: the host does not move the guest pack");

                crew.Host();
                yield return JoinLoopback(miner, link => guest = link);
                Assert.IsTrue(crew.Paired, crew.Status);
                for (float limit = Time.time + 15; Time.time < limit && crew.PartnerLoad > 0;)
                {
                    guest.Tick(Time.unscaledTime);
                    yield return null;
                }
                Assert.AreEqual(0, crew.PartnerLoad, "the host emptied the guest pack");
                Assert.AreEqual(6 * Unit, Shipped(freight) - shipped, "every cubic metre arrives exactly once");
                Assert.AreEqual(hostPack, miner.Inventory.Amount, "the host's own pack is untouched");
                for (float limit = Time.time + 1; Time.time < limit;)
                {
                    guest.Tick(Time.unscaledTime);
                    yield return null;
                }
                Assert.AreEqual(6 * Unit, Shipped(freight) - shipped, "nothing is moved twice");
            }
            finally
            {
                guest?.Dispose();
                if (miner && miner.Crew) miner.Crew.StopSession();
                DeleteSave(path);
            }
        }

        [UnityTest]
        public IEnumerator Upl08_GuestDisconnectStopsItsUplink()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 12);
            string path = NewSavePath();
            CrewConnection guest = null;
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                MovePackToGuest(path, MaterialId.Stone, 1);
                yield return game.Load();
                miner = game.Miner;
                var crew = miner.Crew;
                crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), crew.Status);
                var freight = miner.Elevator.Freight;
                long total = crew.PartnerLoad + Shipped(freight);
                crew.Host();
                yield return JoinLoopback(miner, link => guest = link);
                Assert.IsTrue(crew.Paired, crew.Status);
                for (float limit = Time.time + 3; Time.time < limit;)
                {
                    guest.Tick(Time.unscaledTime);
                    yield return null;
                }
                Assert.Less(crew.PartnerLoad, 12 * Unit, "the guest uplink ran while connected");
                Assert.Greater(crew.PartnerLoad, 0, "U1 needs longer than 3 s for 12 m³");
                guest.Dispose();
                guest = null;
                for (float limit = Time.realtimeSinceStartup + 10; crew.Paired && Time.realtimeSinceStartup < limit;) yield return null;
                Assert.IsFalse(crew.Paired, "the host noticed the disconnect");
                long partner = crew.PartnerLoad, shipped = Shipped(freight);
                yield return new WaitForSeconds(2);
                Assert.AreEqual(partner, crew.PartnerLoad, "the uplink of a disconnected guest stops");
                Assert.AreEqual(shipped, Shipped(freight));
                Assert.AreEqual(total, crew.PartnerLoad + Shipped(freight), "nothing lost or doubled");
            }
            finally
            {
                guest?.Dispose();
                if (miner && miner.Crew) miner.Crew.StopSession();
                DeleteSave(path);
            }
        }

        // ------------------------------------------------------------------ MOV: dash and thrusters

        [UnityTest]
        public IEnumerator Mov01_DashMovesTangentiallyAndRespectsCharges()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var centre = miner.Planet.transform;
            yield return Meadow(game, 7, 0);
            SetSkills(miner, SkillCatalog.MoveSpeed, 1, SkillCatalog.MoveDash, 1);
            yield return new WaitForSeconds(.8f);
            Assert.AreEqual(1, game.Player.DashLevel);
            Assert.AreEqual(1, game.Player.DashCharges);
            float Radius() => Vector3.Distance(game.Player.transform.position, centre.position);
            Vector3 up = (game.Player.transform.position - centre.position).normalized;
            Vector3 start = game.Player.transform.position;
            float startRadius = Radius();
            yield return game.Press(Key.Q);
            yield return new WaitForSeconds(.6f);
            float travelled = Vector3.ProjectOnPlane(game.Player.transform.position - start, up).magnitude;
            Debug.Log($"[QA] dash stage 1: {travelled:F2} m, radius change {Radius() - startRadius:F2} m");
            Assert.AreEqual(MovementBoost.DashDistance(1), travelled, 1.2f, "Q dashes about 4 m at stage 1");
            // The dash follows the ground: on the sloped meadow the height changes with the terrain, never like a launch.
            Assert.Less(Mathf.Abs(Radius() - startRadius), travelled * .6f, "the dash is tangential: no vertical launch");
            Assert.AreEqual(0, game.Player.DashCharges, "stage 1 has one charge");
            // Second press during the cooldown (2.5 s): nothing happens.
            Vector3 second = game.Player.transform.position;
            yield return game.Press(Key.Q);
            yield return new WaitForSeconds(.6f);
            Assert.Less(Vector3.ProjectOnPlane(game.Player.transform.position - second, up).magnitude, .5f,
                "no dash while the charge recharges");
        }

        [UnityTest]
        public IEnumerator Mov02_ThrustLiftsToItsLevelCapOnly()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var centre = miner.Planet.transform;
            yield return Meadow(game, 8, 0);
            float Radius() => Vector3.Distance(game.Player.transform.position, centre.position);
            // Highest point per stage of the pure rule (MovementBoostTests.Thrust_MaxHeightPerLevel).
            float[] table = { 0, 5, 9.8f, 17 };
            float previous = 0;
            for (int stage = 1; stage <= MovementBoost.MaxThrustLevel; stage++)
            {
                SetSkills(miner, SkillCatalog.MoveSpeed, 1, SkillCatalog.MoveJump, 1, SkillCatalog.MoveThrust, stage);
                yield return new WaitForSeconds(3);
                Assert.AreEqual(stage, game.Player.ThrustLevel);
                float ground = Radius(), apex = ground;
                game.Hold(Key.Space);
                for (float end = Time.time + MovementBoost.ThrustFuel(stage) + 1.5f; Time.time < end;)
                {
                    apex = Mathf.Max(apex, Radius());
                    yield return new WaitForFixedUpdate();
                }
                game.Release();
                for (float end = Time.time + 6; Time.time < end && !game.Player.IsGrounded;)
                {
                    apex = Mathf.Max(apex, Radius());
                    yield return new WaitForFixedUpdate();
                }
                float height = apex - ground;
                Debug.Log($"[QA] thrusters stage {stage}: apex {height:F2} m (rule {table[stage]} m)");
                Assert.Greater(height, table[stage] * .6f, $"stage {stage} lifts into its corridor");
                Assert.Less(height, table[stage] * 1.35f, $"stage {stage} stays in its corridor");
                Assert.Less(height, 17 + 1.5f, "never above 17 m");
                Assert.Greater(height, previous, "every stage lifts higher");
                previous = height;
            }
        }

        // ------------------------------------------------------------------ BWE: bucket-wheel excavator

        private const VehicleKind Wheel = VehicleKind.BucketWheel;

        /// <summary>Showcase pit (developer scene, as the frame benchmark): the excavator on bench 1, the player mounted.</summary>
        private static IEnumerator MountExcavator(GameDriver game, bool prepare)
        {
            var miner = game.Miner;
            if (prepare)
            {
                string report = ShowcaseScenario.Prepare(miner);
                Debug.Log("[QA] " + report);
            }
            Assert.IsTrue(miner.Vehicles.Owned(Wheel), "excavator in the pit");
            var body = miner.Vehicles.Body(Wheel);
            Assert.NotNull(body);
            Vector3 up = (body.position - miner.Planet.transform.position).normalized;
            miner.Place(Station.CrewLocation.Planet, body.position + up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            Assert.IsTrue(miner.Vehicles.TryMount(Wheel, miner.RiderId, body.position), "mounted");
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(Wheel, miner.Riding);
        }

        /// <summary>R in drive mode: the change-over sets or confirms the working level (#254); waits until it ends.</summary>
        private static IEnumerator SetUpWork(GameDriver game, bool expectWork = true)
        {
            Assert.AreEqual(HeavyMode.Drive, game.Miner.Vehicles.Mode(Wheel), "starts in drive mode");
            yield return game.Press(Key.R);
            yield return new WaitForSeconds(HeavyControl.ExcavatorArmSeconds + .4f);
            if (expectWork) Assert.AreEqual(HeavyMode.Work, game.Miner.Vehicles.Mode(Wheel), "R sets up work mode");
        }

        /// <summary>R in work mode: back to drive mode; waits until the change-over ends.</summary>
        private static IEnumerator Stow(GameDriver game)
        {
            Assert.AreEqual(HeavyMode.Work, game.Miner.Vehicles.Mode(Wheel));
            yield return game.Press(Key.R);
            yield return new WaitForSeconds(HeavyControl.ExcavatorArmSeconds + .4f);
            Assert.AreEqual(HeavyMode.Drive, game.Miner.Vehicles.Mode(Wheel), "R stows back to drive mode");
        }

        private static float CentreRadius(Vector3Int cell, int cellSize) => (((Vector3)cell + Vector3.one * .5f) * cellSize).magnitude;

        [UnityTest]
        public IEnumerator Bwe01_SideWallIsCutDownToTheLevelAndNotBelow()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet;
            yield return MountExcavator(game, true);
            var before = new HashSet<Vector3Int>(planet.Data.Removed);
            long cargo = miner.Vehicles.Cargo(Wheel).Amount;
            // Drive mode: the wheel does not run.
            yield return game.HoldFor(1.5f, Key.F);
            Assert.AreEqual(0, NewCells(planet, before).Count, "no digging in drive mode");
            yield return SetUpWork(game);
            yield return game.HoldFor(8, Key.F);
            miner.Excavations.CompleteAll();
            yield return null;
            float level = miner.Vehicles.WorkLevel(Wheel);
            Assert.Greater(level, 0, "working level set on the bench");
            var dug = NewCells(planet, before);
            Assert.Greater(dug.Count, 50, "the wheel cuts the side wall");
            float lowest = float.MaxValue;
            foreach (var cell in dug)
            {
                Assert.IsTrue(StripBench.MayRemove(cell, level, planet.CellSize), $"{cell} lies below the working level {level:0.00}");
                lowest = Mathf.Min(lowest, CentreRadius(cell, planet.CellSize) - level);
            }
            Debug.Log($"[QA] excavator: {dug.Count} cells, lowest centre {lowest:F2} m above the level");
            Assert.Less(lowest, 1.5f, "the wall is cleared down to the cut height");
            Assert.AreEqual(cargo + dug.Count * Unit, miner.Vehicles.Cargo(Wheel).Amount, "hold = removed amount");
        }

        [UnityTest]
        public IEnumerator Bwe02_TwoMinutesWithRestartsAndSteeringKeepTheLevel()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet;
            yield return MountExcavator(game, true);
            var driver = miner.Vehicles.Driver(Wheel);
            var body = miner.Vehicles.Body(Wheel);
            float StandRadius() => Vector3.Distance(body.position, planet.transform.position);
            var before = new HashSet<Vector3Int>(planet.Data.Removed);
            long cargo = miner.Vehicles.Cargo(Wheel).Amount;
            yield return SetUpWork(game);
            yield return game.HoldFor(4, Key.F);
            float level = miner.Vehicles.WorkLevel(Wheel);
            Assert.Greater(level, 0);
            int changes = driver.LevelChanges;
            float stand = StandRadius();
            // About 40 s of game time at double speed: restarts, creeping, manual slew, a stow / turn / set-up cycle.
            Time.timeScale = 2;
            yield return game.HoldFor(1);
            Vector3 forward = body.forward;
            yield return game.HoldFor(8, Key.F, Key.A);
            Assert.Greater(Vector3.Dot(body.forward, forward), .999f, "the tracks do not turn in work mode");
            yield return game.HoldFor(6, Key.F, Key.W);
            Assert.AreEqual(DigPattern.Manual, miner.Vehicles.Pattern(Wheel), "a new machine is slewed by hand");
            Assert.Less(miner.Vehicles.Slew(Wheel), -90, "A slewed the boom to the left, past the side: it turns all the way round");
            yield return game.HoldFor(11, Key.F, Key.D);
            Assert.Greater(miner.Vehicles.Slew(Wheel), 20, "D slews the boom to the right");
            yield return game.HoldFor(.6f, Key.F);
            float held = miner.Vehicles.Slew(Wheel);
            yield return game.HoldFor(1, Key.F);
            Assert.AreEqual(held, miner.Vehicles.Slew(Wheel), .01f, "by hand it stays where it was put");
            yield return game.Press(Key.T);
            Assert.AreEqual(DigPattern.Pendulum, miner.Vehicles.Pattern(Wheel), "T: the boom swings on its own");
            yield return game.HoldFor(2, Key.F);
            Assert.AreNotEqual(held, miner.Vehicles.Slew(Wheel), "the pendulum swings while the wheel runs");
            // The hand takes over in the pendulum pattern as well (#466).
            yield return game.HoldFor(7, Key.F, Key.A);
            Assert.Less(miner.Vehicles.Slew(Wheel), -20, "A slews in the pendulum pattern too");
            Time.timeScale = 1;
            yield return Stow(game);
            yield return game.HoldFor(2, Key.A);
            Assert.Less(Vector3.Dot(body.forward, forward), .995f, "the tracks turn in drive mode");
            yield return SetUpWork(game);
            Time.timeScale = 2;
            yield return game.HoldFor(6, Key.F, Key.W);
            yield return game.HoldFor(1);
            yield return game.HoldFor(8, Key.F);
            Time.timeScale = 1;
            miner.Excavations.CompleteAll();
            yield return null;
            Assert.AreEqual(level, miner.Vehicles.WorkLevel(Wheel), 1e-4f, "the working level stays constant");
            Assert.AreEqual(changes, driver.LevelChanges, "no level change on restart or steering");
            Assert.GreaterOrEqual(StandRadius(), stand - 1, "the machine does not dig itself down (≤ 1 m)");
            var dug = NewCells(planet, before);
            foreach (var cell in dug)
                Assert.IsTrue(StripBench.MayRemove(cell, level, planet.CellSize), $"{cell} lies below the working level {level:0.00}");
            Assert.AreEqual(cargo + dug.Count * Unit, miner.Vehicles.Cargo(Wheel).Amount, "hold = removed amount");
        }

        /// <summary>
        /// Test helper: removes the ground under the excavator (raw removal into a sink) between the side offsets
        /// <paramref name="sideFrom"/> … <paramref name="sideTo"/> (m, right positive) over the track length, from the
        /// ground under the machine's centre down to <paramref name="depth"/> metres.
        /// </summary>
        private static int Undercut(EarthMining miner, float sideFrom, float sideTo, float depth)
        {
            var planet = miner.Planet;
            var body = miner.Vehicles.Body(Wheel);
            Vector3 local = planet.transform.InverseTransformPoint(body.position);
            Vector3 up = local.normalized;
            Vector3 forward = Vector3.ProjectOnPlane(planet.transform.InverseTransformDirection(body.forward), up).normalized;
            Vector3 right = Vector3.Cross(up, forward).normalized;
            var foot = VehicleBay.Spec(Wheel).Footprint;
            float ground = StripBench.ProbeGround(planet.Data, planet.CellSize, local, 3, 8);
            Assert.Greater(ground, 0, "ground under the excavator");
            var sink = new HarvestInventory(100000 * Unit);
            int reach = Mathf.CeilToInt(Mathf.Max(foot.x, foot.y) * .5f + depth) + 4;
            var origin = Vector3Int.FloorToInt(local / planet.CellSize);
            int removed = 0;
            using (planet.Batch())
                for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = origin + new Vector3Int(x, y, z);
                    Vector3 p = ((Vector3)cell + Vector3.one * .5f) * planet.CellSize;
                    float side = Vector3.Dot(p - local, right), along = Vector3.Dot(p - local, forward), r = p.magnitude;
                    if (side < sideFrom || side > sideTo || Mathf.Abs(along) > foot.y * .5f + 1.5f) continue;
                    if (r > ground + .5f || r < ground - depth || !planet.Data.IsSolid(cell)) continue;
                    if (planet.TryMine(sink, cell, out _)) removed++;
                }
            planet.FlushAllNow();
            return removed;
        }

        [UnityTest]
        public IEnumerator Bwe03_SlopeIsRefusedAndConfirmingRelevels()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return MountExcavator(game, true);
            var driver = miner.Vehicles.Driver(Wheel);
            var foot = VehicleBay.Spec(Wheel).Footprint;
            float outer = foot.x * .5f + 1.5f;
            Assert.AreEqual(0, miner.Vehicles.WorkLevel(Wheel), "no working level before the first dig");

            // Uneven stand: the left track hangs 4 m lower (a spine under the centre keeps the machine up).
            Assert.Greater(Undercut(miner, -outer, -1.5f, 4), 0);
            yield return new WaitForSeconds(1);
            long cargo = miner.Vehicles.Cargo(Wheel).Amount;
            yield return SetUpWork(game, false);
            Assert.AreEqual(HeavyMode.Drive, miner.Vehicles.Mode(Wheel), "a sloped stand cannot set up work mode");
            yield return game.HoldFor(1.5f, Key.F);
            Assert.AreEqual(0, miner.Vehicles.WorkLevel(Wheel), "no level on an uneven stand");
            Assert.AreEqual(cargo, miner.Vehicles.Cargo(Wheel).Amount, "refused: nothing is dug");

            // Even again 4 m lower: setting up work mode sets the first level there.
            Undercut(miner, -outer, outer, 4);
            yield return new WaitForSeconds(2.5f);
            yield return SetUpWork(game);
            Assert.AreEqual(BenchDecision.SetFirst, driver.BenchState);
            yield return game.HoldFor(2, Key.F);
            float first = miner.Vehicles.WorkLevel(Wheel);
            Assert.Greater(first, 0, "level set on the even stand");
            int changes = driver.LevelChanges;

            // Another even stand 4 m lower: the wheel refuses until work mode is set up again there (R, R).
            Undercut(miner, -outer, outer, 4);
            yield return new WaitForSeconds(2.5f);
            yield return game.HoldFor(1.5f, Key.F);
            Assert.AreEqual(BenchDecision.RefuseNeedsConfirm, driver.BenchState, "a different height needs a new set-up");
            Assert.AreEqual(first, miner.Vehicles.WorkLevel(Wheel), 1e-4f, "the level is kept while refused");
            yield return Stow(game);
            yield return SetUpWork(game);
            Assert.AreEqual(BenchDecision.Relevel, driver.BenchState, "setting up again confirms the new level");
            float second = miner.Vehicles.WorkLevel(Wheel);
            Assert.Less(second, first - 2, "the new level lies at the lower stand");
            Assert.AreEqual(changes + 1, driver.LevelChanges);
        }

        [UnityTest]
        public IEnumerator Bwe04_SaveLoadWhileDiggingKeepsTheLevel()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            yield return MountExcavator(game, true);
            yield return SetUpWork(game);
            game.Hold(Key.F);
            yield return new WaitForSeconds(4);
            float level = miner.Vehicles.WorkLevel(Wheel);
            Assert.Greater(level, 0);
            string path = NewSavePath();
            try
            {
                // Saved while the wheel still digs (the scheduler finishes running jobs before the save).
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status);
                game.Release();
                long cargo = ExpeditionSnapshot.Read(path).vehicles[(int)Wheel].cargo.Sum();
                yield return game.Load();
                miner = game.Miner;
                miner.Crew.Load(path);
                Assert.AreEqual(UI.Localization.Text("crew.loaded"), miner.Crew.Status);
                Assert.AreEqual(level, miner.Vehicles.WorkLevel(Wheel), 1e-4f, "the working level is saved");
                Assert.AreEqual(HeavyMode.Work, miner.Vehicles.Mode(Wheel), "work mode is saved");
                Assert.AreEqual(cargo, miner.Vehicles.Cargo(Wheel).Amount, "the hold is saved");
                yield return MountExcavator(game, false);
                var planet = miner.Planet;
                var before = new HashSet<Vector3Int>(planet.Data.Removed);
                yield return game.HoldFor(4, Key.F);
                miner.Excavations.CompleteAll();
                yield return null;
                Assert.AreEqual(level, miner.Vehicles.WorkLevel(Wheel), 1e-4f, "digging on after loading keeps the level");
                foreach (var cell in NewCells(planet, before))
                    Assert.IsTrue(StripBench.MayRemove(cell, level, planet.CellSize), $"{cell} lies below the working level {level:0.00}");
            }
            finally
            {
                game.Release();
                DeleteSave(path);
            }
        }
    }
}
