using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The order in which the shutters of the cupola open (pure): the hatch at the top first, carrying the cover of the middle
    /// pane with it, then round the dome in pairs down to the lowest one. Shutting is the same way back.
    /// </summary>
    public static class StationShutterRules
    {
        /// <summary>Place of a shutter in the order, by the number of its window (0 = the middle pane, 1–6 round it, 2 at the top).</summary>
        private static readonly int[] Rank = { 0, 1, 0, 1, 2, 3, 2 };
        /// <summary>Share of the whole movement one shutter takes, and by how much each next pair starts later.</summary>
        public const float Way = .5f, Step = (1 - Way) / 3;
        /// <summary>Seconds the whole dome takes to open or shut, and the lever of its switch to fall over.</summary>
        public const float Seconds = 3.3f, LeverSeconds = .22f;
        /// <summary>Turn of the lever (degrees about its local x): up = open, this far down = shut.</summary>
        public const float LeverThrow = 80;

        /// <summary>How far shutter <paramref name="index"/> is open (0 shut … 1 open, eased) while the whole dome is at <paramref name="open"/>.</summary>
        public static float Share(int index, float open)
        {
            if (float.IsNaN(open)) return 1;
            float start = Rank[Mathf.Clamp(index, 0, Rank.Length - 1)] * Step;
            float t = Mathf.Clamp01((Mathf.Clamp01(open) - start) / Way);
            return t * t * (3 - 2 * t);
        }
    }

    /// <summary>
    /// The shutters of the cupola. The parts of the model (<c>ST_Shutter_NN</c>, numbered as their windows) rest open; their edge
    /// anchor (<c>ST_ShutterEdge_NN</c>) sits on the free edge and its +z is the direction of the shutter when it is shut, so
    /// hinge axis and angle come from the model. A model without them gets plain plates before its panes. Only a picture:
    /// nothing is saved, sent or solid. No allocation while they move.
    /// </summary>
    internal sealed class StationShutters
    {
        private readonly Transform[] parts;
        private readonly Quaternion[] open, shut;
        /// <summary>Full size of the plates of the stand-in; null for the shutters of the model.</summary>
        private readonly Vector3[] plates;
        private float shown = 1;

        private StationShutters(int count, bool standIn)
        {
            parts = new Transform[count];
            open = new Quaternion[count];
            shut = new Quaternion[count];
            if (standIn) plates = new Vector3[count];
        }

        /// <summary>True when the parts of the model move, false for the plates of the stand-in.</summary>
        public bool FromModel => plates == null;

        /// <summary>The shutters of a layout; plates under <paramref name="root"/> when its model has none, null without windows of a model.</summary>
        public static StationShutters Create(StationLayout layout, Transform root, Material finish)
        {
            if (!layout.FromModel) return null;
            int count = StationLayout.WindowCount;
            bool complete = true;
            for (int i = 0; i < count; i++) complete &= layout.Shutters[i] && layout.ShutterEdges[i];
            var made = new StationShutters(count, !complete);
            if (complete)
                for (int i = 0; i < count; i++)
                {
                    Transform part = layout.Shutters[i], edge = layout.ShutterEdges[i], parent = part.parent;
                    made.parts[i] = part;
                    made.open[i] = part.localRotation;
                    Vector3 now = parent.InverseTransformPoint(edge.position) - part.localPosition;
                    made.shut[i] = Quaternion.FromToRotation(now, parent.InverseTransformDirection(edge.forward)) * part.localRotation;
                }
            else
            {
                // The panes lie side by side, so their distance from the middle one tells their size.
                float apart = Vector3.Distance(layout.Windows[0].position, layout.Windows[1].position);
                for (int i = 0; i < count; i++)
                {
                    var pane = layout.Windows[i];
                    made.plates[i] = i == 0 ? new Vector3(1.6f * apart, 1.6f * apart, .04f) : new Vector3(1.4f * apart, .75f * apart, .04f);
                    var plate = Art.FieldProps.Part(root, "Kuppelklappe " + (i + 1), PrimitiveType.Cube, pane.position + pane.rotation * Vector3.forward * .2f,
                        made.plates[i], new Color(.77f, .79f, .8f), finish).transform;
                    plate.localRotation = pane.rotation;
                    plate.gameObject.SetActive(false);
                    made.parts[i] = plate;
                }
            }
            return made;
        }

        /// <summary>Puts all shutters where they are while the dome is at <paramref name="wanted"/> (0 shut … 1 open).</summary>
        public void Set(float wanted)
        {
            wanted = float.IsNaN(wanted) ? 1 : Mathf.Clamp01(wanted);
            if (wanted == shown) return;
            shown = wanted;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (!part) continue;
                float share = StationShutterRules.Share(i, wanted);
                if (plates == null)
                {
                    part.localRotation = Quaternion.Slerp(shut[i], open[i], share);
                    continue;
                }
                bool there = share < 1;
                if (part.gameObject.activeSelf != there) part.gameObject.SetActive(there);
                if (there) part.localScale = new Vector3(plates[i].x, plates[i].y * (1 - share), plates[i].z);
            }
        }
    }
}
