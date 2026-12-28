using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The bank of a lake in the running game (#556): refused while the water stands, mined once it is pumped down.</summary>
    public sealed class WaterShellPlayTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator Shell01_TheBankStaysWhileTheWaterStandsAndIsFreeOnceItIsGone()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet;
            var field = planet.Earth;
            var landscape = miner.Landscape;
            // Dry, flat ground of a lake's bank, just over the water line.
            Vector3 bank = default;
            int body = -1;
            for (int i = 0; i < 200000 && body < 0; i++)
            {
                Vector3 d = CoastWorldSurvey.Fibonacci(i, 200000);
                int at = field.WaterBodyAt(d);
                if (at < 0 || at == field.SeaIndex) continue;
                float over = field.SurfaceRadius(d) - field.LevelOf(at);
                if (over < 0 || over > .25f || !landscape.Shell.Holds(d * (field.SurfaceRadius(d) - .5f), landscape.Water)) continue;
                bank = d;
                body = at;
            }
            Assert.GreaterOrEqual(body, 0, "a bank");
            Vector3 up = planet.transform.TransformDirection(bank);
            Vector3 ground = planet.transform.TransformPoint(bank * field.SurfaceRadius(bank));
            miner.Place(Station.CrewLocation.Planet, ground + up * 1.3f,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            yield return new WaitForSeconds(1);
            game.Look(85);
            yield return new WaitForSeconds(.3f);
            Assert.AreNotEqual(MaterialId.None, miner.Target, "the ground is aimed at");
            Assert.IsTrue(miner.TargetWaterLocked, "the bank holds the water");
            Assert.IsTrue(miner.TargetLocked);
            int removed = planet.Data.RemovedCount;
            yield return game.HoldMouse(MouseButton.Left, .5f);
            Assert.AreEqual(removed, planet.Data.RemovedCount, "the hand tool leaves the bank");

            int below = 0, above = 0;
            void Count(Vector3Int cell)
            {
                float radius = ((Vector3)cell + Vector3.one * .5f).magnitude;
                if (radius < field.LevelOf(body) + WaterShell.Freeboard) below++; else above++;
            }
            planet.CellMined += Count;
            var pack = new HarvestInventory(20000 * GameDriver.Unit);
            void Blast()
            {
                Assert.IsTrue(miner.Excavations.Enqueue(new ExcavationJob(
                    ExcavationShape.Sphere(planet.transform.InverseTransformPoint(ground), 3), pack,
                    DynamiteCharge.BlastGate(planet.Strata, miner.IsKept))));
                miner.Excavations.CompleteAll();
            }
            Blast();
            Debug.Log($"[QA] shell, full lake: {above} cells above the line, {below} below");
            Assert.AreEqual(0, below, "a blast takes nothing below the water line");

            miner.Water.DeveloperSetFill(body, 0);
            yield return new WaitForSeconds(1);
            game.Look(85);
            yield return new WaitForSeconds(.3f);
            Assert.IsFalse(miner.TargetWaterLocked, "without water nothing is held");
            Blast();
            planet.CellMined -= Count;
            Debug.Log($"[QA] shell, empty lake: {below} cells below the old line");
            Assert.Greater(below, 10, "the bank is mined like any other ground");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Shell02_ATunnelUnderALakeIsDryAndTheLakeOverItIsNot()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet;
            var field = planet.Earth;
            var landscape = miner.Landscape;
            // Open water over a flat bed, away from the bank.
            Vector3 lake = default;
            int body = -1;
            for (int i = 0; i < 200000 && body < 0; i++)
            {
                Vector3 d = CoastWorldSurvey.Fibonacci(i, 200000);
                int at = field.WaterBodyAt(d);
                if (at < 0 || at == field.SeaIndex || field.LevelOf(at) - field.SurfaceRadius(d) < 2) continue;
                lake = d;
                body = at;
            }
            Assert.GreaterOrEqual(body, 0, "a lake");
            // Four metres under the crust of the deepest bed around.
            float floor = landscape.Water.Basins.Bed(body) - WaterShell.Crust - 6;
            Vector3 tunnel = planet.transform.TransformPoint(lake * floor);
            var pack = new HarvestInventory(20000 * GameDriver.Unit);
            Assert.IsTrue(miner.Excavations.Enqueue(new ExcavationJob(ExcavationShape.Sphere(lake * floor, 4), pack,
                CellGate.Unrestricted(miner.IsKept))));
            miner.Excavations.CompleteAll();
            Assert.IsFalse(planet.Data.IsSolid(Vector3Int.FloorToInt(lake * floor / planet.CellSize)), "the tunnel is dug");
            yield return new WaitForSeconds(.5f);
            Assert.IsFalse(landscape.TryWaterDepth(tunnel, out _), "nobody swims in the tunnel");
            Assert.IsFalse(landscape.Underwater(tunnel, out _), "the picture is dry");
            Vector3 open = planet.transform.TransformPoint(lake * (field.SurfaceRadius(lake) + 1));
            Assert.IsTrue(landscape.TryWaterDepth(open, out _), "the lake is still a lake");
            Assert.IsTrue(landscape.Underwater(open, out _));
        }
    }
}
