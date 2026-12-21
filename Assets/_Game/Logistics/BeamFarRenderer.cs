using System.Collections.Generic;
using PlanetHarvest.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Hoppers and masts far from the viewer (LOGISTIKNETZ_PLAN.md chapter 13): the lowest level of detail of their model as
    /// instanced batches, without objects. The list is rebuilt only when a node comes near, leaves or moves.
    /// </summary>
    public sealed class BeamFarRenderer
    {
        public const int Batch = 256;

        /// <summary>One submesh of a model part: the meshes are not readable, so they cannot be combined.</summary>
        private sealed class Part
        {
            public Mesh Mesh;
            public int Submesh;
            public Material Material;
            public Matrix4x4 Local;
            public readonly List<Matrix4x4[]> Batches = new List<Matrix4x4[]>(1);
        }

        private sealed class Kind
        {
            public readonly List<Part> Parts = new List<Part>(6);
            public int Count;
        }

        private readonly Dictionary<GameModel, Kind> kinds = new Dictionary<GameModel, Kind>();
        private readonly List<Kind> all = new List<Kind>(4);
        private readonly List<Material> copies = new List<Material>();
        private readonly Dictionary<Material, Material> instanced = new Dictionary<Material, Material>();
        private readonly ModelLibrary models;
        private readonly Material finish;
        private readonly Bounds world;

        /// <summary>Nodes in the list.</summary>
        public int Count { get; private set; }

        public BeamFarRenderer(ModelLibrary models, Material finish, Bounds bounds)
        {
            this.models = models;
            this.finish = finish;
            world = bounds;
        }

        public void Clear()
        {
            Count = 0;
            for (int k = 0; k < all.Count; k++) all[k].Count = 0;
        }

        public void Add(GameModel model, in Matrix4x4 at)
        {
            if (!kinds.TryGetValue(model, out var kind))
            {
                kinds[model] = kind = Make(model);
                all.Add(kind);
            }
            int batch = kind.Count / Batch, slot = kind.Count % Batch;
            for (int p = 0; p < kind.Parts.Count; p++)
            {
                var part = kind.Parts[p];
                if (batch == part.Batches.Count) part.Batches.Add(new Matrix4x4[Batch]);
                part.Batches[batch][slot] = at * part.Local;
            }
            kind.Count++;
            Count++;
        }

        public void Draw()
        {
            for (int k = 0; k < all.Count; k++)
            {
                var kind = all[k];
                for (int p = 0; p < kind.Parts.Count && kind.Count > 0; p++)
                {
                    var part = kind.Parts[p];
                    var parameters = new RenderParams(part.Material)
                    {
                        worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
                    };
                    for (int first = 0, batch = 0; first < kind.Count; first += Batch, batch++)
                        Graphics.RenderMeshInstanced(parameters, part.Mesh, part.Submesh, part.Batches[batch], Mathf.Min(Batch, kind.Count - first));
                }
            }
        }

        /// <summary>The parts of the model's last level of detail.</summary>
        private Kind Make(GameModel model)
        {
            var kind = new Kind();
            var root = models ? models.Spawn(model, null, finish) : null;
            if (!root)
            {
                var pole = FieldProps.Part(null, "Mast", PrimitiveType.Cylinder, Vector3.up * 1.5f, new Vector3(.2f, 1.5f, .2f), Color.gray, finish).transform;
                Collect(kind, new[] { pole.GetComponent<Renderer>() });
                Object.Destroy(pole.gameObject);
                return kind;
            }
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var group = root.GetComponentInChildren<LODGroup>();
            var levels = group ? group.GetLODs() : null;
            Collect(kind, levels != null && levels.Length > 0 ? levels[levels.Length - 1].renderers : root.GetComponentsInChildren<Renderer>());
            Object.Destroy(root.gameObject);
            return kind;
        }

        private void Collect(Kind kind, Renderer[] renderers)
        {
            foreach (var renderer in renderers)
            {
                var filter = renderer ? renderer.GetComponent<MeshFilter>() : null;
                if (!filter || !filter.sharedMesh) continue;
                var slots = renderer.sharedMaterials;
                for (int s = 0; s < filter.sharedMesh.subMeshCount && s < slots.Length; s++)
                    if (slots[s])
                        kind.Parts.Add(new Part
                        {
                            Mesh = filter.sharedMesh, Submesh = s, Material = Instanced(slots[s]), Local = renderer.transform.localToWorldMatrix
                        });
            }
        }

        /// <summary>The shared materials stay as they are: drawing instanced needs a copy with the switch set.</summary>
        private Material Instanced(Material source)
        {
            if (source.enableInstancing) return source;
            if (instanced.TryGetValue(source, out var copy)) return copy;
            copy = new Material(source) { name = source.name + " (instanziert)", enableInstancing = true };
            instanced[source] = copy;
            copies.Add(copy);
            return copy;
        }

        public void Dispose()
        {
            foreach (var copy in copies) if (copy) Object.Destroy(copy);
        }
    }
}
