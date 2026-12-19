using System;
using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Picture of the workshop orders that have their place (plan §4): the vehicle grows part group by part group on
    /// that place — in the bay inside the hall for hover vehicles, in the marked zone in front of the hall for heavy
    /// ones, where two to four build drones fly in, circle and shuttle over it and climb away before the release.
    /// Everything is a pure function of the order's saved progress (<see cref="AssemblyPhases"/>), so loading and a
    /// guest show the same step. Purely visual: no colliders, nothing is owned before
    /// <see cref="VehicleOrders.AdvancePlaced"/> delivers. Owned by <see cref="VehicleBay"/>, which calls
    /// <see cref="Sync"/> every frame; no allocations after a picture was built.
    /// </summary>
    public sealed class AssemblyView
    {
        /// <summary>Scene object of an assembly (test contract): <c>Montage:&lt;VehicleKind&gt;</c>, its drones <see cref="DroneName"/>.</summary>
        public const string Prefix = "Montage:";
        public const string DroneName = "Baudrohne", ZoneName = "Montagezone";
        /// <summary>Part groups a model is split into, bottom to top (fewer if it has fewer renderers).</summary>
        public const int MaxGroups = 10;
        /// <summary>Margin of the marked zone around the vehicle footprint and width of its border (metres).</summary>
        public const float ZoneMargin = 1, ZoneBorder = .25f;

        private sealed class Picture
        {
            public Transform Root, Zone;
            public Renderer[] Parts;
            public float[] Heights;
            public Transform[] Drones;
            public PlanetHarvest.Drones.DroneRig[] Rigs;
            public Vector3 Size;
            public int Groups, Revealed = -1;
            public bool Shown;
        }

        private readonly VehicleBay bay;
        private readonly Transform parent;
        private readonly ModelLibrary models;
        private readonly Material finish;
        private readonly Picture[] pictures = new Picture[VehicleBay.Count];
        private static readonly Color ZoneColor = new Color(1f, .55f, .12f), DroneColor = new Color(.2f, .85f, .9f);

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
                if (!picture.Shown)
                {
                    picture.Root.gameObject.SetActive(true);
                    picture.Shown = true;
                    picture.Revealed = -1;
                }
                picture.Root.SetPositionAndRotation(position, rotation);
                float progress = bay.OrderProgress(kind);
                int revealed = AssemblyPhases.RevealedGroups(progress, picture.Groups);
                if (revealed != picture.Revealed) Reveal(picture, revealed);
                int drones = picture.Drones.Length;
                for (int d = 0; d < drones; d++)
                {
                    Vector3 local = AssemblyPhases.DroneOffset(d, drones, progress, picture.Size);
                    var drone = picture.Drones[d];
                    drone.localPosition = local;
                    // Drones look at the vehicle's axis while they work.
                    Vector3 inward = new Vector3(-local.x, 0, -local.z);
                    if (inward.sqrMagnitude > 1e-4f) drone.localRotation = Quaternion.LookRotation(inward.normalized, Vector3.up);
                    // Build drones hover and weld: arm out, eye open, claws working.
                    picture.Rigs[d]?.Step(Time.deltaTime, drone.position, picture.Root.up, true, false, false, true);
                }
            }
        }

        private static void Reveal(Picture picture, int revealed)
        {
            // Group g holds the parts [g * n / groups, (g + 1) * n / groups) of the bottom-to-top order.
            int parts = picture.Parts.Length;
            int visible = picture.Groups > 0 ? Mathf.Clamp(revealed, 0, picture.Groups) * parts / picture.Groups : parts;
            if (revealed >= picture.Groups) visible = parts;
            for (int p = 0; p < parts; p++)
                if (picture.Parts[p]) picture.Parts[p].enabled = p < visible;
            picture.Revealed = revealed;
        }

        private Picture Build(VehicleKind kind)
        {
            var spec = VehicleBay.Spec(kind);
            var picture = new Picture { Size = spec.Size };
            picture.Root = new GameObject(Prefix + kind).transform;
            picture.Root.SetParent(parent, false);
            var body = new GameObject("Bausatz").transform;
            body.SetParent(picture.Root, false);
            bay.SpawnModel(kind, body);
            foreach (var collider in body.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
                UnityEngine.Object.Destroy(collider);
            }

            // Bottom-to-top order of the parts in the vehicle frame.
            picture.Parts = body.GetComponentsInChildren<Renderer>(true);
            picture.Heights = new float[picture.Parts.Length];
            for (int p = 0; p < picture.Parts.Length; p++)
                picture.Heights[p] = picture.Root.InverseTransformPoint(picture.Parts[p].bounds.center).y;
            Array.Sort(picture.Heights, picture.Parts);
            picture.Groups = Mathf.Clamp(picture.Parts.Length, 1, MaxGroups);

            bool bayBuilt = VehicleOrders.BuiltInBay(kind);
            Vector2 footprint = spec.Footprint;
            int drones = bayBuilt ? 0 : AssemblyPhases.DroneCount(footprint);
            picture.Drones = new Transform[drones];
            picture.Rigs = new PlanetHarvest.Drones.DroneRig[drones];
            for (int d = 0; d < drones; d++)
            {
                var drone = new GameObject(DroneName).transform;
                drone.SetParent(picture.Root, false);
                var model = models ? models.Spawn(GameModel.TowDrone, drone, finish) : null;
                if (!model) FieldProps.Part(drone, "Rumpf", PrimitiveType.Cube, Vector3.zero, new Vector3(1.4f, .4f, 1.4f), DroneColor, finish);
                else
                {
                    // The model's own animator would fight the table-driven parts.
                    foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
                    picture.Rigs[d] = PlanetHarvest.Drones.DroneRig.Create(model);
                }
                foreach (var collider in drone.GetComponentsInChildren<Collider>(true))
                {
                    collider.enabled = false;
                    UnityEngine.Object.Destroy(collider);
                }
                picture.Drones[d] = drone;
            }

            if (!bayBuilt)
            {
                // Marked zone: an orange frame on the ground around the footprint, so nobody wonders why it is reserved.
                picture.Zone = new GameObject(ZoneName).transform;
                picture.Zone.SetParent(picture.Root, false);
                float w = footprint.x + 2 * ZoneMargin, l = footprint.y + 2 * ZoneMargin, t = ZoneBorder;
                Border(picture.Zone, new Vector3(0, .06f, l * .5f), new Vector3(w, .08f, t));
                Border(picture.Zone, new Vector3(0, .06f, -l * .5f), new Vector3(w, .08f, t));
                Border(picture.Zone, new Vector3(w * .5f, .06f, 0), new Vector3(t, .08f, l));
                Border(picture.Zone, new Vector3(-w * .5f, .06f, 0), new Vector3(t, .08f, l));
            }
            picture.Root.gameObject.SetActive(false);
            return picture;
        }

        private void Border(Transform zone, Vector3 position, Vector3 size) =>
            FieldProps.Part(zone, "Rand", PrimitiveType.Cube, position, size, ZoneColor, finish);
    }
}
