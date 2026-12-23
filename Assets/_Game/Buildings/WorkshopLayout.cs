using System;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Geometry of the vehicle workshop (plan §4.1), derived from its address and site only: operating point at the
    /// middle of the front edge, apron of 3 × 6 cells on its left side (−right), the walk-in hall with gate, bay, console
    /// and footpath, and the assembly zones for heavy vehicles beyond the apron. Planet-local results.
    /// </summary>
    public static class WorkshopLayout
    {
        /// <summary>Exit cells outward from the side and along it (the catalogue's kept-free apron, <see cref="ApronCells"/>).</summary>
        public const int ExitDepth = 3, ExitWidth = 6;

        private static Vector2Int Cells => BuildingCatalog.Get(BuildingKind.Workshop).Cells;

        /// <summary>Exit cells of a workshop address.</summary>
        public static RectInt Exit(GridAddress address) => BuildingCatalog.ReservedCells(BuildingKind.Workshop, address);

        /// <summary>Where the player stands for E: middle of the front edge at the foot height (planet-local).</summary>
        public static Vector3 OperatorPoint(in BuildSite site, GridAddress address, float foot) =>
            SurfaceGrid.FrontCentre(site, address, Cells, foot);

        /// <summary>Middle of the exit at the foot height (planet-local): where hover vehicles appear.</summary>
        public static Vector3 DeliveryPoint(in BuildSite site, GridAddress address, float foot)
        {
            RectInt exit = Exit(address);
            var centre = new Vector2((exit.xMin + exit.width * .5f) * SurfaceGrid.CellSize,
                (exit.yMin + exit.height * .5f) * SurfaceGrid.CellSize);
            return SurfaceGrid.PointOnPlane(site, centre, foot);
        }

        /// <summary>Direction a delivered vehicle faces: out of the exit, away from the building (planet-local unit vector).</summary>
        public static Vector3 DeliveryForward(in BuildSite site, GridAddress address) => -SurfaceGrid.Right(site, address.Turns);

        /// <summary>True if no other building stands in the exit (their kept-free areas may overlap it).</summary>
        public static bool ExitFree(BuildingLedger ledger, GridAddress address, int workshopId) =>
            ledger == null || ledger.Overlapping(address.Site, Exit(address), workshopId, false) == null;

        // ------------------------------------------------------------------ walk-in hall (new geometry)
        //
        // Hall frame: origin = centre of the hall footprint at the foot height, +z = front (operating side, the building's
        // forward), +x = right, +y = site up; metres. The members below take the hall size from their own constants, not
        // from BuildingCatalog (the catalog switches to the hall size in a later step). The registry's model root stands at
        // the front-edge middle with the model shifted by −depth/2, so the model origin is this frame's origin.

        /// <summary>Hall footprint in cells (x width along right, y depth along forward): 14 × 12 m.</summary>
        public static readonly Vector2Int HallCells = new Vector2Int(7, 6);
        /// <summary>Apron in front of the gate on the −x side (cells outward, cells along the side): 6 × 12 m.</summary>
        public static readonly Vector2Int ApronCells = new Vector2Int(3, 6);
        /// <summary>Wall thickness and clear inner height (metres).</summary>
        public const float Wall = .3f, InnerHeight = 4.5f;
        /// <summary>Vehicle gate in the −x wall: z range, width and clear height (metres).</summary>
        public const float GateZMin = -4, GateZMax = 2, GateWidth = GateZMax - GateZMin, GateHeight = 3.6f;
        /// <summary>Bay (spawn area of small vehicles) inside the hall, hall x and z ranges (metres).</summary>
        public const float BayXMin = -6.7f, BayXMax = 1.3f, BayZMin = GateZMin, BayZMax = GateZMax;
        /// <summary>Console strip along x (metres).</summary>
        public const float ConsoleXMin = 2.3f, ConsoleXMax = 6.7f;
        /// <summary>Pedestrian door in the front wall: width, height and centre x (metres).</summary>
        public const float DoorWidth = 1.4f, DoorHeight = 2.6f, DoorX = 4.5f;
        /// <summary>Footpath from the door to the console, hall z range (metres).</summary>
        public const float FootpathZMin = 3.7f, FootpathZMax = 5.7f;
        /// <summary>Lowest hall y counted as inside the bay (ground unevenness below the floor).</summary>
        public const float BayFloorTolerance = 1;
        /// <summary>Model sockets of the hall.</summary>
        public const string BaySocketName = "Bucht", ConsoleSocketName = "Bedienpult";
        /// <summary>Bay socket (hall frame); a spawned vehicle faces −x (out of the gate).</summary>
        public static readonly Vector3 BaySocket = new Vector3(-2.7f, 0, -1);
        /// <summary>Console socket (hall frame).</summary>
        public static readonly Vector3 ConsoleSocket = new Vector3(4.5f, 0, .5f);

        // ------------------------------------------------------------------ rig contract of the workshop model
        //
        // What the code expects of Building_Workshop (hall frame: +x right, +y up, +z front, metres; gate in the -x wall).
        // Every moving part is its own object that rests WITHOUT rotation, its pivot at the joint. The signals come from
        // BuildingRig, they are 0 at rest and a pure function of the order's progress (Assembly = built inside the bay).
        // A part or anchor the model does not have is skipped, nothing breaks.
        //
        //  part              parent          move, axis, way                      signal            rest (pivot)
        //  Kranbruecke       fixed           Slide x  0 .. -5.9 m (CraneTravelX)  CraneX  0..1      x 0.55 (CraneRestX), z -1, y ~4.0
        //  Krankatze         Kranbruecke     Slide z  -1.2 .. +1.2 m              CraneZ -1..1      z -1 (CraneRestZ) = middle of its way
        //  Kranhub           Krankatze       Slide y  0 .. -1.0 m (HoistStage)    Hoist   0..1      first telescope stage, drawn up
        //  Kranhaken         Kranhub         Slide y  0 .. -1.0 m (HoistStage)    Hoist   0..1      second stage with the hook
        //    anchor Kranlast (child of Kranhaken): point the load hangs from, rest (0.55, 3.66, -1); 1.66 m high when lowered
        //  Abtastring        fixed           Slide y  0 .. -3.3 m (ScanTravel)    Scan    0..1      y 3.70 (ScanRestY)
        //    horizontal light frame around the bay on four slim corner rails just outside the bay volume: inner edge at least
        //    x -6.55..1.15 and z -3.85..1.85, at most 0.12 m high; parked above the gate opening and below the crane bridge
        //  Teilelift         fixed           Slide y  0 .. +1.2 m (LiftTravel)    Lift    0..1      (2.2, floor, -0.4) (LiftSocket)
        //    print frame around the parts field: inner opening at least 1.5 m (x) by 2.6 m (z) (LiftField), rest: flush with
        //    the floor (top at most 0.03 m above it), its guide rods hang down through the floor; nothing solid inside the
        //    opening up to 3.4 m: parts rise there out of a flat glowing field in the floor (no pit needed)
        //  Drehteller        floor           Turn y   -90 .. +90 deg              Turn   -1..1      (-2.7, floor, -1) = Bucht, flush disc
        //  Schweissarm0/1    fixed           turned about y by code (WeldingArm)  Arm0/Arm1 0..1    arm 0 on the +z side, arm 1 on the -z side
        //  Oberarm0/1        Schweissarm     turned about z by code               (weight of the    shoulder pivot
        //  Unterarm0/1       Oberarm         turned about z by code                reach)           elbow pivot
        //  Werkzeugkopf0/1   Unterarm        turned about z by code                                 wrist pivot
        //    anchor Schweissspitze0/1 (child of Werkzeugkopf): the tip that welds and pulls parts with a tractor beam.
        //    The code solves the arm from the pivots it finds, so lengths are free: shoulder, elbow, wrist and tip of an arm
        //    share one z; upper arm and forearm 1.5 to 1.7 m each, head 0.4 to 0.5 m; the elbow has to bend about 150 deg.
        //    Bases stay outside the bay volume near (-5.35, 0.54, 2.72) and (0.35, 0.54, -4.58), folded at rest.
        //  Tor0..4, Tuer_L/R, Warnleuchte*, Hologramm, Hologrammring, Drehring, fans, flaps, radar: as in BuildingMotions.
        //  Statuslampe and the anchors Bucht, Ausgabe, Bedienpult stay as they are.

        /// <summary>Crane: x of the hook at rest and its way along x; middle z of the trolley and its way to either side (metres).</summary>
        public const float CraneRestX = .55f, CraneTravelX = -5.9f, CraneRestZ = -1, CraneTravelZ = 1.2f;
        /// <summary>Way of each of the two hoist stages and height of the hook's load point when drawn up (metres).</summary>
        public const float HoistStage = 1, HookRestY = 3.66f;
        /// <summary>Scan frame: height at rest and its way down (metres).</summary>
        public const float ScanRestY = 3.7f, ScanTravel = 3.3f;
        /// <summary>Print frame of the parts lift: way up (metres).</summary>
        public const float LiftTravel = 1.2f;
        /// <summary>Middle of the parts field on the floor (hall frame) and its clear opening (x, z).</summary>
        public static readonly Vector3 LiftSocket = new Vector3(2.2f, 0, -.4f);
        public static readonly Vector2 LiftField = new Vector2(1.5f, 2.6f);
        /// <summary>Largest angle of the turntable to either side (degrees at signal 1).</summary>
        public const float TurntableRange = 90;
        /// <summary>Welding arms of the model (Schweissarm0, Schweissarm1).</summary>
        public const int Arms = 2;
        /// <summary>Shoulder of a welding arm (hall frame), only for the side it reaches from; the joints come from the model.</summary>
        public static Vector3 ArmShoulder(int arm) => arm == 0 ? new Vector3(-5.35f, 1, 2.72f) : new Vector3(.35f, 1, -4.58f);
        /// <summary>Joints and tips of the crane and the arms the code reads by name (arms with their number behind it).</summary>
        public const string HookAnchorName = "Kranlast", ArmBaseName = "Schweissarm", ArmUpperName = "Oberarm",
            ArmForeName = "Unterarm", ArmHeadName = "Werkzeugkopf", ArmTipName = "Schweissspitze";

        /// <summary>Crane signal along the bay (0 … 1) for a hook at hall x.</summary>
        public static float CraneX(float x) => Mathf.Clamp01((x - CraneRestX) / CraneTravelX);
        /// <summary>Trolley signal (-1 … 1) for a hook at hall z.</summary>
        public static float CraneZ(float z) => Mathf.Clamp((z - CraneRestZ) / CraneTravelZ, -1, 1);
        /// <summary>Hoist signal (0 … 1) for a load point at hall height y.</summary>
        public static float Hoist(float y) => Mathf.Clamp01((HookRestY - y) / (2 * HoistStage));
        /// <summary>Scan frame signal (0 … 1) for a height.</summary>
        public static float Scan(float y) => Mathf.Clamp01((ScanRestY - y) / ScanTravel);
        /// <summary>
        /// Hall-frame point of a point in the frame of a vehicle in the bay (it faces −x, so its right is the hall's +z);
        /// <see cref="ToVehicle"/> is the way back.
        /// </summary>
        public static Vector3 FromVehicle(Vector3 vehicle) => BaySocket + new Vector3(-vehicle.z, vehicle.y, vehicle.x);
        /// <summary>Point in the frame of a vehicle in the bay of a hall-frame point.</summary>
        public static Vector3 ToVehicle(Vector3 hall)
        {
            Vector3 offset = hall - BaySocket;
            return new Vector3(offset.z, offset.y, -offset.x);
        }

        /// <summary>Gap between the apron and the near edge of an assembly zone, lateral and outward steps (metres).</summary>
        public const float AssemblyGap = 1, AssemblyStep = 4;
        /// <summary>Distance rows of assembly candidates (0, 4, 8 m further out).</summary>
        public const int AssemblyRows = 3;
        private static readonly float[] AssemblyLaterals = { 0, 4, -4, 8, -8 };
        /// <summary>Most assembly candidates (rows × lateral offsets).</summary>
        public static int MaxAssemblyCandidates => AssemblyRows * AssemblyLaterals.Length;

        /// <summary>Half width (x) and half depth (z) of the hall (metres).</summary>
        public static float HallHalfWidth => HallCells.x * SurfaceGrid.CellSize * .5f;
        public static float HallHalfDepth => HallCells.y * SurfaceGrid.CellSize * .5f;
        /// <summary>Apron depth outward from the −x wall (metres).</summary>
        public static float ApronDepth => ApronCells.x * SurfaceGrid.CellSize;
        /// <summary>Hall z of the gate centre: the exit axis runs along −x through it.</summary>
        public static float GateCentreZ => (GateZMin + GateZMax) * .5f;

        /// <summary>Half extents of the bay's spawn volume (x, y up to the gate height, z).</summary>
        public static Vector3 BayHalf => new Vector3((BayXMax - BayXMin) * .5f, GateHeight * .5f, (BayZMax - BayZMin) * .5f);
        /// <summary>Centre of the spawn volume (hall frame).</summary>
        public static Vector3 BayCentre => new Vector3((BayXMin + BayXMax) * .5f, GateHeight * .5f, (BayZMin + BayZMax) * .5f);

        /// <summary>Distance at which the pedestrian door and the gate open for a player (metres).</summary>
        public const float DoorReach = 3.2f, GateReach = 6;

        /// <summary>A hall-frame point stands close enough to the pedestrian door that it opens.</summary>
        public static bool NearDoor(Vector3 hall) =>
            Mathf.Abs(hall.y) < 4 && new Vector2(hall.x - DoorX, hall.z - HallHalfDepth).sqrMagnitude < DoorReach * DoorReach;

        /// <summary>A hall-frame point stands close enough to the gate opening that it opens (outside or in the bay).</summary>
        public static bool NearGate(Vector3 hall) =>
            Mathf.Abs(hall.y) < 4 && hall.x > -HallHalfWidth - GateReach && hall.x < -HallHalfWidth + GateReach &&
            hall.z > GateZMin - 2 && hall.z < GateZMax + 2;

        /// <summary>Occupied cells of a hall at an address.</summary>
        public static RectInt HallRect(GridAddress address) => SurfaceGrid.Cells(address, HallCells);

        /// <summary>Apron cells (kept free) of a hall at an address: the left (−right) side, centred on its depth.</summary>
        public static RectInt ApronRect(GridAddress address) => BuildingCatalog.ReservedCells(address, HallCells, ApronCells);

        /// <summary>Hall centre in plane coordinates plus a hall-frame offset (x right, z front) in plane coordinates.</summary>
        private static Vector2 HallPlane(GridAddress address, float x, float z)
        {
            Vector2 centre = SurfaceGrid.CentrePlane(address, HallCells);
            Vector2Int right = SurfaceGrid.RightAxis(address.Turns), forward = SurfaceGrid.ForwardAxis(address.Turns);
            return new Vector2(centre.x + right.x * x + forward.x * z, centre.y + right.y * x + forward.y * z);
        }

        /// <summary>Planet-local point of a hall-frame point (<paramref name="foot"/> = the hall's foot height).</summary>
        public static Vector3 HallPoint(in BuildSite site, GridAddress address, float foot, Vector3 hall) =>
            SurfaceGrid.PointOnPlane(site, HallPlane(address, hall.x, hall.z), foot + hall.y);

        /// <summary>
        /// Hall-frame point of a planet-local point (inverse of <see cref="HallPoint"/>; y = height above the site plane at
        /// the foot height): for <see cref="InBay"/> and <see cref="BayBlocked"/> with player and vehicle positions.
        /// </summary>
        public static Vector3 ToHall(in BuildSite site, GridAddress address, float foot, Vector3 local)
        {
            Vector2 offset = SurfaceGrid.PlanePoint(site, local) - SurfaceGrid.CentrePlane(address, HallCells);
            Vector2Int right = SurfaceGrid.RightAxis(address.Turns), forward = SurfaceGrid.ForwardAxis(address.Turns);
            return new Vector3(offset.x * right.x + offset.y * right.y, SurfaceGrid.HeightAbovePlane(site, local) - foot,
                offset.x * forward.x + offset.y * forward.y);
        }

        /// <summary>Planet-local vector of a hall-frame vector (directions keep their length).</summary>
        public static Vector3 HallDirection(in BuildSite site, GridAddress address, Vector3 hall) =>
            SurfaceGrid.Right(site, address.Turns) * hall.x + site.Up * hall.y + SurfaceGrid.Forward(site, address.Turns) * hall.z;

        /// <summary>Spawn pose of a small vehicle in the bay: the bay socket, facing out of the gate (planet-local).</summary>
        public static void BayPose(in BuildSite site, GridAddress address, float foot, out Vector3 position, out Vector3 forward)
        {
            position = HallPoint(site, address, foot, BaySocket);
            forward = ExitAxis(site, address);
        }

        /// <summary>Console socket (planet-local): where the hall's operating desk stands.</summary>
        public static Vector3 ConsolePoint(in BuildSite site, GridAddress address, float foot) =>
            HallPoint(site, address, foot, ConsoleSocket);

        /// <summary>Middle of the gate opening on the outer face of the −x wall at floor height (planet-local).</summary>
        public static Vector3 GateCentre(in BuildSite site, GridAddress address, float foot) =>
            HallPoint(site, address, foot, new Vector3(-HallHalfWidth, 0, GateCentreZ));

        /// <summary>Exit direction out of the gate: hall −x (planet-local unit vector).</summary>
        public static Vector3 ExitAxis(in BuildSite site, GridAddress address) => -SurfaceGrid.Right(site, address.Turns);

        /// <summary>True if a hall-frame point lies in the bay (x, z inside, y from just below the floor to the ceiling).</summary>
        public static bool InBay(Vector3 hallPoint) =>
            hallPoint.x >= BayXMin && hallPoint.x <= BayXMax && hallPoint.z >= BayZMin && hallPoint.z <= BayZMax &&
            hallPoint.y >= -BayFloorTolerance && hallPoint.y <= InnerHeight;

        /// <summary>
        /// True if a player or a parked vehicle (their positions converted to the hall frame by the caller) stands in the bay:
        /// a small vehicle then waits instead of appearing inside them.
        /// </summary>
        public static bool BayBlocked(ReadOnlySpan<Vector3> playersHall, ReadOnlySpan<Vector3> parkedHall)
        {
            for (int i = 0; i < playersHall.Length; i++) if (InBay(playersHall[i])) return true;
            for (int i = 0; i < parkedHall.Length; i++) if (InBay(parkedHall[i])) return true;
            return false;
        }

        /// <summary>
        /// Hall-frame centre of assembly candidate <paramref name="candidate"/> for a vehicle footprint (x width, y length
        /// along its forward). The vehicle faces −x; its near edge lies <see cref="AssemblyGap"/> beyond the apron plus
        /// 0 / 4 / 8 m per row; lateral offsets 0, +4, −4, +8, −8 m from the exit axis. Nearest first.
        /// </summary>
        public static Vector3 AssemblyCentre(Vector2 vehicleFootprint, int candidate)
        {
            int lanes = AssemblyLaterals.Length;
            int row = Mathf.Clamp(candidate, 0, MaxAssemblyCandidates - 1) / lanes;
            float lateral = AssemblyLaterals[Mathf.Clamp(candidate, 0, MaxAssemblyCandidates - 1) % lanes];
            float length = Mathf.Max(0, vehicleFootprint.y);
            float x = -HallHalfWidth - ApronDepth - AssemblyGap - row * AssemblyStep - length * .5f;
            return new Vector3(x, 0, GateCentreZ + lateral);
        }

        /// <summary>
        /// Writes up to <see cref="MaxAssemblyCandidates"/> assembly poses (planet-local, on the site plane at the foot
        /// height, forward = <see cref="ExitAxis"/>) nearest first and returns their number (limited by both arrays).
        /// </summary>
        public static int AssemblyCandidates(in BuildSite site, GridAddress address, float foot, Vector2 vehicleFootprint,
            Vector3[] positions, Vector3[] forwards)
        {
            if (positions == null || forwards == null) return 0;
            int count = Mathf.Min(MaxAssemblyCandidates, Mathf.Min(positions.Length, forwards.Length));
            Vector3 exit = ExitAxis(site, address);
            for (int i = 0; i < count; i++)
            {
                positions[i] = HallPoint(site, address, foot, AssemblyCentre(vehicleFootprint, i));
                forwards[i] = exit;
            }
            return count;
        }

        /// <summary>Cells the footprint of assembly candidate <paramref name="candidate"/> covers (pure reservation check).</summary>
        public static RectInt ZoneCells(GridAddress address, Vector2 vehicleFootprint, int candidate)
        {
            Vector3 centre = AssemblyCentre(vehicleFootprint, candidate);
            float halfLength = Mathf.Max(0, vehicleFootprint.y) * .5f, halfWidth = Mathf.Max(0, vehicleFootprint.x) * .5f;
            Vector2 a = HallPlane(address, centre.x - halfLength, centre.z - halfWidth);
            Vector2 b = HallPlane(address, centre.x + halfLength, centre.z + halfWidth);
            const float slack = 1e-4f;
            int xMin = Mathf.FloorToInt(Mathf.Min(a.x, b.x) / SurfaceGrid.CellSize + slack);
            int xMax = Mathf.CeilToInt(Mathf.Max(a.x, b.x) / SurfaceGrid.CellSize - slack);
            int yMin = Mathf.FloorToInt(Mathf.Min(a.y, b.y) / SurfaceGrid.CellSize + slack);
            int yMax = Mathf.CeilToInt(Mathf.Max(a.y, b.y) / SurfaceGrid.CellSize - slack);
            return new RectInt(xMin, yMin, Mathf.Max(0, xMax - xMin), Mathf.Max(0, yMax - yMin));
        }
    }
}
