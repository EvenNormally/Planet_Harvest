// Planet Harvest · forward pass of the field finish, shared by "Planet Harvest/Field Finish" (every Blender model and
// prop), "Planet Harvest/Field Finish Worn" (industrial equipment, compiled with PH_WORN) and "Planet Harvest/Field
// Finish Station" (the orbital station, compiled with PH_STATION_FINISH).
//   vertex colour rgb  base colour (sRGB, from the Blender palette)
//   vertex colour a    baked ambient occlusion (1 = open)
//   uv1.x              material class + 1 (0 = legacy model without classes)
//   uv1.y              edge / curvature mask (0..1)
// Classes (0-based as below): 0 matte stone, 1 layered rock, 2 painted metal, 3 joint/rubber, 4 bare metal,
// 5 glass (opaque fallback), 6 crystal, 7 wood, 8 foliage, 9 wet stone, 10 alien shell, 11 worn satin paint,
// 12 anti-slip walking surface (uv1.y = walkway wear). Surfaces of the station: 13 panel, 14 floor, 15 fabric, 16 solar
// cells, 17 foil, 18 screen, 19 hazard stripes, 20-22 more screens, 23 leaves of the station doors; in the other finishes they look like 2 (foil: like 4).
// Station (PH_STATION_FINISH; keyword _PH_ROOM inside, _PH_STATION outside): joints, treads, weave, stripes and data rows
// from the texture array of Art/StationTextures, projected in object space in metres (StationSurface), and light wear:
// chips on edges, grime in corners, soot round the stage (StationWear). White stays white, there is no rust.
// Worn (ENTSCHEIDUNGEN #275–#277): the vertex colour of metal and paint classes is looked up in the palette table of
// Art/IndustrialPalette (target colour + paint left), then worn down per pixel from the triplanar wear texture
// (Art/WearTextures): paint chips at edges and blotches, bare steel shows scratches and polish, dirt and rust sit in
// corners, pits and streaks along the model's own up axis, and the surface changes between rough and smooth.
// Without a pushed look (_PH_Wear.x = 0: editor previews, icon bakes) the worn shader draws like the plain one.
// Include after the UnityPerMaterial CBUFFER (_Tint, _Glow; the worn shader also _WearTile: tiles per pattern tile,
// higher for the small hand tools, and _WorksPaint: 1 keeps the works colours whatever building palette is chosen).
// Lighting from PlanetToon.hlsl.
#ifndef PLANET_HARVEST_FIELD_FINISH_INCLUDED
#define PLANET_HARVEST_FIELD_FINISH_INCLUDED

#if defined(PH_STATION_FINISH) && defined(_PH_STATION)
#define PH_NO_ROOM           // the outside of the station lies in the sun
#endif
#include "Assets/_Game/Art/Shaders/PlanetToon.hlsl"

#if defined(PH_WORN) || defined(PH_STATION_FINISH)
TEXTURE2D(_PH_WearDetail); SAMPLER(sampler_PH_WearDetail);
#endif
#if defined(PH_WORN)
TEXTURE3D(_PH_PaletteLut); SAMPLER(sampler_PH_PaletteLut);      // works colours (hand tools: _WorksPaint)
TEXTURE3D(_PH_BuildingLut); SAMPLER(sampler_PH_BuildingLut);    // the player's palette (Art/BuildingPalette), all other equipment
float4 _PH_Wear;        // x = 1 when set, y = wear, z = rust, w = scratches
float4 _PH_WearMore;    // x = rough/smooth variation, y = relief, z = 1 / tile size in metres
half4 _PH_WearSteel;    // linear colour of bare steel under paint
half4 _PH_WearRust;     // linear rust colour
half4 _PH_BuildingRust; // the same for the player's palette
#endif

