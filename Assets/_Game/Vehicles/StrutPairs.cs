using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Struts of a model (ENTSCHEIDUNGEN.md #527): "Federbein&lt;N&gt;_Zylinder" hangs on the body, "Federbein&lt;N&gt;_Stange" on a
    /// part that moves against it, each with its origin in its joint. Every frame both halves look at each other, so the
    /// rod slides in the cylinder whatever moves the two parts; "Federbein&lt;N&gt;_Spirale" (spring or bellows, a child of the
    /// cylinder) is squeezed along the strut so that it keeps spanning its seats ("Federbein&lt;N&gt;_Sitz" on the rod marks the
    /// far one). Presentation only; no allocation per frame.
    /// </summary>
    public sealed class StrutPairs
    {
        private struct Strut
        {
            public Transform Cylinder, Rod, Holder;
            /// <summary>Rest direction from the cylinder's joint to the rod's, in the frame of each half's parent.</summary>
            public Vector3 CylinderAxis, RodAxis;
            public Quaternion CylinderTurn, RodTurn;
            /// <summary>Rest distance of the joints and rest length of the spring (world metres).</summary>
            public float Length, Span;
        }

        private readonly Strut[] struts;

        public int Count => struts.Length;

        private StrutPairs(Strut[] struts) => this.struts = struts;

        /// <summary>The struts of a model in its rest pose, or null without any.</summary>
        public static StrutPairs Create(Transform model)
        {
            if (!model) return null;
            Dictionary<string, Transform> byName = null;
            foreach (var child in model.GetComponentsInChildren<Transform>(true))
            {
                if (!child.name.StartsWith("Federbein", System.StringComparison.Ordinal)) continue;
                byName ??= new Dictionary<string, Transform>(System.StringComparer.Ordinal);
                if (!byName.ContainsKey(child.name)) byName.Add(child.name, child);
            }
            if (byName == null) return null;
            var found = new List<Strut>();
            for (int n = 0; byName.TryGetValue("Federbein" + n + "_Zylinder", out var cylinder); n++)
            {
                if (!byName.TryGetValue("Federbein" + n + "_Stange", out var rod) || !cylinder.parent || !rod.parent) continue;
                Vector3 line = rod.position - cylinder.position;
                float length = line.magnitude;
                if (length < 1e-4f) continue;
                Vector3 axis = line / length;
                var strut = new Strut
                {
                    Cylinder = cylinder, Rod = rod, Length = length,
                    CylinderAxis = cylinder.parent.InverseTransformDirection(axis), RodAxis = rod.parent.InverseTransformDirection(axis),
                    CylinderTurn = cylinder.localRotation, RodTurn = rod.localRotation
                };
                if (byName.TryGetValue("Federbein" + n + "_Spirale", out var spring))
                {
                    string holderName = "Federbein" + n + "_Halter";
                    // A model that was bound before keeps its holder.
                    bool held = spring.parent && spring.parent != cylinder && spring.parent.parent == cylinder && spring.parent.name == holderName;
                    Vector3 far = byName.TryGetValue("Federbein" + n + "_Sitz", out var seat) ? seat.position : rod.position;
                    strut.Span = held || spring.parent == cylinder ? Vector3.Dot(far - spring.position, axis) : 0;
                    if (held) strut.Holder = spring.parent;
                    else if (strut.Span > 1e-4f)
                    {
                        // A transform scales along its own axes only: a holder with its y along the strut carries the spring.
                        // It takes the spring's place among the cylinder's children: the order of the parts stays what the
                        // model has (the assembly pairs the parts of two copies by their order).
                        var holder = new GameObject(holderName).transform;
                        int place = spring.GetSiblingIndex();
                        holder.SetParent(cylinder, false);
                        holder.SetPositionAndRotation(spring.position, Quaternion.FromToRotation(Vector3.up, axis));
                        holder.SetSiblingIndex(place);
                        spring.SetParent(holder, true);
                        strut.Holder = holder;
                    }
                }
                found.Add(strut);
            }
            return found.Count > 0 ? new StrutPairs(found.ToArray()) : null;
        }

        /// <summary>Call it after everything else has moved the parts of this frame.</summary>
        public void Aim()
        {
            for (int i = 0; i < struts.Length; i++)
            {
                ref var s = ref struts[i];
                if (!s.Cylinder || !s.Rod) continue;
                Vector3 line = s.Rod.position - s.Cylinder.position;
                float length = line.magnitude;
                if (length < 1e-5f) continue;
                Vector3 axis = line / length;
                s.Cylinder.localRotation = Turn(s.CylinderAxis, s.Cylinder.parent.InverseTransformDirection(axis)) * s.CylinderTurn;
                s.Rod.localRotation = Turn(s.RodAxis, s.Rod.parent.InverseTransformDirection(axis)) * s.RodTurn;
                if (s.Holder) s.Holder.localScale = new Vector3(1, Squeeze(s.Length, length, s.Span), 1);
            }
        }

        /// <summary>The turn that brings a half from its rest direction to where the other joint is now (the shortest one, no twist).</summary>
        public static Quaternion Turn(Vector3 rest, Vector3 now) => Quaternion.FromToRotation(rest, now);

        /// <summary>
        /// Length of the spring as a share of its rest length when the joints are <paramref name="now"/> apart instead of
        /// <paramref name="rest"/>: both seats keep their distance to their joints. Never below a fifth (coil on coil).
        /// </summary>
        public static float Squeeze(float rest, float now, float span) => span > 1e-5f ? Mathf.Clamp((span + now - rest) / span, .2f, 3) : 1;
    }
}
