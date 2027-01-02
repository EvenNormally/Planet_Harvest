using System;
using System.Collections.Generic;
using System.Text;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Drones
{
    /// <summary>What a shown drone does right now, for its sounds (mining, courier and collection drones alike).</summary>
    internal struct HeardDrone
    {
        /// <summary>Building it belongs to and its number there: together they name it from frame to frame.</summary>
        public int Owner, Slot;
        public Vector3 Position;
        /// <summary>Stands on its legs (hangar pad, station pad, robot box) instead of flying.</summary>
        public bool Docked;
        /// <summary>Its mining beam is on.</summary>
        public bool Cutting;
        /// <summary>Ground speed, 0 … 1 (<see cref="DroneRig.FullSpeed"/>).</summary>
        public float Speed;
    }

    /// <summary>
    /// Scene side of the salvage drones (Plan §7). Host and solo simulate: the <see cref="IslandIndex"/> follows
    /// <see cref="VoxelPlanet.CellMined"/> in time slices and rebuilds after every full world state
    /// (<see cref="EarthMining.WorldLoads"/>), the <see cref="DroneFleetState"/> ticks every frame with one reused
    /// <see cref="DroneContext"/> (cuts go into the shared <see cref="ExcavationScheduler"/>), and the hangars follow the
    /// building ledger (level, launch point, switch, support; a vanished hangar turns its drone buffers into salvage
    /// capsules). A guest simulates nothing: it shows the compact <see cref="DroneView"/> list of the host. Every drone is
    /// one pooled scene object (<c>Drohne:&lt;hangar&gt;:&lt;slot&gt;</c>) with a simple cutting beam. All positions of the logic
    /// are planet-local; "up" is always radial.
    /// </summary>
    public sealed class DroneFleet : MonoBehaviour
    {
        /// <summary>How fast a guest's drone follows the received position (1/s).</summary>
        private const float GuestFollow = 10f;
        /// <summary>
        /// Launch point above the hangar's body height (m). A waiting drone stands on the raised lift there: body height 3.1 +
        /// 0.6 = 3.7 m, its soles 1.2 m below its centre (TowDrone.json, footDockedY), the pad at 0.62 + 1.88 = 2.5 m
        /// (Building_Hangar.json, Hebebuehne).
        /// </summary>
        private const float LaunchHeight = .6f;
        /// <summary>
        /// The same for a hangar on a construction deck: it stands upright to its site, up to 11° off the radial up of the
        /// drone, so the legs would reach into the pad. The drone waits above it.
        /// </summary>
        private const float DeckLaunchHeight = 1.5f;
        /// <summary>Park point above the elevator deck (m).</summary>
        private const float ParkHeight = 14f;
        /// <summary>Most drones shown (two hangars at the highest level).</summary>
        private const int MaxShown = 12;

        private EarthMining miner;
        private VoxelPlanet planet;
        private VoxelIslandGrid grid;
        private IslandIndex index;
        private BaseAnchors anchors;
        private readonly DroneContext context = new DroneContext();
        private SceneQueue queue;
        private SceneVeto veto;
        private SceneWorld world;

        // ---- hangars (host): ids registered in the state, their launch points and last support state
        private struct HangarSeen
        {
            public int Id;
            public Vector3 Home;
            public bool Supported;
            public int Level;
        }

        private readonly List<HangarSeen> hangars = new List<HangarSeen>(4);
        private readonly List<int> removals = new List<int>(4);
        private int seenLedger = -1, seenSites = -1, seenLoads = -1;
        private bool rebuildIndex, incompleteShown;

        // ---- guest views
        private readonly List<DroneView> guestViews = new List<DroneView>(MaxShown);

        // ---- display
        private sealed class Shown
        {
            public Transform Root, Beam;
            public Transform[] Rotors;
            public DroneRig Rig;
            public int Hangar = -1, Slot = -1;
            public Vector3 Local;
            public Vector3 Forward = Vector3.forward;
            public bool Placed, Visible, BeamOn, Docked;
        }

        private readonly List<Shown> shown = new List<Shown>(MaxShown);
        private Material finish;

        // ---- HUD cache (a line per hangar, rebuilt only when its inputs changed)
        private struct StatusCache
        {
            public int Id;
            public long Key;
            public string Text;
        }

        private readonly List<StatusCache> statuses = new List<StatusCache>(4);
        private readonly StringBuilder line = new StringBuilder(96);

        /// <summary>Drone logic (host state; on a guest it holds the guest's own world from before the join, unused).</summary>
        public DroneFleetState State { get; } = new DroneFleetState();

        /// <summary>Island index of the host; null on a guest.</summary>
        public IslandIndex Islands => Guest ? null : index;

        /// <summary>True if any drone is out (not resting) or holds material.</summary>
        public bool Active
        {
            get
            {
                for (int i = 0; i < State.Count; i++)
                {
                    var drone = State[i];
                    if (drone.Buffer.Amount > 0) return true;
                    if (drone.State != DroneState.Hangar && drone.State != DroneState.Idle && drone.State != DroneState.Parked) return true;
                }
                return false;
            }
        }

        private bool Guest => miner != null && miner.Crew != null && miner.Crew.IsGuest;

        // ------------------------------------------------------------------ setup

        /// <summary>Called once by <c>EarthMining.Start</c> after the buildings, before planner and crew.</summary>
        public void Initialize(EarthMining miner)
        {
            this.miner = miner ? miner : throw new ArgumentNullException(nameof(miner));
            planet = miner.Planet;
            finish = FieldProps.Finish();
            grid = new VoxelIslandGrid(planet.Data);
            anchors = new BaseAnchors(miner);
            anchors.Refresh();
            index = new IslandIndex(grid, anchors);
            queue = new SceneQueue(miner);
            veto = new SceneVeto(miner);
            world = new SceneWorld(planet);
            context.Islands = index;
            context.Grid = grid;
            context.Capsules = miner.Capsules;
            context.Freight = miner.Elevator.Freight;
            context.World = world;
            context.Jobs = queue;
            context.Veto = veto;
            context.Strata = planet.Strata;
            // Cached once: the foundation of a ground pad and reserved robot areas are never cut by drones.
            context.Protect = veto.Protects;
            planet.CellMined += OnCellMined;
            planet.CellRestored += OnCellRestored;
            miner.Elevator.PlatformSettled += OnPlatformSettled;
            seenLoads = miner.WorldLoads;
            SyncHangars(true);
        }

        private void OnDestroy()
        {
            if (planet)
            {
                planet.CellMined -= OnCellMined;
                planet.CellRestored -= OnCellRestored;
            }
            if (miner && miner.Elevator) miner.Elevator.PlatformSettled -= OnPlatformSettled;
            foreach (var item in shown) if (item.Root) Destroy(item.Root.gameObject);
            shown.Clear();
            if (finish) Destroy(finish);
        }

        private void OnCellMined(Vector3Int cell)
        {
            if (!Guest) index.NoteMined(cell, Time.time);
        }

        // A restored cell (load, back to solo) can join islands again: the index starts over once.
        private void OnCellRestored(Vector3Int cell) => rebuildIndex = true;

        // The platform sank and took what stood under its tower with it: the index starts from the new ground.
        private void OnPlatformSettled()
        {
            anchors.Refresh();
            if (!Guest) index.SetAnchors(anchors);
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Time this component's frame work took (frame benchmark, QA-010).</summary>
        public double LastFrameMs { get; private set; }

        /// <summary>Managed allocations of that frame work; counted only while the frame benchmark asks (FrameMeter).</summary>
        public int LastFrameAllocations { get; private set; }

        private void Update()
        {
            long started = global::PlanetHarvest.Core.FrameMeter.Begin();
            Tick();
            LastFrameMs = global::PlanetHarvest.Core.FrameMeter.End(started, out int allocated);
            LastFrameAllocations = allocated;
        }

        private void Tick()
        {
            if (!miner) return;
            if (Guest)
            {
                ShowGuest(Time.deltaTime);
                return;
            }
            if (miner.WorldLoads != seenLoads)
            {
                seenLoads = miner.WorldLoads;
                rebuildIndex = true;
            }
            if (rebuildIndex)
            {
                rebuildIndex = false;
                index.RebuildAll();
            }
            SyncHangars(false);
            UpdateHangarStates();
            if (miner.Elevator) State.SetParkPoint(ParkPoint());
            float now = Time.time;
            index.Step(IslandIndex.RecommendedFrameUnits, now);
            if (index.Incomplete != incompleteShown)
            {
                incompleteShown = index.Incomplete;
                if (incompleteShown) miner.Notify(UI.Localization.Text(DroneSettings.IndexIncompleteKey));
            }
            context.Now = now;
            State.Tick(Time.deltaTime, context);
            ShowHost();
        }

        private Vector3 ParkPoint()
        {
            Vector3 deck = planet.transform.InverseTransformPoint(miner.Elevator.transform.position);
            return deck + DroneFlight.Up(deck) * ParkHeight;
        }

        // ------------------------------------------------------------------ hangars

        /// <summary>
        /// Follows the ledger after a layout change (or a site change): registers every hangar with its level and launch
        /// point, removes vanished ones (their buffers become salvage capsules; a refused drop is retried next frame).
        /// </summary>
        private void SyncHangars(bool force)
        {
            var registry = miner.Buildings;
            if (!registry) return;
            var ledger = registry.Ledger;
            int sites = miner.Sites != null ? miner.Sites.Revision : -1;
            if (!force && removals.Count == 0 && ledger.Revision == seenLedger && sites == seenSites) return;
            seenLedger = ledger.Revision;
            seenSites = sites;
            veto.Rebuild(ledger, miner.Sites);
            for (int i = hangars.Count - 1; i >= 0; i--)
            {
                var building = ledger.Find(hangars[i].Id);
                if (building != null && building.Kind == BuildingKind.Hangar) continue;
                if (!removals.Contains(hangars[i].Id)) removals.Add(hangars[i].Id);
                hangars.RemoveAt(i);
            }
            for (int i = removals.Count - 1; i >= 0; i--)
                if (State.TryRemoveHangar(removals[i], miner.Capsules)) removals.RemoveAt(i);
            for (int i = 0; i < ledger.Count; i++)
            {
                var building = ledger[i];
                if (building.Kind != BuildingKind.Hangar || removals.Contains(building.Id)) continue;
                if (!TryHome(building, out var home)) continue;
                if (!State.SetHangar(building.Id, building.Level, home)) continue;
                int at = HangarAt(building.Id);
                if (at < 0)
                {
                    hangars.Add(new HangarSeen { Id = building.Id, Home = home, Supported = true, Level = building.Level });
                    continue;
                }
                var seen = hangars[at];
                seen.Home = home;
                seen.Level = building.Level;
                hangars[at] = seen;
            }
        }

        /// <summary>Support and switch of every hangar (cheap, every frame: support changes do not touch the revision).</summary>
        private void UpdateHangarStates()
        {
            var ledger = miner.Buildings ? miner.Buildings.Ledger : null;
            if (ledger == null) return;
            for (int i = 0; i < hangars.Count; i++)
            {
                var seen = hangars[i];
                var building = ledger.Find(seen.Id);
                if (building == null) continue;
                bool supported = building.Support != SupportState.Lost;
                State.SetHangarSupported(seen.Id, supported);
                State.SetHangarEnabled(seen.Id, !building.SwitchedOff && !building.Moving);
                if (supported == seen.Supported) continue;
                seen.Supported = supported;
                hangars[i] = seen;
                // K1: the fleet of a hangar without support parks at the elevator; said once per loss.
                if (!supported) miner.Notify(UI.Localization.Text(DroneSettings.HangarWithoutSupportKey));
            }
        }

        private bool TryHome(Building building, out Vector3 home)
        {
            home = default;
            if (miner.Sites == null || !miner.Sites.TryGet(building.Address.Site, out var site)) return false;
            Vector3 centre = SurfaceGrid.Centre(site, building.Address, building.Cells, building.Foot);
            home = centre + DroneFlight.Up(centre) * (BuildingModels.BodyHeight(building.Kind) +
                (building.OnDeck ? DeckLaunchHeight : LaunchHeight));
            return true;
        }

        private int HangarAt(int id)
        {
            for (int i = 0; i < hangars.Count; i++) if (hangars[i].Id == id) return i;
            return -1;
        }

        // ------------------------------------------------------------------ save, load, network

        /// <summary>Snapshot for the save and the join packet (host).</summary>
        public DroneFleetSnapshot Capture() => State.Capture(Time.time);

        /// <summary>
        /// Applies a validated fleet of a full world state (load, join, back to solo; call after the buildings). Host:
        /// the drones of the replaced world are dropped, the hangars are registered from the ledger first, then the
        /// saved drones and locks are restored and missing slots filled; drones of hangars that no longer exist turn
        /// their buffers into salvage capsules. The index starts over. Guest: only the display follows the snapshot.
        /// Null (older saves) = no drones.
        /// </summary>
        public void Restore(DroneFleetSnapshot saved) => Restore(saved, Guest);

        /// <summary>
        /// <see cref="Restore(DroneFleetSnapshot)"/> with the role of the applied state given by the caller
        /// (<c>ExpeditionCrew.Apply</c> knows whether it applies a guest state).
        /// </summary>
        public void Restore(DroneFleetSnapshot saved, bool asGuest)
        {
            if (!miner) return;
            float now = Time.time;
            if (asGuest)
            {
                guestViews.Clear();
                if (saved?.drones != null)
                    foreach (var drone in saved.drones)
                        if (drone != null && guestViews.Count < MaxShown) guestViews.Add(ViewOf(drone));
                ResetShown();
                return;
            }
            // The world is replaced: the old drones (and their buffers) belonged to it.
            State.Restore(null, now);
            for (int i = 0; i < hangars.Count; i++) State.TryRemoveHangar(hangars[i].Id, null);
            hangars.Clear();
            removals.Clear();
            SyncHangars(true);
            State.Restore(saved, now);
            SyncHangars(true);
            // Drones whose hangar is gone: their material goes into salvage capsules, nothing is lost.
            for (int i = State.Count - 1; i >= 0; i--)
            {
                if (i >= State.Count) continue;
                int hangar = State[i].Hangar;
                if (HangarAt(hangar) >= 0 || removals.Contains(hangar)) continue;
                if (!State.TryRemoveHangar(hangar, miner.Capsules)) removals.Add(hangar);
            }
            UpdateHangarStates();
            seenLoads = miner.WorldLoads;
            anchors.Refresh();
            index.SetAnchors(anchors);
            rebuildIndex = false;
            guestViews.Clear();
            ResetShown();
            statuses.Clear();
        }

        /// <summary>Guest: the host's drone list of the last update (validated; invalid entries are skipped).</summary>
        public void ApplyViews(List<DroneView> views)
        {
            guestViews.Clear();
            if (views == null) return;
            float reach = Mathf.Max(1, planet.Data.Radius) * 4;
            for (int i = 0; i < views.Count && guestViews.Count < MaxShown; i++)
            {
                var view = views[i];
                if (view.hangar <= 0 || view.slot >= DroneSettings.MaxDronesPerHangar || view.state > (byte)DroneState.Idle ||
                    view.target > (byte)DroneTargetKind.Capsule || !Near(view.position, reach) || !Near(view.aim, reach))
                    continue;
                guestViews.Add(view);
            }
        }

        /// <summary>The compact display list (host: from the logic; guest: the last received list).</summary>
        public void CaptureViews(List<DroneView> into)
        {
            if (into == null) return;
            if (Guest)
            {
                into.Clear();
                into.AddRange(guestViews);
                return;
            }
            State.CaptureViews(into);
        }

        /// <summary>Finale (F1): no new targets, cuts end, drones fly home with their buffers for the settlement.</summary>
        public void StopForFinale()
        {
            if (Guest) return;
            State.StopAll();
        }

        /// <summary>Material in all drone buffers (host).</summary>
        public long Holding(MaterialId material) => State.Holding(material);

        private static DroneView ViewOf(DroneSnapshot drone)
        {
            var kind = (DroneTargetKind)Mathf.Clamp(drone.target, 0, (int)DroneTargetKind.Capsule);
            var state = (DroneState)Mathf.Clamp(drone.state, 0, (int)DroneState.Idle);
            Vector3 aim = state == DroneState.Return ? drone.home : kind != DroneTargetKind.None ? drone.hover : drone.position;
            return new DroneView
            {
                hangar = drone.hangar, slot = (byte)Mathf.Clamp(drone.slot, 0, 255), state = (byte)state, target = (byte)kind,
                position = drone.position, aim = aim
            };
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool Near(Vector3 v, float reach) =>
            Finite(v.x) && Finite(v.y) && Finite(v.z) && v.sqrMagnitude <= reach * reach;

        // ------------------------------------------------------------------ HUD

        /// <summary>
        /// One localized line for the hangar <paramref name="buildingId"/> (e.g. "4 Drohnen · 2 bauen ab · 1 Rückstau ·
        /// 3 Inseln frei", with "Rest zu hart (H4)" or "Unerreichbar" when a rest in its radius is locked), "" if the
        /// hangar is unknown. Rebuilt only when its counts, the index or the locks changed.
        /// </summary>
        public string HangarStatus(int buildingId)
        {
            if (!miner || buildingId <= 0) return string.Empty;
            bool guest = Guest;
            int total = 0, mining = 0, backlog = 0, parked = 0, resting = 0;
            if (guest)
            {
                for (int i = 0; i < guestViews.Count; i++)
                {
                    var view = guestViews[i];
                    if (view.hangar != buildingId) continue;
                    Count((DroneState)view.state, ref total, ref mining, ref backlog, ref parked, ref resting);
                }
                if (total == 0) return string.Empty;
            }
            else
            {
                if (State.HangarLevel(buildingId) < 0) return string.Empty;
                for (int i = 0; i < State.Count; i++)
                    if (State[i].Hangar == buildingId)
                        Count(State[i].State, ref total, ref mining, ref backlog, ref parked, ref resting);
            }
            bool off = false;
            var building = miner.Buildings ? miner.Buildings.Ledger.Find(buildingId) : null;
            if (building != null) off = building.SwitchedOff;
            long key = total | (long)mining << 4 | (long)backlog << 8 | (long)parked << 12 | (long)resting << 16 | (off ? 1L << 20 : 0) |
                (guest ? 1L << 21 : 0) | (long)((int)UI.Localization.Language & 7) << 22;
            if (!guest)
                key ^= ((long)State.Revision << 25) ^ ((long)index.Generation << 40) ^ ((long)index.Released.Count << 52) ^
                    ((long)(Time.time / 5f) << 33);
            int at = -1;
            for (int i = 0; i < statuses.Count; i++) if (statuses[i].Id == buildingId) at = i;
            if (at >= 0 && statuses[at].Key == key) return statuses[at].Text;

            line.Clear();
            line.Append(UI.Localization.Format("drone.status.count", total));
            if (off) Part(UI.Localization.Text("drone.status.off"));
            if (mining > 0) Part(UI.Localization.Format("drone.status.mining", mining));
            if (backlog > 0) Part(UI.Localization.Format("drone.status.backlog", backlog));
            if (parked > 0) Part(UI.Localization.Text(DroneSettings.StateKey(DroneState.Parked)));
            if (!guest)
            {
                int hangar = HangarAt(buildingId);
                int level = Mathf.Max(0, State.HangarLevel(buildingId));
                Vector3 home = hangar >= 0 ? hangars[hangar].Home : Vector3.zero;
                int free = FreeIslands(home, level);
                if (free > 0) Part(UI.Localization.Format(free == 1 ? "drone.status.island" : "drone.status.islands", free));
                else if (mining == 0 && backlog == 0 && resting == total && !off) Part(UI.Localization.Text(DroneSettings.StateKey(DroneState.Idle)));
                string locked = LockText(home, level);
                if (locked != null) Part(locked);
            }
            string text = line.ToString();
            var entry = new StatusCache { Id = buildingId, Key = key, Text = text };
            if (at >= 0) statuses[at] = entry;
            else statuses.Add(entry);
            return text;
        }

        private void Part(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            line.Append(" · ").Append(text);
        }

        private static void Count(DroneState state, ref int total, ref int mining, ref int backlog, ref int parked, ref int resting)
        {
            total++;
            switch (state)
            {
                case DroneState.Mining: mining++; break;
                case DroneState.Backlog: backlog++; break;
                case DroneState.Parked: parked++; break;
                case DroneState.Hangar:
                case DroneState.Idle: resting++; break;
            }
        }

        /// <summary>Released islands within the hangar's search radius that are neither locked nor vetoed.</summary>
        private int FreeIslands(Vector3 home, int level)
        {
            float radius = DroneSettings.SearchRadius(level);
            bool limited = !float.IsInfinity(radius);
            float now = Time.time;
            int free = 0;
            var list = index.Released;
            for (int i = 0; i < list.Count; i++)
            {
                var info = list[i];
                if (limited && (info.Centroid - home).sqrMagnitude > radius * radius) continue;
                if (State.IsLocked(DroneTargetKind.Island, info.Id, now, level) || veto.Blocked(info)) continue;
                free++;
            }
            return free;
        }

        /// <summary>Text of the most telling lock within the hangar's radius: too hard (hardest class) before unreachable.</summary>
        private string LockText(Vector3 home, int level)
        {
            float radius = DroneSettings.SearchRadius(level);
            bool limited = !float.IsInfinity(radius);
            float now = Time.time;
            int hardest = 0;
            bool unreachable = false;
            var locks = State.Locks;
            for (int i = 0; i < locks.Count; i++)
            {
                var entry = locks[i];
                if (entry.Kind != DroneTargetKind.Island) continue;
                if (limited && ((Vector3)entry.Cell - home).sqrMagnitude > radius * radius) continue;
                if (entry.Reason == DroneLockReason.TooHard && level <= entry.Level) hardest = Mathf.Max(hardest, entry.Hardness);
                else if (entry.Reason == DroneLockReason.Unreachable && now < entry.Until) unreachable = true;
            }
            if (hardest > 0) return UI.Localization.Format(DroneSettings.LockKey(DroneLockReason.TooHard), hardest);
            return unreachable ? UI.Localization.Text(DroneSettings.LockKey(DroneLockReason.Unreachable)) : null;
        }

        // ------------------------------------------------------------------ display

        private void ShowHost()
        {
            int count = Mathf.Min(State.Count, MaxShown);
            Matrix4x4 toWorld = planet.transform.localToWorldMatrix;
            for (int i = 0; i < count; i++)
            {
                var drone = State[i];
                var item = Pooled(i, drone.Hangar, drone.Slot);
                item.Local = drone.Position;
                item.Placed = true;
                bool beam = drone.State == DroneState.Mining && drone.Job != null && drone.Job.Running;
                Vector3 beamEnd = beam ? (Vector3)drone.Job.Head + Vector3.one * .5f : Vector3.zero;
                Place(item, drone.State, drone.Aim, beam, beamEnd, toWorld);
            }
            HideFrom(count);
        }

        private void ShowGuest(float dt)
        {
            int count = Mathf.Min(guestViews.Count, MaxShown);
            Matrix4x4 toWorld = planet.transform.localToWorldMatrix;
            float follow = 1 - Mathf.Exp(-GuestFollow * Mathf.Max(0, dt));
            for (int i = 0; i < count; i++)
            {
                var view = guestViews[i];
                var item = Pooled(i, view.hangar, view.slot);
                item.Local = item.Placed ? Vector3.Lerp(item.Local, view.position, follow) : view.position;
                item.Placed = true;
                var state = (DroneState)view.state;
                // The guest has no cut: the beam points radially down onto the island below the hover point.
                bool beam = state == DroneState.Mining && view.target == (byte)DroneTargetKind.Island;
                Vector3 beamEnd = beam ? item.Local - DroneFlight.Up(item.Local) * (DroneSettings.HoverHeight + .5f) : Vector3.zero;
                Place(item, state, view.aim, beam, beamEnd, toWorld);
            }
            HideFrom(count);
        }

        private void Place(Shown item, DroneState state, Vector3 aim, bool beam, Vector3 beamEnd, Matrix4x4 toWorld)
        {
            bool visible = state != DroneState.Hangar;
            if (item.Visible != visible)
            {
                item.Visible = visible;
                item.Root.gameObject.SetActive(visible);
                item.Rig?.Reset();
            }
            item.Docked = state == DroneState.Idle;
            if (!visible) return;
            Vector3 up = DroneFlight.Up(item.Local);
            Vector3 heading = Vector3.ProjectOnPlane(aim - item.Local, up);
            if (heading.sqrMagnitude > .01f) item.Forward = heading.normalized;
            else item.Forward = Vector3.ProjectOnPlane(item.Forward, up).sqrMagnitude > 1e-4f
                ? Vector3.ProjectOnPlane(item.Forward, up).normalized : Vector3.ProjectOnPlane(Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward, up).normalized;
            Vector3 worldUp = toWorld.MultiplyVector(up).normalized;
            Vector3 worldForward = toWorld.MultiplyVector(item.Forward).normalized;
            Vector3 position = toWorld.MultiplyPoint3x4(item.Local);
            item.Root.SetPositionAndRotation(position, Quaternion.LookRotation(worldForward, worldUp));
            if (item.Rig != null)
            {
                // Ready at the hangar it stands on its legs; a full buffer or the way home carries a load; it cuts with the torch out.
                bool docked = state == DroneState.Idle, mining = state == DroneState.Mining;
                item.Rig.Step(Time.deltaTime, position, worldUp, !docked,
                    state == DroneState.Return || state == DroneState.Backlog, docked, mining, mining);
            }
            else if (item.Rotors != null)
            {
                var spin = Quaternion.AngleAxis(1440f * Time.deltaTime, Vector3.up);
                for (int r = 0; r < item.Rotors.Length; r++)
                    if (item.Rotors[r]) item.Rotors[r].localRotation *= spin;
            }
            if (item.BeamOn != beam)
            {
                item.BeamOn = beam;
                item.Beam.gameObject.SetActive(beam);
            }
            if (!beam) return;
            Vector3 end = toWorld.MultiplyPoint3x4(beamEnd);
            Vector3 span = end - position;
            float length = span.magnitude;
            if (length < .05f)
            {
                item.Beam.gameObject.SetActive(false);
                item.BeamOn = false;
                return;
            }
            item.Beam.SetPositionAndRotation(position + span * .5f, Quaternion.LookRotation(span / length, worldForward));
            item.Beam.localScale = new Vector3(.12f, .12f, length);
        }

        /// <summary>
        /// Traffic at hangar <paramref name="hangarId"/> for its model: a drone of it is in the air within
        /// <paramref name="radius"/> of <paramref name="world"/> (launching or landing), or waits docked above it. Host and
        /// guest read the same shown drones. No allocation.
        /// </summary>
        public void HangarTraffic(int hangarId, Vector3 world, float radius, out bool near, out bool docked)
        {
            near = docked = false;
            for (int i = 0; i < shown.Count; i++)
            {
                var item = shown[i];
                if (!item.Visible || item.Hangar != hangarId) continue;
                if (item.Docked) docked = true;
                else if ((item.Root.position - world).sqrMagnitude < radius * radius) near = true;
            }
        }

        /// <summary>Places in the pool for <see cref="Heard"/>.</summary>
        internal int HeardCount => shown.Count;

        /// <summary>The drone at a place of the pool as the sound hears it; false while none is shown there. No allocation.</summary>
        internal bool Heard(int index, out HeardDrone heard)
        {
            var item = shown[index];
            heard = default;
            if (!item.Visible || item.Hangar <= 0) return false;
            heard.Owner = item.Hangar;
            heard.Slot = item.Slot;
            heard.Position = item.Root.position;
            heard.Docked = item.Docked;
            heard.Cutting = item.BeamOn;
            heard.Speed = item.Docked ? 0 : item.Rig != null ? item.Rig.Signal(DroneRig.Speed) : 1;
            return true;
        }

        private Shown Pooled(int index, int hangar, int slot)
        {
            while (shown.Count <= index) shown.Add(CreateShown());
            var item = shown[index];
            if (item.Hangar != hangar || item.Slot != slot)
            {
                item.Hangar = hangar;
                item.Slot = slot;
                item.Placed = false;
                item.Root.name = "Drohne:" + hangar + ":" + slot;
            }
            return item;
        }

        private void HideFrom(int start)
        {
            for (int i = start; i < shown.Count; i++)
            {
                var item = shown[i];
                if (!item.Visible) continue;
                item.Visible = false;
                item.Placed = false;
                item.Root.gameObject.SetActive(false);
            }
        }

        private void ResetShown()
        {
            for (int i = 0; i < shown.Count; i++)
            {
                shown[i].Placed = false;
                shown[i].Hangar = shown[i].Slot = -1;
            }
        }

        private Shown CreateShown()
        {
            var root = new GameObject("Drohne").transform;
            root.SetParent(transform, false);
            var item = new Shown { Root = root };
            var models = miner.Elevator ? miner.Elevator.Models : null;
            var model = models ? models.Spawn(GameModel.TowDrone, root, finish) : null;
            if (model)
            {
                // The animator of the model would fight the code-driven rotors.
                foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
                var rotors = new List<Transform>(4);
                for (int r = 0; r < 4; r++)
                {
                    var rotor = ModelLibrary.Find(model, "Rotor" + r);
                    if (rotor) rotors.Add(rotor);
                }
                item.Rotors = rotors.ToArray();
                item.Rig = DroneRig.Create(model);
            }
            else
            {
                // Primitive fallback: body, four rotor discs and a hook.
                FieldProps.Part(root, "Rumpf", PrimitiveType.Cube, Vector3.zero, new Vector3(.9f, .3f, .9f), new Color(.95f, .55f, .2f), finish);
                item.Rotors = new Transform[4];
                for (int r = 0; r < 4; r++)
                {
                    var arm = new Vector3(r % 2 == 0 ? -.6f : .6f, .2f, r < 2 ? .6f : -.6f);
                    item.Rotors[r] = FieldProps.Part(root, "Rotor" + r, PrimitiveType.Cylinder, arm, new Vector3(.55f, .02f, .55f),
                        new Color(.2f, .25f, .3f), finish).transform;
                }
                FieldProps.Part(root, "Haken", PrimitiveType.Cylinder, new Vector3(0, -.35f, 0), new Vector3(.08f, .2f, .08f),
                    new Color(.3f, .9f, .8f), finish);
            }
            item.Beam = FieldProps.Part(transform, "Abbaustrahl", PrimitiveType.Cube, Vector3.zero, Vector3.one, new Color(.4f, 1f, .85f),
                ModelLibrary.Glow).transform;
            item.Beam.SetParent(root, true);
            item.Beam.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return item;
        }

        // ------------------------------------------------------------------ scene adapters (created once)

        /// <summary>Drone cuts go into the shared excavation budget.</summary>
        private sealed class SceneQueue : IDroneJobQueue
        {
            private readonly EarthMining miner;
            public SceneQueue(EarthMining miner) => this.miner = miner;
            public bool Enqueue(IExcavation job) => miner.Excavations && miner.Excavations.Enqueue(job);
        }

        /// <summary>
        /// Islands under a building (its footprint box, planet-local cells, rebuilt with the ledger) or touching a
        /// reserved robot area are never targets; the same areas and the foundations are protected cells for the cut.
        /// </summary>
        private sealed class SceneVeto : IIslandVeto
        {
            /// <summary>Depth below the foot (m) a building's box reaches (foundation and support probes).</summary>
            private const float Below = 6f;
            private readonly EarthMining miner;
            private readonly List<Vector3Int> mins = new List<Vector3Int>(16), maxs = new List<Vector3Int>(16);
            public readonly Predicate<Vector3Int> Protects;

            public SceneVeto(EarthMining miner)
            {
                this.miner = miner;
                Protects = Protected;
            }

            public void Rebuild(BuildingLedger ledger, BuildSites sites)
            {
                mins.Clear();
                maxs.Clear();
                if (ledger == null || sites == null) return;
                for (int i = 0; i < ledger.Count; i++)
                {
                    var building = ledger[i];
                    if (!sites.TryGet(building.Address.Site, out var site)) continue;
                    Vector3 centre = SurfaceGrid.Centre(site, building.Address, building.Cells, building.Foot);
                    Vector3 up = DroneFlight.Up(centre);
                    Vector3 forward = SurfaceGrid.Forward(site, building.Address.Turns);
                    Vector3 right = Vector3.Cross(up, forward);
                    Vector2 half = BuildingModels.Size(building.Kind) * .5f;
                    float top = BuildingModels.BodyHeight(building.Kind) + 1, bottom = building.Foundation + Below;
                    Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 corner = centre + right * ((k & 1) == 0 ? -half.x : half.x) + forward * ((k & 2) == 0 ? -half.y : half.y) +
                            up * ((k & 4) == 0 ? -bottom : top);
                        low = Vector3.Min(low, corner);
                        high = Vector3.Max(high, corner);
                    }
                    mins.Add(Vector3Int.FloorToInt(low) - Vector3Int.one);
                    maxs.Add(Vector3Int.FloorToInt(high) + Vector3Int.one);
                }
            }

            public bool Blocked(in IslandInfo island)
            {
                for (int i = 0; i < mins.Count; i++)
                    if (Overlap(island.Min, island.Max, mins[i], maxs[i])) return true;
                // Rock a robot still digs itself.
                Vector3 centre = (Vector3)(island.Min + island.Max + Vector3Int.one) * .5f;
                float radius = ((Vector3)(island.Max - island.Min + Vector3Int.one)).magnitude * .5f;
                for (var type = RobotFleet.Precision; type <= RobotFleet.Giant; type++)
                {
                    var fleet = miner.FleetOf(type);
                    for (int i = 0; fleet && i < fleet.Count; i++)
                        if (fleet.Robot(i).ClaimsNear(centre, radius)) return true;
                }
                return false;
            }

            private bool Protected(Vector3Int cell)
            {
                if (miner.IsKept(cell)) return true;
                for (var type = RobotFleet.Precision; type <= RobotFleet.Giant; type++)
                {
                    var fleet = miner.FleetOf(type);
                    for (int i = 0; fleet && i < fleet.Count; i++)
                        if (fleet.Robot(i).Claims(cell)) return true;
                }
                return false;
            }

            private static bool Overlap(Vector3Int aMin, Vector3Int aMax, Vector3Int bMin, Vector3Int bMax) =>
                aMin.x <= bMax.x && aMax.x >= bMin.x && aMin.y <= bMax.y && aMax.y >= bMin.y && aMin.z <= bMax.z && aMax.z >= bMin.z;
        }

        /// <summary>
        /// Route queries through the voxel grid (planet-local, no physics, works on unloaded ground). The untouched
        /// surface of the planet field is an upper bound of the terrain (mining only removes), so each sampled column is
        /// walked down from there to its first solid cell; a walk cut short by the budget keeps the higher value.
        /// </summary>
        private sealed class SceneWorld : IDroneWorld
        {
            private const float SampleSpacing = 4f, LineStep = .5f;
            private const int MaxSamples = 48, MaxColumnCells = 48, MaxLineSteps = 1200;
            private readonly VoxelPlanet planet;

            public SceneWorld(VoxelPlanet planet) => this.planet = planet;

            public float HighestTerrain(Vector3 from, Vector3 to)
            {
                Vector3 a = DroneFlight.Up(from), b = DroneFlight.Up(to);
                float angle = Vector3.Angle(a, b) * Mathf.Deg2Rad;
                float radius = Mathf.Max(from.magnitude, to.magnitude, 1);
                int samples = Mathf.Clamp(Mathf.CeilToInt(angle * radius / SampleSpacing) + 1, 2, MaxSamples);
                float highest = 0;
                for (int i = 0; i < samples; i++)
                {
                    Vector3 direction = Vector3.Slerp(a, b, i / (float)(samples - 1));
                    highest = Mathf.Max(highest, ColumnTop(direction));
                }
                return highest;
            }

            private float ColumnTop(Vector3 direction)
            {
                var data = planet.Data;
                var field = planet.Earth;
                float upper = (field != null ? field.SurfaceRadius(direction) : data.Radius) + 1;
                Vector3 n = direction.normalized;
                float floor = Mathf.Max(data.HeartRadius, upper - MaxColumnCells);
                for (float r = upper; r > floor; r -= 1f)
                    if (data.IsSolid(Vector3Int.FloorToInt(n * (r - .5f)))) return r;
                // Nothing solid within the walked part: the terrain lies lower, the walked bottom is a safe bound.
                return floor;
            }

            public bool LineClear(Vector3 from, Vector3 to)
            {
                var data = planet.Data;
                Vector3 span = to - from;
                float length = span.magnitude;
                int steps = Mathf.Clamp(Mathf.CeilToInt(length / LineStep), 1, MaxLineSteps);
                var last = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
                for (int i = 0; i <= steps; i++)
                {
                    var cell = Vector3Int.FloorToInt(from + span * (i / (float)steps));
                    if (cell == last) continue;
                    last = cell;
                    if (data.IsSolid(cell)) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// Anchor cells besides the heart: the foundation under a ground pad. The cell test is the mining protection. The
        /// ground under the cannon is no anchor any more (#531): it is mined like any other, and what is cut loose there
        /// is an island like anywhere else.
        /// </summary>
        private sealed class BaseAnchors : IIslandAnchors
        {
            private readonly EarthMining miner;
            private Vector3Int padMin, padMax;
            private bool hasPad;

            public BaseAnchors(EarthMining miner) => this.miner = miner;

            public void Refresh()
            {
                hasPad = false;
                var planet = miner.Planet;
                if (!planet) return;
                if (miner.BasePad && !miner.PadOnDeck)
                    hasPad = Box(planet.transform, miner.BasePad.transform, new Vector3(-2.6f, -16f, -2.6f), new Vector3(2.6f, 2.5f, 2.6f),
                        out padMin, out padMax);
            }

            private static bool Box(Transform planet, Transform frame, Vector3 low, Vector3 high, out Vector3Int min, out Vector3Int max)
            {
                Vector3 a = Vector3.positiveInfinity, b = Vector3.negativeInfinity;
                for (int k = 0; k < 8; k++)
                {
                    var corner = new Vector3((k & 1) == 0 ? low.x : high.x, (k & 2) == 0 ? low.y : high.y, (k & 4) == 0 ? low.z : high.z);
                    Vector3 local = planet.InverseTransformPoint(frame.TransformPoint(corner));
                    a = Vector3.Min(a, local);
                    b = Vector3.Max(b, local);
                }
                min = Vector3Int.FloorToInt(a);
                max = Vector3Int.FloorToInt(b);
                return true;
            }

            public bool MayAnchor(Vector3Int minCell, Vector3Int maxCell) => hasPad && Overlap(minCell, maxCell, padMin, padMax);

            public bool IsAnchor(Vector3Int cell) => hasPad && Inside(cell, padMin, padMax) && miner.IsFoundation(cell);

            private static bool Overlap(Vector3Int aMin, Vector3Int aMax, Vector3Int bMin, Vector3Int bMax) =>
                aMin.x <= bMax.x && aMax.x >= bMin.x && aMin.y <= bMax.y && aMax.y >= bMin.y && aMin.z <= bMax.z && aMax.z >= bMin.z;

            private static bool Inside(Vector3Int c, Vector3Int min, Vector3Int max) =>
                c.x >= min.x && c.y >= min.y && c.z >= min.z && c.x <= max.x && c.y <= max.y && c.z <= max.z;
        }
    }
}
