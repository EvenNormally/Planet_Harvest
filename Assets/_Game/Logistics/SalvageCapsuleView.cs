using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Display of the salvage capsules (Plan 3.4): a pool of simple floating bodies that follows
    /// <see cref="SalvageCapsules"/>. The pool is only rebuilt when the capsules' <see cref="SalvageCapsules.Revision"/>
    /// changes; every frame just moves the shown bodies (bobbing, slow spin), without allocation. "Up" is radial from the
    /// planet centre. The bodies have no colliders, so they never block placements, players or raycasts; E finds a
    /// capsule by distance (<c>EarthMining.CapsuleReach</c>). Host and guest show the same (replicated) list.
    /// </summary>
    public sealed class SalvageCapsuleView : MonoBehaviour
    {
        /// <summary>Height of a capsule's centre above its drop point, along the radial up (m).</summary>
        public const float Hover = 1.1f;
        private const float BobHeight = .12f, BobSpeed = 1.7f, SpinDegrees = 35;
        private static readonly Color Shell = new Color(.98f, .6f, .16f), Band = new Color(.62f, .38f, .95f),
            Cap = new Color(.17f, .24f, .27f);

        private readonly List<Transform> pool = new List<Transform>();
        private VoxelPlanet planet;
        private SalvageCapsules capsules;
        private Material finish;
        private int shownRevision = -1, shown;

        public void Initialize(VoxelPlanet planet, SalvageCapsules capsules)
        {
            this.planet = planet;
            this.capsules = capsules;
            finish = FieldProps.Finish();
        }

        /// <summary>World point where a capsule dropped at the planet-local <paramref name="local"/> floats.</summary>
        public static Vector3 FloatPoint(Transform planet, Vector3 local)
        {
            float distance = local.magnitude;
            Vector3 up = distance > 1e-4f ? local / distance : Vector3.up;
            return planet.TransformPoint(local + up * Hover);
        }

        private void LateUpdate()
        {
            if (capsules == null || planet == null) return;
            if (shownRevision != capsules.Revision) Rebuild();
            if (shown == 0) return;
            var frame = planet.transform;
            Vector3 centre = frame.position;
            float time = Time.time;
            for (int i = 0; i < shown; i++)
            {
                Vector3 rest = FloatPoint(frame, capsules.Position(i));
                Vector3 up = (rest - centre).normalized;
                // Each capsule bobs with its own phase (from its id), so a row of capsules does not move in lockstep.
                float phase = capsules.Id(i) * .73f;
                var body = pool[i];
                body.position = rest + up * (Mathf.Sin(time * BobSpeed + phase) * BobHeight);
                body.rotation = Quaternion.AngleAxis(time * SpinDegrees + phase * 57.3f, up) * Quaternion.FromToRotation(Vector3.up, up);
            }
        }

        /// <summary>Shows one body per capsule (the pool only grows); unused bodies are hidden.</summary>
        private void Rebuild()
        {
            shownRevision = capsules.Revision;
            shown = capsules.Count;
            while (pool.Count < shown) pool.Add(CreateBody());
            for (int i = 0; i < pool.Count; i++)
                if (pool[i].gameObject.activeSelf != i < shown) pool[i].gameObject.SetActive(i < shown);
        }

        private Transform CreateBody()
        {
            var body = new GameObject("Frachtkapsel").transform;
            body.SetParent(transform, false);
            // Parts of FieldProps carry no collider.
            FieldProps.Part(body, "Huelle", PrimitiveType.Capsule, Vector3.zero, new Vector3(.75f, .5f, .75f), Shell, finish);
            FieldProps.Part(body, "Band", PrimitiveType.Cylinder, Vector3.zero, new Vector3(.82f, .06f, .82f), Band, finish);
            FieldProps.Part(body, "Deckel", PrimitiveType.Cylinder, Vector3.up * .5f, new Vector3(.32f, .05f, .32f), Cap, finish);
            body.gameObject.SetActive(false);
            return body;
        }

        private void OnDestroy()
        {
            if (finish) Destroy(finish);
        }
    }
}
