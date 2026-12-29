using System;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Characters;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Walking without sliding or floating: speed → blend point and playback factor (<see cref="GaitBlend"/>), the leg
    /// geometry on slopes (<see cref="LegSolver"/>) and the imported clips against their own ground speed.
    /// </summary>
    public class CharacterGaitTests
    {
        private static readonly GaitSet Set = GaitSet.Contract;

        // ------------------------------------------------------------------ blend

        [TestCase(0f, 0f, 1f)]
        [TestCase(1.5f, 1.5f, 1f)]
        [TestCase(4f, 4f, 1f)]
        [TestCase(7f, 7f, 1f)]
        [TestCase(-3f, -3f, 1f)]
        public void AtItsOwnSpeedEveryClipPlaysAloneAndUnchanged(float speed, float point, float pace)
        {
            var state = GaitBlend.Evaluate(speed, 0, Set);
            Assert.AreEqual(point, state.Forward, 1e-3f);
            Assert.AreEqual(0, state.Side, 1e-3f);
            Assert.AreEqual(pace, state.Pace, 1e-3f);
        }

        [Test]
        public void BetweenTwoClipsThePaceMatchesTheMixedCycle()
        {
            var state = GaitBlend.Evaluate(2.7f, 0, Set);
            Assert.AreEqual(2.7f, state.Forward, 1e-3f, "between Stroll and Walk");
            float t = Mathf.InverseLerp(Set.stroll.speed, Set.walk.speed, state.Forward);
            float stride = Mathf.Lerp(Set.stroll.Stride, Set.walk.Stride, t);
            float seconds = Mathf.Lerp(Set.stroll.seconds, Set.walk.seconds, t) / state.Pace;
            Assert.AreEqual(2.7f, stride / seconds, 1e-3f, "the feet cover exactly the real speed");
        }

        [Test]
        public void IdleOnlyMixesInBelowAWalk()
        {
            var creep = GaitBlend.Evaluate(.2f, 0, Set);
            Assert.That(creep.Forward, Is.InRange(.1f, Set.stroll.speed - .1f), "0.2 m/s still holds some idle");
            Assert.That(creep.Pace, Is.InRange(GaitBlend.MinPace, GaitBlend.MaxPace));
            foreach (float speed in new[] { GaitBlend.IdleBelow, .5f, 1, 1.4f })
                Assert.AreEqual(Set.stroll.speed, GaitBlend.Evaluate(speed, 0, Set).Forward, 1e-3f, speed + " m/s is a pure stroll, slowed down");
            Assert.AreEqual(1 / 1.5f, GaitBlend.Evaluate(1, 0, Set).Pace, 1e-3f);
        }

        [Test]
        public void PaceStaysInItsLimitsAndTheBlendNeverJumps()
        {
            for (float angle = 0; angle < 360; angle += 15)
            {
                var direction = new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
                var last = GaitBlend.Evaluate(0, 0, Set);
                for (float speed = .01f; speed < 11; speed += .01f)
                {
                    var state = GaitBlend.Evaluate(direction.y * speed, direction.x * speed, Set);
                    Assert.That(state.Pace, Is.InRange(GaitBlend.MinPace - 1e-4f, GaitBlend.MaxPace + 1e-4f), $"{speed} m/s at {angle}");
                    var step = new Vector2(state.Side - last.Side, state.Forward - last.Forward);
                    Assert.Less(step.magnitude, .25f, $"{speed} m/s at {angle}");
                    last = state;
                }
            }
        }

        [Test]
        public void SidewaysAndBackwardsUseTheirOwnClips()
        {
            var right = GaitBlend.Evaluate(0, 4, Set);
            Assert.AreEqual(Set.strafe.speed, right.Side, 1e-3f);
            Assert.AreEqual(4 / Set.strafe.speed, right.Pace, 1e-3f);
            Assert.AreEqual(-Set.strafe.speed, GaitBlend.Evaluate(0, -4, Set).Side, 1e-3f);
            var back = GaitBlend.Evaluate(-4, 0, Set);
            Assert.AreEqual(-Set.back.speed, back.Forward, 1e-3f);
            Assert.AreEqual(4 / Set.back.speed, back.Pace, 1e-3f);
        }

        [Test]
        public void SlopesAreWalkedAndJumpsAreRecognised()
        {
            float slope = 4 * Mathf.Sin(40 * Mathf.Deg2Rad), over = 4 * Mathf.Cos(40 * Mathf.Deg2Rad);
            Assert.IsFalse(GaitBlend.LooksAirborne(slope, over, 4), "walking up 40 degrees is no jump");
            Assert.IsFalse(GaitBlend.LooksAirborne(-slope, over, 4), "walking down is no fall");
            Assert.IsTrue(GaitBlend.LooksAirborne(5, 0, 0), "jump on the spot");
            Assert.IsTrue(GaitBlend.LooksAirborne(5, 7, 7), "jump at a sprint");
            Assert.IsTrue(GaitBlend.LooksAirborne(-9, 4, 4), "falling");
            Assert.IsFalse(GaitBlend.LooksAirborne(.5f, 0, 0));
        }

        // ------------------------------------------------------------------ legs

        [Test]
        public void TheLegReachesItsTargetWithTheSameBonesAndTheSameKnee()
        {
            // any frame: the figure stands on the side of the planet
            var pose = Quaternion.Euler(70, 25, 130);
            Vector3 At(float x, float y, float z) => pose * new Vector3(x, y, z) + new Vector3(3, -8, 5);
            Vector3 hip = At(.1f, .8f, 0), knee = At(.1f, .5f, .06f), ankle = At(.1f, .17f, 0), target = At(.12f, .3f, .1f);
            LegSolver.Solve(hip, knee, ankle, target, pose * Vector3.forward, out var newKnee, out var newAnkle);
            Assert.Less(Vector3.Distance(target, newAnkle), 1e-3f);
            Assert.AreEqual(Vector3.Distance(hip, knee), Vector3.Distance(hip, newKnee), 1e-3f);
            Assert.AreEqual(Vector3.Distance(knee, ankle), Vector3.Distance(newKnee, newAnkle), 1e-3f);
            Assert.Greater(Vector3.Dot(newKnee - (hip + newAnkle) * .5f, pose * Vector3.forward), .05f, "the knee bends forward");
        }

        [Test]
        public void AStraightLegBendsAheadAndAFarTargetIsNotOverstretched()
        {
            Vector3 hip = new Vector3(0, .8f, 0), knee = new Vector3(0, .5f, 0), ankle = new Vector3(0, .2f, 0);
            LegSolver.Solve(hip, knee, ankle, new Vector3(0, .35f, 0), Vector3.forward, out var newKnee, out var newAnkle);
            Assert.Greater(newKnee.z, .1f);
            Assert.AreEqual(.35f, newAnkle.y, 1e-3f);
            LegSolver.Solve(hip, knee, ankle, new Vector3(0, -1, 0), Vector3.forward, out newKnee, out newAnkle);
            Assert.LessOrEqual(Vector3.Distance(hip, newAnkle), .6001f);
            Assert.AreEqual(.3f, Vector3.Distance(hip, newKnee), 1e-3f);
        }

        [Test]
        public void OnlyAStandingFootIsPulledDown()
        {
            Assert.AreEqual(1, LegSolver.Stance(0));
            Assert.AreEqual(0, LegSolver.Stance(LegSolver.SwingLift));
            Assert.AreEqual(-.2f, LegSolver.AnkleOffset(-.2f, 1, .17f, 1), 1e-5f);
            Assert.AreEqual(0, LegSolver.AnkleOffset(-.2f, 1, .17f, 0), 1e-5f);
            Assert.AreEqual(.2f, LegSolver.AnkleOffset(.2f, 1, .17f, 0), 1e-5f, "a swinging foot clears rising ground");
            Assert.Greater(LegSolver.AnkleOffset(0, .8f, .17f, 1), 0, "a tilted sole keeps the ankle clear of the slope");
        }

        // ------------------------------------------------------------------ imported clips

        private const int Samples = 60;
        /// <summary>The ball of the foot counts as standing up to this lift (metres).</summary>
        private const float Contact = .012f;

        [Test]
        public void ClipsKeepTheStandingFootStillAndTheSoleAboveTheGround(
            [Values("Orange", "Blue", "Yellow", "Green", "Red")] string figure,
            [Values("Stroll", "Walk", "Run", "WalkBack", "StrafeLeft", "StrafeRight")] string clipName)
        {
            string path = $"Assets/_Game/Art/Models/Characters/CH_Player_{figure}.fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
            Assert.IsNotNull(clip, clipName + " is missing: export the characters and import them");
            Assert.IsTrue(clip.isLooping, "locomotion loops");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Characters/PF_PlayerCharacter_{figure}.prefab");
            var instance = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                var rig = instance.GetComponent<CharacterRig>();
                var gait = rig.Gait;
                var (own, direction) = clipName switch
                {
                    "Stroll" => (gait.stroll, Vector3.forward), "Walk" => (gait.walk, Vector3.forward), "Run" => (gait.run, Vector3.forward),
                    "WalkBack" => (gait.back, Vector3.back), "StrafeLeft" => (gait.strafe, Vector3.left), _ => (gait.strafe, Vector3.right)
                };
                if (clipName != "StrafeLeft") Assert.AreEqual(clip.length, own.seconds, .01f, "the prefab knows this clip (run Assets erzeugen)");
                var model = instance.GetComponentInChildren<Animator>().gameObject;
                var body = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.EndsWith("LOD0", StringComparison.Ordinal));
                foreach (string side in new[] { "_L", "_R" })
                {
                    int foot = Array.FindIndex(body.bones, b => b.name == "Foot" + side), toe = Array.FindIndex(body.bones, b => b.name == "Toe" + side);
                    // sole points fixed to their bone, taken from the bind pose
                    Vector3 Rest(int bone) => body.transform.TransformPoint(body.sharedMesh.bindposes[bone].inverse.GetColumn(3));
                    Vector3 Local(int bone, Vector3 point) => body.sharedMesh.bindposes[bone].MultiplyPoint3x4(body.transform.InverseTransformPoint(point));
                    Vector3 ankleRest = Rest(foot), ballRest = Rest(toe);
                    Vector3 heel = Local(foot, new Vector3(ankleRest.x, 0, ankleRest.z - .04f));
                    Vector3 tip = Local(toe, new Vector3(ballRest.x, 0, ballRest.z + .08f));
                    int standing = 0;
                    float worst = 0, deepest = 0;
                    Vector3 stood = Vector3.zero;
                    bool before = false;
                    for (int i = 0; i <= Samples; i++)
                    {
                        float time = clip.length * i / Samples;
                        clip.SampleAnimation(model, time);
                        Transform footBone = body.bones[foot], toeBone = body.bones[toe];
                        deepest = Mathf.Min(deepest, Mathf.Min(footBone.TransformPoint(heel).y, toeBone.TransformPoint(tip).y));
                        bool stands = toeBone.position.y - ballRest.y < Contact;
                        // over the ground the figure moves on while the foot moves back in the clip
                        Vector3 place = toeBone.position + direction * (own.speed * time);
                        place.y = 0;
                        if (stands)
                        {
                            standing++;
                            if (!before) stood = place;
                            worst = Mathf.Max(worst, Vector3.Distance(stood, place));
                        }
                        before = stands;
                    }
                    Assert.Greater(standing, Samples / 10, $"foot{side} touches the ground");
                    Assert.Less(worst, .06f, $"foot{side} slides {worst * 100:0.0} cm while it stands");
                    Assert.Greater(deepest, -.03f, $"sole{side} goes {-deepest * 100:0.0} cm into the ground");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }
    }
}
