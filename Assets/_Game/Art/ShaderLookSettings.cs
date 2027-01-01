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
        Colours = 4,
        Ink = 5,
        Material = 6,
        Terrain = 7,
        Station = 8
    }

    public enum LookKind
    {
        Toggle,
        Number,
        Colour
    }

    /// <summary>
    /// Every value of the stylised look in one plain object (no Unity objects, JSON-serialisable): terrain contours,
    /// dot raster, shadows, light, colour grade, ink lines on the industrial equipment, its worn metal, the surface
    /// structure of the ground and the paint and rooms of the station. The field
    /// initialisers are "Variante B", the factory look (ENTSCHEIDUNGEN #272–#280). The
    /// project default lives in <see cref="ShaderLookConfig"/>, the values a player tries out in a runtime copy
    /// (<see cref="ShaderLook"/>), the applied ones and own presets in <see cref="ShaderLookStore"/>.
    /// Lengths in pixels are meant at 1080 lines and scale with the resolution. Colours are sRGB.
    /// </summary>
    [Serializable]
    public sealed class ShaderLookSettings
    {
        // Terrain contours (only the diggable terrain ever gets them).
        public bool contours = true;
        public Color contourColor = new Color(.13f, .07f, .20f, 1);
        public float contourOpacity = .85f;
        public float contourWidth = 1.9f;
        /// <summary>Depth step that counts as an edge, in percent of the distance to the surface.</summary>
        public float contourSensitivity = 3.8f;
        /// <summary>Smallest depth step in metres that still draws a line (close to the eye).</summary>
        public float contourMinStep = .53f;
        /// <summary>Angle in degrees between two ground facets from which their fold gets a line (90 = folds off).</summary>
        public float contourCrease = 50;
        public float contourFadeStart = 70;
        public float contourFadeEnd = 220;

        // Dot raster in shadows.
        public bool dots = true;
        /// <summary>Pitch of the coarse raster; with full density the finest raster has half of it.</summary>
        public float dotSpacing = 13;
        public float dotDiameter = 5.9f;
        public float dotAngle = 45;
        public float dotSoftness = .7f;
        public Color dotColor = new Color(.36f, .26f, .48f, 1);
        public float dotOpacity = .53f;
        public float dotThreshold = .66f;
        public float dotCast = .47f;
        public float dotForm = 1;
        /// <summary>0 = one raster with growing dots, 1 = darker shadow also brings more dots (three nested rasters).</summary>
        public float dotDensity = 1;
        /// <summary>Share of the contact shadows (ambient occlusion) in the darkness that drives the dots.</summary>
        public float dotContact = .55f;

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

        // Ink lines on the industrial equipment (buildings, elevator, machines, vehicles, robots, tools).
        public bool ink = true;
        public Color inkColor = new Color(.10f, .07f, .13f, 1);
        public float inkOpacity = .9f;
        public float inkWidth = 1.6f;
        /// <summary>Angle between two faces in degrees from which their shared edge gets a line.</summary>
        public float inkCrease = 38;
        /// <summary>Depth step between two parts that draws a line, in percent of the distance.</summary>
        public float inkSensitivity = 3;
        public float inkFadeStart = 140;
        public float inkFadeEnd = 520;

        // Worn metal of the industrial equipment.
        public float wear = .75f;
        public float rust = .45f;
        public float scratches = .6f;
        public float roughness = .7f;
        public float relief = .5f;
        /// <summary>Size of one tile of the wear pattern in metres (a second tile of a quarter adds the fine detail).</summary>
        public float wearScale = 1.6f;
        public Color steelColor = new Color(.46f, .48f, .50f, 1);
        public Color ironColor = new Color(.22f, .22f, .23f, 1);
        public Color paintColor = new Color(.26f, .42f, .42f, 1);
        public Color warnColor = new Color(.70f, .55f, .27f, 1);
        public Color rustColor = new Color(.50f, .25f, .13f, 1);

        // Surface structure of the terrain (soil, rock, turf, sand): slight, and calm on huge areas.
        /// <summary>How much the grain varies the brightness of the ground (0 = flat colour as before).</summary>
        public float terrainTexture = .5f;
        /// <summary>How much the grain catches the light up close (a bump on the lighting only, the ground stays as it is).</summary>
        public float terrainRelief = .4f;
        /// <summary>Size of one tile of the fine pattern in metres (a second, coarser one is about six times as large).</summary>
        public float terrainScale = 4;

        // Orbital station: its white paint and the light of its rooms.
        /// <summary>Ink lines on the station; drawn with the values of the equipment lines (and off with them).</summary>
        public bool stationInk = true;
        /// <summary>Chipped edges, grime in corners, scuffs on the deck (0 = as from the works).</summary>
        public float stationWear = .25f;
        /// <summary>Soot on the deck round the stage of the upgrade room.</summary>
        public float stationSoot = .3f;
        /// <summary>Fine scratches in the paint of walls, linings and hull: 0 = none.</summary>
        public float stationScratch = .5f;
        /// <summary>Strength of the joints between wall panels and of the seams between hull plates: 0 = one smooth surface.</summary>
        public float stationPanels = .45f;
        /// <summary>Share of the dot raster on the station, inside and outside (1 = as on the ground).</summary>
        public float stationDots = .5f;
        /// <summary>Soft light in the rooms, from everywhere.</summary>
        public float stationFill = .45f;
        /// <summary>Light of the lamps in the rooms, with a direction.</summary>
        public float stationLamp = 1;
        /// <summary>Brightness of white paint outside in the sun (below the threshold of the bloom).</summary>
        public float stationHull = .6f;
        /// <summary>Largest share of the haze on the hull, so the station keeps its drawing seen from the ground.</summary>
        public float stationHaze = .45f;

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
            dotDiameter = Mathf.Min(dotDiameter, MaxDotDiameter(dotSpacing, dotDensity));
            contourFadeEnd = Mathf.Max(contourFadeEnd, contourFadeStart + MinFadeSpan);
            inkFadeEnd = Mathf.Max(inkFadeEnd, inkFadeStart + MinFadeSpan);
            return this;
        }

        /// <summary>
        /// Largest dot diameter: <see cref="MaxDotFill"/> of the finest pitch in use. With any density the three rasters
        /// together have half the coarse pitch, so the dots stay round and apart in the deepest shadow too.
        /// </summary>
        public static float MaxDotDiameter(float spacing, float density) =>
            Mathf.Floor(FinestPitch(spacing, density) * MaxDotFill * 10) / 10;

        /// <summary>Distance of neighbouring dots in the deepest shadow.</summary>
        public static float FinestPitch(float spacing, float density) => density > .001f ? spacing * .5f : spacing;

        private static readonly ShaderLookSettings Factory = new ShaderLookSettings();

        /// <summary>A fresh copy of the built-in factory look "Variante B".</summary>
        public static ShaderLookSettings VariantB() => new ShaderLookSettings();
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
            Id == "dotDiameter" ? Mathf.Min(Max, ShaderLookSettings.MaxDotDiameter(s.dotSpacing, s.dotDensity)) : Max;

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
            new LookParam("contourMinStep", LookGroup.Contours, .05f, 2, .01f, 2, "look.unit.m", s => s.contourMinStep, (s, v) => s.contourMinStep = v),
            new LookParam("contourCrease", LookGroup.Contours, 20, 90, 1, 0, "look.unit.deg", s => s.contourCrease, (s, v) => s.contourCrease = v),
            new LookParam("contourFadeStart", LookGroup.Contours, 2, 300, 1, 0, "look.unit.m", s => s.contourFadeStart, (s, v) => s.contourFadeStart = v),
            new LookParam("contourFadeEnd", LookGroup.Contours, 4, 400, 1, 0, "look.unit.m", s => s.contourFadeEnd, (s, v) => s.contourFadeEnd = v),

            new LookParam("dots", LookGroup.Dots, s => s.dots, (s, v) => s.dots = v),
            new LookParam("dotSpacing", LookGroup.Dots, 4, 32, .1f, 1, "look.unit.px", s => s.dotSpacing, (s, v) => s.dotSpacing = v),
            new LookParam("dotDensity", LookGroup.Dots, 0, 1, .01f, 2, "", s => s.dotDensity, (s, v) => s.dotDensity = v),
            new LookParam("dotDiameter", LookGroup.Dots, 1, 22, .1f, 1, "look.unit.px", s => s.dotDiameter, (s, v) => s.dotDiameter = v),
            new LookParam("dotAngle", LookGroup.Dots, 0, 90, 1, 0, "look.unit.deg", s => s.dotAngle, (s, v) => s.dotAngle = v),
            new LookParam("dotSoftness", LookGroup.Dots, .4f, 3, .1f, 1, "look.unit.px", s => s.dotSoftness, (s, v) => s.dotSoftness = v),
            new LookParam("dotColor", LookGroup.Dots, s => s.dotColor, (s, v) => s.dotColor = v),
            new LookParam("dotOpacity", LookGroup.Dots, 0, 1, .01f, 2, "", s => s.dotOpacity, (s, v) => s.dotOpacity = v),
            new LookParam("dotThreshold", LookGroup.Dots, 0, .9f, .01f, 2, "", s => s.dotThreshold, (s, v) => s.dotThreshold = v),
            new LookParam("dotCast", LookGroup.Dots, 0, 1, .01f, 2, "", s => s.dotCast, (s, v) => s.dotCast = v),
            new LookParam("dotForm", LookGroup.Dots, 0, 1, .01f, 2, "", s => s.dotForm, (s, v) => s.dotForm = v),
            new LookParam("dotContact", LookGroup.Dots, 0, 1, .01f, 2, "", s => s.dotContact, (s, v) => s.dotContact = v),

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
            new LookParam("bloom", LookGroup.Colours, 0, 2, .01f, 2, "", s => s.bloom, (s, v) => s.bloom = v),

            new LookParam("ink", LookGroup.Ink, s => s.ink, (s, v) => s.ink = v),
            new LookParam("inkColor", LookGroup.Ink, s => s.inkColor, (s, v) => s.inkColor = v),
            new LookParam("inkOpacity", LookGroup.Ink, 0, 1, .01f, 2, "", s => s.inkOpacity, (s, v) => s.inkOpacity = v),
            new LookParam("inkWidth", LookGroup.Ink, 1, 4, .1f, 1, "look.unit.px", s => s.inkWidth, (s, v) => s.inkWidth = v),
            new LookParam("inkCrease", LookGroup.Ink, 10, 90, 1, 0, "look.unit.deg", s => s.inkCrease, (s, v) => s.inkCrease = v),
            new LookParam("inkSensitivity", LookGroup.Ink, .5f, 30, .1f, 1, "look.unit.percent", s => s.inkSensitivity, (s, v) => s.inkSensitivity = v),
            new LookParam("inkFadeStart", LookGroup.Ink, 2, 800, 1, 0, "look.unit.m", s => s.inkFadeStart, (s, v) => s.inkFadeStart = v),
            new LookParam("inkFadeEnd", LookGroup.Ink, 4, 1200, 1, 0, "look.unit.m", s => s.inkFadeEnd, (s, v) => s.inkFadeEnd = v),

            new LookParam("wear", LookGroup.Material, 0, 1, .01f, 2, "", s => s.wear, (s, v) => s.wear = v),
            new LookParam("rust", LookGroup.Material, 0, 1, .01f, 2, "", s => s.rust, (s, v) => s.rust = v),
            new LookParam("scratches", LookGroup.Material, 0, 1, .01f, 2, "", s => s.scratches, (s, v) => s.scratches = v),
            new LookParam("roughness", LookGroup.Material, 0, 1, .01f, 2, "", s => s.roughness, (s, v) => s.roughness = v),
            new LookParam("relief", LookGroup.Material, 0, 1, .01f, 2, "", s => s.relief, (s, v) => s.relief = v),
            new LookParam("wearScale", LookGroup.Material, .3f, 6, .05f, 2, "look.unit.m", s => s.wearScale, (s, v) => s.wearScale = v),
            new LookParam("steelColor", LookGroup.Material, s => s.steelColor, (s, v) => s.steelColor = v),
            new LookParam("ironColor", LookGroup.Material, s => s.ironColor, (s, v) => s.ironColor = v),
            new LookParam("paintColor", LookGroup.Material, s => s.paintColor, (s, v) => s.paintColor = v),
            new LookParam("warnColor", LookGroup.Material, s => s.warnColor, (s, v) => s.warnColor = v),
            new LookParam("rustColor", LookGroup.Material, s => s.rustColor, (s, v) => s.rustColor = v),

            new LookParam("terrainTexture", LookGroup.Terrain, 0, 1, .01f, 2, "", s => s.terrainTexture, (s, v) => s.terrainTexture = v),
            new LookParam("terrainRelief", LookGroup.Terrain, 0, 1, .01f, 2, "", s => s.terrainRelief, (s, v) => s.terrainRelief = v),
            new LookParam("terrainScale", LookGroup.Terrain, 1, 12, .1f, 1, "look.unit.m", s => s.terrainScale, (s, v) => s.terrainScale = v),

            new LookParam("stationInk", LookGroup.Station, s => s.stationInk, (s, v) => s.stationInk = v),
            new LookParam("stationWear", LookGroup.Station, 0, 1, .01f, 2, "", s => s.stationWear, (s, v) => s.stationWear = v),
            new LookParam("stationSoot", LookGroup.Station, 0, 1, .01f, 2, "", s => s.stationSoot, (s, v) => s.stationSoot = v),
            new LookParam("stationScratch", LookGroup.Station, 0, 1, .01f, 2, "", s => s.stationScratch, (s, v) => s.stationScratch = v),
            new LookParam("stationPanels", LookGroup.Station, 0, 1, .01f, 2, "", s => s.stationPanels, (s, v) => s.stationPanels = v),
            new LookParam("stationDots", LookGroup.Station, 0, 1, .01f, 2, "", s => s.stationDots, (s, v) => s.stationDots = v),
            new LookParam("stationFill", LookGroup.Station, 0, 1.5f, .01f, 2, "", s => s.stationFill, (s, v) => s.stationFill = v),
            new LookParam("stationLamp", LookGroup.Station, 0, 2, .01f, 2, "", s => s.stationLamp, (s, v) => s.stationLamp = v),
            new LookParam("stationHull", LookGroup.Station, .3f, 1, .01f, 2, "", s => s.stationHull, (s, v) => s.stationHull = v),
            new LookParam("stationHaze", LookGroup.Station, 0, 1, .01f, 2, "", s => s.stationHaze, (s, v) => s.stationHaze = v)
        };

        public static LookParam Find(string id)
        {
            foreach (var p in All)
                if (p.Id == id) return p;
            return null;
        }

        public const int GroupCount = 9;

        /// <summary>Most values of one group (the panel's page height).</summary>
        public const int MaxGroupSize = 12;
    }
}
