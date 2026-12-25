using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// A thrown micro singularity (alien tool 11, ENTSCHEIDUNGEN.md #118): flies ballistically under radial gravity,
    /// stops where it hits the terrain, implodes for <see cref="ImplodeSeconds"/> (pulling nearby players in) and then
    /// swallows a sphere through an <see cref="ExcavationJob"/>. The swallowed mass goes straight to orbit
    /// (<see cref="ExcavationScheduler.DeliverAll"/>); materials outside the freight program join the thrower's pack, so
    /// the material balance holds. A crater that would reach the elevator fizzles. Charges without a thrower pack are
    /// visual replicas on a guest. Pooled; flight and animation allocate nothing per frame.
    /// </summary>
    public sealed class SingularityCharge : MonoBehaviour
    {
        public const float ThrowSpeed = 26f, ThrowLift = 3f, Gravity = 9.81f;
        public const float ImplodeSeconds = 1.2f, FlashSeconds = .8f, MaxFlightSeconds = 6f;
        /// <summary>Pull on players during the implosion: reach as a multiple of the crater radius, strongest pull (m/s).</summary>
        public const float PullReach = 1.6f, MaxPull = 6f;
        private const int PoolLimit = 4;

        private static readonly Stack<SingularityCharge> Pool = new Stack<SingularityCharge>(PoolLimit);
        private static readonly List<SingularityCharge> Live = new List<SingularityCharge>(PoolLimit);
        private static readonly int TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_Glow");
        private static Material finish;

        private EarthMining miner;
        private HarvestInventory pack;
        private Clearance clearance = Clearance.Unrestricted;
        private float radius, age, phase;
        private Vector3 velocity;
        private Transform core, ring;
        private Renderer ringRenderer;
        private Light glow;
        private MaterialPropertyBlock props;

        public static int ActiveCount => Live.Count;
        public bool Stuck { get; private set; }
        public bool Imploded { get; private set; }
        public float Radius => radius;

        public static Vector3 ThrowVelocity(Vector3 forward, Vector3 up) => forward.normalized * ThrowSpeed + up.normalized * ThrowLift;

        public static SingularityCharge Launch(EarthMining miner, Vector3 origin, Vector3 velocity, float radius, HarvestInventory pack) =>
            Launch(miner, origin, velocity, radius, pack, Clearance.Unrestricted);

        /// <summary>
        /// Throws a charge whose crater only takes layers up to <paramref name="hardness"/> (Plan 3.3: H4, from stage 1
        /// H5; the heart never). A null <paramref name="pack"/> makes a visual replica without a crater.
        /// </summary>
        public static SingularityCharge Launch(EarthMining miner, Vector3 origin, Vector3 velocity, float radius, HarvestInventory pack,
            Clearance hardness)
        {
            if (!miner || !miner.Planet || !(radius > 0)) return null;
            SingularityCharge charge = null;
            while (Pool.Count > 0 && !charge) charge = Pool.Pop();
            if (!charge) charge = Create();
            charge.Begin(miner, origin, velocity, radius, pack);
            charge.clearance = hardness;
            return charge;
        }

        /// <summary>The thrower's charge that has not imploded yet (detonator), or null.</summary>
        public static SingularityCharge LiveOf(HarvestInventory thrower)
        {
            if (thrower == null) return null;
            for (int i = 0; i < Live.Count; i++)
            {
                var charge = Live[i];
                if (charge && charge.pack == thrower && !charge.Imploded) return charge;
            }
            return null;
        }

        /// <summary>
        /// Charge <paramref name="index"/> (0 … <see cref="ActiveCount"/> - 1) if it sticks in this game's ground and has not
        /// imploded yet, whoever threw it, also a replica on a guest; else null. Display only.
        /// </summary>
        internal static SingularityCharge StuckAt(EarthMining owner, int index)
        {
            var charge = Live[index];
            return charge && charge.miner == owner && charge.Stuck && !charge.Imploded ? charge : null;
        }

        /// <summary>
        /// Detonator (stage 2): the charge stops where it is and implodes at once, in flight or while it pulls. Returns
        /// false if it had already imploded.
        /// </summary>
        public bool Detonate()
        {
            if (Imploded || !miner || !miner.Planet) return false;
            if (!Stuck) Stop();
            phase = ImplodeSeconds;
            Implode();
            return true;
        }

        private static SingularityCharge Create()
        {
            if (!finish) finish = Art.FieldProps.Finish();
            var root = new GameObject("Singularitaet");
            var charge = root.AddComponent<SingularityCharge>();
            charge.core = Art.FieldProps.Part(root.transform, "Kern", PrimitiveType.Sphere, Vector3.zero, Vector3.one * .5f,
                new Color(.02f, .02f, .03f), finish).transform;
            var rim = Art.FieldProps.Part(root.transform, "Rand", PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(.9f, .015f, .9f), Color.white, Art.ModelLibrary.Glow);
            charge.ring = rim.transform;
            charge.ringRenderer = rim.GetComponent<Renderer>();
            charge.props = new MaterialPropertyBlock();
            var lamp = new GameObject("Licht").AddComponent<Light>();
            lamp.transform.SetParent(root.transform, false);
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.color = new Color(.72f, .6f, 1f);
            charge.glow = lamp;
            return charge;
        }

        private void Begin(EarthMining owner, Vector3 origin, Vector3 start, float craterRadius, HarvestInventory thrower)
        {
            miner = owner;
            pack = thrower;
            radius = craterRadius;
            velocity = start;
            age = phase = 0;
            Stuck = Imploded = false;
            transform.SetParent(owner.Planet.transform.parent, true);
            transform.SetPositionAndRotation(origin, Quaternion.identity);
            core.localScale = Vector3.one * .5f;
            ring.localScale = new Vector3(.9f, .015f, .9f);
            core.gameObject.SetActive(true);
            ring.gameObject.SetActive(true);
            glow.range = 4;
            glow.intensity = 2;
            glow.enabled = true;
            gameObject.SetActive(true);
            if (!Live.Contains(this)) Live.Add(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            if (!miner || !miner.Planet) { Finish(); return; }
            age += dt;
            ring.Rotate(0, 400 * dt, 0, Space.Self);
            if (!Stuck)
            {
                Fly(dt);
                if (age > MaxFlightSeconds) Stop();
                // The pull rises to its peak exactly at the collapse.
                if (Stuck) SoundBoard.PlayAt(SoundId.SingularityPull, transform.position);
                return;
            }
            phase += dt;
            if (!Imploded)
            {
                // Implosion: the rim swells, the core shrinks, players are drawn in.
                float t = Mathf.Clamp01(phase / ImplodeSeconds);
                ring.localScale = new Vector3(1, .02f, 1) * Mathf.Lerp(.9f, radius * .45f, t * t);
                core.localScale = Vector3.one * Mathf.Lerp(.5f, .15f, t);
                SetGlow(Color.Lerp(new Color(.8f, .7f, 1), Color.white, t), 1 + 3 * t);
                glow.range = Mathf.Lerp(4, radius * 2, t);
                glow.intensity = Mathf.Lerp(2, 9, t);
                Pull(dt);
                if (phase >= ImplodeSeconds) Implode();
                return;
            }
            float fade = Mathf.Clamp01((phase - ImplodeSeconds) / FlashSeconds);
            ring.localScale = new Vector3(1, .02f, 1) * (radius * Mathf.Lerp(.45f, 1.1f, fade));
            SetGlow(Color.white, 4 * (1 - fade));
            glow.intensity = 12 * (1 - fade);
            if (fade >= 1) Finish();
        }

        private void SetGlow(Color tint, float strength)
        {
            props.SetColor(TintId, tint);
            props.SetFloat(GlowId, strength);
            ringRenderer.SetPropertyBlock(props);
        }

        private void Fly(float dt)
        {
            Vector3 position = transform.position;
            velocity += RadialGravity.Acceleration(position, miner.Planet.transform.position, Gravity) * dt;
            Vector3 step = velocity * dt;
            float distance = step.magnitude;
            if (distance > 1e-5f && Physics.Raycast(position, step / distance, out var hit, distance + .05f,
                    Planets.Placement.PhysicsLayers.ProjectileMask, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point;
                SoundBoard.PlayAt(SoundId.SingularityStick, hit.point);
                Stop();
                return;
            }
            transform.position = position + step;
        }

        private void Stop()
        {
            Stuck = true;
            velocity = Vector3.zero;
            phase = 0;
            Vector3 up = RadialGravity.Up(transform.position, miner.Planet.transform.position);
            transform.rotation = Quaternion.FromToRotation(Vector3.up, up);
        }

        private void Pull(float dt)
        {
            float reach = radius * PullReach;
            Vector3 at = transform.position;
            foreach (var player in RadialPlayer.Active)
            {
                if (!player) continue;
                Vector3 offset = at - player.transform.position;
                float distance = offset.magnitude;
                if (distance >= reach || distance < .5f) continue;
                player.Push(offset / distance * (MaxPull * (1 - distance / reach) * dt * 4));
            }
        }

        private void Implode()
        {
            Imploded = true;
            core.gameObject.SetActive(false);
            miner.ShowImplosion(transform.position, radius);
            if (pack != null && miner.Excavations) Swallow(miner, transform.position, radius, pack, clearance);
        }

        /// <summary>Host side: the crater as an excavation into an orbit pack, delivered when it ends.</summary>
        private static void Swallow(EarthMining miner, Vector3 world, float radius, HarvestInventory pack, Clearance clearance)
        {
            var planet = miner.Planet;
            Vector3 local = planet.transform.InverseTransformPoint(world);
            if (miner.Elevator && !AlienToolRules.ClearOfElevator(local, radius,
                    planet.transform.InverseTransformPoint(miner.Elevator.transform.position), miner.Elevator.PlatformRadius))
            {
                if (pack == miner.Inventory) miner.Notify(UI.Localization.Text("alien.tooClose"));
                else miner.Crew.NoticePack(pack, "alien.tooClose");
                return;
            }
            var orbit = new HarvestInventory(AlienToolRules.CraterCapacity(radius));
            var freight = freightOf(miner);
            var gate = new CellGate(planet.Strata, clearance, Keeps(miner, freight));
            var job = new ExcavationJob(ExcavationShape.Sphere(local, radius), orbit, gate);
            if (job.FullyRefused)
            {
                // Nothing in the sphere is soft enough: no crater, the charge just fizzles.
                if (pack == miner.Inventory) miner.Notify(UI.Localization.Text("tool.tooHardAll"));
                else miner.Crew.NoticePack(pack, "tool.tooHardAll");
                return;
            }
            bool own = pack == miner.Inventory;
            job.Ended += ended => Settle(ended, pack, freight, own ? miner : null);
            if (!miner.Excavations.Enqueue(job)) miner.Excavations.RunNow(job);
        }

        private static EarthFreight freightOf(EarthMining miner) => miner.Elevator ? miner.Elevator.Freight : null;

        /// <summary>
        /// Cells the crater leaves: the elevator foundation and materials the freight program does not take (there is
        /// no orbit slot for them, and a crater of them would not fit any backpack).
        /// </summary>
        private static System.Predicate<Vector3Int> Keeps(EarthMining miner, EarthFreight freight)
        {
            var terrain = miner.Planet.Data;
            return cell => miner.IsFoundation(cell) || (freight != null && !freight.Program.Contains(terrain.MaterialAt(cell)));
        }

        /// <summary>
        /// After the crater: everything goes to orbit; materials the freight program does not take join the thrower's
        /// pack while it has room. Returns the delivered volume in cm³.
        /// </summary>
        public static long Settle(ExcavationJob job, HarvestInventory thrower, EarthFreight freight, EarthMining notify = null)
        {
            if (job == null) return 0;
            long delivered = ExcavationScheduler.DeliverAll(job.Target, freight);
            if (job.Target.Amount > 0 && thrower != null)
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++) job.Target.TransferTo(thrower, (MaterialId)m);
            if (job.Target.Amount > 0)
                Debug.LogWarning($"Singularity: {job.Target.Amount / HarvestInventory.CubicMetre} m³ left without a destination.");
            if (notify && job.Mined > 0)
                notify.Notify(UI.Localization.Format("alien.singularity", job.Mined, delivered / HarvestInventory.CubicMetre));
            return delivered;
        }

        /// <summary>B-12: removes every singularity (loading a save); nothing pulls in the loaded world.</summary>
        public static void ClearAll()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                var charge = Live[i];
                if (charge) charge.Finish();
                else Live.RemoveAt(i);
            }
        }

        private void Finish()
        {
            Live.Remove(this);
            miner = null;
            pack = null;
            if (Pool.Count >= PoolLimit) { Destroy(gameObject); return; }
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        private void OnDestroy() => Live.Remove(this);
    }
}
