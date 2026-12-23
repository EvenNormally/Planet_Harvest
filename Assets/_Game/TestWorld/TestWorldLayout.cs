using System.Collections.Generic;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.TestWorld
{
    /// <summary>Area of the test world a plot belongs to (groups of the F8 window, ground under it).</summary>
    public enum TestZone { Start, Vehicles, Mining, Logistics, Building, Storage, Operation, Chain, Crew, Save, Load }

    /// <summary>A circle of ground reserved for one station; bearing and distance are measured from the elevator.</summary>
    public readonly struct TestPlot
    {
        /// <summary>Station id ("41", "4A"); a station with several plots appends a lower-case letter ("22b").</summary>
        public readonly string Id;
        public readonly TestZone Zone;
        /// <summary>Degrees clockwise from layout north, and metres along the surface.</summary>
        public readonly float Bearing, Distance;
        public readonly float Radius;

        public TestPlot(string id, TestZone zone, float bearing, float distance, float radius)
        {
            Id = id;
            Zone = zone;
            Bearing = bearing;
            Distance = distance;
            Radius = radius;
        }

        /// <summary>Station id without the plot letter.</summary>
        public string Station => Id.Length > 1 && char.IsLower(Id[Id.Length - 1]) ? Id.Substring(0, Id.Length - 1) : Id;
    }

    /// <summary>
    /// Ground plan of the test world: where every station stands and which shapes the terrain has there. Pure data in
    /// planet-local directions, used by the bake (<see cref="Planets.TestWorldGenerator"/>), the stations and the tests,
    /// so terrain and stations cannot drift apart. The frame turns with the surface: no world axis is ever "up".
    /// </summary>
    public static class TestWorldLayout
    {
        /// <summary>Same radius as the live planet, so curvature, placement grid and streaming behave as in the game.</summary>
        public const int Radius = 340;
        /// <summary>Arc radius (m) round the elevator that is designed; the rest of the planet is a smooth sphere.</summary>
        public const float CapRadius = 215;

        /// <summary>Landing direction (same as on the live planet) and the elevator direction derived from it.</summary>
        public static readonly Vector3 Spawn = new Vector3(0, Radius, -7).normalized;
        public static readonly Vector3 Centre = (Spawn * Radius + EarthElevator.BaseOffset).normalized;
        internal static readonly Vector3 North = Vector3.ProjectOnPlane(Vector3.forward, Centre).normalized;
        private static readonly Vector3 East = Vector3.Cross(Centre, North);

        public static readonly IReadOnlyList<TestPlot> Plots = new[]
        {
            new TestPlot("11", TestZone.Start, 225, 45, 9),
            new TestPlot("12", TestZone.Start, 232, 66, 8),
            new TestPlot("21", TestZone.Vehicles, 0, 112, 24),
            new TestPlot("22", TestZone.Vehicles, 0, 158, 10),
            new TestPlot("22a", TestZone.Vehicles, -20, 158, 10),
            new TestPlot("22b", TestZone.Vehicles, 20, 158, 10),
            new TestPlot("23", TestZone.Vehicles, 26.5f, 112, 26),
            new TestPlot("24", TestZone.Vehicles, 319.5f, 112, 26),
            new TestPlot("25", TestZone.Vehicles, 54, 112, 26),
            new TestPlot("26", TestZone.Vehicles, 112, 53, 11.5f),
            new TestPlot("27", TestZone.Vehicles, 37, 160, 18),
            new TestPlot("28", TestZone.Vehicles, 90, 176, 34),
            new TestPlot("29", TestZone.Vehicles, 10.5f, 184, 16),
            new TestPlot("31", TestZone.Mining, 78.8f, 112, 19.5f),
            new TestPlot("32", TestZone.Mining, 102.8f, 112, 26),
            new TestPlot("33", TestZone.Mining, 57, 160, 18),
            new TestPlot("34", TestZone.Mining, 127.2f, 112, 20),
            new TestPlot("35", TestZone.Mining, 145, 150.5f, 10),
            new TestPlot("36", TestZone.Mining, 153.5f, 112, 30),
            new TestPlot("37", TestZone.Mining, 97, 72, 10),
            new TestPlot("38", TestZone.Mining, 133, 152, 8),
            new TestPlot("39", TestZone.Mining, 47, 193, 20),
            new TestPlot("41", TestZone.Logistics, 252, 40, 8),
            new TestPlot("42", TestZone.Logistics, 206, 74, 17),
            new TestPlot("42a", TestZone.Logistics, 200, 44, 8),
            new TestPlot("43", TestZone.Logistics, 78, 42, 12),
            new TestPlot("44", TestZone.Logistics, 16, 54, 17),
            new TestPlot("45", TestZone.Logistics, 336, 54, 17),
            new TestPlot("46", TestZone.Logistics, 281, 46, 11),
            new TestPlot("47", TestZone.Logistics, 250, 179, 13),
            new TestPlot("48", TestZone.Logistics, 137, 42, 10),
            new TestPlot("49", TestZone.Logistics, 149.5f, 59, 9.5f),
            new TestPlot("4A", TestZone.Logistics, 304, 50, 7),
            new TestPlot("4Aa", TestZone.Logistics, 303, 80, 9),
            new TestPlot("4B", TestZone.Logistics, 243, 112, 35),
            new TestPlot("4C", TestZone.Logistics, 262, 158, 24),
            new TestPlot("4D", TestZone.Logistics, 110, 190, 17),
            new TestPlot("4E", TestZone.Logistics, 72, 150, 17),
            new TestPlot("4F", TestZone.Logistics, 308, 148, 17),
            new TestPlot("4G", TestZone.Logistics, 10, 148, 17),
            new TestPlot("51", TestZone.Building, 182, 112, 24),
            new TestPlot("52", TestZone.Building, 208.5f, 118, 26),
            new TestPlot("53", TestZone.Building, 184, 156, 16),
            new TestPlot("54", TestZone.Building, 206, 166, 15),
            new TestPlot("55", TestZone.Building, 160, 164, 17),
            new TestPlot("61", TestZone.Storage, 259, 78, 7),
            new TestPlot("62", TestZone.Storage, 300, 172, 14),
            new TestPlot("64", TestZone.Storage, 100, 27, 3.5f),
            new TestPlot("65", TestZone.Storage, 120, 78, 7),
            new TestPlot("66", TestZone.Storage, 138, 188, 14),
            new TestPlot("67", TestZone.Storage, 194, 190, 15),
            new TestPlot("71", TestZone.Operation, 322, 158, 14),
            new TestPlot("72", TestZone.Operation, 355, 80, 7),
            new TestPlot("81", TestZone.Chain, 176, 64, 18),
            new TestPlot("81a", TestZone.Chain, 266, 58, 6),
            new TestPlot("82", TestZone.Chain, 22, 188, 18),
            new TestPlot("91", TestZone.Crew, 55, 70, 9),
            new TestPlot("101", TestZone.Save, 35, 74, 6),
            new TestPlot("111", TestZone.Load, 282, 112, 36),
        };

        /// <summary>
        /// Port (named by its material) each plot with a delivering chain sends to. The ports of the cannon follow the order
        /// of the freight program round its deck, so the plot fixes the material: it has to be one whose port lies on the
        /// plot's side. Chains are laid straight; a port on the far side would lead them under the deck or over a ramp, where no
        /// mast may stand. Checked against the cannon model by a test.
        /// </summary>
        public static readonly IReadOnlyList<(string plot, MaterialId material)> Ports = new[]
        {
            ("26", MaterialId.Biomass), ("37", MaterialId.Gold), ("41", MaterialId.Stone), ("42", MaterialId.Soil),
            ("46", MaterialId.CopperOre), ("48", MaterialId.Quartz), ("4A", MaterialId.Crystal), ("4B", MaterialId.Water),
            ("81", MaterialId.IronOre), ("81a", MaterialId.CopperOre)
        };

        /// <summary>Material of the port the chain of a plot delivers to.</summary>
        public static MaterialId PortMaterial(string plot)
        {
            foreach (var port in Ports) if (port.plot == plot) return port.material;
            throw new KeyNotFoundException("Port of test plot " + plot);
        }

        /// <summary>
        /// Centres of the building grids (bearing, distance). The game founds a grid of 64 m radius under the first building
        /// outside every other one, and grids never overlap: where three meet, nothing can stand. These eight fit round the
        /// elevator's grid so that every place the stations build on lies well inside one.
        /// </summary>
        public static readonly Vector2[] Sites =
        {
            new Vector2(10.5f, 165.8f), new Vector2(253.8f, 131.7f), new Vector2(109.7f, 234.9f), new Vector2(49.8f, 231.7f),
            new Vector2(315, 134.2f), new Vector2(142, 144.8f), new Vector2(196.5f, 150.1f), new Vector2(80.1f, 132.9f)
        };

        public static bool TryPlot(string id, out TestPlot plot)
        {
            foreach (var p in Plots)
                if (p.Id == id) { plot = p; return true; }
            plot = default;
            return false;
        }

        public static TestPlot Plot(string id) =>
            TryPlot(id, out var plot) ? plot : throw new KeyNotFoundException("Test plot " + id);

        // ------------------------------------------------------------------ directions

        /// <summary>Unit direction reached from the elevator along a bearing (degrees) after some metres of surface.</summary>
        public static Vector3 Direction(float bearing, float distance)
        {
            float b = bearing * Mathf.Deg2Rad, a = distance / Radius;
            return (Centre * Mathf.Cos(a) + (North * Mathf.Cos(b) + East * Mathf.Sin(b)) * Mathf.Sin(a)).normalized;
        }

        public static Vector3 Direction(in TestPlot plot) => Direction(plot.Bearing, plot.Distance);

        /// <summary>Tangent frame of a plot: forward leads away from the elevator, right is clockwise.</summary>
        public static void Frame(in TestPlot plot, out Vector3 up, out Vector3 forward, out Vector3 right)
        {
            up = Direction(plot);
            forward = Vector3.ProjectOnPlane(up - Centre, up).normalized;
            right = Vector3.Cross(up, forward);
        }

        /// <summary>Direction of a point given in metres inside a plot (x right, z away from the elevator).</summary>
        public static Vector3 Point(in TestPlot plot, float x, float z)
        {
            Frame(plot, out var up, out var forward, out var right);
            return Along(up, forward, right, x, z);
        }

        public static Vector3 Point(string plot, float x, float z) => Point(Plot(plot), x, z);

        internal static Vector3 Along(Vector3 up, Vector3 forward, Vector3 right, float x, float z)
        {
            float d = Mathf.Sqrt(x * x + z * z);
            if (d < 1e-5f) return up;
            float a = d / Radius;
            return (up * Mathf.Cos(a) + (forward * z + right * x) / d * Mathf.Sin(a)).normalized;
        }

        /// <summary>Metres along the surface between two directions (exact also for small angles).</summary>
        public static float Arc(Vector3 a, Vector3 b) => Mathf.Atan2(Vector3.Cross(a, b).magnitude, Vector3.Dot(a, b)) * Radius;

        /// <summary>Position (x right, z away from the elevator) of a direction in a plot's frame.</summary>
        public static Vector2 Local(in TestPlot plot, Vector3 direction)
        {
            Frame(plot, out var up, out var forward, out var right);
            Vector3 n = direction.normalized;
            Vector3 t = n - up * Vector3.Dot(n, up);
            float s = t.magnitude;
            if (s < 1e-7f) return Vector2.zero;
            t *= Arc(n, up) / s;
            return new Vector2(Vector3.Dot(t, right), Vector3.Dot(t, forward));
        }

        /// <summary>The direction lies in the plot's circle (plus a margin).</summary>
        public static bool Contains(in TestPlot plot, Vector3 direction, float margin = 0) =>
            Arc(direction.normalized, Direction(plot)) <= plot.Radius + margin;

        /// <summary>The direction lies in the designed cap: no random decoration there.</summary>
        public static bool InCap(Vector3 direction) => Arc(direction.normalized, Centre) < CapRadius;

        // ------------------------------------------------------------------ terrain shapes, metres in the plot frame

        /// <summary>A ramp up, a level top and the same ramp down, along z and centred on the plot.</summary>
        public readonly struct Ramp
        {
            public readonly float X, Degrees;
            public Ramp(float x, float degrees) { X = x; Degrees = degrees; }
            public float Run => RampHeight / Mathf.Tan(Degrees * Mathf.Deg2Rad);
        }

        public const float RampHeight = 4, RampHalfWidth = 4, RampTop = 5;
        /// <summary>Station 23.</summary>
        public static readonly Ramp[] Ramps = { new Ramp(-18, 45), new Ramp(-9, 20), new Ramp(0, 10), new Ramp(9, 30), new Ramp(18, 60) };

        /// <summary>Station 24: free-standing blocks with vertical fronts (x of the centre, height).</summary>
        public static readonly Vector2[] Steps =
            { new Vector2(-16, .5f), new Vector2(-8, 1), new Vector2(0, 1.6f), new Vector2(8, 2), new Vector2(16, 3.5f) };
        public const float StepHalfWidth = 3.5f, StepHalfDepth = 3, StepZ = -11;
        /// <summary>Station 24: bump field (wave height and length), trench and the three ground strips behind it.</summary>
        public const float BumpHeight = .6f, BumpLength = 6, BumpZ = 3, BumpHalfX = 14, BumpHalfZ = 6;
        public const float TrenchZ = 13, TrenchHalfWidth = 1.25f, TrenchDepth = 3, TrenchHalfLength = 12;
        public const float StripZ = 19, StripHalfLength = 4;
        public static readonly (float x, MaterialId material)[] Strips =
            { (-10, MaterialId.Soil), (0, MaterialId.Stone), (10, MaterialId.IronOre) };

        /// <summary>Station 25: rock wall for the borer (z of the front face) and a lower bank for the excavator.</summary>
        public const float VehicleWallZ = 12, VehicleWallHeight = 8, VehicleWallX = 9, VehicleBankX = -11, VehicleBankHeight = 4,
            VehicleWallHalfWidth = 8, VehicleWallDepth = 9;

        /// <summary>Station 31: one deposit of every solid material, on a grid; biomass grows on the last bed.</summary>
        public static readonly MaterialId[] Garden =
        {
            MaterialId.Stone, MaterialId.Soil, MaterialId.IronOre, MaterialId.CopperOre,
            MaterialId.Quartz, MaterialId.Crystal, MaterialId.Gold, MaterialId.Titanium,
            MaterialId.AlienAlloy, MaterialId.CoreMaterial, MaterialId.Biomass
        };
        public const float GardenRadius = 2.4f;
        /// <summary>Place of garden bed <paramref name="index"/> (rows of four).</summary>
        public static Vector2 GardenBed(int index) => new Vector2((index % 4 - 1.5f) * 7.5f, (index / 4 - 1) * 8f);

        /// <summary>Station 32: quarry floors (depth, half width); one per hardness class 1-4.</summary>
        public static readonly (float depth, float half)[] Quarry = { (2, 17), (8, 12), (20, 8), (45, 4) };

        /// <summary>Station 33: vertical wall with an overhang, and a 35-degree slope beside it.</summary>
        public const float WallHeight = 12, WallX = -8, WallHalfWidth = 7, WallZ = 1, WallDepth = 9;
        public const float OverhangDepth = 3, OverhangHeight = 4;
        public const float SlopeDegrees = 35, SlopeX = 8, SlopeHalfWidth = 6, SlopeZ = -8, SlopeHeight = 9;

        /// <summary>Station 34: mound with a straight tunnel into a crystal chamber under its top.</summary>
        public const float MoundRadius = 17, MoundHeight = 13, TunnelRadius = 2.8f, ChamberHeight = 4.7f;

        /// <summary>Station 35: corner shared by eight 16-m chunks, about two metres below the surface.</summary>
        public static readonly Vector3Int ChunkCorner = new Vector3Int(112, 304, -96);

        /// <summary>Station 36: ore patches of the robot field.</summary>
        public static readonly (Vector2 at, MaterialId material)[] RobotPatches =
        {
            (new Vector2(-12, 8), MaterialId.IronOre), (new Vector2(12, 8), MaterialId.CopperOre), (new Vector2(0, 16), MaterialId.Quartz)
        };

        /// <summary>Station 38: shaft down to the core shell with a chamber at its end.</summary>
        public const float ShaftRadius = 3, ShaftChamber = 6;

        /// <summary>Station 42: round hill the long chain climbs over.</summary>
        public const float HillRadius = 16, HillHeight = 5.5f;

        /// <summary>Station 4B: round pond (water line below the ground, radius of the shore, depth in the middle).</summary>
        public const float PondLevel = -.5f, PondRadius = 27, PondDepth = 12, PondBlend = 32;

        /// <summary>Station 52: tilted building grounds (centre in the plot, slope), rising with z.</summary>
        public static readonly (float x, float z, float degrees)[] Terraces =
        {
            (-14, -9, 10), (0, -9, 15), (14, -9, 20), (-14, 9, 22), (0, 9, 25), (14, 9, 30)
        };
        public const float TerraceHalfWidth = 5.5f, TerraceHalfLength = 6.5f;

        /// <summary>Station 53: niche under a roof slab, and a free-standing wall.</summary>
        public const float NicheX = -7, NicheHeight = 3, NicheHalf = 5, FreeWallX = 7, FreeWallHeight = 5;

        /// <summary>Station 81: mixed iron and copper field the robot works in.</summary>
        public static readonly Vector2 MixedField = new Vector2(0, 8);
    }
}
