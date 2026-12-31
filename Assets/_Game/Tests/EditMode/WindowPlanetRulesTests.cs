using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Planets;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The stand-in planet in the windows of the station: size, place, what it hides and when it is drawn anew.</summary>
    public class WindowPlanetRulesTests
    {
        /// <summary>Coast planet: mean radius, its peaks, the highest thing on it (the 84-m cannon) and the landing plateau.</summary>
        private const float Planet = 340, Peaks = 410, Highest = 440, Plateau = 10;
        private static readonly Vector3 Centre = new Vector3(12, -30, 7);

        private static readonly float[] Orbits = { Planet + SpaceStationHub.OrbitAltitude, Planet + Plateau + SpaceStationHub.OrbitAltitude };

        private static Vector3 Station(float orbit) => Centre + new Vector3(.3f, .8f, -.52f).normalized * orbit;

        [Test]
        public void ItIsClearlyLargerThanTheLivePlanetAndFitsTheView()
        {
            foreach (float orbit in Orbits)
            {
                float live = WindowPlanetRules.AngleOf(Planet, orbit);
                float shown = WindowPlanetRules.AngleOf(WindowPlanetRules.Radius(orbit), WindowPlanetRules.Distance(orbit));
                Assert.AreEqual(WindowPlanetRules.AngularRadius, shown, .01f);
                Assert.Greater(shown, live * 1.5f);
                float halo = WindowPlanetRules.AngleOf(WindowPlanetRules.Radius(orbit) * WindowPlanetRules.HaloReach, WindowPlanetRules.Distance(orbit));
                Assert.Less(halo, 30, "disc and halo fit a view of 60 degrees");
                Assert.AreEqual(WindowPlanetRules.Radius(orbit), Planet * WindowPlanetRules.Scale(orbit, Planet), .01f);
            }
        }

        [Test]
        public void ItHidesTheLivePlanetFromEveryEyeAboard()
        {
            foreach (float orbit in Orbits)
            {
                Vector3 station = Station(orbit), stand = WindowPlanetRules.Position(station, Centre);
                Assert.AreEqual(WindowPlanetRules.Distance(orbit), Vector3.Distance(station, stand), .01f);
                float radius = WindowPlanetRules.Radius(orbit);
                for (float reach = 0; reach <= WindowPlanetRules.HullReach; reach += 20)
                for (int longitude = 0; longitude < 360; longitude += 15)
                for (int latitude = -90; latitude <= 90; latitude += 15)
                {
                    Vector3 eye = station + Quaternion.Euler(latitude, longitude, 0) * Vector3.forward * reach;
                    Assert.IsTrue(WindowPlanetRules.Hides(eye, stand, radius, Centre, Highest), $"orbit {orbit}, eye {eye - station}");
                }
            }
        }

        [Test]
        public void HidingNeedsTheWholeBallBehindAndInside()
        {
            Vector3 eye = Vector3.zero, near = Vector3.forward * 100;
            Assert.IsTrue(WindowPlanetRules.Hides(eye, near, 50, Vector3.forward * 400, 100));
            Assert.IsFalse(WindowPlanetRules.Hides(eye, near, 50, Vector3.forward * 400, 230), "larger to the eye");
            Assert.IsFalse(WindowPlanetRules.Hides(eye, near, 50, Vector3.right * 400, 100), "beside it");
            Assert.IsFalse(WindowPlanetRules.Hides(eye, near, 50, Vector3.forward * 160, 20), "reaches into it");
            Assert.IsFalse(WindowPlanetRules.Hides(eye, Vector3.forward * 20, 50, Vector3.forward * 400, 100), "the eye is inside");
        }

        [Test]
        public void ItStaysClearOfTheStationAndInsideTheFarPlane()
        {
            foreach (float orbit in Orbits)
            {
                float peak = Peaks * WindowPlanetRules.Scale(orbit, Planet), distance = WindowPlanetRules.Distance(orbit);
                Assert.GreaterOrEqual(distance - peak - WindowPlanetRules.HullReach, WindowPlanetRules.Clearance, "even the end of the truss is clear of its peaks");
                Assert.Less(distance + peak + WindowPlanetRules.HullReach, SpaceStationHub.FarClip);
            }
        }

        [Test]
        public void CloudsAndAirLieRoundThePlanetInOrder()
        {
            Assert.Greater(WindowPlanetRules.CloudReach, 1);
            Assert.Greater(WindowPlanetRules.HaloReach, WindowPlanetRules.CloudReach, "the clouds float in the air");
            Assert.AreEqual(0, WindowPlanetRules.CloudAngle(0, WindowPlanetRules.WeatherTurn));
            Assert.AreEqual(Mathf.PI, WindowPlanetRules.CloudAngle(2700, WindowPlanetRules.WeatherTurn), .001f, "half a turn after three quarters of an hour");
            float back = WindowPlanetRules.CloudAngle(10, WindowPlanetRules.StreakTurn);
            Assert.That(back, Is.InRange(Mathf.PI, 2 * Mathf.PI), "the other way round, still within one turn");
        }

        [Test]
        public void FromOrbitTheColoursAreCalmerButStayThemselves()
        {
            for (int i = 0; i < SurfaceBiomes.Count; i++)
            for (int tone = 0; tone <= 1; tone++)
            {
                Color game = GlobeMath.Ground((SurfaceBiome)i, tone), seen = WindowPlanetRules.Satellite(game, false);
                Color.RGBToHSV(game, out float hue, out float strong, out float bright);
                Color.RGBToHSV(seen, out float hueSeen, out float strongSeen, out float brightSeen);
                Assert.Less(strongSeen, strong, $"{(SurfaceBiome)i}: less saturated");
                Assert.Less(brightSeen, bright, $"{(SurfaceBiome)i}: darker");
                Assert.AreEqual(0, Mathf.DeltaAngle(hue * 360, hueSeen * 360), 1, $"{(SurfaceBiome)i}: the same hue");
            }
            float forest = Share(SurfaceBiome.DeepForest), sand = Share(SurfaceBiome.Shore), sea = Light(WindowPlanetRules.Satellite(GlobeMath.Water(0, 1000), true));
            Assert.Greater(sand, forest * 1.3f, "sand keeps its light, forest swallows it");
            Assert.Less(sea, Light(WindowPlanetRules.Satellite(GlobeMath.Ground(SurfaceBiome.Meadow, .5f), false)), "the sea is the darkest large thing");
        }

        private static float Light(Color c) => c.r * .299f + c.g * .587f + c.b * .114f;
        private static float Share(SurfaceBiome biome)
        {
            Color game = GlobeMath.Ground(biome, .5f);
            return Light(WindowPlanetRules.Satellite(game, false)) / Light(game);
        }

        [Test]
        public void SnapshotsFollowMiningAndWaterButNotTooOften()
        {
            const float soon = WindowPlanetRules.SnapshotSeconds * .5f, later = WindowPlanetRules.SnapshotSeconds;
            Assert.IsTrue(WindowPlanetRules.SnapshotDue(-1, 0, -1, 0, float.PositiveInfinity), "the first one at once");
            Assert.IsFalse(WindowPlanetRules.SnapshotDue(5, 5, 2, 2, 1000), "nothing changed");
            Assert.IsTrue(WindowPlanetRules.SnapshotDue(5, 6, 2, 2, later), "a cell was mined");
            Assert.IsTrue(WindowPlanetRules.SnapshotDue(5, 5, 2, 3, later), "a water line moved");
            Assert.IsTrue(WindowPlanetRules.SnapshotDue(5, 0, 2, 2, later), "another save has fewer cells mined");
            Assert.IsFalse(WindowPlanetRules.SnapshotDue(5, 6, 2, 3, soon), "not again so soon");
        }
    }
}
