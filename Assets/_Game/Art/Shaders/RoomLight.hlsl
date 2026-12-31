// Planet Harvest · light of the rooms of the orbital station, by place and not by material: whatever stands in a room
// (walls, tools, figures, vehicles on the stage) gets the light of its lamps instead of the sun, so nothing aboard looks
// cut out of another picture. Entered at the start of PlanetToonLightAnchored (PlanetToon.hlsl) while _PH_RoomOn is set;
// on the planet that is one comparison with a constant.
// The five boxes, the lamps and the mood of every room come from Station/RoomLightRules, pushed by Station/SpaceStationHub.
// A room has two bands of light under its ceiling (arrival: a ring) that light by direction and fall off towards the
// floor, a soft cool fill, and two extras: the lit niches of the tool room and the cone over the stage.
// Included by PlanetToon.hlsl (needs PlanetMaterial and PlanetDots); do not include it on its own.
#ifndef PLANET_HARVEST_ROOM_LIGHT_INCLUDED
#define PLANET_HARVEST_ROOM_LIGHT_INCLUDED

#define PH_ROOMS 5

float _PH_RoomOn;                   // 1 while somebody looks at the station from close by, else 0
float4x4 _PH_RoomSpace;             // world to station (rotation and place only)
float4 _PH_RoomLo[PH_ROOMS];        // xyz = lower corner (station space), w = lamps: 0 along x, 1 along z, 0.5 a ring
float4 _PH_RoomHi[PH_ROOMS];        // xyz = upper corner, w = distance of the lamps from the middle line
float4 _PH_RoomLamp[PH_ROOMS];      // rgb = light of the lamps (linear), a = brightness of glowing parts
float4 _PH_RoomFill[PH_ROOMS];      // rgb = fill (linear), a = light in the niches along the walls
float4 _PH_RoomSpot;                // xyz = stage (station space), w = radius of the cone at the floor, 0 = none
float4 _PH_RoomSpotLight;           // rgb = light of the cone (linear), a = height of its lamp above the stage
float4 _PH_RoomMore;                // x = share of the dot raster, y = metres over which rooms blend (the tunnels)

float3 PlanetRoomPoint(float3 positionWS) { return mul(_PH_RoomSpace, float4(positionWS, 1)).xyz; }

// 1 inside a box, falling to 0 over the length of a tunnel. RoomLightRules.Weight is the same rule.
float PlanetRoomWeight(int room, float3 p)
{
    float3 beyond = max(max(_PH_RoomLo[room].xyz - p, p - _PH_RoomHi[room].xyz), 0);
    return saturate(1 - length(beyond) / max(_PH_RoomMore.y, 0.01));
}

// Brightness of glowing parts at this place (the cupola goes dark while the planet is unveiled); 1 outside the rooms.
half PlanetRoomGlow(float3 positionWS)
{
    if (_PH_RoomOn < 0.5) return 1;
    float3 p = PlanetRoomPoint(positionWS);
    float sum = 0, glow = 0;
    for (int room = 0; room < PH_ROOMS; room++)
    {
        float weight = PlanetRoomWeight(room, p);
        sum += weight;
        glow += weight * _PH_RoomLamp[room].a;
    }
    return sum > 1e-3 ? (half)(glow / sum) : 1.0h;
}

// Light of one room: x = both bands, y = niches; toLamp gathers the direction to them.
float2 PlanetRoomLamps(int room, float3 p, float3 n, inout float3 toLamp)
{
    float3 lo = _PH_RoomLo[room].xyz, hi = _PH_RoomHi[room].xyz;
    float2 beside = p.xz - (lo.xz + hi.xz) * 0.5;
    float along = _PH_RoomLo[room].w;
    // Direction across the lamps: the light is worked out in the plane of that direction and the height.
    float2 across = along > 0.75 ? float2(1, 0) : along < 0.25 ? float2(0, 1) : beside / max(length(beside), 0.05);
    float lateral = dot(beside, across), facing = dot(n.xz, across);
    float height = hi.y - lo.y;
    float falloff = 1.6 / (height * height);
    // Faces that look along the lamps (end walls) see them at an angle all the way down the room.
    float ends = saturate(1 - facing * facing - n.y * n.y) * 0.6;
    float light = 0;
    for (int side = -1; side <= 1; side += 2)
    {
        float2 to = float2(side * _PH_RoomHi[room].w - lateral, hi.y - 0.2 - p.y);
        float square = dot(to, to);
        to /= sqrt(max(square, 1e-4));
        float band = saturate((facing * to.x + n.y * to.y + ends) * 0.8 + 0.2) / (1 + falloff * square);
        light += band;
        toLamp += float3(across.x * to.x, to.y, across.y * to.x) * band;
    }
    // Niches: light tubes at both sides of every tool, on what stands in front of the walls between shelf and lintel.
    float halfWidth = dot((hi.xz - lo.xz) * 0.5, abs(across));
    float niche = smoothstep(halfWidth - 1.0, halfWidth - 0.6, abs(lateral))
        * smoothstep(0.70, 0.95, p.y - lo.y) * (1 - smoothstep(1.95, 2.25, p.y - lo.y))
        * saturate(0.75 - 0.35 * facing * sign(lateral));
    return float2(light, niche);
}

