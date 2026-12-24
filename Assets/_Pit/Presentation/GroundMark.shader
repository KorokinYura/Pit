// What lies on the ground and must stay seen in tall grass: a ground item's icon, a path line with its ring, the lines of an
// aimed skill's shape. The grass is drawn later and over it, and leaves out every pixel drawn here, by its depth
// (GroundMark.hlsl): the exact shape, with the blades whole right beside it, and nothing to tell the grass. Everything else is
// drawn over a mark as ever. The camera needs a depth buffer (Renderer2D.asset, Depth/Stencil Buffer). Taken from
// Sprite-Lit-Default.shader of URP 17.6.0, its Universal2D pass only, with what SpriteFlash.shader leaves out left out too, and
// GPU instancing, as in Plant.shader. Other differences from it:
// - it writes depth, always, at one place of its own;
// - pixels fainter than FAINTEST are not drawn: nobody would see them, and they would cut the grass.
Shader "Pit/GroundMark"
{
    Properties
    {
        _MainTex ("Diffuse", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite On

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "GroundMark.hlsl"

            #pragma vertex MarkVertex
            #pragma fragment MarkFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #define FAINTEST 0.1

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
            CBUFFER_END

            Varyings MarkVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.positionCS = AtDepth(o.positionCS, MARK_DEPTH);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 MarkFragment(Varyings input) : SV_Target
            {
                half4 color = CommonLitFragment(input, input.color);
                clip(color.a - FAINTEST);
                return color;
            }
            ENDHLSL
        }
    }
}
