using System;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// What the player (or a guest's intent) asks for: a grid building at an aimed ground point. Planet-local vectors
    /// (save and network convention).
    /// </summary>
    public struct BuildQuery
    {
        public BuildingKind Kind;
        /// <summary>Aimed ground point (planet-local). The building's front-edge middle snaps to it.</summary>
        public Vector3 Aim;
        /// <summary>
        /// View direction (planet-local). Non-zero: the building faces the viewer and <see cref="Turns"/> adds quarter
        /// turns (R/Q). Zero: <see cref="Turns"/> are absolute.
        /// </summary>
        public Vector3 View;
        public int Turns;
        /// <summary>Tangent direction of a site founded by this building (ghost direction); zero = −<see cref="View"/>.</summary>
        public Vector3 Direction;
        /// <summary>Id of the standing building being moved (0 = a new building).</summary>
        public int MovingId;
        /// <summary>The address the requester saw (guest preview). A different result is refused with <c>place.gridChanged</c>.</summary>
        public bool HasExpected;
        public GridAddress Expected;
    }

    /// <summary>Scene context of a check: frame of the planet, ground for the ground line, reach of the builder.</summary>
    public struct BuildWorld
    {
        /// <summary>Planet-local → world (the planet's localToWorldMatrix; identity in tests).</summary>
        public Matrix4x4 PlanetToWorld;
        /// <summary>Terrain rays for the ground line (scene: <c>PlanetPlacement.Ground</c>).</summary>
        public IPlacementGround Ground;
        /// <summary>Eye of the builder for the reach test (world); ignored when <see cref="MaxReach"/> is 0.</summary>
        public Vector3 Viewer;
        public float MaxReach;
        /// <summary>
        /// Standing construction modules (null = none): a building whose volume cuts into one is refused with
        /// <c>place.blocked</c>, and sites that still hold modules are not released when their last building leaves.
        /// Their decks are standing ground (<see cref="BuildRules.AllowedOnDeck"/>).
        /// </summary>
        public ModuleLedger Modules;
        /// <summary>Muzzle radius of the height limit (<see cref="HeightLimit.TopRadiusAt"/>); 0 = no limit.</summary>
        public float TopRadius;
        /// <summary>Original surface radius at a planet-local point (cached delegate); null = only <see cref="TopRadius"/> limits.</summary>
        public Func<Vector3, float> SurfaceRadius;
        /// <summary>
        /// Scene check of a building standing on a deck (protected zones, players, vehicles, decoration; the modules
        /// themselves are decided by the ledger): a localization key or null. Null = no such check (tests).
        /// </summary>
        public Func<Pose, BuildingEntry, string> DeckCheck;
        /// <summary>
        /// The planet's water (scene: <c>EarthLandscape.Water</c>). Pumps need it: without water in reach they are refused
        /// (<c>place.needsWater</c>, <c>place.waterTooDeep</c>), the floating pump stands on it (<c>place.needsDeepWater</c>).
        /// Null = a world without water (pumps cannot be built).
        /// </summary>
        public IWaterBodies Water;
    }

    /// <summary>Outcome of <see cref="BuildRules.Check"/>; the geometry is filled also when the check fails (ghost).</summary>
    public struct BuildCheck
    {
        public bool Valid;
        /// <summary>Localization key of the one reason shown (null when valid).</summary>
        public string Reason;
        public object Argument;
        public BuildingKind Kind;
        /// <summary>The site the building goes to (a planned one when <see cref="FoundsSite"/>); id -1 if none could be planned.</summary>
        public BuildSite Site;
        public bool HasSite;
        /// <summary>A new build site is founded with this building.</summary>
        public bool FoundsSite;
        /// <summary>Tangent direction the site is founded with (pass-through to <c>BuildSites.Found</c>).</summary>
        public Vector3 SiteDirection;
        public GridAddress Address;
        /// <summary>Pose of the building's foot (world), recomputed from address and foot height.</summary>
        public Pose Pose;
        public bool HasPose;
        /// <summary>Foot height above the site's tangent plane (saved).</summary>
        public float Foot;
        public float FoundationDepth;
        /// <summary>Price that would be booked (0 when moving).</summary>
        public int Price;
        /// <summary>The ground evaluation (slope, contacts …); empty for a building on a deck.</summary>
        public PlacementResult Placement;
        /// <summary>The building stands on a construction deck (upright in the site frame, never loses support).</summary>
        public bool OnDeck;
        /// <summary>Level of that deck's top (<see cref="Foot"/> = level × <see cref="ConstructionCatalog.LevelStep"/>).</summary>
        public int DeckLevel;
        /// <summary>Pumps: what the intake reaches at this place (also when the check fails).</summary>
        public WaterIntakeSpot Intake;
        /// <summary>Floating pump: metres it rides above <see cref="Foot"/> (the bed); <see cref="Pose"/> already includes it.</summary>
        public float FloatLift;
    }

    /// <summary>
    /// Build rules of the grid buildings (pure, plan §3). One function for preview, confirmation and host:
    /// <see cref="Check"/> decides, <see cref="Place"/>, <see cref="Move"/> and the others re-run it and only then book.
    /// The ground is evaluated along <see cref="SurfaceGrid.GroundLine"/> → <see cref="SurfaceGrid.Aim"/> → the caller's
    /// evaluator (scene: <c>PlanetPlacement.Evaluate</c> with zones and overlap; tests: <see cref="PlacementService.Evaluate"/>).
    /// <para>Reason order: unlock (<c>place.lockedAfter</c>, argument = contracts), depot (<c>place.needsDepot</c>), limit
    /// (<c>place.limit</c>), credits (<c>place.credits</c>), site (<c>place.siteEdge</c>, <c>place.gridChanged</c>),
    /// cells (<c>place.blocked</c>), own exit (<c>place.exitBlocked</c>), construction modules (<c>place.blocked</c>), then
    /// the ground evaluator's reason (on a deck: <c>place.deckOnly</c>, <c>place.deckPartial</c>, the scene's deck check),
    /// last the height limit (<c>place.tooHigh</c>, argument = metres over). Cells are volumes (<see cref="BuildVolumes"/>):
    /// another building on the same cells blocks only when their height intervals overlap, so they are decided after the
    /// foot height is known; kept-free areas block at any height.</para>
    /// <para>Decks (plan §6): an aimed point on the top of a floor or platform (within
    /// <see cref="DeckAimTolerance"/> of a deck level, the aimed cell or a footprint cell covered at that level) puts the
    /// building on that deck, in the site of its construction, usually a frame of its own (<see cref="SiteKind.Frame"/>):
    /// its whole footprint needs a floor at that one level, the foot is the level, the pose is upright
    /// in the site frame (<c>GridPose</c> with <c>upright</c>), and there
    /// is no ground probe, foundation or support baseline. Only <see cref="AllowedOnDeck"/> kinds may stand there. Every
    /// other aim keeps the ground line unchanged (natural sites behave as before).</para>
    /// <para>Natural ground only ever takes a ground site, also where the frame of a construction lies over it; parts of
    /// other sites block as boxes in space (<see cref="FrameBoxes"/>, <c>place.blocked</c>).</para>
    /// <para>Founding: an aimed point outside every ground site founds one with its origin there. Is it too close to a site for
    /// that (circles would overlap), the origin is pushed outward along the great circle from the nearest site until the
    /// circles just touch, provided the aimed point then lies in the new circle; otherwise <c>place.siteEdge</c>.</para>
    /// </summary>
    public static class BuildRules
    {
        /// <summary>The ground line starts this far above the aimed point's height …</summary>
        public const float LineAbove = 4;
        /// <summary>… and searches this far below it.</summary>
        public const float LineBelow = 12;
        /// <summary>Lowering searches this deep below the current foot.</summary>
        public const float LowerDepth = 64;
        /// <summary>Lowering tries at most this many ground layers.</summary>
        public const int LowerAttempts = 8;
        /// <summary>A lowered foot must be at least this much lower (metres).</summary>
        public const float LowerMinimum = .05f;
        /// <summary>An aimed point at most this far (metres) from a deck level of its site counts as aimed at that deck.</summary>
        public const float DeckAimTolerance = .15f;

        /// <summary>
        /// Kinds that may stand on a construction deck (plan §6, rule 5): buffer store, sorter, survey station, field
        /// teleporter, robot depot, pump hub and hangar. The workshop (vehicle exit, heavy deliveries) stays on natural
        /// ground; robots, the water pump and heavy vehicles are devices with their own ground rules.
        /// </summary>
        public static bool AllowedOnDeck(BuildingKind kind)
        {
            // Furniture belongs into the rooms the players build (#545).
            if (Fun.Furnishings.Is(kind)) return true;
            switch (kind)
            {
                case BuildingKind.Buffer:
                case BuildingKind.Silo:
                case BuildingKind.Sorter:
                case BuildingKind.Survey:
                case BuildingKind.Teleporter:
                case BuildingKind.Depot:
                case BuildingKind.PumpHub:
                case BuildingKind.Hangar:
                    return true;
                default:
                    return false;
            }
        }

        // ------------------------------------------------------------------ catalogue rules (also devices)

        /// <summary>
        /// Unlock, limit, depot and credits of an entry level (panel and devices): the localization key or null.
        /// <paramref name="standing"/> = how many stand already (0 for upgrades), <paramref name="depotLevel"/> -1 = none.
        /// </summary>
        public static string CatalogProblem(BuildingEntry entry, int level, int completedContracts, long credits, int standing,
            int depotLevel, out object argument)
        {
            argument = null;
            if (entry == null || !entry.Selectable) return "place.invalid";
            int contracts = entry.UnlockContracts(level);
            if (completedContracts < contracts)
            {
                argument = contracts;
                return "place.lockedAfter";
            }
            if (level == 0)
            {
                // Without a depot the limit of a depot robot is 0: name the missing depot, not the limit.
                if (entry.NeedsDepot && depotLevel < 0) return "place.needsDepot";
                int limit = BuildingCatalog.Limit(entry, completedContracts, depotLevel);
                if (standing >= limit)
                {
                    argument = limit;
                    return "place.limit";
                }
            }
            int price = entry.Price(level);
            if (credits < price)
            {
                argument = price;
                return "place.credits";
            }
            return null;
        }

        // ------------------------------------------------------------------ check

        /// <summary>
        /// Checks a grid building at the aimed point without changing anything (preview, confirmation and host use the
        /// same call). Fills address, pose and foot height also when it fails, so the ghost always shows the real model.
        /// </summary>
        public static BuildCheck Check(in BuildQuery query, BuildingLedger ledger, BuildSites sites, EarthFreight wallet,
            in BuildWorld world, Func<PlacementRequest, PlacementResult> evaluate)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (sites == null) throw new ArgumentNullException(nameof(sites));
            var check = new BuildCheck { Kind = query.Kind };
            Building moving = null;
            if (query.MovingId != 0 && (!ledger.TryGet(query.MovingId, out moving) || moving.Kind != query.Kind))
                return Fail(check, "place.invalid");
            var entry = BuildingCatalog.Get(query.Kind);
            if (entry == null || !SurfaceGrid.Finite(query.Aim) || !SurfaceGrid.Finite(query.View) || !SurfaceGrid.Finite(query.Direction))
                return Fail(check, "place.invalid");

            // Catalogue rules (not for moving: it is free and keeps its level).
            string reason = null;
            object argument = null;
            if (moving == null)
            {
                check.Price = entry.Price(0);
                reason = CatalogProblem(entry, 0, wallet != null ? wallet.CompletedContracts : 0, wallet != null ? wallet.Credits : 0,
                    ledger.CountOf(entry.Kind), DepotRules.LevelOf(ledger), out argument);
            }

            // Site and address (always, for the ghost).
            Vector3 direction = query.Direction.sqrMagnitude > 1e-12f ? query.Direction : -query.View;
            string siteReason = ResolveSite(query, entry, world.Modules, sites, direction, out var site, out bool founds,
                out bool hasSite, out Vector3 siteDirection);
            check.Site = site;
            check.HasSite = hasSite;
            check.FoundsSite = founds && siteReason == null;
            check.SiteDirection = siteDirection;
            if (!hasSite) return Fail(check, reason ?? siteReason ?? "place.noGround", reason != null ? argument : null);
            var address = SnapIn(site, query, entry);
            check.Address = address;
            if (siteReason == null && !SurfaceGrid.Fits(site, address, entry.Cells)) siteReason = "place.siteEdge";
            if (siteReason == null && entry.HasReserved && !RectFits(site, BuildingCatalog.ReservedCells(entry.Kind, address)))
                siteReason = "place.siteEdge";
            if (siteReason == null && query.HasExpected && address != query.Expected) siteReason = "place.gridChanged";

            // Ground: an aimed deck of the construction kit (foot = its level, upright pose), else the ground line through
            // the footprint centre (unchanged for natural ground).
            float aimHeight = SurfaceGrid.HeightAbovePlane(site, query.Aim);
            string groundReason;
            object groundArgument = null;
            if (PumpRules.Floats(entry.Kind))
                groundReason = EvaluateFloat(entry, site, address, aimHeight, world, ref check);
            else if (!check.FoundsSite && AimedDeck(world.Modules, site, address, entry.Cells, query.Aim, aimHeight, out int deckLevel))
                groundReason = EvaluateDeck(entry, site, address, deckLevel, world, ref check);
            else
                groundReason = EvaluateGround(entry, site, address, aimHeight, world, evaluate, ref check, out groundArgument);
            // Pumps on the ground: water within reach of the intake, and its line not below the pump's lift.
            if (PumpRules.IsPump(entry.Kind) && !PumpRules.Floats(entry.Kind) && check.HasPose)
            {
                check.Intake = WaterIntake.Probe(world.Water, SurfaceGrid.Centre(site, address, entry.Cells, check.Foot),
                    PumpRules.Reach(entry.Kind), PumpRules.Lift(entry.Kind));
                if (groundReason == null)
                    groundReason = !check.Intake.Found ? "place.needsWater"
                        : !WaterIntake.Reaches(world.Water, check.Intake) ? "place.waterTooDeep" : null;
            }

            // Cells, now that the foot is known: other buildings by volume and their kept-free areas (a full column); then
            // the own exit (other buildings in it at any height); then the construction modules (a deck the building stands
            // on only touches its volume).
            string cellReason = null;
            if (siteReason == null && !check.FoundsSite)
            {
                RectInt cells = SurfaceGrid.Cells(address, entry.Cells);
                BuildVolumes.Interval(entry.Kind, check.Foot, out float bottom, out float top);
                if (ledger.Overlapping(address.Site, cells, bottom, top, query.MovingId, true) != null) cellReason = "place.blocked";
                else if (entry.HasReserved &&
                         ledger.Overlapping(address.Site, BuildingCatalog.ReservedCells(entry.Kind, address), query.MovingId, false) != null)
                    cellReason = "place.exitBlocked";
                else if (world.Modules != null && world.Modules.OverlapsBox(address.Site, cells, bottom, top, 0))
                    cellReason = "place.blocked";
            }
            if (siteReason == null && cellReason == null &&
                BlockedAcross(entry.Kind, site, SurfaceGrid.Cells(address, entry.Cells), check.Foot, check.OnDeck, query.MovingId, ledger, sites,
                    world.Modules))
                cellReason = "place.blocked";

            if (reason == null && siteReason != null) { reason = siteReason; argument = null; }
            if (reason == null && cellReason != null) { reason = cellReason; argument = null; }
            if (reason == null && groundReason != null) { reason = groundReason; argument = groundArgument; }
            // Height limit (rule 7): no corner of the new or moved building above the limit; standing ones are grandfathered.
            if (reason == null && check.HasPose && world.TopRadius > 0)
            {
                string high = TooHigh(entry, check.Pose, world, out object over);
                if (high != null) { reason = high; argument = over; }
            }
            check.Valid = reason == null;
            check.Reason = reason;
            check.Argument = argument;
            return check;
        }

        /// <summary>
        /// <c>place.tooHigh</c> (argument = metres over, one decimal) when a corner of the building's box at a world pose
        /// (footprint centre at the foot) lies above the limit there (<see cref="HeightLimit.TopRadiusAt"/>); null otherwise.
        /// </summary>
        public static string TooHigh(BuildingEntry entry, Pose pose, in BuildWorld world, out object argument)
        {
            argument = null;
            if (entry == null || !(world.TopRadius > 0)) return null;
            Matrix4x4 toLocal = world.PlanetToWorld.inverse;
            Vector3 centre = toLocal.MultiplyPoint3x4(pose.position);
            Vector3 forward = toLocal.MultiplyVector(pose.rotation * Vector3.forward);
            Vector3 up = toLocal.MultiplyVector(pose.rotation * Vector3.up);
            if (forward.sqrMagnitude < 1e-12f || up.sqrMagnitude < 1e-12f) return null;
            Quaternion rotation = Quaternion.LookRotation(forward, up);
            float halfX = entry.Cells.x * SurfaceGrid.CellSize * .5f, halfZ = entry.Cells.y * SurfaceGrid.CellSize * .5f;
            float top = world.SurfaceRadius != null
                ? HeightLimit.TopRadiusAt(world.TopRadius, world.SurfaceRadius(centre))
                : world.TopRadius;
            return ModuleRules.TooHigh(centre, rotation, new Vector3(-halfX, 0, -halfZ),
                new Vector3(halfX, BuildingModels.BodyHeight(entry.Kind), halfZ), top, out argument);
        }

        /// <summary>The address a query snaps to on a site (view or absolute turns, <see cref="BuildQuery.View"/>).</summary>
        private static GridAddress SnapIn(in BuildSite site, in BuildQuery query, BuildingEntry entry)
        {
            int turns = query.View.sqrMagnitude > 1e-12f ? SurfaceGrid.TurnsFacing(site, query.View) + query.Turns : query.Turns;
            return SurfaceGrid.Snap(site, query.Aim, turns & 3, entry.Cells);
        }

        /// <summary>
        /// True if a building would cut into a part of another site or, when a construction is involved, into a building of
        /// another site: the deck of a construction frame and the ground around it do not share cells.
        /// </summary>
        private static bool BlockedAcross(BuildingKind kind, in BuildSite site, RectInt cells, float foot, bool onDeck, int ignoreId,
            BuildingLedger ledger, BuildSites sites, ModuleLedger modules)
        {
            if (modules == null || modules.Count == 0) return false;
            var box = BuildVolumes.Box(site, kind, cells, foot, onDeck);
            return modules.OverlapsAcross(box, true, site.Id, sites) || ledger.OverlappingAcross(box, site.Id, sites, ignoreId) != null;
        }

        /// <summary>
        /// The deck level an aimed point rests on: a floor or platform level of the site within <see cref="DeckAimTolerance"/>
        /// of the aimed height whose floor covers the aimed cell or a cell of the footprint (nearest level wins).
        /// </summary>
        private static bool AimedDeck(ModuleLedger modules, in BuildSite site, GridAddress address, Vector2Int size, Vector3 aim,
            float aimHeight, out int level) => AimedDeck(modules, site, address, size, aim, aimHeight, out level, out _);

        /// <summary>Same; <paramref name="best"/> = distance of the aimed height from that level.</summary>
        private static bool AimedDeck(ModuleLedger modules, in BuildSite site, GridAddress address, Vector2Int size, Vector3 aim,
            float aimHeight, out int level, out float best)
        {
            level = 0;
            best = float.MaxValue;
            if (modules == null || modules.Count == 0) return false;
            int levels = modules.DeckLevelCount(site.Id);
            if (levels == 0) return false;
            RectInt cells = SurfaceGrid.Cells(address, size);
            Vector2Int aimCell = SurfaceGrid.CellOf(site, aim);
            bool found = false;
            for (int i = 0; i < levels; i++)
            {
                int candidate = modules.DeckLevel(site.Id, i);
                float gap = Mathf.Abs(aimHeight - candidate * ConstructionCatalog.LevelStep);
                if (gap > DeckAimTolerance || gap >= best) continue;
                if (modules.FloorAt(site.Id, aimCell, candidate) == 0 && !AnyFloor(modules, site.Id, cells, candidate)) continue;
                best = gap;
                level = candidate;
                found = true;
            }
            return found;
        }

        private static bool AnyFloor(ModuleLedger modules, int site, RectInt cells, int level)
        {
            for (int y = cells.yMin; y < cells.yMax; y++)
            for (int x = cells.xMin; x < cells.xMax; x++)
                if (modules.FloorAt(site, new Vector2Int(x, y), level) != 0) return true;
            return false;
        }

        /// <summary>
        /// A building on deck <paramref name="level"/>: foot at the level, upright pose, no foundation. Returns
        /// <c>place.deckOnly</c> for kinds that need natural ground, <c>place.deckPartial</c> when a footprint cell lacks a
        /// floor at that level, <c>place.reach</c> beyond the builder's reach, else the scene's deck check (or null).
        /// </summary>
        private static string EvaluateDeck(BuildingEntry entry, in BuildSite site, GridAddress address, int level, in BuildWorld world,
            ref BuildCheck check)
        {
            float foot = level * ConstructionCatalog.LevelStep;
            check.Foot = foot;
            check.Pose = GridPose(site, address, entry.Cells, foot, world.PlanetToWorld, true);
            check.HasPose = true;
            check.FoundationDepth = 0;
            check.OnDeck = true;
            check.DeckLevel = level;
            if (!AllowedOnDeck(entry.Kind)) return "place.deckOnly";
            if (!world.Modules.FloorCovers(site.Id, SurfaceGrid.Cells(address, entry.Cells), level)) return "place.deckPartial";
            if (world.MaxReach > 0 && Vector3.Distance(world.Viewer, check.Pose.position) > world.MaxReach + entry.Footprint.Reach * .5f)
                return "place.reach";
            return world.DeckCheck?.Invoke(check.Pose, entry);
        }

        /// <summary>
        /// The floating pump: every corner over the same body with <see cref="PumpRules.FloatMinDepth"/> of water. The
        /// saved foot is the bed under the centre; the pose rides on the water line (<see cref="BuildCheck.FloatLift"/>).
        /// Returns <c>place.needsDeepWater</c>, <c>place.reach</c> or null.
        /// </summary>
        private static string EvaluateFloat(BuildingEntry entry, in BuildSite site, GridAddress address, float aimHeight,
            in BuildWorld world, ref BuildCheck check)
        {
            Vector3 centre = SurfaceGrid.Centre(site, address, entry.Cells, aimHeight);
            float radius = centre.magnitude;
            Vector3 up = radius > 1e-3f ? centre / radius : site.Up;
            float bed = world.Water != null ? world.Water.GroundRadius(up) : radius;
            // Foot = the bed under the centre, measured in the site frame like every other foot.
            check.Foot = aimHeight + (bed - radius);
            Vector3 forward = SurfaceGrid.Forward(site, address.Turns);
            Vector3 right = Vector3.Cross(up, forward).normalized;
            float halfX = entry.Cells.x * SurfaceGrid.CellSize * .5f, halfZ = entry.Cells.y * SurfaceGrid.CellSize * .5f;
            Vector3 foot = SurfaceGrid.Centre(site, address, entry.Cells, check.Foot);
            int body = WaterIntake.FloatBody(world.Water, foot, right, forward, halfX, halfZ, PumpRules.FloatMinDepth);
            check.FloatLift = body >= 0 ? PumpRules.FloatLift(world.Water.Level(body), foot.magnitude) : 0;
            check.Pose = GridPose(site, address, entry.Cells, check.Foot + check.FloatLift, world.PlanetToWorld);
            check.HasPose = true;
            check.FoundationDepth = 0;
            if (body < 0) return "place.needsDeepWater";
            check.Intake = WaterIntake.Probe(world.Water, foot, PumpRules.Reach(entry.Kind), PumpRules.Lift(entry.Kind));
            if (world.MaxReach > 0 && Vector3.Distance(world.Viewer, check.Pose.position) > world.MaxReach + entry.Footprint.Reach * .5f)
                return "place.reach";
            return null;
        }

        private static BuildCheck Fail(BuildCheck check, string reason, object argument = null)
        {
            check.Valid = false;
            check.Reason = reason;
            check.Argument = argument;
            return check;
        }

        /// <summary>
        /// Casts the ground line from <paramref name="aimHeight"/> + <see cref="LineAbove"/> down, evaluates the footprint
        /// there and sets pose, foot and foundation. Returns the evaluator's reason (or <c>place.noGround</c>).
        /// </summary>
        private static string EvaluateGround(BuildingEntry entry, in BuildSite site, GridAddress address, float aimHeight,
            in BuildWorld world, Func<PlacementRequest, PlacementResult> evaluate, ref BuildCheck check, out object argument)
        {
            argument = null;
            Matrix4x4 toWorld = world.PlanetToWorld;
            float start = aimHeight + LineAbove;
            SurfaceGrid.GroundLine(site, address, entry.Cells, start, toWorld, out Vector3 origin, out Vector3 direction);
            float hit = 0;
            bool grounded = world.Ground != null && world.Ground.Cast(origin, direction, LineAbove + LineBelow, out hit, out _);
            if (!grounded || evaluate == null)
            {
                // No ground: the ghost floats at the aimed height.
                check.Foot = aimHeight;
                check.Pose = GridPose(site, address, entry.Cells, aimHeight, toWorld);
                check.HasPose = true;
                return "place.noGround";
            }
            var result = Evaluate(entry, site, address, origin + direction * hit, world, evaluate);
            check.Placement = result;
            Matrix4x4 toLocal = toWorld.inverse;
            Vector3 foot = HasPose(result) ? result.Pose.position : origin + direction * hit;
            check.Foot = SurfaceGrid.HeightAbovePlane(site, toLocal.MultiplyPoint3x4(foot));
            check.Pose = GridPose(site, address, entry.Cells, check.Foot, toWorld);
            check.HasPose = true;
            check.FoundationDepth = result.Valid ? result.FoundationDepth : 0;
            if (result.Valid) return null;
            argument = result.Argument;
            return result.Reason ?? "place.noGround";
        }

        private static PlacementResult Evaluate(BuildingEntry entry, in BuildSite site, GridAddress address, Vector3 worldTarget,
            in BuildWorld world, Func<PlacementRequest, PlacementResult> evaluate)
        {
            var request = new PlacementRequest
            {
                Footprint = entry.Footprint,
                PlanetCentre = world.PlanetToWorld.MultiplyPoint3x4(Vector3.zero),
                Viewer = world.Viewer,
                MaxReach = world.MaxReach
            };
            SurfaceGrid.Aim(ref request, site, address.Turns, worldTarget, world.PlanetToWorld);
            return evaluate(request);
        }

        private static bool HasPose(in PlacementResult result)
        {
            Quaternion q = result.Pose.rotation;
            return q.x != 0 || q.y != 0 || q.z != 0 || q.w != 0;
        }

        /// <summary>
        /// Canonical pose of a grid building (world): the footprint centre at <paramref name="foot"/> above the site's tangent
        /// plane, radial up there, forward along the site axis of its turns. Bit-identical for the same inputs.
        /// </summary>
        public static Pose GridPose(in BuildSite site, GridAddress address, Vector2Int cells, float foot, Matrix4x4 planetToWorld)
        {
            Vector3 world = planetToWorld.MultiplyPoint3x4(SurfaceGrid.Centre(site, address, cells, foot));
            Vector3 centre = planetToWorld.MultiplyPoint3x4(Vector3.zero);
            Vector3 forward = planetToWorld.MultiplyVector(SurfaceGrid.Forward(site, address.Turns));
            return new Pose(world, PlacementService.Frame(world, centre, forward, 0));
        }

        /// <summary>
        /// Canonical pose with a switch for buildings on a deck: <paramref name="upright"/> stands the building upright to the
        /// site plane (up = site up, the deck it stands on is flat in that frame); otherwise the radial pose of the overload
        /// without the switch (natural ground, old saves).
        /// </summary>
        public static Pose GridPose(in BuildSite site, GridAddress address, Vector2Int cells, float foot, Matrix4x4 planetToWorld,
            bool upright)
        {
            if (!upright) return GridPose(site, address, cells, foot, planetToWorld);
            Vector3 world = planetToWorld.MultiplyPoint3x4(SurfaceGrid.Centre(site, address, cells, foot));
            Vector3 forward = planetToWorld.MultiplyVector(SurfaceGrid.Forward(site, address.Turns));
            Vector3 up = planetToWorld.MultiplyVector(site.Up);
            return new Pose(world, Quaternion.LookRotation(forward, up));
        }

        /// <summary>Pose of a standing building (world; upright when on a deck); false when its site is missing.</summary>
        public static bool TryPose(Building building, BuildSites sites, Matrix4x4 planetToWorld, out Pose pose)
        {
            pose = default;
            if (building == null || sites == null || !sites.TryGet(building.Address.Site, out var site)) return false;
            pose = GridPose(site, building.Address, building.Cells, building.Foot, planetToWorld, building.OnDeck);
            return true;
        }

        /// <summary>True if a cell rectangle of a site lies fully inside its circle.</summary>
        public static bool RectFits(in BuildSite site, RectInt cells)
        {
            if (cells.width <= 0 || cells.height <= 0) return true;
            return SurfaceGrid.Fits(site, new GridAddress(site.Id, cells.position, 0), cells.size);
        }

        // ------------------------------------------------------------------ sites

        /// <summary>
        /// The site of a building: that of the deck it is aimed at (<see cref="DeckSite"/>), else the ground site containing the
        /// aimed point, or a planned new one (origin at the point, or pushed outward until the circles touch). On failure a
        /// display-only site at the point (id -1) and the reason.
        /// </summary>
        private static string ResolveSite(in BuildQuery query, BuildingEntry entry, ModuleLedger modules, BuildSites sites, Vector3 direction,
            out BuildSite site, out bool founds, out bool hasSite, out Vector3 siteDirection)
        {
            founds = false;
            hasSite = false;
            Vector3 aim = query.Aim;
            siteDirection = SiteDirection(aim, direction);
            int id = PumpRules.Floats(entry.Kind) ? -1 : DeckSite(query, entry, modules, sites);
            if (id < 0) id = sites.Find(aim);
            if (id >= 0 && sites.TryGet(id, out site))
            {
                hasSite = true;
                return null;
            }
            var result = PlanSite(sites, aim, siteDirection, out site, out hasSite);
            if (result == SiteFounding.Founded)
            {
                founds = true;
                return null;
            }
            return result == SiteFounding.Invalid ? "place.noGround" : "place.siteEdge";
        }

        /// <summary>
        /// Site of the deck a building is aimed at (<see cref="AimedDeck(ModuleLedger, in BuildSite, GridAddress, Vector2Int,
        /// Vector3, float, out int)"/> in every site with decks whose circle holds the point: frames overlap each other and the
        /// ground sites); the deck level nearest to the aimed height wins (ties: lower id). -1 = natural ground.
        /// </summary>
        private static int DeckSite(in BuildQuery query, BuildingEntry entry, ModuleLedger modules, BuildSites sites)
        {
            if (modules == null || modules.Count == 0) return -1;
            int found = -1;
            float nearest = float.MaxValue;
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                if (modules.DeckLevelCount(site.Id) == 0 || !SurfaceGrid.Contains(site, query.Aim)) continue;
                if (!AimedDeck(modules, site, SnapIn(site, query, entry), entry.Cells, query.Aim,
                        SurfaceGrid.HeightAbovePlane(site, query.Aim), out _, out float gap) || gap >= nearest) continue;
                nearest = gap;
                found = site.Id;
            }
            return found;
        }

        /// <summary>
        /// Plans a new ground site for an aimed point outside every one: origin at the
        /// point, or pushed outward until the circles touch (<see cref="TryShift"/>). Returns
        /// <see cref="SiteFounding.Founded"/> with the planned site, otherwise the reason of <c>BuildSites.Plan</c>
        /// and a display-only site at the point (id -1; <paramref name="hasSite"/> false if not even that can be formed).
        /// </summary>
        private static SiteFounding PlanSite(BuildSites sites, Vector3 aim, Vector3 direction, out BuildSite site, out bool hasSite)
        {
            var result = sites.Plan(aim, direction, out site);
            if (result == SiteFounding.Founded)
            {
                hasSite = true;
                return result;
            }
            if (result == SiteFounding.Overlaps && TryShift(sites, aim, direction, out site))
            {
                hasSite = true;
                return SiteFounding.Founded;
            }
            hasSite = SurfaceGrid.TryCreateSite(-1, aim, direction, out site);
            return result;
        }

        private static Vector3 SiteDirection(Vector3 aim, Vector3 direction)
        {
            if (SurfaceGrid.TryCreateSite(0, aim, direction, out _)) return direction;
            if (SurfaceGrid.TryCreateSite(0, aim, Vector3.forward, out _)) return Vector3.forward;
            return Vector3.right;
        }

        /// <summary>
        /// Pushes a new ground site's origin outward from the nearest ground site along the great circle through the aimed point (same
        /// distance from the centre) to the smallest shift at which the circles no longer overlap; true if the aimed point
        /// lies in the planned circle. Deterministic (fixed doubling and 40 bisection steps).
        /// </summary>
        internal static bool TryShift(BuildSites sites, Vector3 aim, Vector3 direction, out BuildSite planned)
        {
            planned = default;
            if (!SurfaceGrid.TryCreateSite(sites.NextId, aim, direction, out var atAim)) return false;
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < sites.Count; i++)
            {
                if (sites[i].IsFrame) continue;
                float separation = BuildSites.Separation(sites[i], atAim);
                if (separation < best)
                {
                    best = separation;
                    nearest = i;
                }
            }
            if (nearest < 0) return false;
            double length = Math.Sqrt((double)aim.x * aim.x + (double)aim.y * aim.y + (double)aim.z * aim.z);
            if (!(length > 0)) return false;
            Vector3 n = sites[nearest].Origin;
            double nl = Math.Sqrt((double)n.x * n.x + (double)n.y * n.y + (double)n.z * n.z);
            if (!(nl > 0)) return false;
            double tx = aim.x / length, ty = aim.y / length, tz = aim.z / length;
            double ux = n.x / nl, uy = n.y / nl, uz = n.z / nl;
            double dot = ux * tx + uy * ty + uz * tz;
            // Tangent at the aimed point pointing away from the nearest origin: −u + t (u · t).
            double wx = -ux + tx * dot, wy = -uy + ty * dot, wz = -uz + tz * dot;
            double wl = Math.Sqrt(wx * wx + wy * wy + wz * wz);
            if (!(wl > 1e-9)) return false;
            wx /= wl;
            wy /= wl;
            wz /= wl;

            Vector3 Origin(double s)
            {
                double x = tx + wx * s, y = ty + wy * s, z = tz + wz * s;
                double l = Math.Sqrt(x * x + y * y + z * z);
                return new Vector3((float)(x / l * length), (float)(y / l * length), (float)(z / l * length));
            }

            double lo = 0, hi = .05;
            while (true)
            {
                var result = sites.Plan(Origin(hi), direction, out planned);
                if (result == SiteFounding.Founded) break;
                if (result != SiteFounding.Overlaps || hi > 2) return false;
                lo = hi;
                hi *= 2;
            }
            for (int i = 0; i < 40; i++)
            {
                double mid = (lo + hi) * .5;
                if (sites.Plan(Origin(mid), direction, out var candidate) == SiteFounding.Founded)
                {
                    hi = mid;
                    planned = candidate;
                }
                else lo = mid;
            }
            return SurfaceGrid.Contains(planned, aim);
        }

        /// <summary>Founds the planned site of a check; false (nothing changed) if the result would differ.</summary>
        private static bool FoundPlanned(BuildSites sites, in BuildCheck check) => FoundPlanned(sites, check.Site, check.SiteDirection);

        /// <summary>
        /// Founds a planned site (shared with <see cref="ModuleRules"/>); false (nothing changed) if the founded site would
        /// differ from <paramref name="planned"/> (id, kind, origin or tangent).
        /// </summary>
        internal static bool FoundPlanned(BuildSites sites, in BuildSite planned, Vector3 direction)
        {
            if (sites.Found(planned.Origin, direction, planned.Kind, out var founded) != SiteFounding.Founded) return false;
            if (founded.Id == planned.Id && founded.Origin == planned.Origin && founded.Tangent == planned.Tangent) return true;
            sites.Remove(founded.Id);
            return false;
        }

        /// <summary>True while a site holds a building or a construction module (<paramref name="modules"/> null = none).</summary>
        public static bool SiteUsed(int site, BuildingLedger ledger, ModuleLedger modules) =>
            (ledger != null && ledger.CountInSite(site) > 0) || ModuleRules.SiteInUse(site, modules);

        /// <summary>Removes a site (never site 0) once neither a building nor a construction module stands on it.</summary>
        internal static void ReleaseSite(BuildingLedger ledger, BuildSites sites, int site, ModuleLedger modules)
        {
            if (sites != null && site != 0 && !SiteUsed(site, ledger, modules)) sites.Remove(site);
        }

        /// <summary>
        /// Removes every site other than 0 without buildings and without construction modules (after loading older or
        /// foreign data). <paramref name="modules"/> null = no modules.
        /// </summary>
        public static int PruneSites(BuildingLedger ledger, BuildSites sites, ModuleLedger modules = null)
        {
            int removed = 0;
            for (int i = sites.Count - 1; i >= 0; i--)
            {
                int id = sites[i].Id;
                if (id != 0 && !SiteUsed(id, ledger, modules) && sites.Remove(id)) removed++;
            }
            return removed;
        }

        // ------------------------------------------------------------------ changes

        /// <summary>
        /// Builds after a fresh <see cref="Check"/>: books the price once, founds the site if needed, enters the building
        /// and stores its support baseline (<paramref name="support"/>, scene: <c>VoxelGround</c>; null = empty baseline).
        /// Returns the new id, 0 when refused (nothing booked; <paramref name="check"/> names the reason).
        /// </summary>
        public static int Place(in BuildQuery query, BuildingLedger ledger, BuildSites sites, EarthFreight wallet, in BuildWorld world,
            Func<PlacementRequest, PlacementResult> evaluate, IPlacementGround support, out BuildCheck check)
        {
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));
            if (query.MovingId != 0)
            {
                check = Fail(new BuildCheck { Kind = query.Kind }, "place.invalid");
                return 0;
            }
            check = Check(query, ledger, sites, wallet, world, evaluate);
            if (!check.Valid) return 0;
            if (!wallet.Spend(check.Price))
            {
                check = Fail(check, "place.credits", check.Price);
                return 0;
            }
            if (check.FoundsSite && !FoundPlanned(sites, check))
            {
                wallet.Refund(check.Price);
                check = Fail(check, "place.gridChanged");
                return 0;
            }
            var entry = BuildingCatalog.Get(query.Kind);
            // A deck carries for good (no support baseline); natural ground keeps its baseline as before.
            ulong baseline = support != null && !check.OnDeck && !PumpRules.Floats(entry.Kind)
                ? SupportCheck.Baseline(entry.Footprint, check.Pose, support) : 0;
            return ledger.Add(query.Kind, check.Address, check.Foot, check.FoundationDepth, baseline, check.OnDeck, check.DeckLevel).Id;
        }

        /// <summary>
        /// Query that places a standing building again at its own address with the catalogue footprint (absolute turns,
        /// the address is expected back): <see cref="Move"/> with it rebuilds a legacy workshop in place or refuses.
        /// </summary>
        public static BuildQuery InPlace(Building building, in BuildSite site)
        {
            if (building == null) throw new ArgumentNullException(nameof(building));
            var entry = BuildingCatalog.Get(building.Kind);
            return new BuildQuery
            {
                Kind = building.Kind, Aim = SurfaceGrid.FrontCentre(site, building.Address, entry.Cells, building.Foot),
                Turns = building.Address.Turns, MovingId = building.Id, HasExpected = true, Expected = building.Address
            };
        }

        /// <summary>
        /// Moves a standing building (free): content, level and flags stay, its old cells do not count as occupied. Founds
        /// a site if needed and releases the old one when neither a building nor a module of <see cref="BuildWorld.Modules"/>
        /// remains there. Clears the moving mark on success. A legacy workshop (<see cref="BuildingFlags.LegacyWorkshop"/>)
        /// is placed with the catalogue footprint and loses the flag; the building stands on the ground afterwards.
        /// </summary>
        public static bool Move(int id, in BuildQuery query, BuildingLedger ledger, BuildSites sites, in BuildWorld world,
            Func<PlacementRequest, PlacementResult> evaluate, IPlacementGround support, out BuildCheck check)
        {
            var building = ledger.Find(id);
            if (building == null)
            {
                check = Fail(new BuildCheck { Kind = query.Kind }, "place.invalid");
                return false;
            }
            var moved = query;
            moved.Kind = building.Kind;
            moved.MovingId = id;
            check = Check(moved, ledger, sites, null, world, evaluate);
            if (!check.Valid) return false;
            if (check.FoundsSite && !FoundPlanned(sites, check))
            {
                check = Fail(check, "place.gridChanged");
                return false;
            }
            int oldSite = building.Address.Site;
            ulong baseline = support != null && !check.OnDeck && !PumpRules.Floats(building.Kind)
                ? SupportCheck.Baseline(building.Entry.Footprint, check.Pose, support) : 0;
            // Check placed the catalogue footprint on the ground or a deck: the legacy flag and the old deck state go with
            // the old place, the new deck state comes from the check.
            ledger.Relocate(building, check.Address, check.Foot, check.FoundationDepth, baseline, check.OnDeck, check.DeckLevel, true);
            building.Moving = false;
            if (oldSite != check.Address.Site) ReleaseSite(ledger, sites, oldSite, world.Modules);
            return true;
        }

        /// <summary>
        /// Dismantles a building: its whole content goes into <paramref name="catcher"/> (all or nothing), 100 % of the
        /// invested credits are refunded, and its site disappears with its last building (never site 0, never while it
        /// holds construction <paramref name="modules"/>).
        /// </summary>
        public static bool Remove(int id, BuildingLedger ledger, BuildSites sites, EarthFreight wallet, HarvestInventory catcher,
            out int refund, out string reason, ModuleLedger modules = null)
        {
            refund = 0;
            reason = null;
            var building = ledger.Find(id);
            if (building == null) { reason = "place.invalid"; return false; }
            // Its drones' loads would have nowhere to go (#240).
            if (building.Kind == BuildingKind.DroneSender && CourierRules.Away(ledger.Couriers, id) > 0) { reason = "courier.away"; return false; }
            // Drones of a collection station land at once and hand over their loads with the content (E8, #306).
            if (building.Kind == BuildingKind.CollectorStation && CollectorRules.Away(ledger.Collectors, id) > 0)
            {
                if (!CollectorRules.FitsWith(building, ledger.Collectors, catcher)) { reason = "building.catchFull"; return false; }
                CollectorRules.Recall(ledger, id, catcher, null, default);
            }
            var content = building.Content;
            if (content != null && content.Amount > 0 && !RobotHopper.TryEmptyInto(content, catcher))
            {
                reason = "building.catchFull";
                return false;
            }
            Finish(building, ledger, sites, wallet, modules, out refund);
            return true;
        }

        /// <summary>
        /// Dismantles a building like plan §3.4: the content goes into the backpack, what does not fit into a salvage
        /// capsule at <paramref name="capsulePosition"/> (planet-local). Refused (nothing changes) when a rest would remain
        /// and no capsule can be dropped there. The site stays while it holds construction <paramref name="modules"/>.
        /// </summary>
        public static bool Remove(int id, BuildingLedger ledger, BuildSites sites, EarthFreight wallet, HarvestInventory pack,
            SalvageCapsules capsules, Vector3 capsulePosition, out int refund, out string reason, ModuleLedger modules = null)
        {
            refund = 0;
            reason = null;
            var building = ledger.Find(id);
            if (building == null) { reason = "place.invalid"; return false; }
            // Its drones' loads would have nowhere to go (#240).
            if (building.Kind == BuildingKind.DroneSender && CourierRules.Away(ledger.Couriers, id) > 0) { reason = "courier.away"; return false; }
            if (building.Kind == BuildingKind.CollectorStation && CollectorRules.Away(ledger.Collectors, id) > 0)
            {
                bool capsule = capsules != null && capsules.CanDrop(capsulePosition);
                if (!capsule && !CollectorRules.FitsWith(building, ledger.Collectors, pack)) { reason = "building.catchFull"; return false; }
                CollectorRules.Recall(ledger, id, pack, capsule ? capsules : null, capsulePosition);
            }
            var content = building.Content;
            if (content != null && content.Amount > 0)
            {
                if (capsules != null && capsules.CanDrop(capsulePosition))
                {
                    if (pack != null)
                        for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                            if (content.AmountOf((MaterialId)m) > 0) content.TransferTo(pack, (MaterialId)m);
                    if (content.Amount > 0 && capsules.Drop(capsulePosition, content) < 0)
                    {
                        reason = "building.catchFull";
                        return false;
                    }
                }
                else if (!RobotHopper.TryEmptyInto(content, pack))
                {
                    reason = "building.catchFull";
                    return false;
                }
            }
            Finish(building, ledger, sites, wallet, modules, out refund);
            return true;
        }

        private static void Finish(Building building, BuildingLedger ledger, BuildSites sites, EarthFreight wallet, ModuleLedger modules,
            out int refund)
        {
            refund = building.Entry.Invested(building.Level);
            wallet?.Refund(refund);
            int site = building.Address.Site;
            ledger.Remove(building.Id);
            ReleaseSite(ledger, sites, site, modules);
        }

        /// <summary>
        /// Why a building cannot be raised to its next level (key; argument fills it), or null: gate of the level, then its
        /// licence (<see cref="UpgradeLicenses"/>, bought aboard the station), then the price. Null licences = none bought.
        /// </summary>
        public static string UpgradeProblem(Building building, UpgradeLicenses licenses, int completedContracts, long credits,
            out object argument)
        {
            argument = null;
            if (building == null) return "place.invalid";
            int next = building.Level + 1;
            if (next >= building.Entry.Tiers) return "building.maxLevel";
            string problem = CatalogProblem(building.Entry, next, completedContracts, credits, 0, -1, out argument);
            if ((problem != null && problem != "place.credits") || (licenses != null && licenses.Covers(building.Entry.Id, next))) return problem;
            argument = null;
            return UpgradeLicenses.NeededKey;
        }

        /// <summary>Raises a building to its next level for that level's price (booked once); storage grows with it.</summary>
        public static bool Upgrade(int id, BuildingLedger ledger, UpgradeLicenses licenses, EarthFreight wallet, out string reason,
            out object argument)
        {
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));
            var building = ledger.Find(id);
            reason = UpgradeProblem(building, licenses, wallet.CompletedContracts, wallet.Credits, out argument);
            if (reason != null) return false;
            int next = building.Level + 1;
            int price = building.Entry.Price(next);
            if (!wallet.Spend(price))
            {
                reason = "place.credits";
                argument = price;
                return false;
            }
            ledger.SetLevel(building, next);
            return true;
        }

        /// <summary>
        /// Building of a type the panel line <c>BuildingUpgrade:&lt;id&gt;</c> raises: the lowest level that can still grow
        /// (ties: lowest id); 0 if none.
        /// </summary>
        public static int PanelUpgradeTarget(BuildingLedger ledger, BuildingKind kind)
        {
            Building best = null;
            for (int i = 0; i < ledger.Count; i++)
            {
                var building = ledger[i];
                if (building.Kind != kind || building.Level + 1 >= building.Entry.Tiers) continue;
                if (best == null || building.Level < best.Level) best = building;
            }
            return best?.Id ?? 0;
        }

        /// <summary>
        /// Lowers a building to the next valid ground below its foot in the same cells (free, plan §8 G2): new foot height,
        /// foundation and support baseline. False with <c>building.lowerNone</c> when no lower valid ground exists.
        /// </summary>
        public static bool Lower(int id, BuildingLedger ledger, BuildSites sites, in BuildWorld world,
            Func<PlacementRequest, PlacementResult> evaluate, IPlacementGround support, out string reason)
        {
            reason = null;
            var building = ledger.Find(id);
            if (building == null || evaluate == null || world.Ground == null || !sites.TryGet(building.Address.Site, out var site))
            {
                reason = "place.invalid";
                return false;
            }
            // A building on a deck never loses support, so there is nothing to lower it to; a floating one follows the water.
            if (building.OnDeck || PumpRules.Floats(building.Kind))
            {
                reason = "building.lowerNone";
                return false;
            }
            var entry = building.Entry;
            // Its own footprint (a legacy workshop keeps its old cells until it is converted).
            Vector2Int footprint = building.Cells;
            Matrix4x4 toWorld = world.PlanetToWorld, toLocal = toWorld.inverse;
            float start = building.Foot + .5f;
            for (int attempt = 0; attempt < LowerAttempts; attempt++)
            {
                float depth = building.Foot - start + LowerDepth;
                if (!(depth > 0)) break;
                SurfaceGrid.GroundLine(site, building.Address, footprint, start, toWorld, out Vector3 origin, out Vector3 direction);
                if (!world.Ground.Cast(origin, direction, depth, out float hit, out _)) break;
                Vector3 target = origin + direction * hit;
                float targetHeight = SurfaceGrid.HeightAbovePlane(site, toLocal.MultiplyPoint3x4(target));
                var result = Evaluate(entry, site, building.Address, target, world, evaluate);
                if (result.Valid)
                {
                    float foot = SurfaceGrid.HeightAbovePlane(site, toLocal.MultiplyPoint3x4(result.Pose.position));
                    if (foot <= building.Foot - LowerMinimum)
                    {
                        // The ground ray sees only terrain: a construction module or another building in the way below
                        // ends the search (the building would cut into it, and the save would refuse that state).
                        RectInt cells = SurfaceGrid.Cells(building.Address, footprint);
                        BuildVolumes.Interval(entry.Kind, foot, out float bottom, out float top);
                        if (ledger.Overlapping(building.Address.Site, cells, bottom, top, id, true) != null ||
                            world.Modules != null && world.Modules.OverlapsBox(building.Address.Site, cells, bottom, top, 0) ||
                            BlockedAcross(entry.Kind, site, cells, foot, false, id, ledger, sites, world.Modules))
                            break;
                        var pose = GridPose(site, building.Address, footprint, foot, toWorld);
                        ulong baseline = support != null ? SupportCheck.Baseline(entry.Footprint, pose, support) : 0;
                        ledger.Relocate(building, building.Address, foot, result.FoundationDepth, baseline);
                        return true;
                    }
                }
                // Next layer: continue a metre below this hit.
                start = targetHeight - 1;
            }
            reason = "building.lowerNone";
            return false;
        }

        /// <summary>
        /// Support of a standing building (plan §8) against the ground (scene: <c>VoxelGround</c>): updates its runtime state
        /// (paused when <see cref="SupportState.Lost"/>) and returns it.
        /// </summary>
        public static SupportState Support(int id, BuildingLedger ledger, BuildSites sites, Matrix4x4 planetToWorld,
            IPlacementGround ground, out float share)
        {
            share = 1;
            var building = ledger.Find(id);
            // A deck carries what stands on it for good (rule 5): never paused for lost support, never sinking.
            if (building != null && (building.OnDeck || PumpRules.Floats(building.Kind)))
            {
                ledger.SetSupport(building, SupportState.Carries, 1);
                return SupportState.Carries;
            }
            if (building == null || ground == null || !TryPose(building, sites, planetToWorld, out var pose)) return SupportState.Carries;
            var state = SupportCheck.Check(building.Entry.Footprint, pose, ground, building.Baseline, out share);
            ledger.SetSupport(building, state, share);
            return state;
        }
    }
}
