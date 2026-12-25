using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// What is heard of an assembly this frame (<see cref="AssemblyView.Cue"/>): ways of the workshop's machines whose
    /// change is their movement, and the strongest seam. Follows from the order's progress like the picture itself.
    /// </summary>
    public struct AssemblyCue
    {
        /// <summary>Middle of the assembly place, and the seam being welded (world).</summary>
        public Vector3 Place, Seam;
        /// <summary>Way of crane and hoist (shares of their full ways, added up) and angle of the turntable (degrees); 0 outside the bay.</summary>
        public float Crane, Turn;
        /// <summary>Strength of the strongest weld, 0 … 1.</summary>
        public float Weld;
        /// <summary>Moves the welding arms have begun so far (<see cref="AssemblyPlan.ArmMoves"/>).</summary>
        public int ArmMoves;
    }

    /// <summary>
    /// Picture of the workshop orders that have their place (plan §4): a blueprint of the vehicle is scanned into the air, the
    /// chassis rises out of a glowing field, load after load is brought round it, docked and welded, then everything runs
    /// through a test. Hover vehicles are built in the bay with crane, arms and turntable of the hall
    /// (<see cref="Drive"/>), heavy ones in the marked zone in front of it by two to four build drones.
    /// <para>The way of every part is a pure function of the order's saved progress (<see cref="AssemblyPlan"/>,
    /// <see cref="AssemblyTest"/>), so loading and a guest show the same step; only sparks and flicker are local. Purely
    /// visual: no colliders, nothing is owned before <see cref="VehicleOrders.AdvancePlaced"/> delivers. Owned by
    /// <see cref="VehicleBay"/>, which calls <see cref="Sync"/> every frame; no allocations after a picture was built.</para>
    /// </summary>
    public sealed class AssemblyView
    {
        /// <summary>Scene object of an assembly (test contract): <c>Montage:&lt;VehicleKind&gt;</c>, its drones <see cref="DroneName"/>.</summary>
        public const string Prefix = "Montage:";
        public const string DroneName = "Baudrohne", ZoneName = "Montagezone";
        /// <summary>Part groups the coarse progress counts (<see cref="AssemblyPhases.RevealedGroups"/>; fewer if the model has fewer parts).</summary>
        public const int MaxGroups = 10;
        /// <summary>Margin of the marked zone around the vehicle footprint (metres).</summary>
        public const float ZoneMargin = 1;
        /// <summary>Parts field on the apron: distance from the gate wall (metres).</summary>
        private const float FieldDistance = 2.6f;
        /// <summary>One step of the movement table that reaches every signal exactly (the pose does not depend on the frame rate).</summary>
        public const float Settle = 1000;

        private enum Stand : byte { Unknown, Hidden, Moving, Placed }

        /// <summary>One model part: what it draws and where it rests.</summary>
        private sealed class Piece
        {
            public Transform Node;
            public Renderer[] Shown, Ghost;
            public Vector3 Place, Point, Scale;
            public Quaternion Rest, FromFrame, ToFrame;
            public Matrix4x4 Shift;
            public Stand Stand;
            public bool Ghosted = true;
        }

        /// <summary>One luffing cylinder of the excavator with its rest pose in the frame of <see cref="Picture.Body"/>.</summary>
        private struct Cylinder
        {
            public Transform Barrel, Rod;
            public Vector3 BarrelPlace, RodPlace;
            public Quaternion BarrelRest, RodRest;
        }

        private sealed class Picture
        {
            public Transform Root, Body, Ghost, Boom;
            public Quaternion BoomRest;
            /// <summary>Hinge of the boom (frame of <see cref="Body"/>) and its two luffing cylinders.</summary>
            public Vector3 Hinge;
            public readonly Cylinder[] Cylinders = new Cylinder[2];
            /// <summary>Peak of the dig signal in the test run; small where the tools would reach into the ground.</summary>
            public float Dig = AssemblyTest.DigPeak;
            public VehicleMotions.Table Table;
            public AssemblyPart[] List;
            public Piece[] Pieces;
            public AssemblyPlan Plan;
            public Material Blueprint, Lamps;
            public PartMotion Motion;
            public WalkerLegs Legs;
            /// <summary>Struts of the kit (#527): aimed in the test run, as the delivered vehicle aims its own.</summary>
            public StrutPairs Struts;
            /// <summary>Build drones with their anchors: tip of the welding arm (swings out with it) and start of the tractor beam.</summary>
            public Transform[] Drones, Torches, Tractors;
            public PlanetHarvest.Drones.DroneRig[] Rigs;
            public AssemblyEffects.Scaffold Scaffold;
            public AssemblyEffects.Pool Tow, Hold, Weld, Flashes, Fields, Bars;
            /// <summary>The workshop model and what the beams start from there (null while it is not known).</summary>
            public Transform Hall, Hook;
            public readonly Transform[] Tips = new Transform[WorkshopLayout.Arms];
            public Vector3 Source;
            /// <summary>Order the picture shows: its workshop and place (a change starts the picture anew) and its whole time.</summary>
            public int Workshop;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Total;
            public int Groups, Revealed;
            public bool Bay, Shown, Tested;
            /// <summary>Strongest weld of the frame shown last and its seam (world).</summary>
            public float Arc;
            public Vector3 Seam;
        }

        private readonly VehicleBay bay;
        private readonly Transform parent;
        private readonly ModelLibrary models;
        private readonly Material finish;
        private readonly Picture[] pictures = new Picture[VehicleBay.Count];
        private readonly AssemblyField[] fields = new AssemblyField[3];
        private readonly float[] signals = new float[2 * VehicleRig.Count];
        private AssemblyEffects effects;

        /// <summary>Model of workshop building <c>id</c> (its frame is the hall frame), null while it has none. Set by the building registry.</summary>
        public Func<int, Transform> WorkshopModel { get; set; }

        public AssemblyView(VehicleBay bay, Transform parent, ModelLibrary models, Material finish)
        {
            this.bay = bay;
            this.parent = parent;
            this.models = models;
            this.finish = finish;
        }

        /// <summary>An assembly picture of this type is visible now.</summary>
        public bool Visible(VehicleKind kind) => (uint)kind < (uint)pictures.Length && pictures[(int)kind] != null && pictures[(int)kind].Shown;

        /// <summary>Visible part groups of the type's picture and how many it has (0 without a picture).</summary>
        public int Revealed(VehicleKind kind, out int groups)
        {
            groups = 0;
            if (!Visible(kind)) return 0;
            groups = pictures[(int)kind].Groups;
            return Mathf.Max(0, pictures[(int)kind].Revealed);
        }

        /// <summary>Build drones of the type's picture (0 in the bay or without a picture).</summary>
        public int Drones(VehicleKind kind) => Visible(kind) ? pictures[(int)kind].Drones.Length : 0;

        /// <summary>World position of a build drone of the type's picture.</summary>
        public Vector3 DronePosition(VehicleKind kind, int drone) => pictures[(int)kind].Drones[drone].position;

        /// <summary>Plan of the type's picture, null without one (tests).</summary>
        public AssemblyPlan PlanOf(VehicleKind kind) => (uint)kind < (uint)pictures.Length ? pictures[(int)kind]?.Plan : null;

        /// <summary>
        /// Whole time of the order the type's picture showed last (an order of an older save has its own), otherwise the usual
        /// one: with it the delivered vehicle takes over the pose the assembly ended with (<see cref="VehicleRig.Settle"/>).
        /// </summary>
        public float LastTotal(VehicleKind kind)
        {
            var picture = (uint)kind < (uint)pictures.Length ? pictures[(int)kind] : null;
            return picture != null && picture.Total > 0 ? picture.Total : VehicleOrders.AssemblyDuration(kind);
        }

        /// <summary>What is heard of the type's assembly now; false without a picture. A finished one that waits is silent.</summary>
        public bool Cue(VehicleKind kind, out AssemblyCue cue)
        {
            cue = default;
            if (!Visible(kind) || pictures[(int)kind].Plan == null) return false;
            var picture = pictures[(int)kind];
            float p = bay.OrderProgress(kind);
            cue.Place = picture.Root.position;
            cue.Seam = picture.Seam;
            cue.Weld = bay.OrderWaiting(kind) ? 0 : picture.Arc;
            cue.ArmMoves = picture.Plan.ArmMoves(p);
            if (!picture.Bay) return true;
            Vector3 hook = WorkshopLayout.FromVehicle(picture.Plan.Hook(p, out float travel, out float hoist));
            cue.Crane = travel * WorkshopLayout.CraneX(hook.x) + hoist * WorkshopLayout.Hoist(hook.y);
            cue.Turn = picture.Plan.Turn(p);
            return true;
        }

        /// <summary>Shows, moves and hides the pictures after the orders' state. Call once per frame.</summary>
        public void Sync()
        {
            for (int i = 0; i < pictures.Length; i++)
            {
                var kind = (VehicleKind)i;
                bool placed = bay.OrderPlace(kind, out Vector3 position, out Quaternion rotation);
                var picture = pictures[i];
                if (!placed)
                {
                    if (picture != null && picture.Shown)
                    {
                        picture.Root.gameObject.SetActive(false);
                        picture.Shown = false;
                    }
                    continue;
                }
                if (picture == null) picture = pictures[i] = Build(kind);
                // Loading, or a guest's update after a new order, may move a shown picture to another place without a pause.
                int workshop = bay.OrderWorkshop(kind);
                bool fresh = !picture.Shown || picture.Workshop != workshop || picture.Position != position || picture.Rotation != rotation;
                if (fresh)
                {
                    picture.Root.gameObject.SetActive(true);
                    picture.Shown = true;
                    picture.Hall = null;
                    picture.Plan = null;
                    picture.Workshop = workshop;
                    picture.Position = position;
                    picture.Rotation = rotation;
                }
                picture.Total = bay.OrderTotal(kind);
                picture.Root.SetPositionAndRotation(position, rotation);
                FindHall(kind, picture);
                if (picture.Plan == null) Plan(kind, picture);
                Show(picture, bay.OrderProgress(kind), picture.Total, fresh);
            }
        }

        /// <summary>Frees what the pictures made at run time (the scene ends).</summary>
        public void Dispose()
        {
            foreach (var picture in pictures)
            {
                if (picture == null) continue;
                UnityEngine.Object.Destroy(picture.Blueprint);
                UnityEngine.Object.Destroy(picture.Lamps);
                picture.Scaffold?.Dispose();
            }
            effects?.Dispose();
        }

        // ------------------------------------------------------------------ the workshop follows the work

        /// <summary>
        /// Moves the machines of workshop <paramref name="workshop"/> with the vehicle being built in its bay (scan frame,
        /// crane, parts lift, turntable, welding arms). An order built outside only keeps the gate open; one that is
        /// finished and waits for its release moves nothing. A pure function of the order's progress.
        /// </summary>
        public void Drive(int workshop, ref BuildingRigInput input)
        {
            input.Paced = true;
            for (int i = 0; i < pictures.Length; i++)
            {
                var kind = (VehicleKind)i;
                if (bay.OrderWorkshop(kind) != workshop || !bay.OrderPlace(kind, out _, out _)) continue;
                bool inBay = VehicleOrders.BuiltInBay(kind);
                float p = bay.OrderProgress(kind);
                // The gate is open for the way out; outside, while the drones fetch parts in front of it.
                input.AtGate |= inBay ? p >= AssemblyTest.ParkStart : p < AssemblyPhases.DepartStart;
                if (bay.OrderWaiting(kind)) continue;
                input.Working = true;
                input.Progress = Mathf.Max(input.Progress, p);
                float work = AssemblyPlan.Smooth(p / .05f) * (1 - AssemblyPlan.Smooth((p - AssemblyPlan.FitEnd) / .08f));
                input.Swing = work * Mathf.Sin(p * bay.OrderTotal(kind) / BuildingRig.ReachSeconds * 2 * Mathf.PI);
                var plan = pictures[i]?.Plan;
                if (!inBay || plan == null || !pictures[i].Shown) continue;

                input.Scan = AssemblyPlan.Scan(p);
                input.Lift = plan.Lift(p);
                float turn = plan.Turn(p);
                input.Turn = turn / WorkshopLayout.TurntableRange;
                Vector3 hook = WorkshopLayout.FromVehicle(plan.Hook(p, out float travel, out float hoist));
                input.CraneX = travel * WorkshopLayout.CraneX(hook.x);
                input.CraneZ = travel * WorkshopLayout.CraneZ(hook.z);
                input.Hoist = hoist * WorkshopLayout.Hoist(hook.y);
                input.Arm0 = Tip(plan, 0, p, turn, out input.Tip0);
                input.Arm1 = Tip(plan, 1, p, turn, out input.Tip1);
            }
        }

        /// <summary>
        /// Where the tip of an arm goes (hall frame): towards its load from the arm's side, but it stops outside the vehicle;
        /// the beam covers the rest. Returns how far the arm has left its rest.
        /// </summary>
        private static float Tip(AssemblyPlan plan, int arm, float progress, float turn, out Vector3 tip)
        {
            Vector3 at = plan.Arm(arm, progress, out float radius, out float reach);
            Vector3 shoulder = WorkshopLayout.ArmShoulder(arm);
            if (reach <= 0) { tip = shoulder; return 0; }
            var swing = Quaternion.AngleAxis(turn, Vector3.up);
            Vector3 hand = Quaternion.Inverse(swing) * WorkshopLayout.ToVehicle(shoulder);
            Vector3 way = hand - at;
            float length = way.magnitude;
            if (length < .1f) { tip = shoulder; return 0; }
            way /= length;
            float stop = Mathf.Min(length - .05f, Mathf.Max(radius + .3f, Leave(plan.Box, at, way) + .2f));
            tip = WorkshopLayout.FromVehicle(swing * (at + way * stop));
            return reach;
        }

        /// <summary>Way from a point inside a box to its surface along a direction, 0 from outside.</summary>
        private static float Leave(Bounds box, Vector3 from, Vector3 way)
        {
            if (!box.Contains(from)) return 0;
            float best = float.MaxValue;
            for (int axis = 0; axis < 3; axis++)
            {
                if (Mathf.Abs(way[axis]) < 1e-4f) continue;
                best = Mathf.Min(best, ((way[axis] > 0 ? box.max[axis] : box.min[axis]) - from[axis]) / way[axis]);
            }
            return best < float.MaxValue ? Mathf.Max(0, best) : 0;
        }

        /// <summary>Looks for the workshop model of an order until it is there (after loading it may come a little later).</summary>
        private void FindHall(VehicleKind kind, Picture picture)
        {
            if (picture.Hall || WorkshopModel == null) return;
            var hall = WorkshopModel(bay.OrderWorkshop(kind));
            if (!hall) return;
            picture.Hall = hall;
            picture.Hook = ModelLibrary.Find(hall, WorkshopLayout.HookAnchorName);
            for (int a = 0; a < picture.Tips.Length; a++) picture.Tips[a] = ModelLibrary.Find(hall, WorkshopLayout.ArmTipName + a);
            if (picture.Bay) return;
            // The parts field lies in front of the real gate; the plan is made again if it is not where it was expected.
            var footprint = VehicleBay.Spec(kind).Footprint;
            Vector3 gate = picture.Root.InverseTransformPoint(
                hall.TransformPoint(new Vector3(-WorkshopLayout.HallHalfWidth - FieldDistance, 0, WorkshopLayout.GateCentreZ)));
            gate.y = Mathf.Clamp(gate.y, -1.5f, 1.5f);
            Vector3 source = gate.z < -(footprint.y * .5f + 3) && gate.magnitude < 200 ? gate : AssemblySite.DefaultSource(footprint);
            if (picture.Plan != null && (source - picture.Source).sqrMagnitude < .01f) return;
            picture.Source = source;
            picture.Plan = null;
        }

        private void Plan(VehicleKind kind, Picture picture)
        {
            var spec = VehicleBay.Spec(kind);
            if (!picture.Hall) picture.Source = AssemblySite.DefaultSource(spec.Footprint);
            var site = picture.Bay ? AssemblySite.InBay()
                : AssemblySite.Outside(spec.Footprint, spec.Size, picture.Drones.Length, VehicleOrders.AssemblyDuration(kind), picture.Source);
            picture.Plan = new AssemblyPlan(picture.List, site);
            foreach (var piece in picture.Pieces) piece.Stand = Stand.Unknown;
        }

        // ------------------------------------------------------------------ one frame of a picture

        private void Show(Picture picture, float p, float total, bool fresh)
        {
            var plan = picture.Plan;
            picture.Revealed = AssemblyPhases.RevealedGroups(p, picture.Groups);
            float turn = plan.Turn(p), dt = Time.deltaTime;
            var swing = Quaternion.AngleAxis(turn, Vector3.up);
            picture.Body.localPosition = picture.Bay ? Vector3.up * AssemblyTest.Hover(p) : Vector3.zero;
            picture.Body.localRotation = swing;
            picture.Ghost.localRotation = swing;

            float drawn = AssemblyPlan.Smooth(p / .03f) * Mathf.Lerp(.34f, .16f, AssemblyPlan.Smooth((p - AssemblyPlan.BaseStart) / .1f));
            bool ghosts = p < AssemblyPlan.FitEnd;
            if (picture.Ghost.gameObject.activeSelf != ghosts) picture.Ghost.gameObject.SetActive(ghosts);
            if (ghosts) AssemblyEffects.Strength(picture.Blueprint, drawn);
            for (int i = 0; i < picture.Pieces.Length; i++) Place(picture.Pieces[i], plan, i, p);
            Test(picture, p, total);

            Vector3 up = picture.Root.up;
            Lights(picture, plan, p);
            if (picture.Bay) InBay(picture, plan, p);
            else Outside(picture, plan, p, dt, fresh);
            Welding(picture, plan, p, dt, up);
            picture.Tow.Close();
            picture.Hold.Close();
            picture.Weld.Close();
            picture.Flashes.Close();
            picture.Fields.Close();
            picture.Bars.Close();
        }

        private static void Place(Piece piece, AssemblyPlan plan, int part, float p)
        {
            bool ghosted = plan.Ghosted(part, p);
            if (ghosted != piece.Ghosted)
            {
                piece.Ghosted = ghosted;
                foreach (var renderer in piece.Ghost) renderer.enabled = ghosted;
            }
            var stand = p <= plan.Start(part) ? Stand.Hidden : p < plan.End(part) ? Stand.Moving : Stand.Placed;
            if (stand == piece.Stand && stand != Stand.Moving) return;
            if (stand != piece.Stand)
            {
                foreach (var renderer in piece.Shown) renderer.enabled = stand != Stand.Hidden;
                piece.Stand = stand;
            }
            if (stand != Stand.Moving)
            {
                piece.Node.localPosition = piece.Place;
                piece.Node.localRotation = piece.Rest;
                piece.Node.localScale = piece.Scale;
                return;
            }
            var pose = plan.Pose(part, p);
            piece.Node.localPosition = piece.Place + piece.Shift.MultiplyVector(pose.Apply(piece.Point) - piece.Point);
            piece.Node.localRotation = piece.FromFrame * Quaternion.AngleAxis(pose.Yaw, Vector3.up) * piece.ToFrame * piece.Rest;
            piece.Node.localScale = piece.Scale * pose.Scale;
        }

        /// <summary>Lights, test run and parked pose; ends in the pose the delivered vehicle starts with.</summary>
        private void Test(Picture picture, float p, float total)
        {
            bool runs = p >= AssemblyTest.Start;
            if (!runs && !picture.Tested) return;
            // One more step after a correction backwards: everything returns to rest.
            picture.Tested = runs;
            AssemblyEffects.Glow(picture.Lamps, runs ? AssemblyTest.Lamps(p) : 0);
            AssemblyTest.Signals(p, total, signals, picture.Dig);
            picture.Motion?.Step(Settle, signals);
            picture.Legs?.Step(0, 0, 0, 0, 0);
            picture.Struts?.Aim();
            if (picture.Boom) Luff(picture, BucketWheelRig.TravelLuff * AssemblyTest.Parked(p));
        }

        /// <summary>Raises the boom of the excavator and points its cylinders at each other, as <see cref="BucketWheelRig"/> does.</summary>
        private static void Luff(Picture picture, float degrees)
        {
            var luff = Quaternion.AngleAxis(-degrees, Vector3.right);
            picture.Boom.localRotation = luff * picture.BoomRest;
            var body = picture.Body;
            foreach (var cylinder in picture.Cylinders)
            {
                if (!cylinder.Barrel || !cylinder.Rod) continue;
                BucketWheelRig.Reach(cylinder.BarrelPlace, cylinder.RodPlace, picture.Hinge, luff, out Vector3 rod, out Quaternion turn);
                cylinder.Barrel.rotation = body.rotation * turn * cylinder.BarrelRest;
                // The rod hangs on the boom, which carries it to its place; set after it.
                cylinder.Rod.SetPositionAndRotation(body.TransformPoint(rod), body.rotation * turn * cylinder.RodRest);
            }
        }

        /// <summary>Fields in the ground and the light of the scan.</summary>
        private void Lights(Picture picture, AssemblyPlan plan, float p)
        {
            int open = plan.Fields(p, fields);
            for (int i = 0; i < open; i++)
            {
                var plate = picture.Fields.Take();
                if (!plate) break;
                // Overlapping plates lie one above the other. The field opens like a shutter along the vehicle.
                plate.transform.localPosition = fields[i].Centre + Vector3.up * ((picture.Bay ? .02f : .08f) + .012f * i);
                plate.transform.localScale = new Vector3(fields[i].Size.x, 1, fields[i].Size.y * fields[i].Open);
            }
            float scan = AssemblyPlan.Scan(p);
            if (scan <= 0) return;
            var box = plan.Box;
            float high = picture.Bay ? WorkshopLayout.ScanRestY - .06f : box.max.y + .6f;
            float height = Mathf.Lerp(high, picture.Bay ? WorkshopLayout.ScanRestY - WorkshopLayout.ScanTravel - .06f : .15f, scan);
            var half = new Vector2(box.extents.x + .25f, box.extents.z + .25f);
            float thick = picture.Bay ? .025f : Mathf.Clamp(box.size.magnitude * .006f, .06f, .3f);
            AssemblyEffects.Frame(picture.Bars, new Vector3(box.center.x, height, box.center.z), half, thick);
        }

        private void InBay(Picture picture, AssemblyPlan plan, float p)
        {
            var box = plan.RootBox;
            if (p > AssemblyPlan.BaseStart && p < AssemblyPlan.BaseEnd + .02f)
            {
                // The crane pulls the chassis out of the field.
                Vector3 top = new Vector3(box.center.x, box.max.y + plan.RootHeight(p) - .05f, box.center.z);
                if (picture.Hook) AssemblyEffects.Span(picture.Tow, picture.Hook.position, picture.Root.TransformPoint(top), .22f);
            }
            // The turntable holds it up from then on, until it stands on its own.
            float hold = AssemblyPlan.Ramp(p, AssemblyPlan.BaseEnd - .05f, AssemblyPlan.BaseEnd, AssemblyTest.ParkStart, AssemblyTest.ParkStart + .04f);
            if (hold > 0)
                AssemblyEffects.Span(picture.Hold, picture.Root.position, picture.Body.TransformPoint(new Vector3(0, box.min.y + .1f, 0)),
                    Mathf.Min(1.2f, Mathf.Min(box.extents.x, box.extents.z)) * hold);
        }

        private void Outside(Picture picture, AssemblyPlan plan, float p, float dt, bool fresh)
        {
            picture.Scaffold.Pose(AssemblyPlan.Ramp(p, .005f, .075f, .88f, .94f));
            var box = plan.RootBox;
            float hold = AssemblyPlan.Ramp(p, AssemblyPlan.DroneOff - .02f, AssemblyPlan.DroneOff, AssemblyPlan.FitEnd, AssemblyPlan.FitEnd + .03f);
            float thick = Mathf.Clamp(box.size.magnitude * .012f, .12f, .5f);
            for (int post = 0; post < 4 && hold > 0; post++)
            {
                var corner = new Vector3((post & 1) == 0 ? box.min.x : box.max.x, box.max.y + plan.RootHeight(p), post < 2 ? box.min.z : box.max.z);
                corner = Vector3.Lerp(corner, new Vector3(box.center.x, corner.y - box.extents.y, box.center.z), .3f);
                AssemblyEffects.Span(picture.Hold, picture.Root.TransformPoint(picture.Scaffold.Top(post)), picture.Root.TransformPoint(corner), thick * hold);
            }
            for (int d = 0; d < picture.Drones.Length; d++)
            {
                Vector3 at = plan.Drone(d, p);
                var drone = picture.Drones[d];
                drone.localPosition = at;
                // Drones look at the vehicle's axis while they work.
                var inward = new Vector3(-at.x, 0, -at.z);
                if (inward.sqrMagnitude > .25f)
                {
                    var look = Quaternion.LookRotation(inward, Vector3.up);
                    drone.localRotation = fresh ? look : Quaternion.RotateTowards(drone.localRotation, look, 150 * dt);
                }
                bool loaded = plan.DroneLoaded(d, p), welds = false;
                for (int k = 0; k < plan.Loads && !welds; k++)
                {
                    if (p <= plan.LoadStart(k) || p >= plan.LoadEnd(k)) continue;
                    var load = plan.LoadAt(k, p);
                    if (!load.Carried || load.Drone != d) continue;
                    welds = load.Weld > .05f;
                    if (load.Hanging) Pull(picture, d, load.Centre + Vector3.up * (load.Half.y * .8f), Mathf.Clamp(load.Half.magnitude * .3f, .2f, 1));
                }
                if (p >= AssemblyPlan.BaseStart && p < AssemblyPlan.DroneOff)
                    Pull(picture, d, new Vector3(at.x, box.max.y + plan.RootHeight(p) - box.extents.y * .3f, at.z), .35f);
                if (fresh) picture.Rigs[d]?.Reset();
                picture.Rigs[d]?.Step(dt, drone.position, picture.Root.up, true, loaded, false, welds, welds);
            }
        }

        /// <summary>Tractor beam from the anchor of a drone (below its middle without one) to its load (zone frame).</summary>
        private static void Pull(Picture picture, int drone, Vector3 load, float width)
        {
            var tractor = picture.Tractors[drone];
            Vector3 from = tractor ? tractor.position : picture.Root.TransformPoint(picture.Drones[drone].localPosition + Vector3.down * .6f);
            AssemblyEffects.Span(picture.Tow, from, picture.Root.TransformPoint(load), width);
        }

        /// <summary>Tractor beams of the arms, weld beams, flashes and sparks of the loads in work.</summary>
        private void Welding(Picture picture, AssemblyPlan plan, float p, float dt, Vector3 up)
        {
            picture.Arc = 0;
            if (p <= AssemblyPlan.BaseEnd || p >= AssemblyPlan.FitEnd) return;
            var eye = Camera.main;
            // Flashes and sparks of a leviathan are seen from further away than those of a bike.
            float scale = Mathf.Clamp(plan.Box.size.magnitude * .12f, .6f, 3);
            for (int k = 0; k < plan.Loads; k++)
            {
                if (p <= plan.LoadStart(k) || p >= plan.LoadEnd(k)) continue;
                var load = plan.LoadAt(k, p);
                var tip = picture.Bay ? picture.Tips[load.Arm] : null;
                if (picture.Bay && load.Hanging && tip)
                    AssemblyEffects.Span(picture.Tow, tip.position, picture.Body.TransformPoint(load.Centre), Mathf.Clamp(load.Half.magnitude * .3f, .08f, .3f));
                if (load.Weld <= .02f) continue;
                Vector3 seam = picture.Body.TransformPoint(load.Seam), normal = picture.Body.TransformDirection(load.Normal);
                if (load.Weld > picture.Arc)
                {
                    picture.Arc = load.Weld;
                    picture.Seam = seam;
                }
                if (!picture.Bay)
                    tip = load.Carried && load.Drone < picture.Torches.Length ? picture.Torches[load.Drone] : null;
                Vector3 from = tip ? tip.position : picture.Scaffold != null ? picture.Root.TransformPoint(picture.Scaffold.Top(k)) : seam;
                AssemblyEffects.Span(picture.Weld, from, seam, .05f * scale * load.Weld);
                float flicker = .75f + .25f * Mathf.Sin(Time.time * 61 + k * 2.1f) * Mathf.Sin(Time.time * 37);
                AssemblyEffects.Flare(picture.Flashes, eye, seam, .9f * scale * load.Weld * flicker);
                effects.Sparks(seam, normal, up, 90 * dt * load.Weld, scale);
            }
        }

        // ------------------------------------------------------------------ building a picture

        private Picture Build(VehicleKind kind)
        {
            effects ??= new AssemblyEffects(parent, finish);
            var spec = VehicleBay.Spec(kind);
            var picture = new Picture { Bay = VehicleOrders.BuiltInBay(kind), Table = VehicleMotions.Of(kind) };
            picture.Root = new GameObject(Prefix + kind).transform;
            picture.Root.SetParent(parent, false);
            picture.Body = Frame(picture.Root, "Bausatz");
            var model = bay.SpawnModel(kind, picture.Body);
            RemoveColliders(picture.Body);
            // Before the parts are read: a spring hangs in a holder of its strut from here on.
            picture.Struts = StrutPairs.Create(model);
            picture.List = AssemblyParts.Read(model, picture.Body, picture.Table, out var nodes);
            // Everything that remembers rest poses is made before the first part moves.
            if (picture.Table != null)
            {
                picture.Motion = new PartMotion(model, TestMoves(picture.Table));
                picture.Legs = WalkerLegs.Create(model, picture.Table.Stroke, picture.Table.StepHeight, VehicleRig.PivotArm);
            }
            picture.Dig = AssemblyTest.PeakOf(spec.Dig);
            if (spec.Dig == VehicleDig.Strip)
            {
                picture.Boom = ModelLibrary.Find(model, "Ausleger");
                if (picture.Boom)
                {
                    picture.BoomRest = picture.Boom.localRotation;
                    picture.Hinge = picture.Body.InverseTransformPoint(picture.Boom.position);
                    for (int i = 0; i < picture.Cylinders.Length; i++) picture.Cylinders[i] = ReadCylinder(model, picture.Body, i == 0 ? "L" : "R");
                }
            }

            // The blueprint is a second copy; both lists have the same order.
            picture.Ghost = Frame(picture.Root, "Blaupause");
            var copy = bay.SpawnModel(kind, picture.Ghost);
            RemoveColliders(picture.Ghost);
            AssemblyParts.Read(copy, picture.Ghost, picture.Table, out var ghosts);
            picture.Blueprint = AssemblyEffects.Blueprint();
            picture.Lamps = AssemblyEffects.Lamps();
            AssemblyEffects.Glow(picture.Lamps, 0);
            foreach (var renderer in picture.Ghost.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = picture.Blueprint;
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var renderer in picture.Body.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                bool lit = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] != ModelLibrary.Glow) continue;
                    slots[i] = picture.Lamps;
                    lit = true;
                }
                if (lit) renderer.sharedMaterials = slots;
            }
            picture.Pieces = new Piece[nodes.Length];
            for (int i = 0; i < nodes.Length; i++) picture.Pieces[i] = MakePiece(picture.Body, nodes[i], ghosts[i]);
            // Only now: the model was fitted to its size with them.
            AssemblyParts.HideStages(model, picture.Table);
            AssemblyParts.HideStages(copy, picture.Table);
            picture.Groups = Mathf.Clamp(nodes.Length, 1, MaxGroups);

            int drones = picture.Bay ? 0 : AssemblyPhases.DroneCount(spec.Footprint);
            picture.Drones = new Transform[drones];
            picture.Torches = new Transform[drones];
            picture.Tractors = new Transform[drones];
            picture.Rigs = new PlanetHarvest.Drones.DroneRig[drones];
            for (int d = 0; d < drones; d++) picture.Drones[d] = MakeDrone(picture, d);

            picture.Tow = effects.Beams(picture.Root, effects.Tow, 8);
            picture.Hold = effects.Beams(picture.Root, effects.Hold, 4);
            picture.Weld = effects.Beams(picture.Root, effects.Weld, 8);
            picture.Flashes = effects.Flashes(picture.Root, 8);
            picture.Fields = effects.FieldPlates(picture.Root, fields.Length);
            picture.Bars = effects.Bars(picture.Root);
            if (!picture.Bay)
            {
                // Marked zone round the footprint, so nobody wonders why it is reserved.
                var zone = Frame(picture.Root, ZoneName);
                var half = new Vector2(spec.Footprint.x * .5f + ZoneMargin, spec.Footprint.y * .5f + ZoneMargin);
                var list = picture.List;
                picture.Scaffold = new AssemblyEffects.Scaffold(effects, zone, half, post => PostHeight(list, post));
            }
            picture.Root.gameObject.SetActive(false);
            return picture;
        }

        /// <summary>One luffing cylinder at rest; empty (and skipped) when the model has none.</summary>
        private static Cylinder ReadCylinder(Transform model, Transform body, string side)
        {
            var cylinder = new Cylinder
            {
                Barrel = ModelLibrary.Find(model, BucketWheelRig.BarrelPart + side), Rod = ModelLibrary.Find(model, BucketWheelRig.RodPart + side)
            };
            if (!cylinder.Barrel || !cylinder.Rod) return cylinder;
            cylinder.BarrelPlace = body.InverseTransformPoint(cylinder.Barrel.position);
            cylinder.RodPlace = body.InverseTransformPoint(cylinder.Rod.position);
            cylinder.BarrelRest = Quaternion.Inverse(body.rotation) * cylinder.Barrel.rotation;
            cylinder.RodRest = Quaternion.Inverse(body.rotation) * cylinder.Rod.rotation;
            return cylinder;
        }

        /// <summary>A post reaches over most of the vehicle but stays below parts that hang out over it.</summary>
        private static float PostHeight(AssemblyPart[] list, Vector2 post)
        {
            const float free = .5f;
            float top = 0, below = float.MaxValue;
            foreach (var part in list)
            {
                if (part.Stage) continue;
                var box = part.Bounds;
                top = Mathf.Max(top, box.max.y);
                if (post.x > box.min.x - free && post.x < box.max.x + free && post.y > box.min.z - free && post.y < box.max.z + free)
                    below = Mathf.Min(below, box.min.y - free);
            }
            return Mathf.Min(Mathf.Clamp(top * .75f, 2.5f, 9), below);
        }

        private static Transform Frame(Transform root, string name)
        {
            var frame = new GameObject(name).transform;
            frame.SetParent(root, false);
            return frame;
        }

        private static void RemoveColliders(Transform root)
        {
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
                UnityEngine.Object.Destroy(collider);
            }
        }

        private static Piece MakePiece(Transform frame, Transform node, Transform ghost)
        {
            var piece = new Piece
            {
                Node = node, Shown = AssemblyParts.RenderersOf(node), Ghost = AssemblyParts.RenderersOf(ghost),
                Place = node.localPosition, Rest = node.localRotation, Scale = node.localScale, Point = frame.InverseTransformPoint(node.position),
                Shift = node.parent.worldToLocalMatrix * frame.localToWorldMatrix
            };
            piece.ToFrame = Quaternion.Inverse(frame.rotation) * node.parent.rotation;
            piece.FromFrame = Quaternion.Inverse(piece.ToFrame);
            return piece;
        }

        private Transform MakeDrone(Picture picture, int index)
        {
            var drone = Frame(picture.Root, DroneName);
            var model = models ? models.Spawn(GameModel.TowDrone, drone, finish) : null;
            if (!model) FieldProps.Part(drone, "Rumpf", PrimitiveType.Cube, Vector3.zero, new Vector3(1.4f, .4f, 1.4f), new Color(.2f, .85f, .9f), finish);
            else
            {
                // The model's own animator would fight the table-driven parts.
                foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
                picture.Rigs[index] = PlanetHarvest.Drones.DroneRig.Create(model);
                picture.Torches[index] = ModelLibrary.Find(model, "Schweisspunkt");
                picture.Tractors[index] = ModelLibrary.Find(model, "Traktorpunkt");
            }
            RemoveColliders(drone);
            return drone;
        }

        /// <summary>
        /// The movement table of a type for the test run: ways, turns, chains and their wheels as they are; what spins is set by the seconds it has
        /// run (<see cref="AssemblyTest.Signals"/>), so the pose depends on the progress alone. Idle swaying is left out.
        /// </summary>
        public static List<MoveSpec> TestMoves(VehicleMotions.Table table)
        {
            var moves = new List<MoveSpec>(table.Moves.Length);
            foreach (var move in table.Moves)
                switch (move.Move)
                {
                    case Move.Spin:
                        moves.Add(new MoveSpec(move.Part, Move.Turn, move.Axis, move.Amount, VehicleRig.Count + move.Signal, mirror: move.Mirror));
                        break;
                    case Move.Turn:
                    case Move.Slide:
                    case Move.Swell:
                    case Move.Scroll:
                    case Move.ScrollTurn:
                    case Move.Roll:
                        moves.Add(move);
                        break;
                }
            return moves;
        }
    }
}
