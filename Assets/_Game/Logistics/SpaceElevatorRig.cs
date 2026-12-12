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
    /// Runtime side of the space elevator v4 model: finds its parts (BlenderExports manifest names), derives every
    /// measure from the model instead of hard-coded rectangles, and drives the moving parts from game state:
    /// tower segments grow with completed contracts, the cabin carries freight up the shaft with its gate,
    /// the crown ring spins, beacons blink, dock rollers run while loading, status screens show the state.
    /// The bridge is laid hinge by hinge along the planet curvature (port of plan_chain in se_render.py).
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
        private Transform cabin, gate, crown, crownRing, tether, shaftCollider, towerBase, rollers;
        private Vector3 crownRest, crownRingRest, tetherRest, shaftRest, shaftScale, rollersRest, towerBaseScale;
        private readonly List<(MeshFilter filter, Mesh full)> beacons = new List<(MeshFilter, Mesh)>();
        private readonly Dictionary<(Mesh, int), Mesh> clippedBeacons = new Dictionary<(Mesh, int), Mesh>();
        private readonly List<(Renderer renderer, int slot)> beaconGlow = new List<(Renderer, int)>(), statusGlow = new List<(Renderer, int)>();
        private int built = -1;
        private float gateAngle, rollerPhase, pulse;
        private Transform freightModel;
        private readonly List<RampSet> ramps = new List<RampSet>();
        private readonly List<DeckSlot> slots = new List<DeckSlot>();
        private readonly List<PortPart> ports = new List<PortPart>();
        private readonly List<(Transform sleeve, Transform inner, Transform foot, float length)> legs =
            new List<(Transform, Transform, Transform, float)>();
        /// <summary>Container plots on the deck in reservation order (index 1..n).</summary>
        public IReadOnlyList<DeckSlot> Slots => slots;
        /// <summary>The intake hopper plot (index 0), or null on models without plots.</summary>
        public DeckSlot? IntakeSlot { get; private set; }
        public IReadOnlyList<PortPart> Ports => ports;
        public IReadOnlyList<RampSet> Ramps => ramps;
        public int LegCount => legs.Count;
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
        /// <summary>Full cabin travel of the complete tower (model property ph_travel_max).</summary>
        public float FullTravel { get; }
        /// <summary>Keep-out cylinder below the tower: terrain inside stays (core anchor).</summary>
        public float KeepoutRadius { get; }
        public float KeepoutBottom { get; }
        public float KeepoutTop { get; }
        public Transform Cabin => cabin;
        public Transform Model => root;
        /// <summary>Local position of the resource hopper (beam intake, drop target).</summary>
        public Vector3 Intake { get; }
        public int BuiltSegments => built;
        /// <summary>Cabin travel of the tower as built.</summary>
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
            gate = Part("SE_Cabin_Gate");
            crown = Part("SE_Tower_Crown");
            crownRing = Part("SE_Tower_CrownRing");
            tether = Part("SE_Tether");
            shaftCollider = Part("COL_Tower_Shaft");
            towerBase = Part("SE_Tower_Base");
            rollers = Part("SE_Dock_Rollers");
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
            var hopper = Part("COL_ResourceHopper");
            Intake = hopper ? root.InverseTransformPoint(hopper.position) : new Vector3(5.3f, 2.6f, 0);
            foreach (var t in parts.Values)
                if (t.name.StartsWith("SE_Tower_Segment")) segments.Add(t);
            segments.Sort((a, b) => a.localPosition.y.CompareTo(b.localPosition.y));
            SegmentHeight = segments.Count > 1 ? segments[1].localPosition.y - segments[0].localPosition.y : 4.4f;
            if (crown) crownRest = crown.localPosition;
            if (crownRing) crownRingRest = crownRing.localPosition;
            if (tether) tetherRest = tether.localPosition;
            if (shaftCollider) { shaftRest = shaftCollider.localPosition; shaftScale = shaftCollider.localScale; }
            if (rollers) rollersRest = rollers.localPosition;
            if (towerBase) towerBaseScale = towerBase.localScale;
            var beaconRoot = Part("SE_Beacons");
            if (beaconRoot)
                foreach (var filter in beaconRoot.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh) beacons.Add((filter, filter.sharedMesh));
            CollectGlow(beaconRoot, beaconGlow);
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

        /// <summary>Deck plots, beam ports and telescopic legs of the v4 model (all read from the model, no fixed numbers).</summary>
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
                else if (t.name.StartsWith("SE_Leg_") && !t.name.Contains("_Inner") && !t.name.Contains("_Foot"))
                {
                    var inner = Part(t.name + "_Inner");
                    var foot = Part(t.name + "_Foot");
                    // The pad follows the end of the stretched tube by position only, so it must not inherit the stretch.
                    if (foot && inner && foot.parent == inner) foot.SetParent(t, true);
                    var innerInfo = inner ? inner.GetComponent<ModelPart>() : null;
                    legs.Add((t, inner, foot, innerInfo && innerInfo.Length > 0 ? innerInfo.Length : 2.4f));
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

        /// <summary>True for a local point inside the keep-out cylinder (plus margin).</summary>
        public bool InKeepout(Vector3 local, float margin = .3f) =>
            KeepoutRadius > 0 && local.y > KeepoutBottom - margin && local.y < KeepoutTop + margin &&
            new Vector2(local.x, local.z).sqrMagnitude < (KeepoutRadius + margin) * (KeepoutRadius + margin);

        /// <summary>Shows the first <paramref name="count"/> tower segments; crown, ring and tether sit on the last one.</summary>
        public void SetBuilt(int count)
        {
            count = Mathf.Clamp(count, 1, segments.Count);
            if (count == built) return;
            built = count;
            for (int i = 0; i < segments.Count; i++) segments[i].gameObject.SetActive(i < count);
            float drop = (segments.Count - count) * SegmentHeight;
            Vector3 down = Vector3.down * drop;
            if (crown) crown.localPosition = crownRest + down;
            if (crownRing) crownRing.localPosition = crownRingRest + down;
            if (tether) tether.localPosition = tetherRest + down;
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
            foreach (var (filter, full) in beacons)
                filter.sharedMesh = ClipBelow(full, top - root.InverseTransformPoint(filter.transform.position).y, count);
        }

        /// <summary>Beacons are one mesh over the full height: keep only the triangles below the built tower top.</summary>
        private Mesh ClipBelow(Mesh full, float height, int key)
        {
            if (key >= segments.Count) return full;
            if (clippedBeacons.TryGetValue((full, key), out var mesh) && mesh) return mesh;
            mesh = UnityEngine.Object.Instantiate(full);
            mesh.name = $"{full.name} (bis Segment {key})";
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

        /// <summary>Tether length as a fraction of the model's 40 m (scaled) tether.</summary>
        public void SetTether(float fraction)
        {
            if (!tether) return;
            var scale = tether.localScale;
            tether.localScale = new Vector3(scale.x, Mathf.Clamp(fraction, .05f, 1), scale.z);
        }

        /// <summary>
        /// Top edge of the built tower crown (local y of the model root). It rises with every tower segment
        /// (<see cref="SetBuilt"/>) and is the build height limit of the planet (Buildings.HeightLimit).
        /// </summary>
        public float CrownTop
        {
            get
            {
                if (!crown) return 0;
                var info = crown.GetComponent<ModelPart>();
                return crown.localPosition.y + (info ? info.Bounds.max.y * crown.localScale.y : 12 * SpaceElevatorModel.Scale);
            }
        }

        /// <summary>Highest point of the tether (local).</summary>
        public float TetherTop => tether
            ? tether.localPosition.y + (tether.GetComponent<ModelPart>() ? tether.GetComponent<ModelPart>().Bounds.max.y : 22) * tether.localScale.y
            : 0;

        /// <summary>Cabin height above its rest position and gate opening (0 closed .. 1 open).</summary>
        public void SetCabin(float height, float gateOpen)
        {
            if (cabin)
            {
                var rest = cabin.localPosition;
                cabin.localPosition = new Vector3(rest.x, DeckHeight + Mathf.Clamp(height, 0, Travel), rest.z);
            }
            gateAngle = Mathf.MoveTowards(gateAngle, gateOpen * 88, Time.deltaTime * 140);
            if (gate) gate.localRotation = Quaternion.Euler(0, 0, gateAngle);
        }

        /// <summary>Shows a container model of the material that rides in the cabin (null hides it).</summary>
        public void SetFreight(ModelLibrary models, Mining.ContainerKind? kind, Material finish)
        {
            if (freightModel) UnityEngine.Object.Destroy(freightModel.gameObject);
            freightModel = null;
            if (kind == null || !cabin || !models) return;
            freightModel = models.SpawnContainer(kind.Value, cabin, finish);
            if (!freightModel) return;
            freightModel.name = "Fracht in der Kabine";
            freightModel.localPosition = Vector3.up * .15f;
            freightModel.localRotation = Quaternion.identity;
            freightModel.localScale = Vector3.one * .9f;
        }

        /// <summary>Living parts: ring spins, beacons blink, rollers run while loading, screens show the state, base bounces on launch.</summary>
        public void Animate(float deltaTime, bool loading, Color status, bool launched)
        {
            float time = Time.time;
            if (crownRing) crownRing.Rotate(0, 25 * deltaTime, 0, Space.Self);
            float blink = Alarm ? (Mathf.Repeat(time, .5f) < .25f ? ModelLibrary.GlowStrength * 1.8f : .2f)
                : Mathf.Repeat(time, 1.6f) < .25f ? ModelLibrary.GlowStrength * 1.4f : .35f;
            foreach (var (renderer, slot) in beaconGlow)
            {
                renderer.GetPropertyBlock(block, slot);
                block.SetFloat(GlowId, blink);
                renderer.SetPropertyBlock(block, slot);
            }
            foreach (var (renderer, slot) in statusGlow)
            {
                renderer.GetPropertyBlock(block, slot);
                block.SetColor(TintId, status);
                renderer.SetPropertyBlock(block, slot);
            }
            if (rollers)
            {
                if (loading) rollerPhase = Mathf.Repeat(rollerPhase + deltaTime * .8f, .12f);
                rollers.localPosition = rollersRest + Vector3.right * rollerPhase;
            }
            if (launched) pulse = 1;
            pulse = Mathf.Max(0, pulse - deltaTime * 1.6f);
            if (towerBase)
            {
                float bounce = Mathf.Sin(pulse * Mathf.PI * 3) * pulse * .06f;
                towerBase.localScale = new Vector3(towerBaseScale.x * (1 - bounce * .5f), towerBaseScale.y * (1 + bounce), towerBaseScale.z * (1 - bounce * .5f));
            }
        }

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
        /// Telescopic legs: each inner tube (pivot at its top) is stretched along the platform's down axis to the ground
        /// below its foot; the pad follows. Returns the share of legs that reach solid ground within their travel.
        /// </summary>
        public float StandLegs(Func<Vector3, float?> depthBelow, float maxLength = 60)
        {
            if (legs.Count == 0) return 1;
            int grounded = 0;
            foreach (var (sleeve, inner, foot, length) in legs)
            {
                if (!inner) continue;
                float? depth = depthBelow(inner.position);
                float needed = depth != null ? Mathf.Max(0, depth.Value) + .3f : length;
                if (depth != null && needed <= maxLength) grounded++;
                float stretch = Mathf.Clamp(needed, .3f, maxLength) / Mathf.Max(.01f, length);
                inner.localScale = new Vector3(1, stretch, 1);
                if (foot)
                {
                    // The pad sits at the end of the tube in the platform frame.
                    Vector3 end = inner.position - root.up * Mathf.Clamp(needed, .3f, maxLength);
                    foot.position = end;
                }
            }
            return grounded / (float)legs.Count;
        }

        /// <summary>World positions of the leg tops (ground probes of the lowering rule).</summary>
        public void LegTops(List<Vector3> into)
        {
            into.Clear();
            foreach (var (_, inner, _, _) in legs) if (inner) into.Add(inner.position);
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
