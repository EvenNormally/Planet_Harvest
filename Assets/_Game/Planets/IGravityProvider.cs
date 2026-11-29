using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Source of "down" for a walking body (ARCHITECTURE.md: IGravityProvider). The planet pulls radially towards its
    /// centre; the orbital station pulls towards its own deck and moves, so a provider also reports the velocity and
    /// turn of its reference frame. The player walks relative to that frame.
    /// </summary>
    public interface IGravityProvider
    {
        /// <summary>Unit vector pointing away from the ground at a world position.</summary>
        Vector3 Up(Vector3 position);

        /// <summary>Gravity acceleration of the given strength at a world position.</summary>
        Vector3 Acceleration(Vector3 position, float strength);

        /// <summary>Velocity of the reference frame at a world position (zero for a resting planet).</summary>
        Vector3 FrameVelocity(Vector3 position);

        /// <summary>Rotation of the reference frame during the last physics step (identity for a resting planet).</summary>
        Quaternion FrameTurn { get; }
    }

    /// <summary>Radial gravity towards a planet centre (constant magnitude, see <see cref="RadialGravity"/>).</summary>
    public sealed class PlanetGravity : IGravityProvider
    {
        private readonly Transform centre;

        public PlanetGravity(Transform centre) => this.centre = centre;

        public Vector3 Up(Vector3 position) => RadialGravity.Up(position, centre.position);

        public Vector3 Acceleration(Vector3 position, float strength) => RadialGravity.Acceleration(position, centre.position, strength);

        public Vector3 FrameVelocity(Vector3 position) => Vector3.zero;

        public Quaternion FrameTurn => Quaternion.identity;
    }
}
