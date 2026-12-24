// The surface of one water, over its cells and its bank's (WaterSurface). A small baked picture (BakeWater) says for every place
// the share of water around it and the share of shallow water; the rest, the shore's line, the earth bank under the far shore, the
// tones by depth, ripples, glints, foam and the rings of fish, comes from that, noise and the wind's clock, so no script runs for
// it but Wind, which writes how far the ripples have run. Drawn pixel by pixel of the art: everything is computed for a whole art
// pixel and moves by whole ones. Lit as a sprite with a full mask and a flat normal (Sprite-Lit-Default.shader of URP 17.6.0, its
// Universal2D pass only). It has no loops and no buffers.
Shader "Pit/Water"
{
    Properties
    {
        // The look's (WaterLook), the darkest first.
        [HideInInspector] _Tone0 ("Tone 0", Color) = (0.110, 0.165, 0.153, 1)
        [HideInInspector] _Tone1 ("Tone 1", Color) = (0.141, 0.208, 0.188, 1)
        [HideInInspector] _Tone2 ("Tone 2", Color) = (0.173, 0.255, 0.224, 1)
        [HideInInspector] _Tone3 ("Tone 3", Color) = (0.212, 0.306, 0.259, 1)
        [HideInInspector] _Tone4 ("Tone 4", Color) = (0.263, 0.361, 0.290, 1)
        [HideInInspector] _Tone5 ("Tone 5", Color) = (0.329, 0.424, 0.322, 1)
        [HideInInspector] _Tone6 ("Tone 6", Color) = (0.408, 0.494, 0.361, 1)
        [HideInInspector] _Tone7 ("Tone 7", Color) = (0.514, 0.588, 0.424, 1)
        [HideInInspector] _Glint ("Glint", Color) = (0.659, 0.722, 0.557, 1)
        [HideInInspector] _Foam ("Foam", Color) = (0.635, 0.682, 0.533, 1)
        [HideInInspector] _Clearness ("Clearness", Float) = 0.38

        // The same for every water: the material's own.
        [NoScaleOffset] _BedTex ("Bed (128 by 128 art pixels, repeats)", 2D) = "gray" {}
        _Mud ("Mud on the rim", Color) = (0.306, 0.267, 0.180, 1)
        _RimAlpha ("Rim's opacity", Range(0, 1)) = 0.62
        _Lip ("Lit turf over the far bank", Color) = (0.345, 0.335, 0.210, 0.85)
        // The bank from its turf down to the water.
        _Bank0 ("Bank, the turf", Color) = (0.259, 0.290, 0.157, 1)
        _Bank1 ("Bank 1", Color) = (0.361, 0.290, 0.188, 1)
        _Bank2 ("Bank 2", Color) = (0.314, 0.243, 0.165, 1)
        _Bank3 ("Bank 3", Color) = (0.259, 0.196, 0.141, 1)
        _Bank4 ("Bank 4", Color) = (0.204, 0.157, 0.122, 1)
        _Bank5 ("Bank 5", Color) = (0.165, 0.133, 0.110, 1)
        _Bank6 ("Bank, at the water", Color) = (0.141, 0.118, 0.102, 1)

        // Written by Wind.CreateWaterMaterial.
        [HideInInspector] [NoScaleOffset] _Baked ("Baked: share of water, of shallow", 2D) = "black" {}
        [HideInInspector] _WaterCells ("First cell (xy), 1 / cells (zw)", Vector) = (0, 0, 1, 1)
        [HideInInspector] _WaterEdge ("Reach (cells), own noise, bank (px)", Vector) = (2, 0.035, 6, 0)
        [HideInInspector] _WaterRings ("Rounds, chance, seconds, reach (px)", Vector) = (13, 0, 2.4, 30)
        [HideInInspector] _WaterPhase ("How far the ripples have run", Float) = 0
        [HideInInspector] _WindStrength ("Wind Strength", Float) = 0
        [HideInInspector] _WindTime ("Wind Time (s)", Float) = 0
        [HideInInspector] _WindFlow ("Wind Flow (tiles)", Float) = 0
        [HideInInspector] _WindGustSize ("Wind Gust Size (tiles)", Vector) = (1.5, 0.95, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Wind.hlsl"

            #pragma vertex WaterVertex
            #pragma fragment WaterFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                float2 place : TEXCOORD4; // on the map, in units
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            TEXTURE2D(_Baked);
            SAMPLER(sampler_Baked);
            TEXTURE2D(_BedTex);
            SAMPLER(sampler_BedTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tone0;
                half4 _Tone1;
                half4 _Tone2;
                half4 _Tone3;
                half4 _Tone4;
                half4 _Tone5;
                half4 _Tone6;
                half4 _Tone7;
                half4 _Glint;
                half4 _Foam;
                half4 _Mud;
                half4 _Lip;
                half4 _Bank0;
                half4 _Bank1;
                half4 _Bank2;
                half4 _Bank3;
                half4 _Bank4;
                half4 _Bank5;
                half4 _Bank6;
                float4 _WaterCells;
                float4 _WaterEdge;
                float4 _WaterRings;
                float _WaterPhase;
                float _Clearness;
                float _RimAlpha;
                WIND_PROPERTIES
            CBUFFER_END

            static const float PixelsPerUnit = 64;
            static const float BedPixels = 128;
            // From half a share on there is water.
            static const float Shore = 0.5;
            // How many art pixels from the shore a place is, for each cell of the edge's reach and each step of the share's logit;
            // up the screen a pixel counts double, as the ground lies. It fits the shares that WaterEdge's weights give a straight shore.
            static const float ShorePixels = 9.4;
            // How far below the bank the water mirrors it, in art pixels.
            static const float MirrorPixels = 12;
            // The glints change so many times until the clock starts again (three times a second), and the foam breathes at so many WIND_TURN.
            static const float GlintSteps = 188;
            static const float FoamTurns = 12;
            // The map's pieces with one ring at most each, in art pixels; a ring's middle keeps to the inner half of each axis, so
            // the ring (WaterRings.Reach) stays in it.
            static const float2 RingPiece = float2(128, 64);
            static const float RingApart = 6;
            static const float RingHalfWidth = 1.3;
            static const float RingLight = 2.4;
            // Where fish come up: this share of water at least, and next to nothing of a ford.
            static const float RingDeep = 0.7;
            static const float RingShallow = 0.05;

            // All values below are the approved sample's; distances in art pixels, noises 0 to 1.
            // The wet rim: how far it reaches at least, how much farther the wide noise takes it, over how much it fades, how the fine noise breaks it.
            static const float RimReach = 1;
            static const float RimNoise = 6;
            static const float RimFade = 5;
            static const float RimBreaks = 0.9;
            // The turf's edge over the far bank is lit where the fine noise is above this; the bank's layers are a tone darker above the other.
            static const float LipBreaks = 0.35;
            static const float BankBreaks = 0.62;
            // From this share of shallow water on, the bank is a muddy slope, so much darker than the rim.
            static const float SlopeShallow = 0.55;
            static const float SlopeShade = 0.84;
            // How the baked share of shallow water becomes the look's: broken by noise, cut below, steeper.
            static const float ShallowNoise = 0.3;
            static const float ShallowFloor = 0.2;
            static const float ShallowRise = 1.75;

            // The tones, 0 the darkest to 7: by the shore, and how far down they go until DeepPixels from it; shallows go less far down.
            static const float ShoreTone = 6;
            static const float DeepTones = 4.7;
            static const float DeepPixels = 38;
            static const float DeepCurve = 0.7;
            static const float ShallowLift = 0.42;
            static const float StillMiddle = 0.7;
            static const float StillTones = 1.1;
            static const float MirrorTones = 4;
            // The two noises' sum: crests above the first, lower by the wind; the higher ones; hollows below the last.
            static const float Crest = 1.27;
            static const float CrestByWind = 0.13;
            static const float CrestByShallow = 0.05;
            static const float CrestTones = 1.25;
            static const float HighCrest = 0.2;
            static const float HighCrestTones = 1.2;
            static const float Hollow = 0.62;
            static const float HollowTones = 0.7;
            // Glints: on the highest crests, off the shore, on so many of them.
            static const float GlintCrest = 0.33;
            static const float GlintPixels = 5;
            static const float GlintRare = 0.86;
            // The sample measures from the middle of a pixel to that of the next dry one, FromShore from the line between them.
            static const float ShoreRow = 1;
            // The pixels right beside the shore.
            static const float ShoreLine = 1.5;
            // The foam's line: its middle's distance from the shore, how far it breathes, what the wind adds; half its width, where it breaks up.
            static const float FoamPixels = 1.6;
            static const float FoamBreath = 1.1;
            static const float FoamByWind = 0.5;
            static const float FoamHalfWidth = 1;
            static const float FoamBreaks = 0.47;
            // Under foam and crests (from this tone on) less of the bed shows.
            static const float CoverTone = 6.6;
            static const float CoverClear = 0.32;

            float2 BakedAt(float2 pixel)
            {
                float2 place = (pixel + 0.5) / PixelsPerUnit;
                float2 cell = float2(2 * place.y + place.x, 2 * place.y - place.x);
                return SAMPLE_TEXTURE2D_LOD(_Baked, sampler_Baked, (cell - _WaterCells.xy) * _WaterCells.zw, 0).rg;
            }

            // Noise that frays the shore by the pixel; none where there is only water or none at all.
            float Frayed(float share, float2 pixel)
            {
                float own = (WindNoise(pixel * float2(1, 2) / 3.3) - 0.5) * 2 * _WaterEdge.y;
                return share + own * 4 * share * (1 - share);
            }

            // Art pixels from the shore, above 0 in the water.
            float FromShore(float share)
            {
                share = clamp(share, 0.002, 0.998);
                return log(share / (1 - share)) * ShorePixels * _WaterEdge.x;
            }

            // The trodden wet rim on the dry side, ragged, and the lit edge of the turf where the ground breaks off to the far bank.
            half4 RimAt(float2 pixel, float share)
            {
                float fine = WindNoise(pixel * float2(1, 1.6) / 2.2 + 40);
                float wide = WindNoise(pixel * float2(1, 2) / 7 + 80);
                float2 under = pixel - float2(0, 1);
                float wet = saturate(1 - (-FromShore(share) - RimReach - RimNoise * wide) / RimFade);
                half4 rim = half4(_Mud.rgb, wet > fine * RimBreaks ? wet * _RimAlpha : 0);
                return fine > LipBreaks && Frayed(BakedAt(under).r, under) > Shore ? _Lip : rim;
            }

            // The earth under the far shore; where the water is shallow a flat muddy slope instead. Down is the share of the way
            // from its turf to the water.
            half3 BankAt(float2 pixel, float down, float shallow)
            {
                half3 ramp[7] = { _Bank0.rgb, _Bank1.rgb, _Bank2.rgb, _Bank3.rgb, _Bank4.rgb, _Bank5.rgb, _Bank6.rgb };
                float fine = WindNoise(pixel * float2(1, 1.6) / 2.2 + 40);
                float row = ceil(down * _WaterEdge.z) - 1;
                int tone = clamp(int(row * 6 / _WaterEdge.z) + (fine > BankBreaks ? 1 : 0), 0, 6);
                return shallow < SlopeShallow ? ramp[tone] : _Mud.rgb * SlopeShade;
            }

            // How much a fish's ring lightens a pixel, in tones: chance and the clock choose where and when.
            float RingAt(float2 pixel)
            {
                float2 piece = floor(pixel / RingPiece);
                uint2 seed = asuint(int2(piece));
                float turn = _WindTime * WIND_TURN / TWO_PI * _WaterRings.x + GenerateHashedRandomFloat(uint3(seed, 0));
                uint number = uint(turn) % max(uint(_WaterRings.x), 1u);
                float age = frac(turn) * TWO_PI / (WIND_TURN * _WaterRings.x * _WaterRings.z);
                float light = 0;
                [branch]
                if (age < 1 && GenerateHashedRandomFloat(uint4(seed, number, 1)) < _WaterRings.y)
                {
                    float2 share = float2(GenerateHashedRandomFloat(uint4(seed, number, 2)), GenerateHashedRandomFloat(uint4(seed, number, 3)));
                    float2 middle = floor((piece + 0.25 + 0.5 * share) * RingPiece);
                    float2 baked = BakedAt(middle);
                    float away = length((pixel - middle) * float2(1, 2));
                    float first = age * _WaterRings.w;
                    float second = first - RingApart;
                    float rings = (abs(away - first) < RingHalfWidth ? 1 : 0) + (second > 0 && abs(away - second) < RingHalfWidth ? 1 : 0);
                    // Fish keep to the deep, off the shore.
                    light = baked.r > RingDeep && baked.g < RingShallow ? rings * RingLight * (1 - age) : 0;
                }

                return light;
            }

            half3 WaterAt(float2 pixel, float share, float upper, float shallow)
            {
                float x = pixel.x;
                float y = pixel.y;
                float phase = _WaterPhase;
                float shore = max(min(FromShore(share), FromShore(upper)), 0) + ShoreRow;
                // Light by the shore, darker farther in, in whole tones whose borders still noise breaks up.
                float still = WindNoise(float2(x / 23 + 5, y / 9)) * 0.9 + WindNoise(float2(x / 5, y / 2.6 + 7)) * 0.5;
                float tone = ShoreTone - pow(saturate(shore / DeepPixels), DeepCurve) * DeepTones * (1 - shallow * ShallowLift) + (still - StillMiddle) * StillTones;
                // The far bank mirrored in the water under it.
                float beyond = BakedAt(pixel + float2(0, _WaterEdge.z + MirrorPixels)).r;
                tone -= beyond < Shore ? MirrorTones * (1 - saturate((upper - Shore) / max(upper - beyond, 0.001))) : 0;
                // Two noises that run against each other: where both are high there is a crest. What the phase is multiplied by is in
                // tenths, so the phase can start again after ten times the noise's length (Wind.RipplePeriod).
                float wave = WindNoise(float2(x / 13 + phase, y / 3.1 + 0.3 * phase)) + WindNoise(float2(x / 8.3 - 0.7 * phase + 20, y / 2.3 - 0.4 * phase + 9));
                float crest = Crest - _WindStrength * CrestByWind;
                tone += wave > crest + CrestByShallow * shallow ? CrestTones : 0;
                tone += wave > crest + HighCrest ? HighCrestTones : 0;
                tone -= wave < Hollow ? HollowTones : 0;
                tone += RingAt(pixel);
                half3 tones[8] = { _Tone0.rgb, _Tone1.rgb, _Tone2.rgb, _Tone3.rgb, _Tone4.rgb, _Tone5.rgb, _Tone6.rgb, _Tone7.rgb };
                half3 color = tones[clamp(int(round(tone)), 0, 7)];

                float turn = _WindTime * WIND_TURN;
                uint glints = uint(turn / TWO_PI * GlintSteps);
                bool isGlint = wave > crest + GlintCrest && shore > GlintPixels && GenerateHashedRandomFloat(uint3(asuint(int2(floor(x / 2), y)), glints)) > GlintRare;
                color = isGlint ? _Glint.rgb : color;
                // The foam's line breathes along the shore and breaks up.
                float foamed = FoamPixels + sin(FoamTurns * turn + WindNoise(float2(x / 40, y / 20)) * 9) * FoamBreath + _WindStrength * FoamByWind;
                bool isFoam = abs(shore - foamed) < FoamHalfWidth && WindNoise(float2(x / 6 + 0.1 * phase, y / 3)) > FoamBreaks;
                color = isFoam ? _Foam.rgb : shore <= ShoreLine ? _Tone6.rgb : color;

                // The bed through the shallows, less under foam and crests. Mixed in roots, as near to how the art's colors mix as it is cheap.
                float clear = shallow * _Clearness * (isFoam || tone > CoverTone ? CoverClear : 1);
                half3 bed = SAMPLE_TEXTURE2D_LOD(_BedTex, sampler_BedTex, (pixel + 0.5) / BedPixels, 0).rgb;
                half3 root = lerp(sqrt(color), sqrt(bed), clear);
                return root * root;
            }

            Varyings WaterVertex(Attributes input)
            {
                Varyings o = CommonLitVertex(input);
                o.place = input.positionOS.xy;
                return o;
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                float2 pixel = floor(input.place * PixelsPerUnit);
                float2 baked = BakedAt(pixel);
                float share = Frayed(baked.r, pixel);
                half4 color;
                [branch]
                if (share <= Shore)
                {
                    color = RimAt(pixel, share);
                }
                else
                {
                    // The hole's bank is seen under its far shore: water only where the hole goes on as far up as the bank is high.
                    float2 above = pixel + float2(0, _WaterEdge.z);
                    float upper = Frayed(BakedAt(above).r, above);
                    float shallow = saturate((baked.g + (WindNoise(pixel * float2(1, 2) / 8 + 120) - 0.5) * ShallowNoise - ShallowFloor) * ShallowRise);
                    color.a = 1;
                    [branch]
                    if (upper <= Shore)
                    {
                        color.rgb = BankAt(pixel, saturate((share - Shore) / max(share - upper, 0.001)), shallow);
                    }
                    else
                    {
                        color.rgb = WaterAt(pixel, share, upper, shallow);
                    }
                }

                SurfaceData2D surface;
                InputData2D lighting;
                InitializeSurfaceData(color.rgb, color.a, surface);
                InitializeInputData(input.uv, input.lightingUV, lighting);
                return CombinedShapeLightShared(surface, lighting);
            }
            ENDHLSL
        }
    }
}
