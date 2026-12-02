using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// 3D grass (visual overhaul 2026-12): clumps grow only on turf triangles of the terrain mesh, deterministically,
    /// radially upright, and disappear with the triangles they stand on (mined ground). Pure logic of GrassField.
    /// </summary>
    public class GrassFieldTests
    {
        private const float R = 340;

        /// <summary>A flat 4 x 4 m square on top of the planet (planet-local), two triangles; colour = turf, biome.</summary>
        private static void Square(List<Vector3> vertices, List<Color> colors, List<int> triangles, float turf = 1,
            SurfaceBiome biome = SurfaceBiome.Meadow, Vector3 offset = default)
        {
            int start = vertices.Count;
            foreach (var corner in new[] { new Vector3(-2, R, -2), new Vector3(2, R, -2), new Vector3(2, R, 2), new Vector3(-2, R, 2) })
            {
                vertices.Add(corner + offset);
                colors.Add(new Color(turf, 0, (int)biome / 16f, 1));
            }
            triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }

        private static List<GrassClump> Scatter(List<Vector3> v, List<Color> c, List<int> t, System.Func<Vector3, Vector3, bool> excluded = null)
        {
            var clumps = new List<GrassClump>();
            GrassField.Scatter(v, c, t, clumps, excluded);
            return clumps;
        }

        [Test]
        public void TurfGrowsAboutTheDensityPerSquareMetreUprightAlongTheRadial()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Square(v, c, t);
            var clumps = Scatter(v, c, t);
            float expected = 16 * GrassField.Density;
            Assert.That(clumps.Count, Is.InRange(expected * .7f, expected * 1.3f), "about the density on 16 m²");
            foreach (var clump in clumps)
            {
                Assert.That(Mathf.Abs(clump.Position.x), Is.LessThanOrEqualTo(2.01f));
                Assert.That(Mathf.Abs(clump.Position.z), Is.LessThanOrEqualTo(2.01f));
                Assert.That(Vector3.Angle(clump.Up, clump.Position.normalized), Is.LessThan(25), "grows along the planet radial");
                Assert.That(clump.Height, Is.InRange(.05f, 1f));
                Assert.IsFalse(clump.Edge);
            }
        }

        [Test]
        public void ScatteringIsDeterministicSoEveryClientSeesTheSameGrass()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Square(v, c, t);
            var a = Scatter(v, c, t);
            var b = Scatter(v, c, t);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Position, b[i].Position);
                Assert.AreEqual(a[i].Yaw, b[i].Yaw);
            }
        }

        [Test]
        public void BareSoilRockFieldsAndCoveredSpotsGrowNothing()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Square(v, c, t, turf: 0);
            Assert.AreEqual(0, Scatter(v, c, t).Count, "no turf flag, no grass");
            v.Clear(); c.Clear(); t.Clear();
            Square(v, c, t, biome: SurfaceBiome.RockField);
            Assert.AreEqual(0, Scatter(v, c, t).Count, "rock fields stay bare");
            v.Clear(); c.Clear(); t.Clear();
            Square(v, c, t);
            Assert.AreEqual(0, Scatter(v, c, t, (p, up) => true).Count, "paving and buildings veto grass");
        }

        [Test]
        public void MinedGroundTakesItsGrassAlongAndTheRestStaysWhereItWas()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Square(v, c, t);
            Square(v, c, t, offset: new Vector3(4, 0, 0));
            var both = Scatter(v, c, t);
            // The second square is mined away: its triangles disappear from the remeshed chunk.
            t.RemoveRange(6, 6);
            var remaining = Scatter(v, c, t);
            Assert.That(remaining.Count, Is.LessThan(both.Count));
            Assert.IsTrue(remaining.All(r => r.Position.x <= 2.01f), "no clump left on the mined square");
            foreach (var clump in remaining)
                Assert.IsTrue(both.Any(b => b.Position == clump.Position), "untouched ground keeps the same clumps");
        }

        [Test]
        public void TheRimOfATurfAreaGetsTallerLeaningFringeClumps()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Square(v, c, t);
            // One corner without turf: the triangles touching it are rim triangles.
            c[1] = new Color(0, 0, 0, 1);
            var clumps = Scatter(v, c, t);
            var fringe = clumps.Where(x => x.Edge).ToList();
            Assert.That(fringe.Count, Is.GreaterThan(0));
            Assert.That(fringe.Average(x => x.Height), Is.GreaterThan(clumps.Where(x => !x.Edge).DefaultIfEmpty().Average(x => x.Height)));
            Assert.IsTrue(fringe.All(x => x.Far), "the rim stays visible in the distance layer");
        }
    }
}