struct FieldInput
{
    float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv1 : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct FieldOutput
{
    float4 pos : SV_POSITION;
    half4 color : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    half fog : TEXCOORD3;
    float3 positionOS : TEXCOORD4;
    half2 surface : TEXCOORD5;   // class, edge
    half3 normalOS : TEXCOORD6;
#if defined(PH_WORN)
    half2 wear : TEXCOORD7;      // x = paint left (0 bare metal), y = 1 when the colour went through the palette
    float3 objectSize : TEXCOORD8;   // scale of the object, so the dot raster sits in object space in metres
#else
    float3 objectSize : TEXCOORD7;
#endif
};

int FieldClass(float x) { return (int)round(x) - 1; }

FieldOutput FieldVert(FieldInput v)
{
    UNITY_SETUP_INSTANCE_ID(v);
    FieldOutput o;
    o.positionWS = TransformObjectToWorld(v.p.xyz);
    o.pos = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.n);
    // Blender vertex colours are authored in sRGB; the project renders in linear space.
    o.color = half4(SRGBToLinear(v.c.rgb) * _Tint.rgb, v.c.a);
    o.fog = ComputeFogFactor(o.pos.z);
    o.positionOS = v.p.xyz;
    o.surface = half2(v.uv1.x, v.uv1.y);
    o.normalOS = v.n;
    o.objectSize = PlanetObjectSize();
#if defined(PH_WORN)
    o.wear = half2(0, 0);
    int cls = FieldClass(v.uv1.x);
    // Metal and paint classes (and models without classes) take the palette; glass, crystal, rubber, wood keep theirs.
    if (_PH_Wear.x > 0.5 && (cls < 0 || cls == 2 || cls == 4 || cls == 11 || cls == 12))
    {
        float3 uvw = saturate(v.c.rgb) * (31.0 / 32.0) + 0.5 / 32.0;
        half4 mapped;
        if (_WorksPaint > 0.5) mapped = SAMPLE_TEXTURE3D_LOD(_PH_PaletteLut, sampler_PH_PaletteLut, uvw, 0);
        else mapped = SAMPLE_TEXTURE3D_LOD(_PH_BuildingLut, sampler_PH_BuildingLut, uvw, 0);
        o.color.rgb = mapped.rgb * _Tint.rgb;
        o.wear = half2(mapped.a, 1);
    }
#endif
    return o;
}

