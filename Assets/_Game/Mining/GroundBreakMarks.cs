using PlanetHarvest.Machines;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Ground that is about to break: cracks and glow on the terrain (EarthTerrain.shader, <c>BreakMarks</c>), at most
    /// <see cref="Most"/> marks as global shader arrays. They are read every frame from what already exists: the charge of
    /// the plasma drill and the grapple, the crawler's pulse, every pulling singularity and the working point of the nearest
    /// robots (<see cref="GroundBreak.NearestSlot"/>). Nothing is stored or sent. <see cref="Enabled"/> = false switches the
    /// whole overlay off (count 0: the shader skips it in a uniform branch).
    /// </summary>
    internal sealed class GroundBreakMarks
    {
        /// <summary>Master switch of the overlay.</summary>
        public static readonly bool Enabled = true;
        /// <summary>Marks at once; the same number as PH_BREAK_MARKS in EarthTerrain.shader.</summary>
        public const int Most = 8;
        /// <summary>Robots mark the ground up to this distance from the camera (m).</summary>
        public const float RobotReach = 45;

        /// <summary>Colour of a mark (index in the shader).</summary>
        private const float Plain = 0, Plasma = 1, Crystal = 2, Violet = 3;

        private static readonly int MarksId = Shader.PropertyToID("_PHBreakMarks"), InfoId = Shader.PropertyToID("_PHBreakInfo"),
            CountId = Shader.PropertyToID("_PHBreakCount");

        /// <summary>Planet-local place in metres and radius; strength (0 … 1) and colour.</summary>
        private readonly Vector4[] marks = new Vector4[Most], info = new Vector4[Most];
        /// <summary>Squared distance of a robot's mark to the camera, by slot.</summary>
        private readonly float[] distances = new float[Most];
        private int count, shown;

        public void Begin() => count = 0;

        private void Add(VoxelPlanet planet, Vector3 world, float radius, float heat, float kind)
        {
            if (count >= Most || !(radius > 0) || !(heat > .01f)) return;
            Set(count++, planet.transform.InverseTransformPoint(world), radius, heat, kind);
        }

        private void Set(int slot, Vector3 p, float radius, float heat, float kind)
        {
            marks[slot] = new Vector4(p.x, p.y, p.z, radius);
            info[slot] = new Vector4(Mathf.Clamp01(heat), kind, 0, 0);
        }

        /// <summary>The spot a charging hand tool aims at.</summary>
        public void Charge(VoxelPlanet planet, Vector3 world, float heat, bool plasma) =>
            Add(planet, world, plasma ? 1.6f : 2.6f, heat, plasma ? Plasma : Violet);

        public void Collect(EarthMining miner, Vector3 eye)
        {
            var planet = miner.Planet;
            var crawler = miner.Vehicles ? miner.Vehicles.Driver(VehicleKind.CrystalCrawler) : null;
            if (crawler && crawler.Charging)
            {
                float radius = crawler.PulseRadius;
                var body = crawler.transform;
                Vector3 middle = body.position + body.forward * (VehicleBay.Spec(VehicleKind.CrystalCrawler).Footprint.y * .5f +
                    radius * HeavyControl.PulseReach);
                Add(planet, middle, radius, crawler.ChargeShare, Crystal);
            }
            for (int i = 0; i < SingularityCharge.ActiveCount; i++)
            {
                var singularity = SingularityCharge.StuckAt(miner, i);
                if (singularity) Add(planet, singularity.transform.position, singularity.Radius, .8f, Violet);
            }
            // The robots share what is left; the marks before them stay.
            int first = count;
            Robots(miner.Fleet, planet, eye, first);
            Robots(miner.Sweepers, planet, eye, first);
            Robots(miner.Precision, planet, eye, first);
        }

        private void Robots(MiningRobotFleet fleet, VoxelPlanet planet, Vector3 eye, int first)
        {
            if (!fleet || first >= Most) return;
            for (int i = 0; i < fleet.Count; i++)
            {
                var body = fleet.Body(i);
                if (!body) continue;
                float distance = (body.position - eye).sqrMagnitude;
                if (distance > RobotReach * RobotReach) continue;
                int slot = GroundBreak.NearestSlot(distances, first, count, distance);
                if (slot < 0) continue;
                if (!body.TryGetComponent(out RobotRig rig) || rig.Motion == null) continue;
                float contact = rig.Motion.Contact;
                Vector3 point = rig.Motion.WorkPoint;
                if (contact < .05f || point.sqrMagnitude < 1) continue;
                Set(slot, point, 2.2f, contact * .7f, Plain);
                distances[slot] = distance;
                if (slot == count) count++;
            }
        }

        public void Push()
        {
            if (count == 0 && shown == 0) return;
            if (count > 0)
            {
                Shader.SetGlobalVectorArray(MarksId, marks);
                Shader.SetGlobalVectorArray(InfoId, info);
            }
            Shader.SetGlobalFloat(CountId, count);
            shown = count;
        }

        public void Hide()
        {
            count = shown = 0;
            Shader.SetGlobalFloat(CountId, 0);
        }
    }
}
