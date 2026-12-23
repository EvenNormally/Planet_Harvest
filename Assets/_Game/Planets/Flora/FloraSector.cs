using System.Collections.Generic;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// One loaded sector: its plants, which of them still stand, and the ready instance matrices grouped by species and
    /// variant (trees first). Pooled by <see cref="FloraWorld"/>; reloading allocates nothing.
    /// </summary>
    internal sealed class FloraSector
    {
        /// <summary>Consecutive instances of one species and variant.</summary>
        public struct Run
        {
            public int Species, Variant, Start, Count;
        }

        public int Id;
        public readonly List<PlantInfo> Plants = new List<PlantInfo>(FloraField.SlotsPerSector);
        public readonly bool[] Standing = new bool[FloraField.SlotsPerSector];
        /// <summary>Middle of the sector in the world, distance of the farthest foot and of the farthest crown from it.</summary>
        public Vector3 Centre;
        public float FootReach, Reach;
        /// <summary>Lowest foot and highest top (metres from the planet centre).</summary>
        public float Lowest, Highest;
        /// <summary>The next <see cref="Refresh"/> takes the world as it is (first load, restored save): nothing counts as lost.</summary>
        public bool Quiet;
        /// <summary>Shared by all sectors: plants whose ground was just dug away, for <see cref="FloraWorld"/> to show.</summary>
        private readonly List<PlantInfo> lost;

        public FloraSector(List<PlantInfo> lost) => this.lost = lost;

        /// <summary>Instance data must be rebuilt; the ground must be compared with the mined cells again.</summary>
        public bool Stale, Recheck;
        public float LastUsed;

        public readonly Matrix4x4[] Near = new Matrix4x4[FloraField.SlotsPerSector], Far = new Matrix4x4[FloraField.SlotsPerSector];
        public readonly List<Run> Runs = new List<Run>(64);
        /// <summary>Runs before this one are trees (drawn to the far limit), the rest is undergrowth.</summary>
        public int TreeRuns;

        private static readonly int[] Order = BuildOrder();
        private static readonly int[] Counts = new int[FloraField.SpeciesCount * FloraField.Variants];
        private static readonly int[] Starts = new int[FloraField.SpeciesCount * FloraField.Variants];

        private static int[] BuildOrder()
        {
            // Species in drawing order: everything that is a tree first.
            var order = new int[FloraField.SpeciesCount];
            int n = 0;
            foreach (var row in FloraTraits.Defaults()) if (row.IsTree) order[n++] = (int)row.Species;
            foreach (var row in FloraTraits.Defaults()) if (!row.IsTree) order[n++] = (int)row.Species;
            return order;
        }

        public void Load(FloraMap map, int sector, VoxelPlanet planet, FloraState state)
        {
            Id = sector;
            FloraField.Plants(map, sector, Plants);
            Vector3 up = map.Centre(sector), middle = up * map.Ground.SurfaceRadius(up);
            FootReach = 0;
            Reach = 0;
            Lowest = float.MaxValue;
            Highest = 0;
            for (int i = 0; i < Plants.Count; i++)
            {
                var plant = Plants[i];
                float foot = (plant.Position - middle).magnitude;
                float top = (plant.Position + plant.Up * plant.Height - middle).magnitude;
                float crown = map.TraitsOf(plant.Species).CrownRadius * plant.Scale + 1;
                FootReach = Mathf.Max(FootReach, foot);
                Reach = Mathf.Max(Reach, Mathf.Max(foot, top) + crown);
                float height = plant.Position.magnitude;
                Lowest = Mathf.Min(Lowest, height);
                Highest = Mathf.Max(Highest, height + plant.Height + 1);
            }
            Centre = planet.transform.TransformPoint(middle);
            // Standing still belongs to the sector that was here before.
            Quiet = true;
            Refresh(planet, state);
        }

        /// <summary>
        /// Compares every plant with the felled set and the mined ground. Plants that stood until now and lost their ground
        /// are reported, as many as the list has room for (it never grows).
        /// </summary>
        public void Refresh(VoxelPlanet planet, FloraState state)
        {
            Recheck = false;
            Stale = true;
            for (int i = 0; i < Plants.Count; i++)
            {
                bool felled = state.IsRemoved(Plants[i].Id);
                bool stands = !felled && !planet.Data.IsRemoved(Support(Plants[i].Position, planet.CellSize));
                if (Standing[i] && !stands && !felled && !Quiet && lost.Count < lost.Capacity) lost.Add(Plants[i]);
                Standing[i] = stands;
            }
            Quiet = false;
        }

        /// <summary>The cell a plant roots in.</summary>
        public static Vector3Int Support(Vector3 position, int cellSize) =>
            Vector3Int.FloorToInt((position - position.normalized * .5f) / cellSize);

        /// <summary>List position of a slot, or -1 (the list is sorted by slot).</summary>
        public int IndexOf(ushort slot)
        {
            int low = 0, high = Plants.Count - 1;
            while (low <= high)
            {
                int middle = (low + high) >> 1, at = Plants[middle].Id.Index;
                if (at == slot) return middle;
                if (at < slot) low = middle + 1;
                else high = middle - 1;
            }
            return -1;
        }

        /// <summary>
        /// Fills the instance matrices of the standing plants. <paramref name="farScale"/>: per species and variant, how much
        /// the shared distance shape is stretched to the height of the variant it stands for.
        /// </summary>
        public void Build(Transform planet, float[] farScale)
        {
            Stale = false;
            Runs.Clear();
            System.Array.Clear(Counts, 0, Counts.Length);
            for (int i = 0; i < Plants.Count; i++)
                if (Standing[i]) Counts[Plants[i].Species * FloraField.Variants + Plants[i].Variant]++;
            int start = 0;
            TreeRuns = 0;
            for (int o = 0; o < Order.Length; o++)
            for (int v = 0; v < FloraField.Variants; v++)
            {
                int key = Order[o] * FloraField.Variants + v;
                Starts[key] = start;
                if (Counts[key] == 0) continue;
                Runs.Add(new Run { Species = Order[o], Variant = v, Start = start, Count = Counts[key] });
                start += Counts[key];
                if (IsTree(Order[o])) TreeRuns = Runs.Count;
            }
            var frame = planet.localToWorldMatrix;
            for (int i = 0; i < Plants.Count; i++)
            {
                if (!Standing[i]) continue;
                var plant = Plants[i];
                int key = plant.Species * FloraField.Variants + plant.Variant, at = Starts[key]++;
                var pose = frame * Matrix4x4.TRS(plant.Position, FloraShape.Rotation(plant), Vector3.one * plant.Scale);
                Near[at] = pose;
                float stretch = farScale[key];
                pose.m00 *= stretch; pose.m01 *= stretch; pose.m02 *= stretch;
                pose.m10 *= stretch; pose.m11 *= stretch; pose.m12 *= stretch;
                pose.m20 *= stretch; pose.m21 *= stretch; pose.m22 *= stretch;
                Far[at] = pose;
            }
        }

        private static readonly bool[] Trees = BuildTrees();

        private static bool[] BuildTrees()
        {
            var trees = new bool[FloraField.SpeciesCount];
            foreach (var row in FloraTraits.Defaults()) trees[(int)row.Species] = row.IsTree;
            return trees;
        }

        public static bool IsTree(int species) => Trees[species];
    }
}