// The light of the rooms on a surface. Returns 0 outside every room (the caller goes on with the sun).
half PlanetRoomLight(PlanetMaterial m, float3 positionWS, half3 normalWS, half2 ssao, PlanetDotAnchor anchor, half shine, out half3 color)
{
    color = 0;
    float3 p = PlanetRoomPoint(positionWS);
    float3 n = mul((float3x3)_PH_RoomSpace, (float3)normalWS);
    float sum = 0, direct = 0;
    float3 lamp = 0, fill = 0, white = 0, toLamp = float3(0, 1e-3, 0);
    for (int room = 0; room < PH_ROOMS; room++)
    {
        float weight = PlanetRoomWeight(room, p);
        UNITY_BRANCH
        if (weight > 0)
        {
            float2 lamps = PlanetRoomLamps(room, p, n, toLamp);
            float level = lamps.x + lamps.y * _PH_RoomFill[room].a;
            sum += weight;
            direct += weight * level;
            lamp += weight * level * _PH_RoomLamp[room].rgb;
            fill += weight * _PH_RoomFill[room].rgb;
            white += weight * _PH_RoomLamp[room].rgb;
        }
    }
    if (sum <= 1e-3) return 0;
    float share = 1 / sum;
    direct *= share; lamp *= share; fill *= share; white *= share;

    // Cone over the stage: narrow at the lamp, full width at the floor.
    float3 fromStage = p - _PH_RoomSpot.xyz;
    float down = saturate(1 - fromStage.y / max(_PH_RoomSpotLight.a, 0.1));
    float reach = _PH_RoomSpot.w * (0.45 + 0.55 * down);
    float cone = (1 - smoothstep(reach * 0.8, reach * 1.2 + 1e-3, length(fromStage.xz))) * saturate(n.y * 0.65 + 0.35);
    lamp += cone * _PH_RoomSpotLight.rgb;
    direct += cone * 0.5;

    half occlusion = m.occlusion * ssao.x;
    half3 albedo = m.albedo;
    color = albedo * ((half3)fill * lerp(0.45h, 1.0h, occlusion) + (half3)lamp * lerp(0.5h, 1.0h, occlusion * ssao.y));
    if (m.specular > 0.001h)
    {
        float3 view = SafeNormalize(mul((float3x3)_PH_RoomSpace, (float3)GetWorldSpaceViewDir(positionWS)));
        half nh = (half)saturate(dot(n, SafeNormalize(SafeNormalize(toLamp) + view)));
        half power = exp2(3 + m.smoothness * 8);
        half highlight = pow(nh, power) * (power + 2) / 8;
        highlight = smoothstep(0.08h, 0.6h, highlight) * 0.7h + highlight * 0.08h;
        color += lerp(half3(1, 1, 1), albedo * 1.4h + 0.1h, m.metallic) * (half3)white * highlight * m.specular * occlusion * shine;
        // The room mirrored in metal and glass: lamps above, dim below.
        float3 r = reflect(-view, n);
        half3 env = lerp((half3)fill * 0.6h, (half3)white * 1.1h, (half)smoothstep(-0.2, 0.9, r.y));
        half fres = pow(1 - (half)saturate(dot(n, view)), 3);
        color += env * lerp(albedo, half3(1, 1, 1), 1 - m.metallic) * m.specular * (m.metallic * 0.55h + fres * 0.30h) * occlusion * shine;
    }
    UNITY_BRANCH
    if (_PH_Dots.w > 0.001 && _PH_RoomMore.x > 0.001 && m.raster > 0.001h)
    {
        // Dots where little of the lamps arrives and in corners, as outside, but fewer.
        half inForm = (half)saturate(1 - direct * 1.15) * _PH_DotsShade.z;
        half inContact = saturate((1 - occlusion) * 1.6h) * _PH_DotsAxis.z;
        half darkness = 1 - (1 - saturate(inForm)) * (1 - inContact);
        half dots = PlanetDots(anchor, positionWS, darkness) * m.raster * (half)_PH_RoomMore.x;
        color = lerp(color, color * _PH_DotColor.rgb, dots);
    }
    return 1;
}

#endif
