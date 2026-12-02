using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Voxel;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>One chain of a save (version 10): its nodes, the beam and the port it feeds (0 = none yet).</summary>
    [Serializable]
    public sealed class BeamLineSnapshot
    {
        /// <summary>Planet-local foot positions; index 0 is the hopper, the rest are masts.</summary>
        public Vector3[] nodes = Array.Empty<Vector3>();
        public float[] yaws;
        public float[] foundations;
        public BeamChainSnapshot chain;
        /// <summary>Port (= container plot) the chain feeds; 0 = not connected; -1 = migrated chain, assigned on load.</summary>
        public int port;
    }

    [Serializable]
    public sealed class BeamNetworkSnapshot
    {
        /// <summary>Saves up to version 9: the single chain (index 0 = hopper). Empty from version 10.</summary>
        public Vector3[] nodes = Array.Empty<Vector3>();
        /// <summary>Yaw in degrees per node (save version 7-9); null in older saves.</summary>
        public float[] yaws;
        /// <summary>Foundation depth per node (save version 7-9); null in older saves (recomputed on load).</summary>
        public float[] foundations;
        public BeamChainSnapshot chain;
        /// <summary>Version 10: every chain with its port.</summary>
        public BeamLineSnapshot[] lines;
        /// <summary>Version 10: index of the chain under construction, -1 = the next build starts a new chain.</summary>
        public int active = -1;
    }

    /// <summary>Feeds lumps arriving at a port into the container of that port's material (and nothing else).</summary>
    public sealed class PortSink : IBeamSink
    {
        private readonly EarthFreight freight;
        public MaterialId Material;
        public PortSink(EarthFreight freight) => this.freight = freight;

        public long Accept(HarvestInventory source, MaterialId material, long volume) =>
            material == Material && freight.Program.Contains(material) ? freight.Load(source, material, volume) : 0;
    }

    /// <summary>One tractor-beam chain: a hopper, a row of masts and the port it is connected to.</summary>
    public sealed class BeamLine
    {
        internal readonly List<Vector3> Nodes = new List<Vector3>();
        internal readonly List<float> Yaws = new List<float>(), Foundations = new List<float>(), FallSpeeds = new List<float>();
        internal readonly PortSink Sink;
        internal int BuiltLayout = -1;
        internal bool GeometryDirty;
        internal int CheckedTerrain = -1;
        internal Transform Root, LinkBeam;
        internal readonly List<Transform> NodeRoots = new List<Transform>(), Beams = new List<Transform>(),
            Rings = new List<Transform>(), Cores = new List<Transform>(), Lumps = new List<Transform>();
        internal Renderer Status;
        internal TextMeshPro Label;
        internal int LabelPort = -2, LabelLanguage = -1;

        public BeamChain Chain { get; }
        /// <summary>Port (= container plot index) this chain feeds; 0 = not connected yet.</summary>
        public int Port { get; internal set; }
        public int MastCount => Math.Max(0, Nodes.Count - 1);
        public int LayoutRevision { get; internal set; }

        internal BeamLine(BeamSettings settings, EarthFreight freight)
        {
            Chain = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
            Sink = new PortSink(freight);
        }
    }

    /// <summary>
    /// The tractor-beam network (ENTSCHEIDUNGEN.md #72-#74): several chains, each from its own hopper over masts to one
    /// beam port of the elevator. Every container plot of the platform has a port; a chain connects when its last mast
    /// is within port range, and from then on its hopper only takes that port's material (filter shown at the hopper)
    /// and its lumps only enter that material's container – nothing is lost or booked twice. The host simulates; a
    /// guest only shows the replicated state. The public "active" members describe the chain under construction.
    /// </summary>
    public sealed class BeamNetwork : MonoBehaviour
    {
        private const float OrbHeight = 3.2f, HopperHeight = 1.25f;
        private static readonly Color Violet = new Color(.62f, .38f, .95f), MastColor = new Color(.22f, .32f, .36f),
            Mint = new Color(.38f, .84f, .68f), Amber = new Color(1f, .72f, .2f), Dim = new Color(.25f, .3f, .36f);
        private static readonly int TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_Glow");
        private readonly List<BeamLine> lines = new List<BeamLine>();
        private readonly List<Vector2> supportPoints = new List<Vector2>();
        private int active = -1;
        private MaterialPropertyBlock tint;
        private VoxelPlanet planet;
        private EarthElevator elevator;
        private PlanetPlacement placement;
        private Func<PlacementResult, PlacementResult> chainRule;
        private Material finish;
        private ModelLibrary models;
        private readonly Dictionary<int, TextMeshPro> portLabels = new Dictionary<int, TextMeshPro>();
        private int portLabelLanguage = -1, portMask = -1;
        private readonly float[] portFlow = new float[32];

        public BeamSettings Settings { get; private set; }
        public bool Replica { get; set; }
        public IReadOnlyList<BeamLine> Lines => lines;
        /// <summary>The chain under construction, or null when the next build starts a new chain.</summary>
        public BeamLine Active => active >= 0 && active < lines.Count ? lines[active] : null;
        /// <summary>Chain shown in the HUD: the one under construction, else the newest.</summary>
        public BeamLine StatusLine => Active ?? (lines.Count > 0 ? lines[lines.Count - 1] : null);
        /// <summary>Chain of the active line, or the newest chain (HUD), or an empty chain.</summary>
        public BeamChain Chain => StatusLine?.Chain ?? emptyChain;
        private BeamChain emptyChain;
        public int MastCount => Active?.MastCount ?? 0;
        public int TotalMasts
        {
            get
            {
                int count = 0;
                foreach (var line in lines) count += line.MastCount;
                return count;
            }
        }
        public bool HasHopper => Active != null;
        public int LayoutRevision { get; private set; }
        /// <summary>Port a build preview would connect to (glows on the platform), 0 = none.</summary>
        public int PreviewPort { get; set; }
        public Vector3 MastEmitter(Vector3 foot) => foot + Up(foot) * OrbHeight;
        /// <summary>Next thing the chain builds: a new hopper, then masts.</summary>
        public PlaceableKind NextKind => HasHopper ? PlaceableKind.TractorMast : PlaceableKind.BeamHopper;
        /// <summary>World foot of the last node of the active chain.</summary>
        public Vector3 LastFoot => planet.transform.TransformPoint(Active.Nodes[Active.Nodes.Count - 1]);
        /// <summary>The chain shown in the HUD is connected to its port and in range.</summary>
        public bool Connected => StatusLine != null && IsConnected(StatusLine);
        public float PortRange => Settings.PortRange;

        public void Initialize(VoxelPlanet planet, EarthElevator elevator, BeamSettings settings, PlanetPlacement placement,
            ModelLibrary models = null)
        {
            this.models = models;
            this.planet = planet;
            this.elevator = elevator;
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            chainRule = ChainRule;
            placement.Catalog.Footprint(PlaceableKind.TractorMast).SamplePoints(supportPoints);
            supportPoints.Add(Vector2.zero);
            Settings = settings ? settings : throw new MissingReferenceException("Traktorstrahl-Einstellungen fehlen.");
            emptyChain = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
            finish = FieldProps.Finish();
            tint = new MaterialPropertyBlock();
        }

        public bool Unlocked => elevator.Freight.CompletedContracts >= Settings.UnlockAfterContracts;
        public int NextPrice => HasHopper ? Settings.MastPrice : Settings.HopperPrice;

        private Vector3 Up(Vector3 world) => Planets.RadialGravity.Up(world, planet.transform.position);

        /// <summary>World position of a node's beam emitter on the active chain.</summary>
        public Vector3 Orb(int node) => Orb(Active, node);

        public Vector3 Orb(BeamLine line, int node)
        {
            Vector3 foot = planet.transform.TransformPoint(line.Nodes[node]);
            return foot + Up(foot) * (node == 0 ? HopperHeight : OrbHeight);
        }

        // ------------------------------------------------------------------ ports
        /// <summary>Material of a port (= container plot), None for reserve plots.</summary>
        public MaterialId PortMaterial(int port)
        {
            var program = elevator.Freight.Program;
            return port >= 1 && port <= program.Materials.Count ? program.Materials[port - 1].Id : MaterialId.None;
        }

        /// <summary>World centre of a port's receiver ring (beam target).</summary>
        public Vector3 PortPoint(int port)
        {
            var part = elevator.Rig?.PortOf(port);
            if (part != null) return part.Root.position;
            // Without the model: on the rim above the container plot.
            var plots = elevator.Plots;
            if (plots != null && port >= 1 && port <= plots.Count)
            {
                var plot = plots[port - 1];
                return elevator.transform.TransformPoint(plot.Rotation * Vector3.forward * (elevator.PlatformRadius + 1) + Vector3.up * (plot.Local.y + 2.2f));
            }
            return elevator.IntakePoint;
        }

        public int PortCount => elevator.Rig != null && elevator.Rig.Ports.Count > 0 ? elevator.Rig.Ports.Count : elevator.Plots?.Count ?? 0;

        public bool ReachesPort(Vector3 foot, int port) => port > 0 && Vector3.Distance(MastEmitter(foot), PortPoint(port)) <= PortRange;

        /// <summary>Kept for the HUD and older callers: reaches any usable port.</summary>
        public bool ReachesIntake(Vector3 foot) => BestPort(foot, Active, 0, out _, out _) > 0;

        /// <summary>The chain that feeds a port, or null.</summary>
        public BeamLine LineAt(int port)
        {
            foreach (var line in lines) if (line.Port == port && port > 0) return line;
            return null;
        }

        public bool IsConnected(BeamLine line) => line.Port > 0 && line.MastCount > 0 &&
            ReachesPort(planet.transform.TransformPoint(line.Nodes[line.Nodes.Count - 1]), line.Port);

        /// <summary>
        /// Why <paramref name="line"/> may not connect to <paramref name="port"/> (localization key), or null: the
        /// material must exist and be unlocked, no other chain may feed the port, and the chain may only carry that
        /// material already.
        /// </summary>
        public string PortProblem(BeamLine line, int port)
        {
            var material = PortMaterial(port);
            if (material == MaterialId.None) return "build.portReserve";
            if (!elevator.Freight.Unlocks.IsUnlocked(material)) return "build.portLocked";
            var owner = LineAt(port);
            if (owner != null && owner != line) return "build.portTaken";
            if (line != null && Carries(line, material)) return "build.portMaterial";
            return null;
        }

        /// <summary>True when the chain holds anything other than <paramref name="material"/>.</summary>
        private static bool Carries(BeamLine line, MaterialId material)
        {
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if ((MaterialId)m != material && line.Chain.Hopper.AmountOf((MaterialId)m) > 0) return true;
            for (int i = 0; i < line.Chain.SlotCount; i++)
                if (line.Chain.Slot(i) != MaterialId.None && line.Chain.Slot(i) != material) return true;
            return false;
        }

        /// <summary>
        /// Port a mast at <paramref name="foot"/> would connect to: the aimed port if given and usable, else the nearest
        /// usable port in range. <paramref name="problem"/> names why the nearest port in range is not usable.
        /// </summary>
        public int BestPort(Vector3 foot, BeamLine line, int aimed, out string problem, out float distance)
        {
            problem = null;
            distance = float.MaxValue;
            Vector3 emitter = MastEmitter(foot);
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int port = 1; port <= PortCount; port++)
            {
                float d = Vector3.Distance(emitter, PortPoint(port));
                if (d < distance && PortMaterial(port) != MaterialId.None && elevator.Freight.Unlocks.IsUnlocked(PortMaterial(port)))
                    distance = d;
                if (d > PortRange) continue;
                string reason = PortProblem(line, port);
                if (reason != null)
                {
                    if (problem == null || port == aimed) problem = reason;
                    continue;
                }
                if (port == aimed) return port;
                if (d < bestDistance) { bestDistance = d; best = port; }
            }
            return best;
        }

        // ------------------------------------------------------------------ building
        /// <summary>Chain rules on top of the ground check: unlock, mast count, range and spacing to the last node.</summary>
        private PlacementResult ChainRule(PlacementResult result)
        {
            if (!Unlocked) return result.Reject("place.locked");
            if (!HasHopper)
            {
                if (lines.Count >= Math.Max(1, PortCount)) return result.Reject("place.maxChains");
                return result;
            }
            if (TotalMasts >= Settings.MaximumMasts) return result.Reject("place.maxMasts");
            float distance = Vector3.Distance(LastFoot, result.Pose.position);
            if (distance > Settings.Range) return result.Reject("place.tooFar", distance);
            if (distance < Settings.MinimumSpacing) return result.Reject("place.tooClose");
            return result;
        }

        /// <summary>
        /// Evaluates the next hopper or mast at an aimed terrain point; preview and build use the same call.
        /// <paramref name="reach"/> 0 skips the reach test (host replays, tests).
        /// </summary>
        public PlacementResult Plan(Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0, bool inAir = false)
        {
            var request = placement.Request(NextKind, worldTarget, yaw, normal, viewer, reach);
            if (inAir)
            {
                if (!HasHopper) return PlacementResult.Invalid("place.noGround");
                var local = placement.ToLocal(worldTarget);
                if (local.magnitude >= planet.Data.Radius * 2 ||
                    planet.Data.IsSolid(Vector3Int.FloorToInt(local)) ||
                    (reach > 0 && Physics.Linecast(viewer, worldTarget, ~(1 << 2), QueryTriggerInteraction.Ignore)))
                    return PlacementResult.Invalid("place.blocked");
                request.InAir = true;
            }
            return placement.Evaluate(request, chainRule);
        }

        /// <summary>
        /// Aiming at a port: proposes a mast site on the free ground in front of it, in port range and within chain range
        /// of the last node, nearest to the aim first (Weiterentwicklung von PlanIntakeMast, ENTSCHEIDUNGEN.md #73).
        /// </summary>
        public PlacementResult PlanPortMast(int port, Vector3 aim, Vector3 viewer, float reach, float yaw, out Vector3 target, out Vector3 normal)
        {
            target = PortPoint(port);
            normal = elevator.transform.up;
            if (!HasHopper) return PlacementResult.Invalid("build.portNeedsHopper");
            string problem = PortProblem(Active, port);
            if (problem != null) return PlacementResult.Invalid(problem);
            var dock = elevator.transform;
            Vector3 receiver = PortPoint(port);
            Vector3 outward = Vector3.ProjectOnPlane(receiver - dock.position, dock.up).normalized;
            Vector3 side = Vector3.Cross(dock.up, outward);
            var result = PlacementResult.Invalid("build.noPortSite");
            float best = float.MaxValue;
            Vector3 bestTarget = target, bestNormal = normal;
            PlacementResult bestResult = result;
            for (float along = 1.5f; along <= PortRange; along += 1)
            for (float lateral = -3; lateral <= 3.01f; lateral += 1.5f)
            {
                Vector3 probe = receiver + outward * along + side * lateral;
                if (!placement.Surface(placement.ToLocal(probe), out var foot, out var groundNormal)) continue;
                if (!ReachesPort(foot, port)) continue;
                var candidate = Plan(foot, yaw, groundNormal, viewer, reach);
                if (!candidate.Valid)
                {
                    if (candidate.Reason == "place.tooFar" || candidate.Reason == "place.tooClose" || candidate.Reason == "place.maxMasts")
                        result = candidate;
                    continue;
                }
                float score = Vector3.Distance(foot, aim);
                if (score >= best) continue;
                best = score;
                bestTarget = foot;
                bestNormal = groundNormal;
                bestResult = candidate;
            }
            if (best == float.MaxValue) return result;
            target = bestTarget;
            normal = bestNormal;
            return bestResult;
        }

        /// <summary>Builds the next node if the placement is valid and the wallet pays. The reason is localized.</summary>
        public bool TryBuild(Vector3 worldTarget, EarthFreight wallet, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0, bool inAir = false, int aimedPort = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = Plan(worldTarget, yaw, normal, viewer, reach, inAir);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            if (!wallet.Spend(NextPrice)) { reason = UI.Localization.Format("place.credits", NextPrice); return false; }
            var line = Active;
            if (line == null)
            {
                line = new BeamLine(Settings, elevator.Freight);
                lines.Add(line);
                active = lines.Count - 1;
            }
            else line.Chain.AddSegment();
            line.Nodes.Add(planet.transform.InverseTransformPoint(plan.Pose.position));
            line.Yaws.Add(yaw);
            line.Foundations.Add(plan.FoundationDepth);
            line.FallSpeeds.Add(0);
            line.CheckedTerrain = -1;
            if (line.MastCount > 0)
            {
                int port = BestPort(plan.Pose.position, line, aimedPort, out _, out _);
                if (port > 0)
                {
                    // Connected: the hopper takes this port's material from now on; the next build starts a new chain.
                    line.Port = port;
                    line.Sink.Material = PortMaterial(port);
                    active = -1;
                }
            }
            line.LayoutRevision++;
            LayoutRevision++;
            reason = null;
            return true;
        }

        /// <summary>
        /// Removes the last mast of the chain under construction (or, when none is open, of the newest chain, which then
        /// disconnects and becomes the active chain again), or an empty hopper; refunds its price.
        /// </summary>
        public bool TryRemoveLast(EarthFreight wallet)
        {
            if (Replica) return false;
            var line = Active ?? (lines.Count > 0 ? lines[lines.Count - 1] : null);
            if (line == null) return false;
            if (line.MastCount > 0)
            {
                if (!line.Chain.TryRemoveSegment()) return false;
                wallet.Refund(Settings.MastPrice);
            }
            else if (line.Chain.Hopper.Amount == 0) wallet.Refund(Settings.HopperPrice);
            else return false;
            line.Nodes.RemoveAt(line.Nodes.Count - 1);
            line.Yaws.RemoveAt(line.Yaws.Count - 1);
            line.Foundations.RemoveAt(line.Foundations.Count - 1);
            line.FallSpeeds.RemoveAt(line.FallSpeeds.Count - 1);
            active = lines.IndexOf(line);
            // The port stays reserved for this chain while it still holds that material; an empty chain lets it go.
            if (line.MastCount == 0 && line.Chain.LumpCount == 0 && line.Chain.Hopper.Amount == 0) line.Port = 0;
            if (line.Nodes.Count == 0)
            {
                DestroyLine(line);
                lines.RemoveAt(active);
                active = -1;
            }
            else line.LayoutRevision++;
            LayoutRevision++;
            return true;
        }

        /// <summary>The chain whose hopper carries a collider (player aims at it).</summary>
        public BeamLine LineOf(Collider hopper)
        {
            var marker = hopper ? hopper.GetComponent<BeamHopper>() : null;
            return marker != null ? marker.Line : null;
        }

        /// <summary>Moves the chain's material from a backpack into its hopper (nothing before the chain has a port).</summary>
        public long LoadHopper(HarvestInventory pack, BeamLine line = null)
        {
            line ??= StatusLine;
            if (line == null || line.Port <= 0) return 0;
            return pack.TransferTo(line.Chain.Hopper, PortMaterial(line.Port));
        }

        /// <summary>Nearest hopper within <paramref name="range"/> of a world point whose chain takes the material.</summary>
        public BeamLine NearestHopper(Vector3 world, float range, MaterialId material = MaterialId.None)
        {
            BeamLine best = null;
            float bestDistance = range;
            foreach (var line in lines)
            {
                if (line.Nodes.Count == 0 || line.Port <= 0) continue;
                if (material != MaterialId.None && PortMaterial(line.Port) != material) continue;
                float d = Vector3.Distance(world, Orb(line, 0));
                if (d <= bestDistance) { bestDistance = d; best = line; }
            }
            return best;
        }

        /// <summary>Unloads a source (robot, pump tank) into the nearest suitable hopper; returns the moved volume.</summary>
        public long Feed(HarvestInventory source, Vector3 world, float range)
        {
            long moved = 0;
            foreach (var line in lines)
            {
                if (line.Nodes.Count == 0 || line.Port <= 0 || Vector3.Distance(world, Orb(line, 0)) > range) continue;
                moved += source.TransferTo(line.Chain.Hopper, PortMaterial(line.Port));
            }
            return moved;
        }

        // ------------------------------------------------------------------ save
        public BeamNetworkSnapshot Capture()
        {
            var state = new BeamNetworkSnapshot { lines = new BeamLineSnapshot[lines.Count], active = active };
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                state.lines[i] = new BeamLineSnapshot
                {
                    nodes = line.Nodes.ToArray(), yaws = line.Yaws.ToArray(), foundations = line.Foundations.ToArray(),
                    chain = line.Chain.Capture(), port = line.Port
                };
            }
            return state;
        }

        public static void Validate(BeamNetworkSnapshot state, BeamSettings settings, float planetExtent, int ports = 64)
        {
            if (state == null) return;
            if (state.lines == null)
            {
                // Up to version 9: one chain.
                ValidateLine(state.nodes, state.yaws, state.foundations, state.chain, settings, planetExtent, settings.MaximumMasts + 1);
                return;
            }
            if (state.lines.Length > ports || state.active < -1 || state.active >= Math.Max(1, state.lines.Length))
                throw new System.IO.InvalidDataException("Ungültige Mastketten.");
            int masts = 0;
            var used = new HashSet<int>();
            foreach (var line in state.lines)
            {
                if (line == null) throw new System.IO.InvalidDataException("Ungültige Mastkette.");
                ValidateLine(line.nodes, line.yaws, line.foundations, line.chain, settings, planetExtent, settings.MaximumMasts + 1);
                if (line.nodes.Length == 0) throw new System.IO.InvalidDataException("Leere Mastkette.");
                masts += line.nodes.Length - 1;
                if (line.port < -1 || line.port > ports || (line.port > 0 && !used.Add(line.port)))
                    throw new System.IO.InvalidDataException("Ungültiger Port.");
            }
            if (masts > settings.MaximumMasts) throw new System.IO.InvalidDataException("Zu viele Masten.");
        }

        private static void ValidateLine(Vector3[] nodes, float[] yaws, float[] foundations, BeamChainSnapshot chain, BeamSettings settings,
            float planetExtent, int maxNodes)
        {
            if (nodes == null || nodes.Length > maxNodes) throw new System.IO.InvalidDataException("Ungültige Mastkette.");
            foreach (var node in nodes)
                if (!(node.sqrMagnitude < planetExtent * planetExtent * 4)) throw new System.IO.InvalidDataException("Ungültiger Mast.");
            if ((yaws != null && yaws.Length != nodes.Length) || (foundations != null && foundations.Length != nodes.Length))
                throw new System.IO.InvalidDataException("Mastposen passen nicht zur Kette.");
            if (yaws != null)
                foreach (float yaw in yaws)
                    if (!(Mathf.Abs(yaw) <= 3600)) throw new System.IO.InvalidDataException("Ungültige Mastdrehung.");
            if (foundations != null)
                foreach (float depth in foundations)
                    if (!(depth >= 0 && depth < 20)) throw new System.IO.InvalidDataException("Ungültiges Mastfundament.");
            BeamChain.Validate(chain, settings.HopperCubicMetres * BeamChain.Lump, settings.SlotsPerSegment, settings.StepSeconds);
            if (chain.segments != Math.Max(0, nodes.Length - 1) || (nodes.Length == 0 && Array.Exists(chain.hopper, amount => amount != 0)))
                throw new System.IO.InvalidDataException("Mastkette und Strahl passen nicht.");
        }

        /// <summary>Volume of a material held by every chain of a snapshot (material balance).</summary>
        public static long Holding(BeamNetworkSnapshot state, MaterialId material)
        {
            if (state == null) return 0;
            if (state.lines == null) return BeamChain.Holding(state.chain, material);
            long volume = 0;
            foreach (var line in state.lines) volume += BeamChain.Holding(line.chain, material);
            return volume;
        }

        /// <summary>
        /// Port of a chain migrated from a single-chain save (version 9 or older): the port of the material it carries
        /// most, if its last mast reaches that port; otherwise 0 (unconnected, the player re-attaches it). Pure rule, so
        /// it is testable without a scene.
        /// </summary>
        public static int MigratedPort(BeamChainSnapshot chain, FreightProgram program, Func<int, bool> reaches)
        {
            if (chain == null || chain.segments == 0) return 0;
            var amounts = new long[HarvestInventory.MaterialSlots];
            for (int m = 0; m < amounts.Length && m < chain.hopper.Length; m++) amounts[m] = chain.hopper[m];
            foreach (var slot in chain.slots) if (slot != MaterialId.None) amounts[(int)slot] += BeamChain.Lump;
            int best = -1;
            for (int i = 0; i < program.Materials.Count; i++)
            {
                long amount = amounts[(int)program.Materials[i].Id];
                if (amount > 0 && (best < 0 || amount > amounts[(int)program.Materials[best].Id])) best = i;
            }
            if (best < 0) return 0;
            // Mixed leftovers would block a single-material port: only a chain with one material reconnects.
            for (int m = 1; m < amounts.Length; m++)
                if (amounts[m] > 0 && m != (int)program.Materials[best].Id) return 0;
            return reaches(best + 1) ? best + 1 : 0;
        }

        public void Restore(BeamNetworkSnapshot state)
        {
            state ??= new BeamNetworkSnapshot { lines = Array.Empty<BeamLineSnapshot>() };
            var incoming = state.lines;
            if (incoming == null)
            {
                // Single-chain save (version 9 and older): becomes one chain, its port assigned below.
                incoming = state.nodes != null && state.nodes.Length > 0
                    ? new[] { new BeamLineSnapshot { nodes = state.nodes, yaws = state.yaws, foundations = state.foundations, chain = state.chain, port = -1 } }
                    : Array.Empty<BeamLineSnapshot>();
                state.active = incoming.Length > 0 ? 0 : -1;
            }
            // Replicas keep their line objects (and visuals) when the layout did not change; only feet that fell move.
            bool sameLayout = incoming.Length == lines.Count;
            for (int i = 0; sameLayout && i < incoming.Length; i++)
            {
                var s = incoming[i];
                var line = lines[i];
                sameLayout = s.yaws != null && s.foundations != null && s.nodes.Length == line.Nodes.Count && s.port == line.Port;
                for (int k = 0; sameLayout && k < line.Nodes.Count; k++)
                    sameLayout = line.Yaws[k] == s.yaws[k] && line.Foundations[k] == s.foundations[k];
            }
            if (sameLayout)
            {
                for (int i = 0; i < incoming.Length; i++)
                {
                    var line = lines[i];
                    line.Chain.Restore(ChainOf(incoming[i]));
                    for (int k = 0; k < line.Nodes.Count; k++)
                    {
                        if (line.Nodes[k] == incoming[i].nodes[k]) continue;
                        line.Nodes[k] = incoming[i].nodes[k];
                        line.FallSpeeds[k] = 0;
                        line.GeometryDirty = true;
                        line.CheckedTerrain = -1;
                    }
                }
                active = state.active;
                return;
            }
            foreach (var line in lines) DestroyLine(line);
            lines.Clear();
            foreach (var s in incoming)
            {
                var line = new BeamLine(Settings, elevator.Freight);
                line.Chain.Restore(ChainOf(s));
                bool posed = s.yaws != null && s.foundations != null;
                for (int i = 0; i < s.nodes.Length; i++)
                {
                    line.FallSpeeds.Add(0);
                    if (posed)
                    {
                        line.Nodes.Add(s.nodes[i]);
                        line.Yaws.Add(s.yaws[i]);
                        line.Foundations.Add(s.foundations[i]);
                        continue;
                    }
                    // Saves before version 7 stored only the aimed ground point: settle it once with today's rules.
                    Vector3 world = planet.transform.TransformPoint(s.nodes[i]);
                    var kind = i == 0 ? PlaceableKind.BeamHopper : PlaceableKind.TractorMast;
                    var settled = placement.Evaluate(placement.Request(kind, world, 0), null, null, false);
                    line.Nodes.Add(settled.Contacts > 0 ? planet.transform.InverseTransformPoint(settled.Pose.position) : s.nodes[i]);
                    line.Yaws.Add(0);
                    line.Foundations.Add(settled.Contacts > 0 ? settled.FoundationDepth : 0);
                }
                line.Port = s.port;
                lines.Add(line);
                if (line.Port < 0)
                {
                    Vector3 last = planet.transform.TransformPoint(line.Nodes[line.Nodes.Count - 1]);
                    line.Port = MigratedPort(s.chain, elevator.Freight.Program,
                        port => ReachesPort(last, port) && LineAt(port) == null);
                }
                line.Sink.Material = PortMaterial(line.Port);
                line.LayoutRevision++;
            }
            active = state.active >= 0 && state.active < lines.Count && lines[state.active].Port <= 0 ? state.active : -1;
            // A migrated chain without a port stays open for building.
            if (active < 0)
                for (int i = 0; i < lines.Count; i++) if (lines[i].Port <= 0) active = i;
            LayoutRevision++;
        }

        private BeamChainSnapshot ChainOf(BeamLineSnapshot s) => s.chain ?? new BeamChainSnapshot
        {
            segments = Math.Max(0, s.nodes.Length - 1), slots = new MaterialId[Math.Max(0, s.nodes.Length - 1) * Settings.SlotsPerSegment],
            hopper = new long[HarvestInventory.MaterialSlots]
        };

        // ------------------------------------------------------------------ simulation
        private void FixedUpdate()
        {
            if (Replica) return;
            var footprint = placement.Catalog.Footprint(PlaceableKind.TractorMast);
            foreach (var line in lines)
            {
                if (line.MastCount == 0 || line.CheckedTerrain == planet.MeshRebuilds) continue;
                line.CheckedTerrain = planet.MeshRebuilds;
                for (int i = 1; i < line.Nodes.Count; i++)
                {
                    Vector3 foot = placement.ToWorld(line.Nodes[i]);
                    Vector3 up = Up(foot);
                    float speed = line.FallSpeeds[i] + 9.81f * Time.fixedDeltaTime;
                    float step = Mathf.Min(speed * Time.fixedDeltaTime, line.Nodes[i].magnitude);
                    Quaternion rotation = PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, line.Yaws[i]);
                    // Sweep the centre and corners to the next foot position so even a fast fall lands on the first floor.
                    float lift = footprint.Sink + .25f;
                    foreach (Vector2 sample in supportPoints)
                    {
                        Vector3 origin = foot + rotation * new Vector3(sample.x, lift, sample.y);
                        if (placement.Ground.Cast(origin, -up, lift + step, out float distance, out _))
                            step = Mathf.Min(step, Mathf.Max(0, distance - lift + footprint.Sink));
                    }
                    if (step < .0001f) { line.FallSpeeds[i] = 0; continue; }
                    line.Nodes[i] = placement.ToLocal(foot - up * step);
                    line.FallSpeeds[i] = speed;
                    line.GeometryDirty = true;
                    line.CheckedTerrain = -1;
                    if (line.Foundations[i] > 0) { line.Foundations[i] = 0; line.LayoutRevision++; LayoutRevision++; }
                }
            }
        }

        private void Update()
        {
            if (Settings == null) return;
            float dt = Time.deltaTime;
            for (int p = 0; p < portFlow.Length; p++) portFlow[p] = Mathf.Max(0, portFlow[p] - dt);
            foreach (var line in lines)
            {
                if (!Replica)
                {
                    long before = line.Chain.Delivered;
                    line.Chain.Advance(dt, IsConnected(line) ? line.Sink : null);
                    if (line.Chain.Delivered != before && line.Port > 0 && line.Port < portFlow.Length) portFlow[line.Port] = 1.5f;
                }
                else if (line.Chain.LumpCount > 0 && IsConnected(line) && line.Port < portFlow.Length) portFlow[line.Port] = 1.5f;
                if (line.BuiltLayout != line.LayoutRevision) BuildProps(line);
                if (line.GeometryDirty) UpdateGeometry(line);
                Render(line);
            }
            UpdatePorts();
        }

        // ------------------------------------------------------------------ visuals
        private void DestroyLine(BeamLine line)
        {
            if (line.Root) Destroy(line.Root.gameObject);
            line.Root = null;
        }

        private void BuildProps(BeamLine line)
        {
            line.BuiltLayout = line.LayoutRevision;
            if (line.Root) Destroy(line.Root.gameObject);
            line.Root = new GameObject($"Kette {lines.IndexOf(line) + 1}").transform;
            line.Root.SetParent(transform, false);
            line.NodeRoots.Clear();
            line.Rings.Clear();
            line.Cores.Clear();
            line.Beams.Clear();
            line.Lumps.Clear();
            line.Status = null;
            line.Label = null;
            line.LinkBeam = null;
            line.LabelPort = -2;
            for (int i = 0; i < line.Nodes.Count; i++)
            {
                Vector3 foot = planet.transform.TransformPoint(line.Nodes[i]);
                var root = new GameObject(i == 0 ? "Sammeltrichter" : $"Traktormast {i}").transform;
                root.SetParent(line.Root, false);
                root.SetPositionAndRotation(foot, PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, line.Yaws[i]));
                line.NodeRoots.Add(root);
                // A mast sheds its original foundation when it starts to fall.
                float half = i == 0 ? .9f : .5f;
                if (line.Foundations[i] > 0)
                    Planets.Grounding.Foundation(root, new Vector2(-half, -half), new Vector2(half, half), line.Foundations[i], models, finish);
                var model = models ? models.Spawn(i == 0 ? GameModel.BeamHopper : GameModel.TractorMast, root, finish) : null;
                if (model)
                {
                    AddIfFound(line.Cores, ModelLibrary.Find(model, "Strahlkern"));
                    AddIfFound(line.Rings, ModelLibrary.Find(model, "Ring"));
                }
                if (i == 0)
                {
                    if (model) line.Status = ModelLibrary.Find(model, "Statusleuchte")?.GetComponent<Renderer>();
                    else
                    {
                        FieldProps.Part(root, "Trichtersockel", PrimitiveType.Cylinder, Vector3.up * .3f, new Vector3(1.4f, .3f, 1.4f), MastColor, finish);
                        FieldProps.Part(root, "Trichter", PrimitiveType.Cylinder, Vector3.up * .85f, new Vector3(1.7f, .25f, 1.7f), Amber, finish);
                        FieldProps.Part(root, "Strahlkern", PrimitiveType.Sphere, Vector3.up * HopperHeight, Vector3.one * .45f, Violet, finish);
                    }
                    var box = root.gameObject.AddComponent<BoxCollider>();
                    box.center = Vector3.up * .6f;
                    box.size = new Vector3(1.7f, 1.2f, 1.7f);
                    root.gameObject.AddComponent<BeamHopper>().Line = line;
                    if (!line.Status)
                        line.Status = FieldProps.Part(root, "Statusleuchte", PrimitiveType.Sphere, new Vector3(.75f, .7f, 0),
                            Vector3.one * .22f, Mint, finish).GetComponent<Renderer>();
                    // Filter display above the hopper: the port's material (or that it still needs one).
                    var label = new GameObject("Filter").AddComponent<TextMeshPro>();
                    label.transform.SetParent(root, false);
                    label.transform.localPosition = Vector3.up * 2.4f;
                    label.fontSize = 3.2f;
                    label.alignment = TextAlignmentOptions.Center;
                    label.rectTransform.sizeDelta = new Vector2(6, 1.2f);
                    label.outlineWidth = .25f;
                    label.gameObject.AddComponent<UI.Billboard>();
                    line.Label = label;
                    continue;
                }
                var beam = Beam(line.Root, $"Strahl {i}", Orb(line, i - 1), Orb(line, i));
                line.Beams.Add(beam);
                if (model) continue;
                FieldProps.Part(root, "Fuß", PrimitiveType.Cylinder, Vector3.up * .1f, new Vector3(.7f, .1f, .7f), MastColor, finish);
                FieldProps.Part(root, "Mast", PrimitiveType.Cylinder, Vector3.up * 1.5f, new Vector3(.16f, 1.5f, .16f), MastColor, finish);
                FieldProps.Part(root, "Ring", PrimitiveType.Cylinder, Vector3.up * (OrbHeight - .3f), new Vector3(.6f, .04f, .6f), Mint, finish);
                FieldProps.Part(root, "Strahlkern", PrimitiveType.Sphere, Vector3.up * OrbHeight, Vector3.one * .38f, Violet, finish);
            }
            if (line.MastCount > 0 && line.Port > 0)
            {
                line.LinkBeam = Beam(line.Root, "Port-Einspeisung", Orb(line, line.MastCount), PortPoint(line.Port));
                line.Beams.Add(line.LinkBeam);
            }
        }

        private Transform Beam(Transform parent, string label, Vector3 from, Vector3 to)
        {
            var beam = FieldProps.Part(parent, label, PrimitiveType.Cylinder, Vector3.zero, Vector3.one, Violet, finish).transform;
            SetSpan(beam, from, to);
            return beam;
        }

        private void UpdateGeometry(BeamLine line)
        {
            line.GeometryDirty = false;
            for (int i = 0; i < line.Nodes.Count && i < line.NodeRoots.Count; i++)
            {
                Vector3 foot = placement.ToWorld(line.Nodes[i]);
                line.NodeRoots[i].SetPositionAndRotation(foot, PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, line.Yaws[i]));
                if (i > 0 && i - 1 < line.Beams.Count) SetSpan(line.Beams[i - 1], Orb(line, i - 1), Orb(line, i));
            }
        }

        private static void SetSpan(Transform beam, Vector3 from, Vector3 to)
        {
            beam.position = (from + to) * .5f;
            beam.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            beam.localScale = new Vector3(.07f, Vector3.Distance(from, to) * .5f, .07f);
        }

        private void Render(BeamLine line)
        {
            var chain = line.Chain;
            int count = chain.SlotCount;
            while (line.Lumps.Count < count)
                line.Lumps.Add(FieldProps.Part(line.Root, "Materialklumpen", PrimitiveType.Cube, Vector3.zero, Vector3.one * .42f, Color.white, finish).transform);
            float t = Mathf.SmoothStep(0, 1, chain.StepProgress);
            var program = elevator.Freight.Program;
            for (int i = 0; i < line.Lumps.Count; i++)
            {
                bool visible = i < count && chain.Slot(i) != MaterialId.None;
                line.Lumps[i].gameObject.SetActive(visible);
                if (!visible) continue;
                float slot = i + 1 - (chain.MovedIn(i) ? 1 - t : 0);
                Vector3 position = SlotPosition(line, slot);
                float wobble = Mathf.Sin(Time.time * 5 + i * 1.7f);
                line.Lumps[i].position = position + Up(position) * (.08f * wobble);
                line.Lumps[i].rotation = Quaternion.Euler(Time.time * 40 + i * 33, Time.time * 25 + i * 71, 0);
                var spec = program.Contains(chain.Slot(i)) ? program.Material(chain.Slot(i)).ContainerColor : Color.gray;
                tint.SetColor(TintId, spec);
                line.Lumps[i].GetComponent<Renderer>().SetPropertyBlock(tint);
            }
            bool connected = IsConnected(line);
            if (line.Status)
            {
                Color colour = line.Port > 0 && program.Contains(PortMaterial(line.Port)) ? program.Material(PortMaterial(line.Port)).ContainerColor : Amber;
                tint.SetColor(TintId, chain.Blocked || (line.MastCount > 0 && !connected) ? Amber : colour);
                line.Status.SetPropertyBlock(tint);
            }
            if (line.Label && (line.LabelPort != line.Port || line.LabelLanguage != UI.Localization.Revision))
            {
                line.LabelPort = line.Port;
                line.LabelLanguage = UI.Localization.Revision;
                var material = PortMaterial(line.Port);
                line.Label.text = material != MaterialId.None
                    ? UI.Localization.Format("beam.hopperFilter", program.Material(material).Name)
                    : UI.Localization.Text("beam.hopperNoPort");
                line.Label.color = material != MaterialId.None ? (Color)program.Material(material).ContainerColor : Amber;
            }
            if (line.LinkBeam)
            {
                line.LinkBeam.gameObject.SetActive(connected);
                if (connected) SetSpan(line.LinkBeam, Orb(line, line.MastCount), PortPoint(line.Port));
            }
            // Living beam: rings spin, cores breathe, beams shimmer in width.
            float time = Time.time;
            foreach (var ring in line.Rings) ring.Rotate(0, 90 * Time.deltaTime, 0, Space.Self);
            for (int i = 0; i < line.Cores.Count; i++) line.Cores[i].localScale = Vector3.one * (1 + .12f * Mathf.Sin(time * 4 + i));
            for (int i = 0; i < line.Beams.Count; i++)
            {
                var scale = line.Beams[i].localScale;
                float width = .07f * (1 + .35f * Mathf.Sin(time * 9 + i * 1.3f));
                line.Beams[i].localScale = new Vector3(width, scale.y, width);
            }
        }

        /// <summary>
        /// Port visuals: locked ports are hidden like their containers; the ring wears the material colour; the light is
        /// dim when free, pulses while a mast preview targets it, glows while its chain delivers and blinks amber when
        /// the chain lost range ("unterbrochen", e.g. after the platform sank). The sign names the material.
        /// </summary>
        private void UpdatePorts()
        {
            var rig = elevator.Rig;
            if (rig == null || rig.Ports.Count == 0) return;
            var program = elevator.Freight.Program;
            int mask = elevator.Freight.Unlocks.Mask;
            bool relabel = portLabelLanguage != UI.Localization.Revision || portMask != mask;
            portLabelLanguage = UI.Localization.Revision;
            portMask = mask;
            float time = Time.time;
            foreach (var port in rig.Ports)
            {
                var material = PortMaterial(port.Index);
                bool shown = material != MaterialId.None && elevator.Freight.Unlocks.IsUnlocked(material);
                if (port.Root.gameObject.activeSelf != shown) port.Root.gameObject.SetActive(shown);
                if (!shown) continue;
                Color colour = program.Material(material).ContainerColor;
                if (relabel)
                {
                    foreach (var ring in port.Rings) { tint.SetColor(TintId, colour); ring.SetPropertyBlock(tint); }
                    Label(port, program.Material(material).Name, colour);
                }
                var line = LineAt(port.Index);
                Color light;
                float glow;
                if (line != null && !IsConnected(line) && line.MastCount > 0)
                {
                    light = Amber;
                    glow = Mathf.Repeat(time, .8f) < .4f ? ModelLibrary.GlowStrength * 1.3f : .2f;
                }
                else if (line != null && IsConnected(line))
                {
                    light = port.Index < portFlow.Length && portFlow[port.Index] > 0 ? Mint : colour;
                    glow = ModelLibrary.GlowStrength * (port.Index < portFlow.Length && portFlow[port.Index] > 0 ? 1.4f : 1f);
                }
                else if (PreviewPort == port.Index)
                {
                    light = colour;
                    glow = ModelLibrary.GlowStrength * (.6f + .6f * Mathf.Abs(Mathf.Sin(time * 5)));
                }
                else
                {
                    light = Dim;
                    glow = .15f;
                }
                foreach (var renderer in port.Lights)
                {
                    renderer.GetPropertyBlock(tint);
                    tint.SetColor(TintId, light);
                    tint.SetFloat(GlowId, glow);
                    renderer.SetPropertyBlock(tint);
                }
            }
        }

        private void Label(PortPart port, string text, Color colour)
        {
            if (!port.Sign) return;
            if (!portLabels.TryGetValue(port.Index, out var label) || !label)
            {
                label = new GameObject("Portschild").AddComponent<TextMeshPro>();
                label.transform.SetParent(port.Sign, false);
                // On the sign face, facing outward (away from the tower).
                Vector3 outward = Vector3.ProjectOnPlane(port.Sign.position - elevator.transform.position, elevator.transform.up).normalized;
                label.transform.position = port.Sign.position + outward * .12f;
                label.transform.rotation = Quaternion.LookRotation(-outward, elevator.transform.up);
                label.fontSize = 2.4f;
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.sizeDelta = new Vector2(1.5f, .6f);
                label.enableAutoSizing = true;
                label.fontSizeMin = .8f;
                label.fontSizeMax = 2.4f;
                portLabels[port.Index] = label;
            }
            label.text = text;
            // Dark text on the glowing cyan sign face (contrast); the ring carries the material colour.
            label.color = new Color(.04f, .07f, .16f);
        }

        private static void AddIfFound(List<Transform> list, Transform item)
        {
            if (item) list.Add(item);
        }

        /// <summary>Continuous slot coordinate (0 = hopper emitter, k·S = mast k) to a world position.</summary>
        private Vector3 SlotPosition(BeamLine line, float slot)
        {
            int perSegment = line.Chain.SlotsPerSegment;
            int segment = Mathf.Clamp(Mathf.FloorToInt(slot / perSegment), 0, Math.Max(0, line.MastCount - 1));
            float along = Mathf.Clamp01((slot - segment * perSegment) / perSegment);
            return Vector3.Lerp(Orb(line, segment), Orb(line, segment + 1), along);
        }

        private void OnDestroy()
        {
            if (finish) Destroy(finish);
        }
    }
}
