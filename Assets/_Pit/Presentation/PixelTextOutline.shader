// World text in a bitmap pixel font with an outline of whole screen pixels, drawn in the text's own quads: one draw, and
// the vertex alpha fades glyph and outline together. Needs a point-filtered atlas with two empty texels around a glyph
// (TextMeshPro's quad takes one, an outline of up to one font pixel looks one further), and text that is not turned.
Shader "Pit/PixelTextOutline"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _OutlineColor ("Outline Color", Color) = (0, 0, 0, 1)
        _OutlineWidth ("Outline Width (font pixels)", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                half4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half Glyph(float2 uv)
            {
                return step(0.5, SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // One screen pixel in the atlas, and the whole screen pixels of a font pixel.
                float2 pixel = float2(ddx(input.uv.x), ddy(input.uv.y));
                float fontPixel = max(round(1.0 / (abs(pixel.x) * _MainTex_TexelSize.z)), 1.0);
                // No wider than a font pixel: a farther glyph pixel would be missed between the samples, and the quad ends there.
                float2 reach = pixel * clamp(floor(_OutlineWidth * fontPixel + 0.5), 1.0, fontPixel);

                half glyph = Glyph(input.uv);
                half near = Glyph(input.uv + float2(reach.x, 0)) + Glyph(input.uv - float2(reach.x, 0))
                    + Glyph(input.uv + float2(0, reach.y)) + Glyph(input.uv - float2(0, reach.y))
                    + Glyph(input.uv + reach) + Glyph(input.uv - reach)
                    + Glyph(input.uv + float2(reach.x, -reach.y)) + Glyph(input.uv + float2(-reach.x, reach.y));

                half4 outline = half4(_OutlineColor.rgb, _OutlineColor.a * saturate(near));
                half4 color = lerp(outline, half4(input.color.rgb, 1), glyph);
                color.a *= input.color.a;
                return color;
            }
            ENDHLSL
        }
    }
}
