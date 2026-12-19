using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Draws what the tractor beams carry (ENTSCHEIDUNGEN.md #247): the Blender resource models, circling around the beam.
    /// No GameObjects: per material one instanced batch is filled every frame and drawn at its end. Buffers are allocated
    /// once per material; nothing is allocated per frame.
    /// </summary>
    public sealed class BeamCargoRenderer
    {
        public const int Batch = 256, MaxPieces = 6;

        private sealed class Kind
        {
            public Mesh Mesh;
            public Material[] Slots;
            public Matrix4x4 Local;
            public readonly Matrix4x4[] At = new Matrix4x4[Batch];
            public int Count;
        }

        private readonly Kind[] kinds = new Kind[HarvestInventory.MaterialSlots];
        private readonly ModelLibrary models;
        private readonly Material finish, glow;
        private Bounds world;
        private int drawing;

        /// <summary>Pieces drawn in the last frame (tests, measurements).</summary>
        public int Shown { get; private set; }

        public BeamCargoRenderer(ModelLibrary library, Vector3 centre, float radius)
        {
            models = library;
            world = new Bounds(centre, Vector3.one * radius * 4);
            finish = FieldProps.Finish();
            finish.name = "Strahlfracht (Laufzeit)";
            finish.enableInstancing = true;
            // A little light of its own: cargo stays readable on the night side.
            finish.SetFloat("_Glow", .18f);
            glow = ModelLibrary.Glow;
        }

        /// <summary>
        /// Pieces shown for a packet: one for a cubic metre, one more each time the volume doubles twice, so that a strong
        /// beam looks fuller without drawing a hundred stones.
        /// </summary>
        public static int Pieces(long volume)
        {
            if (volume <= 0) return 0;
            int pieces = 1;
            for (long v = volume / HarvestInventory.CubicMetre; v >= 4 && pieces < MaxPieces; v /= 4) pieces++;
            return pieces;
        }

        public void Add(MaterialId material, Vector3 position, Quaternion rotation, float scale)
        {
            int index = (int)material;
            if (index <= 0 || index >= kinds.Length || scale <= .01f) return;
            var kind = kinds[index] ?? (kinds[index] = Make(material));
            if (kind.Count == Batch) Draw(kind);
            kind.At[kind.Count++] = Matrix4x4.TRS(position, rotation, new Vector3(scale, scale, scale)) * kind.Local;
            drawing++;
        }

        /// <summary>Draws everything added since the last call.</summary>
        public void Flush()
        {
            foreach (var kind in kinds)
                if (kind != null && kind.Count > 0) Draw(kind);
            Shown = drawing;
            drawing = 0;
        }

        private void Draw(Kind kind)
        {
            for (int s = 0; s < kind.Slots.Length && kind.Mesh; s++)
            {
                var parameters = new RenderParams(kind.Slots[s])
                {
                    worldBounds = world, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
                };
                Graphics.RenderMeshInstanced(parameters, kind.Mesh, s, kind.At, kind.Count);
            }
            kind.Count = 0;
        }

        private Kind Make(MaterialId material)
        {
            var kind = new Kind { Local = Matrix4x4.identity };
            Material[] imported = null;
            var mesh = models ? models.ResourceMesh(material, out kind.Local, out imported) : null;
            if (!mesh)
            {
                var part = FieldProps.Part(null, "Frachtstück", PrimitiveType.Cube, Vector3.zero, Vector3.one, Color.white, finish);
                mesh = part.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(part);
                kind.Local = Matrix4x4.Scale(Vector3.one * .5f);
            }
            kind.Mesh = mesh;
            kind.Slots = new Material[mesh.subMeshCount];
            for (int s = 0; s < kind.Slots.Length; s++)
                kind.Slots[s] = imported != null && s < imported.Length && ModelLibrary.IsGlow(imported[s]) ? glow : finish;
            return kind;
        }

        public void Dispose()
        {
            if (finish) Object.Destroy(finish);
        }
    }
}
