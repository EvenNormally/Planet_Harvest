// Planet Harvest · shared stylised lighting (see Docs/Art/ART_BIBLE.md, visual overhaul 2026-12).
// Soft toon ramp with a coloured shadow side, radial hemisphere ambient (sky above, warm bounce below along the
// planet radial, set by PlanetAtmosphere), screen-space ambient occlusion, stylised specular for metal, brass,
// glass and water, rim light and fog.
#ifndef PLANET_HARVEST_TOON_INCLUDED
#define PLANET_HARVEST_TOON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"

// Globals written by PlanetAtmosphere every frame (linear colours).
float4 _PH_PlanetCenter;     // xyz centre of the planet, w = 1 when the hemisphere ambient is active
half4 _PH_SkyAmbient;        // light from the sky half
half4 _PH_GroundAmbient;     // warm bounce from the ground half
half4 _PH_ShadowTint;        // albedo multiplier on the shadow side (never grey)

// Shader look (Art/ShaderLook.cs, set in the game under Einstellungen > Grafik > Shader). While nothing has been
// pushed (_PH_Look.x = 0: editor previews, icon bakes) the constants of the original look apply and no dots are drawn.
float4 _PH_Look;             // x = 1 when set, y = width of the light terminator, z = cast shadow intensity, w = contact shadow
float4 _PH_LookLight;        // x = indirect fill, y = highlights
float4 _PH_Dots;             // x = pitch, y = largest radius, z = edge softness (pixels at 1080 lines), w = opacity (0 = off)
float4 _PH_DotsShade;        // x = onset, y = strength in cast shadows, z = strength in form shadows, w = density (0 = one raster)
float4 _PH_DotsAxis;         // xy = cosine and sine of the raster angle, z = share of the contact shadows
half4 _PH_DotColor;          // linear multiplier inside a dot

// Light of the orbital cannon's shot (Logistics/CannonBlast): the only point light of the stylised surfaces. All zero
// while nothing is fired.
float4 _PH_Blast;            // xyz = place (world), w = reach in metres (0 = off)
float4 _PH_BlastColor;       // rgb = linear colour times brightness

// Shadow side keeps colour: a cool violet-blue tint instead of grey (art bible: "Schatten nie grau").
half3 PlanetShadowTint()
{
    return _PH_ShadowTint.a > 0 ? _PH_ShadowTint.rgb : half3(0.40, 0.38, 0.66);
}

half3 PlanetUp(float3 positionWS)
{
    return SafeNormalize(positionWS - _PH_PlanetCenter.xyz);
}

// Sky above, ground bounce below along the planet radial; spherical harmonics where no planet is set (station).
half3 PlanetAmbient(half3 normalWS, float3 positionWS)
{
    half3 sh = SampleSH(normalWS);
    if (_PH_PlanetCenter.w < 0.5) return sh;
    half t = dot(normalWS, PlanetUp(positionWS)) * 0.5h + 0.5h;
    return lerp(_PH_GroundAmbient.rgb, _PH_SkyAmbient.rgb, t * t * (3 - 2 * t));
}

// Ambient occlusion from the SSAO pass (1 = open). x: indirect, y: direct.
half2 PlanetOcclusion(float4 positionCS)
{
#if defined(_SCREEN_SPACE_OCCLUSION)
    float2 uv = GetNormalizedScreenSpaceUV(positionCS);
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(uv);
    return half2(ao.indirectAmbientOcclusion, ao.directAmbientOcclusion);
#else
    return half2(1, 1);
#endif
}

struct PlanetMaterial
{
    half3 albedo;
    half occlusion;      // baked occlusion (vertex), 1 = open
    half specular;       // 0 matte .. 1 polished
    half smoothness;     // highlight tightness 0..1
    half metallic;       // tints the highlight and adds the environment gradient
    half raster;         // 1 = takes the dot raster in shadow, 0 = stays clean (displays, pixel faces, glow)
};

PlanetMaterial PlanetMatte(half3 albedo)
{
    PlanetMaterial m;
    m.albedo = albedo; m.occlusion = 1; m.specular = 0; m.smoothness = 0.3h; m.metallic = 0; m.raster = 1;
    return m;
}

// Where the dot raster is fixed (ENTSCHEIDUNGEN #279): a position in metres and a normal in the same frame. Things
// that stand still (terrain, grass) use the world; anything that moves (equipment, vehicles, the backpack) its own
// object space scaled to metres, so the dots travel with it instead of sliding over it.
struct PlanetDotAnchor
{
    float3 position;
    half3 normal;
};

