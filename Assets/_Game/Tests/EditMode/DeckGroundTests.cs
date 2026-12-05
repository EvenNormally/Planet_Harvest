using NUnit.Framework;
using PlanetHarvest.Construction;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Decks of the construction modules as ground: analytic top faces, nearest hit, world transform, DeckAt.</summary>
    public class DeckGroundTests
    {
        private BuildSites sites;
        private ModuleLedger modules;
        private BuildSite site;

        [SetUp]
        public void Create()
        {
            sites = BuildingFixture.Sites();
            modules = new ModuleLedger();
            site = BuildingFixture.Site(sites);
        }

        private int Plate(Vector2Int cell, int level) => modules.Add(ModuleKind.Floor, new ModuleAddress(0, cell, 0, level));

        private Vector3 Above(Vector2 plane, float height) => SurfaceGrid.PointOnPlane(site, plane, height);

        [Test]
        public void ARayDownHitsThePlateTopAtItsLevel()
        {
            Plate(new Vector2Int(0, 0), 5);
            var ground = new DeckGround(null, modules, sites, null);
            Assert.IsTrue(ground.Cast(Above(new Vector2(2, 2), 20), -site.Up, 50, out float distance, out Vector3 normal));
            Assert.AreEqual(15f, distance, 1e-3f);
            Assert.Less(Vector3.Angle(normal, site.Up), .01f);

            Assert.IsFalse(ground.Cast(Above(new Vector2(2, 2), 20), -site.Up, 14.9f, out _, out _), "out of reach");
            Assert.IsFalse(ground.Cast(Above(new Vector2(2, 2), 0), site.Up, 50, out _, out _), "only top faces");
            Assert.IsFalse(ground.Cast(Above(new Vector2(6, 2), 20), -site.Up, 50, out _, out _), "beside the plate");
            Assert.IsFalse(ground.Cast(Above(new Vector2(2, 2), 4), -site.Up, 50, out _, out _), "below the plate");
        }

        [Test]
        public void TheNearestOfTerrainAndDeckWins()
        {
            Plate(new Vector2Int(0, 0), 5);
            Plate(new Vector2Int(4, 4), -5);
            var terrain = new SphereGround();
            var ground = new DeckGround(terrain, modules, sites, () => Matrix4x4.identity);

            // Deck above the terrain: the deck.
            Assert.IsTrue(ground.Cast(Above(new Vector2(2, 2), 20), -site.Up, 60, out float distance, out Vector3 normal));
            Assert.AreEqual(15f, distance, 1e-3f);
            Assert.Less(Vector3.Angle(normal, site.Up), .01f);

            // Deck buried below the terrain: the terrain.
            Vector3 origin = Above(new Vector2(10, 10), 20);
            Assert.IsTrue(terrain.Cast(origin, -site.Up, 60, out float expected, out _));
            Assert.IsTrue(ground.Cast(origin, -site.Up, 60, out distance, out _));
            Assert.AreEqual(expected, distance, 1e-4f);
            Assert.Less(distance, 25f);

            // Terrain out of reach of a short ray that still reaches the deck above it.
            Assert.IsTrue(ground.Cast(Above(new Vector2(2, 2), 20), -site.Up, 16, out distance, out _));
            Assert.AreEqual(15f, distance, 1e-3f);
        }

        [Test]
        public void RaysAreInWorldSpace()
        {
            Plate(new Vector2Int(0, 0), 5);
            Matrix4x4 toWorld = Matrix4x4.TRS(new Vector3(50, -20, 10), Quaternion.Euler(10, 20, 30), Vector3.one);
            var ground = new DeckGround(null, modules, sites, () => toWorld);
            Vector3 origin = toWorld.MultiplyPoint3x4(Above(new Vector2(2, 2), 20));
            Vector3 down = toWorld.MultiplyVector(-site.Up);
            Assert.IsTrue(ground.Cast(origin, down * 3, 50, out float distance, out Vector3 normal), "direction need not be normalised");
            Assert.AreEqual(15f, distance, 1e-3f);
            Assert.Less(Vector3.Angle(normal, toWorld.MultiplyVector(site.Up)), .01f);
        }

        [Test]
        public void StairsAndAnEmptyLedgerAreNoGround()
        {
            var terrain = new SphereGround();
            var ground = new DeckGround(terrain, modules, sites, null);
            Vector3 origin = Above(new Vector2(1, 1), 20);
            Assert.IsTrue(terrain.Cast(origin, -site.Up, 60, out float expected, out _));
            Assert.IsTrue(ground.Cast(origin, -site.Up, 60, out float distance, out _), "empty ledger: the terrain only");
            Assert.AreEqual(expected, distance);
            Assert.IsFalse(ground.DeckAt(Above(new Vector2(1, 1), 0), 10, out _, out _));

            modules.Add(ModuleKind.Stairs, new ModuleAddress(0, new Vector2Int(0, 0), 0, 5));
            var decksOnly = new DeckGround(null, modules, sites, null);
            Assert.IsFalse(decksOnly.Cast(origin, -site.Up, 60, out _, out _));
            Assert.IsFalse(decksOnly.DeckAt(Above(new Vector2(1, 1), 9), 10, out _, out _));
        }

        [Test]
        public void ADeviceOnADeckKeepsItsGroundWhenTheTerrainBelowIsGone()
        {
            // The sinking and support probes of masts and hoppers cast down through the build ground (PlanetPlacement.BuildGround).
            Plate(new Vector2Int(0, 0), 5);
            var terrain = new SphereGround();
            var ground = new DeckGround(terrain, modules, sites, null);
            Vector3 foot = Above(new Vector2(1, 3), 5);
            Vector3 origin = foot + site.Up * 1.5f;
            Assert.IsTrue(ground.Cast(origin, -site.Up, 3, out float before, out _));
            Assert.AreEqual(1.5f, before, 1e-3f);

            terrain.Surface = p => float.NaN;
            Assert.IsFalse(terrain.Cast(origin, -site.Up, 60, out _, out _), "no terrain left");
            Assert.IsTrue(ground.Cast(origin, -site.Up, 3, out float after, out Vector3 normal), "the deck still carries it");
            Assert.AreEqual(before, after, 1e-5f, "nothing sinks");
            Assert.Less(Vector3.Angle(normal, site.Up), .01f);
            Assert.IsTrue(ground.DeckAt(foot + site.Up * .05f, .35f, out int at, out int level));
            Assert.AreEqual(0, at);
            Assert.AreEqual(5, level);

            // Beside the deck the device would fall: no ground at all there.
            Assert.IsFalse(ground.Cast(Above(new Vector2(9, 3), 6.5f), -site.Up, 60, out _, out _));
        }

        [Test]
        public void DeckAtFindsTheDeckDirectlyBelow()
        {
            Plate(new Vector2Int(0, 0), 5);
            Plate(new Vector2Int(0, 0), 9);
            var ground = new DeckGround(null, modules, sites, null);

            Assert.IsTrue(ground.DeckAt(Above(new Vector2(2, 2), 5.5f), 1, out int at, out int level));
            Assert.AreEqual(0, at);
            Assert.AreEqual(5, level);
            Assert.IsTrue(ground.DeckAt(Above(new Vector2(2, 2), 4.98f), 1, out _, out level), "standing slightly in the plate");
            Assert.AreEqual(5, level);
            Assert.IsTrue(ground.DeckAt(Above(new Vector2(2, 2), 9.2f), 1, out _, out level));
            Assert.AreEqual(9, level, "the upper storey");
            Assert.IsTrue(ground.DeckAt(Above(new Vector2(2, 2), 8), 4, out _, out level));
            Assert.AreEqual(5, level, "below the upper plate");

            Assert.IsFalse(ground.DeckAt(Above(new Vector2(2, 2), 7), 1, out at, out _), "out of reach");
            Assert.AreEqual(-1, at);
            Assert.IsFalse(ground.DeckAt(Above(new Vector2(6, 2), 5.5f), 1, out _, out _), "beside the plates");
        }
    }
}
