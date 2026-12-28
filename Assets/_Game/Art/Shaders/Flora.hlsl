// Planet Harvest · shape of the instanced vegetation (Planets/Flora/FloraRenderer), shared by every pass of
// Flora.shader so that depth, shadow and colour always agree.
//   vertex colour rgb  base colour (sRGB), a = baked occlusion (1 = open)
//   uv1.x              material class + 1 (8 wood, 9 foliage, 7 glow, 1 matte: gills, caps)
//   uv1.y              bend weight: 0 at the ground, 1 at the tips
// The instance matrix carries foot point, growth direction, turn and uniform size. Every instance derives its own shape
// (stretch, twist, bend, lumps) from its foot point, so no two plants look alike; the foot itself never moves, which
// keeps trunks inside their colliders. Include after the UnityPerMaterial CBUFFER (_Fade, _Flex, _Lod).
#ifndef PLANET_HARVEST_FLORA_INCLUDED
#define PLANET_HARVEST_FLORA_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _PH_GrassPush;   // xyz eye of the player, w = radius (written by GrassRenderer)
float4 _PH_FloraEye;    // xyz eye of a camera that travels through plants, w = radius (m), 0 = none (HeavyVehicleDriver)

// Plants right at such an eye are left out, with a dithered rim (#554). The leviathan's camera hangs 70 m behind it and
// goes through whole forests: a trunk or a cap that crossed the lens filled the picture with its colour for a frame.
// Every pass that writes depth or colour for the camera calls this; shadows stay.
void FloraEyeClip(float3 positionWS, float4 positionCS)
{
    if (_PH_FloraEye.w <= 0) return;
    float near = distance(positionWS, _PH_FloraEye.xyz) / _PH_FloraEye.w;
    float dither = frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
    clip(near - 0.7 - 0.3 * dither);
}

struct FloraInput
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 color : COLOR;
    float2 surface : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct FloraVertex
{
    float3 positionWS;
    float3 normalWS;
    float3 shapeOS;     // deformed, before wind: anchor of the dot raster
    float3 normalOS;
    float size;
    float4 own;         // four values -1..1 of this instance
};

// Four smooth pseudo-random values of an instance. Sines of the foot point instead of a frac hash: tiny differences
// between two passes stay tiny differences and never become another plant.
float4 FloraOwn(float3 origin)
{
    return sin(float4(dot(origin, float3(4.71, 3.13, 5.39)), dot(origin, float3(-3.37, 5.91, 2.23)),
        dot(origin, float3(2.89, -4.43, 6.17)), dot(origin, float3(6.53, 2.07, -3.71))));
}

// How long an instance stays with distance: 0 = one of the first to go, 1 = one of the last. Even over the foot points,
// bigger plants stay longer. The same as FloraSight.Keep (Planets/Flora/FloraSight.cs), change both together: the renderer
// leaves out what is beyond its own limit.
float FloraKeep(float3 origin, float size)
{
    float even = abs(frac(dot(origin, float3(1.273, 0.917, 1.519))) * 2 - 1);
    return 0.75 * even + 0.25 * saturate((size - 0.85) / 0.33);
}

// Size of the plant at the drawn level of detail: one level hands over to the next by size. _Lod.xy = start and end of the way on
// which the level grows inside the whole one before it, _Lod.zw = of the way on which it shrinks inside the whole one after it;
// an end of 0 = no such way, all zero = always whole. The same as FloraSight.LodSize (Planets/Flora/FloraSight.cs) with its
// LodLeast and LodMost, change both together. One level is whole from the very distance on at which the other stops being it.
#define FLORA_LOD_LEAST 0.0
#define FLORA_LOD_MOST 0.998
float FloraLodHidden(float way) { return way > 0 ? lerp(FLORA_LOD_LEAST, FLORA_LOD_MOST, way) : 0; }

float FloraLodSize(float metres)
{
    // A band of no width is a change at once, exactly at its end.
    float2 band = _Lod.yw - _Lod.xz;
    float2 way = float2(band.x > 0 ? saturate((metres - _Lod.x) / band.x) : (metres >= _Lod.y ? 1.0 : 0.0),
        band.y > 0 ? saturate((metres - _Lod.z) / band.y) : (metres >= _Lod.w ? 1.0 : 0.0));
    way = way * way * (3 - 2 * way);
    float size = 1;
    if (_Lod.y > 0 && metres < _Lod.y) size = FloraLodHidden(way.x);
    if (_Lod.w > 0 && metres >= _Lod.z) size *= FloraLodHidden(1 - way.y);
    return size;
}

