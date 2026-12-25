using System.Collections.Generic;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// #532: the shaft of the orbital cannon as it stands on the planet. The cannon has no legs; it rides down this shaft to
    /// the planet heart. The model holds one repeatable piece (SE_Shaft_Segment) and the anchor on the heart
    /// (SE_Shaft_Foot); this class stacks copies of the piece from the top of the shaft at the landing down into the heart,
    /// fixed to the planet, and cuts the stack where the platform stands (rules in <see cref="ShaftPlan"/>).
    ///
    /// The piece the platform's cut crosses gets a mesh of its own whose vertices above the cut are pressed flat onto the
    /// cut plane; the plane lies inside the hub, so the cut is never seen. The lowest piece is cut the same way inside the
    /// heart. Display and a body only: nothing is saved or sent, mining and booking never ask the shaft.
    /// </summary>
    public sealed class CannonShaft
    {
        public const string RootName = "Schaft", BodyName = "COL_Shaft";
        /// <summary>More pieces than any planet needs: a broken measure must not flood the scene.</summary>
        public const int MostPieces = 160;

        private sealed class Level
        {
            public Mesh Shared, Head, Tail;
            public Vector3[] Rest, Moved;
        }

        private readonly Transform root;
        private readonly Transform[] pieces;
        private readonly MeshFilter[][] filters;
        private readonly Level[] levels;
        private readonly Transform foot;
        private readonly CapsuleCollider body;
        private readonly float segment, top, heartTop, tailCut, unit;
        private int shownHead = -1;
        private float shownCut = float.NaN;
        private bool footShown = true;

        /// <summary>Pieces of the whole shaft, from its top at the landing down into the heart.</summary>
        public int Count => pieces.Length;
        /// <summary>Pieces that still show after the last <see cref="Apply"/> (the rest went into the hub).</summary>
        public int Showing => Mathf.Max(0, pieces.Length - Mathf.Max(0, shownHead));
        /// <summary>Length of one piece and of the shaft between heart and platform (m).</summary>
        public float Segment => segment;
        public float Standing { get; private set; }
        public Transform Root => root;
        public Collider Body => body;
        public Transform Foot => foot;

        /// <summary>The anchor on the heart; the finale hides it when the heart is torn loose.</summary>
        public bool FootShown
        {
            get => footShown;
            set
            {
                footShown = value;
                if (foot && foot.gameObject.activeSelf != value) foot.gameObject.SetActive(value);
            }
        }

        /// <summary>
        /// Builds the shaft for a cannon that stands at its landing pose. Null when the model has no shaft or the heart is
        /// not below it.
        /// </summary>
        public static CannonShaft Build(SpaceElevatorRig rig, Transform planet, float heartRadius)
        {
            if (rig == null || !planet || !rig.ShaftSegment || rig.ShaftSegmentLength <= 0) return null;
            if (!rig.ShaftSegment.GetComponent<MeshFilter>()) return null;
            var shaft = new CannonShaft(rig, planet, heartRadius);
            return shaft.pieces.Length > 0 ? shaft : shaft.Drop();
        }

        private CannonShaft Drop()
        {
            Dispose();
            return null;
        }

        private CannonShaft(SpaceElevatorRig rig, Transform planet, float heartRadius)
        {
            var model = rig.Model;
            var piece = rig.ShaftSegment;
            Vector3 up = model.up;
            root = new GameObject(RootName).transform;
            root.SetPositionAndRotation(model.position, model.rotation);
            root.SetParent(planet, true);
            unit = Mathf.Max(1e-4f, piece.lossyScale.y);
            segment = rig.ShaftSegmentLength * Mathf.Max(1e-4f, model.lossyScale.y);
            top = Vector3.Dot(piece.position - model.position, up) + segment;
            heartTop = ShaftPlan.HeartTop(model.position - planet.position, up, heartRadius);
            int count = Mathf.Min(MostPieces, ShaftPlan.SegmentCount(top, heartTop, segment));
            tailCut = ShaftPlan.TailCut(top, heartTop, segment, count);

            var heights = Heights(model);
            pieces = new Transform[count];
            filters = new MeshFilter[count][];
            var found = new List<MeshFilter>();
            for (int i = 0; i < count; i++)
            {
                var copy = Object.Instantiate(piece.gameObject, piece.position - up * (i * segment), piece.rotation, root).transform;
                copy.name = piece.name + " " + (i + 1);
                copy.localScale = piece.lossyScale;
                pieces[i] = copy;
                filters[i] = ByLevel(copy, found);
                Group(copy, filters[i], heights);
            }
            levels = new Level[count > 0 ? filters[0].Length : 0];
            for (int l = 0; l < levels.Length; l++)
            {
                var mesh = filters[0][l] ? filters[0][l].sharedMesh : null;
                if (!mesh || !mesh.isReadable) continue;
                var rest = mesh.vertices;
                levels[l] = new Level { Shared = mesh, Rest = rest, Moved = new Vector3[rest.Length], Head = Own(mesh, "Kopf") };
                if (tailCut <= 0) continue;
                levels[l].Tail = Own(mesh, "Fuss");
                Clamp(levels[l], levels[l].Tail, tailCut / unit, float.PositiveInfinity);
            }
            // The template stays in the model (the rig knows it) but is not drawn: the copies stand on the planet.
            piece.gameObject.SetActive(false);

            if (rig.ShaftFoot)
            {
                var source = rig.ShaftFoot;
                foot = Object.Instantiate(source.gameObject, model.position + up * heartTop, source.rotation, root).transform;
                foot.name = source.name;
                foot.localScale = source.lossyScale;
                Group(foot, ByLevel(foot, found), heights);
                source.gameObject.SetActive(false);
            }

            var info = piece.GetComponent<Art.ModelPart>();
            float radius = info ? Mathf.Max(info.Bounds.extents.x, info.Bounds.extents.z) * unit : 2.6f;
            body = new GameObject(BodyName) { layer = PhysicsLayers.Structure }.AddComponent<CapsuleCollider>();
            body.transform.SetParent(root, false);
            body.direction = 1;
            body.radius = radius;
            Apply(0);
        }

        /// <summary>
        /// The platform has sunk <paramref name="drop"/> m from its landing: pieces above its cut are gone, the piece the
        /// cut crosses ends there, the body ends there too.
        /// </summary>
        public void Apply(float drop)
        {
            drop = Mathf.Max(0, drop);
            int head = ShaftPlan.Head(drop, segment, pieces.Length);
            float cut = ShaftPlan.HeadCut(drop, segment, head);
            if (head != shownHead)
            {
                shownHead = head;
                shownCut = float.NaN;
                for (int i = 0; i < pieces.Length; i++)
                {
                    bool shown = i >= head;
                    if (pieces[i].gameObject.activeSelf != shown) pieces[i].gameObject.SetActive(shown);
                    if (!shown) continue;
                    bool last = i == pieces.Length - 1;
                    for (int l = 0; l < levels.Length; l++)
                    {
                        var level = levels[l];
                        if (level == null || !filters[i][l]) continue;
                        filters[i][l].sharedMesh = i == head ? level.Head : last && level.Tail ? level.Tail : level.Shared;
                    }
                }
            }
            if (head < pieces.Length && cut != shownCut)
            {
                shownCut = cut;
                float low = head == pieces.Length - 1 ? tailCut / unit : float.NegativeInfinity;
                foreach (var level in levels)
                    if (level != null) Clamp(level, level.Head, low, cut / unit);
            }
            Standing = ShaftPlan.Standing(top, heartTop, drop);
            if (!body) return;
            // The body starts a radius inside the heart and ends at the cut inside the hub.
            float from = heartTop - body.radius, to = top - drop;
            bool solid = to - from > 2 * body.radius + .1f && Standing > .2f;
            if (body.enabled != solid) body.enabled = solid;
            if (!solid) return;
            Vector3 scale = root.lossyScale;
            float metre = 1 / Mathf.Max(1e-4f, scale.y);
            body.height = (to - from) * metre;
            body.center = new Vector3(0, (from + to) * .5f * metre, 0);
        }

        /// <summary>Destroys the stack and its meshes (the cannon is taken away).</summary>
        public void Dispose()
        {
            if (levels != null)
                foreach (var level in levels)
                {
                    if (level == null) continue;
                    Free(level.Head);
                    Free(level.Tail);
                }
            if (root) Free(root.gameObject);
        }

        private static void Free(Object target)
        {
            if (!target) return;
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        private static Mesh Own(Mesh shared, string name)
        {
            var mesh = Object.Instantiate(shared);
            mesh.name = shared.name + " " + name;
            mesh.MarkDynamic();
            return mesh;
        }

        /// <summary>Writes the rest shape with every height pressed into [low, high] (mesh units).</summary>
        private static void Clamp(Level level, Mesh into, float low, float high)
        {
            var rest = level.Rest;
            var moved = level.Moved;
            for (int i = 0; i < rest.Length; i++)
            {
                Vector3 v = rest[i];
                v.y = v.y > high ? high : v.y < low ? low : v.y;
                moved[i] = v;
            }
            into.SetVertices(moved);
        }

        /// <summary>The mesh filters of a copy by level of detail (0 = the part itself, then its _LOD1 and _LOD2 children).</summary>
        private static MeshFilter[] ByLevel(Transform copy, List<MeshFilter> found)
        {
            copy.GetComponentsInChildren(true, found);
            int most = 0;
            foreach (var filter in found) most = Mathf.Max(most, LevelOf(filter.name));
            var byLevel = new MeshFilter[most + 1];
            foreach (var filter in found)
            {
                int level = LevelOf(filter.name);
                if (!byLevel[level]) byLevel[level] = filter;
            }
            return byLevel;
        }

        private static int LevelOf(string name)
        {
            int at = name.IndexOf("_LOD", System.StringComparison.Ordinal);
            return at >= 0 && at + 4 < name.Length && char.IsDigit(name[at + 4]) ? Mathf.Clamp(name[at + 4] - '0', 0, 2) : 0;
        }

        /// <summary>Each copy judges its own distance: a piece far down the shaft is drawn coarse or not at all.</summary>
        private static void Group(Transform copy, MeshFilter[] byLevel, float[] heights)
        {
            var lods = new List<LOD>();
            for (int l = 0; l < byLevel.Length; l++)
            {
                var renderer = byLevel[l] ? byLevel[l].GetComponent<Renderer>() : null;
                if (renderer) lods.Add(new LOD(heights[Mathf.Min(l, heights.Length - 1)], new[] { renderer }));
            }
            if (lods.Count == 0) return;
            // Heights must fall from level to level.
            for (int i = 1; i < lods.Count; i++)
                if (lods[i].screenRelativeTransitionHeight >= lods[i - 1].screenRelativeTransitionHeight)
                {
                    var lod = lods[i];
                    lod.screenRelativeTransitionHeight = lods[i - 1].screenRelativeTransitionHeight * .5f;
                    lods[i] = lod;
                }
            var group = copy.gameObject.AddComponent<LODGroup>();
            group.SetLODs(lods.ToArray());
            group.RecalculateBounds();
        }

        /// <summary>The thresholds the cannon itself uses, so the shaft changes its detail like the rest of it.</summary>
        private static float[] Heights(Transform model)
        {
            var group = model.GetComponentInParent<LODGroup>();
            var lods = group ? group.GetLODs() : null;
            if (lods == null || lods.Length == 0) return new[] { .22f, .08f, .015f };
            var heights = new float[lods.Length];
            for (int i = 0; i < lods.Length; i++) heights[i] = lods[i].screenRelativeTransitionHeight;
            return heights;
        }
    }
}
