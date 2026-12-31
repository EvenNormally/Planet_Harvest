using NUnit.Framework;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The kit of the gameplay HUD is frozen (ENTSCHEIDUNGEN.md #595): the HUD, the world signs and the menus were built
    /// from the same colours and plates, so a changed value here changes the HUD. The look of menus and device windows
    /// lives in <c>CasingKit</c>; whoever needs another colour there adds it there. These values are the state of
    /// 30.12.2026 and only change together with a decision that names the HUD.
    /// </summary>
    public class UiKitFrozenTests
    {
        private static void Same(Color32 expected, Color32 actual, string name) =>
            Assert.AreEqual((expected.r, expected.g, expected.b, expected.a), (actual.r, actual.g, actual.b, actual.a), name);

        [Test]
        public void TheColourRolesOfTheHudKeepTheirValues()
        {
            Same(new Color32(20, 22, 32, 246), UiKit.Ink, nameof(UiKit.Ink));
            Same(new Color32(50, 57, 76, 250), UiKit.Slate, nameof(UiKit.Slate));
            Same(new Color32(28, 32, 45, 236), UiKit.Navy, nameof(UiKit.Navy));
            Same(new Color32(66, 76, 98, 246), UiKit.NavyLight, nameof(UiKit.NavyLight));
            Same(new Color32(25, 29, 41, 255), UiKit.Deep, nameof(UiKit.Deep));
            Same(new Color32(42, 48, 65, 250), UiKit.DeepTile, nameof(UiKit.DeepTile));
            Same(new Color32(58, 68, 92, 255), UiKit.TileHover, nameof(UiKit.TileHover));
            Same(new Color32(24, 70, 86, 255), UiKit.TileActive, nameof(UiKit.TileActive));
            Same(new Color32(34, 37, 48, 210), UiKit.TileOff, nameof(UiKit.TileOff));
            Same(new Color32(244, 240, 226, 255), UiKit.Paper, nameof(UiKit.Paper));
            Same(new Color32(196, 204, 222, 255), UiKit.Muted, nameof(UiKit.Muted));
            Same(new Color32(22, 22, 34, 255), UiKit.OnBright, nameof(UiKit.OnBright));
            Same(new Color32(120, 232, 176, 255), UiKit.Mint, nameof(UiKit.Mint));
            Same(new Color32(240, 186, 66, 255), UiKit.Selection, nameof(UiKit.Selection));
            Same(new Color32(255, 122, 104, 255), UiKit.Pink, nameof(UiKit.Pink));
            Same(new Color32(70, 226, 244, 255), UiKit.Cyan, nameof(UiKit.Cyan));
            Same(new Color32(70, 226, 244, 96), UiKit.CyanGlow, nameof(UiKit.CyanGlow));
            Same(new Color32(255, 152, 44, 255), UiKit.Orange, nameof(UiKit.Orange));
            Same(new Color32(118, 126, 142, 255), UiKit.Steel, nameof(UiKit.Steel));
            Same(new Color32(26, 18, 33, 255), UiKit.InkLine, nameof(UiKit.InkLine));
            Same(new Color32(255, 255, 255, 26), UiKit.Seam, nameof(UiKit.Seam));
        }

        [Test]
        public void TagsSpacingAndMotionKeepTheirValues()
        {
            Assert.AreEqual("<color=#78E8B0>", UiKit.GoodTag);
            Assert.AreEqual("<color=#FF7A68>", UiKit.BadTag);
            Assert.AreEqual("<color=#F0BA42>", UiKit.WarnTag);
            Assert.AreEqual("<color=#C4CCDE>", UiKit.MutedTag);
            Assert.AreEqual("<color=#46E2F4>", UiKit.LightTag);
            Assert.AreEqual("</color>", UiKit.EndTag);
            Assert.AreEqual(12f, UiKit.Gutter);
            Assert.AreEqual(86f, UiKit.TileSize);
            Assert.AreEqual(12f, UiKit.Chamfer);
            Assert.AreEqual(5f, UiKit.MinChamfer);
            Assert.AreEqual(.14f, UiMotion.FadeSeconds);
            Assert.AreEqual(9f, UiMotion.GlideRate);
            Assert.AreEqual(12, UiShape.MaxParts);
            Assert.AreEqual(32, UiShape.MaxPoints);
            Assert.AreEqual(2, UiShape.MaxMarks);
        }

        [Test]
        public void ThePlatesOfTheHudKeepTheirCutAndBorder()
        {
            Check(UiKit.Plate, "UI Platte", 128, 52);
            Check(UiKit.Chip, "UI Plättchen", 64, 20);
            Check(UiKit.Frame, "UI Rahmen", 128, 52);
            Check(UiKit.Ring, "UI Ring", 96, 0);
            Check(UiKit.Dots, "UI Raster", 16, 0);
            Assert.AreSame(UiKit.Plate, UiKit.Rounded);
        }

        private static void Check(Sprite sprite, string name, int size, int border)
        {
            Assert.AreEqual(name, sprite.name);
            Assert.AreEqual(new Vector2(size, size), sprite.rect.size, name);
            Assert.AreEqual(new Vector4(border, border, border, border), sprite.border, name);
        }

        /// <summary>
        /// The drawing itself: ink line, bevel, shade and the cut corners, read back at a few places. Needs a graphics
        /// device (the textures are not readable from the CPU).
        /// </summary>
        [Test]
        public void ThePlatesOfTheHudKeepTheirDrawing()
        {
            Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "needs a graphics device");
            var plate = Pixels(UiKit.Plate);
            Near(plate, 128, 64, 64, 235, 255, "plate: body");
            Near(plate, 128, 64, 2, 58, 255, "plate: ink line");
            Near(plate, 128, 64, 8, 255, 255, "plate: bevel");
            Near(plate, 128, 20, 20, 228, 255, "plate: body near the corner");
            Alpha(plate, 128, 5, 122, 0, "plate: big cut top left");
            Alpha(plate, 128, 122, 5, 0, "plate: big cut bottom right");
            Alpha(plate, 128, 1, 1, 0, "plate: small corner bottom left");
            Alpha(plate, 128, 14, 14, 255, "plate: inside the small corner");

            var chip = Pixels(UiKit.Chip);
            Near(chip, 64, 32, 32, 255, 255, "chip: body");
            Alpha(chip, 64, 2, 2, 0, "chip: corner");
            Alpha(chip, 64, 2, 61, 0, "chip: corner");

            var frame = Pixels(UiKit.Frame);
            Alpha(frame, 128, 64, 64, 0, "frame: hollow");
            Near(frame, 128, 64, 2, 255, 255, "frame: line");

            var ring = Pixels(UiKit.Ring);
            Alpha(ring, 96, 48, 48, 0, "ring: centre");
            Near(ring, 96, 88, 48, 255, 255, "ring: line");
            Alpha(ring, 96, 95, 48, 0, "ring: outside");
        }

        private static Color32[] Pixels(Sprite sprite)
        {
            var source = sprite.texture;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                copy.Apply();
                var pixels = copy.GetPixels32();
                Object.DestroyImmediate(copy);
                return pixels;
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void Near(Color32[] pixels, int size, int x, int y, int shade, int alpha, string what)
        {
            var pixel = pixels[y * size + x];
            Assert.AreEqual(alpha, pixel.a, 3, what + ": alpha");
            Assert.AreEqual(shade, pixel.r, 3, what + ": shade");
            Assert.AreEqual(pixel.r, pixel.g, 1, what + ": grey");
            Assert.AreEqual(pixel.r, pixel.b, 1, what + ": grey");
        }

        private static void Alpha(Color32[] pixels, int size, int x, int y, int alpha, string what) =>
            Assert.AreEqual(alpha, pixels[y * size + x].a, 3, what + ": alpha");
    }
}
