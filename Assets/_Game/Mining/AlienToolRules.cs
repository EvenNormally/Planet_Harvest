using System;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Pure rules of the alien tools (ENTSCHEIDUNGEN.md #118), shared by solo, host and the host's check of guest intents:
    /// the cut shape from the aimed cell and the view, the resonance fork's material factor and the singularity's
    /// safety distance to the elevator. Planet-local cell units throughout.
    /// </summary>
    public static class AlienToolRules
    {
        /// <summary>How far behind the contact a cut starts (m), so the aimed surface cell is always inside.</summary>
        public const float BackOffset = .6f;
        /// <summary>Resonance fork: brittle rock is cut to the full radius, normal rock to this share, soft soil less.</summary>
        public const float NormalShare = 1 / 1.4f, SoftShare = .7f / 1.4f;
        /// <summary>Singularity: no implosion whose sphere reaches this close to the elevator axis (m beyond its radius).</summary>
        public const float ElevatorMargin = 6f;

        private static readonly Func<MaterialId, float> ForkScale = ResonanceShare;

        /// <summary>
        /// Excavation shape of an excavating tool at a level: from just behind the contact along the view axis
        /// (<paramref name="axis"/>, planet-local, normalised here). The resonance fork's shape is its brittle-rock reach.
        /// </summary>
        public static ExcavationShape Shape(MiningTool tool, int level, Vector3 contact, Vector3 axis)
        {
            var spec = MiningTools.Spec(tool);
            if (spec.Action != ToolAction.Excavate) throw new ArgumentException($"{tool} is no excavating tool.", nameof(tool));
            if (axis.sqrMagnitude < 1e-6f) throw new ArgumentException("No view axis.", nameof(axis));
            axis.Normalize();
            float size = MiningTools.SizeFactor(level);
            Vector3 from = contact - axis * BackOffset;
            Vector3 to = contact + axis * (spec.Length * size);
            return new ExcavationShape(from, to, spec.RadiusNear * size, spec.RadiusFar * size);
        }

        /// <summary>Centre of the aimed cell (cell units).</summary>
        public static Vector3 Centre(Vector3Int cell) => (Vector3)cell + Vector3.one * .5f;

        /// <summary>Material radius factor of an excavating tool (null: every material alike).</summary>
        public static Func<MaterialId, float> MaterialScale(MiningTool tool) => tool == MiningTool.ResonanceFork ? ForkScale : null;

        public static float ResonanceShare(MaterialId material) => material switch
        {
            MaterialId.Stone or MaterialId.Quartz or MaterialId.Crystal or MaterialId.Regolith => 1,
            MaterialId.Soil => SoftShare,
            _ => NormalShare
        };

        /// <summary>Radius of the singularity's crater at a level (16 / 20 / 24 m).</summary>
        public static float SingularityRadius(int level) => MiningTools.Spec(MiningTool.SingularityLauncher).RadiusNear *
            MiningTools.SizeFactor(level);

        /// <summary>
        /// True if a crater at <paramref name="centre"/> keeps clear of the elevator: horizontal distance to the elevator
        /// axis (measured around the planet centre) larger than crater radius, keep-out radius and margin.
        /// </summary>
        public static bool ClearOfElevator(Vector3 centre, float radius, Vector3 elevator, float keepOutRadius)
        {
            if (elevator.sqrMagnitude < 1e-6f) return true;
            Vector3 up = elevator.normalized;
            Vector3 flat = Vector3.ProjectOnPlane(centre - elevator, up);
            return flat.magnitude > radius + keepOutRadius + ElevatorMargin;
        }

        /// <summary>Capacity of the orbit pack that catches a crater (bounding cube of the sphere).</summary>
        public static long CraterCapacity(float radius)
        {
            long side = Mathf.CeilToInt(2 * radius + 2);
            return side * side * side * HarvestInventory.CubicMetre;
        }
    }
}
