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
    /// A thrown dynamite stick: flies ballistically under radial gravity (towards the planet centre, never world Y),
    /// sticks where it hits the terrain, blinks for <see cref="FuseSeconds"/> and then blasts a sphere out of the terrain
    /// through an <see cref="ExcavationJob"/>. The blasted material goes into the thrower's backpack; what does not fit
    /// is delivered straight to orbit (<see cref="ExcavationScheduler.DeliverAll"/>), so the material balance holds.
    /// Protected cells (elevator, pad) stay untouched. Charges without a backpack are visual replicas on a guest: they
    /// fly, blink, flash and push the local player, but the terrain change comes from the host.
    /// Charges are pooled; flight and blinking allocate nothing per frame.
    /// </summary>
    public sealed class DynamiteCharge : MonoBehaviour
    {
        public const float FuseSeconds = 3f;
        /// <summary>Throw speed along the view and extra lift along the local up (m/s).</summary>
        public const float ThrowSpeed = 13f, ThrowLift = 2.5f;
        /// <summary>Gravity on the flying stick (m/s², radial).</summary>
        public const float Gravity = 9.81f;
        /// <summary>Seconds the fireball and flash last after the blast.</summary>
        public const float BlastSeconds = .9f;
        /// <summary>Knockback: reach as a multiple of the blast radius, strongest push at the centre (m/s).</summary>
        public const float KnockbackReach = 2.2f, MaxKnockback = 9f;
        /// <summary>Camera shake of the local player within this distance (scaled with the blast radius).</summary>
        public const float ShakeReach = 24f, ShakeSeconds = .45f;
        private const float StickOffset = .08f, FireballSeconds = .16f;
        private const int PoolLimit = 16;

        private static readonly Stack<DynamiteCharge> Pool = new Stack<DynamiteCharge>(PoolLimit);
        private static readonly List<DynamiteCharge> Live = new List<DynamiteCharge>(PoolLimit);
        private static readonly List<Vector3Int> Mined = new List<Vector3Int>(1024);
        private static readonly int TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_Glow");
        private static Material finish;

        private EarthMining miner;
        /// <summary>Thrower's backpack; null for a visual replica.</summary>
        private HarvestInventory pack;
        private float radius, fuse, sinceBlast;
        private Vector3 velocity;
        private Transform body, fireball;
        private Renderer fireRenderer;
        private Light glow;
        private MaterialPropertyBlock props;

        /// <summary>Charges currently flying, burning or exploding (diagnostics, tests).</summary>
        public static int ActiveCount => Live.Count;
        public bool Stuck { get; private set; }
        public bool Exploded { get; private set; }
        public float Radius => radius;

        /// <summary>Initial velocity of a throw along <paramref name="forward"/> with some lift along the local up.</summary>
        public static Vector3 ThrowVelocity(Vector3 forward, Vector3 up) => forward.normalized * ThrowSpeed + up.normalized * ThrowLift;

        /// <summary>Volume that catches the blast beyond the backpack: the bounding cube of the sphere.</summary>
        public static long OverflowCapacity(float radius)
        {
            long side = Mathf.CeilToInt(2 * radius + 2);
            return side * side * side * HarvestInventory.CubicMetre;
        }

        /// <summary>
        /// Throws a charge. <paramref name="pack"/> is the thrower's backpack on the host (solo, host, or the guest's pack
        /// kept by the host); null makes a visual replica that never touches the terrain.
        /// </summary>
        public static DynamiteCharge Launch(EarthMining miner, Vector3 origin, Vector3 velocity, float radius, HarvestInventory pack)
        {
            if (!miner || !miner.Planet || !(radius > 0)) return null;
            DynamiteCharge charge = null;
            while (Pool.Count > 0 && !charge) charge = Pool.Pop();
            if (!charge) charge = Create();
            charge.Begin(miner, origin, velocity, radius, pack);
            return charge;
        }

        /// <summary>
        /// Sticks thrown from <paramref name="thrower"/>'s backpack that have not exploded yet. A save counts them back into
        /// the thrower's stock (B-12): the stick left the stock at the throw, the charge itself is not saved.
        /// </summary>
        public static int PendingSticks(HarvestInventory thrower)
        {
            int count = 0;
            if (thrower == null) return 0;
            for (int i = 0; i < Live.Count; i++)
                if (Live[i] && Live[i].pack == thrower && !Live[i].Exploded) count++;
            return count;
        }

        /// <summary>B-12: removes every charge (loading a save); nothing explodes into the loaded world.</summary>
        public static void ClearAll()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                var charge = Live[i];
                if (charge) charge.Finish();
                else Live.RemoveAt(i);
            }
        }

        private static DynamiteCharge Create()
        {
            if (!finish) finish = Art.FieldProps.Finish();
            var root = new GameObject("Dynamit");
            var charge = root.AddComponent<DynamiteCharge>();
            charge.body = new GameObject("Stange").transform;
            charge.body.SetParent(root.transform, false);
            var tube = Art.FieldProps.Part(charge.body, "Huelse", PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(.09f, .16f, .09f), new Color(.86f, .16f, .12f), finish);
            tube.transform.localRotation = Quaternion.identity;
            Art.FieldProps.Part(charge.body, "Zuendschnur", PrimitiveType.Cube, Vector3.up * .2f,
                new Vector3(.012f, .08f, .012f), new Color(.92f, .86f, .7f), finish);
            var fire = Art.FieldProps.Part(root.transform, "Feuerball", PrimitiveType.Sphere, Vector3.zero, Vector3.one,
                new Color(1, .7f, .3f), finish);
            charge.fireball = fire.transform;
            charge.fireRenderer = fire.GetComponent<Renderer>();
            charge.props = new MaterialPropertyBlock();
            var lamp = new GameObject("Licht").AddComponent<Light>();
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = Vector3.up * .3f;
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            charge.glow = lamp;
            return charge;
        }

        private void Begin(EarthMining owner, Vector3 origin, Vector3 start, float blastRadius, HarvestInventory thrower)
        {
            miner = owner;
            pack = thrower;
            radius = blastRadius;
            velocity = start;
            fuse = FuseSeconds;
            sinceBlast = 0;
            Stuck = false;
            Exploded = false;
            transform.SetParent(owner.Planet.transform.parent, true);
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(start.sqrMagnitude > 1e-6f ? start : Vector3.forward));
            body.localRotation = Quaternion.identity;
            body.gameObject.SetActive(true);
            fireball.gameObject.SetActive(false);
            glow.color = new Color(1, .2f, .12f);
            glow.range = 2.5f;
            glow.intensity = 3;
            glow.enabled = true;
            gameObject.SetActive(true);
            if (!Live.Contains(this)) Live.Add(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            if (!miner || !miner.Planet) { Finish(); return; }
            if (!Exploded)
            {
                if (!Stuck) Fly(dt);
                fuse -= dt;
                Blink();
                if (fuse <= 0) Explode();
                return;
            }
            sinceBlast += dt;
            AnimateBlast();
            if (sinceBlast >= BlastSeconds) Finish();
        }

        // The shared shake is ticked by AlienToolFx (always present, late in the frame, after the camera rigs).

        private void Fly(float dt)
        {
            Vector3 position = transform.position;
            velocity += RadialGravity.Acceleration(position, miner.Planet.transform.position, Gravity) * dt;
            Vector3 step = velocity * dt;
            float distance = step.magnitude;
            if (distance > 1e-5f && Physics.Raycast(position, step / distance, out var hit, distance + .05f,
                    Planets.Placement.PhysicsLayers.ProjectileMask, QueryTriggerInteraction.Ignore))
            {
                // Sticks on the terrain, lying along the surface.
                transform.SetPositionAndRotation(hit.point + hit.normal * StickOffset, Quaternion.FromToRotation(Vector3.up, hit.normal));
                body.localRotation = Quaternion.Euler(90, 0, 0);
                velocity = Vector3.zero;
                Stuck = true;
                SoundBoard.PlayAt(SoundId.DynamiteStick, hit.point);
                return;
            }
            transform.position = position + step;
            body.Rotate(420 * dt, 0, 260 * dt, Space.Self);
        }

        private void Blink()
        {
            // Faster blinking as the fuse burns down.
            float left = Mathf.Max(0, fuse);
            float period = Mathf.Lerp(.08f, .45f, left / FuseSeconds);
            bool lit = Mathf.Repeat(FuseSeconds - left, period) < period * .5f;
            if (lit && !glow.enabled) SoundBoard.PlayAt(SoundId.DynamiteBeep, transform.position);
            glow.enabled = lit;
        }

        private void Explode()
        {
            Exploded = true;
            sinceBlast = 0;
            body.gameObject.SetActive(false);
            fireball.gameObject.SetActive(true);
            glow.enabled = true;
            glow.color = new Color(1, .62f, .28f);
            glow.range = radius * 4;
            Vector3 at = transform.position;
            SoundBoard.PlayAt(ToolTone.Blast(Vector3.Distance(SoundBoard.EarPosition(at), at)), at);
            if (pack != null && miner.Excavations) Excavate(miner, at, radius, pack);
            Knockback(at);
            StartShake(at);
            AnimateBlast();
        }

        private void AnimateBlast()
        {
            float grow = Mathf.Clamp01(sinceBlast / FireballSeconds);
            float fade = Mathf.Clamp01((sinceBlast - FireballSeconds) / (BlastSeconds - FireballSeconds - .2f));
            fireball.localScale = Vector3.one * (radius * 2.1f * Mathf.Lerp(.2f, 1, grow) * (1 - fade));
            props.SetColor(TintId, Color.Lerp(new Color(1, .86f, .42f), new Color(.42f, .2f, .12f), fade));
            props.SetFloat(GlowId, 3 * (1 - fade));
            fireRenderer.SetPropertyBlock(props);
            glow.intensity = 14 * Mathf.Clamp01(1 - sinceBlast / .5f);
        }

        /// <summary>Host side: queues the blast as an excavation into the thrower's pack with an overflow to orbit.</summary>
        /// <summary>Gate of a blast: topsoil and sediment (H2), never the heart or protected cells.</summary>
        public static CellGate BlastGate(StrataMap strata, System.Predicate<Vector3Int> protect) =>
            new CellGate(strata, HandToolCatalog.Dynamite, protect);

        private static void Excavate(EarthMining miner, Vector3 world, float radius, HarvestInventory pack)
        {
            var planet = miner.Planet;
            var shape = ExcavationShape.Sphere(planet.transform.InverseTransformPoint(world), radius);
            var job = new ExcavationJob(shape, pack, BlastGate(planet.Strata, miner.IsFoundation),
                new HarvestInventory(OverflowCapacity(radius)))
            {
                Break = new BreakSource(BreakStyle.Blast, shape.From, radius: radius)
            };
            var notify = pack == miner.Inventory ? miner : null;
            // Too hard all around (Plan 3.4: dynamite breaks H2): the stick only flashes.
            if (job.FullyRefused)
            {
                if (notify) notify.Notify(UI.Localization.Text("tool.tooHardAll"));
                return;
            }
            var freight = miner.Elevator ? miner.Elevator.Freight : null;
            job.Ended += ended => Settle(ended, freight, notify);
            if (!miner.Excavations.Enqueue(job)) RunNow(planet, job);
        }

        /// <summary>
        /// After the job: the overflow goes straight to orbit; materials the freight program does not take join the
        /// thrower's pack while it has room. Returns the delivered volume in cm³.
        /// </summary>
        public static long Settle(ExcavationJob job, EarthFreight freight, EarthMining notify = null)
        {
            if (job == null) return 0;
            long delivered = ExcavationScheduler.DeliverAll(job.Overflow, freight);
            if (job.Overflow != null && job.Overflow.Amount > 0)
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++) job.Overflow.TransferTo(job.Target, (MaterialId)m);
            if (job.Overflow != null && job.Overflow.Amount > 0)
                Debug.LogWarning($"Dynamite: {job.Overflow.Amount / HarvestInventory.CubicMetre} m³ left without a destination (no freight program).");
            if (notify && job.Mined > 0)
                notify.Notify(delivered > 0
                    ? UI.Localization.Format("dynamite.blastDelivered", job.Mined, delivered / HarvestInventory.CubicMetre)
                    : UI.Localization.Format("dynamite.blast", job.Mined));
            return delivered;
        }

        /// <summary>Fallback when the scheduler queue is full: the blast runs at once (rare, one frame spike).</summary>
        private static void RunNow(VoxelPlanet planet, ExcavationJob job)
        {
            using (planet.Batch())
            using (planet.Breaking(job.Break))
            {
                while (job.Running)
                {
                    Mined.Clear();
                    job.Step(planet.Data, 1 << 20, Mined);
                    foreach (var cell in Mined) planet.Changed(cell, true);
                }
            }
            Mined.Clear();
        }

        /// <summary>Pushes every local player near the blast away from it and a little upwards (radial up).</summary>
        private void Knockback(Vector3 at)
        {
            float reach = radius * KnockbackReach;
            Vector3 centre = miner.Planet.transform.position;
            foreach (var player in RadialPlayer.Active)
            {
                if (!player) continue;
                Vector3 position = player.transform.position;
                Vector3 offset = position - at;
                float distance = offset.magnitude;
                if (distance >= reach) continue;
                Vector3 up = RadialGravity.Up(position, centre);
                Vector3 away = Vector3.ProjectOnPlane(distance > .01f ? offset / distance : up, up).normalized;
                float push = 1 - distance / reach;
                player.Push((away * .8f + up * .7f) * (MaxKnockback * push));
                if (player.gameObject == miner.gameObject) SoundBoard.Play(SoundId.Knockback, Mathf.Lerp(.4f, 1, push));
            }
        }

        // Camera shake of the local view, shared with the singularity (ViewShake).
        private void StartShake(Vector3 at) => ViewShake.Start(miner.View, at, ShakeReach * radius / 3.5f, .22f, ShakeSeconds);

        private void Finish()
        {
            Live.Remove(this);
            miner = null;
            pack = null;
            if (Pool.Count >= PoolLimit) { Destroy(gameObject); return; }
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        private void OnDestroy()
        {
            Live.Remove(this);
            if (Live.Count == 0 && !ViewShake.Active) ViewShake.Restore();
        }
    }
}
