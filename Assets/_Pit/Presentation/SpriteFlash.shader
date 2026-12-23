// A unit's sprite while it flashes: drawn as without a flash, then mixed toward one color, the alpha kept (so a corpse's
// fade stays). Without a flash Plant.shader draws it, with no wind (SortedSpriteMaterial). Both are taken from
// Sprite-Lit-Default.shader of URP 17.6.0, its Universal2D pass only, so a URP update compares both with it: the other two
// passes draw normal maps and cameras without the 2D renderer, and the units have neither. Other differences from it:
// - left out: skinning, the debug views and the legacy properties (_RendererColor, _AlphaTex, _EnableExternalAlpha);
// - ZWrite is always off, not a property (_ZWrite, off by default there): the sprites are sorted, not depth-tested;
// - the vertex shader sets up the instance id before SetUpSpriteInstanceProperties, which reads the instance's own flip
//   when the sprites are drawn instanced; the source does it only later, in CommonLitVertex.
// The mix comes after the 2D lights, so a flash is as bright in a dark place, and in sRGB steps, as the eye sees them.
Shader "Pit/SpriteFlash"
{
    Properties
    {
        _MainTex ("Diffuse", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _FlashColor ("Flash Color", Color) = (1, 1, 1, 1)
        _FlashShare ("Flash Share", Range(0, 1)) = 0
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            #pragma vertex FlashVertex
            #pragma fragment FlashFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing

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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FlashColor;
                half _FlashShare;
            CBUFFER_END

            Varyings FlashVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;

                return o;
            }

            half4 FlashFragment(Varyings input) : SV_Target
            {
                half4 color = CommonLitFragment(input, input.color);
                half3 mixed = lerp(LinearToSRGB(saturate(color.rgb)), LinearToSRGB(_FlashColor.rgb), _FlashShare);
                color.rgb = SRGBToLinear(mixed);
                return color;
            }
            ENDHLSL
        }
    }
}
