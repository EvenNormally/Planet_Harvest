using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Geology foundation (Plan 3.1): the cell gate (air, heart, protection, hardness), clearances and the gated
    /// overloads of the three pure cutting cores. Mixed cuts run on the analytic test sphere (radius 30: bounds 0.94 /
    /// 3.055 / 9.4 m, core 6.5 m, heart 3.9 m in the strata map); the heart of real voxel data uses the small procedural
    /// planet of <see cref="PlanetHeartTests"/>. A real coast-world voxel grid is not needed for the gate rules.
    /// </summary>
    public class MiningAccessTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const int MoonRadius = 30;

        private static StrataMap Map() => new StrataMap(MoonRadius, 1);

        private static int Hardness(StrataMap map, Vector3Int cell) => StrataMap.Hardness(map.At(cell));

        private static List<Vector3Int> Run(IExcavation job, VoxelData terrain, int budget = 97)
        {
            var all = new List<Vector3Int>();
            var step = new List<Vector3Int>();
            for (int guard = 0; job.Running && guard < 200000; guard++)
            {
                job.Tick(float.PositiveInfinity);
                step.Clear();
                job.Step(terrain, budget, step);
                all.AddRange(step);
            }
            Assert.IsFalse(job.Running, "The job ends.");
            return all;
        }

        /// <summary>Solid cells of a shape on fresh terrain, split by the hardness rule of a uniform clearance.</summary>
        private static void Split(ExcavationShape shape, VoxelData terrain, StrataMap map, int clearance,
            System.Predicate<Vector3Int> protect, HashSet<Vector3Int> allowed, HashSet<Vector3Int> refused, out int hardest)
        {
            hardest = 0;
            var min = shape.Min;
            var max = shape.Max;
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (!shape.Contains(cell) || !terrain.IsSolid(cell)) continue;
                if (map.At(cell) == Stratum.Heart || (protect != null && protect(cell))) continue;
                int hardness = Hardness(map, cell);
                if (hardness <= clearance) allowed.Add(cell);
                else
                {
                    refused.Add(cell);
                    hardest = Mathf.Max(hardest, hardness);
                }
            }
        }

        // ------------------------------------------------------------------ gate and clearance

        [Test]
        public void TheGateChecksAirThenHeartThenProtectionThenHardness()
        {
            var terrain = new VoxelData(MoonRadius);
            var map = Map();
            System.Predicate<Vector3Int> everything = _ => true;
            var closed = new CellGate(map, Clearance.None, everything);
            Assert.IsTrue(closed.Restricts);
            Assert.AreSame(map, closed.Map);
            Assert.AreEqual(Access.Air, closed.Check(terrain, new Vector3Int(0, MoonRadius + 5, 0)), "outside the planet");
            Assert.AreEqual(Access.Sealed, closed.Check(terrain, Vector3Int.zero), "the heart before protection");
            var deep = new Vector3Int(0, 10, 0);
            Assert.AreEqual(Stratum.Deep, map.At(deep));
            Assert.AreEqual(Access.Protected, closed.Check(terrain, deep), "protection before hardness");
            Assert.AreEqual(Access.TooHard, new CellGate(map, new Clearance(3), null).Check(terrain, deep));
            Assert.AreEqual(Access.Allowed, new CellGate(map, new Clearance(4), null).Check(terrain, deep));

            // A removed cell is air, whatever else would apply.
            var removed = new Vector3Int(0, 22, 0);
            var job = new ExcavationJob(ExcavationShape.Sphere(AlienToolRules.Centre(removed), .3f), new HarvestInventory(10 * Unit));
            Assert.AreEqual(1, Run(job, terrain).Count);
            Assert.AreEqual(Access.Air, closed.Check(terrain, removed));

            // The heart of real voxel data is sealed by every gate, also the unrestricted one.
            var earth = new VoxelData(new EarthPlanetField(7219, 48, 10), 16);
            Assert.IsTrue(earth.IsHeart(Vector3Int.zero));
            Assert.AreEqual(Access.Sealed, CellGate.Unrestricted(everything).Check(earth, Vector3Int.zero));
            Assert.AreEqual(Access.Sealed, CellGate.Unrestricted(null).Check(earth, Vector3Int.zero));
        }

        [Test]
        public void TheUnrestrictedGateOnlyKeepsProtectionAndTheHeart()
        {
            var terrain = new VoxelData(MoonRadius);
            var open = CellGate.Unrestricted(cell => cell.x == 0 && cell.z == 0);
            Assert.IsFalse(open.Restricts);
            Assert.IsNull(open.Map);
            Assert.AreEqual(255, open.Clearance.Max);
            Assert.IsFalse(default(CellGate).Restricts, "the default gate does not restrict either");
            Assert.AreEqual(Access.Protected, open.Check(terrain, new Vector3Int(0, 10, 0)));
            for (int y = -MoonRadius; y < MoonRadius; y++)
                Assert.AreEqual(Access.Allowed, open.Check(terrain, new Vector3Int(1, y, 0)), "every layer, y " + y);
            // The test sphere's voxel data has no heart; only a gate with a strata map seals its centre.
            Assert.AreEqual(Access.Allowed, open.Check(terrain, new Vector3Int(1, 0, 0)));
            Assert.AreEqual(Access.Sealed, new CellGate(Map(), Clearance.Unrestricted, null).Check(terrain, new Vector3Int(1, 0, 0)));
            // A gate without a map behaves like the unrestricted one.
            Assert.IsFalse(new CellGate(null, Clearance.None, null).Restricts);
            Assert.AreEqual(Access.Allowed, new CellGate(null, Clearance.None, null).Check(terrain, new Vector3Int(0, 10, 0)));
        }

        [Test]
        public void ClearanceUsesTheBrittleLimitForTheResonanceForksRock()
        {
            var clearance = new Clearance(2, 4);
            foreach (var brittle in new[] { MaterialId.Stone, MaterialId.Quartz, MaterialId.Crystal, MaterialId.Regolith })
            {
                Assert.IsTrue(Clearance.IsBrittle(brittle), brittle.ToString());
                Assert.AreEqual(1f, AlienToolRules.ResonanceShare(brittle), "same split as the resonance fork");
                Assert.AreEqual(4, clearance.For(brittle), brittle.ToString());
            }
            foreach (var other in new[] { MaterialId.Soil, MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Gold,
                         MaterialId.Titanium, MaterialId.AlienAlloy, MaterialId.CoreMaterial })
            {
                Assert.IsFalse(Clearance.IsBrittle(other), other.ToString());
                Assert.AreEqual(2, clearance.For(other), other.ToString());
            }
            Assert.AreEqual(2, clearance.Least);
            Assert.AreEqual(4, clearance.Most);
            var single = new Clearance(3);
            Assert.AreEqual(3, single.Max);
            Assert.AreEqual(3, single.BrittleMax);
            Assert.AreEqual(0, Clearance.None.For(MaterialId.Stone));
            Assert.AreEqual(255, Clearance.Unrestricted.For(MaterialId.Soil));
            var clamped = new Clearance(-4, 900);
            Assert.AreEqual(0, clamped.Max);
            Assert.AreEqual(255, clamped.BrittleMax);
        }

        // ------------------------------------------------------------------ mixed cuts across a layer bound

        [Test]
        public void MixedCutAcrossLayerRemovesOnlyAllowed()
        {
            var terrain = new VoxelData(MoonRadius);
            var map = Map();
            // Centre 5.5 m deep, radius 7: Topsoil and Sediment are allowed, Basalt and Deep are not.
            var shape = ExcavationShape.Sphere(new Vector3(.5f, 24.5f, .5f), 7);
            var allowed = new HashSet<Vector3Int>();
            var refused = new HashSet<Vector3Int>();
            Split(shape, terrain, map, 2, null, allowed, refused, out int hardest);
            Assert.Greater(allowed.Count, 50);
            Assert.Greater(refused.Count, 50);
            Assert.AreEqual(4, hardest, "the shape reaches the deep layer");
            int before = terrain.SolidCount;
            var pack = new HarvestInventory(100000 * Unit);
            var job = new ExcavationJob(shape, pack, new CellGate(map, new Clearance(2), null));
            Assert.IsFalse(job.FullyRefused);
            var mined = Run(job, terrain);
            Assert.AreEqual(ExcavationState.Finished, job.State);
            CollectionAssert.AreEquivalent(allowed, mined, "exactly the allowed cells");
            foreach (var cell in mined) Assert.LessOrEqual(Hardness(map, cell), 2, cell.ToString());
            foreach (var cell in refused) Assert.IsTrue(terrain.IsSolid(cell), cell + " stays");
            Assert.AreEqual(refused.Count, job.Refused);
            Assert.AreEqual(4, job.HardestRefused);
            Assert.AreEqual(mined.Count * Unit, pack.Amount, "every removed cell booked once");
            Assert.AreEqual(before - mined.Count, terrain.SolidCount);
        }

        [Test]
        public void TheBrittleLimitAppliesToTheTestSpheresStone()
        {
            // The test sphere is stone and regolith only (both brittle): Clearance(1, 3) cuts down to Basalt.
            var terrain = new VoxelData(MoonRadius);
            var map = Map();
            var shape = ExcavationShape.Sphere(new Vector3(.5f, 24.5f, .5f), 7);
            var allowed = new HashSet<Vector3Int>();
            var refused = new HashSet<Vector3Int>();
            Split(shape, terrain, map, 3, null, allowed, refused, out int hardest);
            var job = new ExcavationJob(shape, new HarvestInventory(100000 * Unit), new CellGate(map, new Clearance(1, 3), null));
            var mined = Run(job, terrain);
            CollectionAssert.AreEquivalent(allowed, mined);
            Assert.AreEqual(refused.Count, job.Refused);
            Assert.AreEqual(hardest, job.HardestRefused);
            Assert.AreEqual(4, job.HardestRefused);
        }

        [Test]
        public void MixedStrokeRemovesOnlyAllowedAndATooHardContactCutsNothing()
        {
            var terrain = new VoxelData(MoonRadius);
            var map = Map();
            var gate = new CellGate(map, new Clearance(2), null);
            // Bowl of scale 3 (radius about 4.3 cells) round a Sediment contact 2.5 m deep reaches into Basalt.
            var contact = new Vector3Int(0, 27, 0);
            Assert.AreEqual(Stratum.Sediment, map.At(contact));
            const float scale = 3;
            var allowed = new List<Vector3Int>();
            var refused = new List<Vector3Int>();
            int extent = Mathf.CeilToInt(3 * scale);
            for (int x = -extent; x <= extent; x++)
            for (int y = -extent; y <= extent; y++)
            for (int z = -extent; z <= extent; z++)
            {
                var offset = new Vector3Int(x, y, z);
                if (((Vector3)offset / scale).sqrMagnitude > 2.1f) continue;
                var cell = contact + offset;
                if (!terrain.IsSolid(cell)) continue;
                if (Hardness(map, cell) <= 2) allowed.Add(cell);
                else refused.Add(cell);
            }
            Assert.Greater(refused.Count, 0, "the bowl crosses the layer bound");
            var pack = new HarvestInventory(10000 * Unit);
            var changed = new List<Vector3Int>();
            var result = DrillStroke.Cut(terrain, pack, contact, Vector3.down, DrillProfile.Bowl, scale, gate, changed);
            Assert.AreEqual(Access.Allowed, result.Contact);
            CollectionAssert.AreEqual(allowed, changed, "exactly the allowed cells, in the old order");
            foreach (var cell in refused) Assert.IsTrue(terrain.IsSolid(cell), cell + " stays");
            Assert.AreEqual(refused.Count, result.Refused);
            Assert.AreEqual(3, result.HardestRefused);
            Assert.AreEqual(changed.Count * Unit, pack.Amount);

            // Aimed at Basalt: nothing at all is cut, and the reason is reported.
            var fresh = new VoxelData(MoonRadius);
            var hard = new Vector3Int(0, 24, 0);
            Assert.AreEqual(Stratum.Basalt, map.At(hard));
            int before = fresh.SolidCount;
            var refusedStroke = DrillStroke.Cut(fresh, new HarvestInventory(100 * Unit), hard, Vector3.down, DrillProfile.Bowl, 1, gate, changed);
            Assert.AreEqual(Access.TooHard, refusedStroke.Contact);
            Assert.AreEqual(3, refusedStroke.HardestRefused);
            Assert.AreEqual(0, changed.Count);
            Assert.AreEqual(before, fresh.SolidCount);
            // Aimed at a protected cell: a restricting gate cuts nothing either.
            var guarded = new CellGate(map, new Clearance(5), c => c == contact);
            var protectedStroke = DrillStroke.Cut(fresh, new HarvestInventory(100 * Unit), contact, Vector3.down, DrillProfile.Bowl, 1, guarded, changed);
            Assert.AreEqual(Access.Protected, protectedStroke.Contact);
            Assert.AreEqual(0, changed.Count);
            Assert.AreEqual(Access.Air, DrillStroke.Cut(fresh, new HarvestInventory(100 * Unit), new Vector3Int(0, 40, 0),
                Vector3.down, DrillProfile.Bowl, 1, gate, changed).Contact);
        }

        [Test]
        public void TheSwarmStopsAtCellsThatAreTooHard()
        {
            var terrain = new VoxelData(MoonRadius);
            var map = Map();
            // Stone seed 2.5 m deep (Sediment): Basalt stone right below it is refused and never spread through.
            var seed = new Vector3Int(0, 27, 0);
            Assert.AreEqual(MaterialId.Stone, terrain.MaterialAt(seed));
            var job = new VeinJob(seed, MaterialId.Stone, new HarvestInventory(10000 * Unit), 400, 1000,
                new CellGate(map, new Clearance(2), null));
            var mined = Run(job, terrain);
            Assert.AreEqual(400, job.Mined, "the Sediment stone shell is large enough");
            foreach (var cell in mined) Assert.LessOrEqual(Hardness(map, cell), 2, cell.ToString());
            Assert.Greater(job.Refused, 0);
            Assert.AreEqual(3, job.HardestRefused, "Basalt borders the Sediment shell");
            // Every hard stone cell next to the eaten ones is still there.
            int checkedCells = 0;
            foreach (var cell in mined)
                foreach (var face in new[] { Vector3Int.down, Vector3Int.left, Vector3Int.right, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) })
                {
                    var next = cell + face;
                    if (Hardness(map, next) <= 2) continue;
                    Assert.IsTrue(terrain.IsSolid(next), next + " stays");
                    checkedCells++;
                }
            Assert.Greater(checkedCells, 0);
        }

        // ------------------------------------------------------------------ clearance 5, heart, protection

        [Test]
        public void ClearanceFiveLeavesProtectedCellsAndTheHeart()
        {
            // Test sphere: the strata map's heart (r < 3.9) and a protected column stay, the rest of the core goes.
            var terrain = new VoxelData(MoonRadius);
            var map = Map();
            System.Predicate<Vector3Int> column = c => c.x == 0 && c.z == 0;
            var shape = ExcavationShape.Sphere(new Vector3(.5f, .5f, .5f), 7);
            var allowed = new HashSet<Vector3Int>();
            var refused = new HashSet<Vector3Int>();
            Split(shape, terrain, map, 5, column, allowed, refused, out _);
            Assert.AreEqual(0, refused.Count);
            var job = new ExcavationJob(shape, new HarvestInventory(100000 * Unit), new CellGate(map, new Clearance(5), column));
            var mined = Run(job, terrain);
            CollectionAssert.AreEquivalent(allowed, mined);
            Assert.AreEqual(0, job.Refused);
            Assert.AreEqual(0, job.HardestRefused);
            int heart = 0, guarded = 0;
            var min = shape.Min;
            var max = shape.Max;
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (!shape.Contains(cell)) continue;
                if (map.At(cell) == Stratum.Heart) { Assert.IsTrue(terrain.IsSolid(cell), cell + " heart"); heart++; }
                else if (column(cell)) { Assert.IsTrue(terrain.IsSolid(cell), cell + " protected"); guarded++; }
            }
            Assert.Greater(heart, 100);
            Assert.Greater(guarded, 5);

            // Real voxel data (small procedural planet, core 7.2 m, heart 4.32 m): the heart stays, the core shell goes.
            var field = new EarthPlanetField(7219, 48, 10);
            var earth = new VoxelData(field, 16);
            var earthMap = new StrataMap(field);
            var core = ExcavationShape.Sphere(new Vector3(.5f, .5f, .5f), 6);
            var earthJob = new ExcavationJob(core, new HarvestInventory(100000 * Unit), new CellGate(earthMap, new Clearance(5), null));
            var removed = Run(earthJob, earth);
            Assert.Greater(removed.Count, 100);
            Assert.AreEqual(0, earthJob.Refused);
            foreach (var cell in removed)
            {
                Assert.AreNotEqual(Stratum.Heart, earthMap.At(cell));
                Assert.IsFalse(earth.IsHeart(cell));
            }
            for (int x = -5; x < 5; x++)
            for (int y = -5; y < 5; y++)
            for (int z = -5; z < 5; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (earth.IsHeart(cell)) Assert.IsTrue(earth.IsSolid(cell), cell + " heart stays");
            }
        }

        // ------------------------------------------------------------------ pre-classification

        [Test]
        public void TheBoxRangeDecidesBeforeTheJobRuns()
        {
            var map = Map();
            // Entirely allowed: a Basalt-and-shallower crater with clearance 4 cuts exactly what the ungated job cuts.
            var shape = ExcavationShape.Sphere(new Vector3(.5f, 25.5f, .5f), 3.5f);
            var gate = new CellGate(map, new Clearance(4), null);
            gate.Survey(shape.Min, shape.Max, out bool allPass, out bool allRefused);
            Assert.IsTrue(allPass);
            Assert.IsFalse(allRefused);
            var gatedTerrain = new VoxelData(MoonRadius);
            var gated = new ExcavationJob(shape, new HarvestInventory(1000 * Unit), gate);
            var plainTerrain = new VoxelData(MoonRadius);
            var plain = new ExcavationJob(shape, new HarvestInventory(1000 * Unit));
            Assert.IsFalse(gated.FullyRefused);
            CollectionAssert.AreEqual(Run(plain, plainTerrain), Run(gated, gatedTerrain), "same cells in the same order");
            Assert.AreEqual(0, gated.Refused);

            // Entirely too hard: a crater in the core with clearance 3.
            var core = ExcavationShape.Sphere(new Vector3(.5f, .5f, .5f), 5);
            var tooWeak = new CellGate(map, new Clearance(3), null);
            tooWeak.Survey(core.Min, core.Max, out allPass, out allRefused);
            Assert.IsFalse(allPass);
            Assert.IsTrue(allRefused);
            var terrain = new VoxelData(MoonRadius);
            int before = terrain.SolidCount;
            var refusedJob = new ExcavationJob(core, new HarvestInventory(1000 * Unit), tooWeak);
            Assert.IsTrue(refusedJob.FullyRefused, "the caller does not queue it");
            // Run anyway: nothing goes, every non-heart cell is counted as refused.
            Assert.AreEqual(0, Run(refusedJob, terrain).Count);
            Assert.AreEqual(before, terrain.SolidCount);
            Assert.Greater(refusedJob.Refused, 100);
            Assert.AreEqual(5, refusedJob.HardestRefused, "the core shell");
            Assert.IsFalse(new ExcavationJob(core, new HarvestInventory(Unit)).FullyRefused, "ungated jobs never are");
        }

        // ------------------------------------------------------------------ the old overloads are unchanged

        [Test]
        public void OverloadsWithoutAGateCutExactlyLikeTheUnrestrictedGate()
        {
            System.Predicate<Vector3Int> foundation = c => c.y >= 26 && c.x > 0;
            // Excavation: same cells, same order, same end state (also with a full pack and overflow).
            var shapes = new[]
            {
                ExcavationShape.Sphere(new Vector3(.5f, 24.5f, .5f), 6),
                new ExcavationShape(new Vector3(-6, 27, 0), new Vector3(6, 20, 3), 2.5f, 1.2f)
            };
            foreach (var shape in shapes)
                foreach (long capacity in new[] { 100000L, 40L })
                {
                    var a = new VoxelData(MoonRadius);
                    var b = new VoxelData(MoonRadius);
                    var oldJob = new ExcavationJob(shape, new HarvestInventory(capacity * Unit), foundation, null, AlienToolRules.ResonanceShare);
                    var newJob = new ExcavationJob(shape, new HarvestInventory(capacity * Unit), CellGate.Unrestricted(foundation), null,
                        AlienToolRules.ResonanceShare);
                    CollectionAssert.AreEqual(Run(oldJob, a), Run(newJob, b));
                    Assert.AreEqual(oldJob.State, newJob.State);
                    Assert.AreEqual(0, newJob.Refused);
                    Assert.IsFalse(newJob.FullyRefused);
                }

            // Swarm: same cells in the same order.
            var seed = new Vector3Int(0, 27, 0);
            var swarmA = new VeinJob(seed, MaterialId.Stone, new HarvestInventory(1000 * Unit), 300, 1000, foundation);
            var swarmB = new VeinJob(seed, MaterialId.Stone, new HarvestInventory(1000 * Unit), 300, 1000, CellGate.Unrestricted(foundation));
            CollectionAssert.AreEqual(Run(swarmA, new VoxelData(MoonRadius)), Run(swarmB, new VoxelData(MoonRadius)));
            Assert.AreEqual(0, swarmB.Refused);

            // Stroke: the unrestricted gate (the core of the old VoxelPlanet overload) cuts the old rule's cells:
            // inside the profile, solid, not protected, in the old loop order.
            foreach (var profile in new[] { DrillProfile.Bowl, DrillProfile.Bore, DrillProfile.Disc })
            {
                var terrain = new VoxelData(MoonRadius);
                // Not protected itself; the protected cells (x > 0) lie inside the shape.
                var contact = new Vector3Int(-1, 27, 0);
                var axis = new Vector3(.3f, -1, .2f);
                const float scale = 1.65f;
                var expected = OldStrokeCells(terrain, contact, axis, profile, scale, foundation);
                var changed = new List<Vector3Int>();
                var result = DrillStroke.Cut(terrain, new HarvestInventory(1000 * Unit), contact, axis, profile, scale,
                    CellGate.Unrestricted(foundation), changed);
                Assert.AreEqual(Access.Allowed, result.Contact);
                Assert.Greater(expected.Count, 0, profile.ToString());
                CollectionAssert.AreEqual(expected, changed, profile.ToString());
            }
            // The old rule cuts round a protected contact; only air stops an ungated stroke.
            var guardedTerrain = new VoxelData(MoonRadius);
            var guardedContact = new Vector3Int(1, 27, 0);
            var around = new List<Vector3Int>();
            var guarded = DrillStroke.Cut(guardedTerrain, new HarvestInventory(1000 * Unit), guardedContact, Vector3.down,
                DrillProfile.Bowl, 1, CellGate.Unrestricted(c => c == guardedContact), around);
            Assert.AreEqual(Access.Protected, guarded.Contact);
            Assert.Greater(around.Count, 0);
            Assert.IsTrue(guardedTerrain.IsSolid(guardedContact));
        }

        /// <summary>The cells the stroke removed before strata (reference copy of the old loop, on untouched terrain).</summary>
        private static List<Vector3Int> OldStrokeCells(VoxelData terrain, Vector3Int contact, Vector3 axis, DrillProfile profile,
            float scale, System.Predicate<Vector3Int> protectedCell)
        {
            var cells = new List<Vector3Int>();
            axis.Normalize();
            int extent = Mathf.CeilToInt(3 * scale);
            for (int x = -extent; x <= extent; x++)
            for (int y = -extent; y <= extent; y++)
            for (int z = -extent; z <= extent; z++)
            {
                var offset = new Vector3Int(x, y, z);
                Vector3 p = (Vector3)offset / scale;
                float along = Vector3.Dot(p, axis);
                float radial = Mathf.Max(0, p.sqrMagnitude - along * along);
                bool inside = profile switch
                {
                    DrillProfile.Bore => along >= -.4f && along <= 2.8f && radial <= 1.1f,
                    DrillProfile.Disc => Mathf.Abs(along) <= .65f && radial <= 3.1f,
                    _ => p.sqrMagnitude <= 2.1f
                };
                var cell = contact + offset;
                if (!inside || protectedCell(cell) || !terrain.IsSolid(cell)) continue;
                cells.Add(cell);
            }
            return cells;
        }

        [Test]
        public void GateChecksDoNotAllocate()
        {
            var terrain = new VoxelData(MoonRadius);
            System.Predicate<Vector3Int> protect = c => c.x == 3;
            var gates = new[] { new CellGate(Map(), new Clearance(2, 3), protect), CellGate.Unrestricted(protect) };
            foreach (var gate in gates)
            {
                // The first sweep warms every path up (JIT, type initialisers); the second one is measured.
                int allowed = Sweep(gate, terrain);
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                allowed += Sweep(gate, terrain);
                long after = System.GC.GetAllocatedBytesForCurrentThread();
                Assert.AreEqual(before, after, "Check allocates nothing");
                Assert.Greater(allowed, 0);
            }
        }

        private static int Sweep(CellGate gate, VoxelData terrain)
        {
            int allowed = 0;
            for (int i = 0; i < 10000; i++)
                if (gate.Check(terrain, new Vector3Int(i % 61 - 30, i / 61 % 61 - 30, i % 7)) == Access.Allowed) allowed++;
            return allowed;
        }
    }
}
