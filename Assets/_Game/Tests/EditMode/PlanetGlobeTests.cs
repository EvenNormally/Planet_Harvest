using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>World map: cube sphere, map angles, horizon, colours and the snapshot of an untouched planet, without a scene.</summary>
    public class PlanetGlobeTests
    {
        private const int Quads = 8;

        [Test]
        public void DirectionsAreUnitVectorsAndLocateIsTheirInverse()
        {
            for (int face = 0; face < GlobeMath.Faces; face++)
            for (int j = 1; j < Quads; j++)
            for (int i = 1; i < Quads; i++)
            {
                Vector3 n = GlobeMath.Direction(face, i, j, Quads);
                Assert.AreEqual(1, n.magnitude, 1e-4f);
                GlobeMath.Locate(n, Quads, out int found, out float x, out float y);
                Assert.AreEqual(face, found);
                Assert.AreEqual(i, x, .001f);
                Assert.AreEqual(j, y, .001f);
            }
        }

        [Test]
        public void FacesMeetWithoutGaps()
        {
            var edges = new List<(int face, Vector3 at)>();
            for (int face = 0; face < GlobeMath.Faces; face++)
            for (int j = 0; j <= Quads; j++)
            for (int i = 0; i <= Quads; i++)
                if (i == 0 || j == 0 || i == Quads || j == Quads) edges.Add((face, GlobeMath.Direction(face, i, j, Quads)));
            foreach (var edge in edges)
                Assert.IsTrue(edges.Exists(other => other.face != edge.face && (other.at - edge.at).sqrMagnitude < 1e-8f), $"face {edge.face} at {edge.at}");
        }

        [Test]
        public void TrianglesFillEveryFaceAndLookOutward()
        {
            var indices = new ushort[GlobeMath.IndicesPerFace(Quads)];
            for (int face = 0; face < GlobeMath.Faces; face++)
            {
                GlobeMath.FillIndices(indices, Quads, GlobeMath.RunsOutward(face));
                var used = new HashSet<int>();
                Vector3 At(int index) => GlobeMath.Direction(face, index % (Quads + 1), index / (Quads + 1), Quads);
                for (int t = 0; t < indices.Length; t += 3)
                {
                    Assert.Less(Mathf.Max(indices[t], Mathf.Max(indices[t + 1], indices[t + 2])), GlobeMath.VerticesPerFace(Quads));
                    Vector3 a = At(indices[t]), b = At(indices[t + 1]), c = At(indices[t + 2]);
                    Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a), a), 0, $"face {face}, triangle {t / 3}");
                    for (int k = 0; k < 3; k++) used.Add(indices[t + k]);
                }
                Assert.AreEqual(GlobeMath.VerticesPerFace(Quads), used.Count, "every vertex is used");
            }
            Assert.LessOrEqual(GlobeMath.VerticesPerFace(GlobeMath.Quads), ushort.MaxValue, "16-bit indices are enough");
        }

        [Test]
        public void MapAnglesPutTheBaseOnTheEquatorAndNeverRoll()
        {
            GlobeMath.Angles(Vector3.up, out float lon, out float lat);
            Assert.AreEqual(0, lon, 1e-3f);
            Assert.AreEqual(0, lat, 1e-3f);
            for (float longitude = -170; longitude <= 170; longitude += 34)
            for (float latitude = -80; latitude <= 80; latitude += 32)
            {
                Vector3 n = GlobeMath.Direction(longitude, latitude), north = GlobeMath.North(longitude, latitude);
                Assert.AreEqual(1, n.magnitude, 1e-4f);
                Assert.AreEqual(1, north.magnitude, 1e-4f);
                Assert.AreEqual(0, Vector3.Dot(n, north), 1e-4f, "the upper edge is perpendicular to the view");
                Assert.Greater(north.z, 0, "and points to the map's pole");
                GlobeMath.Angles(n * 340, out lon, out lat);
                Assert.AreEqual(longitude, lon, .01f);
                Assert.AreEqual(latitude, lat, .01f);
            }
            GlobeMath.Angles(Vector3.forward, out _, out lat);
            Assert.AreEqual(GlobeMath.MaxLatitude, lat, 1e-3f, "the view stops before the pole");
        }

        [Test]
        public void TheHorizonHidesTheFarSide()
        {
            Vector3 eye = Vector3.up * 1000;
            Assert.IsTrue(GlobeMath.Visible(eye, Vector3.up * 341, 340));
            Assert.IsFalse(GlobeMath.Visible(eye, Vector3.down * 341, 340));
            Assert.IsFalse(GlobeMath.Visible(eye, Vector3.right * 341, 340), "beyond the horizon");
            // The horizon lies where cos(angle) = radius / distance.
            float horizon = Mathf.Acos(.34f) * Mathf.Rad2Deg;
            Assert.IsTrue(GlobeMath.Visible(eye, Quaternion.AngleAxis(horizon - 3, Vector3.right) * Vector3.up * 340.5f, 340));
            Assert.IsFalse(GlobeMath.Visible(eye, Quaternion.AngleAxis(horizon + 6, Vector3.right) * Vector3.up * 340.5f, 340));
        }

        [Test]
        public void ColoursTellBiomesRockAndWaterApart()
        {
            var seen = new HashSet<Color32>();
            foreach (SurfaceBiome biome in System.Enum.GetValues(typeof(SurfaceBiome)))
            {
                Color32 colour = GlobeMath.Land(biome, .5f, 1, 0, GlobeMath.Dry);
                Assert.IsTrue(seen.Add(colour), biome + " has a colour of its own");
                Assert.AreEqual(colour, GlobeMath.Land(biome, .5f, 1, GlobeMath.MinedFrom * .5f, GlobeMath.Dry), "a scratch does not show");
                Assert.AreEqual((Color32)GlobeMath.Rock(10), GlobeMath.Land(biome, .5f, 1, 10, GlobeMath.Dry), "a pit shows its rock");
                Assert.AreNotEqual(colour, GlobeMath.Land(biome, .5f, .3f, 0, GlobeMath.Dry), "a cliff is bare");
            }
            Assert.Less(GlobeMath.Rock(100).grayscale, GlobeMath.Rock(1).grayscale, "deep rock is darker");
            for (int kind = 0; kind < 3; kind++)
            {
                Color shallow = GlobeMath.Water(kind, .5f), deep = GlobeMath.Water(kind, 20);
                Assert.Less(deep.grayscale, shallow.grayscale, "deep water is darker");
                Assert.Greater(deep.b, deep.r, "and blue");
            }
        }

        [Test]
        public void ShadersOfTheMapAreInResources()
        {
            Assert.IsNotNull(Resources.Load<Shader>("PlanetGlobe"));
            Assert.IsNotNull(Resources.Load<Shader>("GlobeLines"));
        }

        [Test]
        public void SnapshotFollowsTheSurfaceAndTheWaterLevel()
        {
            var field = new EarthPlanetField(7219);
            var stage = new GameObject("Kartentest");
            PlanetGlobe globe = null;
            try
            {
                globe = PlanetGlobe.Create(stage.transform);
                Assert.IsFalse(globe.Ready);
                globe.Begin(field, null, null, 16);
                int steps = 0;
                while (!globe.Step(5) && steps < 10000) steps++;
                Assert.IsTrue(globe.Ready);
                Assert.AreEqual(1, globe.Snapshots);
                Assert.AreEqual(field.Radius, globe.Radius);
                for (int face = 0; face < GlobeMath.Faces; face++)
                {
                    var vertices = globe.MeshOf(face).vertices;
                    Assert.AreEqual(GlobeMath.VerticesPerFace(16), vertices.Length);
                    Assert.AreEqual(GlobeMath.IndicesPerFace(16), (int)globe.MeshOf(face).GetIndexCount(0));
                    for (int v = 0; v < vertices.Length; v++)
                    {
                        Vector3 n = GlobeMath.Direction(face, v % 17, v / 17, 16);
                        float expected = field.SurfaceRadius(n);
                        int lake = field.WaterBodyAt(n);
                        if (lake >= 0) expected = Mathf.Max(expected, field.LevelOf(lake));
                        Assert.AreEqual(expected, vertices[v].magnitude, .02f, $"face {face}, vertex {v}");
                    }
                }
                // The same planet again: new content, the same meshes.
                var mesh = globe.MeshOf(0);
                globe.Begin(field, null, null, 16);
                Assert.IsFalse(globe.Ready);
                for (steps = 0; !globe.Step(5) && steps < 10000;) steps++;
                Assert.AreSame(mesh, globe.MeshOf(0));
                Assert.AreEqual(2, globe.Snapshots);
            }
            finally
            {
                // OnDestroy does not run in edit mode: the meshes and the material are thrown away here.
                if (globe)
                {
                    var renderer = globe.GetComponentInChildren<MeshRenderer>();
                    if (renderer) Object.DestroyImmediate(renderer.sharedMaterial);
                    for (int face = 0; face < GlobeMath.Faces; face++) if (globe.MeshOf(face)) Object.DestroyImmediate(globe.MeshOf(face));
                }
                Object.DestroyImmediate(stage);
            }
        }
    }
}
