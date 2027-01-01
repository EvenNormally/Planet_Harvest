using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Where a drone stands at a building (planet-local): place 0 is the deck, 1 and 2 the perches of a sender's second and
    /// third drone. False when the building shows no such place (yet).
    /// </summary>
    internal delegate bool CourierSpot(int building, int place, out Vector3 local, out Vector3 forward);

    /// <summary>
    /// Scene view of the courier drones (#240): one pooled drone per courier under way, placed from the replicated
    /// <see cref="Courier"/> state each frame (radial climb, great circle, descent; nose along the flight, belly to the
    /// planet). Spinning rotors, a cargo pod in the claw, a blinking beacon. No allocation per frame after the pool has grown.
    /// Couriers of sender and receiver (#639) stand on the deck in line with it while the arm fills or empties the crate they
    /// carry, whose sight glasses show how full it is (<see cref="CourierDock"/>); they set down softly, and the drones of a
    /// sender that are at home stand on its deck and perches instead of coming out of nothing. Collection drones keep the
    /// plain view.
    /// </summary>
    internal sealed class CourierViews
    {
        private sealed class Shown
        {
            public Transform Root, Pod, Beacon;
            public Transform[] Rotors;
            public Drones.DroneRig Rig;
            public Renderer PodRenderer;
            /// <summary>Sight glasses of the crate (couriers only): the two bars of the filling, scaled by the level.</summary>
            public Transform[] Level;
            public Renderer[] LevelRenderers;
            public Vector3 Last;
            public bool Placed, Docked;
            public int Owner, Number;
            /// <summary>A drone at home: seconds its rig still runs until legs and claw have settled (then the rotors stand).</summary>
            public float Settling;
        }

        /// <summary>Metres over the deck from which a courier brakes, turns into line with it and has its legs out.</summary>
        private const float ApproachMetres = 2 * CourierDock.Hover;
        /// <summary>Seconds a drone that has come home takes to set down (its flight is over, so the view keeps the time).</summary>
        private const float TouchSeconds = 1;
        /// <summary>Metres before home over which a drone of a perch leaves the line to the deck for its perch.</summary>
        private const float PerchMetres = 12;
        /// <summary>Centre of the drone above its soles, and the crate in its claw (Tools/Blender/fahrzeuge/f08).</summary>
        private const float SoleDrop = 1.2f, PodDrop = .55f;
        private static readonly Color CrateColor = new Color(.30f, .32f, .35f), GlassColor = new Color(.10f, .11f, .13f);

        private readonly Transform parent;
        private readonly Material finish;
        private readonly ModelLibrary models;
        private readonly List<Shown> shown = new List<Shown>(), home = new List<Shown>();
        private struct Landing { public long Key; public float Left; }
        /// <summary>Drones that were flying home at the last look, and those that set down at home right now.</summary>
        private readonly List<long> homing = new List<long>();
        private readonly List<Landing> landings = new List<Landing>();
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        public CourierViews(Transform parent, Material finish, ModelLibrary models)
        {
            this.parent = parent;
            this.finish = finish;
            this.models = models;
        }

        /// <summary>Drones shown now (tests).</summary>
        public int Visible { get; private set; }

        /// <summary>Drones standing at home now (tests).</summary>
        public int AtHome { get; private set; }

        /// <summary>Couriers under way and, at every sender, the drones that are at home.</summary>
        public void Show(BuildingLedger ledger, CourierSpot spotOf, Func<int, Vector3?> padOf, Transform planet, float seconds)
        {
            var couriers = ledger.Couriers;
            int count = 0;
            for (int i = landings.Count - 1; i >= 0; i--)
            {
                var landing = landings[i];
                landing.Left -= seconds;
                if (landing.Left <= 0) landings.RemoveAt(i);
                else landings[i] = landing;
            }
            // A drone that was flying home at the last look and no longer is has arrived: it sets down now.
            for (int h = 0; h < homing.Count; h++)
            {
                bool still = false;
                for (int i = 0; i < couriers.Count && !still; i++)
                    still = couriers[i].Phase == CourierPhase.Back && Key(couriers[i].Sender, couriers[i].Drone) == homing[h];
                if (!still) landings.Add(new Landing { Key = homing[h], Left = TouchSeconds });
            }
            homing.Clear();
            for (int i = 0; i < couriers.Count; i++)
                if (couriers[i].Phase == CourierPhase.Back) homing.Add(Key(couriers[i].Sender, couriers[i].Drone));
            for (int i = 0; i < couriers.Count; i++)
            {
                var local = CourierRules.Position(couriers[i], padOf);
                if (!local.HasValue) continue;
                PlaceCourier(count++, couriers[i], local.Value, spotOf, padOf, planet, seconds);
            }
            Hide(count);
            int parked = 0;
            for (int b = 0; b < ledger.Count; b++)
            {
                var sender = ledger[b];
                if (sender.Kind != BuildingKind.DroneSender) continue;
                int drones = CourierRules.DronesOf(sender.Level);
                for (int d = 0; d < drones; d++)
                {
                    bool away = false;
                    for (int i = 0; i < couriers.Count && !away; i++) away = couriers[i].Sender == sender.Id && couriers[i].Drone == d;
                    if (away || !spotOf(sender.Id, d, out var spot, out var forward)) continue;
                    Park(parked++, Touching(Key(sender.Id, d)), spot, forward, planet, seconds);
                }
            }
            for (int i = parked; i < home.Count; i++)
                if (home[i].Root.gameObject.activeSelf) home[i].Root.gameObject.SetActive(false);
            AtHome = parked;
        }

        private static long Key(int sender, int drone) => (long)sender * 8 + drone;

        /// <summary>Metres a drone that has just come home is still above its place.</summary>
        private float Touching(long key)
        {
            for (int i = 0; i < landings.Count; i++)
                if (landings[i].Key == key) return CourierDock.Touch(Mathf.SmoothStep(0, 1, 1 - landings[i].Left / TouchSeconds));
            return 0;
        }

        /// <summary>A drone at home: on its feet, claw round its empty crate, rotors still once it has settled.</summary>
        private void Park(int i, float above, Vector3 spot, Vector3 forward, Transform planet, float seconds)
        {
            if (i == home.Count) home.Add(Create("Heimdrohne:" + i, true));
            var item = home[i];
            if (!item.Root.gameObject.activeSelf) { item.Root.gameObject.SetActive(true); item.Rig?.Reset(); item.Settling = 2; }
            Vector3 up = spot.sqrMagnitude > 1e-6f ? spot.normalized : Vector3.up;
            Vector3 world = planet.TransformPoint(spot + up * (SoleDrop + above)), worldUp = planet.TransformDirection(up);
            Vector3 heading = Vector3.ProjectOnPlane(planet.TransformDirection(forward), worldUp);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.Cross(worldUp, Vector3.right);
            item.Root.SetPositionAndRotation(world, Quaternion.LookRotation(heading.normalized, worldUp));
            if (above > 0) item.Settling = 2;
            if (item.Settling > 0)
            {
                if (above <= 0) item.Settling -= seconds;
                item.Rig?.Step(seconds, world, worldUp, above > 0, true, true, false);
                SetLevel(item, 0, MaterialId.None);
            }
            if (item.Beacon.gameObject.activeSelf) item.Beacon.gameObject.SetActive(false);
        }

        private void PlaceCourier(int i, Courier courier, Vector3 local, CourierSpot spotOf, Func<int, Vector3?> padOf, Transform planet, float seconds)
        {
            if (i == shown.Count) shown.Add(Create("Kurier:" + i, true));
            var item = shown[i];
            if (!item.Root.gameObject.activeSelf) { item.Root.gameObject.SetActive(true); item.Placed = false; item.Rig?.Reset(); }
            bool loading = courier.Phase == CourierPhase.Loading, docked = loading || courier.Phase == CourierPhase.Unloading;
            bool outward = courier.Phase == CourierPhase.Out;
            var pose = CourierDock.At(courier.Phase, courier.Progress);
            Vector3 up = local.sqrMagnitude > 1e-6f ? local.normalized : Vector3.up;
            Vector3 soles = local, line = default;
            bool lined = false, legs = docked, airborne = !docked;
            if (docked)
            {
                lined = spotOf(loading ? courier.Sender : courier.Receiver, 0, out _, out line);
                float above = CourierDock.Lift * pose.Rise;
                if (!loading) above += CourierDock.Touch(pose.Hop);
                else if (courier.Drone == 0) above += Touching(Key(courier.Sender, 0));
                else if (pose.Hop < 1 && spotOf(courier.Sender, courier.Drone, out var perch, out _))
                {
                    // The second and third drone come over from their perch like a crane's load: across first, then down.
                    float across = Mathf.SmoothStep(0, 1, pose.Hop / .6f), down = Mathf.SmoothStep(0, 1, (pose.Hop - .4f) / .6f);
                    Vector3 way = perch - local;
                    float drop = Vector3.Dot(way, up);
                    soles += (way - up * drop) * (1 - across) + up * (drop * (1 - down));
                    airborne = true;
                }
                soles += up * above;
                airborne |= above > .02f;
            }
            else if (courier.Distance > 0)
            {
                float ahead = CourierRules.Remaining(courier), behind = courier.Progress * courier.Distance;
                // The last metres down and the first ones up are straight over the deck: braked there, legs out.
                if (ahead < ApproachMetres)
                {
                    int target = outward ? courier.Receiver : courier.Sender;
                    var deck = target > 0 ? padOf(target) : null;
                    Vector3 over = deck.HasValue && deck.Value.sqrMagnitude > 1e-6f ? deck.Value.normalized : up;
                    soles += over * (CourierDock.Approach(ahead) - ahead);
                    lined = target > 0 && spotOf(target, 0, out _, out line);
                    legs = true;
                }
                else if (behind < ApproachMetres)
                {
                    soles += up * (CourierDock.Leave(behind, ApproachMetres) - behind);
                    legs = behind < ApproachMetres * .5f;
                }
                if (!outward && courier.Drone > 0 && ahead < PerchMetres && spotOf(courier.Sender, courier.Drone, out var perch, out _))
                {
                    var deck = padOf(courier.Sender);
                    float share = 1 - Mathf.SmoothStep(0, 1, ahead / PerchMetres);
                    if (deck.HasValue) soles += (perch - deck.Value) * share;
                }
            }
            Vector3 world = planet.TransformPoint(soles + up * SoleDrop);
            Vector3 worldUp = planet.TransformDirection(up);
            Vector3 heading = item.Placed ? world - item.Last : Vector3.zero;
            heading -= worldUp * Vector3.Dot(heading, worldUp);
            Vector3 kept = item.Root.forward - worldUp * Vector3.Dot(item.Root.forward, worldUp);
            if (lined)
            {
                // Into line with the deck, so the arm meets the side of the crate.
                Vector3 wanted = Vector3.ProjectOnPlane(planet.TransformDirection(line), worldUp);
                heading = !item.Placed || kept.sqrMagnitude < 1e-6f ? wanted
                    : Vector3.RotateTowards(kept.normalized, wanted.normalized, (docked ? 4 : 1.6f) * seconds, 0);
            }
            else if (heading.sqrMagnitude < 1e-6f) heading = kept;
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.Cross(worldUp, Vector3.right);
            item.Root.SetPositionAndRotation(world, Quaternion.LookRotation(heading.normalized, worldUp));
            item.Last = world;
            item.Placed = true;
            item.Docked = docked;
            item.Owner = courier.Sender;
            item.Number = courier.Drone;
            // The crate stays in the claw the whole round; the winch works while the arm is coupled.
            item.Rig?.Step(seconds, world, worldUp, airborne, true, legs, docked && pose.Arm > .5f);
            float load = courier.Cargo.Capacity > 0 ? (float)((double)courier.Cargo.Amount / courier.Cargo.Capacity) : 0;
            SetLevel(item, docked ? pose.Fill * load : courier.Cargo.Amount > 0 ? load : 0, Dominant(courier.Cargo));
            bool blink = Mathf.Repeat(Time.time * 1.5f + i * .37f, 1) < .15f;
            if (item.Beacon.gameObject.activeSelf != blink) item.Beacon.gameObject.SetActive(blink);
        }

        /// <summary>Shows how full the crate is (0 … 1) in the colour of what it carries.</summary>
        private void SetLevel(Shown item, float level, MaterialId material)
        {
            if (item.Level == null) return;
            level = Mathf.Clamp01(level);
            bool any = level > .005f;
            for (int g = 0; g < item.Level.Length; g++)
            {
                var bar = item.Level[g];
                if (bar.gameObject.activeSelf != any) bar.gameObject.SetActive(any);
                if (!any) continue;
                // Pod space: the glass reaches from -0.43 to 0.43 of the crate's height.
                var size = bar.localScale;
                bar.localScale = new Vector3(size.x, .86f * level, size.z);
                bar.localPosition = new Vector3(0, -.43f + .43f * level, 0);
                item.LevelRenderers[g].GetPropertyBlock(block);
                block.SetColor(ColorId, (Color)UI.IconKit.MaterialColor(material));
                item.LevelRenderers[g].SetPropertyBlock(block);
            }
        }

        /// <summary>Collection drones (#306) in the same pool kind (a pool of their own).</summary>
        public void Show(IReadOnlyList<Collector> collectors, Func<int, Vector3?> padOf, Transform planet, float seconds)
        {
            int count = 0;
            for (int i = 0; i < collectors.Count; i++)
            {
                var c = collectors[i];
                var local = CollectorRules.Position(c, padOf);
                if (!local.HasValue) continue;
                bool docked = c.Phase == CollectorPhase.Loading || c.Phase == CollectorPhase.Unloading;
                Place(count++, c.Station, c.Drone, local.Value, docked, c.Progress, c.Cargo, planet, seconds);
            }
            Hide(count);
        }

        /// <summary>Shown drone <paramref name="index"/> (below <see cref="Visible"/>) as the sound hears it. No allocation.</summary>
        public Drones.HeardDrone Heard(int index)
        {
            var item = shown[index];
            return new Drones.HeardDrone
            {
                Owner = item.Owner, Slot = item.Number, Position = item.Last, Docked = item.Docked,
                Speed = item.Docked ? 0 : item.Rig != null ? item.Rig.Signal(Drones.DroneRig.Speed) : 1
            };
        }

        private void Hide(int count)
        {
            for (int i = count; i < shown.Count; i++)
                if (shown[i].Root.gameObject.activeSelf) shown[i].Root.gameObject.SetActive(false);
            Visible = count;
        }

        private void Place(int i, int owner, int number, Vector3 local, bool docked, float progress, HarvestInventory cargo, Transform planet,
            float seconds)
        {
            {
                if (i == shown.Count) shown.Add(Create("Kurier:" + i, false));
                var item = shown[i];
                if (!item.Root.gameObject.activeSelf) { item.Root.gameObject.SetActive(true); item.Placed = false; item.Rig?.Reset(); }
                Vector3 up = local.sqrMagnitude > 1e-6f ? local.normalized : Vector3.up;
                // Hover above the pad while docked; lift the pod a little while loading and unloading.
                Vector3 position = local + up * (docked ? 1.2f + .4f * Mathf.Sin(progress * Mathf.PI) : 1.2f);
                Vector3 world = planet.TransformPoint(position);
                Vector3 worldUp = planet.TransformDirection(up);
                Vector3 heading = item.Placed ? world - item.Last : Vector3.zero;
                heading -= worldUp * Vector3.Dot(heading, worldUp);
                if (heading.sqrMagnitude < 1e-6f) heading = item.Root.forward - worldUp * Vector3.Dot(item.Root.forward, worldUp);
                if (heading.sqrMagnitude < 1e-6f) heading = Vector3.Cross(worldUp, Vector3.right);
                item.Root.SetPositionAndRotation(world, Quaternion.LookRotation(heading.normalized, worldUp));
                item.Last = world;
                item.Placed = true;
                item.Docked = docked;
                item.Owner = owner;
                item.Number = number;
                // Rotors faster in flight, the pod hides when empty.
                bool flying = !docked;
                bool loaded = cargo.Amount > 0;
                if (item.Rig != null)
                    // On the pad it stands on its legs and works the winch while loading and unloading; it never welds.
                    item.Rig.Step(seconds, world, worldUp, !docked, loaded, docked, docked, false);
                else
                {
                    var spin = Quaternion.Euler(0, (flying ? 1800 : 900) * seconds, 0);
                    for (int r = 0; r < item.Rotors.Length; r++) if (item.Rotors[r]) item.Rotors[r].localRotation *= spin;
                }
                if (item.Pod.gameObject.activeSelf != loaded) item.Pod.gameObject.SetActive(loaded);
                if (loaded)
                {
                    // The claw holds the pod with little play: only below the plain drone without a claw it swings.
                    item.Pod.localRotation = Quaternion.Euler(flying && item.Rig == null ? 6 * Mathf.Sin(Time.time * 2.3f + i) : 0, 0, 0);
                    item.PodRenderer.GetPropertyBlock(block);
                    block.SetColor(ColorId, (Color)UI.IconKit.MaterialColor(Dominant(cargo)));
                    item.PodRenderer.SetPropertyBlock(block);
                }
                bool blink = Mathf.Repeat(Time.time * 1.5f + i * .37f, 1) < .15f;
                if (item.Beacon.gameObject.activeSelf != blink) item.Beacon.gameObject.SetActive(blink);
            }
        }

        public void Clear()
        {
            foreach (var item in shown) if (item.Root) UnityEngine.Object.Destroy(item.Root.gameObject);
            foreach (var item in home) if (item.Root) UnityEngine.Object.Destroy(item.Root.gameObject);
            shown.Clear();
            home.Clear();
            homing.Clear();
            landings.Clear();
            Visible = 0;
            AtHome = 0;
        }

        private static MaterialId Dominant(HarvestInventory cargo)
        {
            var best = MaterialId.None;
            long most = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = cargo.AmountOf((MaterialId)m);
                if (amount > most) { most = amount; best = (MaterialId)m; }
            }
            return best;
        }

        /// <summary><paramref name="gauge"/>: the crate is a container with sight glasses (couriers), not a pod in the load's colour.</summary>
        private Shown Create(string name, bool gauge)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var item = new Shown { Root = root };
            var model = models ? models.Spawn(GameModel.TowDrone, root, finish) : null;
            if (model)
            {
                foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
                var rotors = new List<Transform>(4);
                for (int r = 0; r < 4; r++)
                {
                    var rotor = ModelLibrary.Find(model, "Rotor" + r);
                    if (rotor) rotors.Add(rotor);
                }
                item.Rotors = rotors.ToArray();
                item.Rig = Drones.DroneRig.Create(model);
            }
            else
            {
                FieldProps.Part(root, "Rumpf", PrimitiveType.Cube, Vector3.zero, new Vector3(1.1f, .35f, 1.4f), new Color(.92f, .56f, .2f), finish);
                item.Rotors = new Transform[4];
                for (int r = 0; r < 4; r++)
                {
                    var arm = new Vector3(r % 2 == 0 ? -.75f : .75f, .22f, r < 2 ? .75f : -.75f);
                    item.Rotors[r] = FieldProps.Part(root, "Rotor" + r, PrimitiveType.Cylinder, arm, new Vector3(.6f, .02f, .6f),
                        new Color(.2f, .25f, .3f), finish).transform;
                }
            }
            var pod = FieldProps.Part(root, "Frachtkapsel", PrimitiveType.Cube, new Vector3(0, -PodDrop, 0), new Vector3(.8f, .5f, .8f),
                gauge ? CrateColor : new Color(.6f, .6f, .6f), finish);
            item.Pod = pod.transform;
            item.PodRenderer = pod.GetComponent<Renderer>();
            if (gauge)
            {
                // A wide sight glass in each of the four sides, to be read from across the yard: two dark bars through the crate, and in each the bar of the filling.
                item.Level = new Transform[2];
                item.LevelRenderers = new Renderer[2];
                for (int g = 0; g < 2; g++)
                {
                    var across = g == 0 ? new Vector3(1.03f, .86f, .66f) : new Vector3(.66f, .86f, 1.03f);
                    FieldProps.Part(item.Pod, "Schauglas" + g, PrimitiveType.Cube, Vector3.zero, across, GlassColor, finish);
                    // The filling stands a little proud of the glass and is a little narrower than it.
                    var bar = FieldProps.Part(item.Pod, "Fuellung" + g, PrimitiveType.Cube, Vector3.zero,
                        g == 0 ? new Vector3(1.05f, .86f, .6f) : new Vector3(.6f, .86f, 1.05f), Color.white, finish);
                    item.Level[g] = bar.transform;
                    item.LevelRenderers[g] = bar.GetComponent<Renderer>();
                    bar.SetActive(false);
                }
            }
            // The beacon flashes on the model's rotating light (anchor Leuchtfeuerpunkt), on the primitive at its tail.
            var light = model ? ModelLibrary.Find(model, "Leuchtfeuerpunkt") : null;
            item.Beacon = FieldProps.Part(root, "Leuchtfeuer", PrimitiveType.Sphere, new Vector3(0, .3f, -.6f), new Vector3(.18f, .18f, .18f),
                new Color(1f, .35f, .2f), ModelLibrary.Glow).transform;
            if (light) item.Beacon.position = light.position;
            foreach (var collider in root.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(collider);
            return item;
        }
    }
}
