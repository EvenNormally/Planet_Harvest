using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Uniform gravity of a flat room (lobby): "down" is the room's own −up axis, whatever the room's orientation in
    /// the world. The room rests, so its frame neither moves nor turns.
    /// </summary>
    public sealed class FlatGravity : IGravityProvider
    {
        private readonly Transform room;

        public FlatGravity(Transform room) => this.room = room;

        public Vector3 Up(Vector3 position) => room.up;

        public Vector3 Acceleration(Vector3 position, float strength) => -room.up * strength;

        public Vector3 FrameVelocity(Vector3 position) => Vector3.zero;

        public Quaternion FrameTurn => Quaternion.identity;
    }
}
