using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Grids of the build mode on the terrain: sets the global shader values EarthTerrain.shader draws them from. Either the
    /// build grid of a site (plan 3.2: site origin, tangent, bitangent, up, cell size, site radius, focus point, sight
    /// radius, strength) or the zones of the mining robots (<see cref="ZoneGrid"/>: own zone, zones of other robots, grid
    /// lines); showing one hides the other. No raycasts, no meshes, no allocation: property ids are resolved once, every
    /// call only writes a few globals. Strength 0 and zero zone entries (the default before the first call and after
    /// hiding) leave the terrain exactly as without a grid.
    /// </summary>
    public static class GridOverlay
    {
        /// <summary>Default sight radius around the focus point (metres), plan 3.2.</summary>
        public const float DefaultVisibleRadius = 24;
        /// <summary>Radius the shader gets for a grid without a circle (construction frames): far outside every sight.</summary>
        public const float NoRimRadius = 1e5f;

        /// <summary>Most zones of other robots shown at once (the robot limits add up to 15).</summary>
        public const int MaxOtherZones = 16;
        /// <summary>Length of the zone arrays: the own zone first, then the others (PH_ZONE_ENTRIES in the shader).</summary>
        public const int ZoneEntries = MaxOtherZones + 1;
        /// <summary>Strength of a zone in another depth band than the own one: above or below it, not beside it.</summary>
        public const float OtherBandStrength = .5f;

        // xyz = origin, w = cell size | xyz = tangent, w = site radius | xyz = bitangent | xyz = up | xyz = focus, w = sight.
        private static readonly int OriginId = Shader.PropertyToID("_PHGridOrigin");
        private static readonly int TangentId = Shader.PropertyToID("_PHGridTangent");
        private static readonly int BitangentId = Shader.PropertyToID("_PHGridBitangent");
        private static readonly int UpId = Shader.PropertyToID("_PHGridUp");
        private static readonly int FocusId = Shader.PropertyToID("_PHGridFocus");
        private static readonly int StrengthId = Shader.PropertyToID("_PHGridStrength");

        // ZoneEdges, ZoneInfo per entry | fields, tiles per face edge, entries, own zone valid | xyz = focus, w = sight.
        private static readonly int ZoneEdgesId = Shader.PropertyToID("_PHZoneEdges");
        private static readonly int ZoneInfoId = Shader.PropertyToID("_PHZoneInfo");
        private static readonly int ZoneGridId = Shader.PropertyToID("_PHZoneGrid");
        private static readonly int ZoneFocusId = Shader.PropertyToID("_PHZoneFocus");
        private static readonly Vector4[] zoneEdges = new Vector4[ZoneEntries], zoneInfos = new Vector4[ZoneEntries];

        /// <summary>True between <see cref="Show"/> and <see cref="Hide"/> (build grid).</summary>
        public static bool Visible { get; private set; }

        /// <summary>True between <see cref="ShowZones"/> and <see cref="HideZones"/> (robot zones).</summary>
        public static bool ZonesVisible { get; private set; }

        /// <summary>
        /// Shows the grid of <paramref name="frame"/> (world space, from <see cref="SurfaceGrid.ShaderFrame"/>) within
        /// <paramref name="visibleRadius"/> metres around <paramref name="focusWorld"/>. Call again when the focus moves.
        /// </summary>
        public static void Show(in GridShaderFrame frame, Vector3 focusWorld, float visibleRadius = DefaultVisibleRadius)
        {
            HideZones();
            Shader.SetGlobalVector(OriginId, new Vector4(frame.Origin.x, frame.Origin.y, frame.Origin.z, Mathf.Max(.01f, frame.CellSize)));
            Shader.SetGlobalVector(TangentId, new Vector4(frame.Tangent.x, frame.Tangent.y, frame.Tangent.z,
                frame.ShowRim ? Mathf.Max(0, frame.Radius) : NoRimRadius));
            Shader.SetGlobalVector(BitangentId, new Vector4(frame.Bitangent.x, frame.Bitangent.y, frame.Bitangent.z, 0));
            Shader.SetGlobalVector(UpId, new Vector4(frame.Up.x, frame.Up.y, frame.Up.z, 0));
            Shader.SetGlobalVector(FocusId, new Vector4(focusWorld.x, focusWorld.y, focusWorld.z, Mathf.Max(.01f, visibleRadius)));
            Shader.SetGlobalFloat(StrengthId, 1);
            Visible = true;
        }

        /// <summary>Hides the build grid (strength 0); the other values stay as they were.</summary>
        public static void Hide()
        {
            Shader.SetGlobalFloat(StrengthId, 0);
            Visible = false;
        }

        // ------------------------------------------------------------------ robot zones

        /// <summary>
        /// Shows the robot zones: the own one green (<paramref name="valid"/>) or red, the zones of the other robots in
        /// <paramref name="taken"/> orange (<paramref name="ignoredOwner"/>, e.g. the robot being moved, is left out; null
        /// shows all), and the grid lines of the own zone's size within <paramref name="radius"/> metres around
        /// <paramref name="focus"/> (world space). Without an own zone only single fields are drawn. Call again when
        /// something changes or every frame.
        /// </summary>
        public static void ShowZones(in Matrix4x4 worldToPlanet, ZoneGrid grid, in RobotZone own, bool valid, ZoneLedger taken,
            object ignoredOwner, Vector3 focus, float radius)
        {
            if (grid == null)
            {
                HideZones();
                return;
            }
            Hide();
            Vector3 local = worldToPlanet.MultiplyPoint3x4(focus);
            int entries = PackZones(grid, in own, taken, ignoredOwner, zoneEdges, zoneInfos);
            Shader.SetGlobalVectorArray(ZoneEdgesId, zoneEdges);
            Shader.SetGlobalVectorArray(ZoneInfoId, zoneInfos);
            Shader.SetGlobalVector(ZoneFocusId, new Vector4(local.x, local.y, local.z, Mathf.Max(.01f, radius)));
            Vector2 lines = ZoneLines(grid, in own, local);
            Shader.SetGlobalVector(ZoneGridId, new Vector4(lines.x, lines.y, entries, valid ? 1 : 0));
            ZonesVisible = true;
        }

        /// <summary>Hides the robot zones (no entries); the build grid stays as it is.</summary>
        public static void HideZones()
        {
            Shader.SetGlobalVector(ZoneGridId, Vector4.zero);
            ZonesVisible = false;
        }

        /// <summary>
        /// Borders of a zone for the shader: tan of the angles u0, u1, v0, v1 seen from the planet's centre, i.e. the planes
        /// part along the face axis = tan · part along the face normal. The same numbers decide the zone of a cell.
        /// </summary>
        public static Vector4 ZoneEdges(ZoneGrid grid, in RobotZone zone) => new Vector4(
            (float)grid.Border(zone.Band, zone.U * zone.Side), (float)grid.Border(zone.Band, (zone.U + 1) * zone.Side),
            (float)grid.Border(zone.Band, zone.V * zone.Side), (float)grid.Border(zone.Band, (zone.V + 1) * zone.Side));

        /// <summary>Face of a zone for the shader: axis (0 x, 1 y, 2 z), sign of the face normal, strength.</summary>
        public static Vector4 ZoneInfo(in RobotZone zone, float strength) =>
            new Vector4(zone.Face >> 1, (zone.Face & 1) == 0 ? 1 : -1, strength, 0);

        /// <summary>Fields (x) and tiles of the own zone's size (y) along a face edge: the two kinds of grid lines.</summary>
        public static Vector2 ZoneLines(ZoneGrid grid, in RobotZone own, Vector3 focusLocal)
        {
            bool known = grid.IsValid(in own);
            int fields = grid.Fields(known ? own.Band : Mathf.Max(0, grid.BandAt(focusLocal.magnitude)));
            return new Vector2(fields, known ? fields / own.Side : fields);
        }

        /// <summary>
        /// Fills the shader arrays (length <see cref="ZoneEntries"/>): the own zone at index 0 (strength 0 without a valid
        /// one), then the zones of the ledger in its order without the ignored owner, up to <see cref="MaxOtherZones"/>.
        /// Returns the number of entries, at least 1. No allocation.
        /// </summary>
        public static int PackZones(ZoneGrid grid, in RobotZone own, ZoneLedger taken, object ignoredOwner, Vector4[] edges, Vector4[] infos)
        {
            bool known = grid.IsValid(in own);
            edges[0] = known ? ZoneEdges(grid, in own) : Vector4.zero;
            infos[0] = known ? ZoneInfo(in own, 1) : Vector4.zero;
            int count = 1;
            for (int i = 0; taken != null && i < taken.Count && count < ZoneEntries; i++)
            {
                if (ReferenceEquals(taken.Owner(i), ignoredOwner)) continue;
                var zone = taken.Zone(i);
                if (!grid.IsValid(in zone)) continue;
                edges[count] = ZoneEdges(grid, in zone);
                infos[count++] = ZoneInfo(in zone, !known || zone.Band == own.Band ? 1 : OtherBandStrength);
            }
            return count;
        }
    }
}
