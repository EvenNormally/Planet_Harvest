using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Visual side of a confirmed placement: puts a frame on its pose and builds the foundation block the placement
    /// asked for. The ground probing itself lives in <see cref="Placement.PlacementService"/> (one rule set for every
    /// building); this class only spawns the Blender FoundationBlock (or a primitive fallback).
    /// </summary>
    public static class Grounding
    {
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
