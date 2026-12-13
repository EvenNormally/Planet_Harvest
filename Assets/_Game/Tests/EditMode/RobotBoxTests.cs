using System.IO;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Rules of the robot box (ENTSCHEIDUNGEN.md #237): link ids, place, saved id and box.</summary>
    public sealed class RobotBoxTests
    {
        [Test]
        public void LinkIdsOfAllClassesAreDistinctAndParseBack()
        {
            foreach (RobotClass kind in new[] { RobotClass.Precision, RobotClass.Giant, RobotClass.Sweeper })
                for (int id = 1; id < 40; id++)
                {
                    int link = RobotBox.LinkId(kind, id);
                    Assert.Greater(link, 0);
                    Assert.IsTrue(RobotBox.TryParse(link, out var parsedKind, out int parsedId));
                    Assert.AreEqual(kind, parsedKind);
                    Assert.AreEqual(id, parsedId);
                }
            Assert.AreNotEqual(RobotBox.LinkId(RobotClass.Precision, 1), RobotBox.LinkId(RobotClass.Giant, 1));
            Assert.AreEqual(0, RobotBox.LinkId(RobotClass.Giant, 0), "a robot without id has no box link");
            Assert.AreEqual(0, RobotBox.LinkId(RobotClass.Giant, -3));
            Assert.IsTrue(new BeamLinkRef(BeamDevice.RobotBox, RobotBox.LinkId(RobotClass.Sweeper, 7)).Valid);
        }

        [Test]
        public void NextIdIsAboveEveryIdInUse()
        {
            Assert.AreEqual(1, RobotBox.NextId(0));
            Assert.AreEqual(6, RobotBox.NextId(5));
            Assert.AreEqual(RobotBox.MaxRobotId, RobotBox.NextId(int.MaxValue));
        }

        [Test]
        public void TheBoxStandsBesideTheZoneButNotInIt()
        {
            Assert.AreEqual("box.inZone", RobotBox.PlaceProblem(0, true));
            Assert.IsNull(RobotBox.PlaceProblem(3, false));
            Assert.IsNull(RobotBox.PlaceProblem(RobotBox.MaxDistance, false));
            Assert.AreEqual("box.tooFar", RobotBox.PlaceProblem(RobotBox.MaxDistance + .1f, false));
            Assert.AreEqual("box.tooFar", RobotBox.PlaceProblem(float.PositiveInfinity, false));
            Assert.AreEqual("box.tooFar", RobotBox.PlaceProblem(float.NaN, false));
        }

        [Test]
        public void SavedIdAndBoxSurviveJsonAndOlderRobotsHaveNone()
        {
            var state = new RobotSnapshot { id = 12, box = new Vector3(3, 340, 8), hopper = new long[1] };
            var back = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(state));
            Assert.AreEqual(12, back.id);
            Assert.AreEqual(state.box, back.box);
            var old = JsonUtility.FromJson<RobotSnapshot>("{\"kind\":1}");
            Assert.AreEqual(0, old.id, "robots of saves before version 24 get their id on load");
            Assert.AreEqual(Vector3.zero, old.box);
        }

        [Test]
        public void TwoRobotsOfOneFleetMayNotShareAnId()
        {
            MiningRobot.ValidateIds(null);
            MiningRobot.ValidateIds(new[] { new RobotSnapshot { id = 0 }, new RobotSnapshot { id = 0 }, new RobotSnapshot { id = 2 } });
            Assert.Throws<InvalidDataException>(() =>
                MiningRobot.ValidateIds(new[] { new RobotSnapshot { id = 4 }, new RobotSnapshot { id = 4 } }));
        }
    }
}
