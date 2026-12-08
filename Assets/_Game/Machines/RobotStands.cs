using System;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Where a robot stands while it works a piece, in shares of its zone's tile (0/0 and 1/1 are opposite corners), the
    /// direction it faces there and the borders of the piece.
    /// </summary>
    public readonly struct RobotPlace
    {
        public readonly float U, V, FaceU, FaceV;
        public readonly float LowU, HighU, LowV, HighV;

        public RobotPlace(float u, float v, float faceU, float faceV, float lowU, float highU, float lowV, float highV)
        {
            U = u;
            V = v;
            FaceU = faceU;
            FaceV = faceV;
            LowU = lowU;
            HighU = highU;
            LowV = lowV;
            HighV = highV;
        }
    }

    /// <summary>
    /// Choice of the standing places (pure). A piece disappears at once when it is done, so no robot stands on the piece it
    /// cuts: walkers stand in the next row, which still carries them, and only for the last row of a shell on the floor of the
    /// row before. The sweeper follows the plough line on the fresh floor behind its piece and mills the face in front of it;
    /// the first piece of a row it cuts from the row before, which makes the turn at the end of a row a wide curve.
    /// Every place keeps the body inside the zone.
    /// </summary>
    public static class RobotStands
    {
        /// <param name="widthU">Width of the whole tile along its two axes at the working height (m).</param>
        public static RobotPlace Find(in ZonePlan plan, in RobotZone zone, int piece, float widthU, float widthV, RobotStyle style)
        {
            int edge = plan.Edge(in zone);
            piece = Mathf.Clamp(piece, 0, edge * edge - 1);
            plan.Place(in zone, piece, out int column, out int row);
            float share = 1f / edge, u = (column + .5f) * share, v = (row + .5f) * share;
            float pieceU = widthU * share, pieceV = widthV * share, faceU = 0, faceV;
            int along = (row & 1) == 0 ? 1 : -1, done = piece - row * edge;
            float lowU = column * share, lowV = row * share;
            if (style.Tracked && done > 0)
            {
                faceU = along;
                faceV = 0;
                u -= along * (pieceU * .5f + style.Front) / widthU;
            }
            else
            {
                // +1: the robot stands behind the piece as seen along the rows still to come.
                int side = style.Tracked ? (row > 0 ? -1 : 1) : row < edge - 1 ? 1 : -1;
                faceV = -side;
                v += side * (pieceV * .5f + style.Front) / widthV;
                if (!style.Tracked)
                {
                    // Small zones are worked from near their middle; in long rows the robot goes ahead of the work.
                    u = Mathf.Lerp(u, .5f, edge <= 2 ? style.Pull : 0);
                    if (done < edge - 1 && edge > 2) u += along * Mathf.Min(style.Lead / widthU, share * .5f);
                }
            }
            return new RobotPlace(Inside(u, style.Margin / widthU), Inside(v, style.Margin / widthV), faceU, faceV,
                lowU, lowU + share, lowV, lowV + share);
        }

        private static float Inside(float share, float margin) => margin >= .5f ? .5f : Mathf.Clamp(share, margin, 1 - margin);

        /// <summary>Widths of a tile along its two axes at a radius (m).</summary>
        public static void Widths(ZoneGrid grid, in RobotZone zone, float radius, out float widthU, out float widthV)
        {
            widthU = Mathf.Max(.5f, Arc(grid.Direction(in zone, 0, .5f), grid.Direction(in zone, 1, .5f)) * radius);
            widthV = Mathf.Max(.5f, Arc(grid.Direction(in zone, .5f, 0), grid.Direction(in zone, .5f, 1)) * radius);
        }

        private static float Arc(Vector3 a, Vector3 b) => Mathf.Atan2(Vector3.Cross(a, b).magnitude, Vector3.Dot(a, b));

        /// <summary>Share of the tile a planet-local point lies over (the inverse of <see cref="ZoneGrid.Direction"/>); 0 … 1 inside.</summary>
        public static void Share(ZoneGrid grid, in RobotZone zone, Vector3 local, out float u, out float v)
        {
            ZoneGrid.Split(zone.Face, local.x, local.y, local.z, out double major, out double a, out double b);
            double cells = grid.Fields(zone.Band);
            u = (float)(At(a, major) * cells / zone.Side - zone.U);
            v = (float)(At(b, major) * cells / zone.Side - zone.V);
        }

        private static double At(double minor, double major) => (Math.Atan2(minor, Math.Max(major, 1e-6)) / (Math.PI * .25) + 1) * .5;

        /// <summary>Level direction along the tile's axes at a point of the tile.</summary>
        public static Vector3 Facing(ZoneGrid grid, in RobotZone zone, float u, float v, float faceU, float faceV)
        {
            Vector3 here = grid.Direction(in zone, u, v);
            return RobotIk.Level(grid.Direction(in zone, u + faceU * .05f, v + faceV * .05f) - here, here);
        }
    }
}
