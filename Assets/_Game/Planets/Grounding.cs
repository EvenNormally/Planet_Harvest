using PlanetHarvest.Art;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Puts buildings on uneven, curved ground without visible gaps. Several rays (corners, edge midpoints, centre)
    /// measure the terrain under a footprint along the building's own up axis; the building sits on the highest
    /// contact minus a small sink, and a foundation block reaches below the lowest contact. On a 48 m planet a 15 m
    /// base drops ~0.6 m towards its edges, so one ray at the pivot is not enough.
    /// </summary>
    public static class Grounding
    {
        /// <summary>How far a building may sink into the highest ground point (metres).</summary>
        public const float Sink = .12f;
        /// <summary>Extra depth of the foundation below the lowest contact (metres).</summary>
        public const float Skirt = .45f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>Result of a footprint probe, heights along the frame's up axis relative to its origin.</summary>
        public readonly struct Footprint
        {
            public readonly float Highest, Lowest;
            public readonly int Contacts, Samples;
            public Footprint(float highest, float lowest, int contacts, int samples)
            {
                Highest = highest; Lowest = lowest; Contacts = contacts; Samples = samples;
            }
            public bool Valid => Contacts > 0;
        }

        /// <summary>Ground height along <paramref name="frame"/>'s up at a local (x, z) point; false without terrain.</summary>
        public static bool GroundHeight(VoxelPlanet planet, Transform frame, float x, float z, out float height, float reach = 12)
        {
            Vector3 up = frame.up;
            Vector3 origin = frame.TransformPoint(new Vector3(x, 0, z)) + up * reach;
            int count = Physics.RaycastNonAlloc(origin, -up, Hits, reach * 2, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
                if (Hits[i].distance < best && Hits[i].collider.GetComponentInParent<VoxelPlanet>() == planet) best = Hits[i].distance;
            height = reach - best;
            return best < float.MaxValue;
        }

        /// <summary>Probes a rectangle (local min/max in x and z) on a 3 × 3 grid plus extra columns along long sides.</summary>
        public static Footprint Probe(VoxelPlanet planet, Transform frame, Vector2 min, Vector2 max)
        {
            float highest = float.MinValue, lowest = float.MaxValue;
            int contacts = 0, samples = 0;
            int columns = Mathf.Clamp(Mathf.CeilToInt((max.x - min.x) / 2.5f), 2, 12);
            int rows = Mathf.Clamp(Mathf.CeilToInt((max.y - min.y) / 2.5f), 2, 12);
            for (int i = 0; i <= columns; i++)
            for (int j = 0; j <= rows; j++)
            {
                float x = Mathf.Lerp(min.x, max.x, i / (float)columns);
                float z = Mathf.Lerp(min.y, max.y, j / (float)rows);
                samples++;
                if (!GroundHeight(planet, frame, x, z, out float h)) continue;
                contacts++;
                highest = Mathf.Max(highest, h);
                lowest = Mathf.Min(lowest, h);
            }
            return new Footprint(highest, lowest, contacts, samples);
        }

        /// <summary>
        /// Moves <paramref name="frame"/> along its up axis so the footprint rests on the highest contact minus
        /// <see cref="Sink"/>, then adds a foundation under the footprint reaching below the lowest contact.
        /// Returns the foundation (null if the ground is flat enough or nothing was hit).
        /// </summary>
        public static Transform Settle(VoxelPlanet planet, Transform frame, Vector2 min, Vector2 max, ModelLibrary models,
            Material finish, float sink = Sink)
        {
            var footprint = Probe(planet, frame, min, max);
            if (!footprint.Valid) return null;
            frame.position += frame.up * (footprint.Highest - sink);
            float depth = footprint.Highest - sink - footprint.Lowest;
            if (depth < .05f) return null;
            return Foundation(frame, min, max, depth + Skirt, models, finish);
        }

        /// <summary>
        /// Puts a frame on a confirmed placement pose and adds the foundation the result asks for (rectangle of the
        /// footprint, square inside a circle). Returns the foundation or null.
        /// </summary>
        public static Transform Apply(Transform frame, in Placement.PlacementResult result, Placement.PlacementFootprint footprint,
            ModelLibrary models, Material finish)
        {
            frame.SetPositionAndRotation(result.Pose.position, result.Pose.rotation);
            if (result.FoundationDepth <= 0 || !footprint.Foundation) return null;
            Vector2 half = footprint.Shape == Placement.FootprintShape.Circle ? Vector2.one * footprint.Radius * .72f : footprint.Size * .5f;
            return Foundation(frame, -half, half, result.FoundationDepth, models, finish);
        }

        /// <summary>Foundation block under a local rectangle, top flush with y = 0, reaching <paramref name="depth"/> down.</summary>
        public static Transform Foundation(Transform frame, Vector2 min, Vector2 max, float depth, ModelLibrary models, Material finish)
        {
            Vector3 centre = new Vector3((min.x + max.x) / 2, -.02f, (min.y + max.y) / 2);
            Vector3 size = new Vector3(max.x - min.x, depth, max.y - min.y);
            var block = models ? models.Spawn(GameModel.FoundationBlock, frame, finish) : null;
            if (block)
            {
                block.name = "Fundament";
                block.localPosition = centre;
                block.localRotation = Quaternion.identity;
                block.localScale = size;
                return block;
            }
            var fallback = FieldProps.Part(frame, "Fundament", PrimitiveType.Cube, centre - Vector3.up * depth / 2, size,
                new Color(.30f, .28f, .38f), finish);
            return fallback.transform;
        }
    }
}
