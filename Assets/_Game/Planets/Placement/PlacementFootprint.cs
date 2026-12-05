using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    public enum FootprintShape { Rectangle, Circle }

    /// <summary>How a placed object is oriented: buildings stand on the radial planet up, small props follow the ground.</summary>
    public enum PlacementAlign { PlanetUp, SurfaceNormal }

    /// <summary>What happens when the ground below a placed object is mined away later (see DECISIONS.md).</summary>
    public enum UndergroundRule { Hover, KeepWithSupports, Remove }

    /// <summary>
    /// Ground footprint and placement rules of one placeable type. Sizes are local metres of the placed object
    /// (x right, z forward); for circles <see cref="Size"/>.x is the diameter.
    /// </summary>
    [Serializable]
    public sealed class PlacementFootprint
    {
        [SerializeField] private string id = "Objekt";
        [SerializeField] private FootprintShape shape = FootprintShape.Rectangle;
        [SerializeField] private Vector2 size = Vector2.one;
        [Tooltip("Freier Raum über dem Mittelpunkt (Höhlendecke, Tunnel).")]
        [SerializeField] private float clearance = 2.5f;
        [Tooltip("Maximale Neigung der ausgeglichenen Bodenebene in Grad.")]
        [SerializeField] private float maxSlope = 22;
        [Tooltip("So weit darf das Objekt in den höchsten Bodenpunkt einsinken (m).")]
        [SerializeField] private float sink = .12f;
        [SerializeField] private bool foundation = true;
        [Tooltip("Größter erlaubter Abstand vom Fuß bis zum tiefsten Bodenpunkt (m).")]
        [SerializeField] private float maxFoundation = 1.6f;
        [SerializeField] private PlacementAlign align = PlacementAlign.PlanetUp;
        [SerializeField] private UndergroundRule underground = UndergroundRule.Hover;
        [Tooltip("Höhe des Kollisionsquaders für die Überlappungsprüfung (m).")]
        [SerializeField] private float bodyHeight = 1.5f;

        public PlacementFootprint() { }

        public PlacementFootprint(string id, FootprintShape shape, Vector2 size, float maxSlope = 22, float maxFoundation = 1.6f,
            bool foundation = true, PlacementAlign align = PlacementAlign.PlanetUp, float clearance = 2.5f, float sink = .12f,
            float bodyHeight = 1.5f, UndergroundRule underground = UndergroundRule.Hover)
        {
            this.id = id;
            this.shape = shape;
            this.size = size;
            this.maxSlope = maxSlope;
            this.maxFoundation = maxFoundation;
            this.foundation = foundation;
            this.align = align;
            this.clearance = clearance;
            this.sink = sink;
            this.bodyHeight = bodyHeight;
            this.underground = underground;
        }

        public string Id => id;
        public FootprintShape Shape => shape;
        public Vector2 Size => size;
        public float Radius => size.x * .5f;
        public float Clearance => clearance;
        public float MaxSlope => maxSlope;
        public float Sink => sink;
        public bool Foundation => foundation;
        public float MaxFoundation => maxFoundation;
        public PlacementAlign Align => align;
        public UndergroundRule Underground => underground;
        public float BodyHeight => bodyHeight;
        /// <summary>Largest distance of a footprint point from its centre.</summary>
        public float Reach => shape == FootprintShape.Circle ? Radius : size.magnitude * .5f;

        /// <summary>
        /// Local (x, z) probe points: a grid of at most 2.5 m spacing over rectangles, centre plus rings over circles.
        /// Every footprint probes its centre exactly once: rectangles whose grid has no middle point (small ones that
        /// only probe their corners, e.g. 1×1, 1.8×1.8, 1.4×1.6 m) get it appended last, so a hole right under the
        /// middle is found. Fills <paramref name="points"/> (cleared first) and never allocates once the list has grown.
        /// </summary>
        public void SamplePoints(List<Vector2> points)
        {
            points.Clear();
            if (shape == FootprintShape.Circle)
            {
                float radius = Radius;
                points.Add(Vector2.zero);
                int rings = Mathf.Clamp(Mathf.CeilToInt(radius / 2.5f), 1, 6);
                for (int ring = 1; ring <= rings; ring++)
                {
                    float r = radius * ring / rings;
                    int count = Mathf.Clamp(Mathf.CeilToInt(2 * Mathf.PI * r / 2.5f), 6, 32);
                    for (int i = 0; i < count; i++)
                    {
                        float angle = (i + (ring % 2) * .5f) * 2 * Mathf.PI / count;
                        points.Add(new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * r);
                    }
                }
                return;
            }
            int columns = Mathf.Clamp(Mathf.CeilToInt(size.x / 2.5f), 1, 12);
            int rows = Mathf.Clamp(Mathf.CeilToInt(size.y / 2.5f), 1, 12);
            for (int i = 0; i <= columns; i++)
            for (int j = 0; j <= rows; j++)
                points.Add(new Vector2(Mathf.Lerp(-size.x, size.x, i / (float)columns) * .5f,
                    Mathf.Lerp(-size.y, size.y, j / (float)rows) * .5f));
            // With an even number of steps on both axes the grid already holds the exact centre (Lerp at t = 0.5 is 0).
            if (columns % 2 == 1 || rows % 2 == 1) points.Add(Vector2.zero);
        }
    }
}
