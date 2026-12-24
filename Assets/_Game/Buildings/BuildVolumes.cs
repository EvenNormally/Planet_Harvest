using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Volumes in the frame of a build site (pure): a cell rectangle times a vertical interval of heights above the
    /// site's tangent plane. Used to let grid buildings and construction modules share a site in several storeys.
    /// Intervals are open: volumes that only touch (a plate whose top is the foot of a building above it, a plate laid on
    /// top of a 4 m wall) do not overlap.
    /// </summary>
    public static class BuildVolumes
    {
        /// <summary>Overlaps shorter than this (metres) count as touching (float round trips of saved heights).</summary>
        public const float Epsilon = 1e-3f;

        /// <summary>
        /// True if two cell rectangles overlap (empty rectangles overlap nothing) and their open vertical intervals
        /// [<paramref name="a0"/>, <paramref name="a1"/>] and [<paramref name="b0"/>, <paramref name="b1"/>] overlap by
        /// more than <see cref="Epsilon"/>.
        /// </summary>
        public static bool Overlap(RectInt a, float a0, float a1, RectInt b, float b0, float b1) =>
            BuildingLedger.Overlaps(a, b) && Intervals(a0, a1, b0, b1);

        /// <summary>True if the open intervals overlap by more than <see cref="Epsilon"/>.</summary>
        public static bool Intervals(float a0, float a1, float b0, float b1) => a0 < b1 - Epsilon && b0 < a1 - Epsilon;

        /// <summary>
        /// Vertical interval of a grid building of <paramref name="kind"/> standing with its foot at <paramref name="foot"/>
        /// (height above the site's tangent plane): [foot, foot + <see cref="BuildingModels.BodyHeight"/>].
        /// </summary>
        public static void Interval(BuildingKind kind, float foot, out float bottom, out float top)
        {
            bottom = foot;
            top = foot + BuildingModels.BodyHeight(kind);
        }

        /// <summary>Vertical interval of a standing building (foot and kind of the building).</summary>
        public static void Interval(Building building, out float bottom, out float top)
        {
            if (building == null)
            {
                bottom = top = 0;
                return;
            }
            Interval(building.Kind, building.Foot, out bottom, out top);
        }

        /// <summary>
        /// The same volume as a planet-local box, to compare with things of another site: upright in the site frame on a
        /// deck, radial on natural ground, like the building's pose (<see cref="BuildRules.TryPose"/>).
        /// </summary>
        public static FrameBox Box(in BuildSite site, BuildingKind kind, RectInt cells, float foot, bool onDeck)
        {
            const float cell = SurfaceGrid.CellSize;
            Interval(kind, foot, out float bottom, out float top);
            return onDeck
                ? FrameBoxes.Upright(site, cells.xMin * cell, cells.yMin * cell, cells.xMax * cell, cells.yMax * cell, bottom, top)
                : FrameBoxes.Radial(site, cells.xMin * cell, cells.yMin * cell, cells.xMax * cell, cells.yMax * cell, foot, top - bottom);
        }

        /// <summary>Box of a standing building.</summary>
        public static FrameBox Box(in BuildSite site, Building building) =>
            Box(site, building.Kind, building.Occupied, building.Foot, building.OnDeck);
    }
}
