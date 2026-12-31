// Planet Harvest · The ground of the planet in the windows of the station, per pixel (Resources/PlanetSurfaceBake.shader bakes
// it into cube maps, Art/PlanetSurfaceMaps.cs feeds it). Everything is read from the baked world the game itself stands on:
// heights, biomes and basins (grids of 641 x 641 per cube face), the depth of what was dug (grid of Art/PlanetGlobe) and
// the present water lines. Colours come as linear uniforms from Art/GlobeMath; none is written down here.
// Kept to plain functions without out-parameters.
#ifndef PLANET_HARVEST_SURFACE_INCLUDED
#define PLANET_HARVEST_SURFACE_INCLUDED

// Real loops: unrolled by the compiler of D3D11 the bake would grow to a hundred thousand instructions.
#ifdef UNITY_LOOP
#define PS_LOOP UNITY_LOOP
#else
#define PS_LOOP
#endif

#define PS_BIOMES 10
#define PS_BODIES 32
#define PS_LAMPS 64

TEXTURE2D_ARRAY(_PlanetHeights);   // x = (height - floor) * scale as 16 bit
TEXTURE2D_ARRAY(_PlanetBiomes);    // biome index as 8 bit
TEXTURE2D_ARRAY(_PlanetBasins);    // 0 = no water body, else index into _Body as 8 bit
TEXTURE2D_ARRAY(_PlanetDug);       // metres dug, grid of the globe with a border of one sample

float4 _Planet;                    // x radius (m), y cells per face edge of the baked grids, z the same of the dug grid
float4 _HeightCode;                // x metres per full 16-bit range, y lowest height (m)
float4 _Body[PS_BODIES];           // x water line now, y untouched water line (m over the radius), z 0 sea, 1 tarn, 2 lake
float4 _GroundLow[PS_BIOMES], _GroundHigh[PS_BIOMES];
float4 _Rock[8];                   // top and bottom colour of the four strata
float4 _Water[6];                  // shallow and deep colour of sea, tarn and lake
float4 _Cliff[2];
float4 _LampAt[PS_LAMPS];          // xyz direction, w reach (m); lights of the player's own base
float4 _LampColour[PS_LAMPS];
float4 _LampCount;

// ------------------------------------------------------------------ noise

float3 PsHash3(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yxx) * p.zyx);
}

float PsHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float PsNoise(float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(PsHash(i), PsHash(i + float3(1, 0, 0)), f.x), lerp(PsHash(i + float3(0, 1, 0)), PsHash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(PsHash(i + float3(0, 0, 1)), PsHash(i + float3(1, 0, 1)), f.x), lerp(PsHash(i + float3(0, 1, 1)), PsHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

float3 PsNoise3(float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(PsHash3(i), PsHash3(i + float3(1, 0, 0)), f.x), lerp(PsHash3(i + float3(0, 1, 0)), PsHash3(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(PsHash3(i + float3(0, 0, 1)), PsHash3(i + float3(1, 0, 1)), f.x), lerp(PsHash3(i + float3(0, 1, 1)), PsHash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

// Turned from octave to octave, so the lattice of the noise never shows as straight lines.
float3 PsTurn(float3 p) { return float3(0.36 * p.x + 0.48 * p.y - 0.80 * p.z, -0.80 * p.x + 0.60 * p.y, 0.48 * p.x + 0.64 * p.y + 0.60 * p.z); }

float PsFbm(float3 p, int octaves)
{
    float sum = 0, weight = 0.5, all = 0;
    PS_LOOP for (int k = 0; k < octaves; k++)
    {
        sum += PsNoise(p) * weight;
        all += weight;
        weight *= 0.5;
        p = PsTurn(p) * 2.03 + 17.1;
    }
    return sum / all;
}

// Sharp crests between soft valleys (0..1).
float PsRidges(float3 p, int octaves)
{
    float sum = 0, weight = 0.5, all = 0;
    PS_LOOP for (int k = 0; k < octaves; k++)
    {
        float r = 1.0 - abs(PsNoise(p) * 2.0 - 1.0);
        sum += r * r * weight;
        all += weight;
        weight *= 0.5;
        p = PsTurn(p) * 2.1 + 5.3;
    }
    return sum / all;
}

// x = distance to the nearest seed, y = distance to the border of the cell, z = random number of the cell.
float3 PsCells(float3 p)
{
    float3 whole = floor(p), f = p - whole;
    float nearest = 8.0, second = 8.0, id = 0;
    PS_LOOP for (int z = -1; z <= 1; z++)
    PS_LOOP for (int y = -1; y <= 1; y++)
    PS_LOOP for (int x = -1; x <= 1; x++)
    {
        float3 g = float3(x, y, z);
        float3 h = PsHash3(whole + g);
        float3 r = g + h - f;
        float d = dot(r, r);
        if (d < nearest) { second = nearest; nearest = d; id = h.z; }
        else if (d < second) second = d;
    }
    nearest = sqrt(nearest);
    return float3(nearest, sqrt(second) - nearest, id);
}

// ------------------------------------------------------------------ cube faces

// Direction of a place of a cube map: face in the order of CubemapFace, st = texel / size as the memory holds it (row 0
// first). That is the layout every graphics API samples by, and SV_Position names the same texel on all of them (first row
// at the top or at the bottom, wherever the API puts it), so no platform needs a flip.
float3 PsCubeDirection(int face, float2 st)
{
    float2 c = st * 2.0 - 1.0;
    float3 d = float3(-c.x, -c.y, -1.0);
    if (face == 0) d = float3(1.0, -c.y, -c.x);
    else if (face == 1) d = float3(-1.0, -c.y, c.x);
    else if (face == 2) d = float3(c.x, 1.0, c.y);
    else if (face == 3) d = float3(c.x, -1.0, -c.y);
    else if (face == 4) d = float3(c.x, -c.y, 1.0);
    return normalize(d);
}

// Face (z) and grid coordinates 0..size (xy) of a direction in the grids of the baked world: BakedWorld.Project.
float3 PsLocate(float3 n, float size)
{
    float3 a = abs(n);
    float face = 0;
    float2 uv = float2(0, 0);
    if (a.x >= a.y && a.x >= a.z)
    {
        face = n.x >= 0.0 ? 0.0 : 1.0;
        uv = float2(n.x >= 0.0 ? n.z : -n.z, n.y) / a.x;
    }
    else if (a.y >= a.z)
    {
        face = n.y >= 0.0 ? 2.0 : 3.0;
        uv = float2(n.x, n.y >= 0.0 ? n.z : -n.z) / a.y;
    }
    else
    {
        face = n.z >= 0.0 ? 4.0 : 5.0;
        uv = float2(n.z >= 0.0 ? -n.x : n.x, n.y) / a.z;
    }
    float2 at = (atan(uv) * (4.0 / 3.14159265) + 1.0) * 0.5 * size;
    return float3(clamp(at, float2(0, 0), float2(size, size)), face);
}

// ------------------------------------------------------------------ what the world says

float PsHeight(float3 n)
{
    float3 at = PsLocate(n, _Planet.y);
    float2 whole = min(floor(at.xy), float2(_Planet.y - 1.0, _Planet.y - 1.0)), f = at.xy - whole;
    int2 i = int2(whole);
    int face = int(at.z);
    float a = LOAD_TEXTURE2D_ARRAY(_PlanetHeights, i, face).r, b = LOAD_TEXTURE2D_ARRAY(_PlanetHeights, i + int2(1, 0), face).r;
    float c = LOAD_TEXTURE2D_ARRAY(_PlanetHeights, i + int2(0, 1), face).r, d = LOAD_TEXTURE2D_ARRAY(_PlanetHeights, i + int2(1, 1), face).r;
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y) * _HeightCode.x + _HeightCode.y;
}

// Metres dug. The rim is frayed by two metres: its grid is coarse, and nobody digs along straight lines.
float PsDug(float3 n)
{
    float3 p = n * _Planet.x;
    float3 frayed = normalize(p + (PsNoise3(p / 5.0) - 0.5) * 4.0 + (PsNoise3(p / 1.7) - 0.5) * 1.2);
    float3 at = PsLocate(frayed, _Planet.z);
    float2 whole = min(floor(at.xy), float2(_Planet.z - 1.0, _Planet.z - 1.0)), f = at.xy - whole;
    int2 i = int2(whole) + int2(1, 1);
    int face = int(at.z);
    float a = LOAD_TEXTURE2D_ARRAY(_PlanetDug, i, face).r, b = LOAD_TEXTURE2D_ARRAY(_PlanetDug, i + int2(1, 0), face).r;
    float c = LOAD_TEXTURE2D_ARRAY(_PlanetDug, i + int2(0, 1), face).r, d = LOAD_TEXTURE2D_ARRAY(_PlanetDug, i + int2(1, 1), face).r;
    return max(lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y), 0.0);
}

// x water line now, y untouched water line, z kind; far below everything where no body lies.
float4 PsBody(float3 n)
{
    float3 at = PsLocate(n, _Planet.y);
    int index = int(LOAD_TEXTURE2D_ARRAY(_PlanetBasins, int2(at.xy + 0.5), int(at.z)).r * 255.0 + 0.5);
    return _Body[min(index, PS_BODIES - 1)];
}

// The four biomes round a place and their shares. The place itself is displaced by up to a dozen metres, in patches down to
// the size of a tree: the borders of the world's grid are smooth arcs, and nature has none.
struct PsBiomes { int4 id; float4 share; };
PsBiomes PsBiomesAt(float3 n)
{
    float3 p = n * _Planet.x;
    float3 way = (PsNoise3(p / 46.0) - 0.5) * 34.0 + (PsNoise3(p / 15.0 + 3.7) - 0.5) * 22.0 + (PsNoise3(p / 5.6 + 9.1) - 0.5) * 11.0
        + (PsNoise3(p / 2.1 + 1.3) - 0.5) * 4.5;
    float3 at = PsLocate(normalize(p + way), _Planet.y);
    float2 whole = min(floor(at.xy), float2(_Planet.y - 1.0, _Planet.y - 1.0)), f = at.xy - whole;
    int2 i = int2(whole);
    int face = int(at.z);
    PsBiomes found;
    found.id = int4(int(LOAD_TEXTURE2D_ARRAY(_PlanetBiomes, i, face).r * 255.0 + 0.5),
        int(LOAD_TEXTURE2D_ARRAY(_PlanetBiomes, i + int2(1, 0), face).r * 255.0 + 0.5),
        int(LOAD_TEXTURE2D_ARRAY(_PlanetBiomes, i + int2(0, 1), face).r * 255.0 + 0.5),
        int(LOAD_TEXTURE2D_ARRAY(_PlanetBiomes, i + int2(1, 1), face).r * 255.0 + 0.5));
    found.share = float4((1.0 - f.x) * (1.0 - f.y), f.x * (1.0 - f.y), (1.0 - f.x) * f.y, f.x * f.y);
    return found;
}

// ------------------------------------------------------------------ what grows and lies there

// The values are those of Planets/SurfaceBiome.
#define PS_MEADOW 0
#define PS_HIGHLAND 1
#define PS_MUSHROOM 2
#define PS_ROCKFIELD 3
#define PS_SHORE 4
#define PS_CRYSTAL 5
#define PS_MARSH 6
#define PS_JUNGLE 7
#define PS_SPORE 8
#define PS_FOREST 9

bool PsIsForest(int biome) { return biome == PS_MUSHROOM || biome >= PS_MARSH; }

// Patterns of a place: crown (0 gap .. 1 top of a tree), its random tone, ridges, joint of the plates of the steppe.
struct PsPattern { float crown; float tree; float ridge; float joint; float plate; float dune; };
PsPattern PsPatternAt(float3 p, bool4 wanted)
{
    PsPattern s;
    s.crown = 0.5; s.tree = 0.5; s.ridge = 0.5; s.joint = 0; s.plate = 0.5; s.dune = 0.5;
    if (wanted.x)
    {
        // Tall trees between smaller ones, in clumps.
        float3 tall = PsCells(p / 3.5), under = PsCells(p / 1.7 + 31.0);
        float tallTop = saturate(1.15 - tall.x * 1.5), underTop = saturate(1.1 - under.x * 1.5) * 0.7;
        s.crown = max(tallTop, underTop);
        s.tree = tallTop > underTop ? tall.z : under.z;
    }
    if (wanted.y) s.ridge = PsRidges(p / 21.0, 5);
    if (wanted.z)
    {
        float3 plates = PsCells(p / 6.4 + (PsNoise3(p / 3.0) - 0.5) * 0.6), chips = PsCells(p / 2.3 + 7.0);
        s.joint = max(1.0 - smoothstep(0.015, 0.075, plates.y), (1.0 - smoothstep(0.02, 0.09, chips.y)) * 0.45);
        s.plate = plates.z * 0.65 + chips.z * 0.35;
    }
    if (wanted.w) s.dune = 0.5 + 0.5 * sin((p.x * 0.7 + p.y * 0.4 + p.z * 0.6) * 1.9 + PsFbm(p / 9.0, 3) * 14.0);
    return s;
}

bool4 PsWanted(PsBiomes b)
{
    bool4 w = bool4(false, false, false, false);
    PS_LOOP for (int k = 0; k < 4; k++)
    {
        int id = b.id[k];
        if (PsIsForest(id)) w.x = true;
        else if (id == PS_HIGHLAND || id == PS_ROCKFIELD || id == PS_MEADOW) w.y = true;
        else if (id == PS_CRYSTAL) w.z = true;
        else w.w = true;
    }
    return w;
}

// Open water between the trees of the marsh (0..1).
float PsPools(float3 p) { return smoothstep(0.57, 0.62, PsNoise(p / 9.0) * 0.6 + PsNoise(p / 3.4 + 5.0) * 0.4); }

// Metres the things of a biome stand over the ground.
float PsRaised(int biome, PsPattern s, float pools)
{
    if (biome == PS_MARSH) return s.crown * 1.0 * (1.0 - pools);
    if (PsIsForest(biome)) return s.crown * 1.5;
    if (biome == PS_HIGHLAND) return s.ridge * 4.2;
    if (biome == PS_ROCKFIELD) return s.ridge * 5.0;
    if (biome == PS_MEADOW) return s.ridge * 1.2;
    if (biome == PS_CRYSTAL) return s.plate * 0.7 - s.joint * 0.4;
    return s.dune * 0.07;
}

float3 PsGroundColour(int biome, float tone, float broad, float height, PsPattern s, float pools)
{
    biome = min(biome, PS_BIOMES - 1);
    float3 colour = lerp(_GroundLow[biome].rgb, _GroundHigh[biome].rgb, tone);
    if (PsIsForest(biome))
    {
        // Shade between the crowns, every tree its own green.
        colour *= lerp(0.42, 1.18, s.crown) * (0.78 + 0.44 * s.tree);
        if (biome == PS_MARSH) colour = lerp(colour, _Water[5].rgb * 0.8, pools * 0.85);
    }
    else if (biome == PS_HIGHLAND || biome == PS_ROCKFIELD)
    {
        // Bare crests, growth in the gullies; the higher, the barer.
        float bare = smoothstep(0.40, 0.72, s.ridge + (broad - 0.5) * 0.5 + 0.22 * smoothstep(14.0, 46.0, height)) * (biome == PS_ROCKFIELD ? 0.85 : 0.75);
        colour = lerp(colour * lerp(0.72, 1.08, s.ridge), lerp(_Cliff[0].rgb, _Cliff[1].rgb, s.ridge), bare);
    }
    else if (biome == PS_CRYSTAL) colour *= (0.80 + 0.34 * s.plate) * (1.0 - 0.22 * s.joint) * (0.82 + 0.36 * broad);
    else if (biome == PS_MEADOW)
    {
        // Copses and dry patches.
        float copse = smoothstep(0.50, 0.60, s.ridge * 0.4 + broad * 0.6), dry = 1.0 - smoothstep(0.34, 0.52, broad);
        colour = lerp(colour * lerp(0.74, 1.1, s.ridge), _GroundLow[PS_FOREST].rgb * 1.6, copse * 0.75);
        colour = lerp(colour, _GroundLow[PS_SHORE].rgb * 0.55, dry * 0.35);
    }
    else colour *= 0.95 + 0.08 * s.dune;
    return colour;
}

// Bare rock at a depth, layer by layer: GlobeMath.Rock.
float3 PsRock(float depth)
{
    if (depth < 4.0) return lerp(_Rock[0].rgb, _Rock[1].rgb, saturate(depth / 3.5));
    if (depth < 13.0) return lerp(_Rock[2].rgb, _Rock[3].rgb, (depth - 4.0) / 9.0);
    if (depth < 40.0) return lerp(_Rock[4].rgb, _Rock[5].rgb, (depth - 13.0) / 27.0);
    return lerp(_Rock[6].rgb, _Rock[7].rgb, saturate((depth - 40.0) / 70.0));
}

float3 PsSide(float3 n) { return normalize(cross(abs(n.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0), n)); }

// ------------------------------------------------------------------ the maps

// Colours are stored as square roots (PsStore): eight bits are enough for dark ones that way, and no graphics API has to
// convert anything.
float4 PsStore(float4 colour) { return float4(sqrt(saturate(colour.rgb)), colour.a); }

// rgb = colour of land or water (linear), a = water (0 land .. 1 water). texel = metres a texel covers.
float4 PsBakeAlbedo(float3 n, float texel)
{
    float3 p = n * _Planet.x, side = PsSide(n), along = cross(n, side);
    float dug = PsDug(n), height = PsHeight(n) - dug;
    float reach = max(texel, 0.9), step1 = reach / _Planet.x;
    float2 slope = float2(PsHeight(normalize(n + side * step1)) - PsHeight(normalize(n - side * step1)),
        PsHeight(normalize(n + along * step1)) - PsHeight(normalize(n - along * step1))) / (2.0 * reach);
    float steep = length(slope), upright = rsqrt(1.0 + steep * steep);
    float broad = PsFbm(p / 34.0, 4), fine = PsNoise(p / 1.3);

    float4 body = PsBody(n);
    float depth = body.x - height;

    PsBiomes biomes = PsBiomesAt(n);
    PsPattern pattern = PsPatternAt(p, PsWanted(biomes));
    float pools = PsPools(p);
    float tone = saturate(0.35 + height / 40.0 + (broad - 0.5) * 1.1);
    float3 land = float3(0, 0, 0);
    PS_LOOP for (int k = 0; k < 4; k++)
        if (biomes.share[k] > 0.0) land += PsGroundColour(biomes.id[k], tone, broad, height, pattern, pools) * biomes.share[k];

    // The beach follows the water line of the untouched planet, and what the sea has left behind lies dark and damp.
    float over = height - body.y;
    float sandy = 1.0 - smoothstep(0.5, 1.5, over + (broad - 0.5) * 1.2 + (fine - 0.5) * 0.5);
    float3 sand = lerp(_GroundLow[PS_SHORE].rgb, _GroundHigh[PS_SHORE].rgb, saturate(0.3 + broad * 0.8)) * (0.92 + 0.14 * fine);
    float left = smoothstep(0.4, 5.0, -over);
    sand = lerp(sand, lerp(_Rock[3].rgb, _GroundLow[PS_MARSH].rgb, 0.35) * (0.55 + 0.5 * broad), left * 0.8);
    land = lerp(land, sand, sandy);
    float3 cliff = lerp(_Cliff[0].rgb, _Cliff[1].rgb, tone) * (0.72 + 0.45 * PsNoise(float3(p.x, p.y, p.z) / 1.9));
    land = lerp(cliff, land, smoothstep(0.50, 0.74, upright + (fine - 0.5) * 0.12));
    // Wet sand right at the line.
    land *= lerp(0.62, 1.0, smoothstep(0.05, 0.5, -depth));
    // Pits: the strata as rings, with benches and spoil.
    float3 rock = PsRock(dug + (broad - 0.5) * 1.5) * (0.80 + 0.28 * fine) * (0.90 + 0.2 * step(0.5, frac(dug / 3.0)));
    // Less light reaches the floor of a deep pit: it reads as a hole, not as a pale lake.
    rock *= lerp(1.0, 0.58, smoothstep(3.0, 30.0, dug));
    land = lerp(land, rock, smoothstep(0.5, 1.5, dug));

    int kind = int(body.z) * 2;
    float3 water = lerp(_Water[kind].rgb, _Water[kind + 1].rgb, 1.0 - exp(-max(depth, 0.0) * (0.75 + 0.5 * broad) / 4.0));
    // Surf: a broken white line at the shore and a second one on the bar before it; lakes only have a trace of it.
    float surf = 1.0 - smoothstep(0.10, 0.75, depth * (0.45 + 1.1 * PsNoise(p / 3.2)));
    float bar = (1.0 - smoothstep(0.0, 0.08, abs(depth - 1.7 - (broad - 0.5) * 1.6))) * smoothstep(0.45, 0.65, PsNoise(p / 6.0 + 2.0));
    water = lerp(water, float3(0.62, 0.70, 0.72), max(surf * 0.85, bar * 0.45) * (kind == 0 ? 1.0 : 0.3));
    // Half a texel of slope softens the line, never more: it is the true coast.
    float wet = saturate(depth / max(steep * texel, 0.03) + 0.5);
    return float4(lerp(land, water, wet), wet);
}

// The visible surface: ground with what stands on it, or the water over it.
float PsRelief(float3 n, PsBiomes biomes, bool4 wanted, float shoreLine)
{
    float dug = PsDug(n), height = PsHeight(n) - dug;
    if (shoreLine - height > 0.3) return shoreLine;
    float3 p = n * _Planet.x;
    PsPattern pattern = PsPatternAt(p, wanted);
    float pools = PsPools(p), raised = 0;
    PS_LOOP for (int k = 0; k < 4; k++) raised += PsRaised(biomes.id[k], pattern, pools) * biomes.share[k];
    // Nothing grows on the beach or in a pit; a pit has rubble.
    raised *= smoothstep(0.3, 2.0, height - shoreLine) * (1.0 - smoothstep(0.3, 1.5, dug));
    raised += smoothstep(0.5, 2.0, dug) * PsNoise(p / 2.6) * 1.1;
    return max(height + raised, shoreLine);
}

// rgb = normal in the planet's space (0..1), a = how open the place lies (0.5 = flat ground, below = hollow).
float4 PsBakeNormal(float3 n, float texel)
{
    float3 side = PsSide(n), along = cross(n, side);
    PsBiomes biomes = PsBiomesAt(n);
    bool4 wanted = PsWanted(biomes);
    float shoreLine = PsBody(n).x, reach = max(texel, 0.45), step1 = reach / _Planet.x;
    float a = PsRelief(normalize(n + side * step1), biomes, wanted, shoreLine), b = PsRelief(normalize(n - side * step1), biomes, wanted, shoreLine);
    float c = PsRelief(normalize(n + along * step1), biomes, wanted, shoreLine), d = PsRelief(normalize(n - along * step1), biomes, wanted, shoreLine);
    float3 normal = normalize(n - (side * (a - b) + along * (c - d)) / (2.0 * reach));
    float wide = 8.0 / _Planet.x, here = max(PsHeight(n) - PsDug(n), shoreLine);
    float round4 = max(PsHeight(normalize(n + side * wide)), shoreLine) + max(PsHeight(normalize(n - side * wide)), shoreLine)
        + max(PsHeight(normalize(n + along * wide)), shoreLine) + max(PsHeight(normalize(n - along * wide)), shoreLine);
    return float4(normal * 0.5 + 0.5, saturate(0.5 + (here - round4 * 0.25) * 0.09));
}

// rgb = light of the night side (linear, 0..1), a = where the clouds stay thin: over the base, over pits and high peaks.
float4 PsBakeNight(float3 n)
{
    float3 p = n * _Planet.x, light = float3(0, 0, 0);
    float dug = PsDug(n), height = PsHeight(n) - dug;
    bool dry = PsBody(n).x < height && dug < 1.0;
    float open = max(smoothstep(1.0, 4.0, dug), smoothstep(20.0, 34.0, height));
    PsBiomes biomes = PsBiomesAt(n);
    if (dry)
        PS_LOOP for (int k = 0; k < 4; k++)
        {
            if (biomes.id[k] == PS_MARSH)
            {
                // Glowing pools and lanterns between the trees.
                float3 spots = PsCells(p / 3.4);
                float spot = (1.0 - smoothstep(0.10, 0.34, spots.x)) * step(0.45, spots.z);
                light += normalize(_GroundHigh[PS_MARSH].rgb + 0.01) * float3(0.55, 1.1, 1.0) * (PsPools(p) * 0.045 + spot * 0.26 * PsNoise(p / 11.0) + 0.006) * biomes.share[k];
            }
            else if (biomes.id[k] == PS_CRYSTAL)
            {
                // Light in the joints of the plates.
                float vein = PsPatternAt(p, bool4(false, false, true, false)).joint;
                light += normalize(_GroundHigh[PS_CRYSTAL].rgb + 0.01) * float3(0.9, 0.7, 1.2) * (vein * 0.16 * PsNoise(p / 13.0) + 0.005) * biomes.share[k];
            }
        }
    int lamps = min(int(_LampCount.x + 0.5), PS_LAMPS);
    PS_LOOP for (int i = 0; i < lamps; i++)
    {
        float away = length(n - _LampAt[i].xyz) * _Planet.x, core = _LampAt[i].w;
        // A bright point in a pool of light on the ground.
        light += _LampColour[i].rgb * (exp(-away * away / (core * core)) + 0.10 * exp(-away / (core * 3.0)));
        open = max(open, 1.0 - smoothstep(12.0, 46.0, away));
    }
    return float4(saturate(light), saturate(open));
}

// ------------------------------------------------------------------ clouds

float3 PsRotate(float3 v, float3 axis, float angle)
{
    float s = sin(angle), c = cos(angle);
    return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
}

// Turns the field round the centre of a storm, most in its middle: that draws the arms of the spiral.
float3 PsStorm(float3 n, float3 centre, float size, float turn)
{
    float away = length(n - centre) / size;
    return PsRotate(n, centre, turn * exp(-away * away * 1.6));
}

// How much of a storm covers a place: a dense shield with a hole in the middle.
float PsShield(float3 n, float3 centre, float size)
{
    float away = length(n - centre) / size;
    return exp(-away * away * 2.2) * smoothstep(0.03, 0.11, away);
}

// x = weather clouds with their storms, y = thin high streaks.
float4 PsBakeClouds(float3 n)
{
    float3 a = normalize(float3(0.10, 0.62, 0.62)), b = normalize(float3(-0.78, -0.10, 0.52));
    float3 c = normalize(float3(0.62, -0.55, -0.48)), d = normalize(float3(-0.35, 0.55, -0.72));
    float3 q = PsStorm(PsStorm(PsStorm(PsStorm(n, a, 0.26, 3.4), b, 0.22, -3.0), c, 0.30, 3.7), d, 0.21, -3.2);
    // Drawn out along the bands of the wind, which run round the z axis like the map's own latitudes.
    float3 wind = q * float3(1.0, 1.0, 1.6);
    float3 bend = (PsNoise3(wind * 3.1 + 4.0) - 0.5) * 1.3 + (PsNoise3(wind * 7.3 + 8.0) - 0.5) * 0.6;
    float field = PsFbm(wind * 4.3 + bend * 1.3, 7);
    float storms = PsShield(n, a, 0.24) + PsShield(n, b, 0.20) + PsShield(n, c, 0.28) + PsShield(n, d, 0.19);
    // Wide regions of fair and of dull weather.
    float cover = field + storms * 0.13 + (PsNoise(n * 2.1 + 11.0) - 0.5) * 0.30;
    float puffs = PsFbm(q * 46.0 + bend * 3.0, 4);
    // Solid cores, frayed into flakes at their edge.
    float weather = smoothstep(0.545, 0.74, cover + (puffs - 0.5) * 0.30);
    // Fields of small fair-weather clouds between them.
    float fair = smoothstep(0.60, 0.72, puffs) * smoothstep(0.42, 0.56, cover) * 0.75;
    float3 streaky = PsRotate(n, normalize(float3(0.3, 0.2, 0.9)), 0.8) * float3(1.0, 1.0, 4.0);
    float streaks = smoothstep(0.52, 0.86, PsFbm(streaky * 5.2 + bend * 1.1, 6)) * smoothstep(0.42, 0.62, PsNoise(n * 3.0 + 21.0));
    return float4(max(weather, fair), streaks, 0, 0);
}

#endif
