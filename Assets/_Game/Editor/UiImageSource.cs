using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Editor
{
    /// <summary>Reads the untouched originals outside Assets. Only the small RGBA sprites enter the player.</summary>
    internal static class UiImageSource
    {
        internal const string Root = "Docs/Art/Quellen/UI";

        /// <summary>
        /// Fits the visible bounds proportionally unless each axis has fixed mount points. Integrates pixel areas with
        /// premultiplied alpha, so transparent RGB cannot bleed into a bright or dark edge.
        /// </summary>
        internal static Color32[] Read(string path, int width, int height, float fill, bool stencil = false, bool fitAxes = false)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!image.LoadImage(File.ReadAllBytes(path))) throw new InvalidDataException(path);
                int w = image.width, h = image.height;
                var source = image.GetPixels32();
                // Flat white stencils encode a binary shape. Sample its coverage at target resolution,
                // excluding faint halos and any dark pixels painted into the cutouts.
                if (stencil)
                    for (int i = 0; i < source.Length; i++)
                    {
                        Color32 p = source[i];
                        source[i].a = p.a >= 128 && p.r + p.g + p.b >= 384 ? (byte)255 : (byte)0;
                    }
                int left = w, right = -1, bottom = h, top = -1;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (source[y * w + x].a < 32) continue;
                    left = Math.Min(x, left);
                    right = Math.Max(x, right);
                    bottom = Math.Min(y, bottom);
                    top = Math.Max(y, top);
                }
                if (right < left || top < bottom) throw new InvalidDataException("Empty image: " + path);
                float dx = (right + 1 - left) / (float)width, dyStep = (top + 1 - bottom) / (float)height;
                if (!fitAxes) dx = dyStep = Mathf.Max(dx, dyStep);
                dx /= fill;
                dyStep /= fill;
                float originX = (right + 1 + left - width * dx) * .5f;
                float originY = (top + 1 + bottom - height * dyStep) * .5f;
                var result = new Color32[width * height];
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float x0 = originX + x * dx, y0 = originY + y * dyStep;
                    float x1 = x0 + dx, y1 = y0 + dyStep;
                    float alpha = 0, red = 0, green = 0, blue = 0;
                    for (int sy = Math.Max(0, Mathf.FloorToInt(y0)); sy < y1 && sy < h; sy++)
                    {
                        float dy = Mathf.Min(sy + 1, y1) - Mathf.Max(sy, y0);
                        for (int sx = Math.Max(0, Mathf.FloorToInt(x0)); sx < x1 && sx < w; sx++)
                        {
                            var pixel = source[sy * w + sx];
                            float weight = pixel.a * dy * (Mathf.Min(sx + 1, x1) - Mathf.Max(sx, x0));
                            alpha += weight;
                            red += pixel.r * weight;
                            green += pixel.g * weight;
                            blue += pixel.b * weight;
                        }
                    }
                    if (alpha < dx * dyStep * 2) continue;
                    result[y * width + x] = new Color32(Byte(red / alpha), Byte(green / alpha), Byte(blue / alpha), Byte(alpha / (dx * dyStep)));
                }
                return result;
            }
            finally { Object.DestroyImmediate(image); }
        }

        private static byte Byte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);

        internal static void Write(string path, Color32[] pixels, int width, int height)
        {
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                image.SetPixels32(pixels);
                image.Apply();
                byte[] png = image.EncodeToPNG();
                if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(png)) return;
                File.WriteAllBytes(path, png);
            }
            finally { Object.DestroyImmediate(image); }
        }
    }
}
