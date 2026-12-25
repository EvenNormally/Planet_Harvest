using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Scene view of the courier drones (#240): one pooled drone per courier under way, placed from the replicated
    /// <see cref="Courier"/> state each frame (radial climb, great circle, descent; nose along the flight, belly to the
    /// planet). Spinning rotors, a cargo pod in the claw while loaded, a blinking beacon. No allocation per frame after the pool
    /// has grown.
    /// </summary>
    internal sealed class CourierViews
    {
        private sealed class Shown
        {
            public Transform Root, Pod, Beacon;
            public Transform[] Rotors;
            public Drones.DroneRig Rig;
            public Renderer PodRenderer;
            public Vector3 Last;
            public bool Placed, Docked;
            public int Owner, Number;
        }

        private readonly Transform parent;
        private readonly Material finish;
        private readonly ModelLibrary models;
        private readonly List<Shown> shown = new List<Shown>();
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

        public void Show(IReadOnlyList<Courier> couriers, Func<int, Vector3?> padOf, Transform planet, float seconds)
        {
            int count = 0;
            for (int i = 0; i < couriers.Count; i++)
            {
                var courier = couriers[i];
                var local = CourierRules.Position(courier, padOf);
                if (!local.HasValue) continue;
                bool docked = courier.Phase == CourierPhase.Loading || courier.Phase == CourierPhase.Unloading;
                Place(count++, courier.Sender, courier.Drone, local.Value, docked, courier.Progress, courier.Cargo, planet, seconds);
            }
            Hide(count);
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
                if (i == shown.Count) shown.Add(Create(i));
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
            shown.Clear();
            Visible = 0;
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

        private Shown Create(int index)
        {
            var root = new GameObject("Kurier:" + index).transform;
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
            var pod = FieldProps.Part(root, "Frachtkapsel", PrimitiveType.Cube, new Vector3(0, -.55f, 0), new Vector3(.8f, .5f, .8f),
                new Color(.6f, .6f, .6f), finish);
            item.Pod = pod.transform;
            item.PodRenderer = pod.GetComponent<Renderer>();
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
