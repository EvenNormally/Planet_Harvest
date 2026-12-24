using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Visible material flow at the cannon: small material samples (Blender resource models) fly in a tractor-beam
    /// arc from the intake hopper to the container of their stage or, when sold on the spot, to the buyer hatch. Driven
    /// only by observed state changes (container fill, sale totals), so host and replicas show the same.
    /// Instances are pooled per material; nothing is allocated per frame.
    /// </summary>
    public sealed class CargoStream : MonoBehaviour
    {
        public const float FlightSeconds = .85f;
        private const int MaxFlying = 48;

        private struct Flight
        {
            public Transform Lump;
            public MaterialId Material;
            public Vector3 From, To, Lift;
            public float Start;
            public Transform Target;
        }

        private readonly List<Flight> flights = new List<Flight>(MaxFlying);
        private readonly Dictionary<MaterialId, Stack<Transform>> pool = new Dictionary<MaterialId, Stack<Transform>>();
        private ModelLibrary models;
        private Material finish;

        /// <summary>Number of samples in the air (tests, screenshots).</summary>
        public int Flying => flights.Count;

        public void Initialize(ModelLibrary library, Material material)
        {
            models = library;
            finish = material;
        }

        /// <summary>
        /// Sends <paramref name="count"/> samples from a world point to a moving target (container or buyer hatch), one
        /// after another. <paramref name="up"/> is the local planet up for the arc.
        /// </summary>
        public void Send(MaterialId material, Vector3 from, Transform target, Vector3 targetOffset, Vector3 up, int count) =>
            Send(material, from, target, targetOffset, up, count, 1);

        /// <summary>As above, with the height of the arc as a share of the usual one (short ways under a boom: flatter).</summary>
        public void Send(MaterialId material, Vector3 from, Transform target, Vector3 targetOffset, Vector3 up, int count, float arc)
        {
            for (int i = 0; i < count && flights.Count < MaxFlying; i++)
            {
                var lump = Take(material);
                if (!lump) return;
                Vector3 to = target ? target.TransformPoint(targetOffset) : from;
                flights.Add(new Flight
                {
                    Lump = lump, Material = material, From = from, To = targetOffset, Target = target,
                    Lift = up * ((1.6f + .25f * Vector3.Distance(from, to)) * arc), Start = Time.time + i * .11f
                });
                lump.gameObject.SetActive(false);
            }
        }

        private Transform Take(MaterialId material)
        {
            if (pool.TryGetValue(material, out var stack) && stack.Count > 0) return stack.Pop();
            var prefab = models ? models.Resource(material) : null;
            Transform lump = prefab ? ModelLibrary.Spawn(prefab, transform, finish) : null;
            if (!lump)
            {
                lump = FieldProps.Part(transform, "Materialprobe", PrimitiveType.Sphere, Vector3.zero, Vector3.one * .4f,
                    IconColor(material), finish).transform;
                Destroy(lump.GetComponent<Collider>());
            }
            lump.name = "Materialstrom " + material;
            return lump;
        }

        private static Color IconColor(MaterialId material) => (Color)UI.IconKit.MaterialColor(material);

        private void Release(Flight flight)
        {
            flight.Lump.gameObject.SetActive(false);
            if (!pool.TryGetValue(flight.Material, out var stack)) pool[flight.Material] = stack = new Stack<Transform>();
            stack.Push(flight.Lump);
        }

        private void LateUpdate()
        {
            float now = Time.time;
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var flight = flights[i];
                float t = (now - flight.Start) / FlightSeconds;
                if (t < 0) continue;
                if (t >= 1 || !flight.Target)
                {
                    Release(flight);
                    flights.RemoveAt(i);
                    continue;
                }
                Vector3 to = flight.Target.TransformPoint(flight.To);
                // Quadratic arc over the walkway; the sample shrinks into the container at the end.
                Vector3 control = (flight.From + to) * .5f + flight.Lift;
                float u = 1 - t;
                Vector3 position = u * u * flight.From + 2 * u * t * control + t * t * to;
                var lump = flight.Lump;
                if (!lump.gameObject.activeSelf) lump.gameObject.SetActive(true);
                lump.position = position;
                lump.rotation = Quaternion.Euler(now * 220 + i * 40, now * 160 + i * 70, 0);
                // Samples are ~0.5 m models: grow to ~0.65 m in flight, shrink into the container.
                lump.localScale = Vector3.one * (1.05f * Mathf.Sin(Mathf.PI * Mathf.Lerp(.15f, 1, t)) + .25f);
            }
        }
    }
}
