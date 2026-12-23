using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>What the moving part of a ruin (<c>&lt;Model&gt;_Reveal</c>) does once the site is dug free.</summary>
    public enum RevealKind { None, Rise, Turn, Open }

    /// <summary>
    /// Measures of one ruin model in model coordinates (metres, y up, origin in the middle of the footprint on the ground
    /// line, front towards +z). The foundation reaches <see cref="Foundation"/> below the ground line over the whole
    /// footprint; <see cref="Bury"/> is the depth of earth heaped over the ground line by the bake.
    /// </summary>
    public readonly struct StructureSpec
    {
        public readonly string Model;
        /// <summary>Half footprint (x, z), height above the ground line, foundation depth below it, earth above it.</summary>
        public readonly float HalfX, HalfZ, Height, Foundation, Bury;
        /// <summary>An excavation site (with progress, animation and reward); walls, stairs and quays are not.</summary>
        public readonly bool IsSite;
        public readonly RevealKind Reveal;
        /// <summary>Metres (Rise) or degrees (Turn, Open) of the reveal animation.</summary>
        public readonly float RevealAmount;
        /// <summary>Hollow rooms, filled with earth by the bake.</summary>
        public readonly Bounds[] Interior;

        public StructureSpec(string model, float halfX, float halfZ, float height, float foundation, float bury, bool isSite,
            RevealKind reveal, float revealAmount, params Bounds[] interior)
        {
            Model = model; HalfX = halfX; HalfZ = halfZ; Height = height; Foundation = foundation; Bury = bury;
            IsSite = isSite; Reveal = reveal; RevealAmount = revealAmount; Interior = interior ?? Array.Empty<Bounds>();
        }

        /// <summary>Share of the height above the ground line that lies under earth in the untouched world.</summary>
        public float BuriedShare => Height > 0 ? Bury / Height : 0;
    }

    /// <summary>
    /// The table of all ruin models of the coast planet. The rows between the markers are generated from the manifests of
    /// the Blender kit (Tools/Blender/staedte/manifest) by "Planet Harvest/Modelle/Küstenmodelle: Maße aus Manifesten
    /// übernehmen"; the bake, the excavation rules and the tests read only this table.
    /// </summary>
    public static class StructureSpecs
    {
        private static readonly StructureSpec[] Table =
        {
            // <specs>
            new StructureSpec("Harbor_Lighthouse", 4.04f, 4.03f, 23.9f, 3f, 11f, true, RevealKind.Rise, 2.3f, Room(0f, 2.6f, 0f, 4f, 4.6f, 4f)),
            new StructureSpec("Harbor_TowerHouse", 4.49f, 4.49f, 14.88f, 3f, 7f, true, RevealKind.Rise, 1.5f, Room(0f, 2.6f, 0f, 5.8f, 4.8f, 5.8f)),
            new StructureSpec("Harbor_Warehouse", 7.95f, 4.98f, 7.57f, 3f, 4f, true, RevealKind.Turn, -100f, Room(0f, 2.1f, -0.3f, 14f, 3.9f, 7f)),
            new StructureSpec("Harbor_MarketHall", 8.75f, 5.75f, 9.07f, 3f, 4.4f, true, RevealKind.Rise, 1.9f, Room(0f, 2.2f, 0f, 14.6f, 4.1f, 8.8f)),
            new StructureSpec("Harbor_House_A", 4.04f, 3.72f, 7.82f, 3f, 4f, true, RevealKind.Rise, 1.5f, Room(0f, 2.2f, 0f, 5.8f, 4.1f, 4.6f)),
            new StructureSpec("Harbor_House_B", 5.07f, 3.57f, 9.85f, 3f, 4.8f, true, RevealKind.Turn, 82f, Room(1.55f, 1.75f, 0f, 4.7f, 3f, 4.6f), Room(-3f, 1.6f, -0.2f, 2.4f, 2.8f, 3.6f)),
            new StructureSpec("Harbor_Quay", 7.12f, 2.2f, 3.2f, 3f, 1.5f, false, RevealKind.None, 0f),
            new StructureSpec("Harbor_Crane", 2.96f, 3.28f, 13.07f, 3f, 5.6f, true, RevealKind.Turn, 165f, Room(0f, 2.2f, 0f, 2.9f, 4f, 2.9f)),
            new StructureSpec("Harbor_ShipHull", 8.77f, 2.82f, 5.8f, 3f, 3f, true, RevealKind.Rise, 3.2f, Room(-0.6f, 2.1f, 0f, 9f, 1.7f, 2f)),
            new StructureSpec("Harbor_Gate", 5.86f, 2.01f, 10.2f, 3f, 4.6f, true, RevealKind.Rise, 4.1f, Room(0f, 2.3f, 0f, 3.3f, 4.2f, 3.4f)),
            new StructureSpec("Harbor_Workshop", 4.82f, 3.94f, 7.02f, 3f, 3.5f, true, RevealKind.Turn, 112f, Room(0f, 1.85f, -0.1f, 7.6f, 3.3f, 5.6f)),
            new StructureSpec("Lock_Chamber", 11.02f, 5.22f, 7.05f, 3f, 3.6f, true, RevealKind.Rise, 1.7f, Room(0f, 2.55f, 0f, 18.4f, 4.7f, 5.2f)),
            new StructureSpec("Lock_Gate", 5.07f, 1.55f, 8.02f, 3f, 4f, true, RevealKind.Rise, 3f, Room(0f, 2.4f, 0f, 4.4f, 4.5f, 2.2f)),
            new StructureSpec("Lock_ControlTower", 3.51f, 3.52f, 16.35f, 3f, 7f, true, RevealKind.Rise, 2.4f, Room(0f, 2.3f, 0f, 4.2f, 4.2f, 2.3f), Room(0f, 2.3f, 0f, 2.3f, 4.2f, 4.2f)),
            new StructureSpec("Lock_Aqueduct", 8.1f, 2.05f, 13.16f, 3f, 5.4f, true, RevealKind.Rise, 1.6f),
            new StructureSpec("Lock_PumpHouse", 5.02f, 4.36f, 8.5f, 3f, 4f, true, RevealKind.Turn, 300f, Room(0f, 2.2f, 0f, 7.6f, 4f, 5.5f)),
            new StructureSpec("Lock_Stairs", 2.1f, 5.03f, 6.45f, 3f, 3f, false, RevealKind.None, 0f),
            new StructureSpec("Lock_TerraceHouse_A", 4.15f, 3.63f, 7.4f, 3f, 3.6f, true, RevealKind.Turn, -115f, Room(-0.7f, 1.75f, 0f, 4.4f, 3.2f, 4.8f)),
            new StructureSpec("Lock_TerraceHouse_B", 4.56f, 4.1f, 11.12f, 3f, 4.8f, true, RevealKind.Rise, 1.5f, Room(0f, 1.85f, 0f, 6.8f, 3.4f, 5.6f)),
            new StructureSpec("Lock_Wall", 6.12f, 1.3f, 4.95f, 3f, 2.5f, false, RevealKind.None, 0f),
            new StructureSpec("Lock_Portal", 4.95f, 2.08f, 10.82f, 3f, 5f, true, RevealKind.Turn, -90f, Room(0f, 2.6f, 0f, 3.8f, 4.9f, 3f)),
            new StructureSpec("Lock_Basin", 5.97f, 5.98f, 4.2f, 3f, 2f, true, RevealKind.Rise, 1.5f, Room(0f, 0.9f, 0f, 7.4f, 1.5f, 7.4f)),
            new StructureSpec("High_Observatory", 6.92f, 6.94f, 13.94f, 3f, 7f, true, RevealKind.Turn, 140f, Room(0f, 3.6f, 0f, 6f, 6.8f, 6f)),
            new StructureSpec("High_Temple", 7.84f, 5.99f, 12.58f, 3f, 5.5f, true, RevealKind.Rise, 1.7f, Room(0f, 2.8f, -1.5f, 9.6f, 5.2f, 5.6f)),
            new StructureSpec("High_Tower", 3.36f, 3.37f, 20.7f, 3f, 9.5f, true, RevealKind.Rise, 2.3f, Room(0f, 2.7f, 0f, 4.2f, 5f, 4.2f)),
            new StructureSpec("High_House_A", 3.85f, 3.61f, 7.2f, 3f, 3.5f, true, RevealKind.Turn, 150f, Room(0f, 1.8f, 0f, 5.8f, 3f, 4.6f)),
            new StructureSpec("High_House_B", 4.41f, 4.13f, 9.51f, 3f, 4.5f, true, RevealKind.Turn, 112f, Room(0f, 2.6f, -0.35f, 6f, 4.7f, 4.6f)),
            new StructureSpec("High_RingWall", 6.57f, 1.32f, 6.04f, 3f, 3f, false, RevealKind.None, 0f),
            new StructureSpec("High_Stair", 2.66f, 5f, 5.22f, 3f, 2.5f, false, RevealKind.None, 0f),
            new StructureSpec("High_Plaza", 5.93f, 5.92f, 4.3f, 3f, 2f, true, RevealKind.Rise, 2.6f),
            new StructureSpec("High_Archive", 5.78f, 4.59f, 9.12f, 3f, 4.5f, true, RevealKind.Turn, 78f, Room(0f, 2.8f, -0.75f, 9.4f, 5.2f, 5.6f)),
            new StructureSpec("High_Gate", 4.91f, 1.93f, 9.9f, 3f, 5f, true, RevealKind.Turn, 82f),
            new StructureSpec("Wild_Watchtower", 3.16f, 3.11f, 14.12f, 3f, 6.6f, true, RevealKind.Turn, 150f, Room(0f, 4.5f, 0f, 3.2f, 8.4f, 3.2f)),
            new StructureSpec("Wild_Shrine", 4.03f, 4.05f, 7.64f, 3f, 3.6f, true, RevealKind.Turn, -100f, Room(0f, 2.4f, 0f, 3.8f, 4.4f, 3.8f)),
            new StructureSpec("Wild_AqueductRuin", 7.2f, 2.04f, 10.95f, 3f, 4.6f, true, RevealKind.Rise, 1.2f),
            new StructureSpec("Wild_Waystone", 1.6f, 1.59f, 5.01f, 3f, 2.4f, true, RevealKind.Turn, 270f),
            new StructureSpec("Wild_SignalTower", 2.59f, 2.59f, 18.04f, 3f, 8.2f, true, RevealKind.Rise, 1.75f, Room(0f, 1.95f, 0f, 2.9f, 3.5f, 2.9f)),
            new StructureSpec("Wild_Cistern", 5.04f, 5.03f, 4.01f, 3f, 2f, true, RevealKind.Rise, 1.35f),
            // </specs>
        };

        private static readonly Dictionary<string, StructureSpec> ByModel = Index();

        public static IReadOnlyList<StructureSpec> All => Table;

        public static bool TryGet(string model, out StructureSpec spec)
        {
            if (model != null) return ByModel.TryGetValue(model, out spec);
            spec = default;
            return false;
        }

        private static Dictionary<string, StructureSpec> Index()
        {
            var index = new Dictionary<string, StructureSpec>(Table.Length, StringComparer.Ordinal);
            foreach (var spec in Table) index.Add(spec.Model, spec);
            return index;
        }

        private static Bounds Room(float cx, float cy, float cz, float sx, float sy, float sz) =>
            new Bounds(new Vector3(cx, cy, cz), new Vector3(sx, sy, sz));
    }
}
