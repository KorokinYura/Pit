// An area that landed on the ground (the taunt's wave), of which only the edge must stay seen in tall grass: the faint band inside
// it would leave a hole of its shape there. So it is drawn in two passes: one leaves only a depth, as a mark does (GroundMark.hlsl),
// at the pixels at least as opaque as _Cut, and the grass, drawn later, leaves those out; the other draws the sprite as ever and
// leaves none. The 2D renderer draws a pass of either tag. Taken from Sprite-Lit-Default.shader of URP 17.6.0 as GroundMark.shader
// is. Both passes have the same material constants, or the SRP Batcher leaves the shader out.
Shader "Pit/GroundArea"
{
    Properties
    {
        _MainTex ("Diffuse", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
        _Cut ("Cut: no tall grass covers what is at least as opaque", Range(0.01, 1)) = 0.3
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
        #include "GroundMark.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _Cut;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Cut"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ColorMask 0
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CutVertex
            #pragma fragment CutFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half alpha : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            Varyings CutVertex(Attributes input)
            {
                Varyings o = (Varyings) 0;
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                o.positionCS = AtDepth(TransformObjectToHClip(input.positionOS), MARK_DEPTH);
                o.uv = input.uv;
                o.alpha = input.color.a * _Color.a * unity_SpriteColor.a;
                return o;
            }

            half4 CutFragment(Varyings input) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * input.alpha - _Cut);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Color"
            Tags { "LightMode" = "Universal2D" }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex AreaVertex
            #pragma fragment AreaFragment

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
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            Varyings AreaVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 AreaFragment(Varyings input) : SV_Target
            {
                return CommonLitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
