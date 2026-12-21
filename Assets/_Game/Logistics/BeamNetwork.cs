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
        /// <summary>Version 27: stable id of the chain (&gt; 0, never reused). 0 in older saves: numbered on load.</summary>
        public int id;
        /// <summary>Planet-local foot positions; index 0 is the hopper, the rest are masts.</summary>
        public Vector3[] nodes = Array.Empty<Vector3>();
        public float[] yaws;
        public float[] foundations;
        /// <summary>Beam content; from the tier update also the tier per node (<see cref="BeamChainSnapshot.tiers"/>).</summary>
        public BeamChainSnapshot chain;
        /// <summary>Port (= container plot) the chain feeds; 0 = not connected; -1 = migrated chain, assigned on load.</summary>
        public int port;
        /// <summary>Endpoint (buffer store, sorter) the chain feeds instead of a port; 0 = none (older saves).</summary>
        public int endpoint;
        /// <summary>Version 24: the sources the chain draws from (<see cref="BeamLinks"/>), valid when <see cref="linked"/> is set.</summary>
        public BeamLinkRef[] feeders;
        /// <summary>
        /// Version 24: <see cref="feeders"/> holds the explicit links. False in older saves: the sources in reach of the hopper
        /// are linked once after loading (they fed it by proximity before).
        /// </summary>
        public bool linked;
        /// <summary>Version 24: a water line (suction mast, carries only water, #239).</summary>
        public bool water;
        /// <summary>Version 27: junction mast the chain starts at instead of a hopper (its first node); 0 = none.</summary>
        public int from;
        /// <summary>Version 27: name the player gave the route (empty = none).</summary>
        public string name;
    }

    /// <summary>A junction mast of a save (version 27): chains end at it (<see cref="BeamLineSnapshot.endpoint"/>) and start from it.</summary>
    [Serializable]
    public sealed class BeamJunctionSnapshot
    {
        public int id;
        /// <summary>Planet-local foot; also the shared end or first node of its chains.</summary>
        public Vector3 node;
        public float yaw, foundation;
        public int tier;
        /// <summary><see cref="JunctionRule"/> value.</summary>
        public int rule;
        public bool water;
        /// <summary>Content of the holding loop indexed by <see cref="MaterialId"/>.</summary>
        public long[] loop;
        /// <summary>Ids of the chains that leave it, in the order of the rule.</summary>
        public int[] outlets;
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
        /// <summary>Highest licensed beam tier (0 = Mk I … 2 = Mk III); missing in older saves = 0.</summary>
        public int license;
        /// <summary>Version 27: id the next new chain gets; 0 in older saves.</summary>
        public int nextLine;
        /// <summary>Version 27: junction masts; null or empty in older saves.</summary>
        public BeamJunctionSnapshot[] junctions;
        /// <summary>Version 27: id the next junction gets.</summary>
        public int nextJunction;

        /// <summary>
        /// Numbers the chains of a state from before version 27 in their order. States that carry ids stay as they are.
        /// </summary>
        public void AssignIds()
        {
            if (lines == null || nextLine > 0) return;
            nextLine = 1;
            foreach (var line in lines) if (line != null) line.id = nextLine++;
        }
    }

    /// <summary>
    /// A target a chain can end at besides the elevator ports (buffer store, sorter). It registers itself with
    /// <see cref="BeamNetwork.RegisterEndpoint"/> and must unregister before it is destroyed. The id is stable (save data).
    /// </summary>
    public interface IBeamEndpoint
    {
        /// <summary>Stable id &gt; 0, unique among endpoints.</summary>
        int EndpointId { get; }
        /// <summary>World position of the beam inlet (what the last mast must reach).</summary>
        Vector3 InletPosition { get; }
        IBeamSink Sink { get; }
        /// <summary>False while the endpoint cannot take anything (no support, not coupled, being moved).</summary>
        bool Available { get; }
        /// <summary>Materials the endpoint takes; the chain's hopper takes exactly these.</summary>
        bool Takes(MaterialId material);
        /// <summary>
        /// Volume of a material the endpoint can take right now, including its own waiting room. The hopper lets no more of
        /// it into the chain, so a material without room never stands in the way of the others (long.MaxValue = no limit).
        /// </summary>
        long Room(MaterialId material);
        /// <summary>The endpoint separates mixtures (sorter): a chain in reach prefers it to a nearer port of one material.</summary>
        bool Sorts { get; }
        /// <summary>How many chains may deliver into it at once (merger 4, every other 1).</summary>
        int MaxInputs { get; }
        /// <summary>Takes water lines only (ball tank, #239); every other endpoint takes solid lines only.</summary>
        bool Water => false;
        /// <summary><see cref="Room"/> already leaves out what the chains carry towards the endpoint (junction mast).</summary>
        bool CountsUnderway => false;
    }

    /// <summary>
    /// A store that feeds chain hoppers (buffer store, pump, ball tank, robot box …). It registers itself with
    /// <see cref="BeamNetwork.RegisterSource"/> and must unregister before it is destroyed. Since version 24 the network
    /// hands material only into the chains that link this source explicitly (<see cref="BeamLinkRef"/> = device, id,
    /// outlet), while the chain's first node is within <see cref="SupplyRange"/> of <see cref="OutletPosition"/>, and
    /// never into a chain whose endpoint is the source itself (same building id).
    /// </summary>
    public interface IBeamSource
    {
        /// <summary>Stable id &gt; 0 within its <see cref="Device"/>; for buildings equal to the endpoint id of the same building.</summary>
        int SourceId { get; }
        /// <summary>Kind of device (buildings and robot boxes have separate id ranges).</summary>
        BeamDevice Device { get; }
        /// <summary>Outlet number (0 for single-outlet devices).</summary>
        int Outlet { get; }
        /// <summary>World position of the outlet (hoppers within <see cref="SupplyRange"/> of it are fed).</summary>
        Vector3 OutletPosition { get; }
        float SupplyRange { get; }
        /// <summary>False while the source cannot hand out anything (no support, being moved).</summary>
        bool Available { get; }
        /// <summary>Whether the source holds any of a material.</summary>
        bool Holds(MaterialId material);
        /// <summary>Moves up to <paramref name="limit"/> of one material into a chain hopper (what fits); returns the moved volume.</summary>
        long Supply(HarvestInventory hopper, MaterialId material, long limit);
        /// <summary>Feeds water lines only (pumps, ball tank, #239); every other source feeds solid lines only.</summary>
        bool Water => false;
        /// <summary>Stands still (paused, being moved, no support), as opposed to merely being empty.</summary>
        bool Stopped => false;
        /// <summary>Like <see cref="Holds"/> but only for display: never counts as a chain asking for material.</summary>
        bool Contains(MaterialId material) => Holds(material);
    }

    /// <summary>Connections between buildings without a chain (courier routes), for the loop check of the links.</summary>
    public interface IBeamRoutes
    {
        int RouteCount { get; }
        /// <summary>Building ids of a route; 0/0 for an entry that is no route.</summary>
        void Route(int index, out int from, out int to);
    }

    /// <summary>Feeds packets arriving at a port into the container of that port's material (and nothing else).</summary>
    public sealed class PortSink : IBeamSink
    {
        private readonly EarthFreight freight;
        public MaterialId Material;
        public PortSink(EarthFreight freight) => this.freight = freight;

        public bool Takes(MaterialId material) => material == Material && freight.Program.Contains(material);

        /// <summary>Takes as much of the offered volume as the container holds (also fractions of a cubic metre).</summary>
        public long Accept(HarvestInventory source, MaterialId material, long volume) =>
            Takes(material) ? freight.Load(source, material, volume) : 0;
    }

    /// <summary>
    /// What may enter a chain that ends at an endpoint (pure, EditMode-tested): only materials the endpoint takes, and of
    /// each no more than it has room for beyond what is already under way.
    /// </summary>
    public static class BeamIntake
    {
        /// <summary>How much more of a material the chain may take in (long.MaxValue = no limit); never negative.</summary>
        public static long Room(BeamChain chain, IBeamEndpoint endpoint, MaterialId material)
        {
            if (endpoint == null || !endpoint.Takes(material)) return 0;
            long room = endpoint.Room(material);
            return room == long.MaxValue || endpoint.CountsUnderway ? room : Math.Max(0, room - chain.Hopper.AmountOf(material) - chain.Lane.AmountOf(material));
        }

        /// <summary>Moves what may enter from a source into the hopper; returns the moved volume. No allocation.</summary>
        public static long Fill(HarvestInventory source, BeamChain chain, IBeamEndpoint endpoint)
        {
            if (source == null || endpoint == null) return 0;
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (source.AmountOf(material) == 0) continue;
                long room = Room(chain, endpoint, material);
                if (room > 0) moved += source.TransferTo(chain.Hopper, material, room);
            }
            return moved;
        }
    }

    /// <summary>One tractor-beam chain: a hopper, a row of masts and the port or endpoint it is connected to.</summary>
    public sealed class BeamLine
    {
        internal readonly List<Vector3> Nodes = new List<Vector3>();
        internal readonly List<float> Yaws = new List<float>(), Foundations = new List<float>(), FallSpeeds = new List<float>();
        internal readonly PortSink Sink;
        internal IBeamEndpoint Endpoint;
        /// <summary>Junction mast the chain starts at (its node 0), null when it starts at its own hopper.</summary>
        internal BeamJunction From;
        internal int BuiltLayout = -1;
        internal bool GeometryDirty, LinksDirty = true;
        internal int CheckedTerrain = -1;
        internal Transform Root, LinkBeam;
        internal readonly List<Transform> NodeRoots = new List<Transform>(), Beams = new List<Transform>(),
            Rings = new List<Transform>(), Cores = new List<Transform>();
        /// <summary>Moving parts of every device of the chain (<see cref="BeamDeviceMotions"/>), only stepped near the viewer.</summary>
        internal readonly List<PartMotion> Motions = new List<PartMotion>();
        // Per beam: its renderer and the look it shows now (-1 = not set yet), so a frame without a change only moves it.
        internal readonly List<Renderer> BeamRenderers = new List<Renderer>();
        internal readonly List<int> BeamShown = new List<int>();
        /// <summary>Last material handed to the target, and until when its stream into the target is shown (#247).</summary>
        internal MaterialId HandedOver;
        internal float StreamUntil;
        internal Renderer Status;
        /// <summary>Lower levels of detail of the status lamp (tinted with it), empty for the primitive.</summary>
        internal Renderer[] StatusLods = Array.Empty<Renderer>();
        internal TextMeshPro Label;
        internal int LabelPort = -2, LabelLanguage = -1;
        /// <summary>Explicit sources of the chain (version 24, <see cref="BeamLinks"/>).</summary>
        internal readonly List<BeamLinkRef> Feeders = new List<BeamLinkRef>(2);
        /// <summary>Loaded from a save before version 24: the sources in reach are linked once (<see cref="BeamNetwork.AdoptLegacyFeeders"/>).</summary>
        internal bool LegacyFeeders;
        /// <summary>One thin beam per feeder from the source outlet to the hopper (visual only).</summary>
        internal readonly List<Transform> FeedBeams = new List<Transform>(2);
        internal readonly List<Renderer> FeedRenderers = new List<Renderer>(2);
        /// <summary>State of every link, refreshed with the supply step (<see cref="BeamNetwork.FeedState"/>), and the one shown (-1 = none yet).</summary>
        internal readonly List<BeamLinkState> FeedStates = new List<BeamLinkState>(2);
        internal readonly List<int> FeedShown = new List<int>(2);
        /// <summary>Supply step in which the chain last received something (<see cref="BeamLinks.ServeOrder"/>).</summary>
        internal long Served;

        /// <summary>The sources this chain draws from.</summary>
        public IReadOnlyList<BeamLinkRef> FeederList => Feeders;
        /// <summary>
        /// Water line (#239): starts at a suction mast instead of a hopper, carries only water, links only water sources and
        /// delivers only into the elevator's water connection or a ball tank. Fixed when the chain is started.
        /// </summary>
        public bool Water { get => Chain.Water; internal set => Chain.Water = value; }
        /// <summary>The chain draws from this source.</summary>
        public bool Feeds(BeamLinkRef link) => Feeders.Contains(link);

        public BeamChain Chain { get; }
        /// <summary>Stable id of the chain (&gt; 0, never reused); saves and guest requests name it.</summary>
        public int Id { get; internal set; }
        /// <summary>Name the player gave the route (at most <see cref="BeamNetwork.MaxName"/> characters), empty = none.</summary>
        public string Name { get; internal set; } = string.Empty;
        /// <summary>Port (= container plot index) this chain feeds; 0 = not connected yet.</summary>
        public int Port { get; internal set; }
        /// <summary>Endpoint id this chain feeds instead of a port; 0 = none.</summary>
        public int EndpointId { get; internal set; }
        /// <summary>The chain has a target (port or endpoint), connected or not.</summary>
        public bool HasTarget => Port > 0 || EndpointId > 0;
        /// <summary>Junction mast the chain ends at (its last node), or null.</summary>
        public BeamJunction Into => Endpoint as BeamJunction;
        /// <summary>The chain starts at a junction mast: it has no hopper of its own.</summary>
        public bool Branch => From != null;
        /// <summary>Masts that belong to this chain alone (without the junction it ends at).</summary>
        public int OwnMasts => MastCount - (Into != null ? 1 : 0);
        /// <summary>The junction mast that is node <paramref name="node"/> of this chain, or null.</summary>
        public BeamJunction JunctionAt(int node) => node == 0 ? From : node == Nodes.Count - 1 ? Into : null;
        public int MastCount => Math.Max(0, Nodes.Count - 1);
        /// <summary>Hopper plus masts.</summary>
        public int NodeCount => Nodes.Count;
        public int LayoutRevision { get; internal set; }
        /// <summary>Tier of a node (0 = hopper, k = mast k); 0 = Mk I.</summary>
        public int Tier(int node) => Chain.NodeTier(node);
        /// <summary>Planet-local foot of a node.</summary>
        public Vector3 NodeLocal(int node) => Nodes[node];

        internal BeamLine(BeamSettings settings, EarthFreight freight)
        {
            Chain = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
            Sink = new PortSink(freight);
        }
    }

    /// <summary>
    /// The tractor-beam network (ENTSCHEIDUNGEN.md #72-#74): several chains, each from its own hopper over masts to one
    /// beam port of the elevator or to an endpoint (buffer store, sorter). Every container plot of the platform has a
    /// port; a chain connects when its last mast is within port range, and from then on its hopper only takes what the
    /// target takes (port: its material, filter shown at the hopper) – nothing is lost or booked twice. Every node has a
    /// tier (Mk I-III, <see cref="BeamTiers"/>): reach and amount per step of what it sends. A segment out of its sender's
    /// reach is interrupted (packets freeze) and resumes by itself once it fits again. The host simulates; a guest only
    /// shows the replicated state. The public "active" members describe the chain under construction.
    /// </summary>
    [DefaultExecutionOrder(LogisticsClock.NetworkOrder)]
    public sealed partial class BeamNetwork : MonoBehaviour, IBeamLinkGraph
    {
        /// <summary>Chains beyond one per port that endpoints may add (save validation bound).</summary>
        public const int MaxEndpointChains = 64;
        public const float OrbHeight = 3.2f;
        /// <summary>Beam core of a hopper above its foot (sources are judged against it).</summary>
        public const float HopperHeight = 1.25f;
        /// <summary>Tolerance on the reach of a standing segment (metres), so rounding does not flicker a link.</summary>
        private const float LinkSlack = .01f;
        private static readonly Color WaterBlue = new Color(.2f, .62f, .98f);
        private static readonly Color Violet = new Color(.62f, .38f, .95f), MastColor = new Color(.22f, .32f, .36f),
            Mint = new Color(.38f, .84f, .68f), Amber = new Color(1f, .72f, .2f), Dim = new Color(.25f, .3f, .36f);
        private static readonly int TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_Glow");
        private readonly List<BeamLine> lines = new List<BeamLine>();
        private readonly List<Vector2> supportPoints = new List<Vector2>(), hopperPoints = new List<Vector2>();
        private readonly List<IBeamEndpoint> endpoints = new List<IBeamEndpoint>();
        private readonly List<IBeamSource> sources = new List<IBeamSource>();
        /// <summary>Seconds between two hand-overs from sources (buffer stores) into nearby hoppers.</summary>
        public const float SupplyInterval = .25f;
        private float nextSupply;
        private long supplyStep;
        private readonly List<long> served = new List<long>();
        private readonly List<int> serveOrder = new List<int>();
        /// <summary>Courier routes of the buildings (set by the registry; null = none).</summary>
        public IBeamRoutes Routes { get; set; }
        /// <summary>
        /// Links that changed without the player asking for it (key, argument): a target was demolished, a connection was
        /// proposed or dropped. Host and solo.
        /// </summary>
        public event Action<string, string> Notice;
        private int active = -1, nextLine = 1;
        private int buildTier;
        private MaterialPropertyBlock tint;
        private VoxelPlanet planet;
        private EarthElevator elevator;
        private PlanetPlacement placement;
        private Func<PlacementResult, PlacementResult> chainRule, nodeRule;
        // Context of nodeRule (move or insert a node), set only during one placement evaluation.
        private BeamLine ruleLine;
        private int ruleIndex;
        private bool ruleInsert;
        private Material finish;
        private ModelLibrary models;
        private readonly Dictionary<int, TextMeshPro> portLabels = new Dictionary<int, TextMeshPro>();
        private int portLabelLanguage = -1, portMask = -1;
        // Seconds each port light still shows flow, by port index; grows with the ports of the lift model.
        private float[] portFlow = Array.Empty<float>();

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
                foreach (var line in lines) count += line.OwnMasts;
                return count + junctions.Count;
            }
        }
        /// <summary>Hovering nodes (Mk IV hoppers and masts) over all chains (build panel count of the hover node card).</summary>
        public int HoveringNodes
        {
            get
            {
                int count = 0;
                foreach (var line in lines)
                    for (int i = 0; i < line.Nodes.Count; i++)
                        if (line.JunctionAt(i) == null && BeamTiers.Hovers(line.Tier(i))) count++;
                foreach (var junction in junctions) if (BeamTiers.Hovers(junction.Logic.Tier)) count++;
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

        // ------------------------------------------------------------------ tiers and licence
        /// <summary>Highest licensed tier (0 = Mk I … 2 = Mk III). Saved; bought with <see cref="TryBuyLicense"/>.</summary>
        public int License { get; private set; }
        /// <summary>Tier new hoppers and masts are built with (at most the licence; default the highest licensed tier).</summary>
        public int BuildTier
        {
            get => Math.Min(buildTier, License);
            set => buildTier = Mathf.Clamp(value, 0, License);
        }
        /// <summary>Port reach of the best licensed tier (display). Every check uses the tier of the sending mast.</summary>
        public float PortRange => PortRangeOf(License);
        /// <summary>
        /// A chain started now is a water line (#239): the build mode sets it from the chosen card ("waterbeam" or "hopper");
        /// masts always extend the open chain in its own medium.
        /// </summary>
        public bool BuildWater { get; set; }
        /// <summary>Throughput of the best licensed tier in m³ per minute (display, Mk I = 120).</summary>
        public float LumpsPerMinute => BeamTiers.CubicMetresPerMinute(License, Settings.StepSeconds);
        public float RangeOf(int tier) => BeamTiers.Range(Settings, tier);
        public float PortRangeOf(int tier) => BeamTiers.PortRange(Settings, tier);
        public int MastPriceOf(int tier) => BeamTiers.MastPrice(Settings, tier);
        public int HopperPriceOf(int tier) => BeamTiers.HopperPrice(Settings, tier);
        /// <summary>Reach of the next mast from the active chain's last node (that node's tier), else of the build tier.</summary>
        public float NextRange => Active != null ? RangeOf(Active.Tier(Active.Nodes.Count - 1)) : RangeOf(BuildTier);
        /// <summary>Price of the next licence tier, 0 when Mk III is licensed.</summary>
        public int NextLicensePrice => License >= BeamTiers.Highest ? 0 : BeamTiers.LicensePrice(License + 1);
        /// <summary>Contracts needed for the next licence tier, 0 when Mk III is licensed.</summary>
        public int NextLicenseContracts => License >= BeamTiers.Highest ? 0 : BeamTiers.LicenseContracts(License + 1);

        public void Initialize(VoxelPlanet planet, EarthElevator elevator, BeamSettings settings, PlanetPlacement placement,
            ModelLibrary models = null)
        {
            this.models = models;
            this.planet = planet;
            this.elevator = elevator;
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            chainRule = ChainRule;
            nodeRule = NodeRule;
            // SamplePoints already probes every footprint's centre exactly once (appended for the small corner-only grids).
            placement.Catalog.Footprint(PlaceableKind.TractorMast).SamplePoints(supportPoints);
            placement.Catalog.Footprint(PlaceableKind.BeamHopper).SamplePoints(hopperPoints);
            Settings = settings ? settings : throw new MissingReferenceException("Traktorstrahl-Einstellungen fehlen.");
            emptyChain = new BeamChain(settings.HopperCubicMetres, settings.SlotsPerSegment, settings.StepSeconds);
            finish = FieldProps.Finish();
            beamFinish = new Material(Resources.Load<Shader>("TractorBeam")) { name = "Traktorstrahl (Laufzeit)" };
            cargo = new BeamCargoRenderer(models, planet.transform.position, planet.Earth != null ? planet.Earth.Radius : 200);
            tint = new MaterialPropertyBlock();
        }

        public bool Unlocked => elevator.Freight.CompletedContracts >= Settings.UnlockAfterContracts;
        public int NextPrice => HasHopper ? MastPriceOf(BuildTier) : HopperPriceOf(BuildTier);

        /// <summary>
        /// Buys the next licence tier (Mk II after 4, Mk III after 9 contracts; once each). The reason is localized.
        /// </summary>
        public bool TryBuyLicense(EarthFreight wallet, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            int owned = License;
            if (!BeamTiers.TryBuyLicense(wallet, ref owned, out string problem, out object argument))
            {
                reason = UI.Localization.Format(problem, argument);
                return false;
            }
            License = owned;
            // Hopper and mast build the best standing tier; Mk IV hovers and is built with its own card (#197).
            buildTier = Math.Min(License, BeamTiers.MkIII);
            LayoutRevision++;
            reason = null;
            return true;
        }

        /// <summary>Price to raise a standing node to <paramref name="tier"/> (-1 = next tier), or -1 when impossible.</summary>
        public int UpgradePrice(BeamLine line, int node, int tier = -1)
        {
            if (line == null || node < 0 || node >= line.Nodes.Count) return -1;
            int current = line.Tier(node);
            int target = tier < 0 ? current + 1 : tier;
            if (target <= current || target > BeamTiers.Highest) return -1;
            return NodeFactor(line, node) * BeamTiers.UpgradePrice(Settings, node == 0 && !line.Branch, current, target);
        }

        /// <summary>
        /// Raises a standing hopper or mast to <paramref name="tier"/> (-1 = next tier, at most the licence). Price = the
        /// difference of the two tier prices. Packets stay in their slots; the segment takes more from then on.
        /// </summary>
        public bool TryUpgradeNode(BeamLine line, int node, EarthFreight wallet, out string reason, int tier = -1)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if (line == null || !lines.Contains(line) || node < 0 || node >= line.Nodes.Count)
            {
                reason = UI.Localization.Text("place.blocked");
                return false;
            }
            int current = line.Tier(node);
            int target = tier < 0 ? current + 1 : tier;
            if (target <= current || target > BeamTiers.Highest) { reason = UI.Localization.Text("bank.maxed"); return false; }
            if (target > License) { reason = UI.Localization.Format("beam.licenseNeeded", BeamTiers.Numeral(target)); return false; }
            int price = UpgradePrice(line, node, target);
            if (!wallet.Spend(price)) { reason = UI.Localization.Format("place.credits", price); return false; }
            if (!SetNodeTier(line, node, target))
            {
                wallet.Refund(price);
                reason = UI.Localization.Text("place.blocked");
                return false;
            }
            line.LinksDirty = true;
            line.LayoutRevision++;
            LayoutRevision++;
            reason = null;
            return true;
        }

        private Vector3 Up(Vector3 world) => Planets.RadialGravity.Up(world, planet.transform.position);

        private Vector3 Foot(BeamLine line, int node) => planet.transform.TransformPoint(line.Nodes[node]);

        /// <summary>World position of a node's beam emitter on the active chain.</summary>
        public Vector3 Orb(int node) => Orb(Active, node);

        public Vector3 Orb(BeamLine line, int node)
        {
            Vector3 foot = planet.transform.TransformPoint(line.Nodes[node]);
            return foot + Up(foot) * (node == 0 && !line.Branch ? HopperHeight : OrbHeight);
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

        /// <summary>Port reach of a mast built now (build tier).</summary>
        public bool ReachesPort(Vector3 foot, int port) => ReachesPort(foot, port, BuildTier);

        /// <summary>Port reach of a mast of <paramref name="tier"/>.</summary>
        public bool ReachesPort(Vector3 foot, int port, int tier) =>
            port > 0 && Vector3.Distance(MastEmitter(foot), PortPoint(port)) <= PortRangeOf(tier);

        /// <summary>Kept for the HUD and older callers: reaches any usable port.</summary>
        public bool ReachesIntake(Vector3 foot) => BestPort(foot, Active, 0, out _, out _) > 0;

        /// <summary>The chain with this id, or null (removed meanwhile).</summary>
        public BeamLine FindLine(int id)
        {
            if (id > 0) foreach (var line in lines) if (line.Id == id) return line;
            return null;
        }

        /// <summary>The chain that feeds a port, or null.</summary>
        public BeamLine LineAt(int port)
        {
            foreach (var line in lines) if (line.Port == port && port > 0) return line;
            return null;
        }

        /// <summary>The chain's last mast reaches its port or available endpoint with its own tier.</summary>
        public bool IsConnected(BeamLine line)
        {
            if (line == null || line.MastCount == 0) return false;
            Vector3 last = planet.transform.TransformPoint(line.Nodes[line.Nodes.Count - 1]);
            int tier = line.Tier(line.MastCount);
            if (line.Port > 0) return ReachesPort(last, line.Port, tier);
            // The junction mast is the chain's own last node.
            if (line.Into != null) return true;
            var endpoint = line.Endpoint;
            return line.EndpointId > 0 && endpoint != null && endpoint.Available &&
                Vector3.Distance(MastEmitter(last), endpoint.InletPosition) <= PortRangeOf(tier);
        }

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
            if (line != null && line.Water != (material == MaterialId.Water)) return "link.medium";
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

        /// <summary>Port a mast built now (build tier) would connect to; see the overload with a tier.</summary>
        public int BestPort(Vector3 foot, BeamLine line, int aimed, out string problem, out float distance) =>
            BestPort(foot, line, aimed, out problem, out distance, BuildTier);

        /// <summary>
        /// Port a mast of <paramref name="tier"/> at <paramref name="foot"/> would connect to: the aimed port if given and
        /// usable, else the nearest usable port in range. <paramref name="problem"/> names why the nearest port in range
        /// is not usable.
        /// </summary>
        public int BestPort(Vector3 foot, BeamLine line, int aimed, out string problem, out float distance, int tier)
        {
            problem = null;
            distance = float.MaxValue;
            Vector3 emitter = MastEmitter(foot);
            float range = PortRangeOf(tier);
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int port = 1; port <= PortCount; port++)
            {
                float d = Vector3.Distance(emitter, PortPoint(port));
                if (d < distance && PortMaterial(port) != MaterialId.None && elevator.Freight.Unlocks.IsUnlocked(PortMaterial(port)))
                    distance = d;
                if (d > range) continue;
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

        // ------------------------------------------------------------------ endpoints
        public IReadOnlyList<IBeamEndpoint> Endpoints => endpoints;

        /// <summary>
        /// Adds a target besides the ports. Chains that already name its id (loaded before it registered) bind to it now.
        /// </summary>
        public void RegisterEndpoint(IBeamEndpoint endpoint)
        {
            if (endpoint == null) throw new ArgumentNullException(nameof(endpoint));
            if (endpoint.EndpointId <= 0) throw new ArgumentOutOfRangeException(nameof(endpoint), "Endpunkt-Kennung muss positiv sein.");
            foreach (var known in endpoints)
            {
                if (ReferenceEquals(known, endpoint)) return;
                if (known.EndpointId == endpoint.EndpointId) throw new InvalidOperationException("Endpunkt-Kennung doppelt.");
            }
            endpoints.Add(endpoint);
            foreach (var line in lines)
            {
                if (line.EndpointId != endpoint.EndpointId) continue;
                line.Endpoint = endpoint;
                line.LinksDirty = true;
                line.LayoutRevision++;
            }
            LayoutRevision++;
        }

        /// <summary>Removes an endpoint; its chains keep the id (reserved) and show as interrupted until it returns.</summary>
        public bool UnregisterEndpoint(IBeamEndpoint endpoint)
        {
            if (endpoint == null || !endpoints.Remove(endpoint)) return false;
            foreach (var line in lines)
            {
                if (!ReferenceEquals(line.Endpoint, endpoint)) continue;
                line.Endpoint = null;
                line.LinksDirty = true;
                line.LayoutRevision++;
            }
            LayoutRevision++;
            return true;
        }

        /// <summary>
        /// The building behind an endpoint is gone for good (demolished): its chains lose their target, keep what they carry
        /// and say so, instead of waiting for an id that never returns. Host and solo. Returns the number of chains.
        /// </summary>
        public int ForgetEndpoint(int id)
        {
            if (Replica || id <= 0) return 0;
            int released = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.EndpointId != id) continue;
                Release(line);
                line.Sink.Material = MaterialId.None;
                line.LinksDirty = true;
                line.LayoutRevision++;
                released++;
                Notice?.Invoke("link.targetGone", (i + 1).ToString());
            }
            if (released > 0) LayoutRevision++;
            return released;
        }

        // ------------------------------------------------------------------ sources (buffer stores feeding hoppers)
        public IReadOnlyList<IBeamSource> Sources => sources;

        /// <summary>Adds a store that feeds nearby hoppers (host simulates; registering on a guest is harmless).</summary>
        public void RegisterSource(IBeamSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source.SourceId <= 0) throw new ArgumentOutOfRangeException(nameof(source), "Quellen-Kennung muss positiv sein.");
            if (!LinkOf(source).Valid) throw new ArgumentOutOfRangeException(nameof(source), "Ungültiger Quellenauslass.");
            foreach (var known in sources)
            {
                if (ReferenceEquals(known, source)) return;
                if (known.SourceId == source.SourceId && known.Device == source.Device && known.Outlet == source.Outlet)
                    throw new InvalidOperationException("Quellen-Kennung doppelt.");
            }
            sources.Add(source);
            // Feed beams of chains that name this source appear now.
            foreach (var line in lines)
                if (line.Feeders.Contains(LinkOf(source))) line.LayoutRevision++;
        }

        /// <summary>Removes a source; chains keep the link (reserved) and show it as interrupted until it returns.</summary>
        public bool UnregisterSource(IBeamSource source)
        {
            if (source == null || !sources.Remove(source)) return false;
            foreach (var line in lines)
                if (line.Feeders.Contains(LinkOf(source))) line.LayoutRevision++;
            return true;
        }

        /// <summary>
        /// Removes every link to a device that is gone for good (building demolished, robot removed). Host and solo.
        /// Returns the number of links removed.
        /// </summary>
        public int ForgetSource(BeamDevice device, int id)
        {
            if (Replica) return 0;
            int removed = 0;
            foreach (var line in lines)
            {
                for (int f = line.Feeders.Count - 1; f >= 0; f--)
                {
                    if (line.Feeders[f].device != (int)device || line.Feeders[f].id != id) continue;
                    line.Feeders.RemoveAt(f);
                    removed++;
                    line.LayoutRevision++;
                }
            }
            if (removed > 0) LayoutRevision++;
            return removed;
        }

        /// <summary>
        /// Hands material of the linked sources of every chain into its hopper (what its target takes and has room for).
        /// A source out of reach of the hopper, unavailable or the chain's own endpoint gives nothing; the link stays.
        /// Material moves as whole bookings per material. No allocation.
        /// </summary>
        private void SupplyFromSources()
        {
            // Chains that share a source take turns: the one that waited longest is served first.
            supplyStep++;
            served.Clear();
            for (int l = 0; l < lines.Count; l++) served.Add(lines[l].Served);
            BeamLinks.ServeOrder(served, serveOrder);
            for (int o = 0; o < serveOrder.Count; o++)
            {
                var line = lines[serveOrder[o]];
                if (line.Nodes.Count == 0 || !line.HasTarget || line.Feeders.Count == 0) continue;
                var hopper = line.Chain.Hopper;
                if (hopper.FreeForOre <= 0) continue;
                Vector3 orb = Orb(line, 0);
                for (int f = 0; f < line.Feeders.Count; f++)
                {
                    var source = FindSource(line.Feeders[f]);
                    if (source == null || !source.Available || IsOwnTarget(line, line.Feeders[f])) continue;
                    if (Vector3.Distance(orb, source.OutletPosition) > source.SupplyRange) continue;
                    for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                    {
                        var material = (MaterialId)m;
                        // The source is asked only for what the chain can take now (a sorter outlet counts this as live).
                        if (!Takes(line, material)) continue;
                        long room = line.Port > 0 ? long.MaxValue : BeamIntake.Room(line.Chain, line.Endpoint, material);
                        if (room > 0 && source.Holds(material) && source.Supply(hopper, material, room) > 0) line.Served = supplyStep;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ explicit links (version 24, #233)
        /// <summary>
        /// Whether a chain linked to <paramref name="link"/> draws <paramref name="material"/> from it: the chain has a target
        /// that takes the material and its hopper stands within the source's reach. Unlike <see cref="FeedActive"/> it does
        /// not ask whether the source holds anything right now (robot status). No allocation.
        /// </summary>
        public bool Draws(in BeamLinkRef link, MaterialId material)
        {
            var source = FindSource(link);
            if (source == null) return false;
            for (int l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                if (line.Nodes.Count == 0 || !line.HasTarget || IsOwnTarget(line, link) || !line.Feeders.Contains(link)) continue;
                if (FeedDistance(line, source) <= source.SupplyRange && Takes(line, material)) return true;
            }
            return false;
        }

        /// <summary>Number of chains linked to a source (in reach or not).</summary>
        public int LinkCount(in BeamLinkRef link)
        {
            int count = 0;
            for (int l = 0; l < lines.Count; l++) if (lines[l].Feeders.Contains(link)) count++;
            return count;
        }

        /// <summary>The registered source behind a link, or null (removed, not loaded yet). No allocation.</summary>
        public IBeamSource FindSource(in BeamLinkRef link)
        {
            for (int s = 0; s < sources.Count; s++)
            {
                var source = sources[s];
                if (source.SourceId == link.id && (int)source.Device == link.device && source.Outlet == link.outlet) return source;
            }
            return null;
        }

        /// <summary>The link of a registered source.</summary>
        public static BeamLinkRef LinkOf(IBeamSource source) => new BeamLinkRef(source.Device, source.SourceId, source.Outlet);

        private static bool IsOwnTarget(BeamLine line, in BeamLinkRef link) => link.IsBuilding && link.id == line.EndpointId;

        /// <summary>
        /// A new target drops the sources it would loop back into (the target itself, or a source fed through the target):
        /// a hopper proposal may have linked the store the chain now delivers to.
        /// </summary>
        private void PruneFeeders(BeamLine line)
        {
            int index = lines.IndexOf(line);
            if (index < 0) return;
            int dropped = 0;
            for (int i = line.Feeders.Count - 1; i >= 0; i--)
            {
                var link = line.Feeders[i];
                if (!IsOwnTarget(line, link) && !BeamLinks.FeedMakesCircle(this, index, link)) continue;
                line.Feeders.RemoveAt(i);
                dropped++;
            }
            if (dropped > 0) Notice?.Invoke("link.pruned", (index + 1).ToString());
        }

        /// <summary>Distance from a source's outlet to the chain's first node (∞ for unknown sources).</summary>
        public float FeedDistance(BeamLine line, IBeamSource source) =>
            line == null || source == null || line.Nodes.Count == 0 ? float.PositiveInfinity : Vector3.Distance(Orb(line, 0), source.OutletPosition);

        /// <summary>
        /// What the link <paramref name="link"/> of a chain does right now (<see cref="BeamLinkState"/>): HUD, building window
        /// and beam look read it. No allocation, no side effect on a sorter's split.
        /// </summary>
        public BeamLinkState FeedState(BeamLine line, in BeamLinkRef link)
        {
            var source = FindSource(link);
            if (line == null || source == null) return BeamLinkState.Missing;
            bool holds = false, taken = false, room = false;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (!source.Contains(material)) continue;
                holds = true;
                if (!Takes(line, material)) continue;
                taken = true;
                if (line.Port > 0 || BeamIntake.Room(line.Chain, line.Endpoint, material) > 0) { room = true; break; }
            }
            // A full hopper in front of a running beam is a busy chain, not a blocked one.
            bool running = Replica ? line.Chain.LumpCount > 0 : line.Chain.CubicMetresPerMinute > 0;
            bool full = (!room || line.Chain.Hopper.FreeForOre <= 0) && !running;
            return BeamLinks.State(true, FeedDistance(line, source), source.SupplyRange, source.Stopped, IsConnected(line), holds, taken, full);
        }

        /// <summary>The source is linked to the chain, in reach and available: it delivers.</summary>
        public bool FeedActive(BeamLine line, in BeamLinkRef link)
        {
            var source = FindSource(link);
            return source != null && source.Available && !IsOwnTarget(line, link) && FeedDistance(line, source) <= source.SupplyRange;
        }

        /// <summary>Why <paramref name="link"/> may not be linked to <paramref name="line"/> (localization key), or null.</summary>
        public string FeedProblem(BeamLine line, in BeamLinkRef link)
        {
            int index = line != null ? lines.IndexOf(line) : -1;
            if (index < 0) return "link.noLine";
            if (line.Branch) return "beam.junctionNoFeed";
            var source = FindSource(link);
            return BeamLinks.FeedProblem(source != null, line.Feeders.Contains(link), line.Feeders.Count, IsOwnTarget(line, link),
                FeedDistance(line, source), source != null ? source.SupplyRange : 0, BeamLinks.FeedMakesCircle(this, index, link),
                source != null && source.Water != line.Water);
        }

        /// <summary>Links a source to a chain (host and solo; the guest asks with "link_feed"). The reason is a localization key.</summary>
        public bool TryLinkFeeder(BeamLine line, BeamLinkRef link, out string reason)
        {
            if (Replica) { reason = "place.hostOnly"; return false; }
            reason = FeedProblem(line, link);
            if (reason != null) return false;
            line.Feeders.Add(link);
            line.LegacyFeeders = false;
            line.LayoutRevision++;
            LayoutRevision++;
            return true;
        }

        /// <summary>Takes a source off a chain. False when it was not linked.</summary>
        public bool TryUnlinkFeeder(BeamLine line, BeamLinkRef link)
        {
            if (Replica || line == null || !line.Feeders.Remove(link)) return false;
            line.LegacyFeeders = false;
            line.LayoutRevision++;
            LayoutRevision++;
            return true;
        }

        /// <summary>
        /// Why the chain may not deliver to <paramref name="port"/> or endpoint <paramref name="endpointId"/> (exactly one
        /// &gt; 0), or null: the chain needs a mast, the target must take what it carries, be free and in reach of its last
        /// mast, and no circle may arise. <paramref name="argument"/> carries the distance and reach for "build.portDistance".
        /// </summary>
        public string TargetProblem(BeamLine line, int port, int endpointId, out object argument)
        {
            argument = null;
            int index = line != null ? lines.IndexOf(line) : -1;
            if (index < 0) return "link.noLine";
            if (line.MastCount == 0) return "build.portNeedsHopper";
            if ((port > 0) == (endpointId > 0) || BeamJunction.IsJunction(endpointId)) return "link.noTarget";
            if (line.Into != null) return "beam.junctionEnds";
            Vector3 emitter = MastEmitter(Foot(line, line.MastCount));
            float range = PortRangeOf(line.Tier(line.MastCount));
            float distance;
            if (port > 0)
            {
                if (port > PortCount) return "link.noTarget";
                string problem = PortProblem(line, port);
                if (problem != null) return problem;
                distance = Vector3.Distance(emitter, PortPoint(port));
            }
            else
            {
                var endpoint = FindEndpoint(endpointId);
                string problem = EndpointProblem(line, endpoint);
                if (problem != null) return problem;
                if (BeamLinks.TargetMakesCircle(this, index, endpointId)) return "link.circle";
                distance = Vector3.Distance(emitter, endpoint.InletPosition);
            }
            if (distance > range)
            {
                argument = new Vector2(distance, range);
                return "build.portDistance";
            }
            return null;
        }

        /// <summary>Gives a chain its target (host and solo; the guest asks with "link_target"). The reason is a localization key.</summary>
        public bool TrySetTarget(BeamLine line, int port, int endpointId, out string reason, out object argument)
        {
            argument = null;
            if (Replica) { reason = "place.hostOnly"; return false; }
            reason = TargetProblem(line, port, endpointId, out argument);
            if (reason != null) return false;
            Bind(line, port, port > 0 ? null : FindEndpoint(endpointId));
            return true;
        }

        /// <summary>
        /// Takes the target off a chain: its packets stop where they are and its hopper takes nothing new until it gets a
        /// target again (the material stays in the chain). False without a target.
        /// </summary>
        public bool TryClearTarget(BeamLine line)
        {
            if (Replica || line == null || !lines.Contains(line) || !line.HasTarget) return false;
            if (line.Into != null) return TryLeaveJunction(line);
            Release(line);
            line.Sink.Material = MaterialId.None;
            line.LinksDirty = true;
            line.LayoutRevision++;
            LayoutRevision++;
            return true;
        }

        /// <summary>
        /// Links every registered source whose outlet reaches the chain's first node (the proximity rule before version
        /// 24): used once for chains of older saves and as the default of a new hopper. Returns the number linked.
        /// </summary>
        /// <summary>True if the line already draws from another outlet of the same device (proposals take one outlet of a sorter).</summary>
        private static bool FeedsDevice(BeamLine line, BeamLinkRef link)
        {
            for (int f = 0; f < line.Feeders.Count; f++)
                if (line.Feeders[f].device == link.device && line.Feeders[f].id == link.id) return true;
            return false;
        }

        private int LinkSourcesInReach(BeamLine line)
        {
            if (line.Branch) return 0;
            int index = lines.IndexOf(line);
            int linked = 0;
            for (int s = 0; s < sources.Count && line.Feeders.Count < BeamLinks.MaxFeeders; s++)
            {
                var link = LinkOf(sources[s]);
                if (line.Feeders.Contains(link) || IsOwnTarget(line, link) || FeedsDevice(line, link)) continue;
                if (sources[s].Water != line.Water) continue;
                if (FeedDistance(line, sources[s]) > sources[s].SupplyRange || !NearestOutlet(line, sources[s]) ||
                    BeamLinks.FeedMakesCircle(this, index, link)) continue;
                line.Feeders.Add(link);
                linked++;
            }
            if (linked > 0) { line.LayoutRevision++; LayoutRevision++; }
            return linked;
        }

        /// <summary>No other outlet of the same device lies nearer to the chain's first node (a sorter proposes one outlet).</summary>
        private bool NearestOutlet(BeamLine line, IBeamSource source)
        {
            float distance = FeedDistance(line, source);
            for (int s = 0; s < sources.Count; s++)
            {
                var other = sources[s];
                if (ReferenceEquals(other, source) || other.Device != source.Device || other.SourceId != source.SourceId) continue;
                float d = FeedDistance(line, other);
                if (d < distance || (d == distance && other.Outlet < source.Outlet)) return false;
            }
            return true;
        }

        /// <summary>
        /// Sources a hopper standing at <paramref name="foot"/> would be linked to (build preview; the same reach and outlet
        /// choice as <see cref="LinkSourcesInReach"/>). Fills <paramref name="into"/> and returns the count.
        /// </summary>
        public int SourcesNear(Vector3 foot, bool water, List<IBeamSource> into)
        {
            into.Clear();
            Vector3 orb = foot + Up(foot) * HopperHeight;
            for (int s = 0; s < sources.Count; s++)
            {
                var source = sources[s];
                float d = Vector3.Distance(orb, source.OutletPosition);
                if (source.Water != water || d > source.SupplyRange) continue;
                int same = -1;
                for (int i = 0; i < into.Count; i++)
                    if (into[i].Device == source.Device && into[i].SourceId == source.SourceId) same = i;
                if (same >= 0)
                {
                    if (d < Vector3.Distance(orb, into[same].OutletPosition)) into[same] = source;
                }
                else if (into.Count < BeamLinks.MaxFeeders) into.Add(source);
            }
            return into.Count;
        }

        /// <summary>Sources the hopper built last was linked to (message of the build mode).</summary>
        public int LastProposal { get; private set; }

        /// <summary>
        /// A source that was just built links every hopper whose first node it reaches (a proposal like the hopper's own,
        /// #233; the link mode takes it off again). Host and solo. Returns the number of chains linked.
        /// </summary>
        public int LinkNewSource(IBeamSource source)
        {
            if (Replica || source == null || !sources.Contains(source)) return 0;
            var link = LinkOf(source);
            int linked = 0;
            for (int l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                if (line.Nodes.Count == 0 || line.Branch || line.LegacyFeeders || line.Feeders.Count >= BeamLinks.MaxFeeders || line.Feeders.Contains(link)) continue;
                if (source.Water != line.Water || IsOwnTarget(line, link) || FeedDistance(line, source) > source.SupplyRange ||
                    BeamLinks.FeedMakesCircle(this, l, link)) continue;
                line.Feeders.Add(link);
                line.LayoutRevision++;
                linked++;
            }
            if (linked > 0)
            {
                LayoutRevision++;
                Notice?.Invoke("link.proposed", linked.ToString());
            }
            return linked;
        }

        /// <summary>
        /// Chains of a save before version 24 fed from every source in reach: once the sources of the loaded world are
        /// registered (the scene calls this after its first sync), those become explicit links. Host and solo only.
        /// Returns the number of chains converted.
        /// </summary>
        public int AdoptLegacyFeeders()
        {
            if (Replica) return 0;
            int converted = 0;
            for (int l = 0; l < lines.Count; l++)
            {
                if (!lines[l].LegacyFeeders) continue;
                lines[l].LegacyFeeders = false;
                LinkSourcesInReach(lines[l]);
                converted++;
            }
            return converted;
        }

        /// <summary>Seconds after loading until chains of an older save adopt their sources in reach.</summary>
        public const float LegacyAdoptDelay = 1.5f;
        private float legacyAdoptAt;

        /// <summary>True while chains of an older save still wait for <see cref="AdoptLegacyFeeders"/>.</summary>
        public bool HasLegacyFeeders
        {
            get
            {
                for (int l = 0; l < lines.Count; l++) if (lines[l].LegacyFeeders) return true;
                return false;
            }
        }

        // IBeamLinkGraph (pure link rules read the network through it).
        int IBeamLinkGraph.LineCount => lines.Count;
        int IBeamLinkGraph.TargetBuilding(int line) => lines[line].Port > 0 ? 0 : lines[line].EndpointId;
        // A chain that starts at a junction is fed by it like by a building.
        int IBeamLinkGraph.FeederCount(int line) => lines[line].Feeders.Count + (lines[line].Branch ? 1 : 0);
        BeamLinkRef IBeamLinkGraph.Feeder(int line, int index) => index < lines[line].Feeders.Count
            ? lines[line].Feeders[index] : new BeamLinkRef(BeamDevice.Building, lines[line].From.EndpointId);
        int IBeamLinkGraph.RouteCount => Routes?.RouteCount ?? 0;
        void IBeamLinkGraph.Route(int index, out int from, out int to) => Routes.Route(index, out from, out to);

        /// <summary>Whether a courier route from one building to another closes a loop over the chains and other routes.</summary>
        public bool RouteMakesCircle(int sender, int receiver) => receiver > 0 && BeamLinks.Reaches(this, receiver, sender);

        /// <summary>The registered endpoint with this id, or null.</summary>
        public IBeamEndpoint FindEndpoint(int id)
        {
            if (id <= 0) return null;
            foreach (var endpoint in endpoints) if (endpoint.EndpointId == id) return endpoint;
            return null;
        }

        /// <summary>The chain that feeds an endpoint, or null.</summary>
        public BeamLine LineAtEndpoint(int id)
        {
            foreach (var line in lines) if (line.EndpointId == id && id > 0) return line;
            return null;
        }

        /// <summary>Chains other than <paramref name="except"/> that deliver into an endpoint.</summary>
        public int LinesAtEndpoint(int id, BeamLine except = null)
        {
            int count = 0;
            if (id > 0) foreach (var line in lines) if (line.EndpointId == id && line != except) count++;
            return count;
        }

        /// <summary>Why <paramref name="line"/> may not connect to <paramref name="endpoint"/> (localization key), or null.</summary>
        public string EndpointProblem(BeamLine line, IBeamEndpoint endpoint)
        {
            if (endpoint == null || !endpoint.Available) return "beam.endpointOffline";
            if (line != null && line.Water != endpoint.Water) return "link.medium";
            if (LinesAtEndpoint(endpoint.EndpointId, line) >= Math.Max(1, endpoint.MaxInputs))
                return endpoint.MaxInputs > 1 ? "link.inputsFull" : "build.portTaken";
            if (line != null && CarriesRefused(line, endpoint)) return "build.portMaterial";
            return null;
        }

        /// <summary>True when the chain holds a material the endpoint does not take.</summary>
        private static bool CarriesRefused(BeamLine line, IBeamEndpoint endpoint)
        {
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (line.Chain.Hopper.AmountOf((MaterialId)m) > 0 && !endpoint.Takes((MaterialId)m)) return true;
            for (int i = 0; i < line.Chain.SlotCount; i++)
                if (line.Chain.Slot(i) != MaterialId.None && !endpoint.Takes(line.Chain.Slot(i))) return true;
            return false;
        }

        /// <summary>
        /// Usable endpoint a mast of <paramref name="tier"/> at <paramref name="foot"/> reaches; 0 = none. A sorter comes
        /// first, then the nearest.
        /// </summary>
        public int BestEndpoint(Vector3 foot, BeamLine line, int tier, out float distance)
        {
            distance = float.MaxValue;
            int best = 0;
            bool sorts = false;
            Vector3 emitter = MastEmitter(foot);
            float range = PortRangeOf(tier);
            foreach (var endpoint in endpoints)
            {
                // Chains only join a junction when the player says so.
                if (endpoint is BeamJunction) continue;
                float d = Vector3.Distance(emitter, endpoint.InletPosition);
                // Never back into the only building the chain draws from (its own ball tank or store beside the first mast).
                if (d > range || (sorts && !endpoint.Sorts) || (sorts == endpoint.Sorts && d >= distance) ||
                    DrawsFromBuilding(line, endpoint.EndpointId) || EndpointProblem(line, endpoint) != null) continue;
                // A hopper lets go of a source it would loop back into (#234); a branch cannot let go of its junction.
                if (line != null && line.Branch && BeamLinks.TargetMakesCircle(this, lines.IndexOf(line), endpoint.EndpointId)) continue;
                distance = d;
                best = endpoint.EndpointId;
                sorts = endpoint.Sorts;
            }
            return best;
        }

        /// <summary>
        /// True when building <paramref name="id"/> is the only thing the chain draws from: a mast beside it must not
        /// turn the chain back into its own source. With other sources the target wins and that link is dropped (#234).
        /// </summary>
        private static bool DrawsFromBuilding(BeamLine line, int id)
        {
            if (line == null || line.Feeders.Count == 0) return false;
            for (int f = 0; f < line.Feeders.Count; f++)
                if (!line.Feeders[f].IsBuilding || line.Feeders[f].id != id) return false;
            return true;
        }

        /// <summary>
        /// What a mast of <paramref name="tier"/> at <paramref name="foot"/> would connect to (preview and building use the
        /// same call): the aimed port if it is usable, else a sorter in reach, else the nearest port or store. At most one
        /// of <paramref name="port"/> and <paramref name="endpoint"/> is set; <paramref name="problem"/> and
        /// <paramref name="portDistance"/> are those of <see cref="BestPort(Vector3, BeamLine, int, out string, out float, int)"/>.
        /// </summary>
        public bool BestTarget(Vector3 foot, BeamLine line, int aimedPort, int tier, out int port, out int endpoint, out string problem,
            out float portDistance)
        {
            port = BestPort(foot, line, aimedPort, out problem, out portDistance, tier);
            endpoint = 0;
            if (port > 0 && port == aimedPort) return true;
            int store = BestEndpoint(foot, line, tier, out float distance);
            if (store == 0) return port > 0;
            if (port > 0 && !FindEndpoint(store).Sorts && distance >= Vector3.Distance(MastEmitter(foot), PortPoint(port))) return true;
            endpoint = store;
            port = 0;
            return true;
        }

        /// <summary>
        /// Connects a chain whose last mast reaches the endpoint (e.g. the player aims at a sorter). The reason is
        /// localized.
        /// </summary>
        public bool TryConnectEndpoint(BeamLine line, int endpointId, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var endpoint = BeamJunction.IsJunction(endpointId) || line?.Into != null ? null : FindEndpoint(endpointId);
            if (line == null || line.MastCount == 0) { reason = UI.Localization.Text("build.portNeedsHopper"); return false; }
            string problem = EndpointProblem(line, endpoint);
            if (problem != null) { reason = UI.Localization.Text(problem); return false; }
            float distance = Vector3.Distance(MastEmitter(Foot(line, line.MastCount)), endpoint.InletPosition);
            float range = PortRangeOf(line.Tier(line.MastCount));
            if (distance > range) { reason = UI.Localization.Format("build.portDistance", distance, range); return false; }
            Bind(line, 0, endpoint);
            reason = null;
            return true;
        }

        /// <summary>Where the last mast hands over: the port ring, the endpoint inlet, else its own emitter.</summary>
        public Vector3 TargetPoint(BeamLine line)
        {
            if (line.Port > 0) return PortPoint(line.Port);
            if (line.Endpoint != null) return line.Endpoint.InletPosition;
            return Orb(line, line.Nodes.Count - 1);
        }

        /// <summary>Whether the chain's hopper takes a material (what its port or endpoint takes; nothing without a target).</summary>
        public bool Takes(BeamLine line, MaterialId material)
        {
            if (line == null || !HarvestInventory.IsResource(material)) return false;
            if (line.Water != (material == MaterialId.Water)) return false;
            if (line.Port > 0) return material == PortMaterial(line.Port);
            return line.EndpointId > 0 && line.Endpoint != null && line.Endpoint.Takes(material);
        }

        private IBeamSink SinkOf(BeamLine line) => line.Port > 0 ? line.Sink : line.Into != null ? line.Into.InletOf(line.Id) : line.Endpoint?.Sink;

        private void Bind(BeamLine line, int port, IBeamEndpoint endpoint)
        {
            line.Port = port;
            line.EndpointId = endpoint != null ? endpoint.EndpointId : 0;
            line.Endpoint = endpoint;
            line.Sink.Material = PortMaterial(port);
            line.LinksDirty = true;
            line.LayoutRevision++;
            LayoutRevision++;
            PruneFeeders(line);
            // Connected: the hopper takes the target's material from now on; the next build starts a new chain.
            if (Active == line) active = -1;
        }

        /// <summary>Connects a chain's last mast at <paramref name="foot"/> to its best target (<see cref="BestTarget"/>).</summary>
        private void Connect(BeamLine line, Vector3 foot, int aimedPort)
        {
            if (BestTarget(foot, line, aimedPort, line.Tier(line.MastCount), out int port, out int endpoint, out _, out _))
                Bind(line, port, FindEndpoint(endpoint));
        }

        // ------------------------------------------------------------------ building
        /// <summary>Chain rules on top of the ground check: unlock, mast count, range and spacing to the last node.</summary>
        private PlacementResult ChainRule(PlacementResult result)
        {
            if (!Unlocked) return result.Reject("place.locked");
            if (!HasHopper)
            {
                if (lines.Count >= Math.Max(1, PortCount) + endpoints.Count + junctions.Count * BeamJunction.MaxOutlets) return result.Reject("place.maxChains");
                return HeightRule(result, PlaceableKind.BeamHopper);
            }
            if (TotalMasts >= Settings.MaximumMasts) return result.Reject("place.maxMasts");
            float distance = Vector3.Distance(LastFoot, result.Pose.position);
            if (distance > NextRange) return result.Reject("place.tooFar", distance);
            if (distance < Settings.MinimumSpacing) return result.Reject("place.tooClose");
            return HeightRule(result, PlaceableKind.TractorMast);
        }

        /// <summary>
        /// Height limit (rule 7) of a new or moved hopper or mast: no corner of its footprint box up to its body height above
        /// the built tower's top (<see cref="EarthElevator.TopRadius"/>; 0 = unknown, no limit). Standing nodes are never
        /// re-checked (grandfathered).
        /// </summary>
        private PlacementResult HeightRule(PlacementResult result, PlaceableKind kind)
        {
            float top = elevator ? elevator.TopRadius : 0;
            if (!result.Valid || !(top > 0)) return result;
            var footprint = placement.Catalog.Footprint(kind);
            var frame = planet.transform;
            Vector3 centre = frame.InverseTransformPoint(result.Pose.position);
            Quaternion rotation = Quaternion.Inverse(frame.rotation) * result.Pose.rotation;
            Vector2 half = footprint.Size * .5f;
            string reason = Construction.ModuleRules.TooHigh(centre, rotation, new Vector3(-half.x, 0, -half.y),
                new Vector3(half.x, footprint.BodyHeight, half.y), top, out object over);
            return reason != null ? result.Reject(reason, over) : result;
        }

        /// <summary>
        /// Rules for moving node <see cref="ruleIndex"/> or inserting a mast before it: both neighbours must stay within
        /// the reach of their sending node and keep the minimum spacing.
        /// </summary>
        private PlacementResult NodeRule(PlacementResult result)
        {
            if (ruleJunction != null) return JunctionMoveRule(result);
            var line = ruleLine;
            if (line == null) return result;
            if (ruleInsert)
            {
                if (!Unlocked) return result.Reject("place.locked");
                if (TotalMasts >= Settings.MaximumMasts) return result.Reject("place.maxMasts");
            }
            Vector3 position = result.Pose.position;
            int previous = ruleIndex - 1;
            int next = ruleInsert ? ruleIndex : ruleIndex + 1;
            int ownTier = ruleInsert ? BuildTier : line.Tier(ruleIndex);
            if (previous >= 0)
            {
                float distance = Vector3.Distance(Foot(line, previous), position);
                if (distance > RangeOf(line.Tier(previous))) return result.Reject("place.tooFar", distance);
                if (distance < Settings.MinimumSpacing) return result.Reject("place.tooClose");
            }
            if (next < line.Nodes.Count)
            {
                float distance = Vector3.Distance(position, Foot(line, next));
                if (distance > RangeOf(ownTier)) return result.Reject("place.tooFar", distance);
                if (distance < Settings.MinimumSpacing) return result.Reject("place.tooClose");
            }
            return HeightRule(result, !ruleInsert && ruleIndex == 0 ? PlaceableKind.BeamHopper : PlaceableKind.TractorMast);
        }

        private PlacementResult EvaluateNode(in PlacementRequest request, BeamLine line, int index, bool insert, Transform ignored)
        {
            ruleLine = line;
            ruleIndex = index;
            ruleInsert = insert;
            // Decks of the construction kit count as ground for hoppers and masts (Placement.BuildGround).
            try { return placement.Evaluate(request, nodeRule, ignored, true, true); }
            finally { ruleLine = null; }
        }

        /// <summary>
        /// Evaluates the next hopper or mast at an aimed terrain point; preview and build use the same call.
        /// <paramref name="reach"/> 0 skips the reach test (host replays, tests).
        /// </summary>
        public PlacementResult Plan(Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0, bool inAir = false)
        {
            var request = placement.Request(NextKind, worldTarget, yaw, normal, viewer, reach);
            if (BeamTiers.Hovers(BuildTier))
            {
                // A hover node stands where it is aimed (anchor in the air or on the ground), checked by the hover rule.
                string problem = HoverPlacement(worldTarget, viewer, reach, ref request, out float height);
                if (problem != null) return PlacementResult.Invalid(problem, height);
                return placement.Evaluate(request, chainRule, null, true, true);
            }
            if (inAir)
            {
                if (!HasHopper) return PlacementResult.Invalid("place.noGround");
                var local = placement.ToLocal(worldTarget);
                if (local.magnitude >= planet.Data.Radius * 2 ||
                    planet.Data.IsSolid(Vector3Int.FloorToInt(local)) ||
                    (reach > 0 && Physics.Linecast(viewer, worldTarget, ~Planets.Placement.PhysicsLayers.SeeThrough, QueryTriggerInteraction.Ignore)))
                    return PlacementResult.Invalid("place.blocked");
                request.InAir = true;
            }
            return placement.Evaluate(request, chainRule, null, true, true);
        }

        /// <summary>
        /// Hover rule of a Mk IV node (#197) at <paramref name="worldTarget"/> (its anchor): not in rock, the emitter
        /// above it free, in sight, and at most <see cref="BeamTiers.HoverMaxHeight"/> above the ground below (terrain or
        /// a construction deck). Sets the request to "in the air"; the reach counts from the ground point below, so a
        /// node 12 m up is in reach where its ground is. Returns the problem key or null; <paramref name="height"/> is
        /// the anchor's height above the ground (−1 without ground in range). No allocation.
        /// </summary>
        private string HoverPlacement(Vector3 worldTarget, Vector3 viewer, float reach, ref PlacementRequest request, out float height)
        {
            height = HoverHeight(worldTarget);
            Vector3 up = Up(worldTarget);
            var local = placement.ToLocal(worldTarget + up * .3f);
            if (local.magnitude >= planet.Data.Radius * 2 || planet.Data.IsSolid(Vector3Int.FloorToInt(local)) ||
                planet.Data.IsSolid(Vector3Int.FloorToInt(placement.ToLocal(worldTarget + up * OrbHeight))))
                return "place.blocked";
            if (reach > 0 && Physics.Linecast(viewer, worldTarget, ~Planets.Placement.PhysicsLayers.SeeThrough, QueryTriggerInteraction.Ignore))
                return "place.blocked";
            string problem = BeamTiers.HoverProblem(height);
            if (problem != null) return problem;
            request.InAir = true;
            if (reach > 0) request.MaxReach = reach + height;
            return null;
        }

        /// <summary>Height of a point above the ground below it (terrain or decks), −1 if none within the hover range.</summary>
        public float HoverHeight(Vector3 world)
        {
            Vector3 up = Up(world);
            const float lift = .25f;
            return placement.BuildGround.Cast(world + up * lift, -up, BeamTiers.HoverMaxHeight + 2, out float distance, out _)
                ? Mathf.Max(0, distance - lift) : -1;
        }

        /// <summary>
        /// Aiming at a port: proposes a mast site on the free ground in front of it, in port range (build tier) and within
        /// chain range of the last node, nearest to the aim first (Weiterentwicklung von PlanIntakeMast, ENTSCHEIDUNGEN.md #73).
        /// </summary>
        public PlacementResult PlanPortMast(int port, Vector3 aim, Vector3 viewer, float reach, float yaw, out Vector3 target, out Vector3 normal)
        {
            target = PortPoint(port);
            normal = elevator.transform.up;
            if (!HasHopper) return PlacementResult.Invalid("build.portNeedsHopper");
            string problem = PortProblem(Active, port);
            if (problem != null) return PlacementResult.Invalid(problem);
            int tier = BuildTier;
            float portRange = PortRangeOf(tier);
            var dock = elevator.transform;
            Vector3 receiver = PortPoint(port);
            Vector3 outward = Vector3.ProjectOnPlane(receiver - dock.position, dock.up).normalized;
            Vector3 side = Vector3.Cross(dock.up, outward);
            var result = PlacementResult.Invalid("build.noPortSite");
            float best = float.MaxValue;
            Vector3 bestTarget = target, bestNormal = normal;
            PlacementResult bestResult = result;
            for (float along = 1.5f; along <= portRange; along += 1)
            for (float lateral = -3; lateral <= 3.01f; lateral += 1.5f)
            {
                Vector3 probe = receiver + outward * along + side * lateral;
                if (!placement.Surface(placement.ToLocal(probe), out var foot, out var groundNormal)) continue;
                if (!ReachesPort(foot, port, tier)) continue;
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

        /// <summary>
        /// Builds the next node at <see cref="BuildTier"/> if the placement is valid and the wallet pays. The reason is
        /// localized.
        /// </summary>
        public bool TryBuild(Vector3 worldTarget, EarthFreight wallet, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0, bool inAir = false, int aimedPort = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = Plan(worldTarget, yaw, normal, viewer, reach, inAir);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            int tier = BuildTier;
            int price = NextPrice;
            if (!wallet.Spend(price)) { reason = UI.Localization.Format("place.credits", price); return false; }
            var line = Active;
            if (line == null)
            {
                line = new BeamLine(Settings, elevator.Freight) { Water = BuildWater, Id = nextLine++ };
                line.Chain.TrySetTier(0, tier);
                lines.Add(line);
                active = lines.Count - 1;
            }
            else line.Chain.AddSegment(tier);
            line.Nodes.Add(planet.transform.InverseTransformPoint(plan.Pose.position));
            line.Yaws.Add(yaw);
            line.Foundations.Add(plan.FoundationDepth);
            line.FallSpeeds.Add(0);
            line.CheckedTerrain = -1;
            line.LinksDirty = true;
            if (line.MastCount > 0) Connect(line, plan.Pose.position, aimedPort);
            // A new hopper links the sources in reach as a proposal (#233); the link tool takes them off again.
            else LastProposal = LinkSourcesInReach(line);
            line.LayoutRevision++;
            LayoutRevision++;
            reason = null;
            return true;
        }

        /// <summary>
        /// Removes the last mast of the chain under construction (or, when none is open, of the newest chain, which then
        /// disconnects and becomes the active chain again), or an empty hopper; refunds the credits invested in it.
        /// </summary>
        public bool TryRemoveLast(EarthFreight wallet)
        {
            if (Replica) return false;
            var line = Active ?? (lines.Count > 0 ? lines[lines.Count - 1] : null);
            if (line == null || line.Into != null) return false;
            if (line.Branch && line.MastCount == 0) return line.Chain.Hopper.Amount == 0 && DropBranch(line, null);
            if (line.MastCount > 0)
            {
                int tier = line.Tier(line.MastCount);
                if (!line.Chain.TryRemoveSegment()) return false;
                wallet.Refund(MastPriceOf(tier));
            }
            else if (line.Chain.Hopper.Amount == 0) wallet.Refund(HopperPriceOf(line.Tier(0)));
            else return false;
            line.Nodes.RemoveAt(line.Nodes.Count - 1);
            line.Yaws.RemoveAt(line.Yaws.Count - 1);
            line.Foundations.RemoveAt(line.Foundations.Count - 1);
            line.FallSpeeds.RemoveAt(line.FallSpeeds.Count - 1);
            line.LinksDirty = true;
            active = lines.IndexOf(line);
            // The target stays reserved for this chain while it still holds material; an empty chain lets it go.
            if (line.MastCount == 0 && line.Chain.LumpCount == 0 && line.Chain.Hopper.Amount == 0) Release(line);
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

        private static void Release(BeamLine line)
        {
            line.Port = 0;
            line.EndpointId = 0;
            line.Endpoint = null;
        }

        public bool TryRemoveNode(BeamLine line, int node, EarthFreight wallet, HarvestInventory spill) =>
            TryRemoveNode(line, node, wallet, spill, out _);

        /// <summary>
        /// Removes any node with full refund of its tier price. A mast's segment content (for the last mast: the segment
        /// it receives) first moves into <paramref name="spill"/>; the neighbours are joined and the joint is judged by
        /// range (interrupted if they do not reach each other). The hopper can only go once its masts are gone; its
        /// content moves into <paramref name="spill"/> and the chain disappears. Nothing changes when the content does not
        /// fit. The reason is localized.
        /// </summary>
        public bool TryRemoveNode(BeamLine line, int node, EarthFreight wallet, HarvestInventory spill, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            int index = line != null ? lines.IndexOf(line) : -1;
            if (index < 0 || node < 0 || node >= line.Nodes.Count) { reason = UI.Localization.Text("build.removeBlocked"); return false; }
            if (line.Branch && line.MastCount == 0)
            {
                // A branch without a mast yet is only an intention: it costs nothing and gives nothing back.
                reason = DropBranch(line, spill) ? null : UI.Localization.Text("beam.spillFull");
                return reason == null;
            }
            var shared = line.JunctionAt(node);
            if (shared != null) return TryRemoveJunction(FindJunction(shared.Id), wallet, spill, out reason);
            if (node == 0)
            {
                if (line.OwnMasts > 0) { reason = UI.Localization.Text("beam.removeMastsFirst"); return false; }
                if (line.Into != null && !LeaveJunction(line, spill)) { reason = UI.Localization.Text("beam.spillFull"); return false; }
                if (!line.Chain.TrySpillHopper(spill)) { reason = UI.Localization.Text("beam.spillFull"); return false; }
                wallet.Refund(HopperPriceOf(line.Tier(0)));
                DestroyLine(line);
                lines.RemoveAt(index);
                if (active == index) active = -1;
                else if (active > index) active--;
                LayoutRevision++;
                reason = null;
                return true;
            }
            int tier = line.Tier(node);
            if (EndsWith(line, node))
            {
                if (!TryDropConnection(line, spill, out reason)) return false;
                wallet.Refund(MastPriceOf(tier));
                return true;
            }
            bool last = node == line.MastCount;
            if (!line.Chain.TryRemoveNode(node, spill)) { reason = UI.Localization.Text("beam.spillFull"); return false; }
            wallet.Refund(MastPriceOf(tier));
            line.Nodes.RemoveAt(node);
            line.Yaws.RemoveAt(node);
            line.Foundations.RemoveAt(node);
            line.FallSpeeds.RemoveAt(node);
            line.CheckedTerrain = -1;
            line.LinksDirty = true;
            if (last)
            {
                // Like TryRemoveLast: the shortened chain can be extended again.
                if (Active == null) active = index;
                if (line.MastCount == 0 && line.Chain.LumpCount == 0 && line.Chain.Hopper.Amount == 0) Release(line);
            }
            line.LayoutRevision++;
            LayoutRevision++;
            reason = null;
            return true;
        }

        /// <summary>Checks moving node <paramref name="node"/> of a chain to a new pose (preview and move use the same call).</summary>
        public PlacementResult PlanMove(BeamLine line, int node, Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (line == null || node < 0 || node >= line.Nodes.Count || !lines.Contains(line)) return PlacementResult.Invalid("place.blocked");
            var shared = line.JunctionAt(node);
            if (shared != null) return PlanMoveJunction(FindJunction(shared.Id), worldTarget, yaw, normal, viewer, reach);
            var request = placement.Request(node == 0 ? PlaceableKind.BeamHopper : PlaceableKind.TractorMast, worldTarget, yaw, normal, viewer, reach);
            // A hover node moves through the air like it was built (the host derives the mode from the tier).
            if (BeamTiers.Hovers(line.Tier(node)))
            {
                string problem = HoverPlacement(worldTarget, viewer, reach, ref request, out float height);
                if (problem != null) return PlacementResult.Invalid(problem, height);
            }
            return EvaluateNode(request, line, node, false, node < line.NodeRoots.Count ? line.NodeRoots[node] : null);
        }

        /// <summary>
        /// Moves a node to a checked pose, free of charge. Its packets stay in their slots; both neighbouring links are
        /// judged by range afterwards. A moved last mast connects if it now reaches a target, and changes over to a free sorter
        /// in reach. The reason is localized.
        /// </summary>
        public bool TryMoveNode(BeamLine line, int node, Vector3 worldTarget, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = PlanMove(line, node, worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            var shared = line.JunctionAt(node);
            if (shared != null)
            {
                MoveJunction(FindJunction(shared.Id), plan, yaw);
                reason = null;
                return true;
            }
            line.Nodes[node] = planet.transform.InverseTransformPoint(plan.Pose.position);
            line.Yaws[node] = yaw;
            line.Foundations[node] = plan.FoundationDepth;
            line.FallSpeeds[node] = 0;
            line.CheckedTerrain = -1;
            line.LinksDirty = true;
            if (node > 0 && node == line.MastCount && !IsConnected(line)) Connect(line, plan.Pose.position, 0);
            // A hopper carried away from all its sources proposes those at its new place, like a new one.
            if (node == 0 && !AnyFeederInReach(line))
            {
                int proposed = LinkSourcesInReach(line);
                if (proposed > 0) Notice?.Invoke("link.proposed", proposed.ToString());
            }
            line.LayoutRevision++;
            LayoutRevision++;
            reason = null;
            return true;
        }

        private bool AnyFeederInReach(BeamLine line)
        {
            for (int f = 0; f < line.Feeders.Count; f++)
            {
                var source = FindSource(line.Feeders[f]);
                if (source != null && FeedDistance(line, source) <= source.SupplyRange) return true;
            }
            return false;
        }

        /// <summary>Checks inserting a mast (build tier) between node <paramref name="node"/> − 1 and node <paramref name="node"/>.</summary>
        public PlacementResult PlanInsert(BeamLine line, int node, Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (line == null || node < 1 || node > line.MastCount || !lines.Contains(line)) return PlacementResult.Invalid("place.blocked");
            var request = placement.Request(PlaceableKind.TractorMast, worldTarget, yaw, normal, viewer, reach);
            if (BeamTiers.Hovers(BuildTier))
            {
                string problem = HoverPlacement(worldTarget, viewer, reach, ref request, out float height);
                if (problem != null) return PlacementResult.Invalid(problem, height);
            }
            return EvaluateNode(request, line, node, true, null);
        }

        /// <summary>
        /// Inserts a mast at <see cref="BuildTier"/> between node <paramref name="node"/> − 1 and node <paramref name="node"/>
        /// (bridges a break). The packets before it stay; it sends a new, empty segment. The reason is localized.
        /// </summary>
        public bool TryInsertNode(BeamLine line, int node, Vector3 worldTarget, EarthFreight wallet, out string reason, float yaw = 0,
            Vector3 normal = default, Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = PlanInsert(line, node, worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            int tier = BuildTier;
            int price = MastPriceOf(tier);
            if (!wallet.Spend(price)) { reason = UI.Localization.Format("place.credits", price); return false; }
            line.Chain.InsertNode(node, tier);
            line.Nodes.Insert(node, planet.transform.InverseTransformPoint(plan.Pose.position));
            line.Yaws.Insert(node, yaw);
            line.Foundations.Insert(node, plan.FoundationDepth);
            line.FallSpeeds.Insert(node, 0);
            line.CheckedTerrain = -1;
            line.LinksDirty = true;
            line.LayoutRevision++;
            LayoutRevision++;
            reason = null;
            return true;
        }

        /// <summary>
        /// Makes a chain that is not connected (interrupted, e.g. after the platform sank, or still open) the chain under
        /// construction, so the next mast extends it. Its port or endpoint stays reserved.
        /// </summary>
        public bool TrySelect(BeamLine line)
        {
            if (Replica || line == null) return false;
            int index = lines.IndexOf(line);
            if (index < 0 || IsConnected(line)) return false;
            active = index;
            DropEmptyBranches();
            LayoutRevision++;
            return true;
        }

        /// <summary>The chain whose hopper carries a collider (player aims at it).</summary>
        public BeamLine LineOf(Collider hopper)
        {
            var marker = hopper ? hopper.GetComponent<BeamHopper>() : null;
            return marker != null ? marker.Line : null;
        }

        /// <summary>Moves what the chain's target takes (and has room for) from a source into its hopper.</summary>
        private long FillHopper(HarvestInventory source, BeamLine line)
        {
            if (line.Port > 0) return source.TransferTo(line.Chain.Hopper, PortMaterial(line.Port));
            return line.EndpointId > 0 ? BeamIntake.Fill(source, line.Chain, line.Endpoint) : 0;
        }

        /// <summary>Moves the chain's material from a backpack into its hopper (nothing before the chain has a target).</summary>
        public long LoadHopper(HarvestInventory pack, BeamLine line = null)
        {
            line ??= StatusLine;
            if (line == null || !line.HasTarget || line.Branch) return 0;
            return FillHopper(pack, line);
        }

        /// <summary>Nearest hopper within <paramref name="range"/> of a world point whose chain takes the material.</summary>
        public BeamLine NearestHopper(Vector3 world, float range, MaterialId material = MaterialId.None) =>
            NearestHopper(new Machines.RobotReach(world, range), material);

        /// <summary>Nearest hopper in reach of a robot zone (or point) whose chain takes the material.</summary>
        public BeamLine NearestHopper(in Machines.RobotReach reach, MaterialId material = MaterialId.None)
        {
            BeamLine best = null;
            float bestDistance = reach.Range;
            foreach (var line in lines)
            {
                if (line.Nodes.Count == 0 || !line.HasTarget || line.Branch) continue;
                if (material != MaterialId.None && !Takes(line, material)) continue;
                float d = reach.Distance(Orb(line, 0));
                if (d <= bestDistance) { bestDistance = d; best = line; }
            }
            return best;
        }

        /// <summary>Unloads a source (pump tank, vehicle hold) into every suitable hopper in range; returns the moved volume.</summary>
        public long Feed(HarvestInventory source, Vector3 world, float range) => Feed(source, new Machines.RobotReach(world, range));

        /// <summary>Unloads a robot into every suitable hopper in reach of its zone; returns the moved volume.</summary>
        public long Feed(HarvestInventory source, in Machines.RobotReach reach)
        {
            long moved = 0;
            foreach (var line in lines)
            {
                if (line.Nodes.Count == 0 || !line.HasTarget || line.Branch || reach.Distance(Orb(line, 0)) > reach.Range) continue;
                moved += FillHopper(source, line);
            }
            return moved;
        }

        // ------------------------------------------------------------------ links and status
        /// <summary>
        /// Distance across what node <paramref name="link"/> sends: to the next node (3D foot distance, like the chain
        /// rule), for the last mast from its emitter to the target; infinite without a target.
        /// </summary>
        public float LinkDistance(BeamLine line, int link)
        {
            if (link < line.MastCount) return Vector3.Distance(Foot(line, link), Foot(line, link + 1));
            if (line.MastCount == 0 || (line.Port <= 0 && line.Endpoint == null)) return float.PositiveInfinity;
            return Vector3.Distance(MastEmitter(Foot(line, line.MastCount)), TargetPoint(line));
        }

        /// <summary>Reach of node <paramref name="link"/> for what it sends (node range, or port range for the last mast).</summary>
        public float LinkRange(BeamLine line, int link) =>
            link < line.MastCount ? RangeOf(line.Tier(link)) : PortRangeOf(line.Tier(link));

        private void EvaluateLinks(BeamLine line)
        {
            line.LinksDirty = false;
            var chain = line.Chain;
            int masts = Math.Min(line.MastCount, chain.NodeCount - 1);
            for (int k = 0; k < masts; k++) chain.SetLinkOpen(k, LinkDistance(line, k) <= LinkRange(line, k) + LinkSlack);
            if (masts > 0) chain.SetLinkOpen(masts, IsConnected(line));
        }

        /// <summary>
        /// Judges every segment and hand-over by range again (call after the elevator platform settled or other moves
        /// the network does not see). Out of range: interrupted, packets freeze; in range again: running. Returns the number
        /// of chains whose port hand-over was open and is cut now (B-14: the field names them and the ways out).
        /// </summary>
        public int Reevaluate()
        {
            int cut = 0;
            foreach (var line in lines)
            {
                int masts = Math.Min(line.MastCount, line.Chain.NodeCount - 1);
                bool wasOpen = line.Port > 0 && masts > 0 && line.Chain.IsLinkOpen(masts);
                EvaluateLinks(line);
                if (wasOpen && !line.Chain.IsLinkOpen(masts)) cut++;
            }
            return cut;
        }

        /// <summary>
        /// Prediction for the platform warning (Plan 8, E1): the chains connected to a port now whose last mast would no
        /// longer reach it once every port moved by <paramref name="portShift"/> (world). Fills <paramref name="into"/>
        /// (cleared first; may be null) and returns the count. Chains at endpoints do not move with the platform. No
        /// allocation beyond the caller's list.
        /// </summary>
        public int LinesOutOfRangeAfter(Vector3 portShift, List<BeamLine> into)
        {
            into?.Clear();
            int count = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.Port <= 0 || line.MastCount == 0 || !IsConnected(line)) continue;
                Vector3 emitter = MastEmitter(Foot(line, line.MastCount));
                float range = PortRangeOf(line.Tier(line.MastCount));
                if (Vector3.Distance(emitter, PortPoint(line.Port) + portShift) <= range) continue;
                count++;
                into?.Add(line);
            }
            return count;
        }

        /// <summary>Status of one chain for the HUD (data only, no allocation).</summary>
        public BeamLineStatus Status(BeamLine line)
        {
            var status = new BeamLineStatus { BottleneckNode = -1, BottleneckTier = -1, BreakNode = -1 };
            if (line == null) return status;
            var chain = line.Chain;
            status.Masts = line.MastCount;
            status.Port = line.Port;
            status.Endpoint = line.EndpointId;
            status.Material = PortMaterial(line.Port);
            status.Connected = IsConnected(line);
            status.CubicMetresPerMinute = chain.CubicMetresPerMinute;
            status.Bottleneck = chain.FindBottleneck(out int node);
            status.Backlog = chain.Backlog;
            if (line.MastCount > 0 && !line.HasTarget)
            {
                status.Bottleneck = BeamBottleneck.NoTarget;
                node = line.MastCount;
                status.Backlog = chain.Hopper.Amount + chain.Volume;
            }
            status.BottleneckNode = node;
            status.BottleneckTier = node >= 0 && node < chain.NodeCount ? chain.NodeTier(node) : -1;
            int broken = chain.FirstClosedLink;
            if (broken >= 0 && (broken < line.MastCount || line.HasTarget))
            {
                status.BreakNode = broken;
                status.BreakDistance = LinkDistance(line, broken);
                status.BreakRange = LinkRange(line, broken);
            }
            return status;
        }

        /// <summary>
        /// Finale settlement (Plan §8 F1): moves the packets and hopper content of every chain whose material is in
        /// <paramref name="program"/> (null: every resource) into <paramref name="into"/> (<see cref="BeamChain.DrainTo"/>).
        /// Host only; returns the moved volume (cm³).
        /// </summary>
        public long DrainAll(HarvestInventory into, FreightProgram program)
        {
            if (into == null || Replica) return 0;
            long moved = 0;
            for (int i = 0; i < lines.Count; i++) moved += lines[i].Chain.DrainTo(into, program);
            for (int j = 0; j < junctions.Count; j++) moved += junctions[j].Logic.DrainTo(into, program);
            return moved;
        }

        // ------------------------------------------------------------------ save
        public BeamNetworkSnapshot Capture()
        {
            var state = new BeamNetworkSnapshot { lines = new BeamLineSnapshot[lines.Count], active = active, license = License, nextLine = nextLine,
                junctions = CaptureJunctions(), nextJunction = nextJunction };
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                state.lines[i] = new BeamLineSnapshot
                {
                    id = line.Id, nodes = line.Nodes.ToArray(), yaws = line.Yaws.ToArray(), foundations = line.Foundations.ToArray(),
                    chain = line.Chain.Capture(), port = line.Port, endpoint = line.EndpointId,
                    // A chain that still waits for its legacy links stays "older save" until they are adopted.
                    feeders = line.Feeders.ToArray(), linked = !line.LegacyFeeders, water = line.Water, from = line.Branch ? line.From.Id : 0,
                    name = line.Name
                };
            }
            return state;
        }

        public static void Validate(BeamNetworkSnapshot state, BeamSettings settings, float planetExtent, int ports = 64)
        {
            if (state == null) return;
            if (!BeamTiers.IsValid(state.license)) throw new System.IO.InvalidDataException("Ungültige Strahllizenz.");
            if (state.lines == null)
            {
                // Up to version 9: one chain.
                ValidateLine(state.nodes, state.yaws, state.foundations, state.chain, settings, planetExtent, settings.MaximumMasts + 1);
                return;
            }
            int joints = state.junctions?.Length ?? 0;
            if (state.lines.Length > ports + MaxEndpointChains + joints * BeamJunction.MaxOutlets || state.active < -1 || state.active >= Math.Max(1, state.lines.Length))
                throw new System.IO.InvalidDataException("Ungültige Mastketten.");
            int masts = 0;
            var used = new HashSet<int>();
            var ids = new HashSet<int>();
            // Mergers, ball tanks and drone senders take several chains (#238-#240); whether a building really does is
            // a matter of the running game, the save only bounds the number.
            var inputs = new Dictionary<int, int>();
            foreach (var line in state.lines)
            {
                if (line == null) throw new System.IO.InvalidDataException("Ungültige Mastkette.");
                // Before version 27 no chain had an id (nextLine 0); from then on every one has its own.
                if (state.nextLine == 0 ? line.id != 0 : line.id <= 0 || line.id >= state.nextLine || !ids.Add(line.id))
                    throw new System.IO.InvalidDataException("Ungültige Kettenkennung.");
                ValidateLine(line.nodes, line.yaws, line.foundations, line.chain, settings, planetExtent, settings.MaximumMasts + 1);
                if (line.nodes.Length == 0) throw new System.IO.InvalidDataException("Leere Mastkette.");
                masts += line.nodes.Length - 1;
                if (line.port < -1 || line.port > ports || (line.port > 0 && !used.Add(line.port)))
                    throw new System.IO.InvalidDataException("Ungültiger Port.");
                if (line.endpoint < 0 || (line.endpoint > 0 && line.port != 0))
                    throw new System.IO.InvalidDataException("Ungültiger Strahl-Endpunkt.");
                if (line.endpoint > 0)
                {
                    inputs.TryGetValue(line.endpoint, out int count);
                    if (count >= BeamLinks.MaxInputs) throw new System.IO.InvalidDataException("Zu viele Ketten an einem Strahl-Endpunkt.");
                    inputs[line.endpoint] = count + 1;
                }
                if (!BeamLinks.ValidFeeders(line.feeders)) throw new System.IO.InvalidDataException("Ungültige Strahl-Zuleitungen.");
            }
            masts += ValidateJunctions(state, planetExtent);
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
            // The hopper capacity is checked per tier (Mk I from the settings, Mk II/III from BeamTiers).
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
            if (state.junctions != null)
                foreach (var junction in state.junctions)
                    if (junction?.loop != null && (int)material < junction.loop.Length) volume += junction.loop[(int)material];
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
            for (int i = 0; i < chain.slots.Length; i++)
                if (chain.slots[i] != MaterialId.None) amounts[(int)chain.slots[i]] += BeamChain.SlotVolume(chain, i);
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
            // The chosen build tier survives every update (a guest receives the licence ten times a second); only a
            // changed licence resets it to the highest licensed standing tier (Mk IV hovers: own card, #197).
            int license = BeamTiers.Clamp(state.license);
            if (license != License)
            {
                License = license;
                buildTier = Math.Min(License, BeamTiers.MkIII);
            }
            var incoming = state.lines;
            if (incoming == null)
            {
                // Single-chain save (version 9 and older): becomes one chain, its port assigned below.
                incoming = state.nodes != null && state.nodes.Length > 0
                    ? new[] { new BeamLineSnapshot { nodes = state.nodes, yaws = state.yaws, foundations = state.foundations, chain = state.chain, port = -1 } }
                    : Array.Empty<BeamLineSnapshot>();
                state.lines = incoming;
                state.active = incoming.Length > 0 ? 0 : -1;
            }
            state.AssignIds();
            nextLine = Math.Max(1, state.nextLine);
            RestoreJunctions(state);
            // Replicas keep their line objects (and visuals) when the layout did not change; only feet that fell move.
            bool sameLayout = incoming.Length == lines.Count;
            for (int i = 0; sameLayout && i < incoming.Length; i++)
            {
                var s = incoming[i];
                var line = lines[i];
                sameLayout = s.id == line.Id && s.yaws != null && s.foundations != null && s.nodes.Length == line.Nodes.Count && s.port == line.Port &&
                    s.endpoint == line.EndpointId && s.from == (line.Branch ? line.From.Id : 0) && SameFeeders(line, s) && WaterOf(s) == line.Water;
                for (int k = 0; sameLayout && k < line.Nodes.Count; k++)
                    sameLayout = line.Yaws[k] == s.yaws[k] && line.Foundations[k] == s.foundations[k];
            }
            if (sameLayout)
            {
                for (int i = 0; i < incoming.Length; i++)
                {
                    var line = lines[i];
                    var chain = ChainOf(incoming[i]);
                    // A node upgraded to or from Mk IV changes its model (hover node), also on the guest.
                    if (HoveringChanges(line, chain.tiers)) line.LayoutRevision++;
                    line.Chain.Restore(chain);
                    line.Name = CleanName(incoming[i].name);
                    line.LinksDirty = true;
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
                RefreshJunctions();
                return;
            }
            // A guest keeps the chain objects that are still the same chain (only links, target or one other chain changed):
            // its link mode holds on to the chosen chain, and nothing is rebuilt that did not change.
            var old = new List<BeamLine>(lines);
            lines.Clear();
            for (int n = 0; n < incoming.Length; n++)
            {
                var s = incoming[n];
                var kept = Replica ? TakeSame(old, s) : null;
                if (kept != null)
                {
                    kept.Chain.Restore(ChainOf(s));
                    kept.Name = CleanName(s.name);
                    for (int k = 0; k < s.nodes.Length; k++)
                    {
                        kept.Nodes[k] = s.nodes[k];
                        kept.Yaws[k] = s.yaws[k];
                        kept.Foundations[k] = s.foundations[k];
                        kept.FallSpeeds[k] = 0;
                    }
                    kept.Port = s.port;
                    kept.EndpointId = s.port > 0 ? 0 : Math.Max(0, s.endpoint);
                    kept.Endpoint = FindEndpoint(kept.EndpointId);
                    kept.From = FindJunction(s.from)?.Logic;
                    kept.Sink.Material = PortMaterial(kept.Port);
                    kept.LegacyFeeders = !s.linked;
                    kept.Feeders.Clear();
                    if (s.linked && s.feeders != null) kept.Feeders.AddRange(s.feeders);
                    kept.CheckedTerrain = -1;
                    kept.LinksDirty = true;
                    kept.LayoutRevision++;
                    lines.Add(kept);
                    continue;
                }
                var line = new BeamLine(Settings, elevator.Freight) { Water = WaterOf(s), Id = s.id, From = FindJunction(s.from)?.Logic, Name = CleanName(s.name) };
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
                line.EndpointId = s.port > 0 ? 0 : Math.Max(0, s.endpoint);
                line.Endpoint = FindEndpoint(line.EndpointId);
                lines.Add(line);
                if (line.Port < 0)
                {
                    Vector3 last = planet.transform.TransformPoint(line.Nodes[line.Nodes.Count - 1]);
                    int tier = line.Tier(line.MastCount);
                    line.Port = MigratedPort(s.chain, elevator.Freight.Program,
                        port => ReachesPort(last, port, tier) && LineAt(port) == null);
                }
                line.Sink.Material = PortMaterial(line.Port);
                line.LegacyFeeders = !s.linked;
                if (s.linked && s.feeders != null) line.Feeders.AddRange(s.feeders);
                line.LinksDirty = true;
                line.LayoutRevision++;
            }
            foreach (var line in old) DestroyLine(line);
            // Chains of an older save take their sources in reach as links once the world's sources are registered
            // (buildings and robot boxes sync in their first frames after loading).
            legacyAdoptAt = Time.time + LegacyAdoptDelay;
            // An unconnected chain under construction stays active (also an interrupted one the player selected).
            active = state.active >= 0 && state.active < lines.Count &&
                (!lines[state.active].HasTarget || !IsConnected(lines[state.active])) ? state.active : -1;
            // A migrated chain without a target stays open for building.
            if (active < 0)
                for (int i = 0; i < lines.Count; i++) if (!lines[i].HasTarget) active = i;
            RefreshJunctions();
            LayoutRevision++;
        }

        /// <summary>
        /// The standing chain an incoming state describes, taken out of <paramref name="old"/>, or null: same id with the same
        /// medium and number of nodes (they may have moved or sunk).
        /// </summary>
        private BeamLine TakeSame(List<BeamLine> old, BeamLineSnapshot s)
        {
            if (s.yaws == null || s.foundations == null) return null;
            for (int i = 0; i < old.Count; i++)
            {
                var line = old[i];
                if (line.Id != s.id || line.Water != WaterOf(s) || line.Nodes.Count != s.nodes.Length) continue;
                old.RemoveAt(i);
                return line;
            }
            return null;
        }

        /// <summary>
        /// Medium of a saved chain. Saves before version 24 knew no water lines: a chain at the water port or holding water
        /// becomes one (it carried pumped water before, #239).
        /// </summary>
        private bool WaterOf(BeamLineSnapshot s)
        {
            if (s.water || s.linked) return s.water;
            return (s.port > 0 && PortMaterial(s.port) == MaterialId.Water) || (s.chain != null && BeamChain.Holding(s.chain, MaterialId.Water) > 0);
        }

        /// <summary>The chain names exactly the snapshot's feeders in this order (or both wait for legacy adoption).</summary>
        private static bool SameFeeders(BeamLine line, BeamLineSnapshot s)
        {
            if (!s.linked) return line.LegacyFeeders;
            var feeders = s.feeders ?? Array.Empty<BeamLinkRef>();
            if (line.LegacyFeeders || feeders.Length != line.Feeders.Count) return false;
            for (int i = 0; i < feeders.Length; i++) if (feeders[i] != line.Feeders[i]) return false;
            return true;
        }

        private BeamChainSnapshot ChainOf(BeamLineSnapshot s) => s.chain ?? new BeamChainSnapshot
        {
            segments = Math.Max(0, s.nodes.Length - 1), slots = new MaterialId[Math.Max(0, s.nodes.Length - 1) * Settings.SlotsPerSegment],
            hopper = new long[HarvestInventory.MaterialSlots]
        };

        // ------------------------------------------------------------------ simulation
        /// <summary>Time the network's work took this frame, fixed steps included (frame benchmark, QA-010).</summary>
        public double LastFrameMs { get; private set; }
        /// <summary>Managed allocations of that frame work; counted only while the frame benchmark asks (FrameMeter).</summary>
        public int LastFrameAllocations { get; private set; }
        private double fixedMs;
        private int terrainCursor;
        private int fixedAllocations;

        private void FixedUpdate()
        {
            long started = global::PlanetHarvest.Core.FrameMeter.Begin();
            FixedTick();
            fixedMs += global::PlanetHarvest.Core.FrameMeter.End(started, out int allocated);
            fixedAllocations += allocated;
        }

        /// <summary>
        /// Lets a node without ground sink one physics step towards the next floor. Returns false when it rests.
        /// </summary>
        private bool Sink(ref Vector3 node, float yaw, ref float fallSpeed, PlacementFootprint footprint, List<Vector2> points)
        {
            Vector3 foot = placement.ToWorld(node);
            Vector3 up = Up(foot);
            float speed = fallSpeed + 9.81f * Time.fixedDeltaTime;
            float step = Mathf.Min(speed * Time.fixedDeltaTime, node.magnitude);
            Quaternion rotation = PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, yaw);
            // Sweep the centre and corners to the next foot position so even a fast fall lands on the first floor.
            float lift = footprint.Sink + .25f;
            foreach (Vector2 sample in points)
            {
                Vector3 origin = foot + rotation * new Vector3(sample.x, lift, sample.y);
                // Decks of the construction kit carry like terrain (BuildGround): a node on a deck never sinks.
                if (placement.BuildGround.Cast(origin, -up, lift + step, out float distance, out _))
                    step = Mathf.Min(step, Mathf.Max(0, distance - lift + footprint.Sink));
            }
            if (step < .0001f) { fallSpeed = 0; return false; }
            node = placement.ToLocal(foot - up * step);
            fallSpeed = speed;
            return true;
        }

        private void FixedTick()
        {
            if (Replica) return;
            var mastFootprint = placement.Catalog.Footprint(PlaceableKind.TractorMast);
            SinkJunctions(mastFootprint);
            var hopperFootprint = placement.Catalog.Footprint(PlaceableKind.BeamHopper);
            // A chain that is falling (or new) is swept every step. Resting chains are re-checked after a terrain
            // change one per step in turn: with machines digging somewhere the mesh counter moves every frame, and
            // sweeping all masts each step cost 0.4 ms per frame (QA-010). A resting mast starts to fall at most
            // (chains × fixed step) later.
            bool restingChecked = false;
            for (int n = 0; n < lines.Count; n++)
            {
                int index = (terrainCursor + n) % lines.Count;
                var line = lines[index];
                if (line.Nodes.Count == 0 || line.CheckedTerrain == planet.MeshRebuilds) continue;
                if (line.CheckedTerrain >= 0)
                {
                    if (restingChecked) continue;
                    restingChecked = true;
                    terrainCursor = index + 1;
                }
                line.CheckedTerrain = planet.MeshRebuilds;
                // Hopper and masts hover down to the next ground when theirs is mined away (UndergroundRule.Hover).
                for (int i = 0; i < line.Nodes.Count; i++)
                {
                    // Mk IV nodes hover (#197): no ground support, nothing to fall to. A junction mast sinks by itself.
                    if (line.JunctionAt(i) != null || BeamTiers.Hovers(line.Tier(i))) { line.FallSpeeds[i] = 0; continue; }
                    Vector3 node = line.Nodes[i];
                    float speed = line.FallSpeeds[i];
                    bool fell = Sink(ref node, line.Yaws[i], ref speed, i == 0 ? hopperFootprint : mastFootprint, i == 0 ? hopperPoints : supportPoints);
                    line.FallSpeeds[i] = speed;
                    if (!fell) continue;
                    line.Nodes[i] = node;
                    line.GeometryDirty = true;
                    line.LinksDirty = true;
                    line.CheckedTerrain = -1;
                    if (line.Foundations[i] > 0) { line.Foundations[i] = 0; line.LayoutRevision++; LayoutRevision++; }
                }
            }
        }

        private void Update()
        {
            long started = global::PlanetHarvest.Core.FrameMeter.Begin();
            Tick();
            LastFrameMs = global::PlanetHarvest.Core.FrameMeter.End(started, out int allocated) + fixedMs;
            LastFrameAllocations = allocated + fixedAllocations;
            fixedMs = 0;
            fixedAllocations = 0;
        }

        private void Tick()
        {
            if (Settings == null) return;
            float dt = LogisticsClock.Limit(Time.deltaTime, Settings.StepSeconds);
            if (portFlow.Length <= PortCount) Array.Resize(ref portFlow, PortCount + 1);
            for (int p = 0; p < portFlow.Length; p++) portFlow[p] = Mathf.Max(0, portFlow[p] - dt);
            if (!Replica && legacyAdoptAt > 0 && Time.time >= legacyAdoptAt)
            {
                legacyAdoptAt = 0;
                AdoptLegacyFeeders();
            }
            for (int j = 0; j < junctions.Count; j++) junctions[j].Logic.Begin(Time.time);
            if (sources.Count > 0 && Time.time >= nextSupply)
            {
                nextSupply = Time.time + SupplyInterval;
                // The states are read before the hand-over empties the sources.
                for (int l = 0; l < lines.Count; l++)
                    for (int f = 0; f < lines[l].FeedStates.Count && f < lines[l].Feeders.Count; f++)
                        lines[l].FeedStates[f] = FeedState(lines[l], lines[l].Feeders[f]);
                if (!Replica) SupplyFromSources();
            }
            var eye = Camera.main;
            viewer = eye ? eye.transform : null;
            BuildJunctionProps();
            OrderLines();
            // Chains that leave a junction move before those that arrive there, so a full trunk advances as one.
            foreach (var line in order)
            {
                if (line.LinksDirty) EvaluateLinks(line);
                bool connected = IsConnected(line);
                // The hand-over follows the target every frame (the platform may sink, an endpoint may go offline).
                if (line.MastCount > 0) line.Chain.SetLinkOpen(line.MastCount, connected);
                if (!Replica)
                {
                    long before = line.Chain.Delivered;
                    line.Chain.Advance(dt, connected ? SinkOf(line) : null);
                    if (line.Chain.Delivered != before && line.Port > 0 && line.Port < portFlow.Length) portFlow[line.Port] = 1.5f;
                }
                else if (line.Chain.LumpCount > 0 && connected && line.Port > 0 && line.Port < portFlow.Length) portFlow[line.Port] = 1.5f;
                if (line.BuiltLayout != line.LayoutRevision) BuildProps(line);
                if (line.GeometryDirty) UpdateGeometry(line);
                Render(line);
            }
            for (int j = 0; j < junctions.Count; j++)
            {
                if (!Replica) junctions[j].Logic.Distribute();
                RenderJunction(junctions[j]);
            }
            cargo?.Flush();
            UpdatePorts();
        }

        /// <summary>
        /// Whether a node of the chain starts or stops hovering (Mk IV) with the incoming tiers, so its model changes.
        /// Missing tiers (older saves) mean Mk I. Covers chains of any length.
        /// </summary>
        private static bool HoveringChanges(BeamLine line, int[] tiers)
        {
            for (int i = 0; i < line.Nodes.Count; i++)
                if (BeamTiers.Hovers(line.Tier(i)) != (tiers != null && i < tiers.Length && BeamTiers.Hovers(tiers[i]))) return true;
            return false;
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
            line.Motions.Clear();
            line.Beams.Clear();
            line.BeamRenderers.Clear();
            line.BeamShown.Clear();
            line.Status = null;
            line.StatusLods = Array.Empty<Renderer>();
            line.Label = null;
            line.LinkBeam = null;
            line.LabelPort = -2;
            for (int i = 0; i < line.Nodes.Count; i++)
            {
                var shared = line.JunctionAt(i);
                if (shared != null)
                {
                    // The junction mast draws itself; the chain only adds its beam to it.
                    line.NodeRoots.Add(FindJunction(shared.Id).Root);
                    if (i > 0) AddBeam(line, Beam(line.Root, $"Strahl {i}", Orb(line, i - 1), Orb(line, i), line.Water));
                    continue;
                }
                Vector3 foot = planet.transform.TransformPoint(line.Nodes[i]);
                var root = new GameObject(i == 0 ? (line.Water ? "Saugmast" : "Sammeltrichter") : (line.Water ? $"Wassermast {i}" : $"Traktormast {i}")).transform;
                root.SetParent(line.Root, false);
                root.SetPositionAndRotation(foot, PlacementService.Frame(foot, planet.transform.position, planet.transform.forward, line.Yaws[i]));
                line.NodeRoots.Add(root);
                // A node sheds its original foundation when it starts to fall.
                float half = i == 0 ? .9f : .5f;
                // A hover node (Mk IV) shows no foundation: it floats above its anchor.
                if (line.Foundations[i] > 0 && !BeamTiers.Hovers(line.Tier(i)))
                    Planets.Grounding.Foundation(root, new Vector2(-half, -half), new Vector2(half, half), line.Foundations[i], models, finish);
                bool hovers = BeamTiers.Hovers(line.Tier(i));
                var kind = i == 0 ? (hovers ? GameModel.HoverHopper : GameModel.BeamHopper) : hovers ? GameModel.HoverNode : GameModel.TractorMast;
                var model = models ? models.Spawn(kind, root, finish) : null;
                if (model)
                {
                    AddIfFound(line.Cores, ModelLibrary.Find(model, "Strahlkern"));
                    AddIfFound(line.Rings, ModelLibrary.Find(model, "Ring"));
                    var table = BeamDeviceMotions.Of(kind);
                    if (table != null)
                    {
                        var motion = new PartMotion(model, table);
                        if (motion.Parts > 0) line.Motions.Add(motion);
                    }
                }
                if (i == 0)
                {
                    if (model)
                    {
                        line.Status = ModelLibrary.Find(model, "Statusleuchte")?.GetComponent<Renderer>();
                        if (line.Status) line.StatusLods = LodCopies(line.Status);
                        // The intake lip tells water from material at a glance (Saugmast).
                        var lip = ModelLibrary.Find(model, "Kennring");
                        if (lip)
                        {
                            tint.SetColor(TintId, line.Water ? WaterBlue : Amber);
                            foreach (var lipRenderer in lip.GetComponentsInChildren<Renderer>()) lipRenderer.SetPropertyBlock(tint);
                        }
                    }
                    else
                    {
                        FieldProps.Part(root, "Trichtersockel", PrimitiveType.Cylinder, Vector3.up * .3f, new Vector3(1.4f, .3f, 1.4f), MastColor, finish);
                        FieldProps.Part(root, "Trichter", PrimitiveType.Cylinder, Vector3.up * .85f, new Vector3(1.7f, .25f, 1.7f), line.Water ? WaterBlue : Amber, finish);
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
                var beam = Beam(line.Root, $"Strahl {i}", Orb(line, i - 1), Orb(line, i), line.Water);
                AddBeam(line, beam);
                if (model) continue;
                FieldProps.Part(root, "Fuß", PrimitiveType.Cylinder, Vector3.up * .1f, new Vector3(.7f, .1f, .7f), MastColor, finish);
                FieldProps.Part(root, "Mast", PrimitiveType.Cylinder, Vector3.up * 1.5f, new Vector3(.16f, 1.5f, .16f), MastColor, finish);
                FieldProps.Part(root, "Ring", PrimitiveType.Cylinder, Vector3.up * (OrbHeight - .3f), new Vector3(.6f, .04f, .6f), Mint, finish);
                FieldProps.Part(root, "Strahlkern", PrimitiveType.Sphere, Vector3.up * OrbHeight, Vector3.one * .38f, Violet, finish);
            }
            if (line.MastCount > 0 && line.HasTarget && line.Into == null)
            {
                line.LinkBeam = Beam(line.Root, "Port-Einspeisung", Orb(line, line.MastCount), TargetPoint(line), line.Water);
                AddBeam(line, line.LinkBeam);
            }
            // Feed beams (#233): one thin mint beam from every linked source's outlet to the hopper.
            line.FeedBeams.Clear();
            line.FeedRenderers.Clear();
            line.FeedStates.Clear();
            line.FeedShown.Clear();
            for (int f = 0; f < line.Feeders.Count; f++)
            {
                var source = FindSource(line.Feeders[f]);
                var feed = FieldProps.Part(line.Root, $"Zuleitung {line.Feeders[f]}", PrimitiveType.Cylinder, Vector3.zero, Vector3.one,
                    Mint, beamFinish).transform;
                if (source != null) SetSpan(feed, source.OutletPosition, Orb(line, 0), FeedWidth);
                feed.gameObject.SetActive(false);
                line.FeedBeams.Add(feed);
                line.FeedRenderers.Add(feed.GetComponent<Renderer>());
                line.FeedStates.Add(FeedState(line, line.Feeders[f]));
                line.FeedShown.Add(-1);
            }
        }

        private const float FeedWidth = .42f, BeamWidth = .78f, WaterWidth = .95f;

        private static void AddBeam(BeamLine line, Transform beam)
        {
            line.Beams.Add(beam);
            line.BeamRenderers.Add(beam.GetComponent<Renderer>());
            line.BeamShown.Add(-1);
        }

        private Transform Beam(Transform parent, string label, Vector3 from, Vector3 to, bool water = false)
        {
            var beam = FieldProps.Part(parent, label, PrimitiveType.Cylinder, Vector3.zero, Vector3.one, water ? WaterBlue : Violet, beamFinish).transform;
            beam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

        private static void SetSpan(Transform beam, Vector3 from, Vector3 to, float width = BeamWidth)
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
                    SetLook(line.FeedRenderers[f], LinkColor(state, line.Water), flows ? FlowSpeed : 0, flows ? 1 : idle ? .4f : .8f,
                        flows || idle ? 0 : 1);
                }
                Vector3 to = Orb(line, 0);
                if (changed || (beam.position - (source.OutletPosition + to) * .5f).sqrMagnitude > 1e-4f)
                    SetSpan(beam, source.OutletPosition, to, state == BeamLinkState.Flowing ? FeedWidth : FeedWidth * .6f);
            }
        }

        // ------------------------------------------------------------------ cargo in the beam (#247)

        private static readonly int FlowId = Shader.PropertyToID("_Flow"), PowerId = Shader.PropertyToID("_Power"), PulseId = Shader.PropertyToID("_Pulse");
        private const float FlowSpeed = 4.5f, OrbitRange = 90, CargoRange = 420;
        private BeamCargoRenderer cargo;
        private Material beamFinish;
        /// <summary>Pieces of cargo drawn in the last frame (tests, measurements).</summary>
        public int CargoShown => cargo != null ? cargo.Shown : 0;

        private void SetLook(Renderer beam, Color colour, float flow, float power, float pulse)
        {
            tint.SetColor(TintId, colour);
            tint.SetFloat(FlowId, flow);
            tint.SetFloat(PowerId, power);
            tint.SetFloat(PulseId, pulse);
            beam.SetPropertyBlock(tint);
            tint.Clear();
        }

        private Color CargoColour(MaterialId material)
        {
            var program = elevator.Freight.Program;
            return program.Contains(material) ? (Color)program.Material(material).ContainerColor : Color.gray;
        }

        /// <summary>Material of the packet nearest to the end of a section, or None.</summary>
        private static MaterialId Carried(BeamChain chain, int segment)
        {
            for (int i = (segment + 1) * chain.SlotsPerSegment - 1; i >= segment * chain.SlotsPerSegment; i--)
                if (i < chain.SlotCount && chain.Slot(i) != MaterialId.None) return chain.Slot(i);
            return MaterialId.None;
        }

        /// <summary>
        /// Look of every beam: cargo colour with running strands while something flows, faint and still when empty, amber and
        /// breathing when it is jammed. Property blocks are only written when the look changes.
        /// </summary>
        private void RenderLooks(BeamLine line, bool connected, bool broken)
        {
            var chain = line.Chain;
            bool jammed = chain.LumpCount > 0 && (chain.Blocked || broken || !connected);
            for (int k = 0; k < line.Beams.Count; k++)
            {
                bool link = line.Beams[k] == line.LinkBeam;
                var material = link ? Time.time < line.StreamUntil ? line.HandedOver : MaterialId.None : Carried(chain, k);
                int look = (int)material * 2 + (jammed ? 1 : 0);
                if (line.BeamShown[k] == look) continue;
                line.BeamShown[k] = look;
                Color own = line.Water ? WaterBlue : Violet;
                bool flows = material != MaterialId.None && !jammed;
                SetLook(line.BeamRenderers[k], jammed ? Amber : flows ? Color.Lerp(own, CargoColour(material), .6f) : own,
                    flows ? FlowSpeed : 0, jammed ? .9f : flows ? 1.1f : .45f, jammed ? 1 : 0);
            }
        }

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
        /// The packets as real pieces of their material: drawn in at the hopper, circling around the beam, pulled together at
        /// every mast and sucked into the target. Sources that deliver send pieces to the hopper, too.
        /// </summary>
        private void RenderCargo(BeamLine line, bool connected)
        {
            if (cargo == null) return;
            var chain = line.Chain;
            float now = Time.time;
            // What left the last slot goes on into the target for a moment.
            int last = line.MastCount * chain.SlotsPerSegment - 1;
            if (last >= 0 && last < chain.SlotCount && connected && chain.Slot(last) != MaterialId.None)
            {
                line.HandedOver = chain.Slot(last);
                if (!chain.Blocked) line.StreamUntil = now + 1.2f;
            }
            Vector3 eye = viewer ? viewer.position : Orb(line, 0);
            float t = Mathf.SmoothStep(0, 1, chain.StepProgress);
            for (int segment = 0; segment < line.MastCount; segment++)
            {
                if (Carried(chain, segment) == MaterialId.None) continue;
                Vector3 from = Orb(line, segment), to = Orb(line, segment + 1);
                float length = Vector3.Distance(from, to), away = Vector3.Distance(eye, (from + to) * .5f) - length * .5f;
                if (away > CargoRange || length < .01f) continue;
                Vector3 axis = (to - from) / length;
                Frame(axis, from, out var side, out var over);
                for (int s = 0; s < chain.SlotsPerSegment; s++)
                {
                    int i = segment * chain.SlotsPerSegment + s;
                    if (i >= chain.SlotCount) break;
                    var material = chain.Slot(i);
                    if (material == MaterialId.None) continue;
                    float slot = i + 1 - (chain.MovedIn(i) ? 1 - t : 0);
                    // A packet that just changed the section still flies the last part of the one before.
                    Vector3 centre = SlotPosition(line, slot);
                    float gap = Mathf.Abs(slot / chain.SlotsPerSegment - Mathf.Round(slot / chain.SlotsPerSegment)) * length;
                    float open = Mathf.SmoothStep(.15f, 1, gap / 1.4f), grown = Mathf.Clamp01(slot * 1.4f);
                    int pieces = away > OrbitRange ? 1 : BeamCargoRenderer.Pieces(chain.SlotVolume(i));
                    Ring(material, centre, side, over, pieces, open, grown, now, i);
                }
            }
            if (connected && now < line.StreamUntil) Stream(line.HandedOver, Orb(line, line.MastCount), TargetPoint(line), eye, now, 2);
            for (int f = 0; f < line.Feeders.Count && f < line.FeedStates.Count; f++)
            {
                if (line.FeedStates[f] != BeamLinkState.Flowing) continue;
                var source = FindSource(line.Feeders[f]);
                if (source != null) Stream(Feeding(line), source.OutletPosition, Orb(line, 0), eye, now, f + 3);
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
            return best != MaterialId.None ? best : line.MastCount > 0 ? Carried(line.Chain, 0) : MaterialId.None;
        }

        private void Frame(Vector3 axis, Vector3 at, out Vector3 side, out Vector3 over)
        {
            side = Vector3.Cross(axis, Up(at));
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.Cross(axis, planet.transform.right).normalized;
            over = Vector3.Cross(side, axis);
        }

        private void Ring(MaterialId material, Vector3 centre, Vector3 side, Vector3 over, int pieces, float open, float grown, float now, int seed)
        {
            float radius = (pieces == 1 ? .1f : .2f + .035f * pieces) * open;
            float size = (pieces == 1 ? 1.05f : .85f) * Mathf.Lerp(.25f, 1, grown) * Mathf.Lerp(.7f, 1, open);
            for (int k = 0; k < pieces; k++)
            {
                float angle = now * 3.2f + seed * 1.3f + k * Mathf.PI * 2 / pieces;
                Vector3 at = centre + (side * Mathf.Cos(angle) + over * Mathf.Sin(angle)) * radius;
                cargo.Add(material, at, Quaternion.Euler(now * 70 + seed * 33 + k * 90, now * 55 + seed * 71, k * 47), size);
            }
        }

        /// <summary>Pieces running from one point to another: they swell at the start and shrink into the target.</summary>
        private void Stream(MaterialId material, Vector3 from, Vector3 to, Vector3 eye, float now, int seed)
        {
            float length = Vector3.Distance(from, to);
            if (material == MaterialId.None || length < .05f || Vector3.Distance(eye, from) > OrbitRange + length) return;
            int count = Mathf.Clamp(Mathf.CeilToInt(length / 1.8f), 1, 10);
            Frame((to - from) / length, from, out var side, out var over);
            for (int k = 0; k < count; k++)
            {
                float run = Mathf.Repeat(now * FlowSpeed / length + (float)k / count, 1);
                float swell = Mathf.Clamp01(Mathf.Min(run, 1 - run) * length * 1.2f);
                float angle = now * 4 + k * 2.1f + seed;
                Vector3 at = Vector3.Lerp(from, to, run * run * (3 - 2 * run)) + (side * Mathf.Cos(angle) + over * Mathf.Sin(angle)) * (.14f * swell);
                cargo.Add(material, at, Quaternion.Euler(now * 90 + k * 50, now * 60 + seed * 40, k * 70), .75f * swell);
            }
        }

        /// <summary>Distance up to which the idle animation of a chain (rings, cores, beam shimmer) runs.</summary>
        private const float LivingBeamRange = 140;
        private Transform viewer;

        /// <summary>Some node of the chain is within <see cref="LivingBeamRange"/> of the camera (true without a camera).</summary>
        private bool NearViewer(BeamLine line)
        {
            if (!viewer) return true;
            Vector3 eye = planet.transform.InverseTransformPoint(viewer.position);
            float limit = LivingBeamRange * LivingBeamRange;
            for (int i = 0; i < line.Nodes.Count; i++)
                if ((line.Nodes[i] - eye).sqrMagnitude <= limit) return true;
            return false;
        }

        private void Render(BeamLine line)
        {
            var chain = line.Chain;
            var program = elevator.Freight.Program;
            bool connected = IsConnected(line);
            bool broken = chain.FirstClosedLink >= 0 && chain.FirstClosedLink < line.MastCount;
            if (line.Status)
            {
                Color colour = line.Port > 0 && program.Contains(PortMaterial(line.Port)) ? program.Material(PortMaterial(line.Port)).ContainerColor
                    : line.EndpointId > 0 ? Mint : Amber;
                tint.SetColor(TintId, chain.Blocked || broken || (line.MastCount > 0 && !connected) ? Amber : colour);
                line.Status.SetPropertyBlock(tint);
                for (int l = 0; l < line.StatusLods.Length; l++) line.StatusLods[l].SetPropertyBlock(tint);
            }
            int labelKey = line.Port > 0 ? line.Port : line.EndpointId > 0 ? -3 : 0;
            if (line.Label && (line.LabelPort != labelKey || line.LabelLanguage != UI.Localization.Revision))
            {
                line.LabelPort = labelKey;
                line.LabelLanguage = UI.Localization.Revision;
                var material = PortMaterial(line.Port);
                line.Label.text = material != MaterialId.None
                    ? UI.Localization.Format("beam.hopperFilter", program.Material(material).Name)
                    : UI.Localization.Text(line.EndpointId > 0 ? "beam.hopperMixed" : "beam.hopperNoPort");
                line.Label.color = material != MaterialId.None ? (Color)program.Material(material).ContainerColor
                    : line.EndpointId > 0 ? Mint : Amber;
            }
            if (line.LinkBeam)
            {
                line.LinkBeam.gameObject.SetActive(connected);
                if (connected) SetSpan(line.LinkBeam, Orb(line, line.MastCount), TargetPoint(line));
            }
            RenderFeeds(line);
            RenderLooks(line, connected, broken);
            RenderCargo(line, connected);
            // A broken segment shows no beam (its packets hang frozen in the air).
            for (int k = 0; k < line.MastCount && k < line.Beams.Count && k < chain.NodeCount; k++)
            {
                bool open = chain.IsLinkOpen(k);
                if (line.Beams[k] != line.LinkBeam && line.Beams[k].gameObject.activeSelf != open) line.Beams[k].gameObject.SetActive(open);
            }
            // Living beam: rings spin, cores breathe, beams shimmer in width. Only near the viewer: beyond
            // LivingBeamRange the motion is below a pixel and cost three engine calls per mast and frame (QA-010).
            if (!NearViewer(line)) return;
            float time = Time.time;
            foreach (var ring in line.Rings) ring.Rotate(0, 90 * Time.deltaTime, 0, Space.Self);
            if (line.Motions.Count > 0)
            {
                // Fans and coils run while linked, lens petals and intake leaves open while cargo flows.
                var hopper = line.Chain.Hopper;
                deviceSignals[Buildings.BuildingRig.Always] = 1;
                deviceSignals[Buildings.BuildingRig.Power] = connected ? 1 : 0;
                deviceSignals[Buildings.BuildingRig.Work] = connected && !broken && !line.Chain.Blocked && line.Chain.LumpCount > 0 ? 1 : 0;
                deviceSignals[Buildings.BuildingRig.Fill] = hopper.Capacity > 0 ? (float)((double)hopper.Amount / hopper.Capacity) : 0;
                for (int m = 0; m < line.Motions.Count; m++) line.Motions[m].Step(Time.deltaTime, deviceSignals);
            }
            for (int i = 0; i < line.Cores.Count; i++) line.Cores[i].localScale = Vector3.one * (1 + .12f * Mathf.Sin(time * 4 + i) + .55f * Flash(line, line.Branch ? i + 1 : i));
            for (int i = 0; i < line.Beams.Count; i++)
            {
                var scale = line.Beams[i].localScale;
                float width = (line.Water ? WaterWidth : BeamWidth) * (1 + .08f * Mathf.Sin(time * 5 + i * 1.3f));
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
            // Indexed: the list is exposed as an interface, a foreach would box its enumerator every frame.
            var ports = rig.Ports;
            for (int p = 0; p < ports.Count; p++)
            {
                var port = ports[p];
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

        /// <summary>Signals handed to the device tables of one chain (shared, filled per chain).</summary>
        private readonly float[] deviceSignals = new float[Buildings.BuildingRig.Count];

        /// <summary>Renderers of the lower levels of detail of a model part (its children named Part__L1, Part__L2).</summary>
        private static Renderer[] LodCopies(Renderer part)
        {
            var copies = new List<Renderer>(2);
            foreach (Transform child in part.transform)
                if (child.name.StartsWith(part.name + "__L", StringComparison.Ordinal) && child.TryGetComponent(out Renderer r)) copies.Add(r);
            return copies.ToArray();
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
            if (beamFinish) Destroy(beamFinish);
            cargo?.Dispose();
        }
    }
}
