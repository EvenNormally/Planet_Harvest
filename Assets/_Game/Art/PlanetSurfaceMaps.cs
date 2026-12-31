using System;
using PlanetHarvest.Planets;
using PlanetHarvest.Station;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The maps of the planet in the windows of the station: colour, normals, lights of the night and clouds as cube maps,
    /// baked on the graphics card from the world the game stands on (heights, biomes and basins of <see cref="BakedWorld"/>,
    /// the pits of <see cref="PlanetGlobe"/>, the water lines of <see cref="WaterLevels"/>). <see cref="Step"/> bakes one face
    /// of one map, so a new state is spread over about twenty frames. Only a picture: nothing is saved or sent. Without a
    /// graphics device there is nothing to bake and the maps count as ready.
    /// </summary>
    public sealed class PlanetSurfaceMaps : IDisposable
    {
        public const string ShaderName = "PlanetSurfaceBake";
        /// <summary>Lights of the crew's own base on the night side at most, as in the shader.</summary>
        public const int MaxLamps = 64;
        /// <summary>Water bodies the shader knows (slot 0 = none).</summary>
        private const int Bodies = 32;
        /// <summary>Samples per face edge taken from a world without a bake (small test planets).</summary>
        private const int CoarseSize = 128;
        /// <summary>Water line of a place without water, metres over the radius: below everything.</summary>
        private const float Nowhere = -10000;

        /// <summary>The maps in the order they are baked; the number is the pass of the shader.</summary>
        public enum Map { Albedo, Normal, Night, Clouds }

        private const int MapCount = 4, DirectionPass = 4, ProbePass = 5;
        private const int All = (1 << MapCount) - 1;
        /// <summary>What mining and pumping change; the clouds stay.</summary>
        private const int Ground = 1 << (int)Map.Albedo | 1 << (int)Map.Normal | 1 << (int)Map.Night;

        private static readonly int TargetId = Shader.PropertyToID("_Target"), HeightsId = Shader.PropertyToID("_PlanetHeights"),
            BiomesId = Shader.PropertyToID("_PlanetBiomes"), BasinsId = Shader.PropertyToID("_PlanetBasins"), DugId = Shader.PropertyToID("_PlanetDug"),
            PlanetId = Shader.PropertyToID("_Planet"), HeightCodeId = Shader.PropertyToID("_HeightCode"), BodyId = Shader.PropertyToID("_Body"),
            LowId = Shader.PropertyToID("_GroundLow"), HighId = Shader.PropertyToID("_GroundHigh"), RockId = Shader.PropertyToID("_Rock"),
            WaterId = Shader.PropertyToID("_Water"), CliffId = Shader.PropertyToID("_Cliff"), LampAtId = Shader.PropertyToID("_LampAt"),
            LampColourId = Shader.PropertyToID("_LampColour"), LampCountId = Shader.PropertyToID("_LampCount");
        private static readonly int[] ShownIds =
        {
            Shader.PropertyToID("_AlbedoMap"), Shader.PropertyToID("_NormalMap"), Shader.PropertyToID("_NightMap"), Shader.PropertyToID("_CloudMap")
        };

        private readonly EarthPlanetField field;
        private readonly Material material;
        private readonly CommandBuffer commands;
        private readonly RenderTexture[] maps = new RenderTexture[MapCount];
        private readonly Vector4[] bodies = new Vector4[Bodies];
        /// <summary>Lake of the field behind every slot of <see cref="bodies"/>, -1 = no water.</summary>
        private readonly int[] lakes = new int[Bodies];
        private Texture2DArray heights, biomes, basins, dug;
        /// <summary>Cells per face edge of the grids of the world, samples per row of the dug one.</summary>
        private int faceSize, dugWidth;
        /// <summary>Maps still to bake (one bit each) and the next face of the first of them.</summary>
        private int pending, face;
        private bool complete;

        /// <summary>Texels per face edge of colour and normals.</summary>
        public int Size { get; private set; }
        /// <summary>A graphics device and the shader are there.</summary>
        public bool Supported => material;
        /// <summary>Every map was baked at least once and is still there: the planet can be shown.</summary>
        public bool Ready => !Supported || complete;
        /// <summary>Faces are waiting to be baked.</summary>
        public bool Working => pending != 0;

        public PlanetSurfaceMaps(EarthPlanetField source)
        {
            field = source;
            var shader = field != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null ? Resources.Load<Shader>(ShaderName) : null;
            if (!shader || !shader.isSupported) return;
            material = new Material(shader) { name = "Planetenkarten (Laufzeit)" };
            commands = new CommandBuffer { name = "Planetenkarten" };
            LoadWorld();
            LoadColours();
            SetLamps(null, null, 0);
        }

        public RenderTexture Texture(Map map) => maps[(int)map];

        /// <summary>
        /// Texels per face edge for a quality level: 512 on the lowest one, else 1024, and 1536 on the highest one if the card
        /// has the memory for it (about 180 MB).
        /// </summary>
        public static int FaceSize(int level, int levels, int graphicsMegabytes) =>
            level <= 0 && levels > 1 ? 512 : level >= levels - 1 && graphicsMegabytes >= 6000 ? 1536 : 1024;

        // ------------------------------------------------------------------ what the shader reads

        private void LoadWorld()
        {
            var world = field.Baked;
            int size = world != null ? world.FaceSize : CoarseSize, row = size + 1;
            ushort[] h;
            byte[] b, w;
            if (world != null)
            {
                h = world.Heights;
                b = world.Biomes;
                w = world.WaterMap;
                for (int i = 0; i < Bodies; i++) lakes[i] = i > 0 && i <= world.Water.Count ? field.LakeOfWater(i - 1) : -1;
            }
            else
            {
                h = new ushort[6 * row * row];
                b = new byte[h.Length];
                w = new byte[h.Length];
                for (int side = 0, at = 0; side < 6; side++)
                for (int j = 0; j < row; j++)
                for (int i = 0; i < row; i++, at++)
                {
                    Vector3 n = BakedWorld.SampleDirection(side, i, j, size);
                    h[at] = BakedWorld.EncodeHeight(field.SurfaceRadius(n) - field.Radius);
                    b[at] = (byte)field.BiomeAt(n);
                    w[at] = (byte)Mathf.Clamp(field.WaterBodyAt(n) + 1, 0, Bodies - 1);
                }
                for (int i = 0; i < Bodies; i++) lakes[i] = i <= field.Lakes.Count ? i - 1 : -1;
            }
            heights = Grid("Höhen", row, TextureFormat.R16);
            biomes = Grid("Biome", row, TextureFormat.R8);
            basins = Grid("Becken", row, TextureFormat.R8);
            for (int side = 0; side < 6; side++)
            {
                heights.SetPixelData(h, 0, side, side * row * row);
                biomes.SetPixelData(b, 0, side, side * row * row);
                basins.SetPixelData(w, 0, side, side * row * row);
            }
            heights.Apply(false, true);
            biomes.Apply(false, true);
            basins.Apply(false, true);
            material.SetTexture(HeightsId, heights);
            material.SetTexture(BiomesId, biomes);
            material.SetTexture(BasinsId, basins);
            material.SetVector(HeightCodeId, new Vector4(ushort.MaxValue / BakedWorld.HeightScale, BakedWorld.HeightFloor, 0, 0));
            faceSize = size;
            // Nothing dug before the globe has looked.
            var none = new float[25];
            for (int side = 0; side < 6; side++) SetDug(side, none, 5);
        }

        private static Texture2DArray Grid(string name, int width, TextureFormat format) =>
            new Texture2DArray(width, width, 6, format, false, true)
            {
                name = name + " (Fensterplanet)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };

        /// <summary>
        /// Metres dug on one face (<see cref="PlanetGlobe.Dug"/>); takes effect with the next bake. <paramref name="width"/> =
        /// samples of a row with the border.
        /// </summary>
        public void SetDug(int side, float[] metres, int width)
        {
            if (!Supported) return;
            if (!dug || dugWidth != width)
            {
                if (dug) Discard(dug);
                dug = Grid("Abbau", width, TextureFormat.RFloat);
                dugWidth = width;
                var none = new float[width * width];
                for (int i = 0; i < 6; i++) dug.SetPixelData(none, 0, i);
                material.SetTexture(DugId, dug);
                material.SetVector(PlanetId, new Vector4(field.Radius, faceSize, width - 3, 0));
            }
            dug.SetPixelData(metres, 0, side);
            dug.Apply(false, false);
        }

        /// <summary>Colours of the game's own ground, rock and water (<see cref="GlobeMath"/>) as a satellite would see them.</summary>
        private void LoadColours()
        {
            var low = new Vector4[SurfaceBiomes.Count];
            var high = new Vector4[low.Length];
            for (int i = 0; i < low.Length; i++)
            {
                low[i] = Land(GlobeMath.Ground((SurfaceBiome)i, 0));
                high[i] = Land(GlobeMath.Ground((SurfaceBiome)i, 1));
            }
            // Top and bottom of the four strata.
            var rock = new[]
            {
                Land(GlobeMath.Rock(0)), Land(GlobeMath.Rock(3.5f)), Land(GlobeMath.Rock(4)), Land(GlobeMath.Rock(12.99f)),
                Land(GlobeMath.Rock(13)), Land(GlobeMath.Rock(39.99f)), Land(GlobeMath.Rock(40)), Land(GlobeMath.Rock(110))
            };
            var water = new Vector4[6];
            for (int kind = 0; kind < 3; kind++)
            {
                water[kind * 2] = WindowPlanetRules.Satellite(GlobeMath.Water(kind, 0), true).linear;
                water[kind * 2 + 1] = WindowPlanetRules.Satellite(GlobeMath.Water(kind, 1000), true).linear;
            }
            var cliff = new[]
            {
                Land(GlobeMath.Land(SurfaceBiome.Meadow, 0, 0, 0, GlobeMath.Dry)), Land(GlobeMath.Land(SurfaceBiome.Meadow, 1, 0, 0, GlobeMath.Dry))
            };
            material.SetVectorArray(LowId, low);
            material.SetVectorArray(HighId, high);
            material.SetVectorArray(RockId, rock);
            material.SetVectorArray(WaterId, water);
            material.SetVectorArray(CliffId, cliff);
        }

        private static Vector4 Land(Color colour) => WindowPlanetRules.Satellite(colour, false).linear;

        /// <summary>
        /// Lights of the crew's base: xyz direction from the planet's centre, w reach in metres; colours linear. Both arrays
        /// hold <see cref="MaxLamps"/> entries (null = none). Takes effect with <see cref="BeginNight"/> or the next bake.
        /// </summary>
        public void SetLamps(Vector4[] at, Vector4[] colours, int count)
        {
            if (!Supported) return;
            // The first array fixes the length for good.
            material.SetVectorArray(LampAtId, at ?? new Vector4[MaxLamps]);
            material.SetVectorArray(LampColourId, colours ?? new Vector4[MaxLamps]);
            material.SetVector(LampCountId, new Vector4(Mathf.Clamp(count, 0, MaxLamps), 0, 0, 0));
        }

        // ------------------------------------------------------------------ baking

        /// <summary>Starts baking the present state; <paramref name="levels"/> null = full lakes.</summary>
        public void Begin(WaterLevels levels, int size)
        {
            if (!Supported) return;
            for (int i = 0; i < Bodies; i++)
            {
                int lake = lakes[i];
                if (lake < 0) { bodies[i] = new Vector4(Nowhere, Nowhere, 0, 0); continue; }
                float full = field.LevelOf(lake), now = levels == null ? full : levels.Empty(lake) ? field.Radius + Nowhere : levels.Shown(lake);
                bodies[i] = new Vector4(now - field.Radius, full - field.Radius, lake == field.SeaIndex ? 0 : lake == 0 ? 1 : 2, 0);
            }
            material.SetVectorArray(BodyId, bodies);
            if (Allocate(size)) pending = All;
            else pending |= Ground;
            face = 0;
        }

        /// <summary>Only the lights of the night have changed.</summary>
        public void BeginNight()
        {
            if (!Supported || !complete) return;
            pending |= 1 << (int)Map.Night;
            // A map that is half done starts over; that is at most six faces.
            face = 0;
        }

        /// <summary>Bakes one face of one map; true once nothing is waiting any more. No allocation.</summary>
        public bool Step()
        {
            if (!Supported || pending == 0) return true;
            int map = 0;
            while ((pending & 1 << map) == 0) map++;
            var target = maps[map];
            Draw(target, map, face, target.width);
            if (++face < 6) return false;
            face = 0;
            target.GenerateMips();
            pending &= ~(1 << map);
            if (pending == 0) complete = true;
            return pending == 0;
        }

        private void Draw(RenderTexture target, int pass, int side, int size)
        {
            material.SetVector(TargetId, new Vector4(side, size, Mathf.PI * .5f * field.Radius / size, 0));
            commands.Clear();
            commands.SetRenderTarget(target, 0, (CubemapFace)side);
            commands.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(commands);
        }

        /// <summary>The maps are gone (device lost, memory taken back) or have another size than wanted: they must be baked anew.</summary>
        public bool Lost(int size)
        {
            if (!Supported || !maps[0]) return Supported;
            bool gone = Size != size;
            for (int i = 0; i < MapCount; i++) gone |= !maps[i].IsCreated();
            if (gone && Size == size) complete = false;
            return gone;
        }

        /// <summary>True if the maps are new (empty).</summary>
        private bool Allocate(int size)
        {
            if (maps[0] && !Lost(size)) return false;
            Release();
            Size = size;
            maps[(int)Map.Albedo] = Cube("Farbe", size, RenderTextureFormat.ARGB32);
            maps[(int)Map.Normal] = Cube("Normalen", size, RenderTextureFormat.ARGB32);
            maps[(int)Map.Night] = Cube("Nachtlicht", size / 2, RenderTextureFormat.ARGB32);
            maps[(int)Map.Clouds] = Cube("Wolken", Mathf.Min(size, 1024), RenderTextureFormat.RG16);
            return true;
        }

        private static RenderTexture Cube(string name, int size, RenderTextureFormat format, bool mips = true)
        {
            var map = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear)
            {
                name = "Fensterplanet " + name, dimension = TextureDimension.Cube, useMipMap = mips, autoGenerateMips = false,
                filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = mips ? 4 : 0,
                hideFlags = HideFlags.DontSave
            };
            map.Create();
            return map;
        }

        /// <summary>Gives the maps to a material that shows the planet or its clouds.</summary>
        public void Show(Material look)
        {
            if (!Supported || !look) return;
            for (int i = 0; i < MapCount; i++) if (maps[i]) look.SetTexture(ShownIds[i], maps[i]);
        }

        /// <summary>Gives the memory of the maps back; the next <see cref="Begin"/> bakes all of them again.</summary>
        public void Release()
        {
            for (int i = 0; i < MapCount; i++)
            {
                if (!maps[i]) continue;
                maps[i].Release();
                Discard(maps[i]);
                maps[i] = null;
            }
            pending = face = 0;
            complete = false;
        }

        /// <summary>
        /// For tests: what a cube map baked and sampled like the others finds in up to 64 directions. xyz = the direction the
        /// texel there was baked for, w = height of the shader's own height map (metres over the radius).
        /// </summary>
        public Vector4[] Probe(Vector3[] directions)
        {
            var cube = Cube("Probe", 64, RenderTextureFormat.ARGBHalf, false);
            var line = new RenderTexture(MaxLamps, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var read = new Texture2D(MaxLamps, 1, TextureFormat.RGBAFloat, false, true);
            var active = RenderTexture.active;
            try
            {
                line.Create();
                for (int side = 0; side < 6; side++) Draw(cube, DirectionPass, side, cube.width);
                var at = new Vector4[MaxLamps];
                for (int i = 0; i < directions.Length && i < at.Length; i++) at[i] = directions[i];
                material.SetVectorArray("_ProbeAt", at);
                material.SetTexture("_ProbeCube", cube);
                commands.Clear();
                commands.SetRenderTarget(line);
                commands.DrawProcedural(Matrix4x4.identity, material, ProbePass, MeshTopology.Triangles, 3);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = line;
                read.ReadPixels(new Rect(0, 0, MaxLamps, 1), 0, 0, false);
                var found = new Vector4[Mathf.Min(directions.Length, MaxLamps)];
                for (int i = 0; i < found.Length; i++) found[i] = read.GetPixel(i, 0);
                return found;
            }
            finally
            {
                RenderTexture.active = active;
                cube.Release();
                line.Release();
                Discard(cube);
                Discard(line);
                Discard(read);
            }
        }

        private static void Discard(Object thing)
        {
            if (Application.isPlaying) Object.Destroy(thing);
            else Object.DestroyImmediate(thing);
        }

        public void Dispose()
        {
            Release();
            commands?.Release();
            if (heights) Discard(heights);
            if (biomes) Discard(biomes);
            if (basins) Discard(basins);
            if (dug) Discard(dug);
            if (material) Discard(material);
        }
    }
}
