using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    [Serializable]
    public sealed class BeamNetworkSnapshot
    {
        /// <summary>Planet-local foot positions; index 0 is the hopper, the rest are masts.</summary>
        public Vector3[] nodes = Array.Empty<Vector3>();
        /// <summary>Yaw in degrees per node (save version 7); null in older saves.</summary>
        public float[] yaws;
        /// <summary>Foundation depth per node in metres (save version 7); null in older saves (recomputed on load).</summary>
        public float[] foundations;
        public BeamChainSnapshot chain;
    }

    /// <summary>Feeds lumps arriving at the head of the chain into the matching elevator container.</summary>
    public sealed class ElevatorBeamSink : IBeamSink
    {
        private readonly EarthFreight freight;
        public ElevatorBeamSink(EarthFreight freight) => this.freight = freight;

        public long Accept(HarvestInventory source, MaterialId material, long volume) =>
            freight.Program.Contains(material) ? freight.Load(source, material, volume) : 0;
    }

    /// <summary>
    /// One tractor-beam chain per expedition: a hopper, a row of antigrav masts and, once the last mast is in
    /// range, the elevator intake. The host simulates; a guest only shows the replicated state.
    /// </summary>
    public sealed class BeamNetwork : MonoBehaviour
    {
        private const float OrbHeight = 3.2f, HopperHeight = 1.25f;
        private static readonly Color Violet = new Color(.62f, .38f, .95f), Mast = new Color(.22f, .32f, .36f),
            Mint = new Color(.38f, .84f, .68f), Amber = new Color(1f, .72f, .2f);
        private readonly List<Vector3> nodes = new List<Vector3>();
        private readonly List<float> yaws = new List<float>(), foundations = new List<float>();
        private readonly List<Transform> nodeRoots = new List<Transform>();
        private readonly List<float> fallSpeeds = new List<float>();
        private readonly List<Vector2> supportPoints = new List<Vector2>();
        private bool geometryDirty;
        private int checkedTerrain = -1;
        private readonly List<GameObject> props = new List<GameObject>();
        private readonly List<Transform> lumps = new List<Transform>();
        private MaterialPropertyBlock tint;
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private VoxelPlanet planet;
        private EarthElevator elevator;
        private Planets.Placement.PlanetPlacement placement;
        private Func<Planets.Placement.PlacementResult, Planets.Placement.PlacementResult> chainRule;
        private IBeamSink sink;
        private Material finish;
        private Transform intakeBeam;
        private Renderer status;
        private int builtLayout = -1;
        private ModelLibrary models;
        private readonly List<Transform> rings = new List<Transform>();
        private readonly List<Transform> cores = new List<Transform>();
        private readonly List<Transform> beamsShown = new List<Transform>();

        public BeamSettings Settings { get; private set; }
        public BeamChain Chain { get; private set; }
        public bool Replica { get; set; }
        public int MastCount => Math.Max(0, nodes.Count - 1);
        public bool HasHopper => nodes.Count > 0;
        public int LayoutRevision { get; private set; }
        public Vector3 IntakePoint => elevator.IntakePoint;
        public bool Connected => MastCount > 0 && ReachesIntake(LastFoot);
        public Vector3 MastEmitter(Vector3 foot) => foot + Up(foot) * OrbHeight;
        public bool ReachesIntake(Vector3 foot) => Vector3.Distance(MastEmitter(foot), IntakePoint) <= Settings.Range;
        /// <summary>Next thing the chain builds: the hopper first, then masts.</summary>
        public Planets.Placement.PlaceableKind NextKind => HasHopper ? Planets.Placement.PlaceableKind.TractorMast : Planets.Placement.PlaceableKind.BeamHopper;
        /// <summary>World foot of the last node (hopper or mast).</summary>
        public Vector3 LastFoot => planet.transform.TransformPoint(nodes[nodes.Count - 1]);

        public void Initialize(VoxelPlanet planet, EarthElevator elevator, BeamSettings settings,
            Planets.Placement.PlanetPlacement placement, ModelLibrary models = null)
        {
            this.models = models;
            this.planet = planet;
            this.elevator = elevator;
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            chainRule = ChainRule;
            placement.Catalog.Footprint(Planets.Placement.PlaceableKind.TractorMast).SamplePoints(supportPoints);
            supportPoints.Add(Vector2.zero);
            Settings = settings ? settings : throw new MissingReferenceException("Traktorstrahl-Einstellungen fehlen.");
            Chain = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
            sink = new ElevatorBeamSink(elevator.Freight);
            finish = FieldProps.Finish();
            tint = new MaterialPropertyBlock();
        }

        public bool Unlocked => elevator.Freight.CompletedContracts >= Settings.UnlockAfterContracts;
        public int NextPrice => HasHopper ? Settings.MastPrice : Settings.HopperPrice;

        /// <summary>World position of a node's beam emitter.</summary>
        public Vector3 Orb(int node)
        {
            Vector3 foot = planet.transform.TransformPoint(nodes[node]);
            return foot + Up(foot) * (node == 0 ? HopperHeight : OrbHeight);
        }

        private Vector3 Up(Vector3 world) => Planets.RadialGravity.Up(world, planet.transform.position);

        /// <summary>Chain rules on top of the ground check: unlock, mast count, range and spacing to the last node.</summary>
        private Planets.Placement.PlacementResult ChainRule(Planets.Placement.PlacementResult result)
        {
            if (!Unlocked) return result.Reject("place.locked");
            if (MastCount >= Settings.MaximumMasts) return result.Reject("place.maxMasts");
            if (!HasHopper) return result;
            float distance = Vector3.Distance(LastFoot, result.Pose.position);
            if (distance > Settings.Range) return result.Reject("place.tooFar", distance);
            if (distance < Settings.MinimumSpacing) return result.Reject("place.tooClose");
            return result;
        }

        /// <summary>
        /// Evaluates the next hopper or mast at an aimed terrain point; preview and build use the same call.
        /// <paramref name="reach"/> 0 skips the reach test (host replays, tests).
        /// </summary>
        public Planets.Placement.PlacementResult Plan(Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0, bool inAir = false)
        {
            var request = placement.Request(NextKind, worldTarget, yaw, normal, viewer, reach);
            if (inAir)
            {
                if (!HasHopper) return Planets.Placement.PlacementResult.Invalid("place.noGround");
                var local = placement.ToLocal(worldTarget);
                if (local.magnitude >= planet.Data.Radius * 2 ||
                    planet.Data.IsSolid(Vector3Int.FloorToInt(local)) ||
                    (reach > 0 && Physics.Linecast(viewer, worldTarget, ~(1 << 2), QueryTriggerInteraction.Ignore)))
                    return PlacementResult.Invalid("place.blocked");
                request.InAir = true;
            }
            return placement.Evaluate(request, chainRule);
        }

        /// <summary>Aiming at the receiver proposes a normal mast site in the intake lane outside the deck.</summary>
        public PlacementResult PlanIntakeMast(Vector3 viewer, float reach, float yaw, out Vector3 target, out Vector3 normal)
        {
            var dock = elevator.transform;
            Vector3 lane = Vector3.ProjectOnPlane(IntakePoint - dock.position, dock.up).normalized;
            target = IntakePoint;
            normal = dock.up;
            var result = PlacementResult.Invalid("build.intakeSite");
            for (float offset = 2; offset <= Settings.Range; offset += 1)
            {
                Vector3 probe = dock.position + lane * (elevator.PlatformRadius + offset);
                if (!placement.Surface(placement.ToLocal(probe), out var foot, out var groundNormal)) continue;
                var candidate = Plan(foot, yaw, groundNormal, viewer, reach);
                if (!ReachesIntake(candidate.Pose.position)) continue;
                if (!candidate.Valid)
                {
                    if (candidate.Reason == "place.tooFar" || candidate.Reason == "place.tooClose" || candidate.Reason == "place.maxMasts")
                        result = candidate;
                    continue;
                }
                target = foot;
                normal = groundNormal;
                return candidate;
            }
            return result;
        }

        /// <summary>Builds the next node if the placement is valid and the wallet pays. The reason is localized.</summary>
        public bool TryBuild(Vector3 worldTarget, EarthFreight wallet, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0, bool inAir = false)
        {
            var plan = Plan(worldTarget, yaw, normal, viewer, reach, inAir);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            if (!wallet.Spend(NextPrice)) { reason = UI.Localization.Format("place.credits", NextPrice); return false; }
            if (HasHopper) Chain.AddSegment();
            nodes.Add(planet.transform.InverseTransformPoint(plan.Pose.position));
            yaws.Add(yaw);
            foundations.Add(plan.FoundationDepth);
            fallSpeeds.Add(0);
            checkedTerrain = -1;
            LayoutRevision++;
            reason = null;
            return true;
        }

        /// <summary>Removes the last mast (or the empty hopper) and refunds its price.</summary>
        public bool TryRemoveLast(EarthFreight wallet)
        {
            if (MastCount > 0)
            {
                if (!Chain.TryRemoveSegment()) return false;
                wallet.Refund(Settings.MastPrice);
            }
            else if (HasHopper && Chain.Hopper.Amount == 0) wallet.Refund(Settings.HopperPrice);
            else return false;
            nodes.RemoveAt(nodes.Count - 1);
            yaws.RemoveAt(yaws.Count - 1);
            foundations.RemoveAt(foundations.Count - 1);
            fallSpeeds.RemoveAt(fallSpeeds.Count - 1);
            LayoutRevision++;
            return true;
        }

        /// <summary>Moves deliverable material from a backpack into the hopper.</summary>
        public long LoadHopper(HarvestInventory pack)
        {
            if (!HasHopper) return 0;
            long moved = 0;
            foreach (var material in elevator.Freight.Program.Materials)
                moved += pack.TransferTo(Chain.Hopper, material.Id);
            return moved;
        }

        public BeamNetworkSnapshot Capture() => new BeamNetworkSnapshot
        {
            nodes = nodes.ToArray(), yaws = yaws.ToArray(), foundations = foundations.ToArray(), chain = Chain.Capture()
        };

        public static void Validate(BeamNetworkSnapshot state, BeamSettings settings, float planetExtent)
        {
            if (state == null) return;
            if (state.nodes == null || state.nodes.Length > settings.MaximumMasts + 1)
                throw new System.IO.InvalidDataException("Ungültige Mastkette.");
            foreach (var node in state.nodes)
                if (!(node.sqrMagnitude < planetExtent * planetExtent * 4)) throw new System.IO.InvalidDataException("Ungültiger Mast.");
            if ((state.yaws != null && state.yaws.Length != state.nodes.Length) ||
                (state.foundations != null && state.foundations.Length != state.nodes.Length))
                throw new System.IO.InvalidDataException("Mastposen passen nicht zur Kette.");
            if (state.yaws != null)
                foreach (float yaw in state.yaws)
                    if (!(Mathf.Abs(yaw) <= 3600)) throw new System.IO.InvalidDataException("Ungültige Mastdrehung.");
            if (state.foundations != null)
                foreach (float depth in state.foundations)
                    if (!(depth >= 0 && depth < 20)) throw new System.IO.InvalidDataException("Ungültiges Mastfundament.");
            BeamChain.Validate(state.chain, settings.HopperCubicMetres * BeamChain.Lump, settings.SlotsPerSegment, settings.StepSeconds);
            if (state.chain.segments != Math.Max(0, state.nodes.Length - 1) ||
                (state.nodes.Length == 0 && Array.Exists(state.chain.hopper, amount => amount != 0)))
                throw new System.IO.InvalidDataException("Mastkette und Strahl passen nicht.");
        }

        public void Restore(BeamNetworkSnapshot state)
        {
            state ??= new BeamNetworkSnapshot();
            state.chain ??= new BeamChainSnapshot { slots = Array.Empty<MaterialId>(), hopper = new long[HarvestInventory.MaterialSlots] };
            Chain.Restore(state.chain);
            bool posed = state.yaws != null && state.foundations != null;
            bool same = posed && state.nodes.Length == nodes.Count;
            for (int i = 0; same && i < nodes.Count; i++)
                same = yaws[i] == state.yaws[i] && foundations[i] == state.foundations[i];
            if (same)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (nodes[i] == state.nodes[i]) continue;
                    nodes[i] = state.nodes[i];
                    fallSpeeds[i] = 0;
                    geometryDirty = true;
                    checkedTerrain = -1;
                }
                return;
            }
            checkedTerrain = -1;
            fallSpeeds.Clear();
            nodes.Clear();
            yaws.Clear();
            foundations.Clear();
            for (int i = 0; i < state.nodes.Length; i++)
            {
                fallSpeeds.Add(0);
                if (posed)
                {
                    nodes.Add(state.nodes[i]);
                    yaws.Add(state.yaws[i]);
                    foundations.Add(state.foundations[i]);
                    continue;
                }
                // Saves before version 7 stored only the aimed ground point: settle it once with today's rules.
                Vector3 world = planet.transform.TransformPoint(state.nodes[i]);
                var kind = i == 0 ? Planets.Placement.PlaceableKind.BeamHopper : Planets.Placement.PlaceableKind.TractorMast;
                var settled = placement.Evaluate(placement.Request(kind, world, 0), null, null, false);
                nodes.Add(settled.Contacts > 0 ? planet.transform.InverseTransformPoint(settled.Pose.position) : state.nodes[i]);
                yaws.Add(0);
                foundations.Add(settled.Contacts > 0 ? settled.FoundationDepth : 0);
            }
            LayoutRevision++;
        }

        private void FixedUpdate()
        {
            if (Replica || MastCount == 0 || checkedTerrain == planet.MeshRebuilds) return;
            checkedTerrain = planet.MeshRebuilds;
            var footprint = placement.Catalog.Footprint(Planets.Placement.PlaceableKind.TractorMast);
            for (int i = 1; i < nodes.Count; i++)
            {
                Vector3 foot = placement.ToWorld(nodes[i]);
                Vector3 up = Up(foot);
                float speed = fallSpeeds[i] + 9.81f * Time.fixedDeltaTime;
                float step = Mathf.Min(speed * Time.fixedDeltaTime, nodes[i].magnitude);
                Quaternion rotation = Planets.Placement.PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, yaws[i]);
                // Sweep the centre and corners to the next foot position so even a fast fall lands on the first floor.
                float lift = footprint.Sink + .25f;
                foreach (Vector2 sample in supportPoints)
                {
                    Vector3 origin = foot + rotation * new Vector3(sample.x, lift, sample.y);
                    if (placement.Ground.Cast(origin, -up, lift + step, out float distance, out _))
                        step = Mathf.Min(step, Mathf.Max(0, distance - lift + footprint.Sink));
                }
                if (step < .0001f) { fallSpeeds[i] = 0; continue; }
                nodes[i] = placement.ToLocal(foot - up * step);
                fallSpeeds[i] = speed;
                geometryDirty = true;
                checkedTerrain = -1;
                if (foundations[i] > 0) { foundations[i] = 0; LayoutRevision++; }
            }
        }

        private void Update()
        {
            if (Chain == null) return;
            if (!Replica) Chain.Advance(Time.deltaTime, Connected ? sink : null);
            if (builtLayout != LayoutRevision) BuildProps();
            if (geometryDirty) UpdateGeometry();
            Render();
        }

        private void BuildProps()
        {
            builtLayout = LayoutRevision;
            foreach (var prop in props) Destroy(prop);
            props.Clear();
            nodeRoots.Clear();
            rings.Clear();
            cores.Clear();
            beamsShown.Clear();
            status = null;
            intakeBeam = null;
            for (int i = 0; i < nodes.Count; i++)
            {
                Vector3 foot = planet.transform.TransformPoint(nodes[i]);
                var root = new GameObject(i == 0 ? "Sammeltrichter" : $"Traktormast {i}").transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(foot, Planets.Placement.PlacementService.Frame(foot, planet.transform.position,
                    planet.transform.forward, yaws[i]));
                props.Add(root.gameObject);
                nodeRoots.Add(root);
                // A mast sheds its original foundation when it starts to fall.
                float half = i == 0 ? .9f : .5f;
                if (foundations[i] > 0)
                    Planets.Grounding.Foundation(root, new Vector2(-half, -half), new Vector2(half, half), foundations[i], models, finish);
                var model = models ? models.Spawn(i == 0 ? GameModel.BeamHopper : GameModel.TractorMast, root, finish) : null;
                if (model)
                {
                    AddIfFound(cores, ModelLibrary.Find(model, "Strahlkern"));
                    AddIfFound(rings, ModelLibrary.Find(model, "Ring"));
                }
                if (i == 0)
                {
                    if (model) status = ModelLibrary.Find(model, "Statusleuchte")?.GetComponent<Renderer>();
                    else
                    {
                    FieldProps.Part(root, "Trichtersockel", PrimitiveType.Cylinder, Vector3.up * .3f, new Vector3(1.4f, .3f, 1.4f), Mast, finish);
                    FieldProps.Part(root, "Trichter", PrimitiveType.Cylinder, Vector3.up * .85f, new Vector3(1.7f, .25f, 1.7f), Amber, finish);
                    FieldProps.Part(root, "Strahlkern", PrimitiveType.Sphere, Vector3.up * HopperHeight, Vector3.one * .45f, Violet, finish);
                    }
                    var box = root.gameObject.AddComponent<BoxCollider>();
                    box.center = Vector3.up * .6f;
                    box.size = new Vector3(1.7f, 1.2f, 1.7f);
                    root.gameObject.AddComponent<BeamHopper>();
                    if (!status)
                        status = FieldProps.Part(root, "Statusleuchte", PrimitiveType.Sphere, new Vector3(.75f, .7f, 0),
                            Vector3.one * .22f, Mint, finish).GetComponent<Renderer>();
                    continue;
                }
                var beam = Beam($"Strahl {i}", Orb(i - 1), Orb(i));
                props.Add(beam.gameObject);
                beamsShown.Add(beam);
                if (model) continue;
                FieldProps.Part(root, "Fuß", PrimitiveType.Cylinder, Vector3.up * .1f, new Vector3(.7f, .1f, .7f), Mast, finish);
                FieldProps.Part(root, "Mast", PrimitiveType.Cylinder, Vector3.up * 1.5f, new Vector3(.16f, 1.5f, .16f), Mast, finish);
                FieldProps.Part(root, "Ring", PrimitiveType.Cylinder, Vector3.up * (OrbHeight - .3f), new Vector3(.6f, .04f, .6f), Mint, finish);
                FieldProps.Part(root, "Strahlkern", PrimitiveType.Sphere, Vector3.up * OrbHeight, Vector3.one * .38f, Violet, finish);
            }
            if (MastCount > 0)
            {
                intakeBeam = Beam("Lift-Einspeisung", Orb(nodes.Count - 1), IntakePoint);
                props.Add(intakeBeam.gameObject);
                beamsShown.Add(intakeBeam);
            }
        }

        private Transform Beam(string label, Vector3 from, Vector3 to)
        {
            var beam = FieldProps.Part(transform, label, PrimitiveType.Cylinder, Vector3.zero, Vector3.one, Violet, finish).transform;
            SetSpan(beam, from, to);
            return beam;
        }

        private void UpdateGeometry()
        {
            geometryDirty = false;
            for (int i = 0; i < nodes.Count; i++)
            {
                Vector3 foot = placement.ToWorld(nodes[i]);
                nodeRoots[i].SetPositionAndRotation(foot, Planets.Placement.PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, yaws[i]));
                if (i > 0) SetSpan(beamsShown[i - 1], Orb(i - 1), Orb(i));
            }
            if (intakeBeam) SetSpan(intakeBeam, Orb(MastCount), IntakePoint);
        }

        private static void SetSpan(Transform beam, Vector3 from, Vector3 to)
        {
            beam.position = (from + to) * .5f;
            beam.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            beam.localScale = new Vector3(.07f, Vector3.Distance(from, to) * .5f, .07f);
        }

        private void Render()
        {
            int count = Chain.SlotCount;
            while (lumps.Count < count)
            {
                var lump = FieldProps.Part(transform, "Materialklumpen", PrimitiveType.Cube, Vector3.zero, Vector3.one * .42f, Color.white, finish).transform;
                lumps.Add(lump);
            }
            float t = Mathf.SmoothStep(0, 1, Chain.StepProgress);
            for (int i = 0; i < lumps.Count; i++)
            {
                bool visible = i < count && Chain.Slot(i) != MaterialId.None;
                lumps[i].gameObject.SetActive(visible);
                if (!visible) continue;
                float slot = i + 1 - (Chain.MovedIn(i) ? 1 - t : 0);
                Vector3 position = SlotPosition(slot);
                float wobble = Mathf.Sin(Time.time * 5 + i * 1.7f);
                lumps[i].position = position + Up(position) * (.08f * wobble);
                lumps[i].rotation = Quaternion.Euler(Time.time * 40 + i * 33, Time.time * 25 + i * 71, 0);
                var spec = elevator.Freight.Program.Contains(Chain.Slot(i)) ? elevator.Freight.Program.Material(Chain.Slot(i)).ContainerColor : Color.gray;
                tint.SetColor(TintId, spec);
                lumps[i].GetComponent<Renderer>().SetPropertyBlock(tint);
            }
            if (status)
            {
                tint.SetColor(TintId, Chain.Blocked || (MastCount > 0 && !Connected) ? Amber : Mint);
                status.SetPropertyBlock(tint);
            }
            if (intakeBeam) intakeBeam.gameObject.SetActive(Connected);
            // Living beam: rings spin, cores breathe, beams shimmer in width.
            float time = Time.time;
            foreach (var ring in rings) ring.Rotate(0, 90 * Time.deltaTime, 0, Space.Self);
            for (int i = 0; i < cores.Count; i++) cores[i].localScale = Vector3.one * (1 + .12f * Mathf.Sin(time * 4 + i));
            for (int i = 0; i < beamsShown.Count; i++)
            {
                var scale = beamsShown[i].localScale;
                float width = .07f * (1 + .35f * Mathf.Sin(time * 9 + i * 1.3f));
                beamsShown[i].localScale = new Vector3(width, scale.y, width);
            }
        }

        private static void AddIfFound(List<Transform> list, Transform item)
        {
            if (item) list.Add(item);
        }

        /// <summary>Continuous slot coordinate (0 = hopper emitter, k·S = mast k) to a world position.</summary>
        private Vector3 SlotPosition(float slot)
        {
            int perSegment = Chain.SlotsPerSegment;
            int segment = Mathf.Clamp(Mathf.FloorToInt(slot / perSegment), 0, Math.Max(0, MastCount - 1));
            float along = Mathf.Clamp01((slot - segment * perSegment) / perSegment);
            return Vector3.Lerp(Orb(segment), Orb(segment + 1), along);
        }

        private void OnDestroy()
        {
            if (finish) Destroy(finish);
        }
    }
}
