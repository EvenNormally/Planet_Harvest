using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Runtime side of the space elevator v3 model: finds its parts (BlenderExports manifest names), derives every
    /// measure from the model instead of hard-coded rectangles, and drives the moving parts from game state:
    /// tower segments grow with completed contracts, the cabin carries freight up the shaft with its gate,
    /// the crown ring spins, beacons blink, dock rollers run while loading, status screens show the state.
    /// The bridge is laid hinge by hinge along the planet curvature (port of plan_chain in se_render.py).
    /// All positions are local to the elevator root (y = original surface, +z = bridge side).
    /// </summary>
    public sealed class SpaceElevatorRig
    {
        private static readonly int GlowId = Shader.PropertyToID("_Glow"), TintId = Shader.PropertyToID("_Tint");
        public const int SegmentCount = 8;

        private readonly Transform root;
        private readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        private readonly List<Transform> segments = new List<Transform>();
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private Transform cabin, gate, crown, crownRing, tether, shaftCollider, towerBase, rollers, straight, ramp, support;
        private Vector3 crownRest, crownRingRest, tetherRest, shaftRest, shaftScale, rollersRest, towerBaseScale;
        private readonly List<(MeshFilter filter, Mesh full)> beacons = new List<(MeshFilter, Mesh)>();
        private readonly Dictionary<(Mesh, int), Mesh> clippedBeacons = new Dictionary<(Mesh, int), Mesh>();
        private readonly List<(Renderer renderer, int slot)> beaconGlow = new List<(Renderer, int)>(), statusGlow = new List<(Renderer, int)>();
        private int built = -1;
        private float gateAngle, rollerPhase, pulse;
        private Transform extraSupport;
        private Transform freightModel;

        public float SegmentHeight { get; }
        public float PlatformRadius { get; }
        /// <summary>Walkable deck height above the elevator origin.</summary>
        public float DeckHeight { get; }
        /// <summary>Lowest point of the platform slab above the origin (ground must stay below it).</summary>
        public float SlabBottom { get; }
        /// <summary>Full cabin travel of the complete tower (model property ph_travel_max).</summary>
        public float FullTravel { get; }
        /// <summary>Keep-out cylinder below the tower: terrain inside stays (core anchor).</summary>
        public float KeepoutRadius { get; }
        public float KeepoutBottom { get; }
        public float KeepoutTop { get; }
        public Transform Cabin => cabin;
        public Transform Model => root;
        /// <summary>Local position of the resource hopper (beam intake, drop target).</summary>
        public Vector3 Intake { get; }
        public int BuiltSegments => built;
        /// <summary>Cabin travel of the tower as built.</summary>
        public float Travel => FullTravel - (SegmentCount - Mathf.Max(0, built)) * SegmentHeight;
        public Transform Bridge => straight;
        public Transform Ramp => ramp;
        public Transform Support => support;
        public Transform ExtraSupport => extraSupport;
        /// <summary>Centre of the landing pad beyond the platform (local).</summary>
        public Vector3 JetpackDock { get; }
        /// <summary>Ramp foot on the ground after <see cref="LayBridge"/> (world).</summary>
        public Vector3 BridgeFoot { get; private set; }
        public float BridgeDownPitch { get; private set; }

        public SpaceElevatorRig(Transform model)
        {
            root = model;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if ((t.name.StartsWith("SE_") || t.name.StartsWith("COL_")) && !t.name.Contains("_LOD"))
                    parts.TryAdd(t.name, t);
            cabin = Part("SE_Cabin");
            gate = Part("SE_Cabin_Gate");
            crown = Part("SE_Tower_Crown");
            crownRing = Part("SE_Tower_CrownRing");
            tether = Part("SE_Tether");
            shaftCollider = Part("COL_Tower_Shaft");
            towerBase = Part("SE_Tower_Base");
            rollers = Part("SE_Dock_Rollers");
            straight = Part("SE_Bridge_Straight");
            ramp = Part("SE_Bridge_Ramp");
            support = Part("SE_Bridge_Support");
            var platform = Info("SE_Platform");
            var platformPart = Part("SE_Platform");
            PlatformRadius = platform ? platform.Bounds.extents.x : 7.7f;
            DeckHeight = platformPart ? platformPart.localPosition.y : 1.65f;
            SlabBottom = platformPart && platform ? platformPart.localPosition.y + platform.Bounds.min.y : .2f;
            FullTravel = Info("SE_Cabin") ? Info("SE_Cabin").TravelMax : 36.6f;
            var keep = Part("COL_CoreAnchor_Keepout");
            var keepInfo = Info("COL_CoreAnchor_Keepout");
            if (keep && keepInfo)
            {
                KeepoutRadius = keepInfo.Bounds.extents.x;
                KeepoutBottom = keep.localPosition.y + keepInfo.Bounds.min.y;
                KeepoutTop = keep.localPosition.y + keepInfo.Bounds.max.y;
            }
            var hopper = Part("COL_ResourceHopper");
            Intake = hopper ? root.InverseTransformPoint(hopper.position) : new Vector3(5.3f, 2.6f, 0);
            foreach (var t in parts.Values)
                if (t.name.StartsWith("SE_Tower_Segment")) segments.Add(t);
            segments.Sort((a, b) => a.localPosition.y.CompareTo(b.localPosition.y));
            SegmentHeight = segments.Count > 1 ? segments[1].localPosition.y - segments[0].localPosition.y : 4.4f;
            if (crown) crownRest = crown.localPosition;
            if (crownRing) crownRingRest = crownRing.localPosition;
            if (tether) tetherRest = tether.localPosition;
            if (shaftCollider) { shaftRest = shaftCollider.localPosition; shaftScale = shaftCollider.localScale; }
            if (rollers) rollersRest = rollers.localPosition;
            if (towerBase) towerBaseScale = towerBase.localScale;
            var beaconRoot = Part("SE_Beacons");
            if (beaconRoot)
                foreach (var filter in beaconRoot.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh) beacons.Add((filter, filter.sharedMesh));
            CollectGlow(beaconRoot, beaconGlow);
            CollectGlow(Part("SE_StatusDisplay"), statusGlow);
            // The model's decorative containers (ph_optional) would double the gameplay containers on the deck.
            foreach (var t in parts.Values)
                if (t.name.StartsWith("SE_Prop_Container") && t.GetComponent<ModelPart>() is { Optional: true }) t.gameObject.SetActive(false);
            var dock = Part("SE_JetpackDock");
            JetpackDock = dock ? root.InverseTransformPoint(dock.position) : new Vector3(0, DeckHeight, -10.2f);
        }

        private Transform Part(string name) => parts.TryGetValue(name, out var t) ? t : null;
        private ModelPart Info(string name) => Part(name) ? Part(name).GetComponent<ModelPart>() : null;

        private static void CollectGlow(Transform owner, List<(Renderer, int)> list)
        {
            if (!owner) return;
            foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) if (ModelLibrary.IsGlow(slots[i])) list.Add((renderer, i));
            }
        }

        /// <summary>True for a local point inside the keep-out cylinder (plus margin).</summary>
        public bool InKeepout(Vector3 local, float margin = .3f) =>
            KeepoutRadius > 0 && local.y > KeepoutBottom - margin && local.y < KeepoutTop + margin &&
            new Vector2(local.x, local.z).sqrMagnitude < (KeepoutRadius + margin) * (KeepoutRadius + margin);

        /// <summary>Shows the first <paramref name="count"/> tower segments; crown, ring and tether sit on the last one.</summary>
        public void SetBuilt(int count)
        {
            count = Mathf.Clamp(count, 1, segments.Count);
            if (count == built) return;
            built = count;
            for (int i = 0; i < segments.Count; i++) segments[i].gameObject.SetActive(i < count);
            float drop = (segments.Count - count) * SegmentHeight;
            Vector3 down = Vector3.down * drop;
            if (crown) crown.localPosition = crownRest + down;
            if (crownRing) crownRing.localPosition = crownRingRest + down;
            if (tether) tether.localPosition = tetherRest + down;
            if (shaftCollider)
            {
                // The shaft proxy spans from the tower base to the crown; shrink it with the missing segments.
                var info = shaftCollider.GetComponent<ModelPart>();
                float full = info ? info.Bounds.size.y : 40;
                float factor = Mathf.Max(.1f, (full - drop) / full);
                shaftCollider.localScale = new Vector3(shaftScale.x, shaftScale.y * factor, shaftScale.z);
                shaftCollider.localPosition = shaftRest + Vector3.down * drop * .5f;
            }
            float top = (crown ? crown.localPosition.y : 40) + 12 * SpaceElevatorModel.Scale;
            foreach (var (filter, full) in beacons)
                filter.sharedMesh = ClipBelow(full, top - root.InverseTransformPoint(filter.transform.position).y, count);
        }

        /// <summary>Beacons are one mesh over the full height: keep only the triangles below the built tower top.</summary>
        private Mesh ClipBelow(Mesh full, float height, int key)
        {
            if (key >= segments.Count) return full;
            if (clippedBeacons.TryGetValue((full, key), out var mesh) && mesh) return mesh;
            mesh = UnityEngine.Object.Instantiate(full);
            mesh.name = $"{full.name} (bis Segment {key})";
            var vertices = full.vertices;
            for (int s = 0; s < full.subMeshCount; s++)
            {
                var triangles = full.GetTriangles(s);
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    float y = (vertices[triangles[i]].y + vertices[triangles[i + 1]].y + vertices[triangles[i + 2]].y) / 3;
                    if (y > height) continue;
                    kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]);
                }
                mesh.SetTriangles(kept, s);
            }
            clippedBeacons[(full, key)] = mesh;
            return mesh;
        }

        /// <summary>Tether length as a fraction of the model's 40 m (scaled) tether.</summary>
        public void SetTether(float fraction)
        {
            if (!tether) return;
            var scale = tether.localScale;
            tether.localScale = new Vector3(scale.x, Mathf.Clamp(fraction, .05f, 1), scale.z);
        }

        /// <summary>Highest point of the tether (local).</summary>
        public float TetherTop => tether
            ? tether.localPosition.y + (tether.GetComponent<ModelPart>() ? tether.GetComponent<ModelPart>().Bounds.max.y : 22) * tether.localScale.y
            : 0;

        /// <summary>Cabin height above its rest position and gate opening (0 closed .. 1 open).</summary>
        public void SetCabin(float height, float gateOpen)
        {
            if (cabin)
            {
                var rest = cabin.localPosition;
                cabin.localPosition = new Vector3(rest.x, DeckHeight + Mathf.Clamp(height, 0, Travel), rest.z);
            }
            gateAngle = Mathf.MoveTowards(gateAngle, gateOpen * 88, Time.deltaTime * 140);
            if (gate) gate.localRotation = Quaternion.Euler(0, 0, gateAngle);
        }

        /// <summary>Shows a container model of the material that rides in the cabin (null hides it).</summary>
        public void SetFreight(ModelLibrary models, Mining.ContainerKind? kind, Material finish)
        {
            if (freightModel) UnityEngine.Object.Destroy(freightModel.gameObject);
            freightModel = null;
            if (kind == null || !cabin || !models) return;
            freightModel = models.SpawnContainer(kind.Value, cabin, finish);
            if (!freightModel) return;
            freightModel.name = "Fracht in der Kabine";
            freightModel.localPosition = Vector3.up * .15f;
            freightModel.localRotation = Quaternion.identity;
            freightModel.localScale = Vector3.one * .9f;
        }

        /// <summary>Living parts: ring spins, beacons blink, rollers run while loading, screens show the state, base bounces on launch.</summary>
        public void Animate(float deltaTime, bool loading, Color status, bool launched)
        {
            float time = Time.time;
            if (crownRing) crownRing.Rotate(0, 25 * deltaTime, 0, Space.Self);
            float blink = Mathf.Repeat(time, 1.6f) < .25f ? ModelLibrary.GlowStrength * 1.4f : .35f;
            foreach (var (renderer, slot) in beaconGlow)
            {
                renderer.GetPropertyBlock(block, slot);
                block.SetFloat(GlowId, blink);
                renderer.SetPropertyBlock(block, slot);
            }
            foreach (var (renderer, slot) in statusGlow)
            {
                renderer.GetPropertyBlock(block, slot);
                block.SetColor(TintId, status);
                renderer.SetPropertyBlock(block, slot);
            }
            if (rollers)
            {
                if (loading) rollerPhase = Mathf.Repeat(rollerPhase + deltaTime * .8f, .12f);
                rollers.localPosition = rollersRest + Vector3.right * rollerPhase;
            }
            if (launched) pulse = 1;
            pulse = Mathf.Max(0, pulse - deltaTime * 1.6f);
            if (towerBase)
            {
                float bounce = Mathf.Sin(pulse * Mathf.PI * 3) * pulse * .06f;
                towerBase.localScale = new Vector3(towerBaseScale.x * (1 - bounce * .5f), towerBaseScale.y * (1 + bounce), towerBaseScale.z * (1 - bounce * .5f));
            }
        }

        /// <summary>
        /// Lays the bridge from the connector over straight and ramp to the ground. Every hinge pitches by the planet
        /// curvature at its position plus a common extra pitch solved by bisection so the ramp foot touches the ground
        /// (plan_chain in se_render.py, here against the real terrain). Supports stand radially under the hinges and are
        /// stretched to the ground. <paramref name="groundBelow"/> returns the ground point below a world point.
        /// </summary>
        public void LayBridge(Vector3 planetCentre, Func<Vector3, Vector3?> groundBelow)
        {
            if (!straight || !ramp) return;
            float radius = Vector3.Distance(root.position, planetCentre);
            float s = SpaceElevatorModel.Scale;
            Vector3 j1 = straight.localPosition;
            var straightInfo = straight.GetComponent<ModelPart>();
            float length = straightInfo && straightInfo.Length > 0 ? straightInfo.Length : 8 * s;
            Vector3 rampVector = new Vector3(0, -3.6f, 10.4f) * s;
            float Beta(Vector3 p) => Mathf.Atan2(p.z, p.y + radius);
            float lo = -.2f, hi = .6f;
            Vector3 j2 = j1, end = j1;
            float p1 = 0, p2 = 0;
            void Run(float extra)
            {
                p1 = Mathf.Clamp(Beta(j1) + extra, -.35f, .35f);
                j2 = j1 + Quaternion.Euler(p1 * Mathf.Rad2Deg, 0, 0) * new Vector3(0, 0, length);
                p2 = Mathf.Clamp(Beta(j2) + extra, p1 - .35f, p1 + .35f);
                end = j2 + Quaternion.Euler(p2 * Mathf.Rad2Deg, 0, 0) * rampVector;
            }
            float Clearance()
            {
                Vector3 world = root.TransformPoint(end);
                var ground = groundBelow(world);
                if (ground == null) return 1;
                // The ramp lip is ~0.33 m thick: its underside sinks 0.22 m so the walking surface meets the ground flush.
                return Vector3.Distance(world, planetCentre) - Vector3.Distance(ground.Value, planetCentre) + .22f;
            }
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * .5f;
                Run(mid);
                if (Clearance() > 0) lo = mid; else hi = mid;
            }
            Run((lo + hi) * .5f);
            BridgeDownPitch = p2 * Mathf.Rad2Deg;
            straight.localRotation = Quaternion.Euler(p1 * Mathf.Rad2Deg, 0, 0);
            ramp.localPosition = j2;
            ramp.localRotation = Quaternion.Euler(p2 * Mathf.Rad2Deg, 0, 0);
            BridgeFoot = root.TransformPoint(end);
            if (support) StandSupport(support, j2, planetCentre, groundBelow);
            // A second support under the first hinge when the connector end hangs high above the ground.
            Vector3 hinge = root.TransformPoint(j1);
            var below = groundBelow(hinge);
            if (support && below != null && Vector3.Distance(hinge, below.Value) > 1.2f)
            {
                if (!extraSupport)
                {
                    extraSupport = UnityEngine.Object.Instantiate(support.gameObject, support.parent).transform;
                    extraSupport.name = "SE_Bridge_Support (Gelenk 1)";
                    // The copy shows the full-detail mesh only; LOD children of the original stay with the LODGroup.
                    foreach (Transform child in extraSupport.Cast()) if (child.name.Contains("_LOD")) UnityEngine.Object.Destroy(child.gameObject);
                }
                StandSupport(extraSupport, j1, planetCentre, groundBelow);
            }
        }

        private void StandSupport(Transform leg, Vector3 hinge, Vector3 planetCentre, Func<Vector3, Vector3?> groundBelow)
        {
            Vector3 world = root.TransformPoint(hinge);
            Vector3 up = (world - planetCentre).normalized;
            leg.position = world;
            leg.rotation = Quaternion.FromToRotation(root.up, up) * root.rotation;
            var info = support.GetComponent<ModelPart>();
            float reach = info ? -info.Bounds.min.y : 4.6f;
            var ground = groundBelow(world);
            float needed = ground != null ? Vector3.Distance(world, ground.Value) + .25f : reach;
            leg.localScale = new Vector3(1, Mathf.Max(.2f, needed / Mathf.Max(.01f, reach)), 1);
        }
    }

    internal static class TransformChildren
    {
        /// <summary>Snapshot of the direct children (safe while destroying).</summary>
        public static List<Transform> Cast(this Transform parent)
        {
            var list = new List<Transform>(parent.childCount);
            foreach (Transform child in parent) list.Add(child);
            return list;
        }
    }
}
