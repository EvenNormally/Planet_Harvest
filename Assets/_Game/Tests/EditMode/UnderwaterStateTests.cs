using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The rule of the underwater look.</summary>
    public class UnderwaterStateTests
    {
        [Test]
        public void TheLensCrossesTheWaterLineWithinTheBand()
        {
            Assert.AreEqual(0, UnderwaterState.Blend(-UnderwaterState.Band), 1e-5f, "above");
            Assert.AreEqual(.5f, UnderwaterState.Blend(0), 1e-5f, "the line through the middle of the lens");
            Assert.AreEqual(1, UnderwaterState.Blend(UnderwaterState.Band), 1e-5f, "under");
            Assert.AreEqual(1, UnderwaterState.Blend(5));
            Assert.IsFalse(UnderwaterState.Evaluate(null, Vector3.up * 340, out var none));
            Assert.AreEqual(-1, none.Body);
            Assert.AreEqual(0, none.Blend);
        }

        /// <summary>A world of cells for the rule: everything below a radius is rock, except the cells dug out.</summary>
        private sealed class Rock
        {
            public float Top = 100;
            public readonly System.Collections.Generic.HashSet<Vector3Int> Dug = new System.Collections.Generic.HashSet<Vector3Int>();
            public bool Solid(Vector3Int cell) => ((Vector3)cell + Vector3.one * .5f).magnitude < Top && !Dug.Contains(cell);

            /// <summary>Digs every cell whose centre lies within <paramref name="radius"/> of a point.</summary>
            public void Dig(Vector3 at, float radius)
            {
                int r = Mathf.CeilToInt(radius) + 1;
                var middle = Vector3Int.FloorToInt(at);
                for (int x = -r; x <= r; x++)
                for (int y = -r; y <= r; y++)
                for (int z = -r; z <= r; z++)
                {
                    var cell = middle + new Vector3Int(x, y, z);
                    if (((Vector3)cell + Vector3.one * .5f - at).magnitude <= radius) Dug.Add(cell);
                }
            }
        }

        /// <summary>#552: below the water line everything is water, except the rock itself.</summary>
        [Test]
        public void TheRockItselfIsDry()
        {
            var rock = new Rock();
            Assert.IsTrue(WaterReach.Open(null, Vector3.up * 60, 1), "no rock asked: as before");
            Assert.IsTrue(WaterReach.Open(rock.Solid, new Vector3(.5f, 102.5f, .5f), 1), "in the basin over the bed");
            Assert.IsFalse(WaterReach.Open(rock.Solid, new Vector3(.5f, 80.5f, .5f), 1), "an eye in the rock under the lake");
            Assert.IsFalse(WaterReach.Open(rock.Solid, new Vector3(.5f, 20.5f, .5f), 1), "and deep below it");
            Assert.IsTrue(WaterReach.Open(rock.Solid, new Vector3(.5f, 99.5f, .5f), 1), "a diver on the bed looks through the top cell of the rock");

            // What is dug below the line is flooded, under an overhang as well: the answer must not change along a pit.
            rock.Dig(new Vector3(.5f, 88.5f, .5f), 9);
            Assert.IsTrue(WaterReach.Open(rock.Solid, new Vector3(.5f, 88.5f, .5f), 1), "a pit dug below the line");
            Assert.IsTrue(WaterReach.Open(rock.Solid, new Vector3(6.5f, 86.5f, .5f), 1), "under its overhang");
            var wall = new Vector3Int(10, 88, 0);
            Assert.IsTrue(rock.Solid(wall), "the cell of the wall");
            Assert.IsFalse(rock.Solid(wall + Vector3Int.left), "open beside it");
            Assert.IsTrue(WaterReach.Open(rock.Solid, new Vector3(10.1f, 88.5f, .5f), 1), "an eye in the corner of a wall cell is still in the water");
            Assert.IsFalse(WaterReach.Open(rock.Solid, new Vector3(12.5f, 88.5f, .5f), 1), "two cells into the wall it is rock");
        }

        [Test]
        public void TheLookAsksTheRock()
        {
            var field = ShippedWorld.Field;
            var levels = new WaterLevels(field);
            int sea = field.SeaIndex;
            Vector3 deep = default;
            for (int i = 0; i < 20000 && deep == default; i++)
            {
                Vector3 d = ShippedWorld.Fibonacci(i, 20000);
                if (field.WaterBodyAt(d) == sea && field.LevelOf(sea) - field.SurfaceRadius(d) > 15) deep = d;
            }
            Assert.AreNotEqual(default(Vector3), deep, "a deep place in the sea");
            float bed = field.SurfaceRadius(deep);
            System.Predicate<Vector3Int> solid = cell => ((Vector3)cell + Vector3.one * .5f).magnitude < bed;
            Assert.IsTrue(UnderwaterState.Evaluate(levels, deep * (bed + 6), out var diver, solid), "a diver over the bed");
            Assert.AreEqual(1, diver.Blend);
            Assert.AreEqual(sea, diver.Body);
            Assert.IsTrue(UnderwaterState.Evaluate(levels, deep * (bed - 30), out _), "without the rock the old rule: everything below the line");
            Assert.IsFalse(UnderwaterState.Evaluate(levels, deep * (bed - 30), out var buried, solid), "an eye in the rock under the sea is not under water");
            Assert.AreEqual(0, buried.Blend);
            Assert.AreEqual(-1, buried.Body);
        }
    }
}
