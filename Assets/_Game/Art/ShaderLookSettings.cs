using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>Groups of the shader panel; each can be reset on its own.</summary>
    public enum LookGroup
    {
        Contours = 0,
        Dots = 1,
        Shadows = 2,
        Light = 3,
        Colours = 4
    }

    public enum LookKind
    {
        Toggle,
        Number,
        Colour
    }

    /// <summary>
    /// Every value of the stylised look in one plain object (no Unity objects, JSON-serialisable): terrain contours,
    /// dot raster, shadows, light and colour grade. The field initialisers are "Variante A", the factory look. The
    /// project default lives in <see cref="ShaderLookConfig"/>, the values a player tries out in a runtime copy
    /// (<see cref="ShaderLook"/>), the applied ones and own presets in <see cref="ShaderLookStore"/>.
    /// Lengths in pixels are meant at 1080 lines and scale with the resolution. Colours are sRGB.
    /// </summary>
    [Serializable]
    public sealed class ShaderLookSettings
    {
        // Terrain contours (only the diggable terrain ever gets them).
        public bool contours = true;
        public Color contourColor = new Color(.21f, .12f, .34f, 1);
        public float contourOpacity = .7f;
        public float contourWidth = 1.5f;
        /// <summary>Depth step that counts as an edge, in percent of the distance to the surface.</summary>
        public float contourSensitivity = 9;
        public float contourFadeStart = 40;
        public float contourFadeEnd = 110;

        // Dot raster in shadows.
        public bool dots = true;
        public float dotSpacing = 8.6f;
        public float dotDiameter = 5.4f;
        public float dotAngle = 45;
        public float dotSoftness = .8f;
        public Color dotColor = new Color(.50f, .40f, .68f, 1);
        public float dotOpacity = .55f;
        public float dotThreshold = .2f;
        public float dotCast = 1;
        public float dotForm = .5f;

        // Shadows.
        public Color shadowTint = new Color(.66f, .66f, .88f, 1);
        public float shadowIntensity = .82f;
        public float shadowSoftness = .34f;
        public float contactShadow = 1;

        // Light and volume.
        public float sunIntensity = 1.4f;
        public float ambient = 1;
        public float specular = 1;
        public float haze = 1;

        // Colours (post-processing).
        public float saturation = 14;
        public float contrast = 10;
        public float exposure = .1f;
        public float bloom = .55f;

        /// <summary>Largest dot diameter as a part of the dot pitch: above it neighbouring dots would merge.</summary>
        public const float MaxDotFill = .92f;
        /// <summary>Smallest distance between the start and the end of the contour fade, metres.</summary>
        public const float MinFadeSpan = 2;

        public ShaderLookSettings Clone() => (ShaderLookSettings)MemberwiseClone();

        public void CopyFrom(ShaderLookSettings other)
        {
            foreach (var p in LookParams.All) p.Copy(other, this);
        }

        /// <summary>Copies one group from another set (reset of a group).</summary>
        public void CopyGroup(ShaderLookSettings other, LookGroup group)
        {
            foreach (var p in LookParams.All)
                if (p.Group == group) p.Copy(other, this);
        }

        public bool SameAs(ShaderLookSettings other)
        {
            if (other == null) return false;
            foreach (var p in LookParams.All)
                if (!p.Same(this, other)) return false;
            return true;
        }

        /// <summary>
        /// Brings every value into its range (NaN, infinity and missing colours fall back to the given defaults) and keeps
        /// the dots round and apart: the diameter never exceeds <see cref="MaxDotFill"/> of the pitch. Returns this.
        /// </summary>
        public ShaderLookSettings Sanitize(ShaderLookSettings fallback = null)
        {
            fallback ??= Factory;
            foreach (var p in LookParams.All) p.Sanitize(this, fallback);
            dotDiameter = Mathf.Min(dotDiameter, MaxDotDiameter(dotSpacing));
            contourFadeEnd = Mathf.Max(contourFadeEnd, contourFadeStart + MinFadeSpan);
            return this;
        }

        public static float MaxDotDiameter(float spacing) => Mathf.Floor(spacing * MaxDotFill * 10) / 10;

        private static readonly ShaderLookSettings Factory = new ShaderLookSettings();

        /// <summary>A fresh copy of the built-in factory look "Variante A".</summary>
        public static ShaderLookSettings VariantA() => new ShaderLookSettings();
    }

    /// <summary>One adjustable value: where it belongs, its range and how to read and write it.</summary>
    public sealed class LookParam
    {
        public readonly string Id;
        public readonly LookGroup Group;
        public readonly LookKind Kind;
        public readonly float Min, Max, Step;
        public readonly int Decimals;
        /// <summary>Localization key of the unit ("" = none).</summary>
        public readonly string Unit;
        private readonly Func<ShaderLookSettings, float> getNumber;
        private readonly Action<ShaderLookSettings, float> setNumber;
        private readonly Func<ShaderLookSettings, Color> getColour;
        private readonly Action<ShaderLookSettings, Color> setColour;

        public string NameKey => "look." + Id;
        public string HelpKey => "look." + Id + ".help";

        public LookParam(string id, LookGroup group, Func<ShaderLookSettings, bool> get, Action<ShaderLookSettings, bool> set)
        {
            Id = id; Group = group; Kind = LookKind.Toggle; Min = 0; Max = 1; Step = 1; Unit = string.Empty;
            getNumber = s => get(s) ? 1 : 0;
            setNumber = (s, v) => set(s, v >= .5f);
        }

        public LookParam(string id, LookGroup group, float min, float max, float step, int decimals, string unit,
            Func<ShaderLookSettings, float> get, Action<ShaderLookSettings, float> set)
        {
            Id = id; Group = group; Kind = LookKind.Number; Min = min; Max = max; Step = step; Decimals = decimals; Unit = unit;
            getNumber = get; setNumber = set;
        }

        public LookParam(string id, LookGroup group, Func<ShaderLookSettings, Color> get, Action<ShaderLookSettings, Color> set)
        {
            Id = id; Group = group; Kind = LookKind.Colour; Unit = string.Empty;
            getColour = get; setColour = set;
        }

        public float Number(ShaderLookSettings s) => getNumber(s);
        public Color Colour(ShaderLookSettings s) => getColour(s);
        public bool On(ShaderLookSettings s) => getNumber(s) >= .5f;

        /// <summary>Largest value allowed right now (the dot diameter depends on the pitch).</summary>
        public float Limit(ShaderLookSettings s) =>
            Id == "dotDiameter" ? Mathf.Min(Max, ShaderLookSettings.MaxDotDiameter(s.dotSpacing)) : Max;

        /// <summary>Writes a number, clamped to the range and rounded to the step.</summary>
        public void Set(ShaderLookSettings s, float value)
        {
            if (Kind == LookKind.Colour) return;
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            if (Kind == LookKind.Number)
            {
                float factor = Mathf.Pow(10, Decimals);
                value = Mathf.Round(Mathf.Clamp(value, Min, Limit(s)) * factor) / factor;
            }
            setNumber(s, value);
        }

        public void Set(ShaderLookSettings s, Color value)
        {
            if (Kind != LookKind.Colour) return;
            setColour(s, new Color(Mathf.Clamp01(value.r), Mathf.Clamp01(value.g), Mathf.Clamp01(value.b), 1));
        }

        public void Copy(ShaderLookSettings from, ShaderLookSettings to)
        {
            if (Kind == LookKind.Colour) setColour(to, getColour(from));
            else setNumber(to, getNumber(from));
        }

        public bool Same(ShaderLookSettings a, ShaderLookSettings b) => Kind == LookKind.Colour
            ? (Vector4)getColour(a) == (Vector4)getColour(b)
            : Mathf.Approximately(getNumber(a), getNumber(b));

        public void Sanitize(ShaderLookSettings s, ShaderLookSettings fallback)
        {
            if (Kind == LookKind.Colour)
            {
                Color c = getColour(s);
                bool broken = float.IsNaN(c.r + c.g + c.b) || float.IsInfinity(c.r + c.g + c.b);
                Set(s, broken ? getColour(fallback) : c);
                return;
            }
            float v = getNumber(s);
            if (float.IsNaN(v) || float.IsInfinity(v)) v = getNumber(fallback);
            if (Kind == LookKind.Number) v = Mathf.Clamp(v, Min, Max);
            setNumber(s, v);
        }
    }

    /// <summary>The table of all values: the panel, the reset, the store and the tests read the same list.</summary>
    public static class LookParams
    {
        public static readonly IReadOnlyList<LookParam> All = new[]
        {
            new LookParam("contours", LookGroup.Contours, s => s.contours, (s, v) => s.contours = v),
            new LookParam("contourColor", LookGroup.Contours, s => s.contourColor, (s, v) => s.contourColor = v),
            new LookParam("contourOpacity", LookGroup.Contours, 0, 1, .01f, 2, "", s => s.contourOpacity, (s, v) => s.contourOpacity = v),
            new LookParam("contourWidth", LookGroup.Contours, 1, 4, .1f, 1, "look.unit.px", s => s.contourWidth, (s, v) => s.contourWidth = v),
            new LookParam("contourSensitivity", LookGroup.Contours, .5f, 30, .1f, 1, "look.unit.percent", s => s.contourSensitivity, (s, v) => s.contourSensitivity = v),
            new LookParam("contourFadeStart", LookGroup.Contours, 2, 300, 1, 0, "look.unit.m", s => s.contourFadeStart, (s, v) => s.contourFadeStart = v),
            new LookParam("contourFadeEnd", LookGroup.Contours, 4, 400, 1, 0, "look.unit.m", s => s.contourFadeEnd, (s, v) => s.contourFadeEnd = v),

            new LookParam("dots", LookGroup.Dots, s => s.dots, (s, v) => s.dots = v),
            new LookParam("dotSpacing", LookGroup.Dots, 4, 24, .1f, 1, "look.unit.px", s => s.dotSpacing, (s, v) => s.dotSpacing = v),
            new LookParam("dotDiameter", LookGroup.Dots, 1, 22, .1f, 1, "look.unit.px", s => s.dotDiameter, (s, v) => s.dotDiameter = v),
            new LookParam("dotAngle", LookGroup.Dots, 0, 90, 1, 0, "look.unit.deg", s => s.dotAngle, (s, v) => s.dotAngle = v),
            new LookParam("dotSoftness", LookGroup.Dots, .4f, 3, .1f, 1, "look.unit.px", s => s.dotSoftness, (s, v) => s.dotSoftness = v),
            new LookParam("dotColor", LookGroup.Dots, s => s.dotColor, (s, v) => s.dotColor = v),
            new LookParam("dotOpacity", LookGroup.Dots, 0, 1, .01f, 2, "", s => s.dotOpacity, (s, v) => s.dotOpacity = v),
            new LookParam("dotThreshold", LookGroup.Dots, 0, .9f, .01f, 2, "", s => s.dotThreshold, (s, v) => s.dotThreshold = v),
            new LookParam("dotCast", LookGroup.Dots, 0, 1, .01f, 2, "", s => s.dotCast, (s, v) => s.dotCast = v),
            new LookParam("dotForm", LookGroup.Dots, 0, 1, .01f, 2, "", s => s.dotForm, (s, v) => s.dotForm = v),

            new LookParam("shadowTint", LookGroup.Shadows, s => s.shadowTint, (s, v) => s.shadowTint = v),
            new LookParam("shadowIntensity", LookGroup.Shadows, 0, 1, .01f, 2, "", s => s.shadowIntensity, (s, v) => s.shadowIntensity = v),
            new LookParam("shadowSoftness", LookGroup.Shadows, .02f, 1, .01f, 2, "", s => s.shadowSoftness, (s, v) => s.shadowSoftness = v),
            new LookParam("contactShadow", LookGroup.Shadows, 0, 2, .01f, 2, "", s => s.contactShadow, (s, v) => s.contactShadow = v),

            new LookParam("sunIntensity", LookGroup.Light, .4f, 2.5f, .01f, 2, "", s => s.sunIntensity, (s, v) => s.sunIntensity = v),
            new LookParam("ambient", LookGroup.Light, 0, 2.5f, .01f, 2, "", s => s.ambient, (s, v) => s.ambient = v),
            new LookParam("specular", LookGroup.Light, 0, 2, .01f, 2, "", s => s.specular, (s, v) => s.specular = v),
            new LookParam("haze", LookGroup.Light, 0, 3, .01f, 2, "", s => s.haze, (s, v) => s.haze = v),

            new LookParam("saturation", LookGroup.Colours, -60, 60, 1, 0, "", s => s.saturation, (s, v) => s.saturation = v),
            new LookParam("contrast", LookGroup.Colours, -40, 40, 1, 0, "", s => s.contrast, (s, v) => s.contrast = v),
            new LookParam("exposure", LookGroup.Colours, -1.5f, 1.5f, .01f, 2, "look.unit.ev", s => s.exposure, (s, v) => s.exposure = v),
            new LookParam("bloom", LookGroup.Colours, 0, 2, .01f, 2, "", s => s.bloom, (s, v) => s.bloom = v)
        };

        public static LookParam Find(string id)
        {
            foreach (var p in All)
                if (p.Id == id) return p;
            return null;
        }

        public const int GroupCount = 5;
    }
}
