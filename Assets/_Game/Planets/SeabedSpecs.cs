using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Measures of the landmarks of the sea floor (<see cref="SeabedFinds"/>). They come from the same Blender kit as the
    /// ruins and the rows between the markers from the same menu, "Planet Harvest/Modelle/Küstenmodelle: Maße aus
    /// Manifesten übernehmen". A table of their own, because every row of <see cref="StructureSpecs"/> belongs to the bake:
    /// these models are placed at run time and a change here never touches the world id.
    /// </summary>
    public static class SeabedSpecs
    {
        private static readonly StructureSpec[] Table =
        {
            // <specs>
            new StructureSpec("Sea_LeviathanRibs", 18.19f, 6.86f, 9.69f, 3f, 3.6f, false, RevealKind.None, 0f),
            new StructureSpec("Sea_PearlShell", 6.32f, 5.25f, 7.09f, 3f, 2.8f, false, RevealKind.None, 0f),
            new StructureSpec("Sea_VentField", 8.27f, 8.19f, 12.03f, 3f, 4.8f, false, RevealKind.None, 0f),
            new StructureSpec("Sea_TideOrgan", 7.18f, 4.99f, 11.03f, 3f, 4.4f, false, RevealKind.None, 0f),
            new StructureSpec("Sea_SunkenGate", 9.16f, 4.6f, 15.87f, 3f, 6.4f, false, RevealKind.None, 0f),
            new StructureSpec("Sea_ProbeWreck", 13.38f, 5.16f, 7.33f, 3f, 2.8f, false, RevealKind.None, 0f),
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

        // Rows with hollow rooms use it (the generator writes them like those of StructureSpecs).
        private static Bounds Room(float cx, float cy, float cz, float sx, float sy, float sz) =>
            new Bounds(new Vector3(cx, cy, cz), new Vector3(sx, sy, sz));
    }
}
