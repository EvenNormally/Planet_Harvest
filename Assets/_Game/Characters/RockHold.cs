using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// Where a climbing figure finds its rock (#571): a pose says only that a miner climbs, so every client looks for the
    /// face in its own terrain, turns the figure to it and moves it until hands and boots of the clip touch. Display only.
    /// </summary>
    public struct RockHold
    {
        /// <summary>Distance of the face from the figure's axis and height of the ceiling over its soles in the clips Climb and
        /// ClimbHang (Tools/Blender/charaktere/char_anims.py: CLIMB_WALL, HANG_CEILING), metres.</summary>
        public const float Wall = .375f, Ceiling = 2.2f;
        private const float Middle = 1.1f, Feet = .3f, Head = 1.8f, Reach = 1, LargestShift = .25f, ProbeSeconds = .1f;
        private const int Directions = 8;

        private Vector3 toward, wanted;
        private float nextProbe;
        private bool held;

        /// <summary>Way of the model from its place to the rock.</summary>
        public Vector3 Shift { get; private set; }

        /// <summary>Playback factor of a climbing clip made for <paramref name="clip"/> m/s.</summary>
        public static float Pace(float speed, float clip) => Mathf.Clamp(speed / clip, .3f, 1.4f);

        /// <summary>
        /// Attitude of the figure this frame; that of <paramref name="root"/> (origin at the soles) off the rock. Under a
        /// ceiling the miner lies on its back and goes head first, so it faces away from its <paramref name="velocity"/>.
        /// </summary>
        public Quaternion Step(BodyMode mode, Transform root, Vector3 velocity, float dt)
        {
            bool climbs = mode == BodyMode.Climb, hangs = mode == BodyMode.Hang;
            Vector3 up = root.up;
            if (!climbs && !hangs)
            {
                held = false;
                wanted = Vector3.zero;
            }
            else
            {
                if (!held)
                {
                    held = true;
                    toward = root.forward;
                    nextProbe = 0;
                }
                nextProbe -= dt;
                if (nextProbe <= 0)
                {
                    nextProbe = ProbeSeconds;
                    wanted = Vector3.zero;
                    Vector3 middle = root.position + up * Middle;
                    if (hangs)
                    {
                        if (Rock(middle, up, Ceiling - Middle + Reach, out var above)) wanted = up * Limit(above.distance + Middle - Ceiling);
                    }
                    else if (Face(middle, up, out var hit, out float distance))
                    {
                        Vector3 way = -Vector3.ProjectOnPlane(hit.normal, up);
                        if (way.sqrMagnitude > .01f) toward = way.normalized;
                        wanted = toward * Limit(distance - Wall);
                    }
                }
                Vector3 going = Vector3.ProjectOnPlane(velocity, up);
                if (hangs && going.sqrMagnitude > .25f) toward = -going.normalized;
            }
            Shift = Vector3.Lerp(Shift, wanted, 1 - Mathf.Exp(-dt * 10));
            Vector3 facing = Vector3.ProjectOnPlane(toward, up);
            return held && facing.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(facing, up) : root.rotation;
        }

        /// <summary>The face the figure already holds, else the nearest one around it.</summary>
        private bool Face(Vector3 middle, Vector3 up, out RaycastHit best, out float distance)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(toward, up).normalized;
            distance = 0;
            // At the edge above only the boots still have rock, at a ledge only the hands: the figure keeps its face.
            if (!Rock(middle, ahead, Reach, out best) && !Rock(middle + up * (Feet - Middle), ahead, Reach, out best) &&
                !Rock(middle + up * (Head - Middle), ahead, Reach, out best))
            {
                bool any = false;
                for (int i = 1; i < Directions; i++)
                    if (Rock(middle, Quaternion.AngleAxis(360f / Directions * i, up) * ahead, Reach, out var hit) && (!any || hit.distance < best.distance))
                    {
                        any = true;
                        best = hit;
                    }
                if (!any) return false;
            }
            distance = Vector3.ProjectOnPlane(best.point - middle, up).magnitude;
            return true;
        }

        private static float Limit(float shift) => Mathf.Clamp(shift, -LargestShift, LargestShift);

        private static bool Rock(Vector3 from, Vector3 way, float reach, out RaycastHit hit) =>
            Physics.Raycast(from, way, out hit, reach, PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore) &&
            hit.collider.GetComponentInParent<VoxelPlanet>();
    }
}