PlanetDotAnchor PlanetDotAnchorWorld(float3 positionWS, half3 normalWS)
{
    PlanetDotAnchor a;
    a.position = positionWS; a.normal = normalWS;
    return a;
}

// Scale of the object along its three axes; read in the vertex shader (instancing sets the matrix up there only).
float3 PlanetObjectSize()
{
    float4x4 m = GetObjectToWorldMatrix();
    return float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
}

PlanetDotAnchor PlanetDotAnchorObject(float3 positionOS, half3 normalOS, float3 size)
{
    PlanetDotAnchor a;
    a.position = positionOS * size;
    a.normal = normalize(normalOS / max(size, 1e-4));
    return a;
}

// Distance to the nearest point of a square lattice of this pitch, shifted by a part of a cell (same unit as pitch).
float PlanetLatticeDistance(float2 turned, float pitch, float2 shift)
{
    float2 cell = frac(turned / pitch + shift) - 0.5;
    return length(cell) * pitch;
}

// One octave of the raster at a fixed pitch in metres. Three nested square rasters: A has the pitch, B sits in the
// centres of A (together: pitch / sqrt 2), C on the edge centres (all three: pitch / 2). Light half shadow shows a few
// small dots of A, deeper shadow lets them grow and brings in B, the deepest shadow C as well. Every raster starts at
// radius 0, so nothing pops. The radius grows with the pitch and is limited by the finest pitch in use, so the dots
// stay round and apart.
half PlanetDotsOctave(float2 turned, float pitch, float soft, half depth)
{
    half density = _PH_DotsShade.w;
    float finest = density > 0.001 ? pitch * 0.5 : pitch;
    float largest = min(pitch * _PH_Dots.y / max(_PH_Dots.x, 1e-3), finest * 0.46);
    // Onset of the second and third raster: later with less density (never at 0).
    half onsetB = lerp(1.2h, 0.28h, density), onsetC = lerp(1.6h, 0.56h, density);
    // Area grows linearly with the depth of each raster (radius by the square root), like a printed raster.
    float rA = largest * sqrt(depth);
    float rB = largest * sqrt(saturate((depth - onsetB) / max(1 - onsetB, 1e-3)));
    float rC = largest * sqrt(saturate((depth - onsetC) / max(1 - onsetC, 1e-3)));
    half spot = 1 - smoothstep(rA - soft, rA + soft, PlanetLatticeDistance(turned, pitch, float2(0, 0)));
    UNITY_BRANCH
    if (rB > soft * 0.05)
        spot = max(spot, 1 - smoothstep(rB - soft, rB + soft, PlanetLatticeDistance(turned, pitch, float2(0.5, 0.5))));
    UNITY_BRANCH
    if (rC > soft * 0.05)
    {
        float c = min(PlanetLatticeDistance(turned, pitch, float2(0.5, 0)), PlanetLatticeDistance(turned, pitch, float2(0, 0.5)));
        spot = max(spot, 1 - smoothstep(rC - soft, rC + soft, c));
    }
    return spot;
}

// The raster on one projection plane, turned by the raster angle (45 degrees gives the diagonally staggered rows of the
// references), cross-faded between the two power-of-two pitches around the wanted one.
half PlanetDotsPlane(float2 plane, float pitchNear, half blend, float soft, half depth)
{
    float2 turned = float2(dot(plane, _PH_DotsAxis.xy), dot(plane, float2(-_PH_DotsAxis.y, _PH_DotsAxis.x)));
    half spot = 0;
    UNITY_BRANCH
    if (blend < 0.999h)
        spot += (1 - blend) * PlanetDotsOctave(turned, pitchNear, soft, depth);
    UNITY_BRANCH
    if (blend > 0.001h)
        spot += blend * PlanetDotsOctave(turned, pitchNear * 2, soft, depth);
    return spot;
}

