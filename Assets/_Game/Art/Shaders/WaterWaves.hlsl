#ifndef PH_WATER_WAVES_INCLUDED
#define PH_WATER_WAVES_INCLUDED

// The swell of all water surfaces: the same sum of sine waves as Planets/WaterWaves.cs (Height), so the picture, swimming
// and floating things agree. Globals are written by EarthLandscape: wave vectors in planet-local space (xyz rad/m,
// w rad/s), amplitudes in metres, the planet radius the phases refer to and the shared time.
#define PH_WAVE_COUNT 4
float4 _PH_WaveVectors[PH_WAVE_COUNT];
float4 _PH_WaveAmplitudes;
float _PH_WaveRadius;
float _PH_WaterTime;

// Height (metres, around the still water line) over a planet-local unit direction, before body scale and shore fade.
float PH_WaveHeight(float3 direction)
{
    float3 p = direction * _PH_WaveRadius;
    float sum = 0;
    for (int i = 0; i < PH_WAVE_COUNT; i++)
        sum += _PH_WaveAmplitudes[i] * sin(dot(_PH_WaveVectors[i].xyz, p) - _PH_WaveVectors[i].w * _PH_WaterTime);
    return sum;
}

// Height and its gradient (planet-local, per metre). The gradient's radial part is removed by the caller's tangent frame.
float PH_Wave(float3 direction, out float3 gradient)
{
    float3 p = direction * _PH_WaveRadius;
    float sum = 0;
    gradient = 0;
    for (int i = 0; i < PH_WAVE_COUNT; i++)
    {
        float s, c;
        sincos(dot(_PH_WaveVectors[i].xyz, p) - _PH_WaveVectors[i].w * _PH_WaterTime, s, c);
        sum += _PH_WaveAmplitudes[i] * s;
        gradient += _PH_WaveVectors[i].xyz * (_PH_WaveAmplitudes[i] * c);
    }
    return sum;
}

// Share of the swell at a still-water depth (WaterWaves.ShoreFade, FullDepth 1.5 m).
float PH_ShoreFade(float depth) { return saturate(depth / 1.5); }

#endif
