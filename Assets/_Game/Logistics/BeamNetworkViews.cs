using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>World position of a node's beam core, valid while the node (and the planet) stays where it was.</summary>
    internal struct BeamOrb
    {
        public Vector3 Local, World;
        public bool Low;
        public int Frame;
    }

    /// <summary>Geometry of one beam: a section between two nodes or the hand-over to the target.</summary>
    internal struct BeamSpan
    {
        public Vector3 From, To, Mid, Side, Over;
        public float Length;
        /// <summary>The section is in reach (a broken one shows no beam).</summary>
        public bool Open;
        /// <summary>Material nearest to the end of the section, None when it is empty.</summary>
        public MaterialId Carried;
    }

    /// <summary>Scene side of one hopper or mast. The model is only spawned once the viewer comes near.</summary>
    internal sealed class BeamNodeView
    {
        public Transform Root;
        /// <summary>Foundation, model, lamp and label; null until the viewer was near.</summary>
        public Transform Look;
        public Transform Ring, Core;
        public PartMotion Motion;
        /// <summary>Joints that turn the head along the leaving beam; null without a model.</summary>
        public BeamHeadAim Head;
        public Renderer Status;
        public Renderer[] StatusLods = Array.Empty<Renderer>();
        public Color StatusShown;
        public bool StatusSet;
        public TextMeshPro Label;
        public GameModel Kind;
        public bool First, Water, Junction;
        public float Foundation, Away;
        public Vector3 Local;
        public Matrix4x4 At;
        public bool Shown => Look && Look.gameObject.activeSelf;
    }

    /// <summary>
    /// Look of the network (LOGISTIKNETZ_PLAN.md chapter 13): beams and cargo are drawn instanced, hoppers and masts have a
    /// model only near the viewer (<see cref="NearRange"/>) and are drawn in batches beyond it. Nothing here is saved or
    /// decides anything.
    /// </summary>
    public sealed partial class BeamNetwork
    {
        /// <summary>Up to here a node has its own model; it keeps it until <see cref="KeepRange"/>, so it never flickers.</summary>
        /// <remarks>Not constants: film pictures widen them (#541); the game never changes them.</remarks>
        public static float NearRange = 110, KeepRange = 130;
        /// <summary>Distance up to which the idle animation of a node (ring, core, fans) runs; beyond it is below a pixel (QA-010).</summary>
        private static float LivingRange = 60;
        /// <summary>Nodes measured against the viewer per frame, and models spawned per frame.</summary>
        private const int MeasuredPerFrame = 96, SpawnedPerFrame = 8;
        private const float FeedWidth = .42f, BeamWidth = .78f, WaterWidth = .95f;
        private const float FlowSpeed = 4.5f;
        private static float OrbitRange = 90, CargoRange = 420;
        /// <summary>
        /// Plate of a junction mast. It lies in the gap below the fork, which TractorMast and HoverNode share: the bearing disc
        /// of "Schwenkgabel" starts at 2.60 m (pivot 2.66 − 0.06). Below it end the flywheel "Ring" of the mast (2.55 m), and the
        /// engine block (2.53 m) and the swaying lift pods (2.44 m) of the hover node.
        /// </summary>
        public const float JunctionPlateTop = 2.595f, JunctionPlateThickness = .04f;

        private Transform viewer;
        private Vector3 eye, lastEye;
        private bool hasView;
        private readonly Plane[] sight = new Plane[6];
        private Matrix4x4 planetPose;
        /// <summary>Counts the poses of the planet; cached world positions belong to one of them.</summary>
        private int planetFrame = 1;

        private BeamCargoRenderer cargo;
        private BeamStrandRenderer strands;
        private BeamFarRenderer far;
        private Material beamFinish;
        private bool farChanged = true;
        private int measureLine, measureNode, spawnBudget = SpawnedPerFrame;

        /// <summary>Pieces of cargo drawn in the last frame (tests, measurements).</summary>
        public int CargoShown => cargo != null ? cargo.Shown : 0;
        /// <summary>Hoppers and masts drawn in batches instead of as objects (tests, measurements).</summary>
        public int FarNodes => far != null ? far.Count : 0;
        /// <summary>Beams drawn in the last frame (tests, measurements).</summary>
        public int BeamsShown => strands != null ? strands.Shown : 0;

        private void FollowViewer()
        {
            var pose = planet.transform.localToWorldMatrix;
            if (pose != planetPose)
            {
                planetPose = pose;
                planetFrame++;
                for (int l = 0; l < lines.Count; l++) lines[l].GeometryDirty = true;
            }
            var camera = Camera.main;
            hasView = camera;
            viewer = camera ? camera.transform : null;
            if (!hasView) return;
            eye = viewer.position;
            GeometryUtility.CalculateFrustumPlanes(camera, sight);
        }

        /// <summary>A sphere is at least partly in the picture (true without a camera).</summary>
        private bool Sees(Vector3 centre, float radius)
        {
            if (!hasView) return true;
            for (int p = 0; p < 4; p++) if (sight[p].GetDistanceToPoint(centre) < -radius) return false;
            return true;
        }

        // ------------------------------------------------------------------ objects
        private void DestroyLine(BeamLine line)
        {
            if (line.Root) Destroy(line.Root.gameObject);
            line.Root = null;
            line.Views.Clear();
            line.NodeRoots.Clear();
            line.FeedBeams.Clear();
            line.FeedRenderers.Clear();
            line.BuiltLayout = -1;
            farChanged = true;
        }

        private readonly List<BeamNodeView> former = new List<BeamNodeView>();

        /// <summary>Brings the scene objects in line with the layout; a node that did not change keeps its object and model.</summary>
        private void BuildProps(BeamLine line)
        {
            line.BuiltLayout = line.LayoutRevision;
            string name = $"Kette {lines.IndexOf(line) + 1}";
            if (!line.Root)
            {
                line.Root = new GameObject(name).transform;
                line.Root.SetParent(transform, false);
            }
            else line.Root.name = name;
            former.Clear();
            former.AddRange(line.Views);
            line.Views.Clear();
            line.NodeRoots.Clear();
            for (int i = 0; i < line.Nodes.Count; i++)
            {
                var shared = line.JunctionAt(i);
                if (shared != null)
                {
                    // The junction mast draws itself; the chain only adds its beam to it.
                    line.NodeRoots.Add(FindJunction(shared.Id).Root);
                    line.Views.Add(null);
                    continue;
                }
                bool hovers = BeamTiers.Hovers(line.Tier(i)), funnel = line.IsFunnel(i);
                var kind = funnel ? (hovers ? GameModel.HoverHopper : GameModel.BeamHopper) : hovers ? GameModel.HoverNode : GameModel.TractorMast;
                // A hover node (Mk IV) shows no foundation: it floats above its anchor.
                float foundation = hovers ? 0 : line.Foundations[i];
                var view = TakeView(kind, funnel, line.Water, foundation, line.Nodes[i]) ?? NewView(line, kind, funnel, foundation);
                view.Root.name = funnel ? (line.Water ? "Saugmast" : "Sammeltrichter")
                    : (line.Water ? "Wassermast " : "Traktormast ") + line.MastNumber(i);
                Pose(view, line.Nodes[i], line.Yaws[i]);
                line.Views.Add(view);
                line.NodeRoots.Add(view.Root);
            }
            foreach (var view in former) if (view != null && view.Root) Destroy(view.Root.gameObject);
            former.Clear();
            line.LabelPort = -2;
            line.ShownRevision = -1;
            farChanged = true;
            for (int i = 0; i < line.Views.Count; i++) if (line.Views[i] != null) Measure(line.Views[i], line, i);
            RefreshSpans(line);
            BuildFeeds(line);
        }

        /// <summary>The object of a node that stands where it stood, looks as it did and is not used yet; null when there is none.</summary>
        private BeamNodeView TakeView(GameModel kind, bool first, bool water, float foundation, Vector3 local)
        {
            for (int i = 0; i < former.Count; i++)
            {
                var view = former[i];
                if (view == null || !view.Root || view.Kind != kind || view.First != first || view.Water != water ||
                    view.Foundation != foundation || view.Local != local) continue;
                former[i] = null;
                return view;
            }
            return null;
        }

        private BeamNodeView NewView(BeamLine line, GameModel kind, bool first, float foundation)
        {
            var root = new GameObject("Knoten").transform;
            root.SetParent(line.Root, false);
            if (first)
            {
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = Vector3.up * .6f;
                box.size = new Vector3(1.7f, 1.2f, 1.7f);
                root.gameObject.AddComponent<BeamHopper>().Line = line;
            }
            return new BeamNodeView { Root = root, Kind = kind, First = first, Water = line.Water, Foundation = foundation, Away = float.MaxValue };
        }

        private void Pose(BeamNodeView view, Vector3 local, float yaw)
        {
            Vector3 foot = placement.ToWorld(local);
            view.Local = local;
            view.Root.SetPositionAndRotation(foot, Planets.Placement.PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, yaw));
            view.At = view.Root.localToWorldMatrix;
            view.Head?.Posed();
            if (!view.Shown) farChanged = true;
        }

        /// <summary>Model, foundation, lamp and label of a node (first time the viewer comes near).</summary>
        private void SpawnLook(BeamNodeView view)
        {
            var look = view.Look = new GameObject("Ansicht").transform;
            look.SetParent(view.Root, false);
            // A node sheds its original foundation when it starts to fall.
            float half = view.First ? .9f : .5f;
            if (view.Foundation > 0)
                Planets.Grounding.Foundation(look, new Vector2(-half, -half), new Vector2(half, half), view.Foundation, models, finish);
            var model = models ? models.Spawn(view.Kind, look, finish) : null;
            if (model)
            {
                view.Core = ModelLibrary.Find(model, "Strahlkern");
                view.Ring = ModelLibrary.Find(model, "Ring");
                var table = BeamDeviceMotions.Of(view.Kind);
                var motion = table != null ? new PartMotion(model, table) : null;
                if (motion != null && motion.Parts > 0) view.Motion = motion;
                view.Head = BeamHeadAim.Of(model);
            }
            else if (view.First)
            {
                FieldProps.Part(look, "Trichtersockel", PrimitiveType.Cylinder, Vector3.up * .3f, new Vector3(1.4f, .3f, 1.4f), MastColor, finish);
                FieldProps.Part(look, "Trichter", PrimitiveType.Cylinder, Vector3.up * .85f, new Vector3(1.7f, .25f, 1.7f), view.Water ? WaterBlue : Amber, finish);
                FieldProps.Part(look, "Strahlkern", PrimitiveType.Sphere, Vector3.up * HopperHeight, Vector3.one * .45f, Violet, finish);
            }
            else
            {
                FieldProps.Part(look, "Fuß", PrimitiveType.Cylinder, Vector3.up * .1f, new Vector3(.7f, .1f, .7f), MastColor, finish);
                FieldProps.Part(look, "Mast", PrimitiveType.Cylinder, Vector3.up * 1.5f, new Vector3(.16f, 1.5f, .16f), MastColor, finish);
                FieldProps.Part(look, "Ring", PrimitiveType.Cylinder, Vector3.up * (OrbHeight - .3f), new Vector3(.6f, .04f, .6f), Mint, finish);
                FieldProps.Part(look, "Strahlkern", PrimitiveType.Sphere, Vector3.up * OrbHeight, Vector3.one * .38f, Violet, finish);
            }
            if (view.Junction)
            {
                // Switch head until the Blender model of phase 10: a wide plate under the fork and one arm per connection side,
                // outside the reach of the turning head (0.45 m around the axis).
                FieldProps.Part(look, "Weichenkopf", PrimitiveType.Cylinder, Vector3.up * (JunctionPlateTop - JunctionPlateThickness * .5f),
                    new Vector3(1.5f, JunctionPlateThickness * .5f, 1.5f), view.Water ? WaterBlue : Mint, finish);
                for (int arm = 0; arm < 4; arm++)
                    FieldProps.Part(look, "Weichenarm", PrimitiveType.Cube, Vector3.up * (JunctionPlateTop + .275f) + Quaternion.Euler(0, arm * 90 + 45, 0) * Vector3.forward * .68f,
                        new Vector3(.12f, .56f, .12f), MastColor, finish);
            }
            if (!view.First) return;
            if (model)
            {
                view.Status = ModelLibrary.Find(model, "Statusleuchte")?.GetComponent<Renderer>();
                if (view.Status) view.StatusLods = LodCopies(view.Status);
                // The intake lip tells water from material at a glance (Saugmast).
                var lip = ModelLibrary.Find(model, "Kennring");
                if (lip)
                {
                    tint.SetColor(TintId, view.Water ? WaterBlue : Amber);
                    foreach (var lipRenderer in lip.GetComponentsInChildren<Renderer>()) lipRenderer.SetPropertyBlock(tint);
                    tint.Clear();
                }
            }
            if (!view.Status)
                view.Status = FieldProps.Part(look, "Statusleuchte", PrimitiveType.Sphere, new Vector3(.75f, .7f, 0),
                    Vector3.one * .22f, Mint, finish).GetComponent<Renderer>();
            // Filter display above the hopper: the port's material (or that it still needs one).
            view.Label = UI.WorldLabel.Create(look, "Filter", Vector3.up * 2.4f, new Vector2(6, 1.2f), TextAlignmentOptions.Center);
        }

        /// <summary>Measures a node against the viewer: near ones show their model, the others join the batches.</summary>
        private void Measure(BeamNodeView view, BeamLine line, int node)
        {
            view.Away = hasView ? Vector3.Distance(eye, view.At.GetColumn(3)) : 0;
            bool shown = view.Shown, near = view.Away < (shown ? KeepRange : NearRange);
            if (near == shown) return;
            if (near && !view.Look)
            {
                // Until its turn comes the node is drawn like a far one, so nothing is missing.
                if (spawnBudget <= 0) return;
                spawnBudget--;
                SpawnLook(view);
                if (line != null)
                {
                    line.LabelPort = -2;
                    line.ShownRevision = -1;
                    AimHead(line, node);
                }
            }
            else view.Look.gameObject.SetActive(near);
            farChanged = true;
        }

        /// <summary>
        /// Nodes near and far: measures some of them in turn (all after a jump of the viewer), and draws the far ones.
        /// </summary>
        private void RenderNodes()
        {
            bool jumped = (eye - lastEye).sqrMagnitude > 400;
            lastEye = eye;
            int left = jumped ? int.MaxValue : MeasuredPerFrame;
            for (int visited = 0; visited <= lines.Count && left > 0 && lines.Count > 0; visited++)
            {
                if (measureLine >= lines.Count) { measureLine = 0; measureNode = 0; }
                var line = lines[measureLine];
                for (; measureNode < line.Views.Count && left > 0; measureNode++, left--)
                    if (line.Views[measureNode] != null) Measure(line.Views[measureNode], line, measureNode);
                if (measureNode < line.Views.Count) break;
                measureLine++;
                measureNode = 0;
            }
            for (int j = 0; j < junctions.Count; j++)
            {
                if (junctions[j].View == null) continue;
                Measure(junctions[j].View, null, 0);
                AimHead(junctions[j]);
            }
            TurnHeads();
            spawnBudget = SpawnedPerFrame;
            if (farChanged)
            {
                farChanged = false;
                far.Clear();
                for (int l = 0; l < lines.Count; l++)
                {
                    var views = lines[l].Views;
                    for (int i = 0; i < views.Count; i++) if (views[i] != null && !views[i].Shown) far.Add(views[i].Kind, views[i].At);
                }
                for (int j = 0; j < junctions.Count; j++)
                    if (junctions[j].View != null && !junctions[j].View.Shown) far.Add(junctions[j].View.Kind, junctions[j].View.At);
            }
            far.Draw();
        }

        private void UpdateGeometry(BeamLine line)
        {
            line.GeometryDirty = false;
            for (int i = 0; i < line.Nodes.Count && i < line.Views.Count; i++)
                if (line.Views[i] != null) Pose(line.Views[i], line.Nodes[i], line.Yaws[i]);
            RefreshSpans(line);
        }

        // ------------------------------------------------------------------ heads
        /// <summary>Heads that are turning right now; every other head costs nothing per frame.</summary>
        private readonly List<BeamHeadAim> turningHeads = new List<BeamHeadAim>(64);

        /// <summary>Heads turning at the moment (tests, measurements).</summary>
        public int TurningHeads => turningHeads.Count;

        /// <summary>
        /// Turns the head of a node towards the next node of its chain, the last one towards the target; called when a node, a
        /// link or the target moved. Follows from the links alone, so host, guest and a loaded save show the same.
        /// </summary>
        private void AimHead(BeamLine line, int node)
        {
            var view = node < line.Views.Count ? line.Views[node] : null;
            if (view?.Head == null) return;
            // Without a target the target point is the node's own core: no direction, the head rests.
            AimHead(view, node < line.MastCount ? Orb(line, node + 1) - Orb(line, node)
                : line.HasMast ? TargetPoint(line) - Orb(line, node) : Vector3.zero);
        }

        /// <summary>A junction mast faces the first chain of its rule that leaves it with a beam.</summary>
        private void AimHead(JunctionMast junction)
        {
            if (junction.View.Head == null) return;
            var along = Vector3.zero;
            for (int k = 0; k < junction.Leaving.Count; k++)
            {
                if (junction.Leaving[k].MastCount == 0) continue;
                along = Orb(junction.Leaving[k], 1) - junction.Logic.InletPosition;
                break;
            }
            AimHead(junction.View, along);
        }

        private void AimHead(BeamNodeView view, Vector3 along)
        {
            // Nobody sees a distant or hidden head turn.
            if (view.Head.Point(along, !view.Shown || view.Away > LivingRange)) turningHeads.Add(view.Head);
        }

        private void TurnHeads()
        {
            for (int h = turningHeads.Count - 1; h >= 0; h--)
            {
                if (turningHeads[h].Step(Time.deltaTime)) continue;
                int last = turningHeads.Count - 1;
                turningHeads[h] = turningHeads[last];
                turningHeads.RemoveAt(last);
            }
        }

        // ------------------------------------------------------------------ beams
        /// <summary>Geometry of every beam of a chain and the sphere around it.</summary>
        private void RefreshSpans(BeamLine line)
        {
            int count = line.MastCount + 1;
            if (line.Spans.Length < count)
            {
                Array.Resize(ref line.Spans, count);
                Array.Resize(ref line.SpanAt, count);
                Array.Resize(ref line.SpanTint, count);
                Array.Resize(ref line.SpanLook, count);
            }
            for (int k = 0; k < line.MastCount; k++) SetSpan(line, k, Orb(line, k), Orb(line, k + 1));
            Vector3 low = Orb(line, 0), high = low;
            for (int i = 1; i < line.Nodes.Count; i++)
            {
                low = Vector3.Min(low, Orb(line, i));
                high = Vector3.Max(high, Orb(line, i));
            }
            line.Middle = (low + high) * .5f;
            line.Reach = Vector3.Distance(low, high) * .5f + 2;
            line.Spans[line.MastCount].Length = 0;
            line.ShownRevision = -1;
            for (int i = 0; i < line.Nodes.Count; i++) AimHead(line, i);
        }

        private void SetSpan(BeamLine line, int index, Vector3 from, Vector3 to)
        {
            ref var span = ref line.Spans[index];
            span.From = from;
            span.To = to;
            span.Mid = (from + to) * .5f;
            span.Length = Vector3.Distance(from, to);
            line.SpanAt[index] = BeamStrandRenderer.Span(from, to, line.Water ? WaterWidth : BeamWidth);
            if (span.Length > .01f) Frame((to - from) / span.Length, from, out span.Side, out span.Over);
        }

        /// <summary>Material of the packet nearest to the end of a section, or None.</summary>
        private static MaterialId Carried(BeamChain chain, int segment)
        {
            for (int i = (segment + 1) * chain.SlotsPerSegment - 1; i >= segment * chain.SlotsPerSegment; i--)
                if (i < chain.SlotCount && chain.Slot(i) != MaterialId.None) return chain.Slot(i);
            return MaterialId.None;
        }

        private Color CargoColour(MaterialId material)
        {
            var program = elevator.Freight.Program;
            return program.Contains(material) ? (Color)program.Material(material).ContainerColor : Color.gray;
        }

        /// <summary>
        /// Look of every beam: cargo colour with running strands while something flows, faint and still when empty, amber and
        /// breathing when it is jammed. Only worked out when the content, the connection or the hand-over changed.
        /// </summary>
        private LogisticsStats states;

        /// <summary>
        /// Logistics mode (#301): every beam shows the state of its chain in <paramref name="stats"/> (null = the normal
        /// cargo look). Called once a second with the refreshed statistic; repaints every chain with its next frame.
        /// </summary>
        public void ShowStates(LogisticsStats stats)
        {
            states = stats;
            for (int i = 0; i < lines.Count; i++) lines[i].ShownRevision = -1;
        }

        /// <summary>The state colours are shown (tests).</summary>
        public bool ShowsStates => states != null;

        private void RefreshLook(BeamLine line, bool connected, bool streams)
        {
            var chain = line.Chain;
            line.ShownRevision = chain.Revision;
            line.ShownConnected = connected;
            line.ShownStream = streams;
            line.Broken = chain.FirstClosedLink >= 0 && chain.FirstClosedLink < line.MastCount;
            line.Jammed = (chain.LumpCount > 0 || Single(line) && chain.Hopper.Amount > 0) && (chain.Blocked || line.Broken || !connected);
            line.AllOpen = true;
            for (int k = 0; k <= line.MastCount && k < line.Spans.Length; k++)
            {
                ref var span = ref line.Spans[k];
                bool link = k == line.MastCount;
                span.Open = link ? connected && line.Into == null : k < chain.NodeCount && chain.IsLinkOpen(k);
                line.AllOpen &= span.Open || link;
                span.Carried = link ? streams ? line.HandedOver : MaterialId.None : Carried(chain, k);
                bool flows = span.Carried != MaterialId.None && !line.Jammed;
                Color own = line.Water ? WaterBlue : Violet;
                if (states != null && states.IndexOf(line.Id) is int index && index >= 0)
                {
                    // Logistics mode (#301): the state colour, bright; the strands still run with the flow.
                    var state = states.State(index);
                    line.SpanTint[k] = LogisticsStats.Colour(state).linear;
                    line.SpanLook[k] = new Vector4(flows ? FlowSpeed : 0, state == LineState.Off ? .5f : 1.25f, state == LineState.Backlog || state == LineState.Broken ? 1 : 0, 1);
                    continue;
                }
                line.SpanTint[k] = (line.Jammed ? Amber : flows ? Color.Lerp(own, CargoColour(span.Carried), .6f) : own).linear;
                line.SpanLook[k] = new Vector4(flows ? FlowSpeed : 0, line.Jammed ? .9f : flows ? 1.1f : .45f, line.Jammed ? 1 : 0, 1);
            }
            var hopper = line.Views.Count > 0 ? line.Views[0] : null;
            if (hopper == null || !hopper.Status) return;
            var program = elevator.Freight.Program;
            Color colour = chain.Blocked || line.Broken || (line.MastCount > 0 && !connected) ? Amber
                : line.Port > 0 && program.Contains(PortMaterial(line.Port)) ? (Color)program.Material(PortMaterial(line.Port)).ContainerColor
                : line.EndpointId > 0 ? Mint : Amber;
            if (hopper.StatusSet && hopper.StatusShown == colour) return;
            hopper.StatusSet = true;
            hopper.StatusShown = colour;
            tint.SetColor(TintId, colour);
            hopper.Status.SetPropertyBlock(tint);
            for (int l = 0; l < hopper.StatusLods.Length; l++) hopper.StatusLods[l].SetPropertyBlock(tint);
            tint.Clear();
        }

        /// <summary>One mast between its sources and its target: the chain has no section, only the hand-over.</summary>
        private static bool Single(BeamLine line) => line.MastStart && line.Chain.SlotCount == 0;

        private void Render(BeamLine line, bool connected)
        {
            var chain = line.Chain;
            float now = Time.time;
            // What left the last slot goes on into the target for a moment.
            int last = line.MastCount * chain.SlotsPerSegment - 1;
            if (last >= 0 && last < chain.SlotCount && connected && chain.Slot(last) != MaterialId.None)
            {
                line.HandedOver = chain.Slot(last);
                if (!chain.Blocked) line.StreamUntil = now + 1.2f;
            }
            else if (connected && Single(line)) StreamSingle(line, now);
            if (line.Spans.Length <= line.MastCount) RefreshSpans(line);
            // The target may move (the platform sinks).
            if (line.HasMast && line.Into == null)
            {
                Vector3 target = TargetPoint(line);
                ref var link = ref line.Spans[line.MastCount];
                if (connected && (link.Length == 0 || (link.To - target).sqrMagnitude > 1e-6f))
                    SetSpan(line, line.MastCount, Orb(line, line.MastCount), target);
                // The last head keeps facing a target that is out of reach or offline, and rests once there is none.
                if ((line.HeadTarget - target).sqrMagnitude > 1e-6f)
                {
                    line.HeadTarget = target;
                    AimHead(line, line.MastCount);
                }
            }
            bool streams = now < line.StreamUntil;
            if (line.ShownRevision != chain.Revision || line.ShownConnected != connected || line.ShownStream != streams) RefreshLook(line, connected, streams);
            RenderLabel(line);
            RenderFeeds(line);
            float away = hasView ? Vector3.Distance(eye, line.Middle) - line.Reach : 0;
            if (Sees(line.Middle, line.Reach + 25))
            {
                if (line.AllOpen) strands.Add(line.SpanAt, line.SpanTint, line.SpanLook, 0, line.MastCount);
                else
                    for (int k = 0; k < line.MastCount; k++)
                        if (line.Spans[k].Open) strands.Add(line.SpanAt, line.SpanTint, line.SpanLook, k, 1);
                if (line.HasMast && line.Spans[line.MastCount].Open && line.Spans[line.MastCount].Length > 0)
                    strands.Add(line.SpanAt, line.SpanTint, line.SpanLook, line.MastCount, 1);
                if (away < CargoRange) RenderCargo(line, connected);
            }
            if (away < LivingRange) Animate(line, connected);
        }

        /// <summary>
        /// Stream of a single mast into its target. The host sees every delivery (the buffer is often empty again in the same
        /// frame); a guest goes by the replicated buffer.
        /// </summary>
        private void StreamSingle(BeamLine line, float now)
        {
            var chain = line.Chain;
            var material = MaterialId.None;
            if (chain.Delivered != line.ShownDelivered) material = chain.LastLoaded;
            else if (Replica && !chain.Blocked && chain.Hopper.Amount > 0) material = Feeding(line);
            line.ShownDelivered = chain.Delivered;
            if (material == MaterialId.None) return;
            line.HandedOver = material;
            line.StreamUntil = now + 1.2f;
        }

        private void RenderLabel(BeamLine line)
        {
            var label = line.Views.Count > 0 && line.Views[0] != null ? line.Views[0].Label : null;
            if (ReferenceEquals(label, null)) return;
            int labelKey = line.Port > 0 ? line.Port : line.EndpointId > 0 ? -3 : 0;
            if (line.LabelPort == labelKey && line.LabelLanguage == UI.Localization.Revision) return;
            line.LabelPort = labelKey;
            line.LabelLanguage = UI.Localization.Revision;
            var program = elevator.Freight.Program;
            var material = PortMaterial(line.Port);
            UI.WorldLabel.Write(label, material != MaterialId.None
                ? UI.Localization.Format("beam.hopperFilter", program.Material(material).Name)
                : UI.Localization.Text(line.EndpointId > 0 ? "beam.hopperMixed" : "beam.hopperNoPort"));
            // Strip: the port's material, mint for a mixed target, ochre while the hopper still needs one.
            UI.WorldLabel.Accent(label, material != MaterialId.None ? program.Material(material).ContainerColor
                : (Color)(line.EndpointId > 0 ? UI.UiKit.Mint : UI.UiKit.Selection));
        }

        // ------------------------------------------------------------------ feed beams (#233)
        /// <summary>One thin mint beam from every linked source's outlet to the hopper.</summary>
        private void BuildFeeds(BeamLine line)
        {
            foreach (var beam in line.FeedBeams) if (beam) Destroy(beam.gameObject);
            line.FeedBeams.Clear();
            line.FeedRenderers.Clear();
            line.FeedStates.Clear();
            line.FeedShown.Clear();
            for (int f = 0; f < line.Feeders.Count; f++)
            {
                var source = FindSource(line.Feeders[f]);
                var feed = FieldProps.Part(line.Root, $"Zuleitung {line.Feeders[f]}", PrimitiveType.Cylinder, Vector3.zero, Vector3.one,
                    Mint, beamFinish).transform;
                var renderer = feed.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (source != null) SetFeed(feed, source.OutletPosition, Orb(line, 0), FeedWidth);
                feed.gameObject.SetActive(false);
                line.FeedBeams.Add(feed);
                line.FeedRenderers.Add(renderer);
                line.FeedStates.Add(FeedState(line, line.Feeders[f]));
                line.FeedShown.Add(-1);
            }
        }

        private static void SetFeed(Transform beam, Vector3 from, Vector3 to, float width)
        {
            beam.position = (from + to) * .5f;
            beam.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            beam.localScale = new Vector3(width, Vector3.Distance(from, to) * .5f, width);
        }

        /// <summary>Colour of a link by its state: mint or blue = works (dim while the source is empty), amber = needs the player.</summary>
        private static Color LinkColor(BeamLinkState state, bool water) => state == BeamLinkState.Flowing ? (water ? WaterBlue : Mint)
            : state == BeamLinkState.Empty ? Color.Lerp(water ? WaterBlue : Mint, Dim, .6f) : Amber;

        /// <summary>
        /// Feed beams: every link whose source exists is always visible (an empty source only dims it), so the player sees
        /// what is connected; the state decides colour and width.
        /// </summary>
        private void RenderFeeds(BeamLine line)
        {
            for (int f = 0; f < line.FeedBeams.Count && f < line.Feeders.Count; f++)
            {
                var beam = line.FeedBeams[f];
                var source = FindSource(line.Feeders[f]);
                bool shown = source != null;
                if (beam.gameObject.activeSelf != shown) beam.gameObject.SetActive(shown);
                if (!shown) continue;
                var state = line.FeedStates[f];
                bool changed = line.FeedShown[f] != (int)state;
                if (changed)
                {
                    line.FeedShown[f] = (int)state;
                    bool flows = state == BeamLinkState.Flowing, idle = state == BeamLinkState.Empty;
                    tint.SetColor(BeamStrandRenderer.TintId, LinkColor(state, line.Water));
                    tint.SetVector(BeamStrandRenderer.LookId, new Vector4(flows ? FlowSpeed : 0, flows ? 1 : idle ? .4f : .8f, flows || idle ? 0 : 1, 0));
                    line.FeedRenderers[f].SetPropertyBlock(tint);
                    tint.Clear();
                }
                Vector3 to = Orb(line, 0), from = source.OutletPosition;
                if (changed || (beam.position - (from + to) * .5f).sqrMagnitude > 1e-4f)
                    SetFeed(beam, from, to, state == BeamLinkState.Flowing ? FeedWidth : FeedWidth * .6f);
            }
        }

        // ------------------------------------------------------------------ cargo in the beam (#247)
        /// <summary>
        /// The packets as real pieces of their material: drawn in at the hopper, circling around the beam, pulled together at
        /// every mast and sucked into the target. Sources that deliver send pieces to the hopper, too.
        /// </summary>
        private void RenderCargo(BeamLine line, bool connected)
        {
            if (cargo == null) return;
            var chain = line.Chain;
            float now = Time.time;
            float t = Mathf.SmoothStep(0, 1, chain.StepProgress);
            int perSegment = chain.SlotsPerSegment;
            for (int segment = 0; segment < line.MastCount; segment++)
            {
                ref var span = ref line.Spans[segment];
                if (span.Carried == MaterialId.None || span.Length < .01f) continue;
                float away = hasView ? Vector3.Distance(eye, span.Mid) - span.Length * .5f : 0;
                if (away > CargoRange || !Sees(span.Mid, span.Length * .5f + 1)) continue;
                for (int s = 0; s < perSegment; s++)
                {
                    int i = segment * perSegment + s;
                    if (i >= chain.SlotCount) break;
                    var material = chain.Slot(i);
                    if (material == MaterialId.None) continue;
                    float slot = i + 1 - (chain.MovedIn(i) ? 1 - t : 0);
                    float along = slot / perSegment - segment;
                    Vector3 centre = span.From + (span.To - span.From) * along;
                    float gap = Mathf.Min(along, 1 - along) * span.Length;
                    float open = Mathf.SmoothStep(.15f, 1, gap / 1.4f), grown = Mathf.Clamp01(slot * 1.4f);
                    int pieces = away > OrbitRange ? 1 : BeamCargoRenderer.Pieces(chain.SlotVolume(i));
                    Ring(material, centre, span.Side, span.Over, pieces, open, grown, now, i);
                }
            }
            if (connected && line.ShownStream && line.Into == null) Stream(line.HandedOver, Orb(line, line.MastCount), TargetPoint(line), now, 2);
            for (int f = 0; f < line.Feeders.Count && f < line.FeedStates.Count; f++)
            {
                if (line.FeedStates[f] != BeamLinkState.Flowing) continue;
                var source = FindSource(line.Feeders[f]);
                if (source != null) Stream(Feeding(line), source.OutletPosition, Orb(line, 0), now, f + 3);
            }
        }

        /// <summary>What the hopper holds most of, otherwise what its first section carries (picture of the feed streams).</summary>
        private static MaterialId Feeding(BeamLine line)
        {
            if (line.Water) return MaterialId.Water;
            var best = MaterialId.None;
            long most = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (line.Chain.Hopper.AmountOf((MaterialId)m) > most) { most = line.Chain.Hopper.AmountOf((MaterialId)m); best = (MaterialId)m; }
            return best != MaterialId.None ? best : line.MastCount > 0 ? Carried(line.Chain, 0) : line.HandedOver;
        }

        private void Frame(Vector3 axis, Vector3 at, out Vector3 side, out Vector3 over)
        {
            side = Vector3.Cross(axis, Up(at));
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.Cross(axis, planet.transform.right).normalized;
            over = Vector3.Cross(side, axis);
        }

        /// <summary>One turn of the ring divided by the number of pieces, as cosine and sine.</summary>
        private static readonly Vector2[] PieceSteps = MakeSteps();

        private static Vector2[] MakeSteps()
        {
            var steps = new Vector2[BeamCargoRenderer.MaxPieces + 1];
            for (int n = 1; n < steps.Length; n++) steps[n] = new Vector2(Mathf.Cos(Mathf.PI * 2 / n), Mathf.Sin(Mathf.PI * 2 / n));
            return steps;
        }

        private void Ring(MaterialId material, Vector3 centre, Vector3 side, Vector3 over, int pieces, float open, float grown, float now, int seed)
        {
            float radius = (pieces == 1 ? .1f : .2f + .035f * pieces) * open;
            float size = (pieces == 1 ? 1.05f : .85f) * Mathf.Lerp(.25f, 1, grown) * Mathf.Lerp(.7f, 1, open);
            float angle = now * 3.2f + seed * 1.3f, x = Mathf.Cos(angle) * radius, y = Mathf.Sin(angle) * radius;
            var step = PieceSteps[pieces];
            for (int k = 0; k < pieces; k++)
            {
                cargo.Add(material, centre + side * x + over * y, seed * 7 + k * 5, size);
                (x, y) = (x * step.x - y * step.y, x * step.y + y * step.x);
            }
        }

        /// <summary>Pieces running from one point to another: they swell at the start and shrink into the target.</summary>
        private void Stream(MaterialId material, Vector3 from, Vector3 to, float now, int seed)
        {
            float length = Vector3.Distance(from, to);
            if (material == MaterialId.None || length < .05f || (hasView && Vector3.Distance(eye, from) > OrbitRange + length)) return;
            int count = Mathf.Clamp(Mathf.CeilToInt(length / 1.8f), 1, 10);
            Frame((to - from) / length, from, out var side, out var over);
            for (int k = 0; k < count; k++)
            {
                float run = Mathf.Repeat(now * FlowSpeed / length + (float)k / count, 1);
                float swell = Mathf.Clamp01(Mathf.Min(run, 1 - run) * length * 1.2f);
                float angle = now * 4 + k * 2.1f + seed;
                Vector3 at = Vector3.Lerp(from, to, run * run * (3 - 2 * run)) + (side * Mathf.Cos(angle) + over * Mathf.Sin(angle)) * (.14f * swell);
                cargo.Add(material, at, seed * 11 + k * 5, .75f * swell);
            }
        }

        // ------------------------------------------------------------------ idle animation
        /// <summary>How close a moving packet is to a node (0–1): its core flares when cargo passes.</summary>
        private static float Flash(BeamLine line, int node)
        {
            var chain = line.Chain;
            int before = node * chain.SlotsPerSegment - 1;
            if (before < 0 || before >= chain.SlotCount || !chain.MovedIn(before) || chain.Slot(before) == MaterialId.None) return 0;
            float t = chain.StepProgress;
            return t < .6f ? 0 : 1 - Mathf.Abs(t - .85f) / .25f;
        }

        /// <summary>
        /// Rings spin, cores breathe, fans and coils run while the chain is linked, lens petals and intake leaves open while
        /// cargo flows; only at nodes near the viewer.
        /// </summary>
        private void Animate(BeamLine line, bool connected)
        {
            var hopper = line.Chain.Hopper;
            deviceSignals[Buildings.BuildingRig.Always] = 1;
            deviceSignals[Buildings.BuildingRig.Power] = connected ? 1 : 0;
            deviceSignals[Buildings.BuildingRig.Work] = connected && !line.Jammed && line.Spans.Length > 0 && (line.Chain.LumpCount > 0 || line.ShownStream) ? 1 : 0;
            deviceSignals[Buildings.BuildingRig.Fill] = hopper.Capacity > 0 ? (float)((double)hopper.Amount / hopper.Capacity) : 0;
            float time = Time.time;
            for (int i = 0; i < line.Views.Count; i++)
            {
                var view = line.Views[i];
                if (view == null || view.Away > LivingRange || !view.Look) continue;
                if (view.Ring) view.Ring.Rotate(0, 90 * Time.deltaTime, 0, Space.Self);
                view.Motion?.Step(Time.deltaTime, deviceSignals);
                if (view.Core) view.Core.localScale = Vector3.one * (1 + .12f * Mathf.Sin(time * 4 + i) + .55f * Flash(line, i));
            }
        }

        // ------------------------------------------------------------------ junction masts
        private void BuildJunctionProps()
        {
            for (int j = 0; j < junctions.Count; j++)
            {
                var junction = junctions[j];
                var view = junction.View;
                bool built = view != null && view.Root && !junction.Dirty;
                if (built && view.Local == junction.Local && junction.ShownYaw == junction.Yaw && junction.ShownFrame == planetFrame) continue;
                if (!built)
                {
                    junction.Dirty = false;
                    if (junction.Root) Destroy(junction.Root.gameObject);
                    bool hovers = BeamTiers.Hovers(junction.Logic.Tier);
                    var root = junction.Root = new GameObject($"Knotenmast {junction.Id}").transform;
                    root.SetParent(transform, false);
                    view = junction.View = new BeamNodeView
                    {
                        Root = root, Kind = hovers ? GameModel.HoverNode : GameModel.TractorMast, Junction = true, Water = junction.Logic.Water,
                        Foundation = hovers ? 0 : junction.Foundation
                    };
                    foreach (var line in junction.Arriving) line.LayoutRevision++;
                    foreach (var line in junction.Leaving) line.LayoutRevision++;
                }
                junction.ShownYaw = junction.Yaw;
                junction.ShownFrame = planetFrame;
                Pose(view, junction.Local, junction.Yaw);
                Vector3 foot = view.At.GetColumn(3);
                junction.Logic.InletPosition = foot + Up(foot) * OrbHeight;
                if (!built) Measure(view, null, 0);
            }
        }

        /// <summary>The holding loop as cargo circling around the head; ring and fans run near the viewer.</summary>
        private void RenderJunction(JunctionMast junction)
        {
            var view = junction.View;
            if (view == null) return;
            Vector3 orb = junction.Logic.InletPosition;
            var loop = junction.Logic.Loop;
            if (cargo != null && loop.Amount > 0 && view.Away < OrbitRange && Sees(orb, 2))
            {
                Frame(Up(orb), orb, out var side, out var over);
                int piece = 0;
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                {
                    int pieces = BeamCargoRenderer.Pieces(loop.AmountOf((MaterialId)m));
                    for (int k = 0; k < pieces; k++, piece++)
                    {
                        float angle = Time.time * 1.6f + piece * 2.4f;
                        cargo.Add((MaterialId)m, orb + (side * Mathf.Cos(angle) + over * Mathf.Sin(angle)) * 1.05f, piece * 5, .7f);
                    }
                }
            }
            if (view.Away > LivingRange || !view.Look) return;
            if (view.Ring) view.Ring.Rotate(0, 90 * Time.deltaTime, 0, Space.Self);
            if (view.Motion == null) return;
            deviceSignals[Buildings.BuildingRig.Always] = 1;
            deviceSignals[Buildings.BuildingRig.Power] = junction.Arriving.Count > 0 && junction.Leaving.Count > 0 ? 1 : 0;
            deviceSignals[Buildings.BuildingRig.Work] = loop.Amount > 0 ? 1 : 0;
            deviceSignals[Buildings.BuildingRig.Fill] = loop.Capacity > 0 ? (float)((double)loop.Amount / loop.Capacity) : 0;
            view.Motion.Step(Time.deltaTime, deviceSignals);
        }
    }
}
