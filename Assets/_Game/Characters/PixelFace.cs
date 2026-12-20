using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// The pixel face on a miner's visor: <see cref="Width"/> × <see cref="Height"/> pixels, each off or one colour.
    /// Pure data (EditMode-testable); <see cref="CharacterRig"/> turns it into a point-filtered texture and the network and
    /// the profile carry it as <see cref="Encode"/> text: a palette of at most <see cref="MaxColors"/> colours plus one hex
    /// digit per pixel (0 = off). Row 0 is the top row, column 0 the viewer's left.
    /// </summary>
    public sealed class PixelFace : IEquatable<PixelFace>
    {
        /// <summary>Resolution of every face (one place to change it; textures, editor and codec follow).</summary>
        public const int Width = 16, Height = 10;
        public const int PixelCount = Width * Height;
        /// <summary>Distinct colours a face may use (one hex digit per pixel, 0 = off).</summary>
        public const int MaxColors = 15;
        /// <summary>Format tag of <see cref="Encode"/>.</summary>
        public const string Format = "F1";
        /// <summary>Longest text <see cref="TryDecode"/> accepts (palette + pixels + separators, with room to spare).</summary>
        public const int MaxEncodedLength = 512;

        private readonly Color32[] pixels = new Color32[PixelCount];

        /// <summary>Counts every change (renderers update their texture only when it moved).</summary>
        public int Revision { get; private set; }

        public PixelFace() { }

        public PixelFace(PixelFace source) => CopyFrom(source);

        public static bool InRange(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        /// <summary>The pixel at (x, y); alpha 0 = off.</summary>
        public Color32 this[int x, int y] => InRange(x, y) ? pixels[y * Width + x] : default;

        public bool IsOn(int x, int y) => this[x, y].a > 0;

        /// <summary>Sets a pixel (alpha forced to 255); false when nothing changed or the colour would exceed the palette.</summary>
        public bool Set(int x, int y, Color32 color)
        {
            if (!InRange(x, y)) return false;
            color.a = 255;
            ref var cell = ref pixels[y * Width + x];
            if (cell.a > 0 && Same(cell, color)) return false;
            if (!CanUse(color)) return false;
            cell = color;
            Revision++;
            return true;
        }

        /// <summary>Turns a pixel off; false when it was off.</summary>
        public bool Erase(int x, int y)
        {
            if (!InRange(x, y)) return false;
            ref var cell = ref pixels[y * Width + x];
            if (cell.a == 0) return false;
            cell = default;
            Revision++;
            return true;
        }

        public void Clear()
        {
            bool any = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a == 0) continue;
                pixels[i] = default;
                any = true;
            }
            if (any) Revision++;
        }

        public void CopyFrom(PixelFace source)
        {
            if (source == null || source == this) return;
            Array.Copy(source.pixels, pixels, PixelCount);
            Revision++;
        }

        public PixelFace Clone() => new PixelFace(this);

        /// <summary>Mirrors the face left ↔ right.</summary>
        public void MirrorHorizontal()
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width / 2; x++)
                {
                    int a = y * Width + x, b = y * Width + (Width - 1 - x);
                    (pixels[a], pixels[b]) = (pixels[b], pixels[a]);
                }
            Revision++;
        }

        /// <summary>Moves the lit pixels so their bounding box sits in the middle (ties round to the left / top).</summary>
        public bool Center()
        {
            if (!Bounds(out int x0, out int y0, out int x1, out int y1)) return false;
            int dx = (Width - (x1 - x0 + 1)) / 2 - x0;
            int dy = (Height - (y1 - y0 + 1)) / 2 - y0;
            return Shift(dx, dy);
        }

        /// <summary>Moves every pixel; pixels pushed out are lost. False for a zero move.</summary>
        public bool Shift(int dx, int dy)
        {
            if (dx == 0 && dy == 0) return false;
            var copy = (Color32[])pixels.Clone();
            Array.Clear(pixels, 0, pixels.Length);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    var c = copy[y * Width + x];
                    if (c.a == 0) continue;
                    int nx = x + dx, ny = y + dy;
                    if (InRange(nx, ny)) pixels[ny * Width + nx] = c;
                }
            Revision++;
            return true;
        }

        /// <summary>Bounding box of the lit pixels; false for an empty face.</summary>
        public bool Bounds(out int x0, out int y0, out int x1, out int y1)
        {
            x0 = y0 = int.MaxValue;
            x1 = y1 = -1;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    if (pixels[y * Width + x].a == 0) continue;
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                    y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                }
            return x1 >= 0;
        }

        public bool IsEmpty => !Bounds(out _, out _, out _, out _);

        /// <summary>Distinct colours in use.</summary>
        public int ColorCount
        {
            get
            {
                int count = 0;
                Span<int> seen = stackalloc int[MaxColors + 1];
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a == 0) continue;
                    int key = Key(pixels[i]);
                    bool known = false;
                    for (int k = 0; k < count; k++)
                        if (seen[k] == key) { known = true; break; }
                    if (known) continue;
                    if (count == seen.Length) return count;
                    seen[count++] = key;
                }
                return count;
            }
        }

        /// <summary>A colour may be painted: it is used already or the palette has room.</summary>
        public bool CanUse(Color32 color)
        {
            int key = Key(color);
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a > 0 && Key(pixels[i]) == key) return true;
            return ColorCount < MaxColors;
        }

        /// <summary>Writes the face into a texture buffer (Width × Height, row 0 = bottom as Unity textures are).</summary>
        public void WriteTexture(Color32[] buffer)
        {
            if (buffer == null || buffer.Length < PixelCount) throw new ArgumentException("buffer too small");
            for (int y = 0; y < Height; y++)
                Array.Copy(pixels, y * Width, buffer, (Height - 1 - y) * Width, Width);
        }

        /// <summary>Compact text: "F1.16.10.RRGGBB-RRGGBB….&lt;one hex digit per pixel&gt;".</summary>
        public string Encode()
        {
            var palette = new List<int>(MaxColors);
            var digits = new char[PixelCount];
            for (int i = 0; i < PixelCount; i++)
            {
                var c = pixels[i];
                if (c.a == 0) { digits[i] = '0'; continue; }
                int key = Key(c);
                int index = palette.IndexOf(key);
                if (index < 0)
                {
                    palette.Add(key);
                    index = palette.Count - 1;
                }
                digits[i] = Hex(index + 1);
            }
            var text = new StringBuilder(PixelCount + palette.Count * 7 + 16);
            text.Append(Format).Append('.').Append(Width).Append('.').Append(Height).Append('.');
            for (int i = 0; i < palette.Count; i++)
            {
                if (i > 0) text.Append('-');
                text.Append(palette[i].ToString("X6"));
            }
            text.Append('.').Append(digits);
            return text.ToString();
        }

        /// <summary>
        /// Reads <see cref="Encode"/> text and checks everything (format, size, palette length and colours, digits). Any
        /// mistake returns false and leaves <paramref name="face"/> null: callers fall back to a default face.
        /// </summary>
        public static bool TryDecode(string text, out PixelFace face)
        {
            face = null;
            if (string.IsNullOrEmpty(text) || text.Length > MaxEncodedLength) return false;
            var parts = text.Split('.');
            if (parts.Length != 5 || parts[0] != Format) return false;
            if (!int.TryParse(parts[1], out int w) || !int.TryParse(parts[2], out int h) || w != Width || h != Height) return false;
            var palette = new List<Color32>(MaxColors);
            if (parts[3].Length > 0)
            {
                var entries = parts[3].Split('-');
                if (entries.Length > MaxColors) return false;
                foreach (var entry in entries)
                {
                    if (entry.Length != 6 || !int.TryParse(entry, System.Globalization.NumberStyles.HexNumber, null, out int rgb)) return false;
                    palette.Add(new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
                }
            }
            if (parts[4].Length != PixelCount) return false;
            var result = new PixelFace();
            for (int i = 0; i < PixelCount; i++)
            {
                int digit = FromHex(parts[4][i]);
                if (digit < 0 || digit > palette.Count) return false;
                if (digit > 0) result.pixels[i] = palette[digit - 1];
            }
            face = result;
            return true;
        }

        /// <summary>Builds a face from text rows (top first): '.' off, other characters looked up in <paramref name="colors"/>.</summary>
        public static PixelFace FromRows(string[] rows, IReadOnlyDictionary<char, Color32> colors)
        {
            var face = new PixelFace();
            for (int y = 0; y < Height && y < rows.Length; y++)
                for (int x = 0; x < Width && x < rows[y].Length; x++)
                {
                    char c = rows[y][x];
                    if (c != '.' && c != ' ' && colors.TryGetValue(c, out var color)) face.Set(x, y, color);
                }
            return face;
        }

        public bool Equals(PixelFace other)
        {
            if (other == null) return false;
            for (int i = 0; i < PixelCount; i++)
            {
                var a = pixels[i];
                var b = other.pixels[i];
                if (a.a == 0 && b.a == 0) continue;
                if (a.a == 0 || b.a == 0 || !Same(a, b)) return false;
            }
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as PixelFace);

        public override int GetHashCode() => Encode().GetHashCode();

        public static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        private static int Key(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;

        private static char Hex(int v) => (char)(v < 10 ? '0' + v : 'A' + v - 10);

        private static int FromHex(char c) =>
            c >= '0' && c <= '9' ? c - '0' : c >= 'A' && c <= 'F' ? c - 'A' + 10 : c >= 'a' && c <= 'f' ? c - 'a' + 10 : -1;
    }
}
