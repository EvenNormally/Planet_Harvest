using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The pure rules of the machine sounds: loops, levels and pitches, calls, and what is new, changed or gone.</summary>
    public sealed class MachineToneTests
    {
        [Test]
        public void EveryBuildingButHangarAndDroneStationsHasALoop()
        {
            foreach (BuildingKind kind in Enum.GetValues(typeof(BuildingKind)))
            {
                // furniture is no machine (#545): what it sounds like comes from whoever uses it
                bool silent = kind == BuildingKind.None || kind == BuildingKind.Hangar || kind == BuildingKind.DroneSender ||
                              kind == BuildingKind.DroneReceiver || kind == BuildingKind.CollectorStation || Fun.Furnishings.Is(kind);
                Assert.AreEqual(silent, MachineTone.LoopOf(kind) == SoundId.None, kind.ToString());
                Assert.AreEqual(PumpRules.IsPump(kind), MachineTone.IsPumpLoop(MachineTone.LoopOf(kind)), kind + " counts as a pump");
            }
        }

        [Test]
        public void StoresShareALoopAtPitchesOfTheirOwn()
        {
            var pitches = new HashSet<float>();
            foreach (var kind in new[] { BuildingKind.Buffer, BuildingKind.GreatStore, BuildingKind.Merger, BuildingKind.Sorter })
            {
                Assert.AreEqual(SoundId.StoreFlowLoop, MachineTone.LoopOf(kind));
                float pitch = MachineTone.Pitch(kind, 1);
                Assert.That(pitch, Is.InRange(.7f, 1.4f), kind.ToString());
                Assert.IsTrue(pitches.Add(pitch), kind + " has a pitch of its own");
            }
        }

        [Test]
        public void AMachineComesUpAndRunsDownInItsTime()
        {
            float run = 0;
            for (int i = 0; i < 6; i++) run = MachineTone.Run(run, 1, MachineTone.SpinUp / 12);
            Assert.AreEqual(.5f, run, .01f);
            for (int i = 0; i < 7; i++) run = MachineTone.Run(run, 1, MachineTone.SpinUp / 12);
            Assert.AreEqual(1, run);
            Assert.AreEqual(1, MachineTone.Level(run), .001f);
            Assert.AreEqual(run, MachineTone.Run(run, 0, 0), "paused: it stands still");
            run = MachineTone.Run(run, 0, MachineTone.SpinDown / 2);
            Assert.AreEqual(.5f, run, .01f);
            Assert.Less(MachineTone.Pitch(BuildingKind.Workshop, run), MachineTone.Pitch(BuildingKind.Workshop, 1));
            Assert.AreEqual(0, MachineTone.Level(0));
            Assert.AreEqual(0, MachineTone.Level(MachineTone.Rest * .5f));
        }

        [Test]
        public void PumpStrokesKeepStepWithTheCrank()
        {
            foreach (var kind in new[] { BuildingKind.ShorePump, BuildingKind.FloatPump })
                for (int level = 0; level < 2; level++)
                    for (int hub = -1; hub < 2; hub++)
                    {
                        float turns = PumpRig.GeometryOf(kind).Turns * PumpHubRules.Factor(hub) * (1 + .3f * level);
                        float pitch = MachineTone.Pitch(kind, 1, turns);
                        Assert.That(pitch, Is.InRange(.7f, 1.4f), $"{kind} level {level} hub {hub}");
                        float octaves = Mathf.Log(turns / pitch, 2);
                        Assert.AreEqual(Mathf.Round(octaves), octaves, .001f, $"{kind} level {level} hub {hub}: whole halvings of the speed");
                    }
            Assert.AreEqual(.8f, MachineTone.Beat(.8f), .001f);
            Assert.AreEqual(1, MachineTone.Beat(2), .001f);
            Assert.That(MachineTone.Beat(0), Is.InRange(.7f, 1.4f), "no turns: still a sound pitch");
            Assert.That(MachineTone.Beat(float.PositiveInfinity), Is.InRange(.7f, 1.4f));
        }

        [Test]
        public void NeighboursAreDetunedALittle()
        {
            for (int key = 1; key < 60; key++)
            {
                Assert.AreEqual(1, MachineTone.Detune(key), .0251f);
                Assert.AreNotEqual(MachineTone.Detune(key), MachineTone.Detune(key + 1), "machines " + key + " and " + (key + 1));
            }
            Assert.AreEqual(1, MachineTone.Detune(-7), .0251f);
        }

        [Test]
        public void TheLampSpeaksOnlyWhenItStopsOrWorksAgain()
        {
            Assert.AreEqual(SoundId.LampFault, MachineTone.LampCue(BuildingLamp.Works, BuildingLamp.Stopped));
            Assert.AreEqual(SoundId.LampFault, MachineTone.LampCue(BuildingLamp.AtRisk, BuildingLamp.Stopped));
            Assert.AreEqual(SoundId.LampOk, MachineTone.LampCue(BuildingLamp.Stopped, BuildingLamp.Works));
            Assert.AreEqual(SoundId.None, MachineTone.LampCue(BuildingLamp.Works, BuildingLamp.AtRisk));
            Assert.AreEqual(SoundId.None, MachineTone.LampCue(BuildingLamp.AtRisk, BuildingLamp.Works), "a full tank that drains");
            Assert.AreEqual(SoundId.None, MachineTone.LampCue(BuildingLamp.Stopped, BuildingLamp.Stopped));
        }

        [Test]
        public void DoorsAndGatesOnlyWhereTheModelHasThem()
        {
            Assert.AreEqual(SoundId.WorkshopGate, MachineTone.GateOf(BuildingKind.Workshop));
            Assert.AreEqual(SoundId.HangarRoof, MachineTone.GateOf(BuildingKind.Hangar));
            Assert.AreEqual(SoundId.None, MachineTone.GateOf(BuildingKind.Depot));
            Assert.AreEqual(1, MachineTone.DoorLevel(BuildingKind.Workshop));
            Assert.Less(MachineTone.DoorLevel(BuildingKind.Silo), MachineTone.DoorLevel(BuildingKind.Workshop), "a hatch is lighter");
            Assert.AreEqual(0, MachineTone.DoorLevel(BuildingKind.Teleporter));
            Assert.AreEqual(0, MachineTone.DoorLevel(BuildingKind.PumpHub));
        }

        [Test]
        public void AMastThatSinksStaysTheSameMast()
        {
            var foot = new Vector3(3, 150, -20);
            Assert.IsTrue(MachineTone.SamePlace(foot, foot));
            Assert.IsTrue(MachineTone.SamePlace(foot, foot * .9f), "sunk towards the centre");
            Assert.IsFalse(MachineTone.SamePlace(foot, foot + Vector3.right * 1.2f), "a metre beside it");
        }

        [Test]
        public void ARobotCallsWhenItsStateChanges()
        {
            Assert.AreEqual(SoundId.RobotStart, MachineTone.CallOf(RobotState.Stopped, RobotState.Working, RobotEnd.None));
            Assert.AreEqual(SoundId.RobotStart, MachineTone.CallOf(RobotState.Finished, RobotState.Working, RobotEnd.None));
            Assert.AreEqual(SoundId.None, MachineTone.CallOf(RobotState.Full, RobotState.Working, RobotEnd.None), "goes on after its box was emptied");
            Assert.AreEqual(SoundId.RobotFull, MachineTone.CallOf(RobotState.Working, RobotState.Full, RobotEnd.None));
            Assert.AreEqual(SoundId.RobotFinished, MachineTone.CallOf(RobotState.Working, RobotState.Finished, RobotEnd.Depth));
            Assert.AreEqual(SoundId.RobotStop, MachineTone.CallOf(RobotState.Working, RobotState.Finished, RobotEnd.Recalled));
            Assert.AreEqual(SoundId.RobotStop, MachineTone.CallOf(RobotState.Working, RobotState.Stopped, RobotEnd.None));
            Assert.AreEqual(SoundId.None, MachineTone.CallOf(RobotState.Working, RobotState.Working, RobotEnd.None));
        }

        [Test]
        public void ARobotSoundsByWhatItsDriveDoes()
        {
            Assert.AreEqual(0, MachineTone.Drive(0, 3, 0));
            Assert.AreEqual(1, MachineTone.Drive(3, 3, 0), .001f);
            Assert.AreEqual(1, MachineTone.Drive(9, 3, 0), .001f);
            Assert.Greater(MachineTone.Drive(0, 3, -30), .4f, "turning on the spot works the drive");
            Assert.AreEqual(0, MachineTone.DriveLevel(0, false), "parked");
            float idle = MachineTone.DriveLevel(0, true), slow = MachineTone.DriveLevel(.2f, true), fast = MachineTone.DriveLevel(1, true);
            Assert.That(new[] { 0, idle, slow, fast }, Is.Ordered);
            Assert.AreEqual(1, fast, .001f);
            Assert.That(MachineTone.DrivePitch(0), Is.InRange(.8f, 1.3f));
            Assert.That(MachineTone.DrivePitch(1), Is.InRange(.8f, 1.3f));
            Assert.AreEqual(SoundId.RobotStepLight, MachineTone.StepOf(RobotClass.Precision));
            Assert.AreEqual(SoundId.RobotStepHeavy, MachineTone.StepOf(RobotClass.Giant));
            Assert.AreEqual(SoundId.None, MachineTone.StepOf(RobotClass.Sweeper), "tracks take no steps");
        }

        [Test]
        public void ADroneLaunchesDocksAndLoads()
        {
            // A courier: appears on its pad, flies out, unloads, flies home, disappears.
            Assert.AreEqual(DroneCue.Load, MachineTone.CueOf(false, false, true, true));
            Assert.AreEqual(DroneCue.None, MachineTone.CueOf(true, true, true, true));
            Assert.AreEqual(DroneCue.Launch, MachineTone.CueOf(true, true, true, false));
            Assert.AreEqual(DroneCue.Dock, MachineTone.CueOf(true, false, true, true));
            Assert.AreEqual(DroneCue.Dock, MachineTone.CueOf(true, false, false, false), "home again");
            // A collection drone: appears in the air, disappears after unloading.
            Assert.AreEqual(DroneCue.Launch, MachineTone.CueOf(false, false, true, false));
            Assert.AreEqual(DroneCue.None, MachineTone.CueOf(true, true, false, false));
        }

        [Test]
        public void DronesOfDifferentStationsNeverShareAVoice()
        {
            var keys = new HashSet<int>();
            foreach (DroneFamily family in Enum.GetValues(typeof(DroneFamily)))
                for (int owner = 1; owner < 40; owner++)
                    for (int slot = 0; slot < 8; slot++)
                        Assert.IsTrue(keys.Add(MachineTone.DroneKey(family, owner, slot)), $"{family} {owner} {slot}");
        }

        [Test]
        public void SeenListTellsWhatIsNewAndWhatIsGone()
        {
            var list = new SeenList<int>(2);
            list.Begin();
            for (int i = 0; i < 5; i++)
            {
                ref int value = ref list.See(10 + i, i, out bool fresh);
                Assert.IsTrue(fresh);
                Assert.AreEqual(0, value);
                value = 100 + i;
            }
            Assert.IsFalse(list.TakeGone(out _, out _));
            Assert.AreEqual(5, list.Count);

            // 11 and 13 are gone, the rest moved up; a new one comes last.
            list.Begin();
            int number = 0;
            foreach (int key in new[] { 10, 12, 14 })
            {
                Assert.AreEqual(90 + key, list.See(key, number++, out bool fresh));
                Assert.IsFalse(fresh, key.ToString());
            }
            list.See(20, number, out bool added);
            Assert.IsTrue(added);
            Assert.IsTrue(list.TakeGone(out int first, out int last));
            Assert.AreEqual(11, first);
            Assert.AreEqual(101, last);
            Assert.IsTrue(list.TakeGone(out int second, out _));
            Assert.AreEqual(13, second);
            Assert.IsFalse(list.TakeGone(out _, out _));
            Assert.AreEqual(4, list.Count);
            list.Begin();
            Assert.AreEqual(104, list.See(14, 2, out bool again));
            Assert.IsFalse(again);
            list.Clear();
            Assert.AreEqual(0, list.Count);
        }

        [Test]
        public void RecentIdsGiveEachNoteBackOnce()
        {
            var ids = new RecentIds(3);
            ids.Note(7);
            Assert.IsFalse(ids.Take(8));
            Assert.IsTrue(ids.Take(7));
            Assert.IsFalse(ids.Take(7), "only once");
            Assert.IsFalse(ids.Take(0), "0 is no id");
            for (int id = 1; id <= 4; id++) ids.Note(id);
            Assert.IsFalse(ids.Take(1), "the oldest is forgotten");
            Assert.IsTrue(ids.Take(4));
        }

        [Test]
        public void RigsCountTheirMovementsButNotTheFirstPose()
        {
            var made = new List<GameObject>();
            try
            {
                var pump = new PumpRig(BuildingKind.FloatPump, Model(made, "Stelze0"));
                pump.Step(.02f, new PumpRigInput { Settled = true, Drop = -1 });
                pump.Step(.02f, new PumpRigInput { Settled = true, Drop = -1 });
                Assert.AreEqual(0, pump.LegMoves, "stands on its legs from the start");
                for (int i = 0; i < 10; i++) pump.Step(.02f, new PumpRigInput { Settled = false, Drop = -1 });
                Assert.AreEqual(1, pump.LegMoves, "one swing, however long it takes");

                var tower = new PumpRig(BuildingKind.SuctionTower, Model(made, "Saugrohr0"));
                float reach = PumpRig.GeometryOf(BuildingKind.SuctionTower).Telescope;
                tower.Step(.02f, new PumpRigInput { Drop = 0 });
                for (int i = 0; i <= 10; i++) tower.Step(.5f, new PumpRigInput { Drop = reach * i * .02f });
                Assert.AreEqual(0, tower.PipeMoves, "following the sinking water");
                for (int i = 0; i < 20; i++) tower.Step(.5f, new PumpRigInput { Drop = reach });
                Assert.AreEqual(1, tower.PipeMoves, "one long run");

                var merger = new LogisticsRig(BuildingKind.Merger, Model(made, "Einlassklappe0"));
                merger.Step(.02f, new LogisticsRigInput { Outlet = -1 });
                Assert.AreEqual(0, merger.FlapMoves);
                for (int i = 0; i < 60; i++) merger.Step(.02f, new LogisticsRigInput { Outlet = -1, Working = true, Inlets = 1 });
                Assert.AreEqual(1, merger.FlapMoves, "opened");
                for (int i = 0; i < 60; i++) merger.Step(.02f, new LogisticsRigInput { Outlet = -1 });
                Assert.AreEqual(2, merger.FlapMoves, "and shut");

                var sorter = new LogisticsRig(BuildingKind.Sorter, Model(made, "Waehlkopf"));
                sorter.Step(.02f, new LogisticsRigInput { Outlet = 0 });
                Assert.AreEqual(0, sorter.HeadTurns, "it already points there");
                sorter.Step(.02f, new LogisticsRigInput { Outlet = 2 });
                sorter.Step(.02f, new LogisticsRigInput { Outlet = -1 });
                Assert.AreEqual(1, sorter.HeadTurns);
            }
            finally
            {
                foreach (var model in made) UnityEngine.Object.DestroyImmediate(model);
            }
        }

        private static Transform Model(List<GameObject> made, string part)
        {
            var model = new GameObject("Modell");
            made.Add(model);
            new GameObject(part).transform.SetParent(model.transform, false);
            return model.transform;
        }
    }
}
