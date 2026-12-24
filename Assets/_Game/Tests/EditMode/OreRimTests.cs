using NUnit.Framework;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Where the ore of a terrain face ends (ENTSCHEIDUNGEN.md #522): the masks of <see cref="OreRim"/>, and that the
    /// terrain shader reads them so that an ore face is its neighbour's rock on every edge the ore ends at.
    /// </summary>
    public class OreRimTests
    {
        private const int Iron = OreRim.FirstOre, Copper = OreRim.FirstOre + 1;
        // Bits: edges -u, +u, -v, +v, then corners (-u,-v), (+u,-v), (+u,+v), (-u,+v).
        private const int Left = 1, Right = 2, Down = 4, Up = 8, LeftDown = 16, RightDown = 32, RightUp = 64, LeftUp = 128;

        private static int[] Around(int everywhere)
        {
            var around = new int[OreRim.Around];
            for (int k = 0; k < around.Length; k++) around[k] = everywhere;
            return around;
        }

        [Test]
        public void OreThatGoesOnAllRoundHasNoRim()
        {
            OreRim.Masks(Iron, Around(Iron), out int all, out int stone);
            Assert.AreEqual(0, all);
            Assert.AreEqual(0, stone);
        }

        [Test]
        public void TheOreEndsAtStoneSoilAndAnotherOreButOnlyStoneCountsAsStone()
        {
            var around = Around(Iron);
            around[0] = OreRim.Stone;
            around[1] = OreRim.Soil;
            around[3] = Copper;
            OreRim.Masks(Iron, around, out int all, out int stone);
            Assert.AreEqual(Left | Right | Up, all);
            Assert.AreEqual(Left, stone, "soil and another ore end in the bare rock of the stratum");
        }

        [Test]
        public void AnOutsideCornerAHoleAndTheHeartAreNoRim()
        {
            var around = Around(Iron);
            around[0] = OreRim.Nothing;
            around[2] = OreRim.Heart;
            around[6] = OreRim.Nothing;
            OreRim.Masks(Iron, around, out int all, out _);
            Assert.AreEqual(0, all);
        }

        [Test]
        public void ACornerCountsOnlyWhereTheOreGoesOnAcrossBothOfItsEdges()
        {
            // An L-shaped vein: the same ore to the right and above, stone in the corner between them.
            var around = Around(Iron);
            around[6] = OreRim.Stone;
            OreRim.Masks(Iron, around, out int all, out int stone);
            Assert.AreEqual(RightUp, all);
            Assert.AreEqual(RightUp, stone);

            // Beside an edge that ends anyway the corner adds nothing.
            around[1] = OreRim.Stone;
            OreRim.Masks(Iron, around, out all, out _);
            Assert.AreEqual(Right, all);

            // At an outside corner the face across the corner does not touch this one.
            around[1] = OreRim.Nothing;
            OreRim.Masks(Iron, around, out all, out _);
            Assert.AreEqual(0, all);
        }

        [Test]
        public void SoilStoneAndTheHeartNeverGetARim()
        {
            foreach (int layer in new[] { OreRim.Soil, OreRim.Stone, OreRim.Heart })
            {
                OreRim.Masks(layer, Around(Iron), out int all, out int stone);
                Assert.AreEqual(0, all, "layer " + layer);
                Assert.AreEqual(0, stone, "layer " + layer);
            }
        }

        // ------------------------------------------------------------------ port of EarthTerrain.shader (same names)

        private static float Smoothstep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        private static float Frac(float x) => x - Mathf.Floor(x);
        private static float RimBit(float mask, float scale) => Frac(Mathf.Floor(mask * scale) * .5f) >= .25f ? 1 : 0;

        private static float Nearest(float mask, float[] edge, float[] corner)
        {
            float least = 4;
            for (int k = 0; k < 4; k++)
            {
                least = Mathf.Min(least, Mathf.Lerp(4, edge[k], RimBit(mask, 1f / (1 << k))));
                least = Mathf.Min(least, Mathf.Lerp(4, corner[k], RimBit(mask, 1f / (16 << k))));
            }
            return least;
        }

        private static float OreCore(Vector2 rim, float ragged, out float stone)
        {
            float maskX = Mathf.Floor(rim.x), maskY = Mathf.Floor(rim.y);
            float fx = Mathf.Clamp01((rim.x - maskX - .25f) * 2), fy = Mathf.Clamp01((rim.y - maskY - .25f) * 2);
            float[] edge = { fx, 1 - fx, fy, 1 - fy };
            float[] corner =
            {
                new Vector2(edge[0], edge[2]).magnitude, new Vector2(edge[1], edge[2]).magnitude,
                new Vector2(edge[1], edge[3]).magnitude, new Vector2(edge[0], edge[3]).magnitude
            };
            const float reach = .35f;
            float inU = 0, inV = 0, inCorner = 0;
            for (int k = 0; k < 4; k++)
            {
                float inEdge = Mathf.Clamp01(reach - edge[k]) * RimBit(maskX, 1f / (1 << k));
                if (k < 2) inU = Mathf.Max(inU, inEdge); else inV = Mathf.Max(inV, inEdge);
                inCorner = Mathf.Max(inCorner, Mathf.Clamp01(reach - corner[k]) * RimBit(maskX, 1f / (16 << k)));
            }
            float inside = reach - Mathf.Max(new Vector2(inU, inV).magnitude, inCorner);
            float toStone = Nearest(maskY, edge, corner);
            // The bits of the soil are those of "all" without the stone's: a subset, so the difference is a mask again.
            float toSoil = Nearest(maskX - maskY, edge, corner);
            stone = Mathf.Clamp01((toSoil - toStone) * 5 + .5f);
            return Smoothstep(.12f, .18f, inside + .12f * Mathf.Clamp(ragged, -1, 1));
        }

        /// <summary>uv0 as the mesh writes it at the quad's corners, interpolated to a place inside the face.</summary>
        private static Vector2 Rim(float u, float v, int all, int stone) => new Vector2(
            Mathf.Lerp(OreRim.Pack(0, all), OreRim.Pack(1, all), u), Mathf.Lerp(OreRim.Pack(0, stone), OreRim.Pack(1, stone), v));

        [Test]
        public void TheShaderReadsEveryMaskBackFromTheInterpolatedUv()
        {
            for (int mask = 0; mask < 256; mask++)
                foreach (float at in new[] { 0f, .001f, .37f, .999f, 1f })
                {
                    Vector2 rim = Rim(at, 1 - at, mask, 255 - mask);
                    Assert.AreEqual(mask, Mathf.Floor(rim.x), "mask " + mask + " at " + at);
                    Assert.AreEqual(255 - mask, Mathf.Floor(rim.y), "mask " + mask + " at " + at);
                    Assert.AreEqual(at, (rim.x - Mathf.Floor(rim.x) - .25f) * 2, 1e-3f);
                    for (int k = 0; k < 8; k++)
                        Assert.AreEqual((mask >> k) & 1, RimBit(Mathf.Floor(rim.x), 1f / (1 << k)), "bit " + k + " of " + mask);
                }
        }

        [Test]
        public void OnAnEdgeTheOreEndsAtTheFaceIsTheNeighboursRockWhateverTheNoise()
        {
            foreach (float ragged in new[] { -3f, -1f, 0f, .4f, 1f, 3f })
                for (float along = 0; along <= 1; along += .125f)
                {
                    Assert.AreEqual(0, OreCore(Rim(0, along, Left, 0), ragged, out _), "left edge, noise " + ragged);
                    Assert.AreEqual(0, OreCore(Rim(1, along, Right, 0), ragged, out _), "right edge, noise " + ragged);
                    Assert.AreEqual(0, OreCore(Rim(along, 0, Down, 0), ragged, out _), "lower edge, noise " + ragged);
                    Assert.AreEqual(0, OreCore(Rim(along, 1, Up, 0), ragged, out _), "upper edge, noise " + ragged);
                }
            Assert.AreEqual(0, OreCore(Rim(1, 1, RightUp, 0), 1, out _), "the corner of an L-shaped vein");
        }

        [Test]
        public void TheMiddleOfABlockIsAlwaysOreAndAFaceWithoutRimIsOreToItsEdges()
        {
            foreach (float ragged in new[] { -1f, 0f, 1f })
            {
                Assert.AreEqual(1, OreCore(Rim(.5f, .5f, 255, 0), ragged, out _), "a single ore cell, noise " + ragged);
                Assert.AreEqual(1, OreCore(Rim(0, 0, 0, 0), ragged, out _));
                Assert.AreEqual(1, OreCore(Rim(1, .3f, Left | Down, 0), ragged, out _), "the edge the vein goes on across");
            }
        }

        [Test]
        public void TwoFacesOfOneVeinAgreeOnTheirCommonEdge()
        {
            // Left face: stone below. Right face: the vein goes on below it, so only its lower left corner meets the stone.
            for (float up = 0; up <= 1; up += .05f)
                foreach (float ragged in new[] { -1f, 0f, 1f })
                    Assert.AreEqual(OreCore(Rim(1, up, Down, Down), ragged, out _), OreCore(Rim(0, up, LeftDown, LeftDown), ragged, out _),
                        1e-4f, "height " + up + ", noise " + ragged);
        }

        [Test]
        public void TheRockTheOreEndsInIsTheNearerNeighbours()
        {
            // Stone on the left, soil on the right.
            OreCore(Rim(.05f, .5f, Left | Right, Left), 0, out float nearStone);
            OreCore(Rim(.95f, .5f, Left | Right, Left), 0, out float nearSoil);
            Assert.AreEqual(1, nearStone);
            Assert.AreEqual(0, nearSoil);
            OreCore(Rim(.5f, .5f, Left, Left), 0, out float onlyStone);
            OreCore(Rim(.5f, .5f, Left, 0), 0, out float onlySoil);
            Assert.AreEqual(1, onlyStone);
            Assert.AreEqual(0, onlySoil);
        }
    }
}
