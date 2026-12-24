Shader "Planet Harvest/Lake Water"
{
    // Sea and lake water (water overhaul 2026-12, decisions #208 ff.). Drawn after the opaque pass from the camera's
    // opaque and depth textures.
    //  - Real swell: the vertices move along the planet radial with the wave sum of Planets/WaterWaves.cs
    //    (Art/Shaders/WaterWaves.hlsl), fading out towards the shore; swimming and floating things use the same function.
    //  - Look: absorption along the view ray (clear turquoise over steps, saturated blue in the depth), caustic light
    //    lines on the bed, sky reflection by Fresnel, sun glitter on small ripples, foam lapping at the shore and on
    //    crests, a soft water edge, rings around swimmers and pump intakes (_PH_WaterRipples).
    //  - From below the surface is Snell's window: the world above inside a bright cone, a dark mirror around it.
    // All noise comes from one tiling texture (Art/WaterTextures.cs) instead of per-pixel hashes.
    Properties
    {
        _Shallow ("Shallow colour (sRGB)", Color) = (0.30, 0.90, 0.84, 1)
        _Deep ("Deep colour (sRGB)", Color) = (0.04, 0.30, 0.86, 1)
        _Clarity ("Haze per metre", Float) = 0.28
        _Absorb ("Absorption per metre (rgb)", Vector) = (0.42, 0.14, 0.10, 0)
        _WaveScale ("Swell scale", Float) = 1
        _Foam ("Foam amount", Float) = 1
        _Reflect ("Sky reflection", Float) = 0.55
        _Level ("Current water line (planet radius, m)", Float) = 340
        _Top ("Full water line (planet radius, m)", Float) = 340
        _Radial ("Mesh is a planet shell (1) or a flat patch (0)", Float) = 1
        _AxisU ("Texture axis U (planet space)", Vector) = (1, 0, 0, 0)
        _AxisV ("Texture axis V (planet space)", Vector) = (0, 0, 1, 0)
        [NoScaleOffset] _Detail ("Detail (RG slope, B foam, A caustic)", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Cull Off ZWrite Off Blend Off
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Assets/_Game/Art/Shaders/WaterWaves.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep;
                float4 _Absorb, _AxisU, _AxisV;
                float _Clarity, _WaveScale, _Foam, _Reflect, _Level, _Top, _Radial;
            CBUFFER_END
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            float4 _PH_PlanetCenter;
            half4 _PH_SkyAmbient;
            float _PH_SkySpace;
            float4x4 _PH_WorldToPlanet;
            // Rings on the water: xyz = world position, w = start (_PH_WaterTime); strength in _PH_WaterRippleStrength.
            #define PH_RIPPLES 8
            float4 _PH_WaterRipples[PH_RIPPLES];
            float4 _PH_WaterRippleStrength[2];
            float _PH_WaterRippleCount;

            struct Input { float4 p : POSITION; float2 ground : TEXCOORD1; };
            struct Output
            {
                float4 pos : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screen : TEXCOORD1;
                // x = fog, y = share of the swell here (shore fade x body scale), z = wave height / highest crest
                half3 data : TEXCOORD2;
            };

            Output Vert(Input v)
            {
                Output o;
                float3 local = v.p.xyz;
                half fade = 0, crest = 0;
                if (_Radial > 0.5)
                {
                    float3 direction = normalize(local);
                    fade = PH_ShoreFade(_Level - v.ground.x) * _WaveScale;
                    float height = PH_WaveHeight(direction);
                    crest = height / max(1e-3, dot(_PH_WaveAmplitudes, float4(1, 1, 1, 1)));
                    // The parent is scaled by level / top: a metre of swell is top / level object units.
                    local = direction * (_Top + height * fade * _Top / max(_Level, 1));
                }
                o.positionWS = TransformObjectToWorld(local);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.screen = ComputeScreenPos(o.pos);
                o.data = half3(ComputeFogFactor(o.pos.z), fade, crest);
                return o;
            }

            half4 Frag(Output i, bool front : SV_IsFrontFace) : SV_Target
            {
                // w of the planet centre only says that the hemisphere ambient is on (camera below 120 m). Up is the
                // direction from the planet's centre at every height: from orbit world Y made the water depth 0 and
                // the whole surface foam (ENTSCHEIDUNGEN.md #506).
                bool planet = _PH_PlanetCenter.w > 0.5;
                float3 planetPos = mul(_PH_WorldToPlanet, float4(i.positionWS, 1)).xyz;
                float3 up = normalize(mul(planetPos, (float3x3)_PH_WorldToPlanet));
                // Planet → world for directions (the planet is not scaled).
                float3 tangent = normalize(mul(_AxisU.xyz, (float3x3)_PH_WorldToPlanet));
                float3 bitangent = normalize(mul(_AxisV.xyz, (float3x3)_PH_WorldToPlanet));
                float2 q = float2(dot(planetPos, _AxisU.xyz), dot(planetPos, _AxisV.xyz));
                float t = _PH_WaterTime;
                float3 toCamera = _WorldSpaceCameraPos - i.positionWS;
                float distance = length(toCamera);
                float3 viewDir = toCamera / distance;
                half fade = i.data.y;
                float calm = saturate(1 - distance / 260);

                // Normal: the swell (analytic), two scrolling layers of small ripples, rings.
                float3 gradient = 0;
                if (_Radial > 0.5)
                {
                    PH_Wave(normalize(planetPos), gradient);
                    gradient = mul(gradient, (float3x3)_PH_WorldToPlanet) * fade;
                    gradient -= up * dot(gradient, up);
                }
                half4 d1 = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.105 + t * float2(0.021, 0.013));
                half4 d2 = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, q * 0.27 - t * float2(0.017, -0.026));
                float2 ripple = ((d1.rg - 0.5) + (d2.rg - 0.5) * 0.7) * (0.25 + 0.75 * calm) * (0.45 + 0.55 * saturate(fade + 1 - _Radial));
                float ringFoam = 0;
                float3 ringSlope = 0;
                if (distance < 70 && _PH_WaterRippleCount > 0.5)
                {
                    for (uint r = 0; r < PH_RIPPLES; r++)
                    {
                        float age = t - _PH_WaterRipples[r].w;
                        if (age < 0 || age > 4) continue;
                        float3 away = i.positionWS - _PH_WaterRipples[r].xyz;
                        away -= up * dot(away, up);
                        float reach = length(away);
                        float edge = reach - age * 1.7;
                        float strength = _PH_WaterRippleStrength[r / 4][r % 4] * saturate(age * 5) * saturate(1 - age / 4) / (1 + reach * 0.25);
                        float ring = sin(edge * 6.5) * exp(-abs(edge) * 1.4) * strength;
                        ringSlope += away / max(reach, 0.05) * ring;
                        ringFoam += saturate(ring * 1.6 - 0.35);
                    }
                }
                float3 normal = normalize(up - gradient - (tangent * ripple.x + bitangent * ripple.y) * 0.9 - ringSlope * 0.45);

                float2 uv = i.screen.xy / i.screen.w;
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float surfaceEye = dot(-toCamera, forward);
                float2 bend = float2(dot(normal - up, UNITY_MATRIX_V[0].xyz), dot(normal - up, UNITY_MATRIX_V[1].xyz));

                half3 shallow = SRGBToLinear(_Shallow.rgb), deep = SRGBToLinear(_Deep.rgb);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half sunLit = lerp(0.65h, 1.0h, sun.shadowAttenuation);

                if (!front)
                {
                    // Seen from below. Inside Snell's cone (about 49 degrees around the radial) the world above shows
                    // through, bent by the waves; outside the surface mirrors the dark water.
                    float cosine = saturate(dot(viewDir, -normal));
                    float sine2 = 1.777 * (1 - cosine * cosine);
                    float window = 1 - smoothstep(0.78, 1.0, sine2);
                    half3 above = SampleSceneColor(uv + bend * 0.55 * window);
                    float3 through = normalize(-viewDir + (normal - up) * 0.9);
                    half sunDisc = pow(saturate(dot(through, sun.direction)), 48) * 2.5 + pow(saturate(dot(through, sun.direction)), 6) * 0.35;
                    above = above * lerp(half3(1, 1, 1), shallow * 1.6, 0.3) * 1.15 + sun.color * sunDisc * sun.shadowAttenuation;
                    half shimmer = 0.5 + 0.5 * (d1.b * 0.6 + d2.b * 0.4);
                    half3 mirror = lerp(deep * 0.42, shallow * 0.5, shimmer * 0.5 * (1 - cosine)) * sunLit;
                    half3 under = lerp(mirror, above, window);
                    // A bright rim where the window ends.
                    under += shallow * 0.35 * smoothstep(0.62, 0.9, sine2) * (1 - smoothstep(0.9, 1.05, sine2)) * sunLit;
                    return half4(MixFog(under, i.data.x), 1);
                }

                // Refraction: offset by the normal, damped near the edge so shore lines do not smear.
                float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float perEye = distance / max(surfaceEye, 1e-3);
                float rayDepth = max(0, sceneEye - surfaceEye) * perEye;
                float2 refracted = uv + bend * 0.22 * saturate(rayDepth * 0.5);
                float refractedEye = LinearEyeDepth(SampleSceneDepth(refracted), _ZBufferParams);
                if (refractedEye < surfaceEye) { refracted = uv; refractedEye = sceneEye; }
                float along = max(0, refractedEye - surfaceEye) * perEye;
                float3 floorWS = _WorldSpaceCameraPos - toCamera / max(surfaceEye, 1e-3) * refractedEye;
                float vertical = max(0, dot(i.positionWS - floorWS, up));
                half3 scene = SampleSceneColor(refracted);
                half3 dry = scene;

                // Caustics on the bed: two layers of light lines drifting against each other, strongest in shallow water.
                float3 floorPlanet = mul(_PH_WorldToPlanet, float4(floorWS, 1)).xyz;
                float2 qFloor = float2(dot(floorPlanet, _AxisU.xyz), dot(floorPlanet, _AxisV.xyz)) + ripple * 0.6;
                half c1 = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, qFloor * 0.085 + t * float2(0.013, 0.008)).a;
                half c2 = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, qFloor * 0.123 - t * float2(0.010, -0.012) + 0.37).a;
                half caustic = min(c1, c2) * 2.2 + c1 * c2 * 0.6;
                float causticFade = smoothstep(0.05, 0.4, vertical) * (1 - smoothstep(2.0, 7.0, vertical));
                // Bright sand would blow out: the light lines get weaker the brighter the bed already is.
                half bright = dot(scene, half3(0.3h, 0.5h, 0.2h));
                scene += scene * caustic * causticFade * lerp(1.5h, 0.45h, saturate(bright * 1.4h)) * sun.shadowAttenuation;

                // Absorption along the view ray and light scattered back by the water.
                float3 transmittance = exp(-along * _Absorb.rgb);
                float haze = 1 - exp(-along * _Clarity);
                half3 inscatter = lerp(shallow, deep, smoothstep(1.0, 9.0, vertical + along * 0.25));
                inscatter *= sunLit * (0.75h + 0.35h * saturate(dot(up, sun.direction)));
                // Light through the back of a wave: crests glow a little towards the sun.
                inscatter += shallow * 0.22 * saturate(i.data.z) * fade * saturate(1 - dot(viewDir, up)) * sunLit;
                half3 color = scene * transmittance * (1 - haze) + inscatter * haze;

                // Sky reflection (Fresnel): horizon haze low, sky colour high.
                float ndv = saturate(dot(normal, viewDir));
                float fresnel = 0.02 + 0.98 * pow(1 - ndv, 5);
                float3 mirrored = reflect(-viewDir, normal);
                half3 zenith = (planet ? _PH_SkyAmbient.rgb : half3(0.5, 0.55, 0.95)) * 1.15h;
                half3 sky = lerp(lerp(zenith, unity_FogColor.rgb, 0.75), zenith, pow(saturate(dot(mirrored, up)), 0.55));
                // Seen from orbit the water mirrors open space, not the pale haze of the planet's own sky.
                sky *= lerp(1.0h, 0.3h, saturate(_PH_SkySpace));
                color = lerp(color, sky, fresnel * _Reflect);

                // The sun: a tight highlight broken into glitter by the small ripples.
                float3 halfVector = normalize(sun.direction + viewDir);
                float nh = saturate(dot(normal, halfVector));
                float glitter = smoothstep(0.9955, 0.9985, nh) * 3.2 + pow(nh, 260) * 0.7;
                // Far away the ripples average out and the glitter would close to one white patch.
                float farAway = smoothstep(250.0, 600.0, distance);
                glitter *= lerp(1.0, 0.25, farAway);
                color += sun.color * glitter * sun.shadowAttenuation;

                // Foam. Shore: a core line at the edge and bands that run up the beach and fade; open water: crests.
                half breakup = d1.b * 0.6 + d2.b * 0.4;
                float lap = 0.5 + 0.5 * sin(t * 0.8 + breakup * 6.2831);
                float core = 1 - smoothstep(0.03, 0.12 + 0.1 * lap, vertical);
                float band = frac(vertical * 1.35 + t * 0.22 + breakup * 0.6);
                float lines = smoothstep(0.72, 0.9, band) * (1 - smoothstep(0.12, 0.6, vertical)) * (0.35 + 0.65 * lap);
                // Crests: short white dashes on the highest waves only, broken up by the fine layer.
                float crests = smoothstep(0.74, 0.92, i.data.z * 0.5 + 0.5 + (d2.b - 0.5) * 0.35) * smoothstep(0.55, 0.7, d2.b)
                    * fade * smoothstep(1.5, 4.0, vertical) * calm;
                float foam = saturate(core + lines * 0.75 + ringFoam * 0.6) * smoothstep(0.28, 0.5, breakup + core * 0.5);
                // Shore foam is a matter of centimetres of depth: beyond a few hundred metres it only whitens the rim.
                foam = saturate(foam + crests * 0.45) * saturate(along * 6) * _Foam * (1 - farAway);
                color = lerp(color, half3(0.95, 0.98, 1.0) * sunLit, foam * 0.88);

                // Soft edge: the last centimetres are nearly clear, so the water line does not cut the ground.
                color = lerp(dry, color, saturate(along * 9 + foam));
                return half4(MixFog(color, i.data.x), 1);
            }
            ENDHLSL
        }
    }
}
