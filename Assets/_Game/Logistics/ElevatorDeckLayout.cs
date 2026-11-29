using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Finds free container slots on the round elevator deck. Candidates lie on rings inside the railing; a slot is
    /// free when no model geometry rises above the deck inside its box (vertices of the deck furniture meshes and the
    /// collider proxies count), it keeps the bridge and dock lanes open and does not touch another slot. Deterministic
    /// for the same model, so host and guest get the same layout.
    /// </summary>
    public static class ElevatorDeckLayout
    {
        /// <summary>Meshes that stand on the deck and must not intersect a container.</summary>
        private static readonly string[] Furniture =
        {
            "SE_Details", "SE_ResourceDock", "SE_Tower_Base", "SE_StatusDisplay", "SE_Prop_Container_A", "SE_Prop_Container_B",
            "SE_Beacons", "SE_Bridge_Connector", "SE_JetpackDock"
        };

        public struct Slot
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float Scale;
        }

        /// <summary>
        /// Up to <paramref name="count"/> slots (local to <paramref name="root"/>). Containers face the tower so the
        /// labelled front is seen from the walkway; <paramref name="half"/> is the half size of one container.
        /// </summary>
        public static List<Slot> Find(Transform root, SpaceElevatorRig rig, int count, Vector3 half)
        {
            var blockers = CollectBlockers(root, rig.DeckHeight);
            List<Slot> best = new List<Slot>();
            foreach (float scale in new[] { 1f, .85f, .75f })
            {
                var slots = new List<Slot>(count);
                Vector3 size = half * scale;
                // Deck ring: per angle the outermost free radius between the railing lamps and the tower base.
                for (int step = 0; step < 90 && slots.Count < count; step++)
                {
                    // Alternate around the bridge (+z) so the first containers greet the arriving player.
                    float angle = (step % 2 == 0 ? 1 : -1) * (22 + (step / 2) * 4f);
                    if (Mathf.Abs(angle) > 180) continue;
                    Vector3 outward = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                    var rotation = Quaternion.LookRotation(outward, Vector3.up);
                    for (float radius = rig.PlatformRadius - .6f - size.z; radius > 4.1f + size.z; radius -= .25f)
                    {
                        Vector3 centre = outward * radius + Vector3.up * (rig.DeckHeight + size.y);
                        if (!Free(centre, rotation, size, blockers, slots, rig.PlatformRadius)) continue;
                        slots.Add(new Slot { Position = centre, Rotation = rotation, Scale = scale });
                        break;
                    }
                }
                // Overflow: the landing pad beyond the platform becomes the container yard (2 x 2, facing the platform).
                Vector3 pad = rig.JetpackDock;
                var toPlatform = Quaternion.LookRotation(new Vector3(-pad.x, 0, -pad.z).normalized, Vector3.up);
                for (int i = 0; i < 4 && slots.Count < count; i++)
                {
                    Vector3 offset = toPlatform * new Vector3((i % 2 == 0 ? -1 : 1) * (size.x + .2f), 0, (i < 2 ? 1 : -1) * (size.z + .25f));
                    Vector3 centre = new Vector3(pad.x, rig.DeckHeight + size.y, pad.z) + offset;
                    if (!Free(centre, toPlatform, size, blockers, slots, float.MaxValue)) continue;
                    slots.Add(new Slot { Position = centre, Rotation = toPlatform * Quaternion.Euler(0, 180, 0), Scale = scale });
                }
                if (slots.Count >= count) return slots;
                if (slots.Count > best.Count) best = slots;
            }
            return best;
        }

        private static bool Free(Vector3 centre, Quaternion rotation, Vector3 size, List<Vector3> blockers, List<Slot> taken, float platformRadius)
        {
            // Bridge lane (+z) and the walkway in front of the resource dock (+x) stay open.
            bool onDeck = platformRadius < float.MaxValue;
            if (onDeck && centre.z > 0 && Mathf.Abs(centre.x) < 2.2f) return false;
            if (onDeck && centre.x > 0 && Mathf.Abs(centre.z) < 2.4f) return false;
            var inverse = Quaternion.Inverse(rotation);
            Vector3 margin = size + new Vector3(.12f, 0, .12f);
            foreach (var point in blockers)
            {
                Vector3 local = inverse * (point - centre);
                if (Mathf.Abs(local.x) < margin.x && Mathf.Abs(local.z) < margin.z && Mathf.Abs(local.y) < size.y) return false;
            }
            foreach (var slot in taken)
                if (Vector2.Distance(new Vector2(slot.Position.x, slot.Position.z), new Vector2(centre.x, centre.z)) < size.x + size.z + .3f)
                    return false;
            return !onDeck || new Vector2(centre.x, centre.z).magnitude + size.magnitude < platformRadius + .2f;
        }

        /// <summary>Points of everything above the deck: furniture mesh vertices and collider proxy corners (local).</summary>
        private static List<Vector3> CollectBlockers(Transform root, float deck)
        {
            var points = new List<Vector3>(8192);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.sharedMesh.isReadable || filter.name.Contains("_LOD") || !filter.gameObject.activeInHierarchy) continue;
                bool furniture = false;
                foreach (var name in Furniture) if (filter.name == name) furniture = true;
                if (!furniture) continue;
                var matrix = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    Vector3 p = matrix.MultiplyPoint3x4(vertex);
                    if (p.y > deck + .05f && p.y < deck + 4) points.Add(p);
                }
            }
            foreach (var box in root.GetComponentsInChildren<Collider>(true))
            {
                if (!box.name.StartsWith("COL_") || box.name.StartsWith("COL_Platform") || box.name.StartsWith("COL_Railing") ||
                    box.name.StartsWith("COL_Bridge") || box.name.StartsWith("COL_Cabin") || box.name.StartsWith("COL_Core") ||
                    box.name.StartsWith("COL_Foundation") || box.name.StartsWith("COL_Jetpack")) continue;
                var matrix = root.worldToLocalMatrix * box.transform.localToWorldMatrix;
                if (box is BoxCollider cube)
                {
                    for (float x = -.5f; x <= .5f; x += .25f)
                    for (float y = -.5f; y <= .5f; y += .5f)
                    for (float z = -.5f; z <= .5f; z += .25f)
                        AddIfDeck(points, matrix.MultiplyPoint3x4(cube.center + Vector3.Scale(cube.size, new Vector3(x, y, z))), deck);
                }
                else if (box is MeshCollider hull && hull.sharedMesh && hull.sharedMesh.isReadable)
                    foreach (var vertex in hull.sharedMesh.vertices) AddIfDeck(points, matrix.MultiplyPoint3x4(vertex), deck);
            }
            return points;
        }

        private static void AddIfDeck(List<Vector3> points, Vector3 p, float deck)
        {
            if (p.y > deck - .5f && p.y < deck + 4) points.Add(p);
        }
    }
}
