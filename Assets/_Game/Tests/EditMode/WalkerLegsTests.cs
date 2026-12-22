using NUnit.Framework;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Legs of the crystal crab (ENTSCHEIDUNGEN.md #324): standing claws stay on the ground whatever the body does.</summary>
    public class WalkerLegsTests
    {
        private const float Stroke = .55f, Lift = .5f, Arm = 3;
        private GameObject world;
        private Transform model, body;
        private WalkerLegs legs;
        private readonly Transform[] claws = new Transform[4];

        [SetUp]
        public void Build()
        {
            world = new GameObject("Welt");
            model = Child(world.transform, "Modell", Vector3.zero);
            body = Child(model, "Rumpf", new Vector3(0, 2, 0));
            for (int i = 0; i < 4; i++)
            {
                float s = i % 2 == 0 ? -1 : 1, z = i < 2 ? -1 : 1;
                var hip = Child(body, "Bein" + i, new Vector3(2 * s, 1.8f, z));
                var knee = Child(hip, "Knie" + i, new Vector3(3 * s, 2.8f, z * 1.3f));
                var foot = Child(knee, "Fuss" + i, new Vector3(3.9f * s, .9f, z * 1.57f));
                claws[i] = Child(foot, "Krallenpunkt" + i, new Vector3(4.1f * s, 0, z * 1.63f));
            }
            legs = WalkerLegs.Create(model, Stroke, Lift, Arm);
            Assert.AreEqual(4, legs.Count);
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(world);

        private static Transform Child(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = at;
            return t;
        }

        [TestCase(1, 0, 0)]
        [TestCase(-1, 0, 0)]
        [TestCase(0, 1, 0)]
        [TestCase(0, 0, 1)]
        [TestCase(.5f, -.3f, .2f)]
        public void StandingClawsDoNotSlide(float walk, float shuffle, float pivot)
        {
            const float step = .02f;
            legs.Step(0, walk, shuffle, pivot, 1);
            var last = new Vector3[4];
            for (int i = 0; i < 4; i++) last[i] = claws[i].position;
            int standing = 0, lifted = 0;
            for (int n = 0; n < 200; n++)
            {
                model.position += model.TransformDirection(new Vector3(shuffle, 0, walk)) * step;
                model.Rotate(0, pivot * step / Arm * Mathf.Rad2Deg, 0);
                legs.Step(step, walk, shuffle, pivot, 1);
                for (int i = 0; i < 4; i++)
                {
                    var now = claws[i].position;
                    if (now.y < .002f && last[i].y < .002f)
                    {
                        standing++;
                        Assert.Less((now - last[i]).magnitude, step * .3f, "claw " + i + " at step " + n);
                    }
                    if (now.y > Lift * .8f) lifted++;
                    Assert.Greater(now.y, -.002f, "never below the ground");
                    last[i] = now;
                }
            }
            Assert.Greater(standing, 300, "half of the legs stand");
            Assert.Greater(lifted, 60, "the others lift");
        }

        [Test]
        public void TheClawsStayWhileTheBodyCrouchesAndLeans()
        {
            var home = new Vector3[4];
            for (int i = 0; i < 4; i++) home[i] = claws[i].position;
            body.localPosition += new Vector3(0, -.45f, .1f);
            body.localRotation = Quaternion.Euler(3, 0, 4);
            legs.Step(0, 0, 0, 0, 0);
            for (int i = 0; i < 4; i++) Assert.Less(Vector3.Distance(home[i], claws[i].position), .01f, "claw " + i);
        }
    }
}
