using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Surface grid of the build sites (plan §3.2): addresses, snapping, sites and their persistence.</summary>
    public class SurfaceGridTests
    {
        private const float PlanetRadius = 340;
        private static readonly Vector2Int Small = new Vector2Int(1, 1), Workshop = new Vector2Int(2, 3);

        /// <summary>A site at a tilted origin, so no axis lines up with the world axes by luck.</summary>
        private static BuildSite TiltedSite(int id = 0, float radius = PlanetRadius)
        {
            Vector3 origin = new Vector3(120.3f, 300.7f, -80.2f).normalized * radius;
            Assert.IsTrue(SurfaceGrid.TryCreateSite(id, origin, new Vector3(1, .2f, .3f), out var site));
            return site;
        }

        [Serializable] private sealed class SitesWire { public BuildSiteSnapshot[] sites; }

        [Test]
        public void AddressGivesTheSamePoseBitForBitAndSurvivesASaveRoundTrip()
        {
            var sites = new BuildSites(PlanetRadius);
            var first = TiltedSite();
            Assert.IsTrue(sites.Reset(first.Origin, first.Tangent));
            Assert.IsTrue(sites.TryGet(0, out var site));
            Vector3 aimed = SurfaceGrid.PointOnPlane(site, new Vector2(13.3f, -21.7f), 2.4f);
            var address = SurfaceGrid.Snap(site, aimed, 3, Workshop);

            void Compute(in BuildSite s, out Vector3 centre, out Vector3 front, out Vector3 forward, out Vector3 lineOrigin,
                out Vector3 lineDirection)
            {
                centre = SurfaceGrid.Centre(s, address, Workshop);
                front = SurfaceGrid.FrontCentre(s, address, Workshop);
                forward = SurfaceGrid.Forward(s, address.Turns);
                SurfaceGrid.GroundLine(s, address, Workshop, 30, out lineOrigin, out lineDirection);
            }

            Compute(site, out var c1, out var f1, out var w1, out var o1, out var d1);
            Compute(site, out var c2, out var f2, out var w2, out var o2, out var d2);
            Assert.AreEqual(c1, c2);
            Assert.AreEqual(f1, f2);
            Assert.AreEqual(w1, w2);
            Assert.AreEqual(o1, o2);
            Assert.AreEqual(d1, d2);
            Assert.AreEqual(address, SurfaceGrid.Snap(site, aimed, 3, Workshop), "Snapping is deterministic too");

            // Save/network: the sites travel as JSON, the address as integers.
            string json = JsonUtility.ToJson(new SitesWire { sites = sites.Capture() });
            var loaded = new BuildSites(PlanetRadius);
            loaded.Restore(JsonUtility.FromJson<SitesWire>(json).sites);
            Assert.IsTrue(loaded.TryGet(0, out var restored));
            Compute(restored, out var c3, out var f3, out var w3, out var o3, out var d3);
            Assert.AreEqual(c1, c3);
            Assert.AreEqual(f1, f3);
            Assert.AreEqual(w1, w3);
            Assert.AreEqual(o1, o3);
            Assert.AreEqual(d1, d3);
        }

        [Test]
        public void SnappedFrontEdgeLiesWithinHalfACellOfTheAimedPointAndTheFootprintGrowsAway()
        {
            var site = TiltedSite();
            var random = new System.Random(4711);
            var sizes = new[] { Small, Workshop, new Vector2Int(3, 3), new Vector2Int(4, 5) };
            for (int n = 0; n < 400; n++)
            {
                var size = sizes[n % sizes.Length];
                int turns = n / sizes.Length % 4;
                var plane = new Vector2((float)(random.NextDouble() * 80 - 40), (float)(random.NextDouble() * 80 - 40));
                float height = (float)(random.NextDouble() * 40 - 30);
                Vector3 target = SurfaceGrid.PointOnPlane(site, plane, height);
                var address = SurfaceGrid.Snap(site, target, turns, size);
                Assert.AreEqual(turns, address.Turns);
                Assert.AreEqual(site.Id, address.Site);
                Vector2 aimed = SurfaceGrid.PlanePoint(site, target);
                Vector2 front = SurfaceGrid.FrontPlane(address, size);
                Assert.LessOrEqual(Mathf.Abs(front.x - aimed.x), SurfaceGrid.CellSize * .5f + 1e-3f, $"x, {size} turns {turns}");
                Assert.LessOrEqual(Mathf.Abs(front.y - aimed.y), SurfaceGrid.CellSize * .5f + 1e-3f, $"y, {size} turns {turns}");
                // The same front point read back from 3D lands on the same front edge.
                Vector2 frontFrom3D = SurfaceGrid.PlanePoint(site, SurfaceGrid.FrontCentre(site, address, size, height));
                Assert.AreEqual(front.x, frontFrom3D.x, 1e-3f);
                Assert.AreEqual(front.y, frontFrom3D.y, 1e-3f);
                // The centre lies behind the front edge (footprint grows along −forward, the building faces the player).
                Vector2Int forward = SurfaceGrid.ForwardAxis(turns);
                Vector2 back = SurfaceGrid.CentrePlane(address, size) - front;
                Assert.AreEqual(-size.y * SurfaceGrid.CellSize * .5f, back.x * forward.x + back.y * forward.y, 1e-4f);
                // Every corner of the footprint lies on whole cells.
                RectInt cells = SurfaceGrid.Cells(address, size);
                Assert.AreEqual(SurfaceGrid.Extent(size, turns), cells.size);
            }
        }

        [Test]
        public void ViewerFacingTurnsPointTheBuildingBackAtThePlayer()
        {
            var site = TiltedSite();
            Assert.AreEqual(2, SurfaceGrid.TurnsFacing(site, site.Tangent), "Looking along +tangent: building faces −tangent");
            Assert.AreEqual(0, SurfaceGrid.TurnsFacing(site, -site.Tangent));
            Assert.AreEqual(1, SurfaceGrid.TurnsFacing(site, -site.Bitangent));
            Assert.AreEqual(3, SurfaceGrid.TurnsFacing(site, site.Bitangent + site.Tangent * .3f));
            Assert.AreEqual(0, SurfaceGrid.TurnsFacing(site, -site.Up), "Looking straight down falls back to 0");
            for (int turns = 0; turns < 4; turns++)
            {
                Vector3 forward = SurfaceGrid.Forward(site, turns), right = SurfaceGrid.Right(site, turns);
                Assert.AreEqual(1, forward.magnitude, 1e-5f);
                Assert.AreEqual(0, Vector3.Dot(forward, site.Up), 1e-5f);
                // Same handedness as Quaternion.LookRotation(forward, up): right = up × forward.
                Assert.Less(Vector3.Angle(Vector3.Cross(site.Up, forward), right), .01f);
                Assert.Less(Vector3.Angle(SurfaceGrid.Forward(site, SurfaceGrid.TurnsFacing(site, -forward)), forward), .01f);
            }
            var faced = SurfaceGrid.Snap(site, site.Origin, site.Tangent, 1, Small);
            Assert.AreEqual(3, faced.Turns, "Facing (2) plus one extra quarter turn");
        }

        [Test]
        public void NeighbouringBuildingsInOneRowKeepTheExactSpacing()
        {
            var site = TiltedSite();
            var size = new Vector2Int(2, 2);
            var left = new GridAddress(site.Id, new Vector2Int(3, 5), 0);
            var right = new GridAddress(site.Id, new Vector2Int(5, 5), 0);
            Vector2 a = SurfaceGrid.CentrePlane(left, size), b = SurfaceGrid.CentrePlane(right, size);
            Assert.AreEqual(4f, b.x - a.x, "Two cells of 2 m, exact");
            Assert.AreEqual(0f, b.y - a.y);
            Assert.IsFalse(SurfaceGrid.Cells(left, size).Overlaps(SurfaceGrid.Cells(right, size)), "Adjacent, not overlapping");
            // Through 3D at different heights (pit floor and rim): the tangent-plane distance stays 4 m.
            Vector3 low = SurfaceGrid.Centre(site, left, size, -25), high = SurfaceGrid.Centre(site, right, size, 3);
            Assert.AreEqual(4f, (SurfaceGrid.PlanePoint(site, high) - SurfaceGrid.PlanePoint(site, low)).magnitude, 1e-3f);
            // Snapping the second building at the front edge of the first one's right neighbour gives the same address.
            Vector3 aim = SurfaceGrid.FrontCentre(site, right, size, 1.7f);
            Assert.AreEqual(right, SurfaceGrid.Snap(site, aim, 0, size));
        }

        [Test]
        public void TheCellOfAPointDoesNotDependOnItsHeight()
        {
            var site = TiltedSite();
            Vector3 up = site.Up;
            for (int x = -30; x <= 30; x += 7)
            for (int y = -30; y <= 30; y += 5)
            {
                Vector3 point = site.Origin + site.Bitangent * (x * 2 + 1.1f) + site.Tangent * (y * 2 + .7f);
                Vector2Int cell = SurfaceGrid.CellOf(site, point);
                Assert.AreEqual(new Vector2Int(x, y), cell);
                foreach (float height in new[] { -150f, -40f, -3.3f, 2f, 25f })
                    Assert.AreEqual(cell, SurfaceGrid.CellOf(site, point + up * height), $"height {height}");
            }
        }

        [Test]
        public void RadiusIsSixtyFourMetresAtTheSurfaceAndShrinksInDeepPits()
        {
            Assert.AreEqual(64f, SurfaceGrid.RadiusFor(340), 1e-4f);
            Assert.AreEqual(28.5f, SurfaceGrid.RadiusFor(150), 1e-4f);
            Assert.AreEqual(64f, TiltedSite().Radius, 1e-4f);
            Assert.AreEqual(28.5f, TiltedSite(radius: 150).Radius, 1e-4f);
            Assert.IsFalse(SurfaceGrid.TryCreateSite(0, Vector3.up * 340, Vector3.up, out _), "Tangent along up");
            Assert.IsFalse(SurfaceGrid.TryCreateSite(0, Vector3.zero, Vector3.forward, out _), "Origin at the centre");
            Assert.IsFalse(SurfaceGrid.TryCreateSite(0, new Vector3(float.NaN, 340, 0), Vector3.forward, out _));
        }

        [Test]
        public void BuildingsMustLieFullyInsideTheirSiteCircle()
        {
            var sites = new BuildSites(PlanetRadius);
            Assert.IsTrue(sites.Reset(Vector3.up * PlanetRadius, Vector3.forward));
            Assert.IsTrue(sites.TryGet(0, out var site));
            // Cells 30 (x 60..62 m) and 31 (62..64 m) on the x axis; the outer corner of 31 at (64, 2) is outside 64 m.
            Assert.IsTrue(sites.Fits(new GridAddress(0, new Vector2Int(30, 0), 0), Small));
            Assert.IsFalse(sites.Fits(new GridAddress(0, new Vector2Int(31, 0), 0), Small));
            // Diagonal: (44, 44) lies at 62.2 m, (46, 46) at 65.1 m.
            Assert.IsTrue(sites.Fits(new GridAddress(0, new Vector2Int(21, 21), 0), Small));
            Assert.IsFalse(sites.Fits(new GridAddress(0, new Vector2Int(22, 22), 0), Small));
            Assert.IsFalse(sites.Fits(new GridAddress(1, new Vector2Int(0, 0), 0), Small), "Unknown site");
            var invalid = new GridAddress { Site = 0, Cell = Vector2Int.zero, Turns = 5 };
            Assert.IsFalse(SurfaceGrid.IsValid(invalid));
            Assert.IsFalse(SurfaceGrid.Fits(site, invalid, Small), "Invalid turns (e.g. from the network)");
            // Turning a 2×3 building swaps its extent: turned it covers x 58..64 m, unturned x 58..62 m and y 0..6 m.
            Assert.IsTrue(sites.Fits(new GridAddress(0, new Vector2Int(28, 0), 1), Workshop));
            Assert.IsFalse(sites.Fits(new GridAddress(0, new Vector2Int(29, 0), 1), Workshop));
            Assert.IsTrue(sites.Fits(new GridAddress(0, new Vector2Int(29, 0), 0), Workshop));
        }

        [Test]
        public void PointsBelongToTheSiteWithTheNearestOriginAndPitsShareTheRimGrid()
        {
            var sites = new BuildSites(PlanetRadius);
            Assert.IsTrue(sites.Reset(Vector3.up * PlanetRadius, Vector3.forward));
            Assert.AreEqual(0, sites.Find(new Vector3(10, PlanetRadius, -20)));
            Assert.AreEqual(0, sites.Find(Vector3.up * 150), "Pit floor below the site belongs to it");
            Assert.AreEqual(-1, sites.Find(Vector3.down * PlanetRadius), "Other side of the planet");
            Assert.AreEqual(-1, sites.Find(new Vector3(80, 330, 0)), "Outside the circle");
        }

        [Test]
        public void FoundingIsRejectedInsideOrOverlappingAnExistingSite()
        {
            var sites = new BuildSites(PlanetRadius);
            Assert.IsTrue(sites.Reset(Vector3.up * PlanetRadius, Vector3.forward));
            Assert.AreEqual(SiteFounding.Inside, sites.Found(OnSphere(40, 0), Vector3.right, out _));
            Assert.AreEqual(SiteFounding.Overlaps, sites.Found(OnSphere(100, 0), Vector3.right, out _));
            Assert.AreEqual(SiteFounding.Invalid, sites.Found(Vector3.up * 3 * PlanetRadius, Vector3.right, out _), "Beyond 2 × radius");
            Assert.AreEqual(1, sites.Count);

            // Far away (a quarter around the planet): founded with the requested direction.
            Vector3 far = Vector3.right * PlanetRadius;
            Assert.AreEqual(SiteFounding.Founded, sites.Found(far, new Vector3(1, 0, 1), out var site));
            Assert.AreEqual(1, site.Id);
            Assert.Less(Vector3.Angle(site.Tangent, Vector3.forward), .01f, "Direction projected onto the new tangent plane");
            Assert.AreEqual(2, sites.Count);
            Assert.AreEqual(1, sites.Find(far + Vector3.forward * 10));
        }

        [Test]
        public void AnAdjacentSiteTakesOverTheNeighboursDirection()
        {
            // Plane separation 131 m: no overlap (64 + 64) but within the adjacency gap.
            foreach (var (tangent0, expected) in new[]
            {
                (Vector3.forward, (Func<Vector3, Vector3>)(n => Vector3.forward)),
                // Along the connecting great circle: the tangent turns with the surface.
                (Vector3.right, (Func<Vector3, Vector3>)(n => new Vector3(n.y, -n.x, 0)))
            })
            {
                var sites = new BuildSites(PlanetRadius);
                Assert.IsTrue(sites.Reset(Vector3.up * PlanetRadius, tangent0));
                Vector3 origin = OnSphere(131, 0);
                Assert.AreEqual(SiteFounding.Founded, sites.Found(origin, new Vector3(1, 0, 1), out var site));
                Vector3 up = origin.normalized;
                Assert.Less(Vector3.Angle(site.Tangent, expected(up)), .01f, $"tangent {site.Tangent}");
                Assert.AreEqual(0, Vector3.Dot(site.Tangent, up), 1e-5f);
            }
            // Not adjacent: the requested direction counts.
            var lone = new BuildSites(PlanetRadius);
            Assert.IsTrue(lone.Reset(Vector3.up * PlanetRadius, Vector3.right));
            Vector3 distant = OnSphere(200, 0);
            Assert.AreEqual(SiteFounding.Founded, lone.Found(distant, Vector3.forward, out var own));
            Assert.Less(Vector3.Angle(own.Tangent, Vector3.forward), .01f);
        }

        [Test]
        public void RemovingKeepsSiteZeroAndIdsKeepRising()
        {
            var sites = new BuildSites(PlanetRadius);
            Assert.IsTrue(sites.Reset(Vector3.up * PlanetRadius, Vector3.forward));
            Assert.AreEqual(SiteFounding.Founded, sites.Found(Vector3.right * PlanetRadius, Vector3.forward, out var a));
            Assert.AreEqual(SiteFounding.Founded, sites.Found(Vector3.left * PlanetRadius, Vector3.forward, out var b));
            Assert.AreEqual(new[] { 1, 2 }, new[] { a.Id, b.Id });
            int revision = sites.Revision;
            Assert.IsFalse(sites.Remove(0), "Site 0 stays");
            Assert.IsTrue(sites.Remove(2));
            Assert.IsFalse(sites.Remove(2));
            Assert.Greater(sites.Revision, revision);
            Assert.AreEqual(SiteFounding.Founded, sites.Found(Vector3.back * PlanetRadius, Vector3.up, out var c));
            Assert.AreEqual(3, c.Id, "Ids are never reused in a session");
        }

        [Test]
        public void CaptureAndRestoreRoundTripAndValidateRejectsBrokenData()
        {
            var sites = new BuildSites(PlanetRadius);
            var first = TiltedSite();
            Assert.IsTrue(sites.Reset(first.Origin, first.Tangent));
            Assert.AreEqual(SiteFounding.Founded, sites.Found(-first.Origin, Vector3.forward, out _));
            var captured = sites.Capture();
            Assert.IsTrue(BuildSites.Validate(captured, PlanetRadius, out string error), error);
            var wire = JsonUtility.FromJson<SitesWire>(JsonUtility.ToJson(new SitesWire { sites = captured }));
            var restored = new BuildSites(PlanetRadius);
            restored.Restore(wire.sites, 5);
            Assert.AreEqual(sites.Count, restored.Count);
            for (int i = 0; i < sites.Count; i++)
            {
                Assert.AreEqual(sites[i].Id, restored[i].Id);
                Assert.AreEqual(sites[i].Origin, restored[i].Origin);
                Assert.AreEqual(sites[i].Tangent, restored[i].Tangent);
            }
            Assert.AreEqual(5, restored.NextId);
            Assert.IsTrue(BuildSites.Validate(null, PlanetRadius, out _), "No sites yet is valid");

            BuildSiteSnapshot Entry(int id, Vector3 origin, Vector3 tangent) =>
                new BuildSiteSnapshot { id = id, origin = origin, tangent = tangent };
            var zero = Entry(0, Vector3.up * PlanetRadius, Vector3.forward);
            var broken = new Dictionary<string, BuildSiteSnapshot[]>
            {
                ["null entry"] = new[] { zero, null },
                ["duplicate id"] = new[] { zero, Entry(0, Vector3.down * PlanetRadius, Vector3.forward) },
                ["negative id"] = new[] { zero, Entry(-1, Vector3.down * PlanetRadius, Vector3.forward) },
                ["site 0 missing"] = new[] { Entry(1, Vector3.up * PlanetRadius, Vector3.forward) },
                ["NaN"] = new[] { Entry(0, new Vector3(float.NaN, PlanetRadius, 0), Vector3.forward) },
                ["infinite tangent"] = new[] { Entry(0, Vector3.up * PlanetRadius, new Vector3(float.PositiveInfinity, 0, 0)) },
                ["tangent not normalised"] = new[] { Entry(0, Vector3.up * PlanetRadius, Vector3.forward * 2) },
                ["tangent not perpendicular"] = new[] { Entry(0, Vector3.up * PlanetRadius, new Vector3(0, .6f, .8f)) },
                ["origin too far"] = new[] { Entry(0, Vector3.up * (2 * PlanetRadius + 1), Vector3.forward) },
                ["origin at the centre"] = new[] { Entry(0, Vector3.zero, Vector3.forward) },
                ["overlap"] = new[] { zero, Entry(1, OnSphere(60, 0), Vector3.forward) }
            };
            foreach (var pair in broken)
            {
                Assert.IsFalse(BuildSites.Validate(pair.Value, PlanetRadius, out string reason), pair.Key);
                Assert.IsNotEmpty(reason, pair.Key);
                Assert.Throws<ArgumentException>(() => new BuildSites(PlanetRadius).Restore(pair.Value), pair.Key);
            }
            var tooMany = new BuildSiteSnapshot[BuildSites.MaxSites + 1];
            for (int i = 0; i < tooMany.Length; i++) tooMany[i] = Entry(i, Vector3.up * PlanetRadius, Vector3.forward);
            Assert.IsFalse(BuildSites.Validate(tooMany, PlanetRadius, out _), "Count limit");
        }

        [Test]
        public void CurvatureErrorAtTheRimOfASixtyFourMetreSiteStaysBelowTwoPercent()
        {
            var site = TiltedSite();
            Assert.AreEqual(64f, site.Radius, 1e-4f);
            // Neighbouring cells near the rim, radially (worst direction) and along the rim.
            var pairs = new[]
            {
                (new Vector2Int(30, 0), new Vector2Int(31, 0)),
                (new Vector2Int(-32, -1), new Vector2Int(-31, -1)),
                (new Vector2Int(0, 30), new Vector2Int(0, 31)),
                (new Vector2Int(21, 21), new Vector2Int(22, 21)),
                (new Vector2Int(30, -1), new Vector2Int(30, 0))
            };
            foreach (var (a, b) in pairs)
            {
                Vector3 pa = OnTerrain(site, new GridAddress(site.Id, a, 0)), pb = OnTerrain(site, new GridAddress(site.Id, b, 0));
                float error = Mathf.Abs((pa - pb).magnitude / SurfaceGrid.CellSize - 1);
                Assert.Less(error, .02f, $"{a} → {b}: {error:P2}");
            }
        }

        /// <summary>Where the ground line of a 1×1 address meets the untouched 340 m sphere (double precision).</summary>
        private static Vector3 OnTerrain(in BuildSite site, GridAddress address)
        {
            SurfaceGrid.GroundLine(site, address, Small, 20, out Vector3 origin, out Vector3 direction);
            double ox = origin.x, oy = origin.y, oz = origin.z, dx = direction.x, dy = direction.y, dz = direction.z;
            double b = ox * dx + oy * dy + oz * dz, c = ox * ox + oy * oy + oz * oz - (double)PlanetRadius * PlanetRadius;
            double t = -b - Math.Sqrt(b * b - c);
            return new Vector3((float)(ox + dx * t), (float)(oy + dy * t), (float)(oz + dz * t));
        }

        [Test]
        public void FreeDevicesSnapToWholeMetresAtTheirHeight()
        {
            var site = TiltedSite();
            Vector3 point = SurfaceGrid.PointOnPlane(site, new Vector2(7.4f, -3.6f), -4.25f);
            Vector3 snapped = SurfaceGrid.SnapFree(site, point, out Vector2Int metres);
            Assert.AreEqual(new Vector2Int(7, -4), metres);
            Vector2 plane = SurfaceGrid.PlanePoint(site, snapped);
            Assert.AreEqual(7f, plane.x, 1e-3f);
            Assert.AreEqual(-4f, plane.y, 1e-3f);
            Assert.AreEqual(-4.25f, SurfaceGrid.HeightAbovePlane(site, snapped), 1e-3f);
        }

        [Test]
        public void RequestAimAndShaderValuesFollowTheSiteInWorldSpace()
        {
            var site = TiltedSite();
            var planetToWorld = Matrix4x4.TRS(new Vector3(5, -2, 9), Quaternion.Euler(10, 70, -25), Vector3.one);
            var address = SurfaceGrid.Snap(site, site.Origin, 1, Workshop);
            SurfaceGrid.GroundLine(site, address, Workshop, 10, planetToWorld, out Vector3 lineOrigin, out Vector3 lineDirection);
            Vector3 worldTarget = lineOrigin + lineDirection * 10;
            var request = new PlacementRequest { Yaw = 45, ReferenceForward = Vector3.up };
            SurfaceGrid.Aim(ref request, site, address.Turns, worldTarget, planetToWorld);
            Assert.AreEqual(worldTarget, request.Target);
            Assert.AreEqual(0f, request.Yaw);
            Vector3 worldForward = planetToWorld.MultiplyVector(SurfaceGrid.Forward(site, 1));
            Assert.Less(Vector3.Angle(request.ReferenceForward, worldForward), .01f);
            // PlacementService stands the object radially at the target; its forward follows the site forward.
            Vector3 centre = planetToWorld.MultiplyPoint3x4(Vector3.zero);
            Quaternion frame = PlacementService.Frame(request.Target, centre, request.ReferenceForward, request.Yaw);
            // The footprint centre lies 3 m behind the aimed site origin: the radial up there tilts by about 0.5°.
            Assert.Less(Vector3.Angle(frame * Vector3.forward, worldForward), 1f);

            var shader = SurfaceGrid.ShaderFrame(site, planetToWorld);
            Assert.Less((shader.Origin - planetToWorld.MultiplyPoint3x4(site.Origin)).magnitude, 1e-3f);
            Assert.Less(Vector3.Angle(shader.Up, planetToWorld.MultiplyVector(site.Up)), .01f);
            Assert.Less(Vector3.Angle(shader.Tangent, planetToWorld.MultiplyVector(site.Tangent)), .01f);
            Assert.Less(Vector3.Angle(shader.Bitangent, planetToWorld.MultiplyVector(site.Bitangent)), .01f);
            Assert.AreEqual(SurfaceGrid.CellSize, shader.CellSize);
            Assert.AreEqual(64f, shader.Radius, 1e-4f);
        }

        [Test]
        public void OccupiedCellsAreListedRowByRow()
        {
            var cells = new List<Vector2Int>();
            SurfaceGrid.Cells(new GridAddress(0, new Vector2Int(-1, 2), 1), Workshop, cells);
            CollectionAssert.AreEqual(new[]
            {
                new Vector2Int(-1, 2), new Vector2Int(0, 2), new Vector2Int(1, 2),
                new Vector2Int(-1, 3), new Vector2Int(0, 3), new Vector2Int(1, 3)
            }, cells);
        }

        /// <summary>Point on the 340 m sphere at a distance along the surface towards +x from the north pole.</summary>
        private static Vector3 OnSphere(float planeDistance, float z)
        {
            float x = planeDistance;
            float y = Mathf.Sqrt(PlanetRadius * PlanetRadius - x * x - z * z);
            return new Vector3(x, y, z);
        }
    }
}
