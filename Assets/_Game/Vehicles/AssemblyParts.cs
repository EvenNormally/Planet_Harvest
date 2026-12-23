using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Reads the part list of a vehicle model for <see cref="AssemblyPlan"/>: every object with a mesh of its own is a part;
    /// its detail levels (<c>Name__L1</c>, <c>Name__L2</c>) belong to it, empty anchors are left out.
    /// </summary>
    public static class AssemblyParts
    {
        private const string Level = "__L";

        /// <summary>
        /// Parts of a resting model in the frame of <paramref name="frame"/>, parents first, and the object of each part.
        /// <paramref name="table"/> names the upgrade parts (null = none).
        /// </summary>
        public static AssemblyPart[] Read(Transform model, Transform frame, VehicleMotions.Table table, out Transform[] nodes)
        {
            var list = new List<AssemblyPart>();
            var found = new List<Transform>();
            var index = new Dictionary<Transform, int>();
            if (model && frame)
                foreach (var node in model.GetComponentsInChildren<Transform>(true))
                {
                    if (node.name.IndexOf(Level, StringComparison.Ordinal) >= 0) continue;
                    var filter = node.GetComponent<MeshFilter>();
                    if (!filter || !filter.sharedMesh || !node.GetComponent<Renderer>()) continue;
                    int parent = -1;
                    for (var up = node.parent; up && node != model; up = up.parent)
                    {
                        if (index.TryGetValue(up, out int at)) { parent = at; break; }
                        if (up == model) break;
                    }
                    index.Add(node, list.Count);
                    found.Add(node);
                    list.Add(new AssemblyPart(node.name, parent, Box(filter.sharedMesh.bounds, frame.worldToLocalMatrix * node.localToWorldMatrix),
                        IsStage(node, model, table)));
                }
            nodes = found.ToArray();
            return list.ToArray();
        }

        /// <summary>Renderers of one part: its own and those of its detail levels.</summary>
        public static Renderer[] RenderersOf(Transform node)
        {
            var list = new List<Renderer>();
            if (node.TryGetComponent<Renderer>(out var own)) list.Add(own);
            foreach (Transform child in node)
                if (child.name.StartsWith(node.name + Level, StringComparison.Ordinal) && child.TryGetComponent<Renderer>(out var level)) list.Add(level);
            return list.ToArray();
        }

        /// <summary>Hides the upgrade parts, as a new vehicle comes without them. Call it after the model was fitted to its size.</summary>
        public static void HideStages(Transform model, VehicleMotions.Table table)
        {
            if (table == null) return;
            foreach (var upgrade in table.Upgrades)
            {
                var part = ModelLibrary.Find(model, upgrade.Part);
                if (part) part.gameObject.SetActive(false);
            }
        }

        private static bool IsStage(Transform node, Transform model, VehicleMotions.Table table)
        {
            if (table == null) return false;
            for (var up = node; up; up = up.parent)
            {
                foreach (var upgrade in table.Upgrades) if (upgrade.Stage > 0 && upgrade.Part == up.name) return true;
                if (up == model) return false;
            }
            return false;
        }

        private static Bounds Box(Bounds mesh, Matrix4x4 to)
        {
            var box = new Bounds(to.MultiplyPoint3x4(mesh.center), Vector3.zero);
            for (int k = 0; k < 8; k++)
                box.Encapsulate(to.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents,
                    new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return box;
        }
    }
}
