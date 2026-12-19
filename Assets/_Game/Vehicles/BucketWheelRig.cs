using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Presentation of the bucket-wheel excavator (display only, no rules): slews the superstructure ("Oberbau") by the
    /// replicated slew angle, luffs the boom ("Ausleger") so the wheel sits at the hub of the working level, and spins
    /// the wheel ("Schaufelrad") while it digs or slews. Seat and camera anchors ("BW_Seat", "BW_Cam") follow the
    /// superstructure. The imported hierarchy is flat (Blender groups become children of the model root), so every node
    /// is posed in the vehicle's space each frame and set absolutely, which also overrides any imported clip. Without
    /// the nodes (placeholder body, older model) nothing moves and one warning is logged. In drive mode the boom is
    /// raised to its travel position and the wheel stands; the change-over to work mode lowers it onto the hub (#254).
    /// </summary>
    public sealed class BucketWheelRig : MonoBehaviour
    {
        public const float SpinDegreesPerSecond = 40, MaxLuff = 30;
        /// <summary>Boom raise in drive mode (degrees over the rest pose).</summary>
        public const float TravelLuff = 20;

        private VehicleBay bay;
        private VehicleKind kind;
        private HeavyVehicleDriver driver;
        private Transform house;
        private Transform oberbau, ausleger, rad, cam, seat;
        // Rest poses in the vehicle's space (captured once after the model was fitted).
        private Vector3 oberbauPos, auslegerPos, radPos, camPos, seatPos;
        private Quaternion oberbauRot, auslegerRot, radRot, camRot, seatRot;
        private float restElevation, spin, lastSlew;
        /// <summary>Shown share of work mode (0 travel … 1 work), eased over the change-over time.</summary>
        private float work;
        private bool ready;
        private static bool warned;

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
            if (ausleger && rad) restElevation = Elevation(radPos - auslegerPos);
            ready = true;
        }

        private void Capture(Transform node, out Vector3 position, out Quaternion rotation)
        {
            position = transform.InverseTransformPoint(node.position);
            rotation = Quaternion.Inverse(transform.rotation) * node.rotation;
        }

        private static float Elevation(Vector3 v) => Mathf.Atan2(v.y, Mathf.Max(1e-3f, v.z)) * Mathf.Rad2Deg;

        private void LateUpdate()
        {
            if (bay == null) return;
            float slew = bay.Slew(kind);
            if (house) house.localRotation = Quaternion.AngleAxis(slew, Vector3.up);
            if (!ready) return;
            Quaternion s = Quaternion.AngleAxis(slew, Vector3.up);
            Set(oberbau, Slewed(oberbauPos, s), s * oberbauRot);
            if (cam) Set(cam, Slewed(camPos, s), s * camRot);
            if (seat) Set(seat, Slewed(seatPos, s), s * seatRot);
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
            Quaternion l = Quaternion.AngleAxis(-luff, Vector3.right);
            Set(ausleger, Slewed(auslegerPos, s), s * l * auslegerRot);
            if (!rad) return;
            bool turning = (driver && driver.Digging) || Mathf.Abs(slew - lastSlew) > 1e-3f;
            lastSlew = slew;
            if (turning) spin = Mathf.Repeat(spin + SpinDegreesPerSecond * Time.deltaTime, 360);
            Vector3 wheel = l * (radPos - auslegerPos) + auslegerPos;
            Set(rad, Slewed(wheel, s), s * l * Quaternion.AngleAxis(spin, Vector3.right) * radRot);
        }

        private Vector3 Slewed(Vector3 position, Quaternion s) => s * (position - oberbauPos) + oberbauPos;

        private void Set(Transform node, Vector3 position, Quaternion rotation) =>
            node.SetPositionAndRotation(transform.TransformPoint(position), transform.rotation * rotation);

        /// <summary>World hub: the host's last job, otherwise from the replicated slew and level (guests, idle).</summary>
        private Vector3 HubWorld(float slew)
        {
            if (driver && driver.HasHub) return driver.HubWorld;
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
