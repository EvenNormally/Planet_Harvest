using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// Scene side of the construction modules (plan §6, pattern of <see cref="BuildingRegistry"/>): owns the
    /// <see cref="ModuleLedger"/>, keeps one scene object per module (<c>Modul:&lt;entry id&gt;</c>, a
    /// <see cref="ModuleMarker"/> on the root, the colliders of <see cref="ModuleModels"/> as children) at the pose of
    /// <see cref="ModuleRules.Pose"/>, and offers the build API. Solo and host decide at once with <see cref="ModuleRules"/>;
    /// a guest sends the same request as an intent (<c>module_place</c>, <c>module_remove</c>) and the host decides with the
    /// same rules. Every refusal names exactly one localization key and its argument (<see cref="LastReason"/>,
    /// <see cref="LastArgument"/> and the message shown). Modules hold no material: the material balance never sees them.
    /// </summary>
    public sealed class ModuleRegistry : MonoBehaviour
    {
        /// <summary>Hits the aim ray looks at (<see cref="TryAim"/>).</summary>
        private const int AimHits = 64;
        /// <summary>Reach (metres) below a device foot within which it counts as standing on a deck (<see cref="Loads"/>).</summary>
        private const float DeviceDeckReach = .35f;

        private sealed class View
        {
            public int Id;
            public ModuleKind Kind;
            public ModuleAddress Address;
            public Transform Root;
            public int Seen;
            // Doors and the gate (#548): the leaves, how far they stand open and where they are going (-1 = not looked at yet).
            public Transform Leaf, SecondLeaf;
            public Collider[] LeafColliders;
            public float Open;
            public int Wanted = -1, Side = 1;
            public bool Solid = true;
        }

        /// <summary>Scene object name of the posts the kit sets by itself (<see cref="ModuleJoints"/>).</summary>
        public const string PostName = "Pfosten";

        private readonly Dictionary<int, View> views = new Dictionary<int, View>(64);
        private readonly List<ModuleJoint> joints = new List<ModuleJoint>(64), goneJoints = new List<ModuleJoint>(16);
        private readonly Dictionary<ModuleJoint, Transform> posts = new Dictionary<ModuleJoint, Transform>(64);
        private readonly HashSet<ModuleJoint> wanted = new HashSet<ModuleJoint>();
        private readonly List<int> stale = new List<int>(16);
        private readonly List<View> doors = new List<View>(16);
        private readonly List<DeckLoad> loads = new List<DeckLoad>(16);
        private readonly RaycastHit[] hits = new RaycastHit[AimHits];
        private EarthMining miner;
        /// <summary>Original surface of the planet for the height limit (cached: the preview checks every frame).</summary>
        private Func<Vector3, float> surfaceRadius;
        private Transform planet;
        private Material finish;
        private int shownRevision = -1, shownSites = -1, stamp, loadsFrame = -1;
        private string hopperKey, mastKey;
        /// <summary>Removals the local player asked for: their sound plays at the click, not when the part goes.</summary>
        private readonly Audio.RecentIds ownRemovals = new Audio.RecentIds();

        /// <summary>Parts taken down by others so far, and where the last one stood (sound).</summary>
        internal int GoneCount { get; private set; }
        internal Vector3 GoneAt { get; private set; }

        /// <summary>The standing modules (host state, replicated to guests).</summary>
        public ModuleLedger Ledger { get; } = new ModuleLedger();
        /// <summary>Changes with every change of the ledger (build, removal, load).</summary>
        public int Revision => Ledger.Revision;
        public int Count => Ledger.Count;
        /// <summary>Posts standing at the ends of the edge parts (display only; tests).</summary>
        public int PostCount => posts.Count;
        /// <summary>Localization key of the last refusal of a local call (null after a success) and its argument.</summary>
        public string LastReason { get; private set; }
        public object LastArgument { get; private set; }

        private EarthFreight Wallet => miner.Elevator.Freight;
        private BuildSites Sites => miner.Sites;
        private bool Guest => miner.Crew != null && miner.Crew.IsGuest;
        private BuildingLedger Buildings => miner.Buildings ? miner.Buildings.Ledger : null;

        // ------------------------------------------------------------------ setup

        internal void Initialize(EarthMining mining)
        {
            miner = mining ? mining : throw new ArgumentNullException(nameof(mining));
            planet = miner.Planet.transform;
            surfaceRadius = miner.Planet.Earth != null ? miner.Planet.Earth.SurfaceRadius : null;
            finish = Art.FieldProps.Finish();
            hopperKey = BuildingCatalog.TryGet("hopper", out var hopper) ? hopper.NameKey : "build.hopper";
            mastKey = BuildingCatalog.TryGet("mast", out var mast) ? mast.NameKey : "build.hopper";
            // Decks are ground for buildings, devices and the player's working level from now on.
            if (miner.Placement != null && Sites != null) miner.Placement.UseDecks(Ledger, Sites);
            Sync();
        }

        private void OnDestroy()
        {
            foreach (var pair in views)
                if (pair.Value.Root) Destroy(pair.Value.Root.gameObject);
            views.Clear();
            foreach (var pair in posts)
                if (pair.Value) Destroy(pair.Value.gameObject);
            posts.Clear();
            if (finish) Destroy(finish);
        }

        /// <summary>Main-thread time of this frame's work in milliseconds (frame benchmark and QA-011).</summary>
        public double LastFrameMs { get; private set; }

        private void Update()
        {
            long started = global::PlanetHarvest.Core.FrameMeter.Begin();
            if (miner && Sites != null && (Ledger.Revision != shownRevision || Sites.Revision != shownSites)) Sync();
            if (doors.Count > 0) MoveDoors();
            LastFrameMs = global::PlanetHarvest.Core.FrameMeter.End(started, out _);
        }

        // ------------------------------------------------------------------ load, join, network

        /// <summary>Every module packed for the save and the network (<see cref="ModuleLedger.Capture"/>; new array).</summary>
        public int[] Capture() => Ledger.Capture();

        /// <summary>Id the next module gets (saved as <c>nextModule</c>; always ≥ 1).</summary>
        public int NextId => Ledger.NextId;

        /// <summary>
        /// Applies validated modules of a save or the host (call after the build sites, before the buildings). Null or empty
        /// = none. Only views whose module changed are rebuilt.
        /// </summary>
        public void Restore(int[] packed, int nextId)
        {
            Ledger.Restore(packed ?? Array.Empty<int>(), nextId);
            if (miner) Sync();
        }

        // ------------------------------------------------------------------ scene objects

        /// <summary>Rebuilds what changed: new, removed or re-addressed modules; every pose again after a site change.</summary>
        private void Sync()
        {
            shownRevision = Ledger.Revision;
            if (Sites == null) return;
            bool sitesChanged = Sites.Revision != shownSites;
            shownSites = Sites.Revision;
            stamp++;
            var all = Ledger.All;
            for (int i = 0; i < all.Count; i++)
            {
                var module = all[i];
                views.TryGetValue(module.Id, out var view);
                if (view != null && view.Kind != module.Kind)
                {
                    if (view.Root) Destroy(view.Root.gameObject);
                    views.Remove(module.Id);
                    view = null;
                }
                bool fresh = view == null;
                if (fresh)
                {
                    view = CreateView(module);
                    views.Add(module.Id, view);
                }
                if (fresh || sitesChanged || view.Address != module.Address) Place(view, module);
                view.Address = module.Address;
                view.Seen = stamp;
            }
            stale.Clear();
            foreach (var pair in views)
                if (pair.Value.Seen != stamp) stale.Add(pair.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                var view = views[stale[i]];
                if (view.Root)
                {
                    if (!ownRemovals.Take(stale[i]))
                    {
                        GoneCount++;
                        GoneAt = view.Root.position;
                    }
                    RefreshGrass(view.Root.position);
                    Destroy(view.Root.gameObject);
                }
                views.Remove(stale[i]);
            }
            SyncPosts(sitesChanged);
            loadsFrame = -1;
            doors.Clear();
            foreach (var pair in views)
                if (pair.Value.Leaf) doors.Add(pair.Value);
        }

        // ------------------------------------------------------------------ doors and gates

        /// <summary>Doors and gates that stand in the world (tests).</summary>
        public int DoorCount => doors.Count;

        /// <summary>How far the door or gate of a module stands open (0 shut … 1 open; -1 for a part without a leaf).</summary>
        public float DoorOpen(int id) => views.TryGetValue(id, out var view) && view.Leaf ? view.Open : -1;

        /// <summary>
        /// Doors open for whoever stands near (<see cref="DoorRule"/>): the local player and every crew member this machine
        /// shows. Display and bodies only, derived on every machine from the poses; nothing is saved or sent. A door that is
        /// seen for the first time stands as it wants to at once and makes no sound.
        /// </summary>
        private void MoveDoors()
        {
            if (!miner) return;
            var crew = miner.Crew;
            bool local = miner.Location == Station.CrewLocation.Planet;
            Vector3 own = miner.transform.position;
            float seconds = Time.deltaTime;
            for (int i = 0; i < doors.Count; i++)
            {
                var door = doors[i];
                if (!door.Root || !door.Root.gameObject.activeInHierarchy) continue;
                Vector3 middle = door.Root.position + door.Root.up * DoorRule.Middle;
                bool open = door.Wanted > 0, wanted = false;
                Vector3 nearest = default;
                if (local && DoorRule.Wanted((own - middle).sqrMagnitude, door.Kind, open))
                {
                    wanted = true;
                    nearest = own;
                }
                for (int seat = 0; !wanted && crew && seat < Core.CrewRoster.MaxPlayers; seat++)
                {
                    var mate = crew.MemberAt(seat);
                    if (mate == null || !mate.Avatar || mate.Location != Station.CrewLocation.Planet) continue;
                    if (!DoorRule.Wanted((mate.Avatar.position - middle).sqrMagnitude, door.Kind, open)) continue;
                    wanted = true;
                    nearest = mate.Avatar.position;
                }
                int target = wanted ? 1 : 0;
                if (door.Wanted != target)
                {
                    bool first = door.Wanted < 0;
                    door.Wanted = target;
                    // a gate swings away from whoever comes; it keeps that way until it is shut again
                    if (wanted && door.Open <= 0) door.Side = DoorRule.SwingSide(door.Root.InverseTransformPoint(nearest).z);
                    if (first) door.Open = target;
                    else
                    {
                        bool gate = DoorRule.IsGate(door.Kind);
                        Audio.SoundBoard.PlayAt(wanted ? gate ? Audio.SoundId.KitGateOpen : Audio.SoundId.KitDoorOpen
                            : gate ? Audio.SoundId.KitGateClose : Audio.SoundId.KitDoorClose, middle);
                    }
                }
                else if (door.Open == target) continue;
                door.Open = DoorRule.Step(door.Open, wanted, seconds, door.Kind);
                ModuleModels.PoseLeaves(door.Kind, door.Leaf, door.SecondLeaf, door.Open, door.Side);
                bool solid = DoorRule.Solid(door.Kind, door.Open);
                if (solid == door.Solid) continue;
                door.Solid = solid;
                for (int c = 0; c < door.LeafColliders.Length; c++)
                    if (door.LeafColliders[c]) door.LeafColliders[c].enabled = solid;
            }
        }

        /// <summary>
        /// The posts at the ends of the edge parts (<see cref="ModuleJoints"/>): derived from the ledger, so host, guest and a
        /// loaded save show the same without any data of their own. Only posts that came, went or changed size are touched.
        /// </summary>
        private void SyncPosts(bool sitesChanged)
        {
            ModuleJoints.Collect(Ledger, joints);
            wanted.Clear();
            for (int i = 0; i < joints.Count; i++) wanted.Add(joints[i]);
            goneJoints.Clear();
            foreach (var pair in posts)
                if (!wanted.Contains(pair.Key)) goneJoints.Add(pair.Key);
            for (int i = 0; i < goneJoints.Count; i++)
            {
                if (posts[goneJoints[i]]) Destroy(posts[goneJoints[i]].gameObject);
                posts.Remove(goneJoints[i]);
            }
            var models = miner.Elevator ? miner.Elevator.Models : null;
            for (int i = 0; i < joints.Count; i++)
            {
                var joint = joints[i];
                bool fresh = !posts.TryGetValue(joint, out var root) || !root;
                if (fresh)
                {
                    root = new GameObject(PostName).transform;
                    root.SetParent(transform, false);
                    ModuleModels.BuildPost(joint.Tall, root, finish, models);
                    posts[joint] = root;
                }
                if (!fresh && !sitesChanged) continue;
                bool known = Sites.TryGet(joint.Site, out var site);
                root.gameObject.SetActive(known);
                if (!known) continue;
                ModuleJoints.Pose(site, joint, out Vector3 position, out Quaternion rotation);
                root.SetPositionAndRotation(planet.TransformPoint(position), planet.rotation * rotation);
            }
        }

        private View CreateView(Module module)
        {
            var root = new GameObject(ModuleModels.ObjectName(module.Entry)).transform;
            root.SetParent(transform, false);
            // Default layer: the colliders carry the player, block placements and take the aim ray.
            root.gameObject.AddComponent<ModuleMarker>().Id = module.Id;
            var models = miner.Elevator ? miner.Elevator.Models : null;
            var model = ModuleModels.Build(module.Kind, root, finish, models, true);
            var view = new View { Id = module.Id, Kind = module.Kind, Root = root };
            if (DoorRule.Moves(module.Kind))
            {
                view.Leaf = model.Find(ModuleModels.Leaf);
                view.SecondLeaf = model.Find(ModuleModels.SecondLeaf);
                if (view.Leaf)
                {
                    var found = new List<Collider>(4);
                    view.Leaf.GetComponentsInChildren(true, found);
                    if (view.SecondLeaf) found.AddRange(view.SecondLeaf.GetComponentsInChildren<Collider>(true));
                    view.LeafColliders = found.ToArray();
                }
            }
            return view;
        }

        private void Place(View view, Module module)
        {
            if (!Sites.TryGet(module.Address.Site, out var site))
            {
                view.Root.gameObject.SetActive(false);
                return;
            }
            ModuleRules.Pose(site, module.Address, module.Entry, out Vector3 position, out Quaternion rotation);
            view.Root.gameObject.SetActive(true);
            view.Root.SetPositionAndRotation(planet.TransformPoint(position), planet.rotation * rotation);
            RefreshGrass(view.Root.position);
            // Plants in the footprint give way without a yield (host; guests get the list).
            float width = Mathf.Max(module.Entry.Cells.x, module.Entry.Cells.y) * SurfaceGrid.CellSize;
            if (miner) miner.ClearPlants(view.Root.position, Mathf.Max(1, width * .5f + .5f));
        }

        /// <summary>Around a part: the largest one is the 8 × 8 m platform.</summary>
        private const float GrassReach = 12;

        /// <summary>A deck lying on the ground covers the grass below it; the grass returns when the part goes.</summary>
        private void RefreshGrass(Vector3 world)
        {
            var landscape = miner ? miner.Landscape : null;
            if (landscape && landscape.Grass) landscape.Grass.Invalidate(world, GrassReach);
        }

        /// <summary>Scene object of a module (root with the marker), or null.</summary>
        public Transform RootOf(int id) => views.TryGetValue(id, out var view) ? view.Root : null;

        // ------------------------------------------------------------------ queries

        /// <summary>
        /// Context of a check: completed contracts and the height limit (muzzle at landing height or original ground,
        /// 0 = unknown, no limit).
        /// </summary>
        public ModuleWorld World() => new ModuleWorld
        {
            CompletedContracts = Wallet.CompletedContracts, TopRadius = miner.Elevator ? miner.Elevator.TopRadius : 0,
            SurfaceRadius = surfaceRadius, HeartRadius = miner.Planet.Earth != null ? miner.Planet.Earth.PlanetHeartRadius : 0
        };

        /// <summary>Checks a module without changing anything (ghost, guest preview, host decision). No allocation.</summary>
        public ModuleCheck Check(in ModuleQuery query) => ModuleRules.Check(query, Ledger, Buildings, Sites, Wallet, World());

        /// <summary>
        /// Module id of a collider (its own or one of its model parts), 0 for anything else.
        /// </summary>
        public int ModuleOf(Collider collider)
        {
            if (!collider) return 0;
            var marker = collider.GetComponentInParent<ModuleMarker>();
            return marker && Ledger.Find(marker.Id) != null ? marker.Id : 0;
        }

        /// <summary>
        /// The module whose collider is the nearest hit of a world ray within <paramref name="reach"/> (anything else in
        /// front hides it). <paramref name="skip"/> (the preview ghost) is ignored. No allocation.
        /// </summary>
        public bool TryAim(Ray ray, float reach, out int id, Transform skip = null)
        {
            id = 0;
            int count = Physics.RaycastNonAlloc(ray, hits, reach, ~Planets.Placement.PhysicsLayers.SeeThrough, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Collider best = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || (skip && hit.collider.transform.IsChildOf(skip))) continue;
                nearest = hit.distance;
                best = hit.collider;
            }
            id = ModuleOf(best);
            return id > 0;
        }

        /// <summary>
        /// The deck top directly under a world point (at most <paramref name="reach"/> below it): site and level. False when
        /// there is none (<see cref="DeckGround.DeckAt"/>).
        /// </summary>
        public bool DeckUnder(Vector3 world, float reach, out int site, out int level)
        {
            site = -1;
            level = 0;
            var decks = miner && miner.Placement != null ? miner.Placement.Decks : null;
            return decks != null && decks.DeckAt(planet.InverseTransformPoint(world), reach, out site, out level);
        }

        /// <summary>
        /// Everything standing on a deck, recomputed at most once per frame and only when asked (removal, demolish marking):
        /// grid buildings with <see cref="Building.OnDeck"/> and the hoppers and masts whose foot rests on a deck top. The
        /// list is reused (no allocation).
        /// </summary>
        public IReadOnlyList<DeckLoad> Loads
        {
            get
            {
                if (loadsFrame != Time.frameCount) RefreshLoads();
                return loads;
            }
        }

        private void RefreshLoads()
        {
            loadsFrame = Time.frameCount;
            loads.Clear();
            if (!miner || Sites == null) return;
            var buildings = Buildings;
            if (buildings != null)
                for (int i = 0; i < buildings.Count; i++)
                {
                    var building = buildings[i];
                    if (!building.OnDeck) continue;
                    loads.Add(new DeckLoad
                    {
                        Site = building.Address.Site, Cells = building.Occupied, Level = building.DeckLevel, NameKey = building.Entry.NameKey
                    });
                }
            var beams = miner.Beams;
            if (!beams || Ledger.Count == 0 || miner.Placement?.Decks == null) return;
            var lines = beams.Lines;
            var catalog = miner.Placement.Catalog;
            float hopperRadius = catalog.Footprint(PlaceableKind.BeamHopper).Radius;
            float mastRadius = catalog.Footprint(PlaceableKind.TractorMast).Radius;
            for (int l = 0; l < lines.Count; l++)
                for (int n = 0; n < lines[l].NodeCount; n++)
                {
                    Vector3 foot = lines[l].NodeLocal(n);
                    if (!miner.Placement.Decks.DeckAt(foot + foot.normalized * .05f, DeviceDeckReach, out int site, out int level) ||
                        !Sites.TryGet(site, out var frame))
                        continue;
                    float radius = n == 0 ? hopperRadius : mastRadius;
                    Vector2 plane = SurfaceGrid.PlanePoint(frame, foot);
                    float cell = SurfaceGrid.CellSize;
                    int x0 = Mathf.FloorToInt((plane.x - radius) / cell), x1 = Mathf.FloorToInt((plane.x + radius) / cell);
                    int y0 = Mathf.FloorToInt((plane.y - radius) / cell), y1 = Mathf.FloorToInt((plane.y + radius) / cell);
                    loads.Add(new DeckLoad
                    {
                        Site = site, Cells = new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1), Level = level, NameKey = n == 0 ? hopperKey : mastKey
                    });
                }
        }

        /// <summary>
        /// Why module <paramref name="id"/> cannot be removed now (key; <paramref name="argument"/> = the localized name of
        /// what it carries), or null (<see cref="ModuleRules.LockReason"/>). For the demolish marking.
        /// </summary>
        public string LockReason(int id, out object argument)
        {
            string reason = ModuleRules.LockReason(id, Ledger, Loads, out argument);
            if (reason != null && argument is string key) argument = UI.Localization.Text(key);
            return reason;
        }

        // ------------------------------------------------------------------ build and remove (local API)

        /// <summary>
        /// Builds (solo, host) or asks the host (guest; true = sent, the answer arrives as a notice). A guest sends the
        /// address of its preview; the host refuses a different result with <c>place.gridChanged</c> and books nothing.
        /// </summary>
        public bool TryPlace(in ModuleQuery query, out ModuleCheck check)
        {
            if (Guest)
            {
                check = Check(query);
                if (!check.Valid) return Refuse(miner.RiderId, check.Reason, check.Argument);
                miner.Crew.RequestModule(query, check.Address);
                return Accept();
            }
            return PlaceFor(query, miner.RiderId, out check) > 0;
        }

        /// <summary>Dismantles a module (100 % refund). Guest: asks the host. A deck that carries something is refused.</summary>
        public bool TryRemove(int id)
        {
            if (Guest)
            {
                if (Ledger.Find(id) == null) return Refuse(miner.RiderId, "place.gridChanged", null);
                string locked = LockReason(id, out object argument);
                if (locked != null) return Refuse(miner.RiderId, locked, argument);
                ownRemovals.Note(id);
                miner.Crew.RequestModuleAction("module_remove", id);
                return Accept();
            }
            ownRemovals.Note(id);
            return RemoveFor(id, miner.RiderId);
        }

        // ------------------------------------------------------------------ host decisions (solo, host, guest intents)

        /// <summary>Host: builds a module for crew member <paramref name="owner"/>; returns its id or 0 (reason reported).</summary>
        internal int PlaceFor(in ModuleQuery query, int owner, out ModuleCheck check)
        {
            if (Guest) { check = default; Refuse(owner, "place.hostOnly", null); return 0; }
            check = Check(query);
            if (!check.Valid)
            {
                Refuse(owner, check.Reason ?? "place.blocked", check.Argument);
                return 0;
            }
            if (!ModuleRules.Place(check, query.Kind, Ledger, Sites, Wallet, out int id))
            {
                Refuse(owner, "place.blocked", null);
                return 0;
            }
            Sync();
            Report(owner, "construct.placed", UI.Localization.Text(ConstructionCatalog.Get(query.Kind).NameKey));
            Accept(owner);
            return id;
        }

        /// <summary>Host: dismantles module <paramref name="id"/> for crew member <paramref name="owner"/> (100 % refund, once).</summary>
        internal bool RemoveFor(int id, int owner)
        {
            var module = Ledger.Find(id);
            if (module == null) return Refuse(owner, "place.gridChanged", null);
            string name = UI.Localization.Text(module.Entry.NameKey);
            if (!ModuleRules.Remove(id, Ledger, Buildings, Sites, Loads, Wallet, out int refund, out string reason, out object argument))
            {
                if (reason == "construct.carries" && argument is string key) argument = UI.Localization.Text(key);
                return Refuse(owner, reason ?? "place.blocked", argument);
            }
            Sync();
            Report(owner, "construct.removed", name, refund);
            return Accept(owner);
        }

        /// <summary>Host: whether an eye is within <paramref name="reach"/> of a module's origin (guest intents).</summary>
        internal bool InReach(int id, Vector3 eye, float reach)
        {
            var module = Ledger.Find(id);
            if (module == null || !Sites.TryGet(module.Address.Site, out var site)) return false;
            ModuleRules.Pose(site, module.Address, module.Entry, out Vector3 position, out _);
            ModuleRules.Bounds(module.Entry, out Vector3 min, out Vector3 max);
            float half = Mathf.Max((max - min).magnitude * .5f, 0);
            return Vector3.Distance(eye, planet.TransformPoint(position)) - half <= reach;
        }

        // ------------------------------------------------------------------ messages

        private bool Refuse(int owner, string key, object argument)
        {
            if (owner == miner.RiderId)
            {
                LastReason = key;
                LastArgument = argument;
            }
            miner.Report(owner, key, argument);
            return false;
        }

        private bool Accept(int owner = -1)
        {
            if (owner < 0 || owner == miner.RiderId)
            {
                LastReason = null;
                LastArgument = null;
            }
            return true;
        }

        private void Report(int owner, string key, object a = null, object b = null) => miner.Report(owner, key, a, b);
    }
}
