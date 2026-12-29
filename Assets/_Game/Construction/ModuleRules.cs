using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// What the player (or a guest's intent) asks for: a construction module at an aimed point and level. Planet-local
    /// vectors (save and network convention).
    /// </summary>
    public struct ModuleQuery
    {
        public ModuleKind Kind;
        /// <summary>Aimed point (planet-local). Floor slot: the footprint whose middle lies nearest to it in the module
        /// raster (stairs and ramps: whose foot does); edge: the nearest side of the module under it; vertex: the nearest
        /// module corner.</summary>
        public Vector3 Aim;
        /// <summary>Absolute clockwise quarter turns in the frame of the site. Floor slot: the part's forward (stairs and ramps
        /// rise towards it). Edge slot: the way the front looks, of the two normals of the line the nearer one. Vertex: unused.</summary>
        public int Turns;
        /// <summary>Level of the module above the tangent plane of its site (1 m steps, may be negative).</summary>
        public int Level;
        /// <summary>
        /// The requester aims at a standing part: its construction is meant (<see cref="Site"/>), whatever else lies there.
        /// Ignored when no part stands on that site (any more).
        /// </summary>
        public bool HasSite;
        public int Site;
        /// <summary>The address the requester saw (guest preview). A different result is refused with <c>place.gridChanged</c>.</summary>
        public bool HasExpected;
        public ModuleAddress Expected;
    }

    /// <summary>World context of a module check.</summary>
    public struct ModuleWorld
    {
        public int CompletedContracts;
        /// <summary>Muzzle radius of the height limit (<see cref="HeightLimit.TopRadiusAt"/>); 0 = no limit.</summary>
        public float TopRadius;
        /// <summary>Original surface radius at a planet-local point (cached delegate); null = only <see cref="TopRadius"/> limits.</summary>
        public Func<Vector3, float> SurfaceRadius;
        /// <summary>Radius of the indestructible planet heart; 0 = none. No part lies in it.</summary>
        public float HeartRadius;
    }

    /// <summary>Outcome of <see cref="ModuleRules.Check"/>; the geometry is filled also when the check fails (ghost).</summary>
    public struct ModuleCheck
    {
        public bool Valid;
        /// <summary>Localization key of the one reason shown (null when valid).</summary>
        public string Reason;
        public object Argument;
        /// <summary>Canonical address the module goes to.</summary>
        public ModuleAddress Address;
        /// <summary>Planet-local pose of the module origin (<see cref="ModuleRules.Pose"/>); valid when <see cref="HasPose"/>.</summary>
        public Vector3 Position;
        public Quaternion Rotation;
        public bool HasPose;
        /// <summary>Id of the site the module goes to (a planned one when <see cref="FoundsSite"/>); -1 if none could be planned.</summary>
        public int Site;
        /// <summary>A new construction frame is founded with this module.</summary>
        public bool FoundsSite;
        /// <summary>The site itself (existing, planned or a display-only frame with id -1).</summary>
        public BuildSite SiteGrid;
        /// <summary>Tangent direction the site is founded with (pass-through to <c>BuildSites.Found</c>).</summary>
        public Vector3 SiteDirection;
        /// <summary>Price that would be booked.</summary>
        public int Price;
        /// <summary>Phase of the module raster the part snapped to (<see cref="ModuleLedger.PhaseAt"/>; preview lines).</summary>
        public Vector2Int Phase;
    }

    /// <summary>Something standing on a deck (building, device); the scene layer builds this list.</summary>
    public struct DeckLoad
    {
        public int Site;
        public RectInt Cells;
        /// <summary>Level of the deck top it stands on.</summary>
        public int Level;
        /// <summary>Localization key of its name (argument of <c>construct.carries</c>).</summary>
        public string NameKey;
    }

    /// <summary>
    /// Build rules of the construction modules (pure). Modules float: no ground, slope, support or sky checks. One function
    /// for preview, confirmation and host (<see cref="Check"/>); <see cref="Place"/> books once, <see cref="Remove"/>
    /// refunds once.
    /// <para>Reason order: unknown kind (<c>place.invalid</c>), unlock (<c>place.lockedAfter</c>, argument = contracts),
    /// module limit (<c>module.limit</c>), credits (<c>place.credits</c>), site (<c>place.siteEdge</c>, <c>place.limit</c>), level
    /// range (<c>place.invalid</c>), level inside the planet heart (<c>place.inHeart</c>), footprint outside the site
    /// (<c>construct.frameEdge</c>, in a ground site <c>place.siteEdge</c>), expected address
    /// (<c>place.gridChanged</c>), overlap with modules or buildings, also of other sites (<c>place.blocked</c>), height limit
    /// (<c>place.tooHigh</c>, argument = metres over).</para>
    /// <para>Every construction has a frame of its own (<see cref="SiteKind.Frame"/>): a part joins the construction around the
    /// aimed point (<see cref="FindSite"/>), otherwise it founds a frame there. So the first part stands level at its own
    /// place, and all that joins it lies in its plane; over that plane gravity pulls along its up
    /// (<see cref="DeckField"/>). Modules carry no view direction, so a new frame takes the tangent of the nearest ground site
    /// carried to the aimed point. Constructions of saves before version 35 stand in a ground site and
    /// keep growing there.</para>
    /// </summary>
    public static class ModuleRules
    {
        /// <summary>
        /// Up to this distance (metres, in the site plane) from its parts a construction takes new parts; further away they
        /// found a frame of their own and stand level at their own place. Without it a second platform 30 m beside the first
        /// would lie in the plane of the first and lean by 5° there.
        /// </summary>
        public const float JoinReach = 12;
        /// <summary>
        /// The same upwards and downwards. A deck on the floor of a deep mine is no part of the platform high above it: that
        /// one's levels end at <see cref="ConstructionCatalog.MinLevel"/>, and the plate would hang there.
        /// </summary>
        public const float JoinHeight = 32;
        /// <summary>A frame that lost its last part and still carries a building takes parts again this close to its origin.</summary>
        public const float EmptyReach = 32;
        /// <summary>A level may lie this far (metres) inside the ideal heart sphere: the voxel surface stands off it.</summary>
        public const float HeartTolerance = 1;

        // ------------------------------------------------------------------ check

        /// <summary>Checks a module without changing anything (preview, confirmation and host use the same call).</summary>
        public static ModuleCheck Check(in ModuleQuery q, ModuleLedger modules, BuildingLedger buildings, BuildSites sites,
            EarthFreight wallet, in ModuleWorld world)
        {
            if (modules == null) throw new ArgumentNullException(nameof(modules));
            if (sites == null) throw new ArgumentNullException(nameof(sites));
            var check = new ModuleCheck { Site = -1, Rotation = Quaternion.identity };
            var entry = ConstructionCatalog.Get(q.Kind);
            if (entry == null || !SurfaceGrid.Finite(q.Aim)) return Fail(check, "place.invalid");
            check.Price = entry.Price;

            // Catalogue rules.
            string reason = null;
            object argument = null;
            int contracts = Math.Max(world.CompletedContracts, wallet != null ? wallet.CompletedContracts : 0);
            long credits = wallet != null ? wallet.Credits : 0;
            if (contracts < entry.UnlockContracts)
            {
                reason = "place.lockedAfter";
                argument = Boxed(entry.UnlockContracts);
            }
            else if (modules.Count >= ConstructionCatalog.MaxModules)
            {
                reason = "module.limit";
                argument = Boxed(ConstructionCatalog.MaxModules);
            }
            else if (credits < entry.Price)
            {
                reason = "place.credits";
                argument = Boxed(entry.Price);
            }

            // Site and address (always, for the ghost).
            string siteReason = ResolveSite(q, modules, sites, out var site, out bool founds, out bool hasSite, out Vector3 direction,
                out object siteArgument);
            check.SiteGrid = site;
            check.Site = hasSite ? site.Id : -1;
            check.FoundsSite = founds && siteReason == null;
            check.SiteDirection = direction;
            if (!hasSite)
            {
                if (reason == null) { reason = siteReason ?? "place.siteEdge"; argument = siteArgument; }
                return Fail(check, reason, argument);
            }
            var address = AddressFor(entry, site, q.Aim, q.Turns, q.Level, modules, out check.Phase, check.FoundsSite);
            check.Address = address;
            Pose(site, address, entry, out check.Position, out check.Rotation);
            check.HasPose = true;

            string placeReason = null;
            object placeArgument = null;
            if (siteReason != null)
            {
                placeReason = siteReason;
                placeArgument = siteArgument;
            }
            else if (q.Level < ConstructionCatalog.MinLevel || q.Level > ConstructionCatalog.MaxLevel) placeReason = "place.invalid";
            else if (world.HeartRadius > 0 && PlaneDistance(site, q.Level) < world.HeartRadius - HeartTolerance) placeReason = "place.inHeart";
            else if (!Fits(site, entry, address)) placeReason = site.IsFrame ? "construct.frameEdge" : "place.siteEdge";
            else if (q.HasExpected && address != q.Expected) placeReason = "place.gridChanged";
            else if (!check.FoundsSite && (modules.Overlaps(entry.Kind, address, 0) || BlockedByBuilding(entry, address, buildings)))
                placeReason = "place.blocked";
            else if (BlockedAcross(entry, site, address, modules, buildings, sites)) placeReason = "place.blocked";
            else if (world.TopRadius > 0)
            {
                Bounds(entry, out Vector3 min, out Vector3 max);
                float top = world.SurfaceRadius != null
                    ? HeightLimit.TopRadiusAt(world.TopRadius, world.SurfaceRadius(check.Position))
                    : world.TopRadius;
                placeReason = TooHigh(check.Position, check.Rotation, min, max, top, out placeArgument);
            }

            if (reason == null && placeReason != null)
            {
                reason = placeReason;
                argument = placeArgument;
            }
            check.Valid = reason == null;
            check.Reason = reason;
            check.Argument = reason != null ? argument : null;
            return check;
        }

        private static ModuleCheck Fail(ModuleCheck check, string reason, object argument = null)
        {
            check.Valid = false;
            check.Reason = reason;
            check.Argument = argument;
            return check;
        }

        /// <summary>Address of a part on an empty raster (phase of the site origin); see the overload with the ledger.</summary>
        public static ModuleAddress AddressFor(ModuleEntry entry, in BuildSite site, Vector3 aim, int turns, int level) =>
            AddressFor(entry, site, aim, turns, level, null, out _);

        /// <summary>
        /// Canonical address of a module aimed at <paramref name="aim"/> (planet-local) on a site, in the module raster
        /// (#476; step <see cref="ConstructionCatalog.ModuleCells"/>, phase from <see cref="ModuleLedger.PhaseAt"/>):
        /// <para>Floor slot: the footprint whose middle lies nearest to the point; of stairs and ramps the one whose foot
        /// (the middle of the lower edge) lies nearest to it. Plates and ramps cover whole modules;
        /// stairs (an odd number of cells) end with their upper edge on a module line and may stand on either half across.
        /// If that place is taken, the free neighbour towards the aimed point is used, so aiming at the far part of a
        /// deck extends it.</para>
        /// <para>Edge slot: the nearest side of the module under the point (ties: +y, +x, −y, −x; on a corner the side
        /// <paramref name="turns"/> face), so the part covers exactly
        /// one plate edge; its front looks along <paramref name="turns"/> (of the two normals the nearer one).</para>
        /// <para>Vertex slot: the nearest module corner.</para>
        /// <para>A plate that founds its frame (<paramref name="founds"/>) sets the raster so that its middle is the origin: it
        /// stands exactly level, also close to the planet heart.</para>
        /// </summary>
        public static ModuleAddress AddressFor(ModuleEntry entry, in BuildSite site, Vector3 aim, int turns, int level,
            ModuleLedger modules, out Vector2Int phase, bool founds = false)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            const int step = ConstructionCatalog.ModuleCells;
            Vector2 plane = SurfaceGrid.PlanePoint(site, aim);
            double u = plane.x / (double)SurfaceGrid.CellSize, v = plane.y / (double)SurfaceGrid.CellSize;
            phase = modules != null ? modules.PhaseAt(site.Id, u, v) : Vector2Int.zero;
            if (founds && entry.IsDeck)
                phase = new Vector2Int(ModuleLedger.Residue(-entry.Cells.x / 2), ModuleLedger.Residue(-entry.Cells.y / 2));
            turns &= 3;
            switch (entry.Slot)
            {
                case ModuleSlot.Floor:
                {
                    Vector2Int extent = SurfaceGrid.Extent(entry.Cells, turns), forward = SurfaceGrid.ForwardAxis(turns);
                    if (entry.Sloped)
                    {
                        // Stairs and ramps start at the aimed point: their foot lies there and they rise away from it.
                        u += forward.x * extent.x * .5;
                        v += forward.y * extent.y * .5;
                    }
                    int x = SnapAxis(u, extent.x, phase.x, forward.x, out int stepX), y = SnapAxis(v, extent.y, phase.y, forward.y, out int stepY);
                    var address = new ModuleAddress(site.Id, new Vector2Int(x, y), turns, level);
                    if (modules == null || !modules.Overlaps(entry.Kind, address, 0)) return address;
                    // Taken: the neighbour towards the aimed point, first along the axis the point lies further out on.
                    double du = (u - (x + extent.x * .5)) / extent.x, dv = (v - (y + extent.y * .5)) / extent.y;
                    var alongX = new ModuleAddress(site.Id, new Vector2Int(x + (du < 0 ? -stepX : stepX), y), turns, level);
                    var alongY = new ModuleAddress(site.Id, new Vector2Int(x, y + (dv < 0 ? -stepY : stepY)), turns, level);
                    bool yFirst = Math.Abs(dv) >= Math.Abs(du);
                    var first = yFirst ? alongY : alongX;
                    var second = yFirst ? alongX : alongY;
                    if (!modules.Overlaps(entry.Kind, first, 0)) return first;
                    return !modules.Overlaps(entry.Kind, second, 0) ? second : address;
                }
                case ModuleSlot.Edge:
                {
                    int mx = phase.x + step * FloorToInt((u - phase.x) / step), my = phase.y + step * FloorToInt((v - phase.y) / step);
                    double fx = (u - mx) / step, fy = (v - my) / step;
                    int side = 0;
                    double best = 1 - fy;
                    if (1 - fx < best) { best = 1 - fx; side = 1; }
                    if (fy < best) { best = fy; side = 2; }
                    // On a module corner (the origin of a frame that is founded here) the asked turns choose between the two lines.
                    if (fx < best || (side == 2 && fx == best && (turns & 1) != 0)) side = 3;
                    var cell = new Vector2Int(side == 1 ? mx + step : mx, side == 0 ? my + step : my);
                    int edge = (side & 1) == 0 ? 2 : 3;
                    // Front along the asked turns: of the two normals the one at most a quarter turn away.
                    int facing = edge == 2 ? turns & 2 : 1 | (turns & 2);
                    return new ModuleAddress(site.Id, cell, facing, level, edge);
                }
                default:
                {
                    int vx = phase.x + step * RoundToInt((u - phase.x) / step), vy = phase.y + step * RoundToInt((v - phase.y) / step);
                    return new ModuleAddress(site.Id, new Vector2Int(vx, vy), 0, level);
                }
            }
        }

        /// <summary>
        /// Min cell of a floor-slot footprint along one grid axis, its middle as near to <paramref name="at"/> (cells) as the
        /// raster allows. An even extent starts on a module line. An odd one along the part's forward
        /// (<paramref name="forward"/> ≠ 0: stairs) ends with its front edge on a module line; across it may start on any cell.
        /// </summary>
        private static int SnapAxis(double at, int extent, int phase, int forward, out int step)
        {
            step = ConstructionCatalog.ModuleCells;
            int residue = phase;
            if (extent % step != 0)
            {
                if (forward > 0) residue = phase - extent;
                else if (forward == 0)
                {
                    step = 1;
                    residue = 0;
                }
            }
            return residue + step * RoundToInt((at - extent * .5 - residue) / step);
        }

        /// <summary>Distance (metres) of the plane of a level from the planet centre; negative beyond the centre.</summary>
        public static double PlaneDistance(in BuildSite site, int level) =>
            new D3(site.Origin).Length + level * (double)ConstructionCatalog.LevelStep;

        /// <summary>
        /// True if the module (canonical address) lies fully inside the circle of its site, and inside the narrower one of its
        /// own level: far below the origin the plane is closer to the centre and leans sooner
        /// (<see cref="SurfaceGrid.FrameRadiusFactor"/>).
        /// </summary>
        public static bool Fits(in BuildSite site, ModuleEntry entry, ModuleAddress address)
        {
            if (entry == null || address.Site != site.Id) return false;
            double radius = Math.Min(site.Radius, SurfaceGrid.FrameRadiusFactor * PlaneDistance(site, address.Level));
            if (!(radius > 0)) return false;
            switch (entry.Slot)
            {
                case ModuleSlot.Floor:
                    var cells = ModuleLedger.FloorCells(entry, address);
                    return CornersFit(radius, cells.xMin, cells.yMin, cells.xMax, cells.yMax);
                case ModuleSlot.Edge:
                    int length = Math.Max(1, entry.Cells.x);
                    return address.Edge == 2
                        ? CornersFit(radius, address.Cell.x, address.Cell.y, address.Cell.x + length, address.Cell.y)
                        : CornersFit(radius, address.Cell.x, address.Cell.y, address.Cell.x, address.Cell.y + length);
                default:
                    return CornersFit(radius, address.Cell.x, address.Cell.y, address.Cell.x, address.Cell.y);
            }
        }

        /// <summary>Same rule as <see cref="SurfaceGrid.Fits"/> for a (possibly degenerate) rectangle given by grid coordinates.</summary>
        private static bool CornersFit(double radius, int x0, int y0, int x1, int y1)
        {
            double cell = SurfaceGrid.CellSize;
            double ax = x0 * cell, bx = x1 * cell, ay = y0 * cell, by = y1 * cell;
            double fx = Math.Max(ax * ax, bx * bx), fy = Math.Max(ay * ay, by * by);
            return fx + fy <= radius * radius;
        }

        private static bool BlockedByBuilding(ModuleEntry entry, ModuleAddress address, BuildingLedger buildings)
        {
            if (buildings == null) return false;
            for (int i = 0; i < buildings.Count; i++)
            {
                var building = buildings[i];
                if (building.Address.Site != address.Site) continue;
                BuildVolumes.Interval(building, out float bottom, out float top);
                if (ModuleLedger.ConflictsWithBox(entry, address, building.Occupied, bottom, top)) return true;
            }
            return false;
        }

        /// <summary>
        /// True if a part of <paramref name="site"/> (existing or planned) would cut into a part or a building of another
        /// site: constructions and buildings do not share a grid, so their volumes compare as boxes in space.
        /// </summary>
        private static bool BlockedAcross(ModuleEntry entry, in BuildSite site, ModuleAddress address, ModuleLedger modules,
            BuildingLedger buildings, BuildSites sites)
        {
            return modules.OverlapsAcross(ModuleLedger.BoxOf(site, entry, address, false), false, site.Id, sites) ||
                   (buildings != null &&
                    buildings.OverlappingAcross(ModuleLedger.BoxOf(site, entry, address, true), site.Id, sites) != null);
        }

        // ------------------------------------------------------------------ sites

        /// <summary>
        /// Id of the site a part aimed at a planet-local point joins, -1 when it founds a construction frame of its own:
        /// <para>the site of the part aimed at (<paramref name="preferred"/>, -1 = none) while parts stand there;</para>
        /// <para>else of the constructions whose circle holds the point the one with the nearest part (ties: lower id), if
        /// that part is within <see cref="JoinReach"/> and <see cref="JoinHeight"/>. This holds for frames and for constructions standing in a ground
        /// site (older saves) alike.</para>
        /// </summary>
        public static int FindSite(BuildSites sites, ModuleLedger modules, Vector3 aim, int preferred = -1)
        {
            if (sites == null) return -1;
            if (preferred >= 0 && sites.Has(preferred) && SiteInUse(preferred, modules)) return preferred;
            int best = -1, empty = -1;
            double nearest = double.PositiveInfinity;
            for (int i = 0; modules != null && i < sites.Count; i++)
            {
                var site = sites[i];
                if (!SurfaceGrid.Contains(site, aim)) continue;
                if (modules.CountInSite(site.Id) == 0)
                {
                    // A frame without parts lives on only while a building stands on it: it takes parts again (lowest id).
                    if (site.IsFrame && empty < 0 && SurfaceGrid.PlaneDistance(site, aim) <= EmptyReach) empty = site.Id;
                    continue;
                }
                double gap = modules.GapTo(site, aim, JoinHeight);
                if (gap >= nearest || gap > JoinReach) continue;
                nearest = gap;
                best = site.Id;
            }
            return best >= 0 ? best : empty;
        }

        /// <summary>
        /// The site of a part: the construction it joins (<see cref="FindSite"/>), or a planned new frame with its origin
        /// exactly at the aimed point. On failure a display-only frame at the point (id -1) and the reason.
        /// </summary>
        private static string ResolveSite(in ModuleQuery q, ModuleLedger modules, BuildSites sites, out BuildSite site, out bool founds,
            out bool hasSite, out Vector3 direction, out object argument)
        {
            founds = false;
            hasSite = false;
            argument = null;
            Vector3 aim = q.Aim;
            int id = FindSite(sites, modules, aim, q.HasSite ? q.Site : -1);
            if (id >= 0 && sites.TryGet(id, out site))
            {
                direction = site.Tangent;
                hasSite = true;
                return null;
            }
            direction = FoundingDirection(sites, aim);
            var result = sites.Plan(aim, direction, SiteKind.Frame, out site);
            if (result == SiteFounding.Founded)
            {
                founds = true;
                hasSite = true;
                return null;
            }
            hasSite = SurfaceGrid.TryCreateSite(-1, aim, direction, SiteKind.Frame, out site);
            if (result == SiteFounding.Limit)
            {
                argument = Boxed(BuildSites.MaxFrames);
                return "place.limit";
            }
            return "place.siteEdge";
        }

        /// <summary>
        /// Tangent of the nearest ground site (by origin distance, ties: lower id) carried to the aimed point, so that a
        /// construction runs along the buildings of its base.
        /// </summary>
        private static Vector3 FoundingDirection(BuildSites sites, Vector3 aim)
        {
            int nearest = -1;
            double best = double.MaxValue;
            for (int i = 0; i < sites.Count; i++)
            {
                if (sites[i].IsFrame) continue;
                Vector3 o = sites[i].Origin;
                double dx = (double)aim.x - o.x, dy = (double)aim.y - o.y, dz = (double)aim.z - o.z;
                double distance = dx * dx + dy * dy + dz * dz;
                if (distance < best)
                {
                    best = distance;
                    nearest = i;
                }
            }
            Vector3 direction = nearest >= 0 ? BuildSites.Transport(sites[nearest], aim) : Vector3.forward;
            if (SurfaceGrid.TryCreateSite(0, aim, direction, out _)) return direction;
            if (SurfaceGrid.TryCreateSite(0, aim, Vector3.forward, out _)) return Vector3.forward;
            return Vector3.right;
        }

        /// <summary>True while a site holds at least one module (see also <see cref="BuildRules.SiteUsed"/>; never release site 0).</summary>
        public static bool SiteInUse(int site, ModuleLedger modules) => modules != null && modules.CountInSite(site) > 0;

        // ------------------------------------------------------------------ changes

        /// <summary>
        /// Builds after a fresh, valid <see cref="Check"/> of <paramref name="kind"/>: re-checks what it can (limit, module
        /// overlap, site), books the price once (<c>EarthFreight.Spend</c>), founds the frame if needed (refunding when that
        /// fails) and enters the module. False (nothing booked or changed) when refused.
        /// </summary>
        public static bool Place(in ModuleCheck check, ModuleKind kind, ModuleLedger modules, BuildSites sites, EarthFreight wallet,
            out int id)
        {
            id = 0;
            if (modules == null || sites == null || wallet == null || !check.Valid) return false;
            var entry = ConstructionCatalog.Get(kind);
            if (entry == null || check.Price != entry.Price || modules.Count >= ConstructionCatalog.MaxModules) return false;
            var address = check.Address.Canonical(entry.Slot);
            if (address != check.Address || address.Site != check.Site) return false;
            if (address.Level < ConstructionCatalog.MinLevel || address.Level > ConstructionCatalog.MaxLevel) return false;
            if (check.FoundsSite ? sites.Has(check.Site) : !sites.Has(check.Site)) return false;
            if (!check.FoundsSite && modules.Overlaps(kind, address, 0)) return false;
            if (modules.OverlapsAcross(ModuleLedger.BoxOf(check.SiteGrid, entry, address, false), false, address.Site, sites)) return false;
            if (!wallet.Spend(entry.Price)) return false;
            if (check.FoundsSite && !BuildRules.FoundPlanned(sites, check.SiteGrid, check.SiteDirection))
            {
                wallet.Refund(entry.Price);
                return false;
            }
            id = modules.Add(kind, address);
            return true;
        }

        /// <summary>
        /// Why a module cannot be removed (key; <paramref name="argument"/> fills it), or null: a floor or platform whose cells
        /// overlap the cells of a load standing on its level carries it (<c>construct.carries</c>, argument = the load's name
        /// key). Unknown ids and every other module: null.
        /// </summary>
        public static string LockReason(int id, ModuleLedger modules, IReadOnlyList<DeckLoad> loads, out object argument)
        {
            argument = null;
            var module = modules?.Find(id);
            if (module == null || !module.Entry.IsDeck || loads == null) return null;
            for (int i = 0; i < loads.Count; i++)
            {
                var load = loads[i];
                if (load.Site != module.Address.Site || load.Level != module.Address.Level) continue;
                if (!BuildingLedger.Overlaps(module.Cells, load.Cells)) continue;
                argument = load.NameKey;
                return "construct.carries";
            }
            return null;
        }

        /// <summary>
        /// Dismantles a module: refunds 100 % of its price (<c>EarthFreight.Refund</c>) and removes it. Unknown ids
        /// (<c>place.gridChanged</c>, e.g. a second removal) and locked modules (<see cref="LockReason"/>) are refused without
        /// refund. Its build site is released when neither a module nor a building of <paramref name="buildings"/> remains
        /// there (never site 0); with <paramref name="buildings"/> or <paramref name="sites"/> null no site is released.
        /// </summary>
        public static bool Remove(int id, ModuleLedger modules, BuildingLedger buildings, BuildSites sites, IReadOnlyList<DeckLoad> loads,
            EarthFreight wallet, out int refund, out string reason, out object argument)
        {
            refund = 0;
            argument = null;
            var module = modules?.Find(id);
            if (module == null)
            {
                reason = "place.gridChanged";
                return false;
            }
            reason = LockReason(id, modules, loads, out argument);
            if (reason != null) return false;
            refund = module.Entry.Price;
            wallet?.Refund(refund);
            int site = module.Address.Site;
            modules.Remove(id);
            if (buildings != null) BuildRules.ReleaseSite(buildings, sites, site, modules);
            return true;
        }

        // ------------------------------------------------------------------ geometry

        /// <summary>
        /// Planet-local pose of a module's origin, flat in the site frame (+y = site up, not radially tilted): floor slot =
        /// footprint centre at the level, forward along the site axis of its turns; edge slot = middle of the edge at the
        /// level, forward = the normal its front looks along (<see cref="ModuleAddress.Turns"/>), local x along the edge;
        /// vertex slot = the corner at the level, turns 0. <paramref name="address"/> is canonicalised here.
        /// </summary>
        public static void Pose(in BuildSite site, ModuleAddress address, ModuleEntry entry, out Vector3 position, out Quaternion rotation)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            address = address.Canonical(entry.Slot);
            float height = address.Level * ConstructionCatalog.LevelStep;
            float cell = SurfaceGrid.CellSize;
            int turns;
            switch (entry.Slot)
            {
                case ModuleSlot.Floor:
                    turns = address.Turns;
                    position = SurfaceGrid.Centre(site, new GridAddress(address.Site, address.Cell, address.Turns), entry.Cells, height);
                    break;
                case ModuleSlot.Edge:
                    turns = address.Turns;
                    float half = Math.Max(1, entry.Cells.x) * .5f;
                    var middle = address.Edge == 2
                        ? new Vector2((address.Cell.x + half) * cell, address.Cell.y * cell)
                        : new Vector2(address.Cell.x * cell, (address.Cell.y + half) * cell);
                    position = SurfaceGrid.PointOnPlane(site, middle, height);
                    break;
                default:
                    turns = 0;
                    position = SurfaceGrid.PointOnPlane(site, new Vector2(address.Cell.x * cell, address.Cell.y * cell), height);
                    break;
            }
            rotation = Quaternion.LookRotation(SurfaceGrid.Forward(site, turns), site.Up);
        }

        /// <summary>
        /// Local box of a module relative to its <see cref="Pose"/> (+x right, +y site up, +z forward): plates
        /// [−w/2, −plate, −d/2]..[w/2, 0, d/2]; stairs and ramps from their level up to their height; edge modules their length along x,
        /// <see cref="ConstructionCatalog.WallThickness"/> along z, height up; corner posts a square post.
        /// </summary>
        public static void Bounds(ModuleEntry entry, out Vector3 min, out Vector3 max)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            float cell = SurfaceGrid.CellSize, t = ConstructionCatalog.WallThickness * .5f;
            switch (entry.Slot)
            {
                case ModuleSlot.Floor:
                    float w = entry.Cells.x * cell * .5f, d = entry.Cells.y * cell * .5f;
                    min = new Vector3(-w, entry.Sloped ? 0 : -ConstructionCatalog.PlateThickness, -d);
                    max = new Vector3(w, entry.Height, d);
                    return;
                case ModuleSlot.Edge:
                    float l = Math.Max(1, entry.Cells.x) * cell * .5f;
                    min = new Vector3(-l, 0, -t);
                    max = new Vector3(l, entry.Height, t);
                    return;
                default:
                    min = new Vector3(-t, 0, -t);
                    max = new Vector3(t, entry.Height, t);
                    return;
            }
        }

        // ------------------------------------------------------------------ height limit (shared with buildings and devices)

        private static object boxedOver;
        private static int boxedTenths = int.MinValue;

        /// <summary>
        /// Argument of <c>place.tooHigh</c>: the overshoot in metres rounded to one decimal (at least 0.1) as a boxed float.
        /// The preview checks every frame: the box is reused while the rounded value stays the same, so a resting or slowly
        /// moving ghost allocates nothing (main thread only).
        /// </summary>
        public static object TooHighArgument(float over)
        {
            double scaled = Math.Round(Math.Min(Math.Max(over, 0), 1e7) * 10.0, MidpointRounding.AwayFromZero);
            int tenths = Math.Max(1, (int)scaled);
            if (boxedOver == null || tenths != boxedTenths)
            {
                boxedOver = tenths / 10f;
                boxedTenths = tenths;
            }
            return boxedOver;
        }

        /// <summary>
        /// Checks the oriented box of a new or moved object against the height limit: <paramref name="centreLocal"/> and
        /// <paramref name="rotationLocal"/> planet-local, <paramref name="min"/>..<paramref name="max"/> its local bounds.
        /// Returns <c>place.tooHigh</c> with <paramref name="argument"/> (<see cref="TooHighArgument"/>) or null;
        /// <paramref name="topRadius"/> ≤ 0 (unknown) never refuses.
        /// </summary>
        public static string TooHigh(Vector3 centreLocal, Quaternion rotationLocal, Vector3 min, Vector3 max, float topRadius,
            out object argument)
        {
            argument = null;
            if (!(topRadius > 0)) return null;
            float highest = HeightLimit.HighestRadius(centreLocal, rotationLocal, min, max);
            if (!HeightLimit.Exceeds(highest, topRadius, out float over)) return null;
            argument = TooHighArgument(over);
            return "place.tooHigh";
        }

        private static readonly object[] boxedInts = new object[2049];

        /// <summary>Boxed small non-negative ints (reason arguments of the per-frame preview), cached; others are boxed anew.</summary>
        internal static object Boxed(int value)
        {
            if ((uint)value >= (uint)boxedInts.Length) return value;
            return boxedInts[value] ??= value;
        }

        // ------------------------------------------------------------------ helpers

        private static int FloorToInt(double value) => ClampToInt(Math.Floor(value));
        private static int RoundToInt(double value) => ClampToInt(Math.Floor(value + .5));

        private static int ClampToInt(double value)
        {
            if (double.IsNaN(value)) return 0;
            const double limit = 1 << 30;
            return (int)Math.Max(-limit, Math.Min(limit, value));
        }
    }
}
