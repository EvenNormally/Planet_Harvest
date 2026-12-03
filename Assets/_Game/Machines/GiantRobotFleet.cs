using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Scene side of the giant mining robots (fleet of up to <see cref="GiantRobotSpec.FleetLimit"/>): placement through
    /// the shared rules, body, work-area outline, status light and automatic unloading into nearby beam hoppers. Digging
    /// runs as scheduled excavation jobs (<see cref="ExcavationScheduler"/>), also far from every player (the cells are
    /// booked at once; meshing happens when someone comes near). The host simulates; a guest shows the replicated state.
    /// </summary>
    public sealed class GiantRobotFleet : MonoBehaviour
    {
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly Color Mint = new Color(.38f, .84f, .68f), Amber = new Color(1f, .72f, .2f),
            Blue = new Color(.35f, .55f, 1f), Grey = new Color(.55f, .55f, .55f), Orange = new Color(.98f, .6f, .16f);
        /// <summary>Footprint of the fallback body and the hit box (m).</summary>
        private static readonly Vector3 BodySize = new Vector3(7, GiantRobotSpec.BodyHeight, 7);

        private sealed class Unit
        {
            public GiantRobot Robot;
            public Transform Body;
            public Renderer Lamp;
            public Collider Hit;
            public readonly List<GameObject> Outline = new List<GameObject>(12);
            public Vector3Int OutlinedCentre;
            public bool Outlined, Snapped;
            public int DustStrokes;
            public float Walk;
        }

        private readonly List<Unit> units = new List<Unit>(GiantRobotSpec.FleetLimit);
        private readonly Vector3[] areaCorners = new Vector3[8];
        private VoxelPlanet planet;
        private EarthFreight wallet;
        private BeamNetwork beams;
        private ExcavationScheduler scheduler;
        private Predicate<Vector3Int> foundation;
        private Func<Vector3, bool> nearBase;
        private PlanetPlacement placement;
        private Func<PlacementResult, PlacementResult> rule;
        private ModelLibrary models;
        private Material finish;
        private MaterialPropertyBlock tint;
        private MiningDebris dust;
        private Func<ExcavationJob, bool> enqueue;
        private float nextUnload;

        /// <summary>Guest machine: shows the host's fleet, never digs or books.</summary>
        public bool Replica { get; set; }
        public int Count => units.Count;
        /// <summary>Changes when robots are added, removed or restored.</summary>
        public int Revision { get; private set; }
        public bool Unlocked => wallet != null && wallet.CompletedContracts >= GiantRobotSpec.UnlockAfterContracts;
        public bool AtLimit => units.Count >= GiantRobotSpec.FleetLimit;
        public GiantRobot Robot(int index) => units[index].Robot;
        /// <summary>The robot at an index, or null when the index is out of range (HUD after a removal).</summary>
        public GiantRobot RobotOrNull(int index) => (uint)index < (uint)units.Count ? units[index].Robot : null;
        public Transform Body(int index) => units[index].Body;

        public void Initialize(VoxelPlanet planet, EarthFreight wallet, BeamNetwork beams, ExcavationScheduler scheduler,
            Predicate<Vector3Int> foundation, Func<Vector3, bool> nearBase, PlanetPlacement placement, ModelLibrary models = null)
        {
            this.planet = planet;
            this.wallet = wallet;
            this.beams = beams;
            this.scheduler = scheduler;
            this.foundation = foundation;
            this.nearBase = nearBase ?? (_ => false);
            this.models = models;
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            rule = RobotRule;
            enqueue = job => this.scheduler != null && this.scheduler.Enqueue(job);
            finish = FieldProps.Finish();
            tint = new MaterialPropertyBlock();
            dust = new GameObject("Großroboterstaub").AddComponent<MiningDebris>();
            dust.transform.SetParent(transform, false);
            dust.Prepare(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        }

        public RobotWorkArea AreaAt(Vector3Int centre) =>
            new RobotWorkArea(centre, GiantRobotSpec.Width, GiantRobotSpec.Length, GiantRobotSpec.Depth, RobotClass.Giant);

        /// <summary>Voxel cell the work area of a placement snaps to (same rule as the drill robot).</summary>
        public Vector3Int AreaCell(Vector3 worldFoot)
        {
            Vector3 local = planet.transform.InverseTransformPoint(worldFoot);
            return Vector3Int.FloorToInt(local - local.normalized * .3f);
        }

        /// <summary>World corners (four top, four bottom) of the work area a robot at this cell would dig.</summary>
        public void AreaCorners(Vector3Int centre, Vector3[] corners)
        {
            var area = AreaAt(centre);
            float w = area.Width * .5f, l = area.Length * .5f, top = RobotWorkArea.Above + .5f, bottom = -area.Depth;
            for (int k = 0; k < 8; k++)
            {
                float a = k % 4 == 0 || k % 4 == 3 ? -w : w, b = k % 4 < 2 ? -l : l;
                corners[k] = planet.transform.TransformPoint(area.Point(a, b, k < 4 ? top : bottom));
            }
        }

        private PlacementResult RobotRule(PlacementResult result)
        {
            if (!Unlocked) return result.Reject("giant.locked", GiantRobotSpec.UnlockAfterContracts);
            if (AtLimit) return result.Reject("giant.fleetFull", GiantRobotSpec.FleetLimit);
            if (nearBase(result.Pose.position)) return result.Reject("place.robotBase");
            // The whole work area stays clear of the base. The area is far larger than the protected radius, so the
            // check samples its ground plane on an 8-m grid (corners included), not only the corners.
            var cell = AreaCell(result.Pose.position);
            Vector3 centre = (Vector3)cell + Vector3.one * .5f, up = centre.normalized;
            Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 forward = Vector3.Cross(right, up);
            const float step = 8;
            for (float a = -GiantRobotSpec.Width * .5f; a <= GiantRobotSpec.Width * .5f + .01f; a += step)
            for (float b = -GiantRobotSpec.Length * .5f; b <= GiantRobotSpec.Length * .5f + .01f; b += step)
            {
                Vector3 ground = planet.transform.TransformPoint(centre + right * a + forward * b);
                if (placement.IsKept(ground) || placement.IsProtected(ground) || nearBase(ground))
                    return result.Reject("place.robotBase");
            }
            return result;
        }

        /// <summary>Evaluates a giant robot at an aimed terrain point; preview, placement and guest requests use it.</summary>
        public PlacementResult Plan(Vector3 worldTarget, float yaw = 0, Vector3 normal = default, Vector3 viewer = default, float reach = 0) =>
            placement.Evaluate(placement.Request(PlaceableKind.GiantRobot, worldTarget, yaw, normal, viewer, reach), rule);

        public bool TryPlace(Vector3 worldTarget, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = Plan(worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            if (!wallet.Spend(GiantRobotSpec.Price)) { reason = UI.Localization.Format("place.credits", GiantRobotSpec.Price); return false; }
            var unit = Add();
            unit.Robot.Place(AreaAt(AreaCell(plan.Pose.position)),
                planet.transform.InverseTransformDirection(plan.Pose.rotation * Vector3.forward));
            Revision++;
            reason = null;
            return true;
        }

        /// <summary>Index of the robot a collider belongs to, or -1.</summary>
        public int IndexOf(Collider collider)
        {
            if (!collider) return -1;
            for (int i = 0; i < units.Count; i++) if (units[i].Hit == collider) return i;
            return -1;
        }

        /// <summary>
        /// E on a giant robot (host decides): starts or stops it; a finished, empty robot is dismantled and refunded.
        /// Returns the message for the player.
        /// </summary>
        public string Use(int index)
        {
            if (Replica || (uint)index >= (uint)units.Count) return string.Empty;
            var robot = units[index].Robot;
            if (robot.State == RobotState.Finished && robot.Hopper.Amount == 0 && robot.TryRemove())
            {
                Remove(index);
                wallet.Refund(GiantRobotSpec.Price);
                Revision++;
                return UI.Localization.Text("giant.removed");
            }
            robot.Toggle();
            return UI.Localization.Text(robot.State == RobotState.Stopped ? "giant.halted"
                : robot.State == RobotState.Finished ? "giant.finished" : "giant.started");
        }

        /// <summary>HUD summary: robots working, waiting full, and the volume in all hoppers.</summary>
        public void Status(out int working, out int full, out long held)
        {
            working = full = 0;
            held = 0;
            foreach (var unit in units)
            {
                if (unit.Robot.State == RobotState.Working) working++;
                if (unit.Robot.State == RobotState.Full) full++;
                held += unit.Robot.Hopper.Amount;
            }
        }

        public RobotSnapshot[] Capture()
        {
            var fleet = new RobotSnapshot[units.Count];
            for (int i = 0; i < units.Count; i++) fleet[i] = units[i].Robot.Capture();
            return fleet;
        }

        /// <summary>Applies a validated fleet (load, join, host updates on a guest).</summary>
        public void Restore(RobotSnapshot[] fleet)
        {
            int count = fleet?.Length ?? 0;
            bool changed = count != units.Count;
            while (units.Count > count) Remove(units.Count - 1);
            while (units.Count < count) Add();
            for (int i = 0; i < count; i++)
            {
                var robot = units[i].Robot;
                var centre = robot.Placed ? robot.Area.Centre : default;
                robot.Restore(fleet[i], AreaAt);
                if (!robot.Placed || centre != robot.Area.Centre) { units[i].Snapped = false; changed = true; }
            }
            if (changed) Revision++;
        }

        public static void Validate(RobotSnapshot[] fleet) => GiantRobot.ValidateFleet(fleet, GiantRobotSpec.HopperCapacity);

        private Unit Add()
        {
            var unit = new Unit { Robot = new GiantRobot(GiantRobotSpec.HopperCubicMetres, foundation, planet ? planet.Strata : null) };
            unit.Body = new GameObject("Großroboter").transform;
            unit.Body.SetParent(transform, false);
            var model = MachineModels.SpawnFitted(models, GameModel.MiningMech, unit.Body, finish, BodySize, out var bounds);
            if (!model)
            {
                FieldProps.Part(unit.Body, "Rumpf", PrimitiveType.Cube, Vector3.up * 5.5f, new Vector3(5, 3.5f, 5), Orange, finish);
                for (int i = 0; i < 4; i++)
                    FieldProps.Part(unit.Body, "Bein", PrimitiveType.Cube, new Vector3(i % 2 == 0 ? -2.4f : 2.4f, 2, i < 2 ? -2.4f : 2.4f),
                        new Vector3(.9f, 4, .9f), new Color(.17f, .24f, .27f), finish);
                FieldProps.Part(unit.Body, "Grabarm", PrimitiveType.Cylinder, new Vector3(0, 4.5f, 3.6f), new Vector3(1.4f, 2.2f, 1.4f),
                    new Color(.62f, .38f, .95f), finish).transform.localRotation = Quaternion.Euler(70, 0, 0);
            }
            var box = unit.Body.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            // Ignore Raycast: build previews and placement overlap look through it, aiming with E (all layers) hits it.
            unit.Body.gameObject.layer = 2;
            unit.Hit = box;
            unit.Lamp = FieldProps.Part(unit.Body, "Statusleuchte", PrimitiveType.Sphere, Vector3.up * (bounds.max.y + .5f),
                Vector3.one * .9f, Mint, finish).GetComponent<Renderer>();
            unit.Body.gameObject.SetActive(false);
            units.Add(unit);
            return unit;
        }

        private void Remove(int index)
        {
            var unit = units[index];
            // A running stroke must not keep booking into a robot that no longer exists.
            unit.Robot.Restore(null, AreaAt);
            foreach (var edge in unit.Outline) Destroy(edge);
            if (unit.Body) Destroy(unit.Body.gameObject);
            units.RemoveAt(index);
        }

        private void Update()
        {
            if (units.Count == 0) return;
            if (!Replica)
            {
                for (int i = 0; i < units.Count; i++) units[i].Robot.Advance(Time.deltaTime, enqueue);
                if (Time.time >= nextUnload && beams != null)
                {
                    // Each nearby hopper takes the material of its port; the rest waits in the robot.
                    nextUnload = Time.time + .25f;
                    for (int i = 0; i < units.Count; i++)
                        if (units[i].Robot.Hopper.Amount > 0) beams.Feed(units[i].Robot.Hopper, units[i].Body.position, GiantRobotSpec.UnloadRange);
                }
            }
            for (int i = 0; i < units.Count; i++) Animate(units[i]);
        }

        private void Animate(Unit unit)
        {
            var robot = unit.Robot;
            if (!robot.Placed) { unit.Body.gameObject.SetActive(false); return; }
            var area = robot.Area;
            if (!unit.Outlined || unit.OutlinedCentre != area.Centre) BuildOutline(unit);
            if (!unit.Body.gameObject.activeSelf) unit.Body.gameObject.SetActive(true);
            var stroke = robot.CurrentStroke;
            // The body stands one row behind the stroke on top of the layer it cuts.
            Vector3 local = (stroke.From + stroke.To) * .5f + area.Up * (GiantRobotSpec.StrokeSpacing * .5f) - area.Forward * GiantRobotSpec.StrokeSpacing;
            Vector3 target = planet.transform.TransformPoint(local);
            Vector3 up = (target - planet.transform.position).normalized;
            if (!unit.Snapped) { unit.Body.position = target; unit.Snapped = true; }
            bool moving = (unit.Body.position - target).sqrMagnitude > .01f;
            unit.Body.position = Vector3.MoveTowards(unit.Body.position, target, Time.deltaTime * 4);
            Vector3 facing = robot.Facing != Vector3.zero ? robot.Facing : area.Forward;
            Vector3 forward = Vector3.ProjectOnPlane(planet.transform.TransformDirection(facing), up);
            if (forward.sqrMagnitude > 1e-6f) unit.Body.rotation = Quaternion.LookRotation(forward, up);
            bool working = robot.State == RobotState.Working;
            if (moving || working) unit.Walk += Time.deltaTime * (moving ? 3 : 1.2f);
            if (robot.Strokes != unit.DustStrokes)
            {
                unit.DustStrokes = robot.Strokes;
                dust.Burst(planet.transform.TransformPoint((stroke.From + stroke.To) * .5f), up, up, MaterialId.Stone);
            }
            Color color = robot.State switch
            {
                RobotState.Working => Mint, RobotState.Full => Amber, RobotState.Finished => Blue, _ => Grey
            };
            tint.SetColor(TintId, color);
            unit.Lamp.SetPropertyBlock(tint);
            bool showArea = robot.State != RobotState.Finished;
            foreach (var edge in unit.Outline) if (edge.activeSelf != showArea) edge.SetActive(showArea);
        }

        private void BuildOutline(Unit unit)
        {
            unit.Outlined = true;
            unit.OutlinedCentre = unit.Robot.Area.Centre;
            foreach (var edge in unit.Outline) Destroy(edge);
            unit.Outline.Clear();
            AreaCorners(unit.Robot.Area.Centre, areaCorners);
            for (int i = 0; i < 4; i++)
            {
                unit.Outline.Add(Edge(areaCorners[i], areaCorners[(i + 1) % 4]));
                unit.Outline.Add(Edge(areaCorners[4 + i], areaCorners[4 + (i + 1) % 4]));
                unit.Outline.Add(Edge(areaCorners[i], areaCorners[4 + i]));
            }
        }

        private GameObject Edge(Vector3 from, Vector3 to)
        {
            var edge = FieldProps.Part(transform, "Großroboter-Bereich", PrimitiveType.Cube, Vector3.zero, Vector3.one, Amber, finish);
            edge.transform.position = (from + to) * .5f;
            edge.transform.rotation = Quaternion.LookRotation(to - from, (from - planet.transform.position).normalized);
            edge.transform.localScale = new Vector3(.12f, .12f, Vector3.Distance(from, to));
            return edge;
        }

        private void OnDestroy()
        {
            foreach (var unit in units) unit.Robot.Restore(null, AreaAt);
            if (finish) Destroy(finish);
        }
    }

    /// <summary>Fits Blender models of large machines to a target size (the exports have arbitrary scale).</summary>
    internal static class MachineModels
    {
        /// <summary>
        /// Spawns a model under <paramref name="parent"/> and scales it uniformly to fit <paramref name="size"/>
        /// (x width, y height, z length), foot on the parent origin. <paramref name="bounds"/> is the fitted box in
        /// parent space (the requested box when no model is assigned). Returns null without a model.
        /// </summary>
        public static Transform SpawnFitted(ModelLibrary models, GameModel model, Transform parent, Material finish, Vector3 size,
            out Bounds bounds)
        {
            bounds = new Bounds(Vector3.up * size.y * .5f, size);
            var instance = models ? models.Spawn(model, parent, finish) : null;
            if (!instance) return null;
            var renderers = instance.GetComponentsInChildren<Renderer>();
            bool any = false;
            var measured = new Bounds();
            foreach (var renderer in renderers)
            {
                var b = renderer.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var corner = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                    var local = parent.InverseTransformPoint(corner);
                    if (!any) { measured = new Bounds(local, Vector3.zero); any = true; }
                    else measured.Encapsulate(local);
                }
            }
            if (!any || measured.size.x < 1e-4f || measured.size.y < 1e-4f || measured.size.z < 1e-4f) return instance;
            float scale = Mathf.Min(size.x / measured.size.x, Mathf.Min(size.y / measured.size.y, size.z / measured.size.z));
            Vector3 origin = instance.localPosition;
            Vector3 foot = new Vector3(measured.center.x, measured.min.y, measured.center.z);
            instance.localScale *= scale;
            instance.localPosition = -(foot - origin) * scale;
            bounds = new Bounds(Vector3.up * measured.size.y * scale * .5f, measured.size * scale);
            return instance;
        }
    }
}
