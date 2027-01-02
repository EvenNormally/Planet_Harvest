using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Shows mined ground coming apart (<see cref="GroundBreak"/>): the planet hands over the cells whose hole has just
    /// become visible, every one becomes one or a few lumps that are drawn instanced. No GameObject per lump, all buffers
    /// are allocated once; at most <see cref="MostPieces"/> live at a time and the oldest end early. Presentation only, the
    /// same on host, guest and solo.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class GroundBreakRenderer : MonoBehaviour
    {
        public const int MostPieces = 1500, Batch = 256, Shapes = 4;
        /// <summary>Breaks farther from the camera than this are not shown (m).</summary>
        /// <remarks>Not a constant: film pictures widen it (#541); the game never changes it.</remarks>
        public static float Reach = 130;
        /// <summary>Longest fall looked up for a lump (cells).</summary>
        private const int DeepestDrop = 10;

        private static readonly int ColourId = Shader.PropertyToID("_PieceColor"), GlowId = Shader.PropertyToID("_PieceGlow");

        private readonly BreakPiece[] pieces = new BreakPiece[MostPieces];
        private readonly float[] born = new float[MostPieces];
        private readonly Vector4[] colours = new Vector4[MostPieces];
        /// <summary>Oldest entry of the ring and how many follow it.</summary>
        private int first, count;
        private float clock;

        private readonly Mesh[] lumps = new Mesh[Shapes];
        private readonly Matrix4x4[][] at = new Matrix4x4[Shapes][];
        private readonly Vector4[][] tints = new Vector4[Shapes][], glows = new Vector4[Shapes][];
        private readonly int[] filled = new int[Shapes];
        private readonly Vector4[] glowOf = new Vector4[GroundBreak.Styles];
        private readonly int[] heard = new int[GroundBreak.Styles];
        private readonly float[] heardAt = new float[GroundBreak.Styles];
        private MaterialPropertyBlock block;
        private Material material;
        private bool canDraw;
        private readonly GroundBreakMarks marks = new GroundBreakMarks();
        private EarthMining miner;
        private VoxelPlanet planet;
        private Vector3 eye;
        private Vector3 chargePoint;
        private float chargeHeat;
        private bool chargePlasma;

        /// <summary>Entries of the ring now, lumps drawn in the last frame and lumps made since start (tests, diagnostics).</summary>
        public int Live => count;
        public int Drawn { get; private set; }
        public long Made { get; private set; }

        public void Initialize(EarthMining owner)
        {
            miner = owner;
            planet = owner.Planet;
            block = new MaterialPropertyBlock();
            // From the asset: a player build keeps the instancing variants of a shader only if a material asset asks for them.
            var asset = Resources.Load<Material>("GroundBreak");
            material = asset ? new Material(asset) : new Material(Resources.Load<Shader>("GroundBreak"));
            material.name = "Bodenbrocken";
            material.enableInstancing = true;
            // Keep the lifetime and sound of a break running even when the player has no graphics device.
            canDraw = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && SystemInfo.supportsInstancing;
            for (int i = 0; i < Shapes; i++)
            {
                lumps[i] = Lump(i);
                at[i] = new Matrix4x4[Batch];
                tints[i] = new Vector4[Batch];
                glows[i] = new Vector4[Batch];
            }
            for (int i = 0; i < glowOf.Length; i++) glowOf[i] = GroundBreak.Glow((BreakStyle)i);
            planet.Breaks.Shown = Take;
            Watch();
        }

        /// <summary>Drops everything in flight (a loaded world, the way back to solo).</summary>
        public void Clear()
        {
            first = count = 0;
            chargeHeat = 0;
            if (planet) planet.Breaks.ClearAll();
            marks.Hide();
        }

        /// <summary>The local player heats this spot in this frame (plasma drill, gravity grapple).</summary>
        internal void Warm(Vector3 world, float heat, bool plasma)
        {
            chargePoint = world;
            chargeHeat = heat;
            chargePlasma = plasma;
        }

        private bool Watch()
        {
            var view = miner.View;
            if (!view)
            {
                planet.Breaks.Watch(Vector3.zero, 0);
                return false;
            }
            eye = view.transform.position;
            planet.Breaks.Watch(planet.transform.InverseTransformPoint(eye) / planet.CellSize, Reach / planet.CellSize);
            return true;
        }

        /// <summary>A hole shows: its lumps start in it.</summary>
        private void Take(BrokenCell broken)
        {
            int perCell = GroundBreak.PerCell(broken.Source), style = (int)broken.Source.Style;
            for (int i = 0; i < perCell; i++)
            {
                var piece = GroundBreak.Create(broken.Cell, broken.Material, broken.Source, i);
                if (Falls(piece.Style)) piece.Drop = DropBelow(piece);
                if (count == MostPieces)
                {
                    first = (first + 1) % MostPieces;
                    count--;
                }
                int slot = (first + count++) % MostPieces;
                pieces[slot] = piece;
                born[slot] = clock;
                // Vector arrays are handed to the shader as they are: linear.
                colours[slot] = GroundBreak.Colour(piece.Material, piece.Seed).linear;
                Made++;
            }
            float distance = Vector3.Distance(eye, planet.transform.TransformPoint(((Vector3)broken.Cell + Vector3.one * .5f) * planet.CellSize));
            heardAt[style] = heard[style] == 0 ? distance : Mathf.Min(heardAt[style], distance);
            heard[style]++;
        }

        private static bool Falls(BreakStyle style)
        {
            switch (style)
            {
                case BreakStyle.Crumble:
                case BreakStyle.Shards:
                case BreakStyle.Plasma:
                case BreakStyle.Blast:
                case BreakStyle.Resonance:
                case BreakStyle.Slabs: return true;
                default: return false;
            }
        }

        /// <summary>How far a lump can fall before it lies on the ground below it.</summary>
        private float DropBelow(in BreakPiece piece)
        {
            for (int step = 1; step <= DeepestDrop; step++)
                if (planet.Data.IsSolid(Vector3Int.FloorToInt(piece.Start - piece.Up * step)))
                    return Mathf.Max(0, step - .5f - piece.Size * .4f);
            return DeepestDrop;
        }

        private void LateUpdate()
        {
            if (!planet || !material) return;
            bool seen = Watch();
            // Runs after the planet's own LateUpdate: lumps taken in this frame are drawn at age 0, in their holes.
            if (seen && count > 0 && canDraw) Draw();
            else Drawn = 0;
            clock += Time.deltaTime;
            while (count > 0 && clock - born[first] >= pieces[first].Life)
            {
                first = (first + 1) % MostPieces;
                count--;
            }
            var sound = miner.Sound;
            for (int i = 0; i < heard.Length; i++)
            {
                if (heard[i] == 0) continue;
                if (sound) sound.GroundBreaks((BreakStyle)i, heard[i], heardAt[i]);
                heard[i] = 0;
            }
            if (!GroundBreakMarks.Enabled) return;
            marks.Begin();
            if (chargeHeat > 0) marks.Charge(planet, chargePoint, chargeHeat, chargePlasma);
            chargeHeat = 0;
            if (seen) marks.Collect(miner, eye);
            marks.Push();
        }

        private void Draw()
        {
            Drawn = 0;
            Matrix4x4 root = planet.transform.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * planet.CellSize);
            var parameters = new RenderParams(material)
            {
                worldBounds = new Bounds(eye, Vector3.one * (Reach * 2 + 80)), shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true, matProps = block, layer = gameObject.layer
            };
            for (int i = 0; i < count; i++)
            {
                int slot = (first + i) % MostPieces;
                float age = clock - born[slot];
                if (age >= pieces[slot].Life) continue;
                var pose = GroundBreak.Pose(pieces[slot], age);
                if (pose.Scale.x <= .002f || pose.Scale.y <= .002f) continue;
                int shape = (int)(pieces[slot].Seed % Shapes), n = filled[shape]++;
                at[shape][n] = root * Matrix4x4.TRS(pose.Position, pose.Turn, pose.Scale);
                tints[shape][n] = colours[slot];
                glows[shape][n] = glowOf[(int)pieces[slot].Style] * pose.Heat;
                if (filled[shape] == Batch) Flush(shape, parameters);
            }
            for (int shape = 0; shape < Shapes; shape++) if (filled[shape] > 0) Flush(shape, parameters);
        }

        private void Flush(int shape, in RenderParams parameters)
        {
            block.SetVectorArray(ColourId, tints[shape]);
            block.SetVectorArray(GlowId, glows[shape]);
            Graphics.RenderMeshInstanced(parameters, lumps[shape], 0, at[shape], filled[shape]);
            Drawn += filled[shape];
            filled[shape] = 0;
        }

        // ------------------------------------------------------------------ meshes

        private static readonly int[] Faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        /// <summary>An irregular lump with 20 flat facets, about one cell across: an icosahedron with its corners pushed about.</summary>
        private static Mesh Lump(int variant)
        {
            float t = (1 + Mathf.Sqrt(5)) * .5f;
            var corners = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            var random = new System.Random(411 + variant * 97);
            var stretch = new Vector3(Mathf.Lerp(.86f, 1.12f, (float)random.NextDouble()), Mathf.Lerp(.78f, 1.02f, (float)random.NextDouble()),
                Mathf.Lerp(.86f, 1.12f, (float)random.NextDouble()));
            for (int i = 0; i < corners.Length; i++)
                corners[i] = Vector3.Scale(corners[i].normalized * Mathf.Lerp(.5f, .66f, (float)random.NextDouble()), stretch);
            var vertices = new Vector3[Faces.Length];
            var normals = new Vector3[Faces.Length];
            var triangles = new int[Faces.Length];
            for (int i = 0; i < Faces.Length; i += 3)
            {
                Vector3 a = corners[Faces[i]], b = corners[Faces[i + 1]], c = corners[Faces[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                // Outside faces out, whatever way round the table lists it.
                if (Vector3.Dot(normal, a + b + c) < 0)
                {
                    (b, c) = (c, b);
                    normal = -normal;
                }
                vertices[i] = a;
                vertices[i + 1] = b;
                vertices[i + 2] = c;
                normals[i] = normals[i + 1] = normals[i + 2] = normal.normalized;
                triangles[i] = i;
                triangles[i + 1] = i + 1;
                triangles[i + 2] = i + 2;
            }
            var mesh = new Mesh { name = "Bodenbrocken " + variant, hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void OnDestroy()
        {
            if (planet) planet.Breaks.Shown = null;
            marks.Hide();
            if (material) Destroy(material);
            foreach (var lump in lumps) if (lump) Destroy(lump);
        }
    }
}
