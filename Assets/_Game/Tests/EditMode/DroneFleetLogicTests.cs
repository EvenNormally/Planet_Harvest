using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Drones;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// A drone fleet on the test sphere with a direct job queue in place of the <see cref="ExcavationScheduler"/>: every
    /// tick runs the fleet, steps every queued cut (reporting mined cells to the island index like
    /// <c>VoxelPlanet.CellMined</c> would) and steps the index. The hangar (id 1) stands above the (1, 1, 1) direction.
    /// </summary>
    internal sealed class DroneRig : IDroneJobQueue
    {
        public const long Unit = HarvestInventory.CubicMetre;
        public const int HangarId = 1;
        public static readonly Vector3 Home = new Vector3(1, 1, 1).normalized * 25f;

        public readonly VoxelData Data = IslandWorld.Sphere();
        public readonly IslandIndex Index;
        public readonly EarthFreight Freight = new EarthFreight(TestFreight.Act1());
        public readonly DroneContext Context;
        public readonly List<IExcavation> Queue = new List<IExcavation>();
        private readonly List<Vector3Int> mined = new List<Vector3Int>();
        public DroneFleetState Fleet = new DroneFleetState();
        /// <summary>Cells removed by drone cuts (each booked once into a drone buffer).</summary>
        public long DroneCells;
        public int ShellCells;
        public float Now;
        public DroneRig(StrataMap strata = null, IDroneWorld world = null, int level = 0)
        {
            Index = IslandWorld.Index(Data);
            Context = new DroneContext
            {
                Islands = Index, Grid = new VoxelIslandGrid(Data), Freight = Freight, Jobs = this, Strata = strata, World = world
            };
            Assert.IsTrue(Fleet.SetHangar(HangarId, level, Home));
        }

        public bool Enqueue(IExcavation job)
        {
            Queue.Add(job);
            return true;
        }

        /// <summary>Cuts an island free, waits past the quiet time and settles the index; returns the released island.</summary>
        public IslandInfo Island(Vector3Int min, Vector3Int max)
        {
            ShellCells += IslandWorld.CarveShell(Data, Index, min, max, Now);
            Now += 5;
            Context.Now = Now;
            IslandWorld.Settle(Index, Now);
            Assert.IsTrue(Index.IslandAt(min, out int id), "the block is an island");
            Assert.IsTrue(Index.IsReleased(id));
            Assert.IsTrue(Index.TryGet(id, out var info));
            return info;
        }

        public void Tick(float dt)
        {
            Now += dt;
            Context.Now = Now;
            Fleet.Tick(dt, Context);
            for (int i = Queue.Count - 1; i >= 0; i--)
            {
                var job = Queue[i];
                if (job.Running)
                {
                    job.Tick(dt);
                    mined.Clear();
                    job.Step(Data, 100000, mined);
                    DroneCells += mined.Count;
                    for (int c = 0; c < mined.Count; c++) Index.NoteMined(mined[c], Now);
                }
                if (!job.Running) Queue.RemoveAt(i);
            }
            Freight.Advance(dt);
            Index.Step(1000000, Now);
        }

        public bool RunUntil(Func<bool> done, float seconds, float dt = .1f)
        {
            for (float t = 0; t < seconds; t += dt)
            {
                if (done()) return true;
                Tick(dt);
            }
            return done();
        }

        /// <summary>Everything the drones booked: their buffers plus the cannon (stage containers, arm, barrel, orbit).</summary>
        public long DroneBooked
        {
            get
            {
                long total = TestFreight.Booked(Freight);
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++) total += Fleet.Holding((MaterialId)m);
                return total;
            }
        }

        /// <summary>
        /// Connects or cuts the uplink of the drones. The cannon itself never refuses material, so a buffer runs full only
        /// while no intake is there (no elevator yet, loading).
        /// </summary>
        public void ConnectIntake(bool connected) => Context.Freight = connected ? Freight : null;

        /// <summary>Captures, serialises and restores the fleet as a load would (running cuts are dropped, index rebuilt).</summary>
        public DroneFleetSnapshot Reload()
        {
            var saved = JsonUtility.FromJson<DroneFleetSnapshot>(JsonUtility.ToJson(Fleet.Capture(Now)));
            foreach (var job in Queue) job.Cancel();
            Queue.Clear();
            Fleet = new DroneFleetState();
            Assert.IsTrue(Fleet.SetHangar(HangarId, 0, Home));
            Fleet.Restore(saved, Now);
            Index.RebuildAll();
            return saved;
        }

        public static bool AllSolidGone(VoxelData data, Vector3Int min, Vector3Int max) => IslandWorld.SolidIn(data, min, max) == 0;
    }

    public class DroneFleetLogicTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private static readonly Vector3Int Min = new Vector3Int(6, 6, 6), Max = new Vector3Int(9, 9, 9);

        [Test]
        public void HangarLevelsCarryTwoFourSixDronesAndAtMostTwoHangars()
        {
            var fleet = new DroneFleetState();
            Assert.IsTrue(fleet.SetHangar(1, 0, Vector3.right * 25));
            Assert.AreEqual(2, fleet.Count);
            Assert.IsTrue(fleet.SetHangar(1, 1, Vector3.right * 25));
            Assert.AreEqual(4, fleet.Count);
            Assert.IsTrue(fleet.SetHangar(1, 2, Vector3.right * 25));
            Assert.AreEqual(6, fleet.Count);
            Assert.AreEqual(200 * Unit, fleet[0].Buffer.Capacity, "upgrades grow the buffers of existing drones");
            Assert.IsTrue(fleet.SetHangar(2, 0, Vector3.up * 25));
            Assert.AreEqual(8, fleet.Count);
            Assert.IsFalse(fleet.SetHangar(3, 0, Vector3.forward * 25), "two hangars at most");
            Assert.AreEqual(2, fleet.HangarCount);
            Assert.AreEqual(30 * Unit, DroneSettings.BufferCapacity(0));
            Assert.AreEqual(1.5f, DroneSettings.CellsPerSecond(0), 1e-6f);
        }

        [Test]
        public void SmallRestBindsExactlyOneDrone()
        {
            var rig = new DroneRig();
            var island = rig.Island(Min, Max);
            Assert.AreEqual(1, DroneSettings.Slots(island.Cells));
            rig.Tick(.1f);
            Assert.AreEqual(1, rig.Fleet.ReservedCount(DroneTargetKind.Island, island.Id));
            Assert.AreEqual(DroneTargetKind.Island, rig.Fleet[0].TargetKind);
            Assert.AreEqual(DroneTargetKind.None, rig.Fleet[1].TargetKind, "the second drone finds no free slot");
            Assert.AreEqual(DroneState.Idle, rig.Fleet[1].State);
            for (int i = 0; i < 30; i++) rig.Tick(.1f);
            Assert.AreEqual(1, rig.Fleet.ReservedCount(DroneTargetKind.Island, island.Id));
        }

        [Test]
        public void LargeRestBindsOneDronePerStartedFiveHundredCubicMetres()
        {
            var rig = new DroneRig();
            var island = rig.Island(new Vector3Int(-16, 0, 0), new Vector3Int(-9, 7, 7));
            Assert.AreEqual(512, island.Cells);
            Assert.AreEqual(2, DroneSettings.Slots(island.Cells));
            rig.Tick(.1f);
            Assert.AreEqual(2, rig.Fleet.ReservedCount(DroneTargetKind.Island, island.Id));
        }

        [Test]
        public void ParallelPlayerMiningKeepsTheBalance()
        {
            var rig = new DroneRig();
            rig.Island(Min, Max);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Mining && rig.DroneCells >= 3, 120));
            int player = 0;
            for (int y = Min.y; y <= Max.y; y++)
            for (int z = Min.z; z <= Max.z; z++)
                if (IslandWorld.Mine(rig.Data, rig.Index, new Vector3Int(Max.x, y, z), rig.Now)) player++;
            Assert.Greater(player, 0);
            Assert.IsTrue(rig.RunUntil(() => DroneRig.AllSolidGone(rig.Data, Min, Max), 600), "the island is cleared");
            Assert.AreEqual(64, rig.DroneCells + player, "every island cell was removed once");
            Assert.AreEqual(rig.DroneCells * Unit, rig.DroneBooked, "drone bookings = cells the drones removed");
            Assert.AreEqual(rig.ShellCells + player + rig.DroneCells, rig.Data.RemovedCount);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Idle, 120), "nothing left: back at the hangar");
            Assert.AreEqual(rig.DroneCells * Unit, rig.DroneBooked);
        }

        [Test]
        public void TooHardIslandIsLockedUntilTheNextLevel()
        {
            var rig = new DroneRig(new StrataMap(IslandWorld.Radius, 1));
            var min = new Vector3Int(4, 4, 4);
            var max = new Vector3Int(6, 6, 6);
            var island = rig.Island(min, max);
            DroneLock entry = default;
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet.TryGetLock(DroneTargetKind.Island, island.Id, out entry), 120));
            Assert.AreEqual(DroneLockReason.TooHard, entry.Reason);
            Assert.AreEqual(4, entry.Hardness, "deep rock (H4) for a level-1 hangar (H3)");
            Assert.AreEqual(0, entry.Level);
            Assert.AreEqual("drone.lock.tooHard", DroneSettings.LockKey(entry.Reason));
            Assert.AreEqual(0, rig.DroneCells);
            Assert.IsTrue(rig.Fleet.IsLocked(DroneTargetKind.Island, island.Id, rig.Now, 0));
            Assert.IsFalse(rig.Fleet.IsLocked(DroneTargetKind.Island, island.Id, rig.Now, 1));
            for (int i = 0; i < 50; i++) rig.Tick(.1f);
            Assert.AreEqual(0, rig.Fleet.ReservedCount(DroneTargetKind.Island, island.Id), "locked: nobody flies there");

            Assert.IsTrue(rig.Fleet.SetHangar(DroneRig.HangarId, 1, DroneRig.Home));
            Assert.IsTrue(rig.RunUntil(() => DroneRig.AllSolidGone(rig.Data, min, max), 300), "level 2 cuts deep rock");
            Assert.AreEqual(27, rig.DroneCells);
            Assert.AreEqual(rig.DroneCells * Unit, rig.DroneBooked);
        }

        [Test]
        public void SnapshotRoundTripMidMission()
        {
            var rig = new DroneRig();
            rig.ConnectIntake(false);
            rig.Island(Min, Max);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Mining && rig.DroneCells >= 5, 120));
            var before = rig.Fleet[0];
            long buffered = before.Buffer.Amount;
            Assert.AreEqual(rig.DroneCells * Unit, buffered, "no intake: everything is still in the buffer");
            var position = before.Position;

            var saved = rig.Reload();
            Assert.IsTrue(DroneFleetState.Validate(saved, IslandWorld.Radius, rig.Freight.Program, out string error), error);
            Assert.AreEqual(2, saved.drones.Length);
            Assert.AreEqual(buffered, DroneFleetState.Holding(saved, MaterialId.Stone));
            var drone = rig.Fleet[0];
            Assert.AreEqual(DroneState.Mining, drone.State);
            Assert.AreEqual(DroneTargetKind.Island, drone.TargetKind);
            Assert.AreEqual(0, drone.TargetId, "island ids are not saved; the target cell finds it again");
            Assert.AreEqual(buffered, drone.Buffer.Amount);
            Assert.Less((position - drone.Position).magnitude, 1e-3f);
            Assert.IsTrue(Min.x <= saved.drones[0].targetCell.x && saved.drones[0].targetCell.x <= Max.x);
            Assert.AreEqual(rig.DroneCells * Unit, rig.DroneBooked, "nothing booked twice by the reload");

            rig.ConnectIntake(true);
            Assert.IsTrue(rig.RunUntil(() => DroneRig.AllSolidGone(rig.Data, Min, Max), 600), "the restored drone finishes the island");
            Assert.AreEqual(64, rig.DroneCells);
            Assert.AreEqual(64 * Unit, rig.DroneBooked);
        }

        [Test]
        public void TheIntakeNeverBacksUpHoweverMuchTheDronesBring()
        {
            var rig = new DroneRig();
            // The stage already has its stone on the arm: whatever the drones bring is sold.
            var pack = new HarvestInventory(12 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 12 * Unit));
            rig.Freight.Load(pack, MaterialId.Stone);
            Assert.AreEqual(0, rig.Freight.NeededForContract(MaterialId.Stone), "precondition");
            rig.Island(Min, Max);
            for (int i = 0; i < 6000 && !DroneRig.AllSolidGone(rig.Data, Min, Max); i++)
            {
                rig.Tick(.1f);
                Assert.AreNotEqual(DroneState.Backlog, rig.Fleet[0].State);
                Assert.AreNotEqual(DroneState.Backlog, rig.Fleet[1].State);
            }
            Assert.AreEqual(64, rig.DroneCells);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet.Holding(MaterialId.Stone) == 0, 60));
            Assert.AreEqual(64 * Unit, rig.Freight.SoldVolume, "all of it sold on the spot");
            Assert.AreEqual(160, rig.Freight.Credits, "64 m³ stone at 2.5");
        }

        [Test]
        public void StopAllEndsMissionsAndKeepsTheBuffers()
        {
            var rig = new DroneRig();
            rig.Island(Min, Max);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Mining && rig.DroneCells >= 3, 120));
            var job = rig.Fleet[0].Job;
            rig.Fleet.StopAll();
            Assert.IsTrue(rig.Fleet.Stopped);
            Assert.AreEqual(ExcavationState.Cancelled, job.State, "the running cut ends");
            long buffered = rig.Fleet[0].Buffer.Amount;
            long cells = rig.DroneCells;
            int removed = rig.Data.RemovedCount;

            rig.Tick(.1f);
            Assert.AreEqual(DroneState.Return, rig.Fleet[0].State);
            Assert.AreEqual(DroneTargetKind.None, rig.Fleet[0].TargetKind);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Hangar && rig.Fleet[1].State == DroneState.Hangar, 120));
            Assert.AreEqual(buffered, rig.Fleet[0].Buffer.Amount, "the buffer stays for the final settlement");
            Assert.AreEqual(cells, rig.DroneCells, "no new cuts");
            Assert.AreEqual(removed, rig.Data.RemovedCount);
            Assert.Less((rig.Fleet[0].Position - DroneRig.Home).magnitude, .1f);
            Assert.AreEqual(rig.DroneCells * Unit, rig.DroneBooked);
            for (int i = 0; i < 50; i++) rig.Tick(.1f);
            Assert.AreEqual(DroneState.Hangar, rig.Fleet[0].State, "a stopped fleet takes no targets");
            Assert.IsTrue(rig.Fleet.Capture(rig.Now).stopped);
        }

        [Test]
        public void HangarWithoutSupportSendsTheDronesToTheElevator()
        {
            var rig = new DroneRig();
            var park = new Vector3(0, 0, 26);
            rig.Fleet.SetParkPoint(park);
            rig.Fleet.SetHangarSupported(DroneRig.HangarId, false);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Parked && rig.Fleet[1].State == DroneState.Parked, 60));
            for (int i = 0; i < rig.Fleet.Count; i++)
                Assert.Less((rig.Fleet[i].Position - rig.Fleet.ParkPoint(i)).magnitude, .1f);
            Assert.AreNotEqual(rig.Fleet.ParkPoint(0), rig.Fleet.ParkPoint(1));

            rig.Fleet.SetHangarSupported(DroneRig.HangarId, true);
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Idle && rig.Fleet[1].State == DroneState.Idle, 60));
            Assert.Less((rig.Fleet[0].Position - DroneRig.Home).magnitude, .1f);
        }

        [Test]
        public void NextTargetFollowsWithinTwoSeconds()
        {
            var rig = new DroneRig();
            var small = new Vector3Int(10, 2, 2);
            rig.Island(small, small);
            Assert.IsTrue(rig.RunUntil(() => DroneRig.AllSolidGone(rig.Data, small, small), 120));
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet[0].State == DroneState.Idle, 120));
            var island = rig.Island(Min, Max);
            float start = rig.Now;
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet.ReservedCount(DroneTargetKind.Island, island.Id) == 1, 2.05f));
            Assert.LessOrEqual(rig.Now - start, 2.05f);
        }

        [Test]
        public void CapsuleContentGoesThroughTheDroneBuffer()
        {
            var rig = new DroneRig();
            var capsules = new SalvageCapsules();
            rig.Context.Capsules = capsules;
            var source = new HarvestInventory(10 * Unit);
            Assert.IsTrue(source.TryAdd(MaterialId.Stone, 6 * Unit));
            int id = capsules.Drop(new Vector3(1, 1, 1).normalized * 21f, source);
            Assert.Greater(id, 0);
            Assert.IsTrue(rig.RunUntil(() => capsules.Count == 0, 60), "a drone empties the capsule");
            Assert.IsTrue(rig.RunUntil(() => rig.Fleet.Holding(MaterialId.Stone) == 0, 60), "and passes it on to the intake");
            Assert.AreEqual(6 * Unit, TestFreight.Booked(rig.Freight));
        }

        [Test]
        public void ValidateRejectsBrokenSnapshots()
        {
            var program = TestFreight.Act1();
            Assert.IsTrue(DroneFleetState.Validate(null, 20, program, out _));
            DroneFleetSnapshot Good() => new DroneFleetSnapshot
            {
                drones = new[]
                {
                    new DroneSnapshot { hangar = 1, slot = 0, position = Vector3.right * 25, content = new long[HarvestInventory.MaterialSlots] },
                    new DroneSnapshot { hangar = 1, slot = 1, position = Vector3.right * 25 }
                },
                locks = new[] { new DroneLockSnapshot { target = 1, reason = 1, remaining = 30, failures = 1 } }
            };
            Assert.IsTrue(DroneFleetState.Validate(Good(), 20, program, out string error), error);

            var duplicate = Good();
            duplicate.drones[1].slot = 0;
            Assert.IsFalse(DroneFleetState.Validate(duplicate, 20, program, out _));

            var negative = Good();
            negative.drones[0].content[(int)MaterialId.Stone] = -1;
            Assert.IsFalse(DroneFleetState.Validate(negative, 20, program, out _));

            var foreign = Good();
            foreign.drones[0].content[(int)MaterialId.Regolith] = Unit;
            Assert.IsFalse(DroneFleetState.Validate(foreign, 20, program, out _), "regolith is not in the freight program");

            var overfull = Good();
            overfull.drones[0].content[(int)MaterialId.Stone] = DroneSettings.MaxBufferCapacity + 1;
            Assert.IsFalse(DroneFleetState.Validate(overfull, 20, program, out _));

            var far = Good();
            far.drones[0].position = new Vector3(float.NaN, 0, 0);
            Assert.IsFalse(DroneFleetState.Validate(far, 20, program, out _));

            var state = Good();
            state.drones[0].state = 99;
            Assert.IsFalse(DroneFleetState.Validate(state, 20, program, out _));

            var lockState = Good();
            lockState.locks[0].remaining = 10000;
            Assert.IsFalse(DroneFleetState.Validate(lockState, 20, program, out _));

            var many = new DroneFleetSnapshot { drones = new DroneSnapshot[13] };
            for (int i = 0; i < many.drones.Length; i++)
                many.drones[i] = new DroneSnapshot { hangar = 1 + i / 6, slot = i % 6, position = Vector3.right * 25 };
            Assert.IsFalse(DroneFleetState.Validate(many, 20, program, out _));
        }
    }
}
