// What sorts on the units' layer: a map's Walls and Decor and, with no wind in their material (SortedSpriteMaterial), the
// units and projectiles among them; and the short tufts, one mesh on the ground layer (TuftLayers). Drawn as the sprite's
// default material draws it, but the pixels of a sprite with a sway mask (its secondary texture _SwayMask,
// docs/architecture/maps.md) are moved by the wind, by whole texels along their row; without a mask nothing moves. Taken
// from Sprite-Lit-Default.shader of URP 17.6.0, the maps' painted material, its Universal2D pass only, as
// SpriteFlash.shader. Other differences from it:
// - left out: skinning, the debug views and the legacy properties (_RendererColor, _AlphaTex, _EnableExternalAlpha);
// - ZWrite is always off, not a property (_ZWrite, off by default there): the sprites are sorted, not depth-tested;
// - GPU instancing is left out: with it, tiles from an atlas were drawn with other tiles' sprites.
// The uv of a sprite that moves must span its whole texture: in an atlas the edge below would be the page's. The units'
// sprites are in one, which is right only because their material's wind strength is always 0.
Shader "Pit/Plant"
{
    Properties
    {
        _MainTex ("Diffuse", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _SwayMask ("Sway Mask", 2D) = "black" {}
        _WindStrength ("Wind Strength", Range(0, 1)) = 0.42
        _WindTime ("Wind Time (s)", Float) = 0
        _WindFlow ("Wind Flow (tiles)", Float) = 0
        _WindGustSize ("Wind Gust Size (tiles)", Vector) = (1.5, 0.95, 0, 0)
        // Only for a mesh of many quads of one sprite (Wind.CreateMaterial): the sprite's size (xy) and pivot from the lower left
        // (zw), in units; 0 where every sprite has a matrix of its own.
        [HideInInspector] _SpriteFrame ("Sprite Frame", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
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

            #pragma vertex PlantVertex
            #pragma fragment PlantFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
                // The plant's own, the same at each of its pixels.
                nointerpolation float bend : TEXCOORD2;
                nointerpolation float gust : TEXCOORD3;
                nointerpolation uint seed : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            TEXTURE2D(_SwayMask);
            SAMPLER(sampler_SwayMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                WIND_PROPERTIES
                float4 _SpriteFrame;
            CBUFFER_END

            // What a full channel of the mask means, in texels: REACH and FLUTTER in art/field/wind.py.
            static const float SwayReach = 8;
            static const float FlutterReach = 2;
            // The leaves flutter clump by clump, of so many texels, each at a speed (in WIND_TURN) and a phase of its own, with
            // a ripple along the clumps. A gust makes them flutter more; at strength 1 at most by FLUTTER_PEAK (1.5) there.
            static const float2 ClumpSize = float2(6, 5);
            static const float FlutterTurns = 26;
            static const float FlutterMoreTurns = 21;
            static const float FlutterSpread = 40;
            static const float FlutterRipple = 0.72;
            static const float FlutterRise = 1.5;
            static const float FlutterCalm = 0.45;
            static const float FlutterGust = 0.8;
            // The phases of two plants' sways are up to this far apart, in radians.
            static const float PhaseSpread = 6;
            // A plant's seed is its place on a grid this fine (per tile), so the matrix's rounding can't change it.
            static const float SeedGrid = 64;

            // How many texels the wind has moved what is seen at this texel (its middle), to the right above 0.
            float ShiftAt(float2 texel, float2 size, Varyings plant)
            {
                float2 sway = SAMPLE_TEXTURE2D_LOD(_SwayMask, sampler_SwayMask, texel / size, 0).rg;
                float flutter = 0;
                // Only leaves flutter: a prop without a mask, a trunk or a bare stalk skips the work.
                [branch]
                if (sway.g > 0)
                {
                    float2 clump = floor(texel / ClumpSize);
                    float own = GenerateHashedRandomFloat(uint3(uint2(clump), plant.seed));
                    float turns = FlutterTurns + floor(own * FlutterMoreTurns);
                    flutter = sin(turns * WIND_TURN * _WindTime + FlutterSpread * own + FlutterRipple * clump.x)
                        * min(1, FlutterRise * _WindStrength) * (FlutterCalm + FlutterGust * plant.gust);
                }

                return round(sway.r * SwayReach * plant.bend + sway.g * FlutterReach * flutter);
            }

            Varyings PlantVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                // A mesh that is no sprite (the tufts) gets a flip of 1 and a white unity_SpriteColor: TuftPictureTests.
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;

                // The tile's pivot: the whole plant bends in the gust at its foot.
                float2 foot = GetObjectToWorldMatrix()._m03_m13;
                // The quads of one mesh share its matrix: back from the corner to the pivot, on the seed's grid, where the tiles
                // of a map stand, so all corners agree to the last bit.
                if (_SpriteFrame.x > 0)
                {
                    foot = TransformObjectToWorld(input.positionOS).xy - input.uv * _SpriteFrame.xy + _SpriteFrame.zw;
                    foot = round(foot * SeedGrid) / SeedGrid;
                }

                o.seed = JenkinsHash(asuint(int2(round(foot * SeedGrid))));
                o.gust = WindGust(foot, _WindFlow, _WindGustSize.xy);
                o.bend = WindBend(foot, o.gust, ConstructFloat(o.seed) * PhaseSpread, _WindTime, _WindStrength);

                return o;
            }

            half4 PlantFragment(Varyings input) : SV_Target
            {
                // Not _MainTex_TexelSize: it would take the shader out of the SRP Batcher.
                float2 size;
                _MainTex.GetDimensions(size.x, size.y);
                // From the texel's middle, so all its pixels on the screen move alike and it stays whole.
                float2 texel = floor(input.uv * size) + 0.5;
                float shift = ShiftAt(texel, size, input);
                // A texel that stays is read where the default material reads it.
                if (shift != 0)
                {
                    texel.x -= shift;
                    clip(float2(texel.x, size.x - texel.x));
                    input.uv = texel / size;
                }

                return CommonLitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
