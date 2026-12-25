using System;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// A box standing in the frame of a build site, planet-local in double precision (<see cref="FrameBoxes"/>): what a
    /// building or a construction part fills.
    /// </summary>
    public readonly struct FrameBox
    {
        /// <summary>Centre and the unit axes; the half sizes run along them.</summary>
        internal readonly D3 Centre, X, Y, Z;
        internal readonly double HalfX, HalfY, HalfZ;

        internal FrameBox(D3 centre, D3 x, D3 y, D3 z, double halfX, double halfY, double halfZ)
        {
            Centre = centre;
            X = x;
            Y = y;
            Z = z;
            HalfX = Math.Max(0, halfX);
            HalfY = Math.Max(0, halfY);
            HalfZ = Math.Max(0, halfZ);
        }

        internal D3 Axis(int i) => i == 0 ? X : i == 1 ? Y : Z;

        /// <summary>Half the length of the box's shadow on a direction.</summary>
        internal double Shadow(D3 axis) =>
            HalfX * Math.Abs(D3.Dot(X, axis)) + HalfY * Math.Abs(D3.Dot(Y, axis)) + HalfZ * Math.Abs(D3.Dot(Z, axis));
    }

    /// <summary>
    /// Overlap of things standing in different build sites (pure, no allocation). Cells and levels only compare within one
    /// site; since every construction has a frame of its own that may overlap other sites, a part and a building of two
    /// sites compare as oriented boxes: separating axes, in double precision without trigonometry, so host and guest agree.
    /// </summary>
    public static class FrameBoxes
    {
        /// <summary>Every side of a box is taken in by this much (metres): what only touches does not overlap.</summary>
        public const float Shrink = .05f;

        /// <summary>
        /// Box standing upright to the site plane (construction parts, buildings on a deck): plane coordinates in metres
        /// along the site's right and tangent, heights above its tangent plane.
        /// </summary>
        public static FrameBox Upright(in BuildSite site, double x0, double y0, double x1, double y1, double bottom, double top)
        {
            var frame = new SiteFrame(site);
            return new FrameBox(frame.Point((x0 + x1) * .5, (y0 + y1) * .5, (bottom + top) * .5), frame.Right, frame.Up, frame.Tangent,
                (x1 - x0) * .5 - Shrink, (top - bottom) * .5 - Shrink, (y1 - y0) * .5 - Shrink);
        }

        /// <summary>
        /// Box of a building on natural ground: its foot lies in the site like an upright one, but the body stands radially
        /// at its own place (<c>BuildRules.GridPose</c>).
        /// </summary>
        public static FrameBox Radial(in BuildSite site, double x0, double y0, double x1, double y1, double foot, double height)
        {
            var frame = new SiteFrame(site);
            D3 stand = frame.Point((x0 + x1) * .5, (y0 + y1) * .5, foot);
            double distance = stand.Length;
            D3 up = distance > 1e-9 ? stand / distance : frame.Up;
            D3 forward = SiteFrame.Perpendicular(frame.Tangent, up);
            return new FrameBox(stand + up * (height * .5), D3.Cross(up, forward), up, forward,
                (x1 - x0) * .5 - Shrink, height * .5 - Shrink, (y1 - y0) * .5 - Shrink);
        }

        /// <summary>True if two boxes overlap (separating axis test: the 3 + 3 faces and the 9 pairs of edges).</summary>
        public static bool Overlap(in FrameBox a, in FrameBox b)
        {
            D3 offset = b.Centre - a.Centre;
            double reach = a.HalfX + a.HalfY + a.HalfZ + b.HalfX + b.HalfY + b.HalfZ;
            if (D3.Dot(offset, offset) >= reach * reach) return false;
            for (int i = 0; i < 3; i++)
                if (Apart(a, b, offset, a.Axis(i)) || Apart(a, b, offset, b.Axis(i))) return false;
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                D3 axis = D3.Cross(a.Axis(i), b.Axis(j));
                // (Almost) parallel edges span no direction of their own: the faces have decided already.
                if (D3.Dot(axis, axis) > 1e-9 && Apart(a, b, offset, axis)) return false;
            }
            return true;
        }

        private static bool Apart(in FrameBox a, in FrameBox b, D3 offset, D3 axis) =>
            Math.Abs(D3.Dot(offset, axis)) >= a.Shadow(axis) + b.Shadow(axis);
    }
}