float FieldHash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
float FieldNoise(float3 p)
{
    float3 i = floor(p); float3 f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(lerp(FieldHash(i), FieldHash(i + float3(1,0,0)), f.x), lerp(FieldHash(i + float3(0,1,0)), FieldHash(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(FieldHash(i + float3(0,0,1)), FieldHash(i + float3(1,0,1)), f.x), lerp(FieldHash(i + float3(0,1,1)), FieldHash(i + float3(1,1,1)), f.x), f.y), f.z);
}

#if defined(PH_WORN)
// Triplanar sample of the wear texture in object space (blend weights sharpened so flat faces read one plane).
half4 WearSample(float3 p, half3 weights)
{
    return SAMPLE_TEXTURE2D(_PH_WearDetail, sampler_PH_WearDetail, p.yz) * weights.x
         + SAMPLE_TEXTURE2D(_PH_WearDetail, sampler_PH_WearDetail, p.xz) * weights.y
         + SAMPLE_TEXTURE2D(_PH_WearDetail, sampler_PH_WearDetail, p.xy) * weights.z;
}

// Bump from a height value through screen-space derivatives (Mikkelsen): no tangents, no extra samples.
half3 WearBump(half3 normalWS, float3 positionWS, float height, float amount)
{
    return PlanetBump(normalWS, positionWS, height, amount);
}
#endif

#if defined(PH_STATION_FINISH)
TEXTURE2D_ARRAY(_StationTex); SAMPLER(sampler_StationTex);
float _PH_StationDetail;     // 1 = on, 0 = plain colours (StationTextures.Detail)
float4 _PH_StationLook;      // x = wear, y = soot, z = brightness of white paint outside, w = largest share of the haze
float4 _PH_StationMore;      // x = share of the dot raster outside, y = fine scratches in the paint, z = strength of panel joints and hull seams

bool StationScreen(int cls) { return cls == 18 || (cls >= 20 && cls <= 22); }

// Layer of the array for a class (order: StationTextures) and how much of it shows; -1 = none. Models from before the
// station classes: only their white and light grey paint takes the panels, accents and dark parts stay flat.
float StationLayer(int cls, half3 albedo, out half strength)
{
#if defined(_PH_STATION)
    float panel = 1;
#else
    float panel = 0;
#endif
    strength = 1;
    if (cls == 13) return panel;
    if (cls >= 14 && cls <= 23) return cls - 12;
    if (cls != 2 || _Glow > 0.001h) return -1;
    half high = max(albedo.r, max(albedo.g, albedo.b)), low = min(albedo.r, min(albedo.g, albedo.b));
    strength = 0.6h * smoothstep(0.42h, 0.62h, low) * (1 - smoothstep(0.12h, 0.25h, high - low));
    return strength > 0.01h ? panel : -1;
}

// x = tile size in metres, y = change of brightness, z = strength of the lines, w = relief.
float4 StationLook(float layer)
{
    if (layer < 0.5) return float4(3.0, 0.07, _PH_StationMore.z, 0.20);   // wall panel
    if (layer < 1.5) return float4(2.0, 0.10, _PH_StationMore.z, 0.28);   // hull plate
    if (layer < 2.5) return float4(1.0, 0.16, 0.55, 0.44);   // floor
    if (layer < 3.5) return float4(0.5, 0.16, 0.36, 0.32);   // fabric
    if (layer < 4.5) return float4(1.0, 0.30, 0.55, 0.12);   // solar cells
    if (layer < 5.5) return float4(1.2, 0.55, 0.45, 0.90);   // foil
    if (layer < 6.5) return float4(0.8, 0.0, 0.0, 0.0);      // screen
    if (layer < 7.5) return float4(0.6, 0.12, 0.93, 0.10);   // hazard stripes
    if (layer > 10.5) return float4(2.6, 0.08, 0.60, 0.16);  // door leaf: one tile is as high as the leaf
    return float4(0.5, 0.0, 0.0, 0.0);                       // plan, curves, dials
}

// The two axes of the projection plane; v runs up on every wall, u to the right as seen from in front of it.
float2 StationPlane(float3 p, int axis, float turn)
{
    return axis == 0 ? float2(p.z * turn, p.y) : axis == 1 ? p.xz : float2(-p.x * turn, p.y);
}

// Place of a pixel on the plane its surface faces most (one plane per pixel). The gradients come from the position
// itself: no seam at a change of plane, and the sampling may sit in a branch.
struct StationSpot
{
    float2 uv, gx, gy;       // metres on the plane and their change per pixel
    int axis;
    float turn;
    half fade;               // 1 close by, 0 where the station is a few pixels wide (the mip levels calm it until then)
};

StationSpot StationSpotOf(FieldOutput i)
{
    StationSpot s;
    float3 p = i.positionOS * i.objectSize;
    float3 dx = ddx(p), dy = ddy(p);
    // Slightly unequal weights: a face at exactly 45 degrees keeps one plane instead of flickering between two.
    float3 facing = abs(i.normalOS) * float3(1.0, 1.04, 0.96);
    s.axis = facing.y >= facing.x && facing.y >= facing.z ? 1 : facing.x >= facing.z ? 0 : 2;
    s.turn = (s.axis == 0 ? i.normalOS.x : i.normalOS.z) < 0 ? -1 : 1;
    s.uv = StationPlane(p, s.axis, s.turn);
    s.gx = StationPlane(dx, s.axis, s.turn);
    s.gy = StationPlane(dy, s.axis, s.turn);
    s.fade = (half)saturate((120.0 - length(GetWorldSpaceViewDir(i.positionWS))) / 80.0) * (half)_PH_StationDetail;
    return s;
}

// Surface detail of the station. Changes only the albedo (the relief is an emboss, ENTSCHEIDUNGEN #309: the light keeps
// the true normal) and returns the factor for the glow (screens).
half StationSurface(int cls, StationSpot s, half3 normalWS, inout PlanetMaterial m)
{
    half strength;
    float layer = StationLayer(cls, m.albedo, strength);
    strength *= s.fade;
    half glow = 1;
    UNITY_BRANCH
    if (layer >= 0 && strength > 0.004h)
    {
        float4 look = StationLook(layer);
        float scale = 1 / look.x;
        float2 uv = s.uv * scale, gx = s.gx * scale, gy = s.gy * scale;
        if (StationScreen(cls))
        {
            // Data rows: on a lit screen they carry the light and run slowly upwards, on a dark one they stand faintly.
            // Pictures (plan, curves, dials: the further screens) stand still.
            if (_Glow > 0.001h && cls == 18) uv.y -= frac(_Time.y * 0.04);
            half rows = SAMPLE_TEXTURE2D_ARRAY_GRAD(_StationTex, sampler_StationTex, uv, layer, gx, gy).b;
            if (_Glow > 0.001h && cls >= 20)
            {
                // Plan, curves, dials: bright lines on dark glass, not a lit plate.
                glow = lerp(1.0h, 0.05h + 1.15h * rows, strength);
                m.albedo *= 0.12h + 0.88h * rows;
            }
            else if (_Glow > 0.001h) glow = lerp(1.0h, 0.35h + 0.9h * rows, strength);
            else m.albedo += half3(0.05h, 0.16h, 0.14h) * rows * strength;
        }
        else
        {
            half4 t = SAMPLE_TEXTURE2D_ARRAY_GRAD(_StationTex, sampler_StationTex, uv, layer, gx, gy);
            // Emboss: the height a few millimetres towards the light. Inside the lamps hang on the ceiling (+y), outside
            // it is the sun; on the shadow side only a trace of the relief is left.
#if defined(_PH_STATION)
            float3 sun = GetMainLight().direction;
            float3 toLight = TransformWorldToObjectDir(sun);
            half lightShare = lerp(0.25h, 1.0h, (half)saturate(dot(normalWS, sun) * 2));
#else
            float3 toLight = float3(0.30, 0.90, 0.32);
            half lightShare = 1;
#endif
            float2 beside = uv + StationPlane(toLight, s.axis, s.turn) * (0.006 * scale);
            half higher = SAMPLE_TEXTURE2D_ARRAY_GRAD(_StationTex, sampler_StationTex, beside, layer, gx, gy).a;
            bool foil = cls == 17;
            half limit = foil ? 0.40h : 0.14h;
            half emboss = clamp((t.a - higher) * (half)look.w, -limit, limit) * lightShare;
            half3 albedo = m.albedo * (1 + (t.r * 2 - 1) * (half)look.y);
            half lines = t.g * (half)look.z;
            // Bus bars are bright metal, every other line is a dark gap or print.
            albedo = cls == 16 ? lerp(albedo, half3(0.30h, 0.35h, 0.45h), lines) : albedo * (1 - lines);
            m.albedo = lerp(m.albedo, albedo * (1 + emboss), strength);
        }
    }
    // Highlights: cloth and tread are dull, cells and glass carry a slight sheen.
    if (cls == 14) { m.specular = 0.2h; m.smoothness = 0.35h; }
    else if (cls == 15) { m.specular = 0.05h; m.smoothness = 0.2h; m.metallic = 0; }
    else if (cls == 16) { m.specular = 0.6h; m.smoothness = 0.75h; }
    else if (StationScreen(cls)) { m.specular = 0.5h; m.smoothness = 0.8h; m.metallic = 0; }
    return glow;
}

// Light wear of a station somebody works in: paint chipped off edges, grime in corners and hollows, fine scratches in the
// paint, scuffs on the deck, soot round the stage. One sample of the wear texture (Art/WearTextures: r grunge,
// g scratches, b pits). The walls are large calm plates: this is what tells that people work here, not more parts.
void StationWear(int cls, FieldOutput i, StationSpot s, half edge, inout PlanetMaterial m)
{
    half wear = (half)_PH_StationLook.x * s.fade, soot = (half)_PH_StationLook.y * s.fade;
    half scratch = (half)_PH_StationMore.y * s.fade;
    bool paint = cls == 2 || cls == 13 || cls == 19 || cls == 23, deck = cls == 14;
    // The mask of the model marks corners, and a large flat panel has nothing but corners: a whole wall would count as
    // edge. Where the surface really bends tells its curvature (radians per metre; a bevel of 3 cm or tighter counts fully).
    float3 bent = fwidth(normalize((float3)i.normalWS));
    half bevel = (half)saturate(length(bent) / max(length(fwidth(i.positionWS)), 1e-4) / 30.0);
    UNITY_BRANCH
    if ((paint || deck) && _Glow < 0.001h && wear + soot + scratch > 0.002h)
    {
        half4 t = SAMPLE_TEXTURE2D_GRAD(_PH_WearDetail, sampler_PH_WearDetail, s.uv * 1.1, s.gx * 1.1, s.gy * 1.1);
        half hollow = saturate((1 - i.color.a) * 1.5h);
        half grime = saturate(hollow * (1.25h - t.r) * 1.4h + smoothstep(0.52h, 0.80h, 1 - t.r) * 0.35h) * wear;
        m.albedo *= lerp(half3(1, 1, 1), half3(0.52h, 0.50h, 0.47h), grime);
        if (deck) m.albedo *= 1 - t.g * wear * 0.9h;
        if (paint)
        {
            // Hairlines in patches: under white paint they show grey, on dark paint bright. Inside most of them lie where
            // boots (to 30 cm) and hands (around a metre) reach; the deck of every room lies at height 0 of the station.
            half reach = 0.55h;
#if !defined(_PH_STATION)
            if (_PH_RoomOn > 0.5)
            {
                float high = PlanetRoomPoint(i.positionWS).y;
                reach = 0.35h + 0.65h * (half)max(1 - smoothstep(0.15, 0.45, high), smoothstep(0.65, 0.95, high) * (1 - smoothstep(1.35, 1.75, high)));
            }
#endif
            half hair = saturate(t.g * (0.35h + 1.3h * t.r)) * scratch * reach;
            half pale = saturate(dot(m.albedo, half3(0.3h, 0.5h, 0.2h)) * 4 - 0.4h);
            m.albedo = lerp(m.albedo, lerp(half3(0.40h, 0.42h, 0.45h), m.albedo * 0.62h, pale), hair);
        }
        // Only edges chip: under white paint lies dark primer, under dark paint bright steel.
        half chip = paint ? smoothstep(0.50h, 0.60h, bevel * edge * (0.15h + 0.80h * t.r) * (0.4h + 1.6h * wear)) : 0;
        half light = saturate(dot(m.albedo, half3(0.3h, 0.5h, 0.2h)) * 4 - 0.4h);
        // Bright steel on dark paint reads from far away: only half of it.
        chip *= lerp(0.5h, 1.0h, light);
        m.albedo = lerp(m.albedo, lerp(half3(0.36h, 0.38h, 0.41h), half3(0.16h, 0.17h, 0.19h), light), chip);
        m.metallic = lerp(m.metallic, 0.7h, chip);
#if !defined(_PH_STATION)
        if (_PH_RoomOn > 0.5)
        {
            // Sparks and fumes of the arms settle on the deck round the stage.
            float3 from = PlanetRoomPoint(i.positionWS) - _PH_RoomSpot.xyz;
            float ring = 1 - smoothstep(_PH_RoomSpot.w * 0.7, _PH_RoomSpot.w * 1.7 + 1e-3, length(from.xz));
            half settled = (half)(ring * saturate(1.2 - abs(from.y) * 1.6)) * (0.25h + 0.9h * (1 - t.r)) * soot;
            m.albedo *= lerp(half3(1, 1, 1), half3(0.30h, 0.28h, 0.27h), saturate(settled));
        }
#endif
    }
}
#endif

half4 FieldFrag(FieldOutput i) : SV_Target
{
    half3 normalWS = normalize(i.normalWS);
    int cls = FieldClass(i.surface.x);
    half edge = saturate(i.surface.y);
    PlanetMaterial m = PlanetMatte(i.color.rgb);
    // Older models export alpha 1 or nothing; occlusion only darkens where Blender baked it.
    m.occlusion = lerp(1.0h, i.color.a, 0.85h);
    // Glowing parts (displays, status lights, crystals) take no dot raster.
    m.raster = saturate(1 - _Glow);
#if defined(PH_STATION_FINISH)
    float grain = 0.5;       // no stone, wood or legacy surfaces aboard: the noise would be wasted
#else
    float grain = FieldNoise(i.positionOS * 3.1) * 0.6 + FieldNoise(i.positionOS * 9.3) * 0.4;
#endif
    half rim = cls == 3 ? 0.05h : 0.14h;
    bool worn = false;
#if defined(PH_WORN)
    UNITY_BRANCH
    if (_PH_Wear.x > 0.5)
    {
        // Two sizes of the same texture: the tile (about a metre and a half) and a quarter of it for fine detail, so
        // the hand tools and the elevator both show wear at their own scale.
        float3 p = i.positionOS * (_PH_WearMore.z * _WearTile);
        half3 weights = pow(abs(normalize(i.normalOS)), 4.0h);
        weights /= max(dot(weights, 1), 1e-3h);
        half4 coarse = WearSample(p, weights);
        half4 fine = WearSample(p * 4.0 + 0.37, weights);
        half grunge = coarse.r * 0.65h + fine.r * 0.35h;
        half scratch = max(coarse.g * 0.5h, fine.g) * _PH_Wear.w;
        half pits = coarse.b * 0.45h + fine.b * 0.55h;
        float height = coarse.a * 0.35 + fine.a * 0.65;
        // Streaks run down the model's own up axis (never world Y): the grunge channel stretched along it.
        half streak = SAMPLE_TEXTURE2D(_PH_WearDetail, sampler_PH_WearDetail,
            float2(dot(p.xz, float2(0.71, 0.71)) * 2.3, p.y * 0.22)).r;
        streak = smoothstep(0.68h, 0.92h, streak) * smoothstep(0.45h, 0.7h, coarse.r);   // patchy, not a pattern
        half cavity = saturate((1 - i.color.a) * 1.8h);       // baked occlusion: corners, under parts
        half wear = _PH_Wear.y, rustAmount = _PH_Wear.z, vary = _PH_WearMore.x;

        // Relief of dents and hammer marks on everything that is metal, fading with distance (derivatives alias).
        float distance = length(GetWorldSpaceViewDir(i.positionWS));
        float amount = _PH_WearMore.y * 0.006 / max(_PH_WearMore.z * _WearTile, 0.05) * saturate(1 - distance / 45.0);
        // Derivatives outside any per-pixel branch; glass and crystal stay smooth.
        half3 bumped = WearBump(normalWS, i.positionWS, height, amount);
        if (cls != 5 && cls != 6) normalWS = bumped;

        if (i.wear.y > 0.5)
        {
            worn = true;
            half paintLeft = i.wear.x;
            // Bare metal: the palette colour itself where no paint was, steel under the paint elsewhere.
            half3 bare = lerp(i.color.rgb, _PH_WearSteel.rgb * 0.82h * _Tint.rgb, saturate(paintLeft * 4));
            bare *= 0.82h + 0.34h * grunge;                                  // mottled cast and rolled steel
            bare *= 1 + edge * 0.45h * wear;                                 // edges rubbed bright
            bare = lerp(bare, _PH_WearSteel.rgb * 1.45h, saturate(scratch * 0.8h));   // bright scratch lines
            // Paint: chips at edges first, then in blotches; scratches cut through it.
            half erosion = wear * (edge * 1.05h + grunge * 0.75h + scratch * 0.9h);
            half remain = smoothstep(0.46h, 0.54h, paintLeft * 1.35h - erosion + 0.22h);
            half3 paint = i.color.rgb * (0.82h + 0.3h * fine.r);           // faded, chalky
            // Dirt in corners and the dark parts of the grunge.
            half dirt = saturate(cavity * 0.9h + (1 - grunge) * 0.35h - 0.15h) * wear;
            half3 albedo = lerp(bare, paint, remain) * lerp(1.0h, 0.55h, dirt);
            // Rough and smooth patches: polished where rubbed and scratched, dull cast where the grunge is dark.
            half polish = saturate(grunge * 1.25h - 0.25h + edge * 0.6h + scratch * 0.7h);
            // A rough patch scatters: low and broad, so it must also be weak or the toon highlight paints it white.
            half smooth = lerp(0.5h, lerp(0.14h, 0.86h, polish), vary);
            m.specular = lerp(lerp(0.32h, lerp(0.06h, 0.7h, polish * polish), vary), 0.14h, remain);
            m.smoothness = lerp(smooth, 0.24h + 0.08h * fine.r, remain);
            m.metallic = lerp(0.85h, 0.0h, remain);
            // Rust: pits, corners and streaks; less where the paint still protects, more at its chipped rim.
            half chipRim = saturate(1 - abs(remain - 0.5h) * 2);
            // Accents only: deep pits in a dirty corner or under a streak, the rim of chipped paint.
            // Streaks only run from a pitted or dirty spot, so they stay rare runs instead of a pattern.
            half rusty = (pits * 0.75h + cavity * 0.5h + streak * saturate(pits * 1.2h + cavity) * 0.35h + chipRim * 0.3h)
                * (1 - remain * 0.6h) * (1.15h - grunge * 0.3h);
            rusty = smoothstep(0.5h, 0.72h, rusty * rustAmount * 1.25h) * (1 - saturate(scratch * 1.5h));
            half3 rustTone = _WorksPaint > 0.5 ? _PH_WearRust.rgb : _PH_BuildingRust.rgb;
            half3 rustColour = rustTone * (0.65h + 0.6h * pits) * _Tint.rgb;
            albedo = lerp(albedo, rustColour, rusty);
            m.specular = lerp(m.specular, 0.06h, rusty);
            m.smoothness = lerp(m.smoothness, 0.12h, rusty);
            m.metallic = lerp(m.metallic, 0.0h, rusty);
            if (cls == 12)
            {
                // Anti-slip deck: diamond tread, worn paths (uv1.y) bright and smooth.
                float2 t = frac(i.positionOS.xz * 2.2);
                half tread = step(abs(t.x - 0.5) + abs(t.y - 0.5) * 3.5, 0.45);
                albedo *= 0.9h + 0.12h * tread + edge * 0.3h;
                m.smoothness = lerp(m.smoothness * 0.6h, 0.7h, edge);
            }
            m.albedo = max(albedo, 0.02h);
            rim = 0.08h;
        }
        else if (cls == 3)
        {
            // Rubber and joints: dusty, never shiny.
            worn = true;
            m.albedo = max(m.albedo * (0.85h + 0.3h * grunge) + half3(0.02, 0.018, 0.015) * cavity, 0.03h);
            m.specular = 0.12h; m.smoothness = 0.2h + 0.15h * grunge;
        }
    }
#endif
    if (!worn)
    {
        if (cls < 0) m.albedo *= 0.95h + 0.1h * grain;
        else if (cls == 0 || cls == 9)
        {
            // Matte and wet stone: chisel grain, lighter worn edges.
            m.albedo *= 0.9h + 0.2h * grain;
            m.albedo *= 1 + edge * 0.25h;
            if (cls == 9) { m.albedo *= 0.72h; m.specular = 0.45h; m.smoothness = 0.75h; }
        }
        else if (cls == 1) { m.albedo *= (0.88h + 0.24h * grain) * (0.92h + 0.08h * step(0.5, frac(i.positionOS.y * 0.9 + grain * 0.3))); }
        else if (cls == 2 || (cls >= 13 && cls != 17)) { m.specular = 0.42h; m.smoothness = 0.55h; m.metallic = 0.12h; m.albedo *= 1 + edge * 0.18h; }
        else if (cls == 3) { m.specular = 0.22h; m.smoothness = 0.35h; m.albedo = max(m.albedo, 0.035h); }
        else if (cls == 4 || cls == 17) { m.specular = 1.0h; m.smoothness = 0.72h; m.metallic = 1.0h; m.albedo *= 0.9h + 0.2h * edge; }
        else if (cls == 5) { m.specular = 1.0h; m.smoothness = 0.9h; m.metallic = 0.0h; }
        else if (cls == 6) { m.specular = 0.85h; m.smoothness = 0.8h; }
        else if (cls == 7) { m.albedo *= 0.88h + 0.24h * FieldNoise(i.positionOS * float3(1.5, 14, 1.5)); }
        else if (cls == 8) { m.specular = 0.08h; m.smoothness = 0.4h; }
        else if (cls == 10)
        {
            // Alien shell: mother-of-pearl. A thin-film tint that shifts towards grazing angles, over a glossy base.
            half facing = saturate(dot(normalWS, SafeNormalize(GetWorldSpaceViewDir(i.positionWS))));
            half3 film = 0.5h + 0.5h * cos(6.2832h * (half3(0, 0.33h, 0.67h) + (1 - facing) * 1.1h + grain * 0.15h));
            m.albedo *= lerp(1.0h, 0.72h + 0.56h * film, 0.25h + 0.45h * (1 - facing));
            m.specular = 0.7h; m.smoothness = 0.75h;
        }
        else if (cls == 11)
        {
            // Worn satin paint (space elevator v5): chips only where the mask beats the grunge.
            half grunge = FieldNoise(i.positionOS * 5.5) * 0.65h + FieldNoise(i.positionOS * 17.0) * 0.35h;
            half chip = saturate((edge * 0.45h - grunge) / 0.06h);
            m.albedo = lerp(m.albedo * (0.96h + 0.08h * grain), half3(0.34h, 0.36h, 0.39h), chip);
            m.specular = lerp(0.5h, 1.0h, chip);
            m.smoothness = lerp(0.6h, 0.68h, chip);
            m.metallic = chip;
        }
        else if (cls == 12)
        {
            // Anti-slip deck: diamond tread breaks up the highlight, worn paths turn lighter and smoother.
            float2 t = frac(i.positionOS.xz * 2.2);
            half tread = step(abs(t.x - 0.5) + abs(t.y - 0.5) * 3.5, 0.45);
            m.albedo *= (0.9h + 0.12h * grain + 0.06h * tread) * (1 + edge * 0.35h);
            m.specular = 0.18h + 0.1h * tread;
            m.smoothness = lerp(0.16h, 0.45h, edge);
        }
    }
    half glow = 1;
#if defined(PH_STATION_FINISH)
    StationSpot spot = StationSpotOf(i);
    glow = StationSurface(cls, spot, normalWS, m);
    StationWear(cls, i, spot, edge, m);
#if defined(_PH_STATION)
    // White paint in the open sun stays below the threshold of the bloom, accents and dark parts keep their colour.
    half lightness = dot(m.albedo, half3(0.3h, 0.5h, 0.2h));
    m.albedo *= lerp(1.0h, (half)_PH_StationLook.z, smoothstep(0.30h, 0.62h, lightness));
    m.raster *= (half)_PH_StationMore.x;
#else
    if (_Glow > 0.001h) glow *= PlanetRoomGlow(i.positionWS);
#endif
#endif
    // Equipment moves (tools in hand, vehicles, robots): the dot raster sits in its object space.
    half3 lit = PlanetToonLightAnchored(m, i.positionWS, normalWS, i.pos, PlanetDotAnchorObject(i.positionOS, i.normalOS, i.objectSize));
    if (cls == 8)
    {
        // Foliage: light shining through from behind.
        Light sun = GetMainLight();
        half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
        lit += m.albedo * sun.color * 0.3h * saturate(dot(-viewDir, sun.direction));
    }
#if !defined(PH_STATION_FINISH) || defined(_PH_STATION)
    lit = PlanetRim(lit, normalWS, i.positionWS, rim);
#endif
    lit += i.color.rgb * (_Glow * glow);
#if defined(PH_STATION_FINISH) && defined(_PH_STATION)
    // Seen from the ground the haze would leave only a flat silhouette: it takes at most this share of the hull.
    return half4(lerp(lit, MixFog(lit, i.fog), (half)_PH_StationLook.w), 1);
#else
    return half4(MixFog(lit, i.fog), 1);
#endif
}

#endif
