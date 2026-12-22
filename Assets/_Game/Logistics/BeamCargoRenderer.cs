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
        /// <summary>Different turns the pieces of one frame share (a rotation per piece cost more than all the rest).</summary>
        public const int Turns = 32;

        private sealed class Kind
        {
            public Mesh Mesh;
            public Material[] Slots;
            public Matrix4x4 Local;
            public readonly Matrix4x4[] At = new Matrix4x4[Batch];
            public int Count;
            /// <summary>Model in every turn of this frame.</summary>
            public readonly Matrix4x4[] Turned = new Matrix4x4[Turns];
            public int TurnedFrame = -1;
        }

        private readonly Kind[] kinds = new Kind[HarvestInventory.MaterialSlots];
        private readonly ModelLibrary models;
        private readonly Material finish, glow;
        private Bounds world;
        private int drawing;
        private readonly Quaternion[] turns = new Quaternion[Turns];
        private int turnsFrame = -1;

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

        /// <summary>Adds a piece in one of the shared turns (any number; it wraps around).</summary>
        public void Add(MaterialId material, Vector3 position, int turn, float scale)
        {
            int index = (int)material;
            if (index <= 0 || index >= kinds.Length || scale <= .01f) return;
            var kind = kinds[index] ?? (kinds[index] = Make(material));
            if (kind.TurnedFrame != Time.frameCount) Turn(kind);
            if (kind.Count == Batch) Draw(kind);
            ref var turned = ref kind.Turned[turn & (Turns - 1)];
            ref var at = ref kind.At[kind.Count++];
            at.m00 = turned.m00 * scale; at.m01 = turned.m01 * scale; at.m02 = turned.m02 * scale; at.m03 = turned.m03 * scale + position.x;
            at.m10 = turned.m10 * scale; at.m11 = turned.m11 * scale; at.m12 = turned.m12 * scale; at.m13 = turned.m13 * scale + position.y;
            at.m20 = turned.m20 * scale; at.m21 = turned.m21 * scale; at.m22 = turned.m22 * scale; at.m23 = turned.m23 * scale + position.z;
            at.m30 = at.m31 = at.m32 = 0;
            at.m33 = 1;
            drawing++;
        }

        private void Turn(Kind kind)
        {
            kind.TurnedFrame = Time.frameCount;
            if (turnsFrame != Time.frameCount)
            {
                turnsFrame = Time.frameCount;
                float now = Time.time;
                for (int k = 0; k < Turns; k++) turns[k] = Quaternion.Euler(now * 70 + k * 33, now * 55 + k * 71, k * 47);
            }
            for (int k = 0; k < Turns; k++) kind.Turned[k] = Matrix4x4.Rotate(turns[k]) * kind.Local;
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
