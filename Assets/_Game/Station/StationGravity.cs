using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// Deck gravity of the orbital station: down is the station's local -Y everywhere aboard. The station is a moving
    /// frame (orbit plus slow turn); its pose of the previous and current physics step gives the carry velocity.
    /// </summary>
    public sealed class StationGravity : IGravityProvider
    {
        private readonly Transform frame;
        private Vector3 previousPosition, currentPosition;
        private Quaternion previousRotation = Quaternion.identity, currentRotation = Quaternion.identity;
        private float step = Time.fixedDeltaTime;

        public StationGravity(Transform frame)
        {
            this.frame = frame;
            previousPosition = currentPosition = frame.position;
            previousRotation = currentRotation = frame.rotation;
        }

        /// <summary>Called by the station after it moved for this physics step.</summary>
        public void Record(Vector3 position, Quaternion rotation, float deltaTime)
        {
            previousPosition = currentPosition;
            previousRotation = currentRotation;
            currentPosition = position;
            currentRotation = rotation;
            step = Mathf.Max(deltaTime, 1e-4f);
        }

        public Vector3 Up(Vector3 position) => currentRotation * Vector3.up;

        public Vector3 Acceleration(Vector3 position, float strength) => currentRotation * Vector3.down * strength;

        public Vector3 FrameVelocity(Vector3 position)
        {
            // Where would this point be now if it had been riding the deck during the last step?
            Vector3 local = Quaternion.Inverse(previousRotation) * (position - previousPosition);
            Vector3 carried = currentPosition + currentRotation * local;
            return (carried - position) / step;
        }

        public Quaternion FrameTurn => currentRotation * Quaternion.Inverse(previousRotation);

        public Transform Frame => frame;
    }
}
