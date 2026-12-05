using System;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Compass strip maths (<see cref="CompassMath"/>) and the marked survey target (<see cref="SurveyTargets"/>).</summary>
    public class CompassMathTests
    {
        private const float HalfWidth = 220, Margin = 12;
        /// <summary>Tolerances: Vector3.Angle works with acos in float (about 0.02° near 0°).</summary>
        private const float Degrees = .05f, Strip = .2f;
        private static readonly Vector3 Up = Vector3.up, North = Vector3.forward;

        /// <summary>The HUD's formula (EarthHud.UpdateCompass), written out once more for comparison.</summary>
        private static float HudOffset(Vector3 up, Vector3 axis, Vector3 facing, float markAngle)
        {
            Vector3 north = Vector3.ProjectOnPlane(axis, up);
            float heading = Vector3.SignedAngle(north, Vector3.ProjectOnPlane(facing, up), up);
            return Mathf.DeltaAngle(heading, markAngle) / 90f * HalfWidth;
        }

        [Test]
        public void ATargetStraightAheadSitsInTheMiddle()
        {
            Vector3 from = new Vector3(3, 0, -2);
            float heading = CompassMath.Heading(Up, North, North);
            float bearing = CompassMath.Bearing(Up, North, from, from + new Vector3(0, -4, 25));
            Assert.AreEqual(0, heading, Degrees);
            Assert.AreEqual(0, bearing, Degrees);
            Assert.AreEqual(0, CompassMath.Offset(heading, bearing, HalfWidth, Margin, out bool clamped), Strip);
            Assert.IsFalse(clamped);
        }

        [Test]
        public void FortyFiveDegreesRightIsHalfTheHalfWidth()
        {
            Vector3 east = new Vector3(Mathf.Sin(45 * Mathf.Deg2Rad), 0, Mathf.Cos(45 * Mathf.Deg2Rad)) * 10;
            float heading = CompassMath.Heading(Up, North, North);
            float bearing = CompassMath.Bearing(Up, North, Vector3.zero, east);
            Assert.AreEqual(45, bearing, Degrees, "clockwise seen from above: east is +90");
            Assert.AreEqual(HalfWidth / 2, CompassMath.Offset(heading, bearing, HalfWidth, Margin, out bool clamped), Strip);
            Assert.IsFalse(clamped);
            Vector3 west = new Vector3(-east.x, 0, east.z);
            Assert.AreEqual(-HalfWidth / 2, CompassMath.Offset(heading, CompassMath.Bearing(Up, North, Vector3.zero, west), HalfWidth,
                Margin, out _), Strip);
            // Facing east, a target to the north lies 90° left.
            float facingEast = CompassMath.Heading(Up, North, Vector3.right);
            Assert.AreEqual(90, facingEast, Degrees);
            Assert.AreEqual(-HalfWidth + Margin, CompassMath.Offset(facingEast, 0, HalfWidth, Margin, out clamped), 1e-3f);
            Assert.IsTrue(clamped, "exactly at the strip end lies beyond the margin");
        }

        [Test]
        public void TheMappingEqualsTheHud()
        {
            // An arbitrary spot on a tilted planet: up, the planet axis and a facing in world space.
            Vector3 up = new Vector3(.3f, .8f, -.52f).normalized;
            Vector3 axis = new Vector3(.1f, .95f, .3f).normalized;
            Vector3 facing = Vector3.ProjectOnPlane(new Vector3(-.7f, .2f, .4f), up).normalized;
            Vector3 north = CompassMath.North(up, axis, Vector3.forward);
            float heading = CompassMath.Heading(up, north, facing);
            for (int mark = 0; mark < 8; mark++)
            {
                float expected = HudOffset(up, axis, facing, mark * 45f);
                float offset = CompassMath.Offset(heading, mark * 45f, HalfWidth, Margin, out bool clamped);
                if (Mathf.Abs(expected) <= HalfWidth - Margin - 1) Assert.AreEqual(expected, offset, Strip, $"mark {mark}");
                else if (Mathf.Abs(expected) > HalfWidth - Margin + 1) Assert.IsTrue(clamped, $"mark {mark}");
            }
            // At the pole the HUD falls back to the planet forward.
            Assert.AreEqual(Vector3.ProjectOnPlane(Vector3.forward, Vector3.up), CompassMath.North(Vector3.up, Vector3.up, Vector3.forward));
        }

        [Test]
        public void ATargetBehindIsClampedOnTheShorterSide()
        {
            float right = CompassMath.Offset(0, 170, HalfWidth, Margin, out bool clamped);
            Assert.IsTrue(clamped);
            Assert.AreEqual(HalfWidth - Margin, right, 1e-4f);
            float left = CompassMath.Offset(0, -170, HalfWidth, Margin, out clamped);
            Assert.IsTrue(clamped);
            Assert.AreEqual(-(HalfWidth - Margin), left, 1e-4f);
            Assert.AreEqual(-(HalfWidth - Margin), CompassMath.Offset(170, 0, HalfWidth, Margin, out _), 1e-4f,
                "turned right past it: the shorter way is left");
            Assert.AreEqual(HalfWidth - Margin, CompassMath.Offset(0, 180, HalfWidth, Margin, out clamped), 1e-4f, "exactly behind: right");
            Assert.IsTrue(clamped);
            Assert.AreEqual(0, CompassMath.Offset(float.NaN, 10, HalfWidth, Margin, out clamped));
            Assert.IsFalse(clamped);
        }

        [Test]
        public void ATargetStraightBelowGivesNoNaN()
        {
            Vector3 from = new Vector3(0, 340, 0);
            Vector3 below = new Vector3(0, 320, 0);
            Assert.IsFalse(CompassMath.TryBearing(Up, North, from, below, out float bearing));
            Assert.AreEqual(0, bearing);
            float safe = CompassMath.Bearing(Up, North, from, below);
            Assert.IsFalse(float.IsNaN(safe));
            Assert.IsFalse(float.IsNaN(CompassMath.Offset(CompassMath.Heading(Up, North, North), safe, HalfWidth, Margin, out _)));
            Assert.AreEqual(0, CompassMath.Bearing(Up, North, from, from), "same point");
            Assert.IsFalse(CompassMath.TryHeading(Up, North, Vector3.down, out float heading), "looking straight down");
            Assert.AreEqual(0, heading);
            Assert.AreEqual(0, CompassMath.Heading(Up, Vector3.zero, North), "no north");
            Assert.AreEqual(20, CompassMath.Depth(Vector3.zero, from, below), 1e-3f);
            Assert.AreEqual(-5, CompassMath.Depth(Vector3.zero, from, new Vector3(0, 345, 0)), 1e-3f, "above the surface");
        }

        // ------------------------------------------------------------------ survey target

        [Test]
        public void AMinedTargetMovesToTheNextCellOfItsDepositKeepingItsId()
        {
            var a = new Vector3Int(4, 300, 2);
            var b = new Vector3Int(5, 300, 2);
            var cells = new System.Collections.Generic.HashSet<Vector3Int> { a, b };
            Func<Vector3Int, MaterialId> materialAt = cell => cells.Contains(cell) ? MaterialId.IronOre : MaterialId.Stone;
            DepositStep next = (MaterialId material, Vector3Int mined, out Vector3Int cell) =>
            {
                foreach (var c in cells)
                {
                    cell = c;
                    return true;
                }
                cell = default;
                return false;
            };

            var targets = new SurveyTargets();
            Assert.IsFalse(targets.Current.Valid);
            var marked = targets.Set(MaterialId.IronOre, a);
            Assert.IsTrue(marked.Valid);
            Assert.Greater(marked.Id, 0);
            int revision = targets.Revision;

            Assert.IsFalse(targets.OnCellMined(new Vector3Int(9, 9, 9), materialAt, next), "another cell");
            Assert.IsFalse(targets.OnCellMined(a, materialAt, next), "still ore there");
            Assert.AreEqual(revision, targets.Revision);

            cells.Remove(a);
            Assert.IsTrue(targets.OnCellMined(a, materialAt, next));
            Assert.IsTrue(targets.Current.Valid);
            Assert.AreEqual(marked.Id, targets.Current.Id, "same target, the marker does not blink");
            Assert.AreEqual(b, targets.Current.Cell);
            Assert.AreEqual(MaterialId.IronOre, targets.Current.Material);
            Assert.Greater(targets.Revision, revision);

            cells.Remove(b);
            Assert.IsTrue(targets.OnCellMined(b, materialAt, next));
            Assert.IsFalse(targets.Current.Valid, "the deposit is exhausted");
            Assert.IsFalse(targets.OnCellMined(b, materialAt, next), "nothing left to change");

            var again = targets.Set(MaterialId.IronOre, a);
            Assert.Greater(again.Id, marked.Id, "ids rise");
        }

        [Test]
        public void TheTupleShapeFollowsTheDepositToo()
        {
            var a = new Vector3Int(0, 10, 0);
            var b = new Vector3Int(0, 9, 0);
            var targets = new SurveyTargets();
            int id = targets.Set(MaterialId.CopperOre, a).Id;
            Func<Vector3Int, MaterialId> onlyB = cell => cell == b ? MaterialId.CopperOre : MaterialId.None;
            Assert.IsTrue(targets.OnCellMined(a, onlyB, (material, mined) => (true, b)));
            Assert.AreEqual(id, targets.Current.Id);
            Assert.AreEqual(b, targets.Current.Cell);
            // A step that names a cell without the material clears instead of pointing at stone.
            Func<Vector3Int, MaterialId> none = cell => MaterialId.None;
            Assert.IsTrue(targets.OnCellMined(b, none, (material, mined) => (true, a)));
            Assert.IsFalse(targets.Current.Valid);

            targets.Set(MaterialId.CopperOre, a);
            int revision = targets.Revision;
            targets.Clear();
            Assert.IsFalse(targets.Current.Valid);
            Assert.AreEqual(revision + 1, targets.Revision);
            targets.Clear();
            Assert.AreEqual(revision + 1, targets.Revision, "clearing nothing changes nothing");
            Assert.IsFalse(targets.Set(MaterialId.None, a).Valid);
        }
    }
}
