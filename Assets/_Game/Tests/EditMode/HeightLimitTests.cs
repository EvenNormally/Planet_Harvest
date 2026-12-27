using NUnit.Framework;
using PlanetHarvest.Buildings;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Height limit of everything built: top radius, oriented box corners, tolerance.</summary>
    public class HeightLimitTests
    {
        private static readonly Vector3 Min = new Vector3(-1, 0, -1), Max = new Vector3(1, 2, 1);

        [Test]
        public void TheMuzzleLimitsThePlainsAndTheGroundTheMountains()
        {
            Assert.AreEqual(403f, HeightLimit.TopRadiusAt(403, 350), 1e-4f, "low ground: the muzzle");
            Assert.AreEqual(406f + HeightLimit.GroundRoom, HeightLimit.TopRadiusAt(403, 406), 1e-4f, "a peak above the muzzle");
            Assert.AreEqual(395f + HeightLimit.GroundRoom, HeightLimit.TopRadiusAt(403, 395), 1e-4f, "just below the muzzle");
            Assert.AreEqual(0f, HeightLimit.TopRadiusAt(0, 406), "unknown muzzle: no limit");
        }

        [Test]
        public void TheHighestCornerOfARotatedBoxCounts()
        {
            Vector3 centre = new Vector3(0, 10, 0);
            Assert.AreEqual(Mathf.Sqrt(1 + 144 + 1), HeightLimit.HighestRadius(centre, Quaternion.identity, Min, Max), 1e-4f);
            // A quarter turn around z: local (x, y) → (−y, x); the top corner moves sideways and down.
            Assert.AreEqual(Mathf.Sqrt(4 + 121 + 1), HeightLimit.HighestRadius(centre, Quaternion.Euler(0, 0, 90), Min, Max), 1e-4f);
            // Upside down: the box hangs below its origin.
            Assert.AreEqual(Mathf.Sqrt(1 + 100 + 1), HeightLimit.HighestRadius(centre, Quaternion.Euler(180, 0, 0), Min, Max), 1e-4f);
            // A turn around the radial axis keeps the height, the corners stay as far out.
            Assert.AreEqual(Mathf.Sqrt(1 + 144 + 1), HeightLimit.HighestRadius(centre, Quaternion.Euler(0, 90, 0), Min, Max), 1e-4f);
            // Off the pole: the distance from the planet centre counts, not world y.
            Vector3 side = new Vector3(10, 0, 0);
            Quaternion lying = Quaternion.FromToRotation(Vector3.up, Vector3.right);
            Assert.AreEqual(Mathf.Sqrt(144 + 1 + 1), HeightLimit.HighestRadius(side, lying, Min, Max), 1e-4f);
        }

        [Test]
        public void ExceedsToleratesOneCentimetre()
        {
            Assert.IsFalse(HeightLimit.Exceeds(100.005f, 100, out float over));
            Assert.AreEqual(0f, over);
            Assert.IsFalse(HeightLimit.Exceeds(99, 100, out over));
            Assert.AreEqual(0f, over);
            Assert.IsTrue(HeightLimit.Exceeds(100.05f, 100, out over));
            Assert.AreEqual(.05f, over, 1e-4f);
            Assert.IsTrue(HeightLimit.Exceeds(103, 100, out over));
            Assert.AreEqual(3f, over, 1e-4f);
        }

        [Test]
        public void ATiltedBoxIsRefusedByItsHighestCornerOnly()
        {
            // A 1 m wide, 4 m tall box at the pole, tilted 30° about z: the raised corner, not the centre line, decides.
            Vector3 centre = new Vector3(0, 100, 0);
            var min = new Vector3(-.5f, 0, -.5f);
            var max = new Vector3(.5f, 4, .5f);
            Quaternion tilt = Quaternion.Euler(0, 0, 30);
            float corner = HeightLimit.HighestRadius(centre, tilt, min, max);
            float axisTop = (centre + tilt * new Vector3(0, 4, 0)).magnitude;
            Assert.Greater(corner, axisTop + .1f);
            float limit = (corner + axisTop) * .5f;
            Assert.AreEqual("place.tooHigh", Construction.ModuleRules.TooHigh(centre, tilt, min, max, limit, out object over));
            Assert.AreEqual(Mathf.Max(.1f, Mathf.Round((corner - limit) * 10) / 10), (float)over, 1e-5f);
            Assert.IsNull(Construction.ModuleRules.TooHigh(centre, tilt, min, max, corner + .005f, out _), "within the tolerance");
        }
    }
}
