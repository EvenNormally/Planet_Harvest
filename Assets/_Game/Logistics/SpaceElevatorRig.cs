using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>A plot on the deck (model marker SE_Slot_XX): centre on the deck and its direction around the tower.</summary>
    public readonly struct DeckSlot
    {
        /// <summary>1-based reservation order of container plots; 0 = intake hopper plot.</summary>
        public readonly int Index;
        public readonly float Angle;
        /// <summary>Plot centre on the walking surface (elevator-local).</summary>
        public readonly Vector3 Local;

        public DeckSlot(int index, float angle, Vector3 local)
        {
            Index = index;
            Angle = angle;
            Local = local;
        }

        /// <summary>Rotation of the plot frame: local +z points away from the tower.</summary>
        public Quaternion Rotation => Quaternion.Euler(0, Angle, 0);
    }

    /// <summary>Beam receiver of one container plot (SE_Port_XX with ring, status light and sign).</summary>
    public sealed class PortPart
    {
        public int Index;
        public float Angle;
        public Transform Root, Sign;
        public readonly List<Renderer> Rings = new List<Renderer>(), Lights = new List<Renderer>();
        public Collider Collider;
        /// <summary>Elevator-local centre of the receiver ring (beam target).</summary>
        public Vector3 Receiver;
    }

    /// <summary>One ramp of the platform (bridge modules connector, straight, ramp, support), laid against the terrain.</summary>
    public sealed class RampSet
    {
        public string Prefix;
        public float Yaw;
        public Transform Straight, Ramp, Support, ExtraSupport;
        /// <summary>Ramp foot on the ground (world); the first hinge while the bridge is retracted.</summary>
        public Vector3 Foot;
        public float DownPitch;
        /// <summary>Result of the last lay: anything but <see cref="BridgeFit.Laid"/> retracts the bridge (grav lift).</summary>
        public BridgeFit Fit = BridgeFit.Laid;
        public bool Laid => Fit == BridgeFit.Laid;
        /// <summary>Geometry of the last lay in the ramp frame (elevator-local turned by <see cref="Yaw"/>).</summary>
        public BridgeGeometry Geometry;
        /// <summary>First hinge at the connector (world, last lay).</summary>
        public Vector3 Hinge;
        /// <summary>Frame point to world (elevator model frame turned by the yaw).</summary>
        public Vector3 ToWorld(Vector3 frame) => owner.TransformPoint(Quaternion.Euler(0, Yaw, 0) * frame);
        /// <summary>World point to the ramp frame.</summary>
        public Vector3 ToFrame(Vector3 world) => Quaternion.Euler(0, -Yaw, 0) * owner.InverseTransformPoint(world);
        /// <summary>The platform's up axis (world).</summary>
        public Vector3 Up => owner.up;
        internal Transform owner;
        internal Func<Vector3, float?> frameProbe;
        /// <summary>First ground from the sky along a line (frame point and direction), see <see cref="BridgePlanner.FindLanding"/>.</summary>
        internal Func<Vector3, Vector3, Vector3?> skyGround;
    }

    /// <summary>
    /// Runtime side of the orbital cannon model (Tools/Blender/kanone; the class keeps its name from the space elevator
    /// it replaced, ENTSCHEIDUNGEN.md #363): finds its parts by name, derives every measure from the model instead of
    /// hard-coded numbers, and drives the moving parts from game state: barrel segments grow with completed contracts,
    /// the carriage with the loader arm runs round the breech on the ring rail and rides the upright rail, chamber lamps count the containers in the barrel, beacons blink,
    /// the barrel recoils on a shot. The bridge is laid hinge by hinge along the planet curvature.
    /// All positions are local to the elevator root (y = original surface, +z = bridge side).
    /// </summary>
    public sealed class SpaceElevatorRig
    {
        private static readonly int GlowId = Shader.PropertyToID("_Glow"), TintId = Shader.PropertyToID("_Tint");
        public const int SegmentCount = 8;

        private readonly Transform root;
        private readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        private readonly List<Transform> segments = new List<Transform>();
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private Transform cabin, crown, shaftCollider, towerBase;
        private Vector3 cabinRest;
        private Quaternion cabinRestTurn = Quaternion.identity;
        private Collider[] carriageColliders = Array.Empty<Collider>();
        private bool carriageSolid = true;
        private readonly Dictionary<Mining.ContainerKind, Transform> capsules = new Dictionary<Mining.ContainerKind, Transform>();
        private Transform anyCapsule;
        private Vector3 crownRest, shaftRest, shaftScale;
        /// <summary>Parts that stand on the top barrel segment and come down with a shorter barrel (rail head, top gallery).</summary>
        private readonly List<(Transform part, Vector3 rest)> crownParts = new List<(Transform, Vector3)>();
        /// <summary>Rail pieces beside the barrel segments, shown with their segment.</summary>
        private readonly List<Transform> rails = new List<Transform>();
        private readonly List<(Transform rod, Vector3 scale, float length)> recoilRods = new List<(Transform, Vector3, float)>();
        private readonly List<(Renderer renderer, int slot)>[] chamberGlow =
        {
            new List<(Renderer, int)>(), new List<(Renderer, int)>(), new List<(Renderer, int)>(), new List<(Renderer, int)>()
        };
        private readonly List<(Renderer renderer, int slot)> fireGlow = new List<(Renderer, int)>();
        private readonly List<Transform> bays = new List<Transform>();
        private Transform fireLever;
        private Quaternion fireLeverRest;
        private Vector3 fireLeverAxis = Vector3.right;
        /// <summary>Glow slots of each barrel segment (gallery lamps): they answer to the climbing charge.</summary>
        private readonly List<List<(Renderer renderer, int slot)>> segmentGlow = new List<List<(Renderer, int)>>();
        private bool segmentsLit;
        /// <summary>Values the glow parts show: a property block is only written again when its value changed (NaN = write).</summary>
        private float shownBeacon = float.NaN, shownReady = float.NaN;
        private Color shownStatus = Unshown;
        private readonly float[] shownChamber = { float.NaN, float.NaN, float.NaN, float.NaN };
        private static readonly Color Unshown = new Color(float.NaN, 0, 0, 0);

        private void ForgetShown()
        {
            shownBeacon = shownReady = float.NaN;
            shownStatus = Unshown;
            for (int i = 0; i < shownChamber.Length; i++) shownChamber[i] = float.NaN;
        }
        private readonly List<BeaconPart> beacons = new List<BeaconPart>();
        private readonly Dictionary<(Mesh, int), Mesh> clippedBeacons = new Dictionary<(Mesh, int), Mesh>();
        private readonly List<(Renderer renderer, int slot)> beaconGlow = new List<(Renderer, int)>(), statusGlow = new List<(Renderer, int)>();
        /// <summary>
        /// The beacons of one level of detail: one mesh for the masts on the deck, which stand, and the lamps on the barrel, which
        /// ride with its recoil. <see cref="Shown"/> is a copy of this rig, never the imported mesh.
        /// </summary>
        private sealed class BeaconPart
        {
            public MeshFilter Filter;
            public Mesh Full, Shown;
            public Vector3[] Rest, Moved;
            /// <summary>Vertices of the lamps on the barrel.</summary>
            public int[] OnBarrel;
        }

        private int built = -1;
        private float builtDrop, shownKick;
        private Vector3[] segmentRest;
        private readonly List<RampSet> ramps = new List<RampSet>();
        private readonly List<DeckSlot> slots = new List<DeckSlot>();
        private readonly List<PortPart> ports = new List<PortPart>();
        /// <summary>Drive pinions on the racks of the shaft: rest turn, axis in the parent's space, pitch radius.</summary>
        private readonly List<(Transform part, Quaternion rest, Vector3 axis, float radius)> drivePinions =
            new List<(Transform, Quaternion, Vector3, float)>();
        /// <summary>Brake jaws on the shaft: rest place, way out in the parent's space (already times the travel).</summary>
        private readonly List<(Transform part, Vector3 rest, Vector3 way)> driveClamps = new List<(Transform, Vector3, Vector3)>();
        private float shownTravel = float.NaN, shownOpen = float.NaN;
        /// <summary>Container plots on the deck in reservation order (index 1..n).</summary>
        public IReadOnlyList<DeckSlot> Slots => slots;
        /// <summary>The intake hopper plot (index 0), or null on models without plots.</summary>
        public DeckSlot? IntakeSlot { get; private set; }
        public IReadOnlyList<PortPart> Ports => ports;
        public IReadOnlyList<RampSet> Ramps => ramps;
        /// <summary>
        /// #532: the cannon stands on a shaft down to the planet heart instead of legs. One repeatable piece of it (model
        /// part SE_Shaft_Segment, pivot at its bottom, <see cref="ShaftSegmentLength"/> long) and the anchor on the heart
        /// (SE_Shaft_Foot, pivot on the heart top); <see cref="CannonShaft"/> stacks them on the planet. Null on a model
        /// without a shaft.
        /// </summary>
        public Transform ShaftSegment { get; }
        public Transform ShaftFoot { get; }
        public float ShaftSegmentLength { get; }
        public int DrivePinions => drivePinions.Count;
        public int DriveClamps => driveClamps.Count;
        /// <summary>Radius of the container plot centres.</summary>
        public float RingRadius { get; }
        /// <summary>Outer radius of the tower foot on the deck.</summary>
        public float TowerFoot { get; }

        public float SegmentHeight { get; }
        /// <summary>Platform warning (sinking): beacons flash fast and amber.</summary>
        public bool Alarm { get; set; }
        public float PlatformRadius { get; }
        /// <summary>Walkable deck height above the elevator origin.</summary>
        public float DeckHeight { get; }
        /// <summary>Lowest point of the platform slab above the origin (ground must stay below it).</summary>
        public float SlabBottom { get; }
        /// <summary>Full travel of the loader carriage along the complete barrel (model property ph_travel_max).</summary>
        public float FullTravel { get; }
        /// <summary>
        /// Cylinder round the shaft below the tower (model volume COL_CoreAnchor_Keepout). Its ground is not
        /// protected (#531); the sinking slab sweeps what is left of it and the lowering check leaves it out.
        /// </summary>
        public float KeepoutRadius { get; }
        public float KeepoutBottom { get; }
        public float KeepoutTop { get; }
        /// <summary>The rail carriage the loader arm stands on (model name SE_Cabin, kept from the elevator).</summary>
        public Transform Cabin => cabin;
        public Transform Model => root;
        /// <summary>Loader arm on the carriage, or null on models without one.</summary>
        public LoaderArm Arm { get; }
        /// <summary>
        /// Pedestals of the containers in the ring round the barrel (SE_Bay_XX, pivot = foot of the container): bay i belongs
        /// to material i of the freight program, like the plots.
        /// </summary>
        public IReadOnlyList<Transform> Bays => bays;
        /// <summary>Name of the container templates; the kind follows ("SE_Capsule_Barrel"). Older models have one template of this name.</summary>
        public const string CapsulePrefix = "SE_Capsule";
        /// <summary>Kinds the model has a template of its own for.</summary>
        public int CapsuleKinds => capsules.Count;
        /// <summary>
        /// Hidden template of a container (pivot at its foot, neck at the top). A kind the model does not know gets the first
        /// template there is; null on models without any.
        /// </summary>
        public Transform CapsuleFor(Mining.ContainerKind kind) => capsules.TryGetValue(kind, out var template) ? template : anyCapsule;
        /// <summary>Firing console on the deck, or null.</summary>
        public Transform FireConsole { get; }
        /// <summary>Hatch that swallows what is sold on the spot (local point), null on models without one.</summary>
        public Vector3? Buyer { get; }
        /// <summary>Foot of the lowest barrel segment on the breech (local height).</summary>
        public float BarrelFoot => segmentRest.Length > 0 ? segmentRest[0].y : DeckHeight + 7;
        /// <summary>Centre of the muzzle's mouth of the barrel as built (local).</summary>
        public Vector3 Muzzle => new Vector3(0, CrownTop, 0);
        /// <summary>Inner radius of the muzzle a container must pass (m).</summary>
        public float MuzzleRadius { get; } = 3.2f;
        /// <summary>Local position of the resource hopper (beam intake, drop target).</summary>
        public Vector3 Intake { get; }
        public int BuiltSegments => built;
        /// <summary>Carriage travel along the barrel as built.</summary>
        public float Travel => FullTravel - (SegmentCount - Mathf.Max(0, built)) * SegmentHeight;
        /// <summary>Main ramp (+z) modules; see <see cref="Ramps"/> for all ramps.</summary>
        public Transform Bridge => ramps.Count > 0 ? ramps[0].Straight : null;
        public Transform Ramp => ramps.Count > 0 ? ramps[0].Ramp : null;
        public Transform Support => ramps.Count > 0 ? ramps[0].Support : null;
        public Transform ExtraSupport => ramps.Count > 0 ? ramps[0].ExtraSupport : null;
        /// <summary>Centre of the landing pad beyond the platform (local), null on models without one (v4).</summary>
        public Vector3? JetpackDock { get; }
        /// <summary>
        /// Base teleporter on the deck (v5, SE_Teleporter): stand surface, interaction centre and return point in one
        /// place (pivot = pad centre on the walking surface). Null on models without one.
        /// </summary>
        public Transform Teleporter { get; }
        /// <summary>Teleporter balcony beyond the rim (local centre of its slab, radius, underside height); radius 0 without one.</summary>
        public Vector3 BalconyCentre { get; }
        public float BalconyRadius { get; }
        public float BalconyBottom { get; }

        /// <summary>True if a local point lies over the teleporter balcony (plan view, plus <paramref name="margin"/>).</summary>
        public bool OnBalcony(Vector3 local, float margin = 0) =>
            BalconyRadius > 0 && Vector2.Distance(new Vector2(local.x, local.z), new Vector2(BalconyCentre.x, BalconyCentre.z)) <
            BalconyRadius + margin;
        /// <summary>Main ramp foot on the ground after <see cref="LayBridge"/> (world).</summary>
        public Vector3 BridgeFoot => ramps.Count > 0 ? ramps[0].Foot : root.position;
        public float BridgeDownPitch => ramps.Count > 0 ? ramps[0].DownPitch : 0;

        public SpaceElevatorRig(Transform model)
        {
            root = model;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if ((t.name.StartsWith("SE_") || t.name.StartsWith("COL_")) && !t.name.Contains("_LOD"))
                    parts.TryAdd(t.name, t);
            cabin = Part("SE_Cabin");
            if (cabin)
            {
                cabinRest = cabin.localPosition;
                cabinRestTurn = cabin.localRotation;
            }
            crown = Part("SE_Tower_Crown");
            shaftCollider = Part("COL_Tower_Shaft");
            towerBase = Part("SE_Tower_Base");
            foreach (var (prefix, yaw) in new[] { ("SE_Bridge", 0f), ("SE_BridgeB", 180f) })
            {
                var set = new RampSet { Prefix = prefix, Yaw = yaw, Straight = Part(prefix + "_Straight"), Ramp = Part(prefix + "_Ramp"),
                    Support = Part(prefix + "_Support"), owner = model };
                // One cached probe per ramp: laying runs every frame while the platform sinks (no allocation per lay).
                set.frameProbe = frame => heightProbe?.Invoke(set.ToWorld(frame));
                if (set.Straight && set.Ramp) ramps.Add(set);
            }
            var platform = Info("SE_Platform");
            var platformPart = Part("SE_Platform");
            PlatformRadius = platform ? (platform.PlatformRadius > 0 ? platform.PlatformRadius : platform.Bounds.extents.x) : 7.7f;
            RingRadius = platform && platform.RingRadius > 0 ? platform.RingRadius : PlatformRadius * .78f;
            TowerFoot = platform && platform.TowerFoot > 0 ? platform.TowerFoot : 6.25f;
            DeckHeight = platformPart ? platformPart.localPosition.y : 1.65f;
            SlabBottom = platformPart && platform ? platformPart.localPosition.y + platform.Bounds.min.y : .2f;
            FullTravel = Info("SE_Cabin") ? Info("SE_Cabin").TravelMax : 36.6f;
            var keep = Part("COL_CoreAnchor_Keepout");
            var keepInfo = Info("COL_CoreAnchor_Keepout");
            if (keep && keepInfo)
            {
                KeepoutRadius = keepInfo.Bounds.extents.x;
                KeepoutBottom = keep.localPosition.y + keepInfo.Bounds.min.y;
                KeepoutTop = keep.localPosition.y + keepInfo.Bounds.max.y;
            }
            ShaftSegment = Part("SE_Shaft_Segment");
            ShaftFoot = Part("SE_Shaft_Foot");
            var pieceInfo = Info("SE_Shaft_Segment");
            ShaftSegmentLength = pieceInfo && pieceInfo.Length > 0 ? pieceInfo.Length : pieceInfo ? pieceInfo.Bounds.size.y : 0;
            var hopper = Part("COL_ResourceHopper");
            Intake = hopper ? root.InverseTransformPoint(hopper.position) : new Vector3(5.3f, 2.6f, 0);
            foreach (var t in parts.Values)
                if (t.name.StartsWith("SE_Tower_Segment")) segments.Add(t);
            segments.Sort((a, b) => a.localPosition.y.CompareTo(b.localPosition.y));
            SegmentHeight = segments.Count > 1 ? segments[1].localPosition.y - segments[0].localPosition.y : 4.4f;
            segmentRest = new Vector3[segments.Count];
            for (int i = 0; i < segments.Count; i++)
            {
                segmentRest[i] = segments[i].localPosition;
                var lamps = new List<(Renderer, int)>();
                CollectGlow(segments[i], lamps);
                segmentGlow.Add(lamps);
            }
            if (crown) crownRest = crown.localPosition;
            if (shaftCollider) { shaftRest = shaftCollider.localPosition; shaftScale = shaftCollider.localScale; }
            CollectCannon();
            Arm = LoaderArm.Create(root, Part("SE_Arm_Turret"), Part("SE_Arm_Upper"), Part("SE_Arm_Fore"), Part("SE_Arm_Wrist"), Part("SE_Arm_Tip"));
            if (Arm != null)
                for (int i = 1; i <= 6; i++) Arm.AddClaw(Part($"SE_Arm_Claw_{i:00}"));
            bool ownHulls = false;
            foreach (string name in parts.Keys) ownHulls |= name.StartsWith("COL_Arm");
            if (Arm != null && !ownHulls) Arm.AddColliders();
            if (cabin) carriageColliders = cabin.GetComponentsInChildren<Collider>(true);
            anyCapsule = Part(CapsulePrefix);
            foreach (Mining.ContainerKind kind in Enum.GetValues(typeof(Mining.ContainerKind)))
            {
                var template = Part(CapsulePrefix + "_" + kind);
                if (!template) continue;
                capsules[kind] = template;
                template.gameObject.SetActive(false);
                if (!anyCapsule) anyCapsule = template;
            }
            if (anyCapsule) anyCapsule.gameObject.SetActive(false);
            FireConsole = Part("SE_FireConsole");
            fireLever = Part("SE_FireLever");
            if (fireLever)
            {
                // The lever turns about the tangent of the deck circle at the console: its top swings away from the barrel.
                fireLeverRest = Quaternion.Inverse(root.rotation) * fireLever.rotation;
                Vector3 radial = root.InverseTransformPoint((FireConsole ? FireConsole : fireLever).position);
                radial.y = 0;
                fireLeverAxis = radial.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, radial.normalized) : Vector3.right;
            }
            CollectGlow(Part("SE_FireConsole_Light"), fireGlow);
            var buyer = Part("SE_Buyer");
            Buyer = buyer ? root.InverseTransformPoint(buyer.position) : (Vector3?)null;
            var crownInfo = Info("SE_Tower_Crown");
            // The bore: ph_ring_radius on the muzzle, else two thirds of its outer radius.
            if (crownInfo && crownInfo.RingRadius > 0) MuzzleRadius = crownInfo.RingRadius;
            else if (crownInfo && crownInfo.Bounds.extents.x > 0) MuzzleRadius = crownInfo.Bounds.extents.x * .65f;
            var beaconRoot = Part("SE_Beacons");
            if (beaconRoot)
                foreach (var filter in beaconRoot.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh) beacons.Add(Beacon(filter));
            CollectGlow(beaconRoot, beaconGlow);
            // The warning lamps of the shaft drive blink with the beacons (fast and bright while the platform sinks).
            CollectGlow(Part("SE_Shaft_Signal"), beaconGlow);
            CollectGlow(Part("SE_StatusDisplay"), statusGlow);
            // The model's decorative containers (ph_optional) would double the gameplay containers on the deck.
            foreach (var t in parts.Values)
                if (t.name.StartsWith("SE_Prop_Container") && t.GetComponent<ModelPart>() is { Optional: true }) t.gameObject.SetActive(false);
            var dock = Part("SE_JetpackDock");
            JetpackDock = dock ? root.InverseTransformPoint(dock.position) : (Vector3?)null;
            Teleporter = Part("SE_Teleporter");
            // The balcony slab collider gives centre, radius and underside (read from the model, no fixed numbers).
            var balcony = Part("COL_Teleporter_Deck");
            var balconyInfo = Info("COL_Teleporter_Deck");
            if (balcony && balconyInfo)
            {
                BalconyCentre = root.InverseTransformPoint(balcony.position);
                BalconyRadius = balconyInfo.Bounds.extents.x;
                BalconyBottom = BalconyCentre.y + balconyInfo.Bounds.min.y;
            }
            CollectPlots();
        }

        /// <summary>Deck plots, beam ports and the shaft drive of the model (all read from the model, no fixed numbers).</summary>
        private void CollectPlots()
        {
            foreach (var t in parts.Values)
            {
                var info = t.GetComponent<ModelPart>();
                if (!info) continue;
                if (t.name.StartsWith("SE_Slot_"))
                {
                    var plot = new DeckSlot(info.Slot, info.SlotAngle, new Vector3(t.localPosition.x, DeckHeight, t.localPosition.z));
                    if (info.Slot == 0) IntakeSlot = plot;
                    else if (info.Slot > 0) slots.Add(plot);
                }
                else if (t.name == WaterPortName)
                    WaterPort = new PortPart { Index = 0, Root = t, Receiver = root.InverseTransformPoint(t.position) };
                else if (t.name.StartsWith("SE_Port_") && info.Port > 0 && !t.name.EndsWith("_Ring") && !t.name.EndsWith("_Light") && !t.name.EndsWith("_Sign"))
                {
                    var port = new PortPart { Index = info.Port, Root = t, Receiver = root.InverseTransformPoint(t.position) };
                    port.Angle = Mathf.Atan2(port.Receiver.x, port.Receiver.z) * Mathf.Rad2Deg;
                    ports.Add(port);
                }
                else if (t.name.StartsWith("SE_Shaft_Pinion_") && t.parent)
                {
                    // Parts carry no turn of their own: the axle is the tangent at the pinion's place round the shaft.
                    Vector3 at = root.InverseTransformPoint(t.position);
                    Vector3 axis = ShaftPlan.PinionAxis(Vector3.up, new Vector3(at.x, 0, at.z));
                    drivePinions.Add((t, t.localRotation, t.parent.InverseTransformDirection(root.TransformDirection(axis)),
                        info.Length > 0 ? info.Length : .4f));
                }
                else if (t.name.StartsWith("SE_Shaft_Clamp_") && t.parent)
                {
                    Vector3 at = root.InverseTransformPoint(t.position);
                    Vector3 away = new Vector3(at.x, 0, at.z).normalized * info.TravelMax;
                    driveClamps.Add((t, t.localPosition, t.parent.InverseTransformVector(root.TransformVector(away))));
                }
            }
            slots.Sort((a, b) => a.Index.CompareTo(b.Index));
            ports.Sort((a, b) => a.Index.CompareTo(b.Index));
            if (WaterPort != null)
            {
                WaterPort.Angle = Mathf.Atan2(WaterPort.Receiver.x, WaterPort.Receiver.z) * Mathf.Rad2Deg;
                WaterPort.Sign = Part(WaterPortName + "_Sign");
                Collect(Part(WaterPortName + "_Ring"), WaterPort.Rings);
                Collect(Part(WaterPortName + "_Light"), WaterPort.Lights);
                var proxy = Part("COL_WaterPort");
                WaterPort.Collider = proxy ? proxy.GetComponent<Collider>() : null;
            }
            foreach (var port in ports)
            {
                port.Sign = Part($"SE_Port_{port.Index:00}_Sign");
                Collect(Part($"SE_Port_{port.Index:00}_Ring"), port.Rings);
                Collect(Part($"SE_Port_{port.Index:00}_Light"), port.Lights);
                var proxy = Part($"COL_Port_{port.Index:00}");
                port.Collider = proxy ? proxy.GetComponent<Collider>() : null;
            }
        }

        private static void Collect(Transform owner, List<Renderer> list)
        {
            if (!owner) return;
            list.AddRange(owner.GetComponentsInChildren<Renderer>(true));
        }

        /// <summary>Name of the water connection in the model (#239): feed ring with riser at the tower, no container plot.</summary>
        public const string WaterPortName = "SE_WaterPort";

        /// <summary>The model's water connection, or null on models without one (the plot's own port serves then).</summary>
        public PortPart WaterPort { get; private set; }

        /// <summary>
        /// Lets the water connection serve port <paramref name="index"/> (the water material's plot, #239): it takes the
        /// place of that plot's port in <see cref="Ports"/> and the plot's own receiver is hidden. Without a water connection
        /// in the model nothing changes. Called once by the elevator after the containers are laid out.
        /// </summary>
        public void UseWaterPort(int index)
        {
            if (WaterPort == null || index <= 0 || WaterPort.Index == index) return;
            for (int i = ports.Count - 1; i >= 0; i--)
            {
                if (ports[i].Index != index) continue;
                if (ports[i].Root) ports[i].Root.gameObject.SetActive(false);
                ports.RemoveAt(i);
            }
            if (WaterPort.Index > 0) ports.Remove(WaterPort);
            WaterPort.Index = index;
            // Aiming at the connection (BuildPlanner.PortOf) names the water's port.
            if (WaterPort.Root)
            {
                var part = WaterPort.Root.GetComponent<Art.ModelPart>();
                if (!part) part = WaterPort.Root.gameObject.AddComponent<Art.ModelPart>();
                part.AssignPort(index);
            }
            ports.Add(WaterPort);
            ports.Sort((a, b) => a.Index.CompareTo(b.Index));
        }

        /// <summary>Port of a container plot (same index), or null.</summary>
        public PortPart PortOf(int slotIndex)
        {
            foreach (var port in ports) if (port.Index == slotIndex) return port;
            return null;
        }

        private Transform Part(string name) => parts.TryGetValue(name, out var t) ? t : null;
        private ModelPart Info(string name) => Part(name) ? Part(name).GetComponent<ModelPart>() : null;

        private static void CollectGlow(Transform owner, List<(Renderer, int)> list)
        {
            if (!owner) return;
            foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) if (ModelLibrary.IsGlow(slots[i])) list.Add((renderer, i));
            }
        }


        /// <summary>Shows the first <paramref name="count"/> tower segments; crown, ring and tether sit on the last one.</summary>
        public void SetBuilt(int count)
        {
            count = Mathf.Clamp(count, 1, segments.Count);
            if (count == built) return;
            built = count;
            for (int i = 0; i < segments.Count; i++) segments[i].gameObject.SetActive(i < count);
            float drop = builtDrop = (segments.Count - count) * SegmentHeight;
            Vector3 down = Vector3.down * drop;
            SinkBarrelLamps(0);
            shownKick = 0;
            for (int i = 0; i < segments.Count; i++) segments[i].localPosition = segmentRest[i];
            if (crown) crown.localPosition = crownRest + down;
            foreach (var (part, rest) in crownParts) part.localPosition = rest + down;
            for (int i = 0; i < rails.Count; i++) rails[i].gameObject.SetActive(i < count);
            if (shaftCollider)
            {
                // The shaft proxy spans from the tower base to the crown; shrink it with the missing segments.
                var info = shaftCollider.GetComponent<ModelPart>();
                float full = info ? info.Bounds.size.y : 40;
                float factor = Mathf.Max(.1f, (full - drop) / full);
                shaftCollider.localScale = new Vector3(shaftScale.x, shaftScale.y * factor, shaftScale.z);
                shaftCollider.localPosition = shaftRest + Vector3.down * drop * .5f;
            }
            float top = (crown ? crown.localPosition.y : 40) + 12 * SpaceElevatorModel.Scale;
            foreach (var beacon in beacons)
                beacon.Filter.sharedMesh = beacon.Shown =
                    ClipBelow(beacon.Full, top - root.InverseTransformPoint(beacon.Filter.transform.position).y, count);
        }

        private BeaconPart Beacon(MeshFilter filter)
        {
            var part = new BeaconPart { Filter = filter, Full = filter.sharedMesh, Rest = filter.sharedMesh.vertices };
            part.Moved = (Vector3[])part.Rest.Clone();
            float foot = BarrelFoot - root.InverseTransformPoint(filter.transform.position).y;
            var above = new List<int>();
            for (int i = 0; i < part.Rest.Length; i++) if (part.Rest[i].y > foot) above.Add(i);
            part.OnBarrel = above.ToArray();
            return part;
        }

        /// <summary>
        /// Lets the lamps on the barrel sink with it (m); they are a few hundred vertices, written only while the barrel moves
        /// and without garbage. The bounds of the mesh stay those of the barrel at rest.
        /// </summary>
        private void SinkBarrelLamps(float kick)
        {
            foreach (var beacon in beacons)
            {
                if (!beacon.Shown || beacon.OnBarrel.Length == 0) continue;
                foreach (int i in beacon.OnBarrel) beacon.Moved[i].y = beacon.Rest[i].y - kick;
                beacon.Shown.SetVertices(beacon.Moved);
            }
        }

        /// <summary>
        /// Beacons are one mesh over the full height: a copy with only the triangles below the built tower top. It keeps all
        /// vertices, so <see cref="SinkBarrelLamps"/> moves every copy alike.
        /// </summary>
        private Mesh ClipBelow(Mesh full, float height, int key)
        {
            if (clippedBeacons.TryGetValue((full, key), out var mesh) && mesh) return mesh;
            mesh = UnityEngine.Object.Instantiate(full);
            mesh.name = $"{full.name} (bis Segment {key})";
            mesh.MarkDynamic();
            if (key >= segments.Count)
            {
                clippedBeacons[(full, key)] = mesh;
                return mesh;
            }
            var vertices = full.vertices;
            for (int s = 0; s < full.subMeshCount; s++)
            {
                var triangles = full.GetTriangles(s);
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    float y = (vertices[triangles[i]].y + vertices[triangles[i + 1]].y + vertices[triangles[i + 2]].y) / 3;
                    if (y > height) continue;
                    kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]);
                }
                mesh.SetTriangles(kept, s);
            }
            clippedBeacons[(full, key)] = mesh;
            return mesh;
        }

        /// <summary>
        /// Top edge of the built tower crown (local y of the model root). It rises with every tower segment
        /// (<see cref="SetBuilt"/>) and carries the build height limit of the planet (Buildings.HeightLimit), so the recoil of a
        /// shot does not count.
        /// </summary>
        public float CrownTop
        {
            get
            {
                if (!crown) return 0;
                var info = crown.GetComponent<ModelPart>();
                return crown.localPosition.y + shownKick + (info ? info.Bounds.max.y * crown.localScale.y : 12 * SpaceElevatorModel.Scale);
            }
        }

        /// <summary>Barrel segments, rail pieces, chamber lamps and recoil rods of the cannon (all optional).</summary>
        private void CollectCannon()
        {
            foreach (var t in parts.Values)
            {
                if (t.name.StartsWith("SE_Rail_") && int.TryParse(t.name.Substring(8), out _)) rails.Add(t);
                // Parts the importer already hung under the muzzle (ph_follows) move with it.
                else if ((t.name == "SE_Rail_Crown" || t.name.StartsWith("SE_Crown_")) && t.parent != crown) crownParts.Add((t, t.localPosition));
                else if (t.name.StartsWith("SE_Recoil_"))
                {
                    var info = t.GetComponent<ModelPart>();
                    recoilRods.Add((t, t.localScale, info && info.Length > 0 ? info.Length : 4));
                }
                else if (t.name.StartsWith("SE_Bay_") && int.TryParse(t.name.Substring(7), out _)) bays.Add(t);
                else if (t.name.StartsWith("SE_Chamber_Light_") && int.TryParse(t.name.Substring(17), out int lamp) && lamp >= 1 &&
                         lamp <= chamberGlow.Length)
                    CollectGlow(t, chamberGlow[lamp - 1]);
            }
            rails.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            bays.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        /// <summary>
        /// Carriage height above the rail foot (m), limited to the rail of the barrel as built, and its direction round the
        /// barrel (degrees, <see cref="LoaderMotion.HomeAzimuth"/> = the upright rail, where the model shows it). It turns
        /// about the axis of the model, whose up is the platform's, not the world's.
        /// </summary>
        public void SetCarriage(float height, float azimuthDegrees)
        {
            if (!cabin) return;
            var turn = Quaternion.AngleAxis(azimuthDegrees - LoaderMotion.HomeAzimuth, Vector3.up);
            cabin.localPosition = turn * new Vector3(cabinRest.x, DeckHeight + Mathf.Clamp(height, 0, Travel), cabinRest.z);
            cabin.localRotation = turn * cabinRestTurn;
        }

        /// <summary>
        /// Carriage and arm collide. Off while they run round the breech: nobody who hovers or stands in their way is swept off
        /// or pressed against the barrel.
        /// </summary>
        public bool CarriageSolid
        {
            get => carriageSolid;
            set
            {
                if (carriageSolid == value) return;
                carriageSolid = value;
                foreach (var collider in carriageColliders) if (collider) collider.enabled = value;
            }
        }

        /// <summary>
        /// Living parts: beacons blink, screens show the state, chamber lamps count the containers in the barrel, the
        /// console lamp says "ready to fire". The firing sequence takes over the warning lights, lets the lamps run up the
        /// barrel with the charge, pulls the lever, and the shot kicks barrel and recoil rods.
        /// </summary>
        /// <param name="chambered">Containers of the stage in the barrel.</param>
        /// <param name="stage">Containers the stage needs (the lamps beyond it stay dark).</param>
        /// <param name="armed">Everything is loaded: the console lamp pulses.</param>
        /// <param name="firing">Moment of the firing sequence (idle: default).</param>
        public void Animate(Color status, int chambered, int stage, bool armed, in FiringFrame firing)
        {
            float time = Time.time;
            bool igniting = firing.Phase == FiringPhase.Lock || firing.Phase == FiringPhase.Charge;
            float blink = Alarm || igniting ? (Mathf.Repeat(time, .5f) < .25f ? ModelLibrary.GlowStrength * 1.8f : .2f)
                : Mathf.Repeat(time, 1.6f) < .25f ? ModelLibrary.GlowStrength * 1.4f : .35f;
            // While the charge climbs, the barrel segments are written every frame and may hold lamps of the other groups.
            if (igniting || segmentsLit) ForgetShown();
            if (blink != shownBeacon)
            {
                shownBeacon = blink;
                foreach (var (renderer, slot) in beaconGlow)
                {
                    renderer.GetPropertyBlock(block, slot);
                    block.SetFloat(GlowId, blink);
                    renderer.SetPropertyBlock(block, slot);
                }
            }
            if (status != shownStatus)
            {
                shownStatus = status;
                foreach (var (renderer, slot) in statusGlow)
                {
                    renderer.GetPropertyBlock(block, slot);
                    block.SetColor(TintId, status);
                    renderer.SetPropertyBlock(block, slot);
                }
            }
            for (int i = 0; i < chamberGlow.Length; i++)
            {
                // Locked: all of them flash together. Charging: they run round, faster and faster. Fired: the barrel is empty.
                float glow = firing.Phase == FiringPhase.Lock ? (Mathf.Repeat(firing.Age, .5f) < .25f ? ModelLibrary.GlowStrength * 1.8f : .2f)
                    : firing.Phase == FiringPhase.Charge ? ((int)(firing.Age * (3 + 6 * firing.Charge)) % chamberGlow.Length == i
                        ? ModelLibrary.GlowStrength * 2.2f : .3f + firing.Charge)
                    : firing.Phase == FiringPhase.Flight ? .05f + firing.Flash * ModelLibrary.GlowStrength * 2
                    : i >= stage ? .05f : i < chambered ? ModelLibrary.GlowStrength * 1.5f : .3f;
                if (glow == shownChamber[i]) continue;
                shownChamber[i] = glow;
                foreach (var (renderer, slot) in chamberGlow[i])
                {
                    renderer.GetPropertyBlock(block, slot);
                    block.SetFloat(GlowId, glow);
                    renderer.SetPropertyBlock(block, slot);
                }
            }
            if (igniting || segmentsLit)
            {
                segmentsLit = igniting;
                for (int i = 0; i < segmentGlow.Count; i++)
                {
                    float lamp = !igniting ? ModelLibrary.GlowStrength : i < firing.LitSegments ? ModelLibrary.GlowStrength * 2.2f : blink * .5f;
                    foreach (var (renderer, slot) in segmentGlow[i])
                    {
                        renderer.GetPropertyBlock(block, slot);
                        block.SetFloat(GlowId, lamp);
                        renderer.SetPropertyBlock(block, slot);
                    }
                }
                // The last pass puts the segments back to rest: whatever they share is written once more next frame.
                if (!igniting) ForgetShown();
            }
            float ready = igniting ? blink : armed ? ModelLibrary.GlowStrength * (1.2f + .8f * Mathf.Sin(time * 6)) : .15f;
            if (ready != shownReady)
            {
                shownReady = ready;
                foreach (var (renderer, slot) in fireGlow)
                {
                    renderer.GetPropertyBlock(block, slot);
                    block.SetFloat(GlowId, ready);
                    renderer.SetPropertyBlock(block, slot);
                }
            }
            // The barrel settles into the breech, slams down with the shot and creeps back; the recoil cylinders are squeezed
            // by the same way. The vertical rail is a child of the segments and the muzzle, the lamps on the barrel follow by
            // their vertices. The pipes of buyer hatch and water, ring rail and switch stand on the breech and stay: the model
            // keeps their way clear (k_layout.RECOIL, checked by k_audit).
            float kick = RecoilTravel * firing.Recoil;
            if (!Mathf.Approximately(kick, shownKick))
            {
                shownKick = kick;
                Vector3 sunk = Vector3.down * kick;
                for (int i = 0; i < segments.Count; i++) segments[i].localPosition = segmentRest[i] + sunk;
                if (crown) crown.localPosition = crownRest + Vector3.down * builtDrop + sunk;
                foreach (var (part, rest) in crownParts) part.localPosition = rest + Vector3.down * builtDrop + sunk;
                SinkBarrelLamps(kick);
                foreach (var (rod, scale, length) in recoilRods)
                    rod.localScale = new Vector3(scale.x, scale.y * (1 - Mathf.Min(.4f, kick * RodShare / length)), scale.z);
            }
            if (fireLever)
                fireLever.rotation = root.rotation * Quaternion.AngleAxis(firing.Lever * LeverPull, fireLeverAxis) * fireLeverRest;
        }

        /// <summary>
        /// Way of the barrel on a shot (m), and how far the rods give way with it (the model hides their lower ends down
        /// to 60 % of their length). The model leaves exactly this way free: k_layout.RECOIL in Tools/Blender/kanone has to follow.
        /// </summary>
        public const float RecoilTravel = 1.25f, RodShare = 1.5f;
        /// <summary>Angle the fire lever is pulled towards the player on a shot (degrees).</summary>
        public const float LeverPull = 46;

        /// <summary>
        /// Lays every ramp from its connector over straight and ramp to the ground (<see cref="BridgePlanner"/>: every
        /// hinge pitches by the planet curvature plus a common extra pitch so the foot touches the ground). Supports
        /// stand radially under the hinges on the measured ground or are hidden. A ramp that cannot be laid walkable is
        /// retracted (modules and colliders off); <see cref="RampSet.Fit"/> says why. Called on placing, every step while
        /// the platform sinks, after it settles and periodically while it stands (ENTSCHEIDUNGEN.md #116, #117).
        /// <paramref name="heightAboveGround"/> returns the radial height of a world point above the terrain below it,
        /// negative inside rock, null without ground; pass a cached delegate (no allocation per call).
        /// </summary>
        public void LayBridge(Vector3 planetCentre, Func<Vector3, float?> heightAboveGround)
        {
            heightProbe = heightAboveGround;
            foreach (var set in ramps) Lay(set, planetCentre);
        }

        private Func<Vector3, float?> heightProbe;

        /// <summary>Highest support stretch (m); beyond it the support is hidden instead of reaching into a hole.</summary>
        public const float SupportReach = 40;
        /// <summary>The first-hinge support appears once the connector hangs this high above the ground (m).</summary>
        public const float ExtraSupportHeight = 1.2f;

        private void Lay(RampSet set, Vector3 planetCentre)
        {
            // The rear ramp is the main ramp turned by its yaw around the tower axis: solve in the ramp's own frame.
            Quaternion yaw = Quaternion.Euler(0, set.Yaw, 0), unyaw = Quaternion.Inverse(yaw);
            var straightPart = set.Straight;
            var rampPart = set.Ramp;
            float s = SpaceElevatorModel.Scale;
            var straightInfo = straightPart.GetComponent<ModelPart>();
            float length = straightInfo && straightInfo.Length > 0 ? straightInfo.Length : 8 * s;
            // The ramp lip is ~0.6 m thick (model scale 1): its underside sinks 0.4 m so the walking surface meets the
            // ground flush.
            var geometry = new BridgeGeometry(unyaw * straightPart.localPosition, length, new Vector3(0, -3.6f, 10.4f) * s,
                Vector3.Distance(root.position, planetCentre), .4f * s);
            var layout = BridgePlanner.Plan(geometry, set.frameProbe);
            set.Geometry = geometry;
            set.Fit = layout.Fit;
            set.Hinge = set.ToWorld(geometry.Hinge);
            bool laid = layout.Laid;
            Show(straightPart, laid);
            Show(rampPart, laid);
            if (!laid)
            {
                Show(set.Support, false);
                Show(set.ExtraSupport, false);
                set.Foot = set.Hinge;
                set.DownPitch = 0;
                return;
            }
            set.DownPitch = layout.RampPitch * Mathf.Rad2Deg;
            // Model parts of the rear ramp carry the yaw in their meshes (rotation 0): pitch about the ramp's own axis.
            straightPart.localRotation = yaw * Quaternion.Euler(layout.StraightPitch * Mathf.Rad2Deg, 0, 0) * unyaw;
            rampPart.localPosition = yaw * layout.SecondHinge;
            rampPart.localRotation = yaw * Quaternion.Euler(layout.RampPitch * Mathf.Rad2Deg, 0, 0) * unyaw;
            set.Foot = set.ToWorld(layout.Foot);
            if (set.Support) StandSupport(set.Support, set.Support, yaw * layout.SecondHinge, planetCentre, layout.SecondHingeHeight);
            // A second support under the first hinge when the connector end hangs high above the ground.
            float? hingeHeight = layout.FirstHingeHeight;
            if (set.Support && hingeHeight is float h && h > ExtraSupportHeight && h <= SupportReach)
            {
                if (!set.ExtraSupport)
                {
                    set.ExtraSupport = UnityEngine.Object.Instantiate(set.Support.gameObject, set.Support.parent).transform;
                    set.ExtraSupport.name = set.Prefix + "_Support (Gelenk 1)";
                    // The copy shows the full-detail mesh only; LOD children of the original stay with the LODGroup.
                    foreach (Transform child in set.ExtraSupport.Cast()) if (child.name.Contains("_LOD")) UnityEngine.Object.Destroy(child.gameObject);
                }
                StandSupport(set.ExtraSupport, set.Support, yaw * geometry.Hinge, planetCentre, hingeHeight);
            }
            else Show(set.ExtraSupport, false);
        }

        private static void Show(Transform part, bool shown)
        {
            if (part && part.gameObject.activeSelf != shown) part.gameObject.SetActive(shown);
        }

        /// <summary>
        /// #532, the climbing gear in the drive well: the pinions have rolled <paramref name="travel"/> m down their racks
        /// (the depth of the platform) and the brake jaws stand <paramref name="open"/> (0 on the rails … 1 released).
        /// Writes transforms only when a value changed.
        /// </summary>
        public void DriveShaft(float travel, float open)
        {
            if (travel != shownTravel)
            {
                shownTravel = travel;
                foreach (var (part, rest, axis, radius) in drivePinions)
                    if (part) part.localRotation = Quaternion.AngleAxis(ShaftPlan.PinionAngle(travel, radius), axis) * rest;
            }
            if (open != shownOpen)
            {
                shownOpen = open;
                foreach (var (part, rest, way) in driveClamps)
                    if (part) part.localPosition = rest + way * open;
            }
        }

        /// <summary>
        /// Stands a support radially under a hinge on the measured ground (radial height, sinks 0.25 m into it). Without
        /// ground within <see cref="SupportReach"/>, or with the hinge itself in the ground, the support is hidden.
        /// </summary>
        private void StandSupport(Transform leg, Transform model, Vector3 hinge, Vector3 planetCentre, float? height)
        {
            if (height is not float h || h < 0 || h > SupportReach) { Show(leg, false); return; }
            Show(leg, true);
            Vector3 world = root.TransformPoint(hinge);
            Vector3 up = (world - planetCentre).normalized;
            leg.position = world;
            leg.rotation = Quaternion.FromToRotation(root.up, up) * root.rotation;
            var info = model.GetComponent<ModelPart>();
            float reach = info ? -info.Bounds.min.y : 4.6f;
            leg.localScale = new Vector3(1, Mathf.Max(.2f, (h + .25f) / Mathf.Max(.01f, reach)), 1);
        }
    }

    internal static class TransformChildren
    {
        /// <summary>Snapshot of the direct children (safe while destroying).</summary>
        public static List<Transform> Cast(this Transform parent)
        {
            var list = new List<Transform>(parent.childCount);
            foreach (Transform child in parent) list.Add(child);
            return list;
        }
    }
}
