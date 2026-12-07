using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Which zone a player means while aiming with a robot in hand (pure, ENTSCHEIDUNGEN.md #203). The zone stays until the
    /// aim leaves it clearly, so it never flickers between two tiles; aiming at a zone that is taken jumps to the free tile
    /// next to it, flush with the robot that works there.
    /// </summary>
    public static class ZoneSnap
    {
        /// <summary>The aim may leave the held tile by this share of its width before the next tile counts.</summary>
        public const float Hold = .15f;
        /// <summary>A free neighbour of a taken tile counts up to this sideways distance from the aim (m).</summary>
        public const float JumpReach = 5;
        /// <summary>How much the view direction decides between free neighbours (share of the tile width).</summary>
        private const float ViewShare = .35f;

        /// <summary>
        /// Zone under a planet-local ground point. Just above the border of two depth bands the zone below counts, so a new
        /// robot never gets a column with less than half a shell of rock. No zone inside the core shell.
        /// </summary>
        public static RobotZone Under(ZoneGrid grid, RobotSpec spec, Vector3 local, int side)
        {
            int band = grid.BandAt(local.magnitude - spec.Plan.Thickness * .5f);
            return band < 0 ? default : grid.ZoneIn(band, local, side);
        }

        /// <summary>
        /// The zone an aimed ground point stands for. <paramref name="held"/> is the zone shown so far (default = none),
        /// <paramref name="view"/> the planet-local view direction, <paramref name="ignore"/> the robot being moved.
        /// </summary>
        public static RobotZone Choose(ZoneGrid grid, RobotSpec spec, ZoneLedger ledger, in RobotZone held, Vector3 local, Vector3 view,
            int side, object ignore)
        {
            var aimed = Under(grid, spec, local, side);
            if (!aimed.Valid) return aimed;
            float width = grid.Width(in aimed, local.magnitude);
            var zone = held.Valid && held.Side == aimed.Side && held.Band == aimed.Band && grid.Distance(in held, local) <= Hold * width
                ? held : aimed;
            if (!ledger.Taken(in zone, ignore)) return zone;
            // The held tile was taken meanwhile (the robot just placed there), the one under the aim may be free.
            if (zone != aimed && !ledger.Taken(in aimed, ignore)) return aimed;
            var best = aimed;
            float lowest = float.MaxValue;
            Vector3 up = local.normalized, ahead = Vector3.ProjectOnPlane(view, up).normalized;
            for (int u = -1; u <= 1; u++)
            for (int v = -1; v <= 1; v++)
            {
                if (u == 0 && v == 0) continue;
                var next = grid.Neighbour(in aimed, u, v);
                if (!next.Valid || next == aimed || ledger.Taken(in next, ignore)) continue;
                float distance = grid.Distance(in next, local);
                if (distance > JumpReach) continue;
                Vector3 towards = Vector3.ProjectOnPlane(grid.Centre(in next) - up, up).normalized;
                float score = distance - ViewShare * width * Vector3.Dot(ahead, towards);
                if (score >= lowest) continue;
                lowest = score;
                best = next;
            }
            return best;
        }

        /// <summary>
        /// Where the robot stands in its zone: the aimed point, pulled in from the edge by half its body (at most a quarter
        /// of the tile). Planet-local, at the radius of the aim.
        /// </summary>
        public static Vector3 Stand(ZoneGrid grid, RobotSpec spec, in RobotZone zone, Vector3 local)
        {
            float width = Mathf.Max(grid.Width(in zone, local.magnitude), .01f);
            float margin = Mathf.Min(Mathf.Max(spec.BodySize.x, spec.BodySize.z) * .5f / width, .25f);
            return grid.Inside(in zone, local, margin);
        }
    }
}
