using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Look of mined ground: sampling, the way of every lump, and the buffer between removal and picture (pure logic).</summary>
    public class GroundBreakTests
    {
        private static readonly Vector3[] Places =
        {
            new Vector3(0, 400, 0), new Vector3(0, -400, 0), new Vector3(400, 0, 0), new Vector3(-250, 180, 260), new Vector3(120, -300, -210)
        };

        private static IEnumerable<BreakStyle> AllStyles()
        {
            for (int i = 0; i < GroundBreak.Styles; i++) yield return (BreakStyle)i;
        }

        private static BreakSource Source(BreakStyle style, Vector3 place, int cells = 100)
        {
            Vector3 up = place.normalized, side = Vector3.Cross(up, new Vector3(.3f, .5f, .8f)).normalized;
            return new BreakSource(style, place + side * 5 + up, side, 5, cells);
        }

        private static IEnumerable<Vector3Int> Box(Vector3 middle, int half)
        {
            var centre = Vector3Int.FloorToInt(middle);
            for (int x = -half; x <= half; x++)
            for (int y = -half; y <= half; y++)
            for (int z = -half; z <= half; z++) yield return centre + new Vector3Int(x, y, z);
        }

        [Test]
        public void LargeBreaksAreSampledSmallOnesAreNot()
        {
            foreach (var style in AllStyles())
            {
                // 35³ = 42,875 cells, a bite of the leviathan.
                var large = new BreakSource(style, Vector3.zero, Vector3.up, 17, 35 * 35 * 35);
                int pieces = 0;
                foreach (var cell in Box(Places[3], 17)) if (GroundBreak.Sampled(cell, large)) pieces += GroundBreak.PerCell(large);
                int cap = GroundBreak.PieceCap(style);
                Assert.LessOrEqual(pieces, cap * 1.5f, style + ": about the cap");
                Assert.GreaterOrEqual(pieces, cap * .5f, style + ": but a full cloud");
                Assert.LessOrEqual(GroundBreak.PieceSize(large), GroundBreak.LargestPiece + 1e-4f);
                Assert.Greater(GroundBreak.PieceSize(large), 1, "fewer pieces are larger");

                var small = new BreakSource(style, Vector3.zero, Vector3.up, 2, 7);
                foreach (var cell in Box(Places[1], 1)) Assert.IsTrue(GroundBreak.Sampled(cell, small), "every cell of a small break");
                Assert.AreEqual(GroundBreak.MostPerCell, GroundBreak.PerCell(small));
            }
        }

        [Test]
        public void TheSameCellsGiveTheSamePieces()
        {
            var source = Source(BreakStyle.Blast, Places[0], 5000);
            foreach (var cell in Box(Places[0], 4))
            {
                Assert.AreEqual(GroundBreak.Sampled(cell, source), GroundBreak.Sampled(cell, source));
                var a = GroundBreak.Create(cell, MaterialId.Stone, source, 0);
                var b = GroundBreak.Create(cell, MaterialId.Stone, source, 0);
                Assert.AreEqual(a.Seed, b.Seed);
                Assert.AreEqual(a.Life, b.Life);
                var pose = GroundBreak.Pose(a, .37f);
                var again = GroundBreak.Pose(b, .37f);
                Assert.AreEqual(pose.Position, again.Position);
                Assert.AreEqual(pose.Scale, again.Scale);
            }
        }

        [Test]
        public void EveryPieceStartsInItsHoleAndEndsWithinItsLife()
        {
            foreach (var style in AllStyles())
            foreach (var place in Places)
            foreach (var cell in Box(place, 1))
            {
                var source = Source(style, place);
                var piece = GroundBreak.Create(cell, MaterialId.Stone, source, 0);
                string what = $"{style} at {cell}";
                Assert.Greater(piece.Life, piece.Delay, what);
                Assert.LessOrEqual(piece.Life, GroundBreak.LongestLife, what);
                var start = GroundBreak.Pose(piece, 0);
                Assert.Less(Vector3.Distance(start.Position, (Vector3)cell + Vector3.one * .5f), .3f, what + " starts in its cell");
                Assert.Greater(start.Scale.x, .5f, what + " fills it");
                for (float t = 0; t <= piece.Life; t += .05f)
                {
                    var pose = GroundBreak.Pose(piece, t);
                    float sum = pose.Position.x + pose.Position.y + pose.Position.z + pose.Scale.x + pose.Turn.w + pose.Heat;
                    Assert.IsFalse(float.IsNaN(sum) || float.IsInfinity(sum), what + " at " + t);
                    Assert.GreaterOrEqual(pose.Scale.x, 0, what);
                    Assert.Less(Vector3.Distance(pose.Position, piece.Start), 40, what + " stays near");
                }
                Assert.AreEqual(Vector3.zero, GroundBreak.Pose(piece, piece.Life).Scale, what + " ends at size zero");
                Assert.AreEqual(Vector3.zero, GroundBreak.Pose(piece, piece.Life + 5).Scale, what);
            }
        }

        [Test]
        public void PiecesFallTowardsThePlanetCentreEverywhere()
        {
            foreach (var style in new[] { BreakStyle.Crumble, BreakStyle.Shards, BreakStyle.Plasma, BreakStyle.Slabs })
            foreach (var place in Places)
            foreach (var cell in Box(place, 1))
            {
                var piece = GroundBreak.Create(cell, MaterialId.Soil, Source(style, place), 0);
                Vector3 end = GroundBreak.Pose(piece, piece.Life).Position;
                Assert.Less(end.magnitude, piece.Start.magnitude - .5f, $"{style} at {cell} falls to the centre");
                piece.Drop = .5f;
                end = GroundBreak.Pose(piece, piece.Life).Position;
                float fallen = Vector3.Dot(piece.Start - end, piece.Up);
                Assert.LessOrEqual(fallen, .5f + 1e-2f, $"{style} at {cell} lies on the ground below");
            }
        }

        [Test]
        public void PulledPiecesEndAtTheirFocus()
        {
            int styles = 0;
            foreach (var style in AllStyles())
            {
                if (!GroundBreak.EndsAtFocus(style)) continue;
                styles++;
                foreach (var place in Places)
                foreach (var cell in Box(place, 1))
                {
                    var piece = GroundBreak.Create(cell, MaterialId.Stone, Source(style, place), 0);
                    Assert.Less(Vector3.Distance(GroundBreak.Pose(piece, piece.Life).Position, piece.Focus), .05f, $"{style} at {cell}");
                }
            }
            Assert.AreEqual(4, styles, "suction, grapple, singularity, maw");
        }

        [Test]
        public void LumpsRideWithTheBucketWheelAndEndAtTheBoom()
        {
            Vector3 up = Vector3.up, hub = new Vector3(0, 400, 0), forward = Vector3.forward;
            var source = new BreakSource(BreakStyle.Wheel, hub, Vector3.Cross(up, forward), 5, 40);
            // In front of the hub: down with the buckets, as the model turns.
            var piece = GroundBreak.Create(Vector3Int.FloorToInt(hub + forward * 5), MaterialId.Soil, source, 0);
            Vector3 rim = GroundBreak.Pose(piece, piece.Delay + 1).Position - hub;
            Vector3 start = Vector3.ProjectOnPlane(piece.Start - hub, source.Axis), now = Vector3.ProjectOnPlane(rim, source.Axis);
            Assert.AreEqual(Vehicles.BucketWheelRig.SpinDegreesPerSecond, Vector3.SignedAngle(start, now, source.Axis), .5f, "as fast as the wheel");
            Assert.Less(now.y, start.y - 2, "down at the front");
            Assert.AreEqual(5 * .97f, now.magnitude, .05f, "in the buckets");
            Vector3 end = GroundBreak.Pose(piece, piece.Life).Position - hub;
            Assert.Less(end.z, -1, "behind the hub, on the boom");
            Assert.Greater(end.y, 0);
        }

        [Test]
        public void EveryHandToolHasItsStyle()
        {
            Assert.AreEqual(BreakStyle.Shards, GroundBreak.StyleOf(MiningTool.Pick));
            Assert.AreEqual(BreakStyle.Shards, GroundBreak.StyleOf(MiningTool.ProspectingPick));
            Assert.AreEqual(BreakStyle.Shards, GroundBreak.StyleOf(MiningTool.Drill));
            Assert.AreEqual(BreakStyle.Suction, GroundBreak.StyleOf(MiningTool.SuctionTrunk));
            Assert.AreEqual(BreakStyle.Suction, GroundBreak.StyleOf(MiningTool.TwinRotorDrill));
            Assert.AreEqual(BreakStyle.Plasma, GroundBreak.StyleOf(MiningTool.PlasmaDrill));
            Assert.AreEqual(BreakStyle.Resonance, GroundBreak.StyleOf(MiningTool.ResonanceFork));
            Assert.AreEqual(BreakStyle.Slabs, GroundBreak.StyleOf(MiningTool.PlasmaLash));
            Assert.AreEqual(BreakStyle.Lift, GroundBreak.StyleOf(MiningTool.GravityGrapple));
            Assert.AreEqual(BreakStyle.Dissolve, GroundBreak.StyleOf(MiningTool.PhaseSplitter));
            Assert.AreEqual(BreakStyle.Nanites, GroundBreak.StyleOf(MiningTool.NaniteSwarm));
            Assert.AreEqual(BreakStyle.Vortex, GroundBreak.StyleOf(MiningTool.SingularityLauncher));
        }

        // ------------------------------------------------------------------ the buffer until the hole shows

        [Test]
        public void NothingIsPickedWithoutListenerOrOutOfSight()
        {
            var queue = new GroundBreakQueue();
            var source = Source(BreakStyle.Shards, Places[0], 5);
            var cell = Vector3Int.FloorToInt(Places[0]);
            queue.Watch(Places[0], 100);
            Assert.IsFalse(queue.Pick(cell, source, 0, out _), "nobody listens");
            queue.Shown = _ => { };
            Assert.IsTrue(queue.Pick(cell, source, 0, out _));
            queue.Watch(Places[0], 0);
            Assert.IsFalse(queue.Pick(cell, source, 0, out _), "no camera");
            queue.Watch(Places[1], 100);
            Assert.IsFalse(queue.Pick(cell, source, 0, out _), "far from the camera");
        }

        [Test]
        public void CellsWaitForTheirChunkAndDroppedOnesNeverShow()
        {
            var queue = new GroundBreakQueue();
            var seen = new List<Vector3Int>();
            queue.Shown = broken => seen.Add(broken.Cell);
            var source = Source(BreakStyle.Shards, Places[0], 5);
            Vector3Int a = Vector3Int.zero, b = Vector3Int.right, c = Vector3Int.up;
            for (int i = 0; i < 5; i++) queue.Add(a, new Vector3Int(i, 0, 0), MaterialId.Stone, source);
            for (int i = 0; i < 3; i++) queue.Add(b, new Vector3Int(20 + i, 0, 0), MaterialId.Stone, source);
            queue.Add(c, new Vector3Int(0, 20, 0), MaterialId.Stone, source);
            Assert.AreEqual(9, queue.Waiting);
            Assert.IsEmpty(seen, "nothing flies before the hole shows");
            queue.Release(a);
            Assert.AreEqual(5, seen.Count);
            queue.Drop(b);
            queue.Release(b);
            Assert.AreEqual(5, seen.Count, "a chunk that was streamed out breaks unseen");
            queue.Clear();
            queue.Release(c);
            Assert.AreEqual(5, seen.Count, "a loaded world forgets what waited");
            Assert.AreEqual(0, queue.Waiting);
        }

        [Test]
        public void TheBufferNeverGrowsAndIsReusable()
        {
            var queue = new GroundBreakQueue();
            int seen = 0;
            queue.Shown = _ => seen++;
            var source = Source(BreakStyle.Crumble, Places[0], 5);
            for (int round = 1; round <= 3; round++)
            {
                for (int i = 0; i < GroundBreakQueue.Capacity + 100; i++)
                    queue.Add(new Vector3Int(i % 7, 0, 0), new Vector3Int(i, 0, 0), MaterialId.Stone, source);
                Assert.AreEqual(GroundBreakQueue.Capacity, queue.Waiting);
                for (int i = 0; i < 7; i++) queue.Release(new Vector3Int(i, 0, 0));
                Assert.AreEqual(0, queue.Waiting);
                Assert.AreEqual(round * GroundBreakQueue.Capacity, seen);
            }
        }

        [Test]
        public void DiggingAllocatesNothing()
        {
            var queue = new GroundBreakQueue();
            var source = Source(BreakStyle.Maw, Places[0], 400);
            float sum = 0;
            queue.Shown = broken =>
            {
                var piece = GroundBreak.Create(broken.Cell, broken.Material, broken.Source, 0);
                sum += GroundBreak.Pose(piece, .3f).Position.x;
            };
            queue.Watch(Places[0], 100);
            var cells = new List<Vector3Int>(Box(Places[0], 4));
            void Dig()
            {
                foreach (var cell in cells)
                    if (queue.Pick(cell, source, 0, out var chosen)) queue.Add(new Vector3Int(cell.x >> 4, cell.y >> 4, cell.z >> 4), cell, MaterialId.Stone, chosen);
                foreach (var cell in cells) queue.Release(new Vector3Int(cell.x >> 4, cell.y >> 4, cell.z >> 4));
            }
            Dig();
            var probe = AllocationProbe.Begin();
            Dig();
            int allocations = AllocationProbe.End(probe);
            Assert.AreEqual(0, allocations);
            Assert.AreNotEqual(0, sum);
        }

        // ------------------------------------------------------------------ co-op

        [Test]
        public void AGuestBreaksTheCellsInTheStyleTheHostNoted()
        {
            var host = new GroundBreakQueue { Noting = true };
            var cell = Vector3Int.FloorToInt(Places[2]);
            var source = Source(BreakStyle.Maw, Places[2], 900);
            for (int i = 0; i < 10; i++) host.Pick(cell + new Vector3Int(i, 0, 0), source, 0, out _);
            host.Pick(cell + new Vector3Int(50, 0, 0), default, 0, out _);
            var notes = host.TakeNotes();
            Assert.AreEqual(1, notes.Length, "one break, one note; crumbling ground needs none");
            Assert.IsNull(host.TakeNotes(), "taken once");
            var note = JsonUtility.FromJson<BreakNote>(JsonUtility.ToJson(notes[0]));

            var guest = new GroundBreakQueue();
            guest.Expect(note, 10);
            guest.Pick(cell + new Vector3Int(4, 0, 0), default, 9, out var chosen);
            Assert.AreEqual(BreakStyle.Maw, chosen.Style);
            Assert.AreEqual(900, chosen.Cells);
            Assert.IsTrue(guest.Working(BreakStyle.Maw, source.Focus, 1, 9), "the leviathan there is seen to eat");
            Assert.IsFalse(guest.Working(BreakStyle.Auger, source.Focus, 1, 9));
            // The next bite has a focus of its own: the guest tells the bites apart by it.
            var second = note;
            second.focus += Vector3.up * 4;
            guest.Expect(second, 9.5f);
            Assert.IsTrue(guest.Newest(BreakStyle.Maw, source.Focus, 10, 9, out var focus));
            Assert.Less(Vector3.Distance(second.focus, focus), .01f, "the newest bite");
            Assert.IsTrue(guest.Newest(BreakStyle.Maw, source.Focus, 10, 9.7f, out focus));
            Assert.Less(Vector3.Distance(note.focus, focus), .01f, "the newest one still expected");
            Assert.IsFalse(guest.Newest(BreakStyle.Auger, source.Focus, 10, 9, out _));
            Assert.IsFalse(guest.Newest(BreakStyle.Maw, source.Focus, 10, 11, out _), "too late");
            guest.Pick(cell + new Vector3Int(30, 0, 0), default, 9, out chosen);
            Assert.AreEqual(BreakStyle.Crumble, chosen.Style, "outside the box");
            guest.Pick(cell + new Vector3Int(4, 0, 0), default, 11, out chosen);
            Assert.AreEqual(BreakStyle.Crumble, chosen.Style, "too late");
            guest.Expect(note, 20);
            guest.ClearAll();
            Assert.IsFalse(guest.Working(BreakStyle.Maw, source.Focus, 1, 15), "a new world forgets the notes");
        }

        [Test]
        public void ForeignNotesAreRefused()
        {
            var good = new BreakNote { style = 1, axis = Vector3.up, radius = 2, max = Vector3Int.one };
            Assert.IsTrue(good.Valid);
            var bad = good;
            bad.style = GroundBreak.Styles;
            Assert.IsFalse(bad.Valid);
            bad = good;
            bad.style = -1;
            Assert.IsFalse(bad.Valid);
            bad = good;
            bad.focus = new Vector3(float.NaN, 0, 0);
            Assert.IsFalse(bad.Valid);
            bad = good;
            bad.radius = -1;
            Assert.IsFalse(bad.Valid);
            var queue = new GroundBreakQueue();
            queue.Expect(bad, 10);
            Assert.IsFalse(queue.Working(BreakStyle.Shards, Vector3.zero, 5, 1));
            // A style of a newer host: its cells crumble, nothing else happens.
            var newer = good;
            newer.style = GroundBreak.Styles;
            queue.Expect(newer, 10);
            queue.Pick(Vector3Int.zero, default, 1, out var chosen);
            Assert.AreEqual(BreakStyle.Crumble, chosen.Style);
            var last = good;
            last.style = (int)BreakStyle.Crystal;
            Assert.IsTrue(last.Valid, "the newest style is known here");
        }

        [Test]
        public void TheStylesKeepTheirNumbers()
        {
            // They travel in BreakNote: new ones only at the end.
            var order = new[]
            {
                BreakStyle.Crumble, BreakStyle.Shards, BreakStyle.Suction, BreakStyle.Plasma, BreakStyle.Blast, BreakStyle.Resonance,
                BreakStyle.Slabs, BreakStyle.Lift, BreakStyle.Dissolve, BreakStyle.Nanites, BreakStyle.Vortex, BreakStyle.Maw,
                BreakStyle.Auger, BreakStyle.Wheel, BreakStyle.Crystal
            };
            for (int i = 0; i < order.Length; i++) Assert.AreEqual(i, (int)order[i]);
            Assert.AreEqual(order.Length, GroundBreak.Styles);
            Assert.AreEqual(System.Enum.GetValues(typeof(BreakStyle)).Length, GroundBreak.Styles);
        }

        [Test]
        public void AlienVehiclesBreakTheGroundInTheirAccent()
        {
            SameHue(GroundBreak.CrawlerAccent, GroundBreak.Glow(BreakStyle.Crystal));
            SameHue(GroundBreak.LeviathanAccent, GroundBreak.Glow(BreakStyle.Maw));
            // The crawler's cells move exactly like those of the phase splitter.
            var cell = Vector3Int.FloorToInt(Places[3]);
            var mint = GroundBreak.Create(cell, MaterialId.Stone, Source(BreakStyle.Dissolve, Places[3]), 0);
            var pink = GroundBreak.Create(cell, MaterialId.Stone, Source(BreakStyle.Crystal, Places[3]), 0);
            Assert.AreEqual(mint.Delay, pink.Delay);
            Assert.AreEqual(mint.Life, pink.Life);
            for (float t = 0; t < mint.Life; t += .1f)
            {
                BreakPose a = GroundBreak.Pose(mint, t), b = GroundBreak.Pose(pink, t);
                Assert.AreEqual(a.Position, b.Position);
                Assert.AreEqual(a.Scale, b.Scale);
                Assert.AreEqual(a.Heat, b.Heat);
            }
        }

        private static void SameHue(Color accent, Color glow)
        {
            Assert.Greater(glow.maxColorComponent, 1, "it blooms");
            Color light = accent.linear;
            float strength = glow.maxColorComponent / light.maxColorComponent;
            Assert.AreEqual(light.r * strength, glow.r, 1e-3f);
            Assert.AreEqual(light.g * strength, glow.g, 1e-3f);
            Assert.AreEqual(light.b * strength, glow.b, 1e-3f);
        }

        [Test]
        public void TheShaderIsInResourcesAndTheSourceOfAJobKnowsItsSize()
        {
            Assert.IsNotNull(Resources.Load<Shader>("GroundBreak"));
            var job = new ExcavationJob(ExcavationShape.Sphere(Vector3.zero, 6), new HarvestInventory(1000));
            Assert.AreEqual(BreakStyle.Crumble, job.Break.Style);
            Assert.AreEqual(905, job.Break.Cells, 2, "volume of the sphere");
            job.Break = new BreakSource(BreakStyle.Auger, Vector3.one, Vector3.up, 4, 50);
            Assert.AreEqual(50, job.Break.Cells, "a machine names its own number");
        }

        /// <summary>Without a material asset that asks for instancing a player build strips the variants and shows no lumps.</summary>
        [Test]
        public void TheMaterialAssetKeepsTheInstancingVariantsInABuild()
        {
            var material = Resources.Load<Material>("GroundBreak");
            Assert.IsNotNull(material);
            Assert.AreSame(Resources.Load<Shader>("GroundBreak"), material.shader);
            Assert.IsTrue(material.enableInstancing);
        }

        // ------------------------------------------------------------------ marks before the break

        [Test]
        public void TheNearestRobotsGetTheMarks()
        {
            const int first = 2;
            // Two marks of tools hold the first slots, however far away they are.
            var distances = new float[8];
            distances[0] = distances[1] = 1000;
            int count = first;
            foreach (float distance in new[] { 90f, 10, 70, 30, 80, 20, 60, 40, 50, 95 })
            {
                int slot = GroundBreak.NearestSlot(distances, first, count, distance);
                if (slot < 0) continue;
                Assert.GreaterOrEqual(slot, first, "never the mark of a tool");
                distances[slot] = distance;
                if (slot == count) count++;
            }
            Assert.AreEqual(distances.Length, count);
            Assert.AreEqual(1000, distances[0]);
            Assert.AreEqual(1000, distances[1]);
            var robots = new List<float>();
            for (int i = first; i < count; i++) robots.Add(distances[i]);
            CollectionAssert.AreEquivalent(new[] { 10f, 20, 30, 40, 50, 60 }, robots);
            Assert.AreEqual(-1, GroundBreak.NearestSlot(distances, count, count, 1), "no slot left for robots");
        }
    }
}
