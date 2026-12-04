using System;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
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
        /// <summary>Tangent direction the site is founded with (pass-through to <see cref="BuildSites.Found"/>).</summary>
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
        /// <summary>The ground evaluation (slope, contacts …).</summary>
        public PlacementResult Placement;
    }

    /// <summary>
    /// Build rules of the grid buildings (pure, plan §3). One function for preview, confirmation and host:
    /// <see cref="Check"/> decides, <see cref="Place"/>, <see cref="Move"/> and the others re-run it and only then book.
    /// The ground is evaluated along <see cref="SurfaceGrid.GroundLine"/> → <see cref="SurfaceGrid.Aim"/> → the caller's
    /// evaluator (scene: <c>PlanetPlacement.Evaluate</c> with zones and overlap; tests: <see cref="PlacementService.Evaluate"/>).
    /// <para>Reason order: unlock (<c>place.lockedAfter</c>, argument = contracts), depot (<c>place.needsDepot</c>), limit
    /// (<c>place.limit</c>), credits (<c>place.credits</c>), site (<c>place.siteEdge</c>, <c>place.gridChanged</c>),
    /// cells (<c>place.blocked</c>), own exit (<c>place.exitBlocked</c>), then the ground evaluator's reason.</para>
    /// <para>Founding: an aimed point outside every site founds one with its origin there. Is it too close to a site for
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
            string siteReason = ResolveSite(sites, query.Aim, direction, out var site, out bool founds, out bool hasSite,
                out Vector3 siteDirection);
            check.Site = site;
            check.HasSite = hasSite;
            check.FoundsSite = founds && siteReason == null;
            check.SiteDirection = siteDirection;
            if (!hasSite) return Fail(check, reason ?? siteReason ?? "place.noGround", reason != null ? argument : null);
            int turns = query.View.sqrMagnitude > 1e-12f ? SurfaceGrid.TurnsFacing(site, query.View) + query.Turns : query.Turns;
            var address = SurfaceGrid.Snap(site, query.Aim, turns & 3, entry.Cells);
            check.Address = address;
            if (siteReason == null && !SurfaceGrid.Fits(site, address, entry.Cells)) siteReason = "place.siteEdge";
            if (siteReason == null && entry.HasReserved && !RectFits(site, BuildingCatalog.ReservedCells(entry.Kind, address)))
                siteReason = "place.siteEdge";
            if (siteReason == null && query.HasExpected && address != query.Expected) siteReason = "place.gridChanged";

            // Cells: other buildings and their kept-free areas; then the own exit.
            string cellReason = null;
            if (siteReason == null && !check.FoundsSite)
            {
                RectInt cells = SurfaceGrid.Cells(address, entry.Cells);
                if (ledger.Overlapping(address.Site, cells, query.MovingId, true) != null) cellReason = "place.blocked";
                else if (entry.HasReserved &&
                         ledger.Overlapping(address.Site, BuildingCatalog.ReservedCells(entry.Kind, address), query.MovingId, false) != null)
                    cellReason = "place.exitBlocked";
            }

            // Ground along the ground line through the footprint centre.
            string groundReason = EvaluateGround(entry, site, address, SurfaceGrid.HeightAbovePlane(site, query.Aim), world, evaluate,
                ref check, out object groundArgument);

            if (reason == null && siteReason != null) { reason = siteReason; argument = null; }
            if (reason == null && cellReason != null) { reason = cellReason; argument = null; }
            if (reason == null && groundReason != null) { reason = groundReason; argument = groundArgument; }
            check.Valid = reason == null;
            check.Reason = reason;
            check.Argument = argument;
            return check;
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

        /// <summary>Pose of a standing building (world); false when its site is missing.</summary>
        public static bool TryPose(Building building, BuildSites sites, Matrix4x4 planetToWorld, out Pose pose)
        {
            pose = default;
            if (building == null || sites == null || !sites.TryGet(building.Address.Site, out var site)) return false;
            pose = GridPose(site, building.Address, building.Cells, building.Foot, planetToWorld);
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
        /// The site of an aimed point: the existing one containing it, or a planned new one (origin at the point, or pushed
        /// outward until the circles touch). On failure a display-only site at the point (id -1) and the reason.
        /// </summary>
        private static string ResolveSite(BuildSites sites, Vector3 aim, Vector3 direction, out BuildSite site, out bool founds,
            out bool hasSite, out Vector3 siteDirection)
        {
            founds = false;
            hasSite = false;
            siteDirection = SiteDirection(aim, direction);
            int id = sites.Find(aim);
            if (id >= 0 && sites.TryGet(id, out site))
            {
                hasSite = true;
                return null;
            }
            var result = sites.Plan(aim, siteDirection, out site);
            if (result == SiteFounding.Founded)
            {
                founds = hasSite = true;
                return null;
            }
            if (result == SiteFounding.Overlaps && TryShift(sites, aim, siteDirection, out site))
            {
                founds = hasSite = true;
                return null;
            }
            hasSite = SurfaceGrid.TryCreateSite(-1, aim, siteDirection, out site);
            return result == SiteFounding.Invalid ? "place.noGround" : "place.siteEdge";
        }

        private static Vector3 SiteDirection(Vector3 aim, Vector3 direction)
        {
            if (SurfaceGrid.TryCreateSite(0, aim, direction, out _)) return direction;
            if (SurfaceGrid.TryCreateSite(0, aim, Vector3.forward, out _)) return Vector3.forward;
            return Vector3.right;
        }

        /// <summary>
        /// Pushes a new site's origin outward from the nearest site along the great circle through the aimed point (same
        /// distance from the centre) to the smallest shift at which the circles no longer overlap; true if the aimed point
        /// lies in the planned circle. Deterministic (fixed doubling and 40 bisection steps).
        /// </summary>
        private static bool TryShift(BuildSites sites, Vector3 aim, Vector3 direction, out BuildSite planned)
        {
            planned = default;
            if (!SurfaceGrid.TryCreateSite(sites.NextId, aim, direction, out var atAim)) return false;
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < sites.Count; i++)
            {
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
        private static bool FoundPlanned(BuildSites sites, in BuildCheck check)
        {
            if (sites.Found(check.Site.Origin, check.SiteDirection, out var founded) != SiteFounding.Founded) return false;
            if (founded.Id == check.Site.Id && founded.Origin == check.Site.Origin && founded.Tangent == check.Site.Tangent) return true;
            sites.Remove(founded.Id);
            return false;
        }

        /// <summary>Removes a site (never site 0) once no building stands on it.</summary>
        private static void ReleaseSite(BuildingLedger ledger, BuildSites sites, int site)
        {
            if (site != 0 && ledger.CountInSite(site) == 0) sites.Remove(site);
        }

        /// <summary>Removes every site other than 0 without buildings (after loading older or foreign data).</summary>
        public static int PruneSites(BuildingLedger ledger, BuildSites sites)
        {
            int removed = 0;
            for (int i = sites.Count - 1; i >= 0; i--)
            {
                int id = sites[i].Id;
                if (id != 0 && ledger.CountInSite(id) == 0 && sites.Remove(id)) removed++;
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
            ulong baseline = support != null ? SupportCheck.Baseline(entry.Footprint, check.Pose, support) : 0;
            return ledger.Add(query.Kind, check.Address, check.Foot, check.FoundationDepth, baseline).Id;
        }

        /// <summary>
        /// Moves a standing building (free): content, level and flags stay, its old cells do not count as occupied. Founds
        /// a site if needed and releases the old one when it becomes empty. Clears the moving mark on success.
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
            ulong baseline = support != null ? SupportCheck.Baseline(building.Entry.Footprint, check.Pose, support) : 0;
            ledger.Relocate(building, check.Address, check.Foot, check.FoundationDepth, baseline);
            building.Moving = false;
            if (oldSite != check.Address.Site) ReleaseSite(ledger, sites, oldSite);
            return true;
        }

        /// <summary>
        /// Dismantles a building: its whole content goes into <paramref name="catcher"/> (all or nothing), 100 % of the
        /// invested credits are refunded, and its site disappears with its last building (never site 0).
        /// </summary>
        public static bool Remove(int id, BuildingLedger ledger, BuildSites sites, EarthFreight wallet, HarvestInventory catcher,
            out int refund, out string reason)
        {
            refund = 0;
            reason = null;
            var building = ledger.Find(id);
            if (building == null) { reason = "place.invalid"; return false; }
            var content = building.Content;
            if (content != null && content.Amount > 0 && !RobotHopper.TryEmptyInto(content, catcher))
            {
                reason = "building.catchFull";
                return false;
            }
            Finish(building, ledger, sites, wallet, out refund);
            return true;
        }

        /// <summary>
        /// Dismantles a building like plan §3.4: the content goes into the backpack, what does not fit into a salvage
        /// capsule at <paramref name="capsulePosition"/> (planet-local). Refused (nothing changes) when a rest would remain
        /// and no capsule can be dropped there.
        /// </summary>
        public static bool Remove(int id, BuildingLedger ledger, BuildSites sites, EarthFreight wallet, HarvestInventory pack,
            SalvageCapsules capsules, Vector3 capsulePosition, out int refund, out string reason)
        {
            refund = 0;
            reason = null;
            var building = ledger.Find(id);
            if (building == null) { reason = "place.invalid"; return false; }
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
            Finish(building, ledger, sites, wallet, out refund);
            return true;
        }

        private static void Finish(Building building, BuildingLedger ledger, BuildSites sites, EarthFreight wallet, out int refund)
        {
            refund = building.Entry.Invested(building.Level);
            wallet?.Refund(refund);
            int site = building.Address.Site;
            ledger.Remove(building.Id);
            ReleaseSite(ledger, sites, site);
        }

        /// <summary>Why a building cannot be raised to its next level (key; argument fills it), or null.</summary>
        public static string UpgradeProblem(Building building, int completedContracts, long credits, out object argument)
        {
            argument = null;
            if (building == null) return "place.invalid";
            int next = building.Level + 1;
            if (next >= building.Entry.Tiers) return "building.maxLevel";
            return CatalogProblem(building.Entry, next, completedContracts, credits, 0, -1, out argument);
        }

        /// <summary>Raises a building to its next level for that level's price (booked once); storage grows with it.</summary>
        public static bool Upgrade(int id, BuildingLedger ledger, EarthFreight wallet, out string reason, out object argument)
        {
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));
            var building = ledger.Find(id);
            reason = UpgradeProblem(building, wallet.CompletedContracts, wallet.Credits, out argument);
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
            var entry = building.Entry;
            Matrix4x4 toWorld = world.PlanetToWorld, toLocal = toWorld.inverse;
            float start = building.Foot + .5f;
            for (int attempt = 0; attempt < LowerAttempts; attempt++)
            {
                float depth = building.Foot - start + LowerDepth;
                if (!(depth > 0)) break;
                SurfaceGrid.GroundLine(site, building.Address, entry.Cells, start, toWorld, out Vector3 origin, out Vector3 direction);
                if (!world.Ground.Cast(origin, direction, depth, out float hit, out _)) break;
                Vector3 target = origin + direction * hit;
                float targetHeight = SurfaceGrid.HeightAbovePlane(site, toLocal.MultiplyPoint3x4(target));
                var result = Evaluate(entry, site, building.Address, target, world, evaluate);
                if (result.Valid)
                {
                    float foot = SurfaceGrid.HeightAbovePlane(site, toLocal.MultiplyPoint3x4(result.Pose.position));
                    if (foot <= building.Foot - LowerMinimum)
                    {
                        var pose = GridPose(site, building.Address, entry.Cells, foot, toWorld);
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
            if (building == null || ground == null || !TryPose(building, sites, planetToWorld, out var pose)) return SupportState.Carries;
            var state = SupportCheck.Check(building.Entry.Footprint, pose, ground, building.Baseline, out share);
            ledger.SetSupport(building, state, share);
            return state;
        }
    }
}
