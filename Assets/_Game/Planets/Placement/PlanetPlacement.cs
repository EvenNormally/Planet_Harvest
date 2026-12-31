using System;
using System.Collections.Generic;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>Terrain rays of one voxel planet through the physics scene (terrain layer only).</summary>
    public sealed class PlanetGround : IPlacementGround
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[64];
        private readonly VoxelPlanet planet;

        public PlanetGround(VoxelPlanet planet) => this.planet = planet;

        public bool Cast(Vector3 origin, Vector3 direction, float distance, out float hitDistance, out Vector3 normal)
        {
            if (CastPhysics(origin, direction, distance, out hitDistance, out normal)) return true;
            // Streamed worlds: the ray may cross chunks that are not meshed (far from every player). Mesh them and retry,
            // so a machine's ground check never mistakes "not loaded" for "no ground".
            if (planet && planet.Streaming && planet.EnsureLoadedAlong(origin, direction, distance))
                return CastPhysics(origin, direction, distance, out hitDistance, out normal);
            return false;
        }

        private bool CastPhysics(Vector3 origin, Vector3 direction, float distance, out float hitDistance, out Vector3 normal)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, Hits, distance, GroundLayer.GroundMask, QueryTriggerInteraction.Ignore);
            hitDistance = float.MaxValue;
            normal = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance >= hitDistance || Hits[i].collider.GetComponentInParent<VoxelPlanet>() != planet) continue;
                hitDistance = Hits[i].distance;
                normal = Hits[i].normal;
            }
            return hitDistance < float.MaxValue;
        }
    }

    /// <summary>
    /// Scene side of placement for one planet: the terrain sampler, the overlap test against buildings, vehicles,
    /// players and solid decoration, and the protected zones (foundation of a ground pad). Systems build their requests
    /// here and add their own rules (chain range, unlocks). Host and guest share the same instance type, so a guest
    /// preview and the host decision run the same code on the same synchronised terrain.
    /// </summary>
    public sealed class PlanetPlacement
    {
        private static readonly Collider[] Overlaps = new Collider[64];
        private readonly List<Func<Vector3, bool>> zones = new List<Func<Vector3, bool>>();
        private readonly List<Func<PlacementResult, PlacementFootprint, PlacementResult>> rules =
            new List<Func<PlacementResult, PlacementFootprint, PlacementResult>>(4);
        private readonly Func<PlacementResult, PlacementFootprint, PlacementResult> zoneRule, overlapRule, extraRule;
        private Func<PlacementResult, PlacementResult> extra;
        private Transform ignore;
        private bool skipModules;

        public VoxelPlanet Planet { get; }
        /// <summary>Terrain only (elevator, decoration, vehicles, robots): blind to the construction decks.</summary>
        public IPlacementGround Ground { get; }
        /// <summary>
        /// Ground of things built by the player that may stand on decks (hoppers, masts, buildings, their support and
        /// sinking, the build preview): the decks of the construction kit over <see cref="Ground"/>
        /// (<see cref="Construction.DeckGround"/>). Equals <see cref="Ground"/> until <see cref="UseDecks"/> is called.
        /// </summary>
        public IPlacementGround BuildGround { get; private set; }
        /// <summary>The deck ground of <see cref="UseDecks"/> (deck under a point), or null.</summary>
        public Construction.DeckGround Decks { get; private set; }
        public PlacementCatalog Catalog { get; }
        /// <summary>Optional water test (lake): true if a world point lies in water.</summary>
        public Func<Vector3, bool> Water { get; set; }

        public PlanetPlacement(VoxelPlanet planet, PlacementCatalog catalog)
        {
            Planet = planet;
            Ground = new PlanetGround(planet);
            BuildGround = Ground;
            Catalog = catalog ? catalog : PlacementCatalog.Defaults;
            zoneRule = Zones;
            overlapRule = (r, f) => Overlap(r, f, ignore, skipModules);
            extraRule = (r, f) => extra(r);
        }

        /// <summary>
        /// Makes the decks of the construction modules standing ground for <see cref="BuildGround"/> (call once the module
        /// ledger and the build sites exist). The terrain-only <see cref="Ground"/> stays as it is.
        /// </summary>
        public void UseDecks(Construction.ModuleLedger modules, BuildSites sites)
        {
            if (modules == null || sites == null) return;
            var planetTransform = Planet ? Planet.transform : null;
            Decks = new Construction.DeckGround(Ground, modules, sites,
                () => planetTransform ? planetTransform.localToWorldMatrix : Matrix4x4.identity);
            BuildGround = Decks;
        }

        /// <summary>Adds a protected zone (world point → protected). Checked at the centre and the footprint corners.</summary>
        public void Protect(Func<Vector3, bool> zone) => zones.Add(zone);

        public bool IsProtected(Vector3 world)
        {
            foreach (var zone in zones) if (zone(world)) return true;
            return false;
        }

        private readonly List<Func<Vector3, bool>> kept = new List<Func<Vector3, bool>>();

        /// <summary>Area kept free of buildings and decoration (platform, bridge), but not protected from mining.</summary>
        public void Keep(Func<Vector3, bool> area) => kept.Add(area);

        public bool IsKept(Vector3 world)
        {
            foreach (var area in kept) if (area(world)) return true;
            return false;
        }

        /// <summary>Request for a planet-local target (network and save convention) and yaw.</summary>
        public PlacementRequest Request(PlaceableKind kind, Vector3 worldTarget, float yaw, Vector3 hitNormal = default,
            Vector3 viewer = default, float maxReach = 0) => new PlacementRequest
        {
            Footprint = Catalog.Footprint(kind),
            Target = worldTarget,
            HitNormal = hitNormal,
            PlanetCentre = Planet.transform.position,
            ReferenceForward = Planet.transform.forward,
            Yaw = yaw,
            Viewer = viewer,
            MaxReach = maxReach
        };

        /// <summary>
        /// Full check: terrain, slope and foundation, then overlap, protected zones and water, then the caller's
        /// own rule (may be null). <paramref name="ignore"/> excludes the colliders of one object (re-placing).
        /// <paramref name="decks"/> probes <see cref="BuildGround"/> (decks count as ground: hoppers and masts);
        /// <paramref name="ignoreModules"/> leaves the construction modules out of the overlap test (grid buildings: the
        /// module ledger decides their volumes). Both false = the terrain-only check as before.
        /// </summary>
        public PlacementResult Evaluate(in PlacementRequest request, Func<PlacementResult, PlacementResult> extraCheck = null,
            Transform ignored = null, bool checkOverlap = true, bool decks = false, bool ignoreModules = false)
        {
            extra = extraCheck;
            ignore = ignored;
            skipModules = ignoreModules;
            rules.Clear();
            rules.Add(zoneRule);
            if (checkOverlap) rules.Add(overlapRule);
            if (extraCheck != null) rules.Add(extraRule);
            Physics.SyncTransforms();
            var result = PlacementService.Evaluate(request, decks ? BuildGround : Ground, rules);
            extra = null;
            ignore = null;
            skipModules = false;
            return result;
        }

        /// <summary>
        /// Scene check of an object at a fixed pose without any ground probe (a building on a deck): protected zones, water
        /// and overlap with players, vehicles, buildings and decoration (construction modules are left to the module
        /// ledger). Returns the localization key or null. No allocation.
        /// </summary>
        public string Obstruction(Pose pose, PlacementFootprint footprint, Transform ignored = null)
        {
            if (footprint == null) return null;
            var result = new PlacementResult { Valid = true, Pose = pose };
            result = Zones(result, footprint);
            if (!result.Valid) return result.Reason ?? "place.blocked";
            Physics.SyncTransforms();
            result = Overlap(result, footprint, ignored, true);
            return result.Valid ? null : result.Reason ?? "place.blocked";
        }

        private PlacementResult Zones(PlacementResult result, PlacementFootprint footprint)
        {
            Vector2 half = footprint.Shape == FootprintShape.Circle ? Vector2.one * footprint.Radius * .7f : footprint.Size * .5f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 local = i == 4 ? Vector3.zero : new Vector3(i % 2 == 0 ? -half.x : half.x, 0, i < 2 ? -half.y : half.y);
                Vector3 point = result.Pose.position + result.Pose.rotation * local;
                if (IsProtected(point - result.Up * .3f)) return result.Reject("place.protected");
                if (footprint.Shape != FootprintShape.Circle && IsKept(point)) return result.Reject("place.protected");
                if (Water != null && Water(point)) return result.Reject("place.water");
            }
            return result;
        }

        private static PlacementResult Overlap(PlacementResult result, PlacementFootprint footprint, Transform ignore, bool ignoreModules)
        {
            Vector2 size = footprint.Shape == FootprintShape.Circle ? Vector2.one * footprint.Size.x * .8f : footprint.Size;
            Vector3 half = new Vector3(Mathf.Max(.1f, size.x * .5f - .05f), footprint.BodyHeight * .5f, Mathf.Max(.1f, size.y * .5f - .05f));
            Vector3 centre = result.Pose.position + result.Up * (half.y + .25f);
            int count = Physics.OverlapBoxNonAlloc(centre, half, Overlaps, result.Pose.rotation, GroundLayer.BlockerMask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = Overlaps[i];
                if (hit.GetComponentInParent<VoxelPlanet>()) continue;
                if (ignore && hit.transform.IsChildOf(ignore)) continue;
                if (ignoreModules && hit.GetComponentInParent<Construction.ModuleMarker>()) continue;
                return result.Reject(hit.attachedRigidbody && hit.attachedRigidbody.GetComponent<Player.RadialPlayer>()
                    ? "place.player" : "place.blocked");
            }
            return result;
        }

        /// <summary>
        /// Outermost terrain point below a planet-local direction (world point and normal); false over a hole.
        /// </summary>
        public bool Surface(Vector3 localDirection, out Vector3 point, out Vector3 normal)
        {
            Vector3 up = Planet.transform.TransformDirection(localDirection.normalized);
            float extent = Planet.Earth != null ? Planet.Earth.Extent + 4 : 80;
            Vector3 origin = Planet.transform.position + up * extent;
            bool hit = Ground.Cast(origin, -up, extent, out float distance, out normal);
            point = origin - up * distance;
            return hit;
        }

        /// <summary>
        /// Site for an object the game places itself (base pad, pump, parked vehicles, base decoration): tries the
        /// planet-local direction, then rings of eight candidates up to <paramref name="search"/> metres around it.
        /// Returns the first valid result; otherwise the first candidate with ground (Valid = false, pose usable).
        /// </summary>
        public PlacementResult Site(PlaceableKind kind, Vector3 localDirection, Vector3 referenceForward, float yaw = 0,
            float search = 4, Func<PlacementResult, PlacementResult> extraCheck = null, Transform ignored = null, bool checkOverlap = true)
        {
            var fallback = PlacementResult.Invalid("place.noGround");
            bool haveFallback = false;
            Vector3 centre = localDirection.normalized;
            if (Surface(centre, out var bare, out _))
                fallback.Pose = new Pose(bare, PlacementService.Frame(bare, Planet.transform.position, referenceForward, yaw));
            Vector3 tangent = Vector3.Cross(centre, Mathf.Abs(centre.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 bitangent = Vector3.Cross(centre, tangent);
            float radius = Planet.Earth != null ? Planet.Earth.Radius : 48;
            for (float ring = 0; ring <= search + 1e-3f; ring += 1.5f)
            {
                int count = ring == 0 ? 1 : 8;
                for (int i = 0; i < count; i++)
                {
                    float angle = i * Mathf.PI * 2 / count;
                    Vector3 direction = (centre * radius + (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * ring).normalized;
                    if (!Surface(direction, out var point, out var normal)) continue;
                    var request = Request(kind, point, yaw, normal);
                    request.ReferenceForward = referenceForward;
                    var result = Evaluate(request, extraCheck, ignored, checkOverlap);
                    if (result.Valid) return result;
                    if (!haveFallback && result.Contacts > 0) { fallback = result; haveFallback = true; }
                }
            }
            return fallback;
        }

        /// <summary>How far above a candidate the ground ray of <see cref="SiteNear"/> starts, and how far below it still finds ground (m).</summary>
        public const float NearAbove = 1.5f, NearBelow = 6;

        /// <summary>
        /// Site beside a world point at that point's own height: a cave, a tunnel or a pit count as the ground they are,
        /// where <see cref="Site"/> would take the outermost terrain far above (QA-035). Tries the point, then rings of
        /// eight candidates up to <paramref name="search"/> metres around it; a candidate behind rock (no free line from
        /// <paramref name="world"/>) is left out. Returns the first valid result; otherwise the first candidate with ground
        /// under its whole footprint (Valid = false, pose usable), otherwise "place.noGround" without contacts.
        /// </summary>
        public PlacementResult SiteNear(PlaceableKind kind, Vector3 world, Vector3 referenceForward, float search = 4,
            Func<PlacementResult, PlacementResult> extraCheck = null, Transform ignored = null)
        {
            var fallback = PlacementResult.Invalid("place.noGround");
            bool haveFallback = false;
            Vector3 centre = Planet.transform.position;
            Vector3 up = world - centre;
            if (up.sqrMagnitude < 1e-6f) return fallback;
            up.Normalize();
            Vector3 tangent = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 bitangent = Vector3.Cross(up, tangent);
            for (float ring = 0; ring <= search + 1e-3f; ring += 1.5f)
            {
                int count = ring == 0 ? 1 : 8;
                for (int i = 0; i < count; i++)
                {
                    float angle = i * Mathf.PI * 2 / count;
                    Vector3 offset = (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * ring;
                    // Rock between the point and the candidate: that place belongs to another cavity or lies in the wall.
                    if (ring > 0 && Ground.Cast(world, offset / ring, ring, out _, out _)) continue;
                    Vector3 from = world + offset;
                    Vector3 down = (centre - from).normalized;
                    if (!Ground.Cast(from - down * NearAbove, down, NearAbove + NearBelow, out float distance, out var normal)) continue;
                    var request = Request(kind, from + down * (distance - NearAbove), 0, normal);
                    request.ReferenceForward = referenceForward;
                    var result = Evaluate(request, extraCheck, ignored);
                    if (result.Valid) return result;
                    if (!haveFallback && result.Contacts > 0 && result.Contacts == result.Samples) { fallback = result; haveFallback = true; }
                }
            }
            return fallback;
        }

        /// <summary>Planet-local point (save and network convention) of a world point and back.</summary>
        public Vector3 ToLocal(Vector3 world) => Planet.transform.InverseTransformPoint(world);
        public Vector3 ToWorld(Vector3 local) => Planet.transform.TransformPoint(local);
    }
}
