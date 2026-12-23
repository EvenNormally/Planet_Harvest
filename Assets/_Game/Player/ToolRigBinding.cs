using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Player
{
    /// <summary>
    /// The parts a <see cref="ToolRig"/> moves on one model instance, resolved once with their rest pose and each
    /// channel's axis in the part's own frame. <see cref="Apply"/> puts every part where the rig says, starting from its
    /// rest pose each time (no drift, no allocations). Used in the hand (FieldEquipment) and for still images (review
    /// renders, icons), which show the rig's idle pose: parts that are hidden while held (scale 0) stay hidden there too.
    /// The model's preview animator is switched off, code drives the parts.
    /// </summary>
    public sealed class ToolRigBinding
    {
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private readonly ToolRigSpec spec;
        private readonly Transform[] parts;
        private readonly bool[] first;
        private readonly Quaternion[] restRotation;
        private readonly Vector3[] restPosition, restScale, localAxis, parentShift, scaleMask;
        private readonly Renderer[] renderers;
        /// <summary>Renderers of the lower detail levels of a glowing part (children "Part__L1", "Part__L2"), if the model has them.</summary>
        private readonly Renderer[] lowA, lowB;
        private MaterialPropertyBlock block;

        public ToolRigBinding(ToolRigSpec spec, Transform root)
        {
            this.spec = spec;
            foreach (var animator in root.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            int n = spec.Channels.Length;
            parts = new Transform[n];
            first = new bool[n];
            restRotation = new Quaternion[n];
            restPosition = new Vector3[n];
            restScale = new Vector3[n];
            localAxis = new Vector3[n];
            parentShift = new Vector3[n];
            scaleMask = new Vector3[n];
            renderers = new Renderer[n];
            lowA = new Renderer[n];
            lowB = new Renderer[n];
            for (int c = 0; c < n; c++)
            {
                var ch = spec.Channels[c];
                var part = ModelLibrary.Find(root, ch.Part);
                if (!part)
                {
                    Debug.LogWarning($"Werkzeug-Rig: Teil „{ch.Part}“ fehlt im Modell {root.name}.");
                    continue;
                }
                parts[c] = part;
                first[c] = System.Array.IndexOf(parts, part) == c;
                restRotation[c] = part.localRotation;
                restPosition[c] = part.localPosition;
                restScale[c] = part.localScale;
                Vector3 axis = ch.Axis.sqrMagnitude > 0 ? ch.Axis : Vector3.forward;
                localAxis[c] = Quaternion.Inverse(part.rotation) * root.TransformDirection(axis.normalized);
                parentShift[c] = part.parent.InverseTransformVector(root.TransformVector(axis));
                var mask = Quaternion.Inverse(part.rotation) * (root.rotation * axis);
                scaleMask[c] = new Vector3(Mathf.Abs(mask.x), Mathf.Abs(mask.y), Mathf.Abs(mask.z));
                renderers[c] = part.GetComponent<Renderer>();
                if (ch.Kind != RigKind.Glow) continue;
                var one = part.Find(part.name + "__L1");
                var two = part.Find(part.name + "__L2");
                if (one) lowA[c] = one.GetComponent<Renderer>();
                if (two) lowB[c] = two.GetComponent<Renderer>();
            }
        }

        private void SetGlow(Renderer renderer, float value)
        {
            if (!renderer) return;
            block ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetFloat(GlowId, value);
            renderer.SetPropertyBlock(block);
        }

        /// <summary>The rig's idle pose on a still model (review renders, icons).</summary>
        public static void ApplyIdle(ToolRigSpec spec, Transform root) => new ToolRigBinding(spec, root).Apply(new ToolRig(spec));

        public void Apply(ToolRig rig)
        {
            var channels = spec.Channels;
            for (int c = 0; c < channels.Length; c++)
            {
                var part = parts[c];
                if (!part) continue;
                if (first[c])
                {
                    part.localRotation = restRotation[c];
                    part.localPosition = restPosition[c];
                    part.localScale = restScale[c];
                }
                float v = rig.Value(c);
                switch (channels[c].Kind)
                {
                    case RigKind.Spin:
                    case RigKind.Swing:
                        part.localRotation *= Quaternion.AngleAxis(v, localAxis[c]);
                        break;
                    case RigKind.Slide:
                        part.localPosition += parentShift[c] * v;
                        break;
                    case RigKind.Scale:
                        var m = scaleMask[c];
                        float f = Mathf.Max(1e-4f, v) - 1;
                        part.localScale = Vector3.Scale(part.localScale, new Vector3(1 + m.x * f, 1 + m.y * f, 1 + m.z * f));
                        break;
                    case RigKind.Glow:
                        SetGlow(renderers[c], v);
                        SetGlow(lowA[c], v);
                        SetGlow(lowB[c], v);
                        break;
                }
            }
        }
    }
}
