using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>Where a crew member is. Values are save and network data: append only.</summary>
    public enum CrewLocation
    {
        Planet = 0,
        Station = 1
    }

    /// <summary>
    /// Teleporter pad: one at the landing base, one in the orbital station. Standing on it and pressing E sends the
    /// player to the other pad. The pad animates its hovering ring and flashes when someone arrives or leaves.
    /// </summary>
    public sealed class TeleportPad : MonoBehaviour
    {
        public const float Radius = 1.45f;
        /// <summary>Ring and status light of the teleporter built into the space elevator deck (model v5).</summary>
        public const string DeckRing = "SE_Teleporter_Ring", DeckLamp = "SE_Teleporter_Lamp";
        private Transform ring, lamp;
        private float flash, spin;
        private Material glow;
        public CrewLocation Location { get; private set; }

        /// <summary>
        /// Builds the pad. <paramref name="existing"/> reuses a pad that is part of a bigger model; its ring and status
        /// light are found by <paramref name="ringName"/> and <paramref name="lampName"/>.
        /// </summary>
        public void Assemble(CrewLocation location, ModelLibrary models, Material finish, Transform existing = null,
            string ringName = null, string lampName = "Statusleuchte")
        {
            Location = location;
            var model = existing ? existing : models ? models.Spawn(GameModel.TeleportPad, transform, finish) : null;
            ring = ModelLibrary.Find(model, ringName ?? (existing ? "TeleporterRing" : "Ring"));
            lamp = ModelLibrary.Find(model, lampName);
            if (!model)
            {
                FieldProps.Part(transform, "Plattform", PrimitiveType.Cylinder, Vector3.up * .1f, new Vector3(2.9f, .1f, 2.9f),
                    new Color(.13f, .6f, .62f), finish);
                ring = FieldProps.Part(transform, "Ring", PrimitiveType.Cylinder, Vector3.up * 1.6f, new Vector3(2.2f, .02f, 2.2f),
                    new Color(.72f, .42f, 1f), finish).transform;
            }
        }

        /// <summary>True if a world position stands on the pad (feet within the ring, body up to 2.5 m above).</summary>
        public bool Contains(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            return local.y > -.6f && local.y < 2.6f && new Vector2(local.x, local.z).sqrMagnitude < Radius * Radius;
        }

        /// <summary>World pose a traveller arrives at: centre of the pad, capsule centre 1.15 m above, facing <paramref name="look"/>.</summary>
        public Pose Arrival(Vector3 look)
        {
            Vector3 up = transform.up;
            Vector3 forward = Vector3.ProjectOnPlane(look, up);
            if (forward.sqrMagnitude < 1e-4f) forward = transform.forward;
            return new Pose(transform.position + up * 1.2f, Quaternion.LookRotation(forward.normalized, up));
        }

        public void Flash() => flash = 1;

        private void Update()
        {
            flash = Mathf.Max(0, flash - Time.deltaTime * 1.4f);
            spin += Time.deltaTime * (40 + 600 * flash);
            if (ring)
            {
                ring.localRotation = Quaternion.Euler(0, spin, 0);
                ring.localScale = Vector3.one * (1 + .25f * flash);
            }
            if (lamp) lamp.localScale = Vector3.one * (1 + .3f * Mathf.Sin(Time.time * 3) + flash);
        }
    }
}
