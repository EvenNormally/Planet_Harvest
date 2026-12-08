using System;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Display of the robot zones (ENTSCHEIDUNGEN.md #201): the values for EarthTerrain.shader name the same ground as
    /// <see cref="ZoneGrid"/>, and the outline of a column fits its fixed buffers.
    /// </summary>
    public class ZoneOverlayTests
    {
        private const float CoreRadius = 61, PlanetRadius = 340;
        private static readonly int[] Sides = { 1, 2, 4, 8, 16 };
        private readonly ZoneGrid grid = new ZoneGrid(CoreRadius);

        // ------------------------------------------------------------------ port of EarthTerrain.shader (same names, level ground)

        private static Vector2 ZoneFace(Vector3 p)
        {
            float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y), z = Mathf.Abs(p.z);
            if (x >= y && x >= z) return new Vector2(0, p.x >= 0 ? 1 : -1);
            if (y >= z) return new Vector2(1, p.y >= 0 ? 1 : -1);
            return new Vector2(2, p.z >= 0 ? 1 : -1);
        }

        private static Vector3 ZoneSplit(Vector3 p, Vector2 face)
        {
            Vector3 q = face.x < .5f ? p : face.x < 1.5f ? new Vector3(p.y, p.z, p.x) : new Vector3(p.z, p.x, p.y);
            return new Vector3(q.x * face.y, q.y, q.z);
        }

        /// <summary>Tile coordinate along one face axis, and the distance (m) to its nearest line.</summary>
        private static float At(float minor, float major, float tiles, out float away)
        {
            float at = (Mathf.Atan(minor / major) * (2 / Mathf.PI) + .5f) * tiles;
            away = (at - Mathf.Round(at)) * (Mathf.PI * .5f / tiles) * Mathf.Sqrt(minor * minor + major * major);
            return at;
        }

        /// <summary>The tile the shader's grid lines put a point into, and its distance (m) to the nearest line.</summary>
        private static RobotZone ShaderZone(Vector3 p, int band, int side, float tiles, out float away)
        {
            Vector2 face = ZoneFace(p);
            Vector3 q = ZoneSplit(p, face);
            int u = Mathf.Clamp(Mathf.FloorToInt(At(q.y, q.x, tiles, out float awayU)), 0, (int)tiles - 1);
            int v = Mathf.Clamp(Mathf.FloorToInt(At(q.z, q.x, tiles, out float awayV)), 0, (int)tiles - 1);
            away = Mathf.Min(Mathf.Abs(awayU), Mathf.Abs(awayV));
            return new RobotZone((int)face.x * 2 + (face.y > 0 ? 0 : 1), band, side, u, v);
        }

        /// <summary>Metres outside a tile, negative inside (ZoneTile in the shader).</summary>
        private static float Outside(Vector4 edges, Vector4 info, Vector3 p)
        {
            Vector3 q = ZoneSplit(p, info);
            float Away(float minor, float edge, float sign) => sign * (minor - edge * q.x) / Mathf.Sqrt(1 + edge * edge);
            return Mathf.Max(Mathf.Max(Away(q.y, edges.x, -1), Away(q.y, edges.y, 1)), Mathf.Max(Away(q.z, edges.z, -1), Away(q.z, edges.w, 1)));
        }

        private static float Range(System.Random random, float from, float to) => from + (to - from) * (float)random.NextDouble();

        /// <summary>Random points between core shell and mountains; two of three lie near a cube edge or corner.</summary>
        private static Vector3 Sample(System.Random random, int n)
        {
            var d = new Vector3(Range(random, -1, 1), Range(random, -1, 1), Range(random, -1, 1));
            if (n % 3 != 0)
            {
                float near = 1 + Range(random, -.004f, .004f), sign = random.Next(2) * 2 - 1;
                int axis = random.Next(3), other = (axis + 1 + random.Next(2)) % 3;
                d[axis] = random.Next(2) * 2 - 1;
                d[other] = sign * near;
                if (n % 3 == 2) d[3 - axis - other] = 1 + Range(random, -.004f, .004f);
            }
            return d.normalized * Range(random, CoreRadius + .01f, PlanetRadius + 40);
        }

        // ------------------------------------------------------------------ terrain overlay

        [Test]
        public void ThePixelMappingOfTheShaderFindsTheZoneOfTheGrid()
        {
            var random = new System.Random(2026);
            int checkedPoints = 0;
            for (int n = 0; n < 30000; n++)
            {
                Vector3 p = Sample(random, n);
                int side = Sides[n % Sides.Length];
                var zone = grid.ZoneAt(p, side);
                Vector2 lines = GridOverlay.ZoneLines(grid, in zone, p);
                Assert.AreEqual(grid.Fields(zone.Band), lines.x);
                var shader = ShaderZone(p, zone.Band, side, lines.y, out float away);
                // On a line both sides are right; a centimetre next to it the shader must agree.
                if (away < .01f) continue;
                checkedPoints++;
                Assert.AreEqual(zone, shader, $"{p} side {side}, {away} m from a line");
            }
            Assert.Greater(checkedPoints, 28000);
        }

        [Test]
        public void GridLinesLieOnTheBordersOfTheZones()
        {
            var random = new System.Random(7);
            for (int n = 0; n < 3000; n++)
            {
                Vector3 p = Sample(random, n);
                var zone = grid.ZoneAt(p, Sides[n % Sides.Length]);
                float tiles = GridOverlay.ZoneLines(grid, in zone, p).y, radius = p.magnitude, along = Range(random, .05f, .95f);
                for (int side = 0; side < 4; side++)
                {
                    Vector3 on = (side < 2 ? grid.Direction(in zone, side, along) : grid.Direction(in zone, along, side - 2)) * radius;
                    ShaderZone(on, zone.Band, zone.Side, tiles, out float away);
                    Assert.Less(away, .005f, $"{zone} side {side} at {radius} m");
                    Assert.AreEqual(0, Outside(GridOverlay.ZoneEdges(grid, in zone), GridOverlay.ZoneInfo(in zone, 1), on), .005f);
                }
            }
        }

        [Test]
        public void ATileHoldsExactlyTheGroundOfItsZoneAlsoAcrossCubeEdgesAndBands()
        {
            var random = new System.Random(99);
            int inside = 0, outside = 0;
            for (int n = 0; n < 20000; n++)
            {
                Vector3 p = Sample(random, n);
                // A zone at the point or beside it, of any band: the column is drawn at every height.
                int band = n % 3, side = Sides[n / 3 % Sides.Length];
                var at = grid.ZoneIn(band, p, side);
                var zone = n % 2 == 0 ? at : grid.Neighbour(in at, random.Next(3) - 1, random.Next(3) - 1);
                float away = Outside(GridOverlay.ZoneEdges(grid, in zone), GridOverlay.ZoneInfo(in zone, 1), p);
                if (Mathf.Abs(away) < .002f) continue;
                Assert.AreEqual(zone == at, away < 0, $"{p}: {zone}, point in {at}, {away} m");
                if (away < 0) inside++;
                else
                {
                    outside++;
                    Assert.Greater(Outside(GridOverlay.ZoneEdges(grid, in at), GridOverlay.ZoneInfo(in at, 1), -p), 0, "Not on the far side");
                }
            }
            Assert.Greater(inside, 5000);
            Assert.Greater(outside, 5000);
        }

        [Test]
        public void TheLedgerIsPackedBehindTheOwnZoneWithoutTheIgnoredRobot()
        {
            Vector3 p = new Vector3(120, 300, -80).normalized * PlanetRadius;
            var own = grid.ZoneAt(p, 4);
            var beside = grid.Neighbour(in own, 1, 0);
            var below = grid.Below(in own);
            object moved = new object(), first = new object(), second = new object();
            var ledger = new ZoneLedger();
            ledger.Reserve(moved, in own);
            ledger.Reserve(first, in beside);
            ledger.Reserve(second, in below);
            var edges = new Vector4[GridOverlay.ZoneEntries];
            var infos = new Vector4[GridOverlay.ZoneEntries];

            Assert.AreEqual(3, GridOverlay.PackZones(grid, in own, ledger, moved, edges, infos));
            Assert.AreEqual(GridOverlay.ZoneEdges(grid, in own), edges[0]);
            Assert.AreEqual(new Vector4(own.Face >> 1, (own.Face & 1) == 0 ? 1 : -1, 1, 0), infos[0]);
            Assert.AreEqual(GridOverlay.ZoneEdges(grid, in beside), edges[1]);
            Assert.AreEqual(1, infos[1].z);
            Assert.AreEqual(GridOverlay.ZoneEdges(grid, in below), edges[2]);
            Assert.AreEqual(GridOverlay.OtherBandStrength, infos[2].z, "Another depth band is weaker");
            Assert.AreEqual(4, GridOverlay.PackZones(grid, in own, ledger, null, edges, infos));
            Assert.AreEqual(1, GridOverlay.PackZones(grid, in own, null, null, edges, infos));

            // Without an own zone: its entry stays empty, the others are shown in full, the lines are single fields.
            Assert.AreEqual(4, GridOverlay.PackZones(grid, default, ledger, null, edges, infos));
            Assert.AreEqual(0, infos[0].z);
            Assert.AreEqual(1, infos[3].z);
            Assert.AreEqual(Vector2.one * grid.Fields(own.Band), GridOverlay.ZoneLines(grid, default, p));
            Assert.AreEqual(new Vector2(grid.Fields(own.Band), grid.Fields(own.Band) / 4), GridOverlay.ZoneLines(grid, in own, p));

            // More zones than the arrays hold.
            for (int i = 0; i < 40; i++)
            {
                var zone = new RobotZone(1, 2, 2, i, 3);
                ledger.Reserve(new object(), in zone);
            }
            Assert.AreEqual(GridOverlay.ZoneEntries, GridOverlay.PackZones(grid, in own, ledger, null, edges, infos));
        }

        [Test]
        public void ShowingOneGridHidesTheOther()
        {
            Vector3 p = Vector3.up * PlanetRadius;
            var own = grid.ZoneAt(p, 4);
            try
            {
                Assert.IsTrue(SurfaceGrid.TryCreateSite(0, p, Vector3.right, out var site));
                GridOverlay.Show(SurfaceGrid.ShaderFrame(site, Matrix4x4.identity), p);
                Assert.IsTrue(GridOverlay.Visible);
                GridOverlay.ShowZones(Matrix4x4.identity, grid, in own, true, null, null, p, 40);
                Assert.IsTrue(GridOverlay.ZonesVisible);
                Assert.IsFalse(GridOverlay.Visible);
                Assert.AreEqual(0, Shader.GetGlobalFloat("_PHGridStrength"));
                Assert.AreEqual(new Vector4(grid.Fields(own.Band), grid.Fields(own.Band) / 4, 1, 1), Shader.GetGlobalVector("_PHZoneGrid"));
                Assert.AreEqual(GridOverlay.ZoneEntries, Shader.GetGlobalVectorArray("_PHZoneEdges").Length);
                GridOverlay.Hide();
                Assert.IsTrue(GridOverlay.ZonesVisible, "Hiding the build grid leaves the zones alone");
                GridOverlay.Show(SurfaceGrid.ShaderFrame(site, Matrix4x4.identity), p);
                Assert.IsFalse(GridOverlay.ZonesVisible);
                Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector("_PHZoneGrid"));
            }
            finally
            {
                GridOverlay.Hide();
                GridOverlay.HideZones();
            }
        }

        // ------------------------------------------------------------------ outline

        private static void CheckMesh(ZoneOutlineShape shape, string what)
        {
            Assert.LessOrEqual(shape.VertexCount, ZoneOutlineShape.MaxVertices, what);
            Assert.LessOrEqual(shape.IndexCount, ZoneOutlineShape.MaxIndices, what);
            Assert.AreEqual(0, shape.IndexCount % 3, what);
            for (int i = 0; i < shape.IndexCount; i++)
                if (shape.Indices[i] >= shape.VertexCount) Assert.Fail($"{what}: index {i} names vertex {shape.Indices[i]}");
        }

        /// <summary>Lowest and highest radius of the drawn vertices.</summary>
        private static void Radii(ZoneOutlineShape shape, out float low, out float high)
        {
            low = float.MaxValue;
            high = 0;
            for (int i = 0; i < shape.VertexCount; i++)
            {
                float radius = shape.Vertices[i].magnitude;
                Assert.IsFalse(float.IsNaN(radius));
                low = Mathf.Min(low, radius);
                high = Mathf.Max(high, radius);
            }
        }

        [Test]
        public void TheOutlineStaysInsideItsBuffersForEveryZoneAndDepth()
        {
            Assert.Less(ZoneOutlineShape.MaxVertices, 65536, "16 bit indices");
            var shape = new ZoneOutlineShape();
            var random = new System.Random(5);
            int most = 0;
            foreach (float core in new[] { CoreRadius, 20f, 3f })
            {
                var zones = new ZoneGrid(core);
                for (int n = 0; n < 1500; n++)
                {
                    Vector3 p = Sample(random, n);
                    float top = p.magnitude, depth = n % 5 == 0 ? ZoneOutlineShape.FullDepth : Range(random, 0, 90);
                    if (n % 7 == 0) depth = top;
                    var zone = zones.ZoneAt(p, Sides[n % Sides.Length]);
                    Assert.IsTrue(shape.Build(zones, in zone, top, top - depth));
                    CheckMesh(shape, $"core {core}, {zone}, {top} m, depth {depth}");
                    most = Mathf.Max(most, shape.VertexCount);
                    Radii(shape, out float low, out float high);
                    Assert.Greater(low, Mathf.Max(core, top - Mathf.Max(ZoneOutlineShape.FullDepth, ZoneOutlineShape.FadeEnd)) - .3f);
                    Assert.Less(high, top + .3f);
                }
            }
            Assert.Greater(most, ZoneOutlineShape.MaxVertices / 3, "The buffers are not far too large");
        }

        [Test]
        public void TheFacesOfTheOutlineLookOutwards()
        {
            var shape = new ZoneOutlineShape();
            var zone = grid.ZoneAt(new Vector3(100, 310, -90), 8);
            Assert.IsTrue(shape.Build(grid, in zone, 250, 220));
            // Every bar is a closed body of its own: its signed volume is positive when the faces look outwards.
            int bar = 0;
            while (bar < shape.IndexCount)
            {
                int end = bar + 3, reach = shape.Indices[bar];
                Vector3 origin = shape.Vertices[shape.Indices[bar]];
                double volume = 0;
                for (int i = bar; i < shape.IndexCount; i += 3)
                {
                    // Vertices of a bar are consecutive; a new bar starts behind the last vertex used so far with a side face.
                    if (i > bar && shape.Indices[i] == reach + 1 && i + 1 < shape.IndexCount && shape.Indices[i + 1] == reach + 2) break;
                    for (int k = 0; k < 3; k++) reach = Math.Max(reach, shape.Indices[i + k]);
                    volume += Vector3.Dot(shape.Vertices[shape.Indices[i]] - origin,
                        Vector3.Cross(shape.Vertices[shape.Indices[i + 1]] - origin, shape.Vertices[shape.Indices[i + 2]] - origin)) / 6;
                    end = i + 3;
                }
                Assert.Greater(volume, 0, $"Bar at index {bar}");
                bar = end;
            }
        }

        [Test]
        public void TheOutlineReachesTheFloorAndWidensAtTheNextBand()
        {
            var shape = new ZoneOutlineShape();
            float border = grid.Bottom(2);
            Vector3 p = new Vector3(100, 310, -90).normalized * (border + 20);
            var zone = grid.ZoneAt(p, 8);
            var below = grid.Below(in zone);
            Assert.IsTrue(shape.Build(grid, in zone, border + 20, border + 4));
            int shallow = shape.VertexCount;
            Radii(shape, out float low, out float high);
            Assert.AreEqual(border + 4, low, .3f);
            Assert.AreEqual(border + 20, high, .3f);

            Assert.IsTrue(shape.Build(grid, in zone, border + 20, border - 12));
            Assert.Greater(shape.VertexCount, shallow);
            Radii(shape, out low, out _);
            Assert.AreEqual(border - 12, low, .3f);
            Vector4 narrow = GridOverlay.ZoneEdges(grid, in zone), wide = GridOverlay.ZoneEdges(grid, in below);
            Vector4 info = GridOverlay.ZoneInfo(in zone, 1);
            float widest = 0;
            for (int i = 0; i < shape.VertexCount; i++)
            {
                Vector3 vertex = shape.Vertices[i];
                Assert.Less(Outside(wide, info, vertex), .3f, "Nothing outside the wider zone");
                if (vertex.magnitude > border + .5f) Assert.Less(Outside(narrow, info, vertex), .3f, "Above the band border the zone itself");
                else widest = Mathf.Max(widest, Outside(narrow, info, vertex));
            }
            Assert.Greater(widest, grid.Width(in zone, border) * .8f, "The zone below is about twice as wide");
        }

        [Test]
        public void VeryDeepColumnsFadeOut()
        {
            var shape = new ZoneOutlineShape();
            Vector3 p = new Vector3(-100, 50, 310).normalized * PlanetRadius;
            var zone = grid.ZoneAt(p, 16);
            foreach (float floor in new[] { 0, CoreRadius, PlanetRadius - ZoneOutlineShape.FullDepth - 1 })
            {
                Assert.IsTrue(shape.Build(grid, in zone, PlanetRadius, floor));
                CheckMesh(shape, $"floor {floor}");
                Radii(shape, out float low, out _);
                Assert.AreEqual(PlanetRadius - ZoneOutlineShape.FadeEnd, low, .3f);
                for (int i = 0; i < shape.VertexCount; i++)
                {
                    float depth = PlanetRadius - shape.Vertices[i].magnitude;
                    if (depth < ZoneOutlineShape.FadeStart - .3f) Assert.AreEqual(255, shape.Colors[i].a);
                    if (depth > ZoneOutlineShape.FadeEnd - .3f) Assert.Less(shape.Colors[i].a, 5);
                }
            }
            Assert.IsTrue(shape.Build(grid, in zone, PlanetRadius, PlanetRadius - ZoneOutlineShape.FullDepth));
            for (int i = 0; i < shape.VertexCount; i++) Assert.AreEqual(255, shape.Colors[i].a);
            Assert.IsFalse(shape.Build(grid, default, PlanetRadius, 300));
            Assert.AreEqual(0, shape.IndexCount);
        }
    }
}