// Round halftone dots fixed on the surface, size AND density following the depth of the shadow (ENTSCHEIDUNGEN #273,
// #279). The raster is projected along the three axes of the anchor frame (the axis the surface faces most wins, a
// short blend at the seams), so it stays put when the camera moves. Its pitch in metres is a power of two near the
// pitch the look asks for on screen (pixels at 1080 lines) and cross-fades to the next one as the distance changes:
// every coarse dot is also a dot of the finer raster, so the change of scale reads as dots fading in and out, and the
// raster stays about equally dense on screen at every distance (no moire far away, no giant dots close up).
half PlanetDots(PlanetDotAnchor anchor, float3 positionWS, half darkness)
{
    half depth = saturate((darkness - _PH_DotsShade.x) / max(1 - _PH_DotsShade.x, 1e-3));
    // Metres per pixel at this point: the distance for a perspective camera, the fixed height for an orthographic one.
    float4x4 projection = GetViewToHClipMatrix();
    float span = unity_OrthoParams.w > 0.5 ? 1.0 : length(GetCameraPositionWS() - positionWS);
    float metresPerPixel = span * 2.0 / (abs(projection._m11) * max(_ScaledScreenParams.y, 1.0));
    float scale = max(_ScaledScreenParams.y / 1080.0, 0.25);
    float wanted = max(_PH_Dots.x * scale, 4.0) * metresPerPixel;
    float level = log2(max(wanted, 1e-5));
    float pitchNear = exp2(floor(level));
    half blend = smoothstep(0.2h, 0.8h, (half)frac(level));
    float soft = max(_PH_Dots.z * max(scale, 1), 0.35) * metresPerPixel;

    half3 weights = pow(abs(anchor.normal), 8.0h);
    weights /= max(weights.x + weights.y + weights.z, 1e-4h);
    float3 p = anchor.position;
    half spot = 0;
    UNITY_BRANCH
    if (weights.x > 0.02h) spot += weights.x * PlanetDotsPlane(p.yz, pitchNear, blend, soft, depth);
    UNITY_BRANCH
    if (weights.y > 0.02h) spot += weights.y * PlanetDotsPlane(p.zx, pitchNear, blend, soft, depth);
    UNITY_BRANCH
    if (weights.z > 0.02h) spot += weights.z * PlanetDotsPlane(p.xy, pitchNear, blend, soft, depth);
    return saturate(spot) * saturate(depth * 6) * _PH_Dots.w;
}

// Rooms of the station with lamps of their own (a surface of the hull outside defines PH_NO_ROOM and stays in the sun).
#include "Assets/_Game/Art/Shaders/RoomLight.hlsl"

half3 PlanetToonLightAnchored(PlanetMaterial m, float3 positionWS, half3 normalWS, float4 positionCS, PlanetDotAnchor anchor);

// Static surfaces: the dot raster is fixed in the world.
half3 PlanetToonLightFull(PlanetMaterial m, float3 positionWS, half3 normalWS, float4 positionCS)
{
    return PlanetToonLightAnchored(m, positionWS, normalWS, positionCS, PlanetDotAnchorWorld(positionWS, normalWS));
}

