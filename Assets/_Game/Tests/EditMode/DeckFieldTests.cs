using System;
using NUnit.Framework;
using PlanetHarvest.Construction;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Gravity over decks: along the deck's up on it, radial below and away from it, without a step in between (#567).</summary>
    public class DeckFieldTests
    {
        private const float BodyHeight = 1.1f;

        /// <summary>A square deck of <c>2 × half + 1</c> modules a side in a frame at a distance from the centre.</summary>
        private sealed class Setup
        {
            public readonly BuildSites Sites = new BuildSites(340);
            public readonly ModuleLedger Modules = new ModuleLedger();
            public readonly DeckField Field;
            public readonly BuildSite Frame;

            public Setup(float distance, int half)
            {
                Assert.IsTrue(Sites.Reset(Vector3.up * 340, Vector3.forward));
                Frame = Deck(Vector3.right * distance, half);
                Field = new DeckField(Modules, Sites);
            }

            public BuildSite Deck(Vector3 origin, int half)
            {
                Assert.AreEqual(SiteFounding.Founded, Sites.Found(origin, Vector3.forward, SiteKind.Frame, out var site));
                for (int y = -half; y <= half; y++)
                for (int x = -half; x <= half; x++)
                    Modules.Add(ModuleKind.Floor, new ModuleAddress(site.Id, new Vector2Int(2 * x - 1, 2 * y - 1), 0, 0));
                return site;
            }

            public Vector3 At(float x, float height) => SurfaceGrid.PointOnPlane(Frame, new Vector2(x, 0), height);
        }

        [Test]
        public void OnADeckUpIsTheDecksUpFromTheMiddleToTheRim([Values(340f, 61f, 21f)] float distance)
        {
            var setup = new Setup(distance, 1);
            for (float x = -6; x <= 6; x += .5f)
                Assert.Less(Vector3.Angle(setup.Frame.Up, setup.Field.Up(setup.At(x, BodyHeight))), .1f, $"{x} m from the middle");
            if (distance < 30) Assert.Greater(Vector3.Angle(setup.At(6, BodyHeight), setup.Frame.Up), 15, "precondition: a radial pull would lean");
        }

        [Test]
        public void BelowBesideAndHighAboveItIsRadial()
        {
            var setup = new Setup(21, 1);
            foreach (var point in new[] { setup.At(5, -.5f), setup.At(6 + DeckField.EdgeFade, BodyHeight), setup.At(5, DeckField.Ceiling + .1f) })
                Assert.Less(Vector3.Angle(point, setup.Field.Up(point)), .05f);
            Assert.AreEqual(Vector3.up, setup.Field.Up(Vector3.zero), "no direction at the centre, but a stable one");
        }

        [Test]
        public void StairsCarryTheirOwnPullUpToTheirTop()
        {
            var setup = new Setup(30, 0);
            setup.Modules.Add(ModuleKind.Stairs, new ModuleAddress(setup.Frame.Id, new Vector2Int(-1, 1), 0, 0));
            for (float t = 0; t <= 1; t += .1f)
            {
                Vector3 point = SurfaceGrid.PointOnPlane(setup.Frame, new Vector2(-1, 2 + 6 * t), 4 * t + BodyHeight);
                Assert.Less(Vector3.Angle(setup.Frame.Up, setup.Field.Up(point)), .1f, $"at {t}");
            }
        }

        [Test]
        public void TheUpNeverJumps()
        {
            var setup = new Setup(25, 1);
            // A second construction close by leans by 40° against the first; the ways lead over both rims and through the heights.
            setup.Deck(Quaternion.AngleAxis(40, setup.Frame.Tangent) * Vector3.right * 25, 0);
            setup.Deck(Quaternion.AngleAxis(-40, setup.Frame.Tangent) * Vector3.right * 25, 0);
            void Walk(Vector3 from, Vector3 to)
            {
                const float step = .1f;
                Vector3 last = setup.Field.Up(from);
                int steps = Mathf.CeilToInt(Vector3.Distance(from, to) / step);
                for (int i = 1; i <= steps; i++)
                {
                    Vector3 now = setup.Field.Up(Vector3.Lerp(from, to, i / (float)steps));
                    Assert.AreEqual(1, now.magnitude, 1e-4f);
                    Assert.Less(Vector3.Angle(last, now), 5, $"step {i} from {from} to {to}");
                    last = now;
                }
            }
            Walk(setup.At(-24, BodyHeight), setup.At(24, BodyHeight));
            Walk(setup.At(-24, 4), setup.At(24, 4));
            Walk(setup.At(5, -3), setup.At(5, 12));
            Walk(setup.At(8, -3), setup.At(8, 12));
        }

        [Test]
        public void ConstructionsOfOlderSavesInAGroundSitePullToo()
        {
            var setup = new Setup(61, 0);
            setup.Modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(28, 0), 0, 1));
            Assert.IsTrue(setup.Sites.TryGet(0, out var ground));
            Vector3 body = SurfaceGrid.PointOnPlane(ground, new Vector2(58, 2), 1 + BodyHeight);
            Assert.Greater(Vector3.Angle(body, ground.Up), 9, "precondition: it leans");
            Assert.Less(Vector3.Angle(ground.Up, setup.Field.Up(body)), .1f);
        }

        [Test]
        public void AskingAllocatesNothing()
        {
            var setup = new Setup(61, 2);
            Vector3 point = setup.At(3, BodyHeight);
            setup.Field.Up(point);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) setup.Field.Up(point);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
