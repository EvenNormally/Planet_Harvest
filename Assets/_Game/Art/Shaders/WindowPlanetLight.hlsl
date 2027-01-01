// Planet Harvest · Light on the planet in the windows of the station: ground and sea, clouds, and the air round it
// (Resources/WindowPlanet.shader, WindowPlanetClouds.shader, WindowPlanetHalo.shader). All directions and lengths are in the
// planet's own space (metres, centre = origin); the sun shines from _MainLightPosition, turned into that space.
// Plain functions without out-parameters; the callers sample the maps (Resources/PlanetSurfaceBake.shader).
#ifndef PLANET_HARVEST_WINDOW_LIGHT_INCLUDED
#define PLANET_HARVEST_WINDOW_LIGHT_INCLUDED

float WpHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float WpNoise(float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(WpHash(i), WpHash(i + float3(1, 0, 0)), f.x), lerp(WpHash(i + float3(0, 1, 0)), WpHash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(WpHash(i + float3(0, 0, 1)), WpHash(i + float3(1, 0, 1)), f.x), lerp(WpHash(i + float3(0, 1, 1)), WpHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

float3 WpRotateZ(float3 v, float angle)
{
    float s = sin(angle), c = cos(angle);
    return float3(v.x * c - v.y * s, v.x * s + v.y * c, v.z);
}

// Colour of the sun where it stands `height` (sine) over the horizon: white by day, orange low, gone below.
float3 WpSunlight(float height)
{
    float way = 0.10 / max(height + 0.085, 0.012);
    return exp(-float3(0.16, 0.42, 1.05) * way) * smoothstep(-0.055, 0.035, height) * 1.28;
}

// Ground and sea. colour = map (rgb linear, a water), relief = normal of the map in planet space, hollow = 0.5 on flat
// ground, cloud = density of the clouds between here and the sun.
//   sunColour  colour times strength of the sun
//   look       x steepness of the relief, y night light, z strength of the lights, w sun on the water
float3 WpGround(float3 place, float3 up, float3 view, float3 sun, float4 colour, float3 relief, float hollow, float3 lights, float cloud,
    float3 sunColour, float4 look)
{
    float height = dot(up, sun), water = smoothstep(0.35, 0.65, colour.a);
    // Slopes count more than they are: from this far away nothing else tells a mountain from a stain.
    float3 slope = relief - up * dot(relief, up);
    float3 ground = normalize(up + slope * look.x);
    // The maps know one colour per direction, so a wall would smear it from top to bottom: beds of rock lie on it instead.
    float wall = 1.0 - smoothstep(0.42, 0.78, dot(relief, up));
    float3 stone = float3(place + up * (length(place) * 1.6));
    colour.rgb *= lerp(1.0, 0.55 + 0.95 * WpNoise(stone / 3.1) * (0.65 + 0.7 * WpNoise(stone / 1.2)), wall);
    float3 direct = WpSunlight(height) * sunColour * (1.0 - 0.72 * cloud);
    float facing = saturate(dot(ground, sun));
    // Under a high sun the slopes still differ a little, by how much sky they see.
    float sky = saturate(0.55 + 0.45 * dot(ground, up)) * lerp(0.62, 1.12, saturate(hollow));
    float day = smoothstep(-0.10, 0.22, height);
    float3 land = colour.rgb * (direct * facing * lerp(0.80, 1.06, saturate(hollow)) + float3(0.10, 0.15, 0.24) * (day * sky));

    // The sea: dark, brighter towards the rim where it mirrors the sky, and the sun broken by the waves.
    float3 lit = land;
    if (water > 0.001)
    {
        float3 at = place;
        float3 wave = float3(WpNoise(at / 7.0), WpNoise(at / 7.0 + 31.0), WpNoise(at / 7.0 + 67.0)) - 0.5
            + (float3(WpNoise(at / 2.3), WpNoise(at / 2.3 + 31.0), WpNoise(at / 2.3 + 67.0)) - 0.5) * 0.8;
        float3 surface = normalize(up + wave * 0.085);
        float3 middle = normalize(sun + view);
        float mirror = saturate(dot(surface, middle)), calm = saturate(dot(up, middle));
        float glint = pow(mirror, 420.0) * 2.6 + pow(mirror, 90.0) * 0.55 + pow(calm, 22.0) * 0.10;
        float grazing = pow(1.0 - saturate(dot(up, view)), 5.0);
        float3 sea = colour.rgb * (direct * saturate(height) * 0.95 + float3(0.08, 0.12, 0.20) * day);
        sea += float3(0.16, 0.30, 0.55) * (day * (0.010 + 0.40 * grazing));
        sea += direct * glint * look.w * (0.35 + 0.65 * saturate(height * 3.0));
        lit = lerp(land, sea, water);
    }
    // Night: hardly more than a shape, and what shines by itself.
    float night = 1.0 - smoothstep(-0.12, 0.05, height);
    lit += colour.rgb * float3(0.55, 0.72, 1.0) * (look.y * (0.5 + 0.5 * saturate(dot(ground, up))));
    lit += lights * (look.z * night * (1.0 - 0.6 * cloud));
    return lit;
}

// Light of the clouds, premultiplied. density = here, ahead = a little nearer to the sun: what lies there shades this place.
float4 WpClouds(float3 up, float3 view, float3 sun, float density, float ahead, float3 sunColour, float opacity)
{
    float height = dot(up, sun);
    float shade = saturate(1.0 - (ahead - density * 0.55) * 0.75);
    float3 direct = WpSunlight(height + 0.045) * sunColour * lerp(0.42, 1.0, shade) * (0.30 + 0.70 * saturate(height * 1.6 + 0.12));
    float3 light = direct * 0.86 + float3(0.10, 0.14, 0.22) * smoothstep(-0.10, 0.25, height) + float3(0.0035, 0.0048, 0.0080);
    float alpha = saturate(density * opacity);
    // At the rim the layer is seen edge-on: it dissolves into the air there instead of drawing a white line.
    alpha *= smoothstep(0.02, 0.30, dot(up, view));
    return float4(light * alpha, alpha);
}

// The air along the line of sight, premultiplied: eight samples between its outer edge and what is seen, `reach` metres away
// (ground, cloud). Mountains stand out of the air, so everything solid takes its share in its own pass and the shell round
// the planet only draws what lies before empty space (reach below 0: up to the mean ground or the far edge).
//   shell  x radius of the ground, y radius of the air's edge, z strength, w height scale as a share of the thickness
float4 WpAir(float3 eye, float3 along, float reach, float3 sun, float3 sunColour, float4 shell, float3 blue)
{
    float b = dot(eye, along), c = dot(eye, eye), outer = b * b - (c - shell.y * shell.y);
    if (outer <= 0.0) return float4(0, 0, 0, 0);
    outer = sqrt(outer);
    float from = max(-b - outer, 0.0), till = -b + outer, inner = b * b - (c - shell.x * shell.x);
    if (reach >= 0.0) till = min(till, reach);
    else if (inner > 0.0) till = min(till, -b - sqrt(inner));
    if (till <= from) return float4(0, 0, 0, 0);
    float thickness = shell.y - shell.x, part = (till - from) / 8.0, amount = 0;
    float3 light = float3(0, 0, 0);
    for (int i = 0; i < 8; i++)
    {
        float3 p = eye + along * (from + (float(i) + 0.5) * part);
        float radius = length(p), over = saturate((radius - shell.x) / thickness);
        // Fades to nothing at its outer edge, so the shell has no rim.
        float density = exp(-over / shell.w) * (1.0 - over) * part / thickness;
        // The air inside a pit does not count: a deep hole would fill with haze and read as a pale lake.
        density *= saturate(1.0 + (radius - shell.x) / (thickness * 0.12));
        amount += density;
        // Higher air still has the sun when it has set below: orange underneath, blue above.
        light += WpSunlight(dot(p, sun) / radius + over * 0.42) * density;
    }
    float towards = saturate(dot(along, sun));
    // Blue all round, and warm into the eye where the sun stands behind the rim.
    float3 colour = light * (blue * 1.45 + float3(1.0, 0.66, 0.40) * (0.30 * pow(towards, 10.0) + 1.6 * pow(towards, 90.0)));
    colour += blue * float3(0.55, 1.0, 0.9) * (amount * 0.004);
    float veil = 1.0 - exp(-amount * shell.z);
    return float4(colour * sunColour * (veil / max(amount, 1e-5)), veil * 0.70);
}

#endif
