// Planet Harvest · Open space as one sees it aboard the station (space branch of Resources/EarthSky.shader): nearly black, round
// stars of many sizes and colours, the band of the galaxy, and a small sun that is far brighter than the screen (its glow is
// the bloom of the picture). Directions are world directions: the sky stands still while the station flies.
// Plain functions without out-parameters.
#ifndef PLANET_HARVEST_SPACE_SKY_INCLUDED
#define PLANET_HARVEST_SPACE_SKY_INCLUDED

float3 SsHash(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yxx) * p.zyx);
}

float SsNoise(float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(SsHash(i).x, SsHash(i + float3(1, 0, 0)).x, f.x), lerp(SsHash(i + float3(0, 1, 0)).x, SsHash(i + float3(1, 1, 0)).x, f.x), f.y),
                lerp(lerp(SsHash(i + float3(0, 0, 1)).x, SsHash(i + float3(1, 0, 1)).x, f.x), lerp(SsHash(i + float3(0, 1, 1)).x, SsHash(i + float3(1, 1, 1)).x, f.x), f.y), f.z);
}

// Stars of one layer: the six faces of a cube in `grid` x `grid` fields, at most one star in each, never cut by its border.
//   crowd = share of the fields that hold a star, size = radius of the smallest (radians), pixel = radians a pixel covers
float3 SsStars(float3 d, float grid, float crowd, float size, float pixel, float salt)
{
    float3 a = abs(d);
    float face = 0;
    float2 uv = float2(0, 0);
    if (a.x >= a.y && a.x >= a.z) { face = d.x > 0.0 ? 1.0 : 2.0; uv = d.yz / a.x; }
    else if (a.y >= a.z) { face = d.y > 0.0 ? 3.0 : 4.0; uv = d.zx / a.y; }
    else { face = d.z > 0.0 ? 5.0 : 6.0; uv = d.xy / a.z; }
    float2 field = floor((uv * 0.5 + 0.5) * grid);
    float3 dice = SsHash(float3(field, face * 17.0 + salt)), more = SsHash(float3(field + 131.0, face * 29.0 + salt));
    if (dice.z > crowd) return float3(0, 0, 0);
    float2 at = ((field + 0.5 + (dice.xy - 0.5) * 0.6) / grid) * 2.0 - 1.0;
    float3 star = face < 1.5 ? float3(1.0, at.x, at.y) : face < 2.5 ? float3(-1.0, at.x, at.y) : face < 3.5 ? float3(at.y, 1.0, at.x)
        : face < 4.5 ? float3(at.y, -1.0, at.x) : face < 5.5 ? float3(at.x, at.y, 1.0) : float3(at.x, at.y, -1.0);
    // Few bright ones among many faint ones; a bright star is also a little larger.
    float bright = pow(more.x, 9.0);
    float radius = size * (1.0 + 1.1 * bright), drawn = max(radius, pixel * 0.75);
    float off = length(d - normalize(star)) / drawn;
    // Smaller than a pixel it gets fainter instead of flickering.
    float light = exp(-off * off * 1.8) * (0.05 + 1.5 * bright) * (radius * radius) / (drawn * drawn);
    float3 tint = lerp(float3(1.0, 0.70, 0.44), float3(0.62, 0.76, 1.0), smoothstep(0.15, 0.85, more.y));
    return lerp(float3(1, 1, 1), tint, 0.75) * light;
}

float3 SpaceSky(float3 d, float3 sun, float pixel)
{
    // The band: brighter and warmer towards its middle, cut by dark clouds of dust.
    float3 pole = normalize(float3(0.42, 0.55, -0.72)), middle = normalize(cross(pole, float3(0.2, 1.0, 0.3)));
    float away = dot(d, pole);
    float mist = SsNoise(d * 5.0) * 0.5 + SsNoise(d * 11.0 + 3.0) * 0.28 + SsNoise(d * 26.0 + 7.0) * 0.14 + SsNoise(d * 61.0 + 9.0) * 0.08;
    float band = exp(-away * away * 26.0), heart = 0.45 + 0.55 * smoothstep(-0.4, 1.0, dot(d, middle));
    float dust = smoothstep(0.46, 0.68, mist + 0.12 * exp(-away * away * 420.0));
    float milk = band * heart * (0.35 + 1.1 * mist) * (1.0 - 0.8 * dust * exp(-away * away * 90.0));
    float3 light = float3(0.0008, 0.0009, 0.0018) + lerp(float3(0.012, 0.016, 0.030), float3(0.034, 0.028, 0.026), heart * band) * milk;
    float crowd = 0.35 + 1.5 * milk;
    light += SsStars(d, 20.0, 0.30, 0.00085, pixel, 1.0) * 2.4;
    light += SsStars(d, 64.0, 0.22 * crowd, 0.00062, pixel, 5.0) * 1.1;
    light += SsStars(d, 170.0, 0.26 * crowd, 0.00046, pixel, 9.0) * 0.55;
    // The sun: half a degree across, with a narrow corona. The cross product keeps the small angle exact.
    float apart = length(cross(d, sun)), before = step(0.0, dot(d, sun));
    light += before * (float3(26.0, 23.5, 19.0) * (1.0 - smoothstep(0.0086, 0.0104, apart))
        + float3(1.0, 0.86, 0.66) * (0.55 * exp(-apart * 55.0) + 0.016 * exp(-apart * 8.0)));
    return light;
}

#endif
