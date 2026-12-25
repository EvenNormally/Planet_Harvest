using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Presentation of the bucket-wheel excavator (display only, no rules): slews the superstructure ("Oberbau") by the
    /// replicated slew angle, all the way round and eased (<see cref="ShownSlew"/>: guests get the angle ten times a
    /// second), luffs the boom ("Ausleger") so the wheel sits at the hub of the working level, and spins
    /// the wheel ("Schaufelrad") while it digs or slews. Seat and camera anchors ("BW_Seat", "BW_Cam") follow the
    /// superstructure. The two luffing cylinders ("Hubzylinder_*" on the tower, "Hubstange_*" on the boom) point at each
    /// other's pivot at every luff, the pinions ("Schwenkritzel*") roll on the ring gear. Every node is posed in the
    /// vehicle's space each frame and set absolutely, whatever its parent, which also overrides any imported clip. Without
    /// the nodes (placeholder body, older model) nothing moves and one warning is logged. In drive mode the boom is
    /// raised to its travel position and the wheel stands; the change-over to work mode lowers it onto the hub (#254).
    /// </summary>
    [DefaultExecutionOrder(-5)] // poses seat and camera anchors before the driver places the rider in its LateUpdate
    public sealed class BucketWheelRig : MonoBehaviour
    {
        public const float SpinDegreesPerSecond = 40, MaxLuff = 30;
        /// <summary>Seconds the shown slew takes to follow the replicated one.</summary>
        public const float SlewEase = .1f;
        /// <summary>A larger jump of the slew (load, reset) is shown at once (degrees).</summary>
        public const float SlewSnap = 45;
        /// <summary>Seconds the shown luff takes to follow the hub.</summary>
        public const float LuffEase = .15f;
        /// <summary>Boom raise in drive mode (degrees over the rest pose).</summary>
        public const float TravelLuff = 20;
        /// <summary>
        /// Turns of a slewing pinion per turn of the superstructure (manifest). The ring gear stands still inside the
        /// pinions, so seen from the superstructure they turn the way it slews.
        /// </summary>
        public const float PinionRatio = 11;
        /// <summary>Luffing cylinders of the model, followed by "L" or "R": barrel on the tower, rod on the boom.</summary>
        internal const string BarrelPart = "Hubzylinder_", RodPart = "Hubstange_";

        /// <summary>A part that this rig poses, with its rest pose in the vehicle's space.</summary>
        private struct Node
        {
            public Transform T;
            public Vector3 Place;
            public Quaternion Turn;
        }

        private VehicleBay bay;
        private VehicleKind kind;
        private HeavyVehicleDriver driver;
        private Transform house;
        private Transform oberbau, ausleger, rad, cam, seat;
        // Rest poses in the vehicle's space (captured once after the model was fitted).
        private Vector3 oberbauPos, auslegerPos, radPos, camPos, seatPos;
        private Quaternion oberbauRot, auslegerRot, radRot, camRot, seatRot;
        // Luffing cylinders (barrel and rod of the same index belong together) and slewing pinions, two of each.
        private readonly Node[] barrels = new Node[2], rods = new Node[2], pinions = new Node[2];
        private float restElevation, spin, lastSlew;
        private float shownSlew, slewSpeed, shownLuff, luffSpeed;
        private bool shown, luffShown;
        /// <summary>Shown share of work mode (0 travel … 1 work), eased over the change-over time.</summary>
        private float work;
        private bool ready;
        private static bool warned;

        /// <summary>Slew as shown this frame (degrees, eased towards the replicated angle the shorter way round).</summary>
        public float ShownSlew => shownSlew;
        /// <summary>How fast the shown slew turns (degrees per second, + to the right).</summary>
        public float SlewSpeed => slewSpeed;

        /// <summary>
        /// Shown angle one frame on: eased towards <paramref name="target"/> the shorter way round, at once on a jump larger
        /// than <see cref="SlewSnap"/>.
        /// </summary>
        public static float Ease(float shown, float target, ref float speed, float seconds)
        {
            if (!(seconds > 0)) return shown;
            if (Mathf.Abs(Mathf.DeltaAngle(shown, target)) > SlewSnap)
            {
                speed = 0;
                return BucketWheelSweep.Wrap(target);
            }
            return BucketWheelSweep.Wrap(Mathf.SmoothDampAngle(shown, target, ref speed, SlewEase, Mathf.Infinity, seconds));
        }

        /// <summary>Seat anchor of the model (follows the slew), null without one.</summary>
        public Transform Seat => seat;
        /// <summary>Camera anchor of the model (follows the slew), null without one.</summary>
        public Transform CameraAnchor => cam;

        internal void Initialize(VehicleBay owner, VehicleKind vehicle, HeavyVehicleDriver machine, Transform houseCollider)
        {
            bay = owner;
            kind = vehicle;
            driver = machine;
            house = houseCollider;
            oberbau = ModelLibrary.Find(transform, "Oberbau");
            ausleger = ModelLibrary.Find(transform, "Ausleger");
            rad = ModelLibrary.Find(transform, "Schaufelrad");
            cam = ModelLibrary.Find(transform, "BW_Cam");
            seat = ModelLibrary.Find(transform, "BW_Seat");
            if (!oberbau)
            {
                if (!warned) Debug.LogWarning("BucketWheelRig: model without node 'Oberbau'; the excavator does not slew.");
                warned = true;
                cam = null;
                seat = null;
                return;
            }
            Capture(oberbau, out oberbauPos, out oberbauRot);
            if (ausleger) Capture(ausleger, out auslegerPos, out auslegerRot);
            if (rad) Capture(rad, out radPos, out radRot);
            if (cam) Capture(cam, out camPos, out camRot);
            if (seat) Capture(seat, out seatPos, out seatRot);
            for (int i = 0; i < barrels.Length; i++)
            {
                string side = i == 0 ? "L" : "R";
                barrels[i] = Read(BarrelPart + side);
                rods[i] = Read(RodPart + side);
                pinions[i] = Read("Schwenkritzel" + i);
            }
            if (ausleger && rad) restElevation = Elevation(radPos - auslegerPos);
            ready = true;
        }

        private void Capture(Transform node, out Vector3 position, out Quaternion rotation)
        {
            position = transform.InverseTransformPoint(node.position);
            rotation = Quaternion.Inverse(transform.rotation) * node.rotation;
        }

        /// <summary>The named part with its rest pose; without the part (older model) the node stays empty and is skipped.</summary>
        private Node Read(string part)
        {
            var node = new Node { T = ModelLibrary.Find(transform, part) };
            if (node.T) Capture(node.T, out node.Place, out node.Turn);
            return node;
        }

        private static float Elevation(Vector3 v) => Mathf.Atan2(v.y, Mathf.Max(1e-3f, v.z)) * Mathf.Rad2Deg;

        private void LateUpdate()
        {
            if (bay == null) return;
            // The superstructure stands on the sprung undercarriage of this frame (#526).
            bay.AnimateNow(kind);
            sprung = bay.Sprung(kind, out sprungPivot, out sprungLift, out sprungTilt);
            float raw = bay.Slew(kind);
            if (!shown)
            {
                shownSlew = raw;
                shown = true;
            }
            else shownSlew = Ease(shownSlew, raw, ref slewSpeed, Time.deltaTime);
            float slew = shownSlew;
            if (house) house.localRotation = Quaternion.AngleAxis(slew, Vector3.up);
            if (!ready) return;
            Quaternion s = Quaternion.AngleAxis(slew, Vector3.up);
            Set(oberbau, Slewed(oberbauPos, s), s * oberbauRot);
            if (cam) Set(cam, Slewed(camPos, s), s * camRot);
            if (seat) Set(seat, Slewed(seatPos, s), s * seatRot);
            foreach (var pinion in pinions)
                if (pinion.T) Set(pinion.T, Slewed(pinion.Place, s), s * Quaternion.AngleAxis(slew * PinionRatio, Vector3.up) * pinion.Turn);
            if (!ausleger) return;

            // Luff: the boom turns about its pivot so the wheel centre lies on the hub (planet-radial, at the level plus
            // the cut height); in drive mode it rises to the travel position, the change-over blends between both.
            var mode = bay.Mode(kind);
            float target = mode == HeavyMode.Work || mode == HeavyMode.Arming ? 1 : 0;
            work = Mathf.MoveTowards(work, target, Time.deltaTime / HeavyControl.ExcavatorArmSeconds);
            float luff = TravelLuff;
            if (rad && work > 0)
            {
                Vector3 hub = transform.InverseTransformPoint(HubWorld(slew));
                Vector3 unslewed = Quaternion.Inverse(s) * (hub - oberbauPos) + oberbauPos;
                float cut = Mathf.Clamp(Elevation(unslewed - auslegerPos) - restElevation, -MaxLuff, MaxLuff);
                luff = Mathf.Lerp(TravelLuff, cut, work);
            }
            // The hub follows the ground under the wheel in steps of a cell: the boom takes them softly.
            shownLuff = luffShown ? Mathf.SmoothDamp(shownLuff, luff, ref luffSpeed, LuffEase) : luff;
            luffShown = true;
            luff = shownLuff;
            Quaternion l = Quaternion.AngleAxis(-luff, Vector3.right);
            Set(ausleger, Slewed(auslegerPos, s), s * l * auslegerRot);
            for (int i = 0; i < barrels.Length; i++) Reach(barrels[i], rods[i], s, l);
            if (!rad) return;
            bool turning = (driver && driver.ShownDigging) || Mathf.Abs(Mathf.DeltaAngle(lastSlew, slew)) > 1e-3f;
            lastSlew = slew;
            if (turning) spin = Mathf.Repeat(spin + SpinDegreesPerSecond * Time.deltaTime, 360);
            Vector3 wheel = l * (radPos - auslegerPos) + auslegerPos;
            Set(rad, Slewed(wheel, s), s * l * Quaternion.AngleAxis(spin, Vector3.right) * radRot);
        }

        /// <summary>
        /// One luffing cylinder in the vehicle's space, not slewed: the barrel stays at its bearing on the tower, the rod's
        /// bearing goes with the boom about <paramref name="hinge"/> to <paramref name="rodNow"/>, and both turn by
        /// <paramref name="turn"/>, the angle between their line at rest and now, so the rod slides in the barrel. Also used
        /// by <see cref="AssemblyView"/>.
        /// </summary>
        public static void Reach(Vector3 barrel, Vector3 rod, Vector3 hinge, Quaternion luff, out Vector3 rodNow, out Quaternion turn)
        {
            rodNow = luff * (rod - hinge) + hinge;
            turn = Quaternion.FromToRotation(rod - barrel, rodNow - barrel);
        }

        /// <summary>Poses one luffing cylinder at slew <paramref name="s"/> and luff <paramref name="l"/>.</summary>
        private void Reach(in Node barrel, in Node rod, Quaternion s, Quaternion l)
        {
            if (!barrel.T || !rod.T) return;
            Reach(barrel.Place, rod.Place, auslegerPos, l, out Vector3 to, out Quaternion turn);
            Set(barrel.T, Slewed(barrel.Place, s), s * turn * barrel.Turn);
            Set(rod.T, Slewed(to, s), s * turn * rod.Turn);
        }

        private Vector3 Slewed(Vector3 position, Quaternion s) => s * (position - oberbauPos) + oberbauPos;

        private void Set(Transform node, Vector3 position, Quaternion rotation)
        {
            if (sprung)
            {
                position = sprungPivot + sprungTilt * (position - sprungPivot) + sprungLift;
                rotation = sprungTilt * rotation;
            }
            node.SetPositionAndRotation(transform.TransformPoint(position), transform.rotation * rotation);
        }

        /// <summary>Where the suspension holds the model over its crawlers in this frame, in the vehicle's space.</summary>
        private bool sprung;
        private Vector3 sprungPivot, sprungLift;
        private Quaternion sprungTilt = Quaternion.identity;

        /// <summary>
        /// World hub under the shown slew, from the replicated level and cut height: the same on host and guest, and it
        /// moves with the boom instead of jumping from job to job.
        /// </summary>
        private Vector3 HubWorld(float slew)
        {
            var planet = bay.Planet;
            var stage = bay.Stage(kind);
            if (!planet) return transform.TransformPoint(radPos);
            Vector3 local = planet.transform.InverseTransformPoint(transform.position);
            Vector3 heading = planet.transform.InverseTransformDirection(transform.forward);
            float level = bay.WorkLevel(kind);
            if (!(level > 0)) level = local.magnitude + BucketWheelSweep.FloorOverlap;
            else level += bay.Aim(kind);
            return planet.transform.TransformPoint(BucketWheelSweep.Hub(local, heading, slew, VehicleUpgrades.ExcavatorBoom, level, stage.CutRadius));
        }
    }
}