half3 PlanetToonLightAnchored(PlanetMaterial m, float3 positionWS, half3 normalWS, float4 positionCS, PlanetDotAnchor anchor)
{
    bool look = _PH_Look.x > 0.5;
    half terminator = look ? _PH_Look.y : 0.34h;
    half castShadow = look ? _PH_Look.z : 0.82h;
    half contact = look ? _PH_Look.w : 1.0h;
    half fill = look ? _PH_LookLight.x : 1.0h;
    half shine = look ? _PH_LookLight.y : 1.0h;

    half2 ssao = PlanetOcclusion(positionCS);
    // Contact shadows: the SSAO term, stronger or weaker by the look.
    ssao = pow(max(ssao, 1e-3h), contact);
#if !defined(PH_NO_ROOM)
    // Aboard the station: the lamps of the room instead of the sun. Off (0) everywhere else.
    UNITY_BRANCH
    if (_PH_RoomOn > 0.5)
    {
        half3 inRoom;
        if (PlanetRoomLight(m, positionWS, normalWS, ssao, anchor, shine, inRoom) > 0.5h) return inRoom;
    }
#endif
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    Light sun = GetMainLight(shadowCoord);
    half ndl = dot(normalWS, sun.direction);
    // Soft terminator: readable form without hard cel lines.
    half lit = smoothstep(-0.04h, -0.04h + terminator, ndl);
    half shadow = lerp(1.0h, sun.shadowAttenuation, castShadow);
    half band = lit * shadow * lerp(1.0h, ssao.y, 0.6h);
    half3 albedo = m.albedo;
    half3 shaded = albedo * PlanetShadowTint();
    half3 sunny = albedo * (0.80h + 0.30h * saturate(ndl)) * sun.color;
    half3 color = lerp(shaded, sunny, band);
    half occlusion = m.occlusion * ssao.x;
    color *= lerp(0.55h, 1.0h, occlusion);
    color += albedo * PlanetAmbient(normalWS, positionWS) * 0.38h * fill * occlusion;

    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(positionWS));
    if (m.specular > 0.001h)
    {
        half3 h = SafeNormalize(sun.direction + viewDir);
        half nh = saturate(dot(normalWS, h));
        half power = exp2(3 + m.smoothness * 8);
        half highlight = pow(nh, power) * (power + 2) / 8;
        // Stylised: soft-stepped highlight so metal reads as painted toy metal, not chrome.
        highlight = smoothstep(0.08h, 0.6h, highlight) * 1.6h + highlight * 0.15h;
        half3 tint = lerp(half3(1, 1, 1), albedo * 1.4h + 0.1h, m.metallic);
        color += tint * sun.color * highlight * m.specular * band * shine;
        // Environment: reflected direction against the radial sky/ground gradient.
        half3 r = reflect(-viewDir, normalWS);
        half3 env = PlanetAmbient(r, positionWS) * 1.4h;
        half fres = pow(1 - saturate(dot(normalWS, viewDir)), 3);
        color += env * lerp(albedo, half3(1, 1, 1), 1 - m.metallic) * m.specular * (m.metallic * 0.45h + fres * 0.35h) * occlusion * shine;
    }
    // Dot raster from the light itself, not from the picture: real cast shadows (where the surface faces the sun),
    // faces turned away from it (deeper the further they turn), and contact shadows in corners and under parts. The
    // three add up like layers of shade, so the darkness has many steps. A dark paint in the sun stays clean.
    UNITY_BRANCH
    if (look && _PH_Dots.w > 0.001 && m.raster > 0.001h)
    {
        half inCast = (1 - sun.shadowAttenuation) * lit * _PH_DotsShade.y;
        half inForm = ((1 - lit) * 0.6h + saturate(-ndl * 1.6h) * 0.4h) * _PH_DotsShade.z;
        half inContact = saturate((1 - occlusion) * 1.6h) * _PH_DotsAxis.z;
        half darkness = 1 - (1 - saturate(inCast)) * (1 - saturate(inForm)) * (1 - inContact);
        half dots = PlanetDots(anchor, positionWS, darkness) * m.raster;
        color = lerp(color, color * _PH_DotColor.rgb, dots);
    }
    UNITY_BRANCH
    if (_PH_Blast.w > 0.5)
    {
        float3 toBlast = _PH_Blast.xyz - positionWS;
        float blastDistance = max(length(toBlast), 0.01);
        half blastFade = saturate(1 - blastDistance / _PH_Blast.w);
        half facing = saturate(dot(normalWS, (half3)(toBlast / blastDistance)) * 0.75h + 0.25h);
        color += albedo * (half3)_PH_BlastColor.rgb * (blastFade * blastFade * facing * occlusion);
    }
    return color;
}

// Older entry point kept for every shader that only has a colour.
half3 PlanetToonLight(half3 albedo, float3 positionWS, half3 normalWS)
{
    float4 positionCS = TransformWorldToHClip(positionWS);
    positionCS.xy = (positionCS.xy / positionCS.w * float2(0.5, -0.5 * _ProjectionParams.x) + 0.5) * _ScreenParams.xy;
    return PlanetToonLightFull(PlanetMatte(albedo), positionWS, normalWS, positionCS);
}

// Bump from a height (metres) through screen-space derivatives (Mikkelsen): no tangents, no extra samples. Take the
// derivatives outside any per-pixel branch. Amount 0 returns the normal untouched.
half3 PlanetBump(half3 normalWS, float3 positionWS, float height, float amount)
{
    float3 dpdx = ddx(positionWS), dpdy = ddy(positionWS);
    float dhdx = ddx(height), dhdy = ddy(height);
    float3 r1 = cross(dpdy, normalWS), r2 = cross(normalWS, dpdx);
    float det = dot(dpdx, r1);
    float3 gradient = sign(det) * (dhdx * r1 + dhdy * r2);
    float3 bumped = abs(det) * normalWS - gradient * amount;
    return amount > 0 && dot(bumped, bumped) > 1e-24 ? (half3)normalize(bumped) : normalWS;
}

// Fresnel-ish rim towards the sky so silhouettes separate from the background.
half3 PlanetRim(half3 color, half3 normalWS, float3 positionWS, half strength)
{
    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(positionWS));
    half rim = pow(1.0h - saturate(dot(normalWS, viewDir)), 4.0h);
    half3 sky = _PH_PlanetCenter.w > 0.5 ? _PH_SkyAmbient.rgb * 1.3h : half3(0.52, 0.56, 1.0);
    return color + rim * strength * sky;
}

#endif
