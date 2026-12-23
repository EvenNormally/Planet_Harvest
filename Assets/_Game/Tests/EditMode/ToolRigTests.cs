using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Player;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public class ToolRigTests
    {
        private const float Frame = 1 / 60f;
        private static ToolRigSpec Twin => ToolRigs.For(GameModel.TwinRotorDrill);

        /// <summary>A test rig: a spinning head on the drive, a light pulsing per use, a ball that reloads, a scan mark.</summary>
        private static readonly ToolRigSpec Probe = new ToolRigSpec(new RigProfile(.4f, 1f, .3f, .1f, .5f, .4f, 1.2f),
            1, Vector3.zero, Vector3.zero, new[]
            {
                new RigChannel("Kopf", RigKind.Spin, RigSource.Drive, Vector3.forward, 90, 900),
                new RigChannel("Licht", RigKind.Glow, RigSource.Shot, Vector3.forward, 1, 4, .5f, 0, 1, 1),
                new RigChannel("Kugel", RigKind.Scale, RigSource.Charge, Vector3.one, 0, 1),
                new RigChannel("Marke", RigKind.Scale, RigSource.Mark, Vector3.one, 0, 1),
            });

        private static void Run(ToolRig rig, float seconds, float strikeEvery = 0)
        {
            float sinceStrike = 0;
            for (float t = 0; t < seconds; t += Frame)
            {
                if (strikeEvery > 0 && (sinceStrike += Frame) >= strikeEvery)
                {
                    rig.Strike();
                    sinceStrike = 0;
                }
                rig.Step(Frame);
            }
        }

        private static float SpinStep(float from, float to) => (to - from + 360f) % 360f;

        [Test]
        public void TwinRotorIsGeneratedFromItsManifest()
        {
            var spec = Twin;
            Assert.NotNull(spec, "ToolRigs.cs holds the twin rotor (gen_tool_rigs.py)");
            Assert.AreEqual(.74f, spec.HandScale, 1e-4f);
            Assert.AreEqual(-180f, spec.Channels[0].Idle, 1e-3f, "left head turns the other way");
            Assert.AreEqual(1080f, spec.Channels[1].Work, 1e-3f);
        }

        [Test]
        public void HeldToolTurnsSlowlyAndBreathes()
        {
            var rig = new ToolRig(Twin);
            float lowest = float.MaxValue, highest = float.MinValue;
            float last = rig.Value(1);
            for (int i = 0; i < 180; i++)
            {
                rig.Step(Frame);
                lowest = Mathf.Min(lowest, rig.Value(2));
                highest = Mathf.Max(highest, rig.Value(2));
                Assert.AreEqual(180f * Frame, SpinStep(last, rig.Value(1)), 1e-2f, "idle speed without a successful use");
                last = rig.Value(1);
            }
            Assert.IsFalse(rig.Working);
            Assert.AreEqual(0, rig.Drive);
            Assert.AreEqual(180f * 3 - 360f, rig.Value(1), 1f, "three seconds at 180 deg/s");
            Assert.AreEqual(360f - (180f * 3 - 360f), rig.Value(0), 1f, "the left head turns backwards");
            Assert.Greater(highest - lowest, .8f, "the charge light glimmers while held");
        }

        [Test]
        public void SuccessfulUsesSpinUpHoldAndSpinDown()
        {
            var rig = new ToolRig(Twin);
            rig.Strike();
            Run(rig, .2f, .13f);
            Assert.That(rig.Drive, Is.GreaterThan(0).And.LessThan(1), "spin-up takes a moment");
            Run(rig, 1f, .13f);
            Assert.AreEqual(1, rig.Drive, 1e-4f);
            float before = rig.Value(1);
            rig.Step(Frame);
            Assert.AreEqual(1080f * Frame, SpinStep(before, rig.Value(1)), 1e-2f, "work speed while the uses keep coming");
            Assert.AreEqual(3.2f, rig.Value(2), 1e-3f, "the light at full charge");
            Run(rig, Twin.Profile.Hold + .1f);
            Assert.IsFalse(rig.Working, "no uses: work mode ends");
            Assert.Less(rig.Drive, 1);
            Run(rig, Twin.Profile.SpinDown);
            Assert.AreEqual(0, rig.Drive);
        }

        [Test]
        public void SpeedChangesSmoothlyAndTheAngleNeverJumps()
        {
            var rig = new ToolRig(Twin);
            float lastAngle = rig.Value(1), lastStep = 180f * Frame;
            for (int i = 0; i < 240; i++)
            {
                if (i < 90 && i % 8 == 0) rig.Strike();
                rig.Step(Frame);
                float step = SpinStep(lastAngle, rig.Value(1));
                Assert.LessOrEqual(step, 1080f * Frame + 1e-3f, "at most one frame at work speed");
                Assert.GreaterOrEqual(step, 180f * Frame - 1e-3f, "never slower than idle, never backwards");
                Assert.LessOrEqual(Mathf.Abs(step - lastStep), 1.2f, "no speed jumps between frames");
                Assert.That(rig.Value(1), Is.GreaterThanOrEqualTo(0).And.LessThan(360));
                lastStep = step;
                lastAngle = rig.Value(1);
            }
        }

        [Test]
        public void SwitchingResetsToIdleWhileKeepingTurningPartsInPlace()
        {
            var rig = new ToolRig(Twin);
            rig.Strike();
            Run(rig, .5f, .13f);
            float angle = rig.Value(1);
            rig.Reset();
            Assert.AreEqual(0, rig.Drive);
            Assert.IsFalse(rig.Working);
            Assert.AreEqual(angle, rig.Value(1), "the heads do not snap back");
        }

        [Test]
        public void FrameRateDoesNotChangeTheMotion()
        {
            var fast = new ToolRig(Probe) { Recharge = 2 };
            var slow = new ToolRig(Probe) { Recharge = 2 };
            fast.Strike();
            slow.Strike();
            for (int i = 0; i < 150; i++) fast.Step(1 / 120f);
            for (int i = 0; i < 25; i++) slow.Step(1 / 20f);
            Assert.AreEqual(fast.Drive, slow.Drive, 1e-4f);
            for (int c = 0; c < Probe.Channels.Length; c++)
                Assert.AreEqual(fast.Value(c), slow.Value(c), c == 0 ? .5f : .02f, $"{Probe.Channels[c].Part} after 1.25 s at 120 and 20 fps");
        }

        [Test]
        public void SingleUseCyclesOnceAndReturnsToIdle()
        {
            var rig = new ToolRig(Probe);
            Assert.AreEqual(0, rig.Weight(RigSource.Shot));
            rig.Strike();
            Run(rig, Probe.Profile.ShotRise);
            Assert.AreEqual(1, rig.Weight(RigSource.Shot), .05f, "peak after the rise");
            Assert.AreEqual(4, rig.Value(1), .1f, "the light at its work level, the idle pulse gone");
            Run(rig, Probe.Profile.ShotFall + .05f);
            Assert.AreEqual(0, rig.Weight(RigSource.Shot), 1e-4f, "one cycle per use");
        }

        [Test]
        public void ChargeEmptiesOnUseAndRefillsOverTheCooldownEvenWhilePutAway()
        {
            var rig = new ToolRig(Probe) { Recharge = 8 };
            Assert.AreEqual(1, rig.Value(2), 1e-4f, "ready while never used");
            rig.Strike();
            rig.Step(Frame);
            Assert.That(rig.Value(2), Is.GreaterThan(.5f).And.LessThan(1), "the ball leaves the mount with the throw, not in one frame");
            Run(rig, Probe.Profile.ShotRise);
            Assert.Less(rig.Value(2), .01f, "gone when the shot is out");
            Run(rig, 3);
            Assert.That(rig.Value(2), Is.GreaterThan(.1f).And.LessThan(.9f), "reloading");
            rig.Reset(10);
            Assert.AreEqual(1, rig.Value(2), 1e-4f, "the cooldown ran out while the tool was put away");
        }

        [Test]
        public void ScanMarkShowsOnlyAfterAFind()
        {
            var rig = new ToolRig(Probe);
            rig.Strike();
            Run(rig, 1);
            Assert.AreEqual(0, rig.Value(3), 1e-4f, "no find, no mark");
            rig.Mark();
            Run(rig, Probe.Profile.MarkRise);
            Assert.AreEqual(1, rig.Value(3), .05f);
            Run(rig, Probe.Profile.MarkFall + .1f);
            Assert.AreEqual(0, rig.Value(3), 1e-4f);
        }

        /// <summary>Exact number of frames (Run counts seconds and may take one more).</summary>
        private static void Frames(ToolRig rig, int count)
        {
            for (int i = 0; i < count; i++) rig.Step(Frame);
        }

        [Test]
        public void HeldPreparationClimbsAndFallsWithTheMarkTimes()
        {
            var rig = new ToolRig(Probe);
            rig.Aim(true);
            Assert.AreEqual(0, rig.Weight(RigSource.Mark), "nothing jumps when it begins");
            Frames(rig, 12);
            Assert.AreEqual(.5f, rig.Weight(RigSource.Mark), .01f, "half way after 0.2 of 0.4 s");
            Frames(rig, 13);
            Assert.AreEqual(1, rig.Weight(RigSource.Mark), 1e-4f);
            Frames(rig, 120);
            Assert.AreEqual(1, rig.Value(3), 1e-4f, "stays up for as long as it is held");
            rig.Aim(false);
            Frames(rig, 36);
            Assert.AreEqual(.5f, rig.Weight(RigSource.Mark), .01f, "half way down after 0.6 of 1.2 s");
            Frames(rig, 37);
            Assert.AreEqual(0, rig.Weight(RigSource.Mark), 1e-4f);
            rig.Aim(true);
            Frames(rig, 30);
            rig.Reset();
            Frames(rig, 2);
            Assert.AreEqual(0, rig.Weight(RigSource.Mark), "put away: relaxed, and nobody holds it any more");
        }

        [TestCase(GameModel.AlienGravityGrapple)]
        [TestCase(GameModel.AlienPhaseSplitter)]
        [TestCase(GameModel.AlienResonanceFork)]
        [TestCase(GameModel.AlienPlasmaLash)]
        public void ArmedPartsPassIntoTheHitPoseWithoutAJump(GameModel model)
        {
            var spec = ToolRigs.For(model);
            Assert.AreEqual(spec.Profile.ShotRise, spec.Profile.MarkFall, 1e-4f, "the profile's contract");
            var rig = new ToolRig(spec) { Recharge = 1 };
            rig.Aim(true);
            Run(rig, spec.Profile.MarkRise + .1f);
            rig.Aim(false);
            rig.Strike();
            for (float t = Frame; t < spec.Profile.ShotRise; t += Frame)
            {
                rig.Step(Frame);
                Assert.AreEqual(1, rig.Weight(RigSource.Mark) + rig.Weight(RigSource.Shot), .01f, "one full pose at " + t);
            }
            // Armed again at once, while the shot still falls back: never more than one full pose.
            rig.Aim(true);
            for (int i = 0; i < 120; i++)
            {
                rig.Step(Frame);
                Assert.LessOrEqual(rig.Weight(RigSource.Mark) + rig.Weight(RigSource.Shot), 1.001f);
            }
            Assert.AreEqual(1, rig.Weight(RigSource.Mark), 1e-3f);
        }

        [Test]
        public void ChargeFallsSmoothlyWhileTheShotRises()
        {
            var rig = new ToolRig(Probe) { Recharge = 8 };
            rig.Strike();
            Assert.AreEqual(1, rig.Weight(RigSource.Charge), 1e-4f, "nothing jumps in the frame of the use");
            float last = 1;
            const float step = 1 / 240f;
            for (float t = step; t < Probe.Profile.ShotRise; t += step)
            {
                rig.Step(step);
                float now = rig.Weight(RigSource.Charge);
                Assert.LessOrEqual(now, last + 1e-5f);
                Assert.Less(last - now, .1f, "no jump at " + t);
                last = now;
            }
            rig.Step(step);
            Assert.Less(rig.Weight(RigSource.Charge), .01f);
            Run(rig, 8);
            Assert.AreEqual(1, rig.Weight(RigSource.Charge), 1e-3f, "full after the recharge");
        }

        [Test]
        public void TheChargeFollowsTheRealRecharge()
        {
            var rig = new ToolRig(Probe) { Recharge = 8 };
            rig.Strike(0);
            Frames(rig, 6);
            Assert.AreEqual(1, rig.Weight(RigSource.Charge), 1e-4f, "a use that costs no charge");
            Assert.AreEqual(0, rig.ReadyIn);
            rig.Strike(8);
            Run(rig, 4);
            Assert.AreEqual(4, rig.ReadyIn, .05f);
            float before = rig.Weight(RigSource.Charge);
            rig.Strike(rig.ReadyIn);
            Assert.AreEqual(before, rig.Weight(RigSource.Charge), 1e-3f, "the detonator does not start the recharge again");
            Frames(rig, 1);
            Assert.AreEqual(before, rig.Weight(RigSource.Charge), .02f);
        }

        [Test]
        public void ASweepHoldsTheHitPoseUntilTheCutIsOver()
        {
            var rig = new ToolRig(Probe) { Recharge = 1, Sustain = 1 };
            rig.Strike();
            Run(rig, Probe.Profile.ShotRise + .02f);
            for (int i = 0; i < 50; i++)
            {
                Assert.AreEqual(1, rig.Weight(RigSource.Shot), 1e-4f, "out for the whole cut");
                Assert.IsTrue(rig.Working);
                rig.Step(Frame);
            }
            Run(rig, .15f + Probe.Profile.ShotFall * .5f);
            Assert.That(rig.Weight(RigSource.Shot), Is.GreaterThan(.1f).And.LessThan(.9f), "rolls up afterwards");
            Run(rig, Probe.Profile.ShotFall);
            Assert.AreEqual(0, rig.Weight(RigSource.Shot), 1e-4f);
            Assert.IsFalse(rig.Working);
        }

        [Test]
        public void WorkLastsAsLongAsTheSwarmIsOut()
        {
            var rig = new ToolRig(Probe);
            rig.Strike();
            rig.Busy = true;
            Run(rig, 5);
            Assert.IsTrue(rig.Working, "far beyond the profile's hold");
            Assert.AreEqual(1, rig.Drive, 1e-4f);
            rig.Busy = false;
            Assert.IsFalse(rig.Working);
            Run(rig, Probe.Profile.SpinDown + .1f);
            Assert.AreEqual(0, rig.Drive);

            // Over sooner than the profile's hold: work ends then, but not before the shot is over.
            var hive = ToolRigs.For(GameModel.AlienNaniteHive);
            float shot = hive.Profile.ShotRise + hive.Profile.ShotFall;
            Assert.Greater(hive.Profile.Hold, shot + .5f);
            rig = new ToolRig(hive) { Recharge = 45 };
            rig.Strike();
            rig.Busy = true;
            Run(rig, .5f);
            rig.Busy = false;
            Assert.IsTrue(rig.Working, "the shot still runs");
            Run(rig, shot);
            Assert.IsFalse(rig.Working);
        }

        [Test]
        public void TravellingRingsStartAtTheirOriginWithEveryUse()
        {
            var spec = new ToolRigSpec(Probe.Profile, 1, Vector3.zero, Vector3.zero, new[]
            {
                new RigChannel("Welle", RigKind.Slide, RigSource.Charge, Vector3.forward, 0, 1),
                new RigChannel("Welle", RigKind.Scale, RigSource.Shot, Vector3.one, 0, 24),
                new RigChannel("Perle", RigKind.Scale, RigSource.Charge, Vector3.one, 0, 1),
            });
            var rig = new ToolRig(spec) { Recharge = 1 };
            rig.Strike();
            rig.Step(Frame);
            Assert.Less(rig.Value(0), .01f, "the ring leaves from its origin");
            Assert.Greater(rig.Value(2), .5f, "the pearl empties smoothly");
            Run(rig, .3f);
            rig.Strike(0);
            rig.Step(Frame);
            Assert.Less(rig.Value(0), .01f, "again with the next use");
            Assert.Less(rig.Value(1), 3, "and small");
        }

        [Test]
        public void RigsTakeTheirTimesFromTheBoughtStage()
        {
            var probe = Probe;
            Assert.AreEqual(45, FieldEquipment.CreateRig(MiningTool.NaniteSwarm, probe).Recharge);
            Assert.AreEqual(30, FieldEquipment.CreateRig(MiningTool.NaniteSwarm, probe, 4).Recharge);
            Assert.AreEqual(6, FieldEquipment.CreateRig(MiningTool.SingularityLauncher, probe, 3).Recharge);
            Assert.AreEqual(1, FieldEquipment.CreateRig(MiningTool.PlasmaLash, probe).Sustain, "the sweep holds its hit pose");
            Assert.AreEqual(0, FieldEquipment.CreateRig(MiningTool.ResonanceFork, probe).Sustain);
        }

        [Test]
        public void SteppingWithEveryInputAllocatesNothing()
        {
            var rig = new ToolRig(ToolRigs.For(GameModel.AlienPhaseSplitter)) { Recharge = 1.6f };
            rig.Aim(true);
            rig.Strike();
            rig.Step(Frame);
            var probe = AllocationProbe.Begin();
            for (int i = 0; i < 100; i++)
            {
                rig.Aim(i % 20 < 10);
                rig.Busy = i % 40 < 20;
                if (i % 30 == 0) rig.Strike(1);
                rig.Step(Frame);
            }
            int allocated = AllocationProbe.End(probe);
            Assert.AreEqual(0, allocated);
        }

        /// <summary>Drawn at scale 1 in the model: only the idle pose hides them (icons, a tool nobody has used yet).</summary>
        [TestCase(GameModel.AlienResonanceFork, "Welle_1,Welle_2,Welle_3")]
        [TestCase(GameModel.AlienPlasmaLash, "Bannring_1,Bannring_2,Bannring_3")]
        [TestCase(GameModel.AlienGravityGrapple, "Fangwirbel")]
        [TestCase(GameModel.AlienPhaseSplitter, "Tunnelfeld,Schnittsichel")]
        [TestCase(GameModel.AlienNaniteHive, "Schwarm_A,Schwarm_B")]
        [TestCase(GameModel.AlienSingularityLauncher, "Stoss,Einfall")]
        public void TheIdlePoseHidesTheEffectParts(GameModel model, string parts)
        {
            var spec = ToolRigs.For(model);
            var rig = new ToolRig(spec);
            foreach (string part in parts.Split(','))
            {
                bool hidden = false;
                for (int c = 0; c < spec.Channels.Length; c++)
                    if (spec.Channels[c].Part == part && spec.Channels[c].Kind == RigKind.Scale) hidden |= rig.Value(c) <= 1e-4f;
                Assert.IsTrue(hidden, $"{model}/{part}");
            }
        }

        [Test]
        public void EveryRigChannelFindsItsPartInTheModel()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            Assert.NotNull(library);
            int checkedRigs = 0;
            foreach (GameModel model in System.Enum.GetValues(typeof(GameModel)))
            {
                var spec = ToolRigs.For(model);
                if (spec == null) continue;
                var prefab = library.Prefab(model);
                Assert.NotNull(prefab, model.ToString());
                foreach (var channel in spec.Channels)
                    Assert.NotNull(ModelLibrary.Find(prefab.transform, channel.Part), $"{model}/{channel.Part}");
                checkedRigs++;
            }
            Assert.Greater(checkedRigs, 0);
        }

        /// <summary>The contract of Tools/Blender/werkzeuge/KIT_READY.md, checked on what Unity really imported.</summary>
        [TestCase(GameModel.AlienResonanceFork)]
        [TestCase(GameModel.AlienPlasmaLash)]
        [TestCase(GameModel.AlienGravityGrapple)]
        [TestCase(GameModel.AlienPhaseSplitter)]
        [TestCase(GameModel.AlienNaniteHive)]
        [TestCase(GameModel.AlienSingularityLauncher)]
        public void AlienToolHasThreeLevelsFewSlotsAndAllRigParts(GameModel model)
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            var prefab = library.Prefab(model);
            Assert.NotNull(prefab, model.ToString());
            var group = prefab.GetComponent<LODGroup>();
            Assert.NotNull(group, "LODGroup");
            var lods = group.GetLODs();
            Assert.AreEqual(3, lods.Length);
            int[] budget = { 35000, 8000, 2000 };
            var slots = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < lods.Length; i++)
            {
                long triangles = 0;
                foreach (var renderer in lods[i].renderers)
                {
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    for (int s = 0; s < mesh.subMeshCount; s++) triangles += (long)mesh.GetIndexCount(s) / 3;
                    foreach (var material in renderer.sharedMaterials) if (material) slots.Add(material.name);
                }
                Assert.That(triangles, Is.GreaterThan(0).And.LessThanOrEqualTo(budget[i]), $"triangles of LOD{i}");
            }
            Assert.LessOrEqual(slots.Count, 4, "material slots: " + string.Join(", ", slots));
            var spec = ToolRigs.For(model);
            Assert.NotNull(spec, "rig");
            foreach (var channel in spec.Channels)
            {
                var part = ModelLibrary.Find(prefab.transform, channel.Part);
                Assert.NotNull(part, channel.Part);
                Assert.That((part.localScale - Vector3.one).magnitude, Is.LessThan(1e-3f), $"{channel.Part} rests at scale 1");
            }
        }
    }
}
