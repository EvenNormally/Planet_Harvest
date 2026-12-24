namespace PlanetHarvest.Voxel
{
    /// <summary>
    /// Where the ore of a terrain face ends (ENTSCHEIDUNGEN.md #522). Every face of an ore cell is a quad of its own
    /// material, so without this the ore stops at the cell edge in a ruler-straight cut. The terrain shader lets the ore
    /// run out into the neighbour's rock inside the ore block instead (EarthTerrain.shader, <c>OreCore</c>): on the edge
    /// itself the face shows the neighbour's rock, a neighbour never shows ore. This class only says at which edges and
    /// corners of a face that happens. Pure: no Unity objects.
    /// </summary>
    public static class OreRim
    {
        /// <summary>Terrain layers as <see cref="VoxelPlanet"/> meshes them: soil, stone, the ores, the planet heart.</summary>
        public const int Soil = 0, Stone = 1, FirstOre = 2, Heart = 9;
        /// <summary>No face continues there: an outside corner (the cell's own next face) or a hole.</summary>
        public const int Nothing = -1;
        /// <summary>Faces looked at round one face: across its four edges and its four corners.</summary>
        public const int Around = 8;
        /// <summary>Bits of the edges -u, +u, -v, +v and of the corners (-u,-v), (+u,-v), (+u,+v), (-u,+v).</summary>
        public const int EdgeBits = 0x0F, CornerBits = 0xF0;

        // Edges that meet in corner k (bit numbers).
        private static readonly int[] CornerU = { 0, 1, 1, 0 }, CornerV = { 2, 2, 3, 3 };

        /// <summary>True for a layer whose faces get a rim at all: an ore, not the heart (it glows on its own).</summary>
        public static bool Fades(int layer) => layer >= FirstOre && layer != Heart;

        /// <summary>
        /// <paramref name="around"/>: layer of the face that continues this one across each edge and corner, in the order
        /// of the bits, <see cref="Nothing"/> where none does. <paramref name="all"/>: where the ore ends.
        /// <paramref name="stone"/>: where it ends in stone; the rest of <paramref name="all"/> ends in the bare rock of
        /// the stratum (soil, and another ore: both ores then end in the same rock on their common edge).
        /// A corner counts only where the same ore goes on across both of its edges: beside an ending edge it adds
        /// nothing, and at an outside corner the face across the corner does not touch this one.
        /// </summary>
        public static void Masks(int own, int[] around, out int all, out int stone)
        {
            all = 0;
            stone = 0;
            if (!Fades(own)) return;
            for (int k = 0; k < 4; k++)
            {
                if (!Ends(own, around[k])) continue;
                all |= 1 << k;
                if (around[k] == Stone) stone |= 1 << k;
            }
            for (int k = 0; k < 4; k++)
            {
                if (around[CornerU[k]] != own || around[CornerV[k]] != own || !Ends(own, around[4 + k])) continue;
                all |= 16 << k;
                if (around[4 + k] == Stone) stone |= 16 << k;
            }
        }

        private static bool Ends(int own, int other) => other != Nothing && other != own && other != Heart;

        /// <summary>
        /// One component of a vertex's uv0 on earth planets: the place in the face (0 or 1 at the quad's corners) in the
        /// fraction, the mask in the whole part. The fraction stays between 0.25 and 0.75, so the shader gets the mask back
        /// with a floor wherever it is interpolated inside the quad.
        /// </summary>
        public static float Pack(int place, int mask) => place * 0.5f + 0.25f + mask;
    }
}