FloraVertex FloraShape(FloraInput v)
{
    FloraVertex o;
    float4x4 m = GetObjectToWorldMatrix();
    float3 origin = float3(m._m03, m._m13, m._m23);
    float3 axis = float3(m._m01, m._m11, m._m21);
    float size = max(length(axis), 1e-4);
    float3 up = axis / size;
    float4 own = FloraOwn(origin);
    float weight = saturate(v.surface.y);
    float strength = _Flex.z;

    float3 p = v.positionOS.xyz;
    float3 n = v.normalOS;
    float height = max(p.y, 0);
    // Stretch: taller or stouter, and an oval instead of a round crown. The trunk keeps its girth at the ground.
    float grow = smoothstep(0.0, 0.35, weight) * strength;
    float3 stretch = 1 + float3(0.13 * own.y + 0.10 * own.z, 0.12 * own.x, 0.13 * own.y - 0.10 * own.z) * float3(grow, strength, grow);
    p *= stretch;
    n /= stretch;
    // Twist round the growth axis.
    float twist = own.w * 0.55 * weight * strength, sn, cs;
    sincos(twist, sn, cs);
    p.xz = float2(p.x * cs - p.z * sn, p.x * sn + p.z * cs);
    n.xz = float2(n.x * cs - n.z * sn, n.x * sn + n.z * cs);
    // Bend towards a side of its own, more towards the top.
    float2 lean = float2(own.z, own.x) * 0.13 + float2(own.w, own.y) * 0.05;
    p.xz += lean * height * weight * strength;
    n.y -= dot(n.xz, lean) * weight * strength;
    // Lumps: branches and cap rims shift against each other.
    float3 wave = sin(p.yzx * 1.3 + own.xyz * 5.0) * float3(1, 0.6, 1) + 0.5 * sin(p.zxy * 2.9 + own.wzy * 7.0);
    p += wave * 0.045 * min(height, 5.0) * weight * strength;

    // Grows out of the ground at a limit of its own: _Fade.xy = start and end for the last plants, _Fade.z = how much
    // nearer (share) the first ones end. 0 = all at the same distance.
    float end = _Fade.y * (1 - _Fade.z * (1 - FloraKeep(origin, size)));
    // The camera of the picture in the shadow pass too: MainLightShadowCasterPass sets _WorldSpaceCameraPos before it draws.
    float metres = length(origin - _WorldSpaceCameraPos);
    float fade = (1 - smoothstep(end - (_Fade.y - _Fade.x), end, metres)) * FloraLodSize(metres);
    float3 world = mul(m, float4(p * fade, 1)).xyz;

    // Wind: slow gusts that travel across the forest and a quick flutter of the tips.
    float3 along = normalize(cross(up, float3(0.31, 0.83, 0.47)));
    float3 across = cross(up, along);
    float t = _Time.y, phase = dot(origin, float3(0.21, 0.13, 0.17));
    float gust = sin(t * 0.9 + phase) * 0.6 + sin(t * 1.9 + phase * 2.3) * 0.25 + sin(t * 0.35 + phase * 0.4) * 0.5;
    float flutter = sin(t * 5.3 + dot(p, float3(1.7, 0.9, 2.1)) + own.x * 3.0);
    float reach = weight * weight * min(height, 6.0) * size * fade * _Flex.y;
    world += (along * gust + across * sin(t * 1.3 + phase * 1.7) * 0.4) * 0.035 * reach;
    world += (across * flutter) * 0.012 * weight * size * fade * _Flex.y;

    // Undergrowth leans away from the player walking through it.
    float3 away = world - _PH_GrassPush.xyz;
    away -= up * dot(away, up);
    float gap = length(away);
    float push = saturate(1 - gap / max(_PH_GrassPush.w * 1.4, 0.01)) * step(abs(dot(_PH_GrassPush.xyz - origin, up)), 3.5) * _Flex.x;
    world += (away / max(gap, 1e-3)) * push * 0.55 * weight - up * push * 0.25 * weight;

    o.positionWS = world;
    // The instance scale is uniform, so the matrix itself turns the normal.
    o.normalWS = normalize(mul((float3x3)m, n));
    o.shapeOS = p;
    o.normalOS = normalize(n);
    o.size = size;
    o.own = own;
    return o;
}

#endif
