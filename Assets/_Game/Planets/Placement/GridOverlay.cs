using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Build grid on the terrain (plan 3.2): sets the global shader values EarthTerrain.shader draws the grid lines from
    /// (site origin, tangent, bitangent, up, cell size, site radius, focus point, sight radius, strength). No raycasts,
    /// no meshes, no allocation: property ids are resolved once, every call only writes a few globals. Strength 0 (the
    /// default before the first call and after <see cref="Hide"/>) leaves the terrain exactly as without a grid.
    /// </summary>
    public static class GridOverlay
    {
        /// <summary>Default sight radius around the focus point (metres), plan 3.2.</summary>
        public const float DefaultVisibleRadius = 24;

        // xyz = origin, w = cell size | xyz = tangent, w = site radius | xyz = bitangent | xyz = up | xyz = focus, w = sight.
        private static readonly int OriginId = Shader.PropertyToID("_PHGridOrigin");
        private static readonly int TangentId = Shader.PropertyToID("_PHGridTangent");
        private static readonly int BitangentId = Shader.PropertyToID("_PHGridBitangent");
        private static readonly int UpId = Shader.PropertyToID("_PHGridUp");
        private static readonly int FocusId = Shader.PropertyToID("_PHGridFocus");
        private static readonly int StrengthId = Shader.PropertyToID("_PHGridStrength");

        /// <summary>True between <see cref="Show"/> and <see cref="Hide"/>.</summary>
        public static bool Visible { get; private set; }

        /// <summary>
        /// Shows the grid of <paramref name="frame"/> (world space, from <see cref="SurfaceGrid.ShaderFrame"/>) within
        /// <paramref name="visibleRadius"/> metres around <paramref name="focusWorld"/>. Call again when the focus moves.
        /// </summary>
        public static void Show(in GridShaderFrame frame, Vector3 focusWorld, float visibleRadius = DefaultVisibleRadius)
        {
            Shader.SetGlobalVector(OriginId, new Vector4(frame.Origin.x, frame.Origin.y, frame.Origin.z, Mathf.Max(.01f, frame.CellSize)));
            Shader.SetGlobalVector(TangentId, new Vector4(frame.Tangent.x, frame.Tangent.y, frame.Tangent.z, Mathf.Max(0, frame.Radius)));
            Shader.SetGlobalVector(BitangentId, new Vector4(frame.Bitangent.x, frame.Bitangent.y, frame.Bitangent.z, 0));
            Shader.SetGlobalVector(UpId, new Vector4(frame.Up.x, frame.Up.y, frame.Up.z, 0));
            Shader.SetGlobalVector(FocusId, new Vector4(focusWorld.x, focusWorld.y, focusWorld.z, Mathf.Max(.01f, visibleRadius)));
            Shader.SetGlobalFloat(StrengthId, 1);
            Visible = true;
        }

        /// <summary>Hides the grid (strength 0); the other values stay as they were.</summary>
        public static void Hide()
        {
            Shader.SetGlobalFloat(StrengthId, 0);
            Visible = false;
        }
    }
}
