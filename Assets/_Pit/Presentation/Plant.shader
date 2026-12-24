// What sorts on the units' layer: a map's Walls and Decor and, with no wind in their material (SortedSpriteMaterial), the
// units and projectiles among them; the short tufts, one mesh on the ground layer (TuftMesh); and the tall grass and wheat,
// strips of clumps cut from one sheet (MeadowStrips), which bend by their height and give way under who is in them
// (GrassVertex). Unity draws none of them while the press's buffer isn't bound; it is as long as a GrassPress lives, or a
// test's PressBuffers. Without a game, so in the material's preview, there may be nothing to see. Drawn as the sprite's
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
        // 1 only for the strips of tall grass (Wind.CreateGrassMaterial), with how far a clump's tip leans at a bend of 1, as a
        // share of its height. A value and not a keyword: every one of these materials draws with the same shader variant.
        [HideInInspector] _Grass ("Grass", Float) = 0
        [HideInInspector] _GrassLean ("Grass Lean", Float) = 0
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
                // Only a strip's mesh has these (FillStrips.Corner), so only the grass may read them; all in texels. Its uv is
                // the corner's place from the lower left of the clump as it is drawn.
                float4 clump : TEXCOORD1; // its picture on the sheet: left, bottom, width, height
                float2 drawn : TEXCOORD2; // the height it is drawn at, its foot's distance from its left side
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
                // The plant's own, the same at each of its pixels. The grass packs other values in them (GrassVertex), so that
                // the sprites pay for no more.
                nointerpolation float bend : TEXCOORD2;
                nointerpolation float gust : TEXCOORD3;
                nointerpolation uint seed : TEXCOORD4;
                nointerpolation uint2 bare : TEXCOORD5; // the grass only: the places where nothing of the clump is drawn (NoteBare)
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            TEXTURE2D(_SwayMask);
            SAMPLER(sampler_SwayMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                WIND_PROPERTIES
                float4 _SpriteFrame;
                float _Grass;
                float _GrassLean;
            CBUFFER_END

            // Whoever is in the tall grass, for all materials alike (PressBuffers); BinStamps packs the stamps.
            StructuredBuffer<uint> _PressStamps;
            float4 _PressWindow; // the part of the world where grass is pressed: lower left, upper right; no part at 0
            float4 _PressGrid;   // bins per unit (xy), bins in a row, where the stamps start
            float4 _PressShape;  // the outer share of a patch where the grass rises, the tips' lean as a share of the height, the share of its picture a flat clump doesn't show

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
            // The clumps of grass stand on the art's pixels, so many to a tile, and sway almost together: their phases are up to
            // this far apart, in radians.
            static const float TexelsPerUnit = 64;
            static const float GrassPhaseSpread = 0.6;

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

            // Keeps the two bare places nearest to a clump's middle, in the clump's own texels from its lower left as it is drawn: their
            // middle (from -128 on) and half size, whole texels. A place both ends of the root find is kept once.
            void NoteBare(uint stamp, float2 middle, float down, float2 size, inout uint2 bare, inout float2 far)
            {
                float2 reach = float2(stamp & 255, stamp >> 8 & 255) / 2.0 * down;
                middle.y += (stamp >> 16 & 255) / 2.0;
                float2 apart = abs(middle - size * 0.5);
                // A clump leans by less than its height.
                if (min(reach.x, reach.y) < 0.5 || any(apart > size * 0.5 + reach + float2(size.y, 0)) || any(middle < -127) || any(middle > 126))
                {
                    return;
                }

                uint2 at = uint2(round(middle) + 128);
                uint2 whole = uint2(ceil(reach));
                uint place = at.x | at.y << 8 | whole.x << 16 | whole.y << 24;
                float way = length(apart);
                if (place == bare.x || place == bare.y)
                {
                    return;
                }

                if (way < far.x)
                {
                    bare = uint2(place, bare.x);
                    far = float2(way, far.x);
                }
                else if (way < far.y)
                {
                    bare.y = place;
                    far.y = way;
                }
            }

            bool IsBare(uint place, float2 texel)
            {
                float2 way = (texel + 128 - float2(place & 255, place >> 8 & 255)) / max(float2(place >> 16 & 255, place >> 24), 0.5);
                way *= way;
                // Rounder than a rectangle and fuller than an ellipse, which would leave a square icon's corners covered.
                return place != 0 && dot(way, way) < 1;
            }

            // What the strongest stamp does to blades of a height (texels) at their root: the share of it they lose, how far down they
            // are, and the same with the side they lean to. Notes the bare places on the way, for which it has the clump's lower left
            // in the window and its size, in texels.
            float3 PressAt(float2 root, float2 corner, float2 size, inout uint2 bare, inout float2 far)
            {
                float2 from = root - _PressWindow.xy;
                float height = size.y;
                float3 press = 0;
                [branch]
                if (all(from >= 0) && all(root < _PressWindow.zw))
                {
                    uint2 bin = uint2(from * _PressGrid.xy);
                    uint first = bin.y * uint(_PressGrid.z) + bin.x;
                    uint last = _PressStamps[first + 1];
                    from *= TexelsPerUnit;
                    [loop]
                    for (uint i = _PressStamps[first]; i < last; i++)
                    {
                        uint at = uint(_PressGrid.w) + 4 * i;
                        uint foot = _PressStamps[at];
                        uint reach = _PressStamps[at + 1];
                        uint down = _PressStamps[at + 2];
                        uint empty = _PressStamps[at + 3];
                        float2 place = float2(foot & 65535, foot >> 16) / 8.0;
                        if (empty != 0)
                        {
                            NoteBare(empty, place - corner, (down & 65535) / 65535.0, size, bare, far);
                        }

                        float2 way = from - place;
                        float before = (reach >> 8 & 255) / 2.0 + (down >> 16 & 255) / 255.0 * height;
                        way /= float2((reach & 255) / 2.0, way.y < 0 ? before : (reach >> 16 & 255) / 2.0);
                        float pressed = saturate((1 - length(way)) / _PressShape.x) * (down & 65535) / 65535.0;
                        float loss = pressed * (reach >> 24) / 255.0;
                        if (loss > press.x)
                        {
                            press = float3(loss, pressed, pressed * clamp(way.x / (1 - 0.5 * _PressShape.x), -1, 1));
                        }
                    }
                }

                return press;
            }

            // A clump leans as one: its quad's top goes to the side, and GrassTexel moves the rows in it by whole texels. The press is
            // read at both ends of its root and its height goes from the one's to the other's, so a dent has no steps.
            Varyings GrassVertex(Attributes input)
            {
                float height = input.drawn.x;
                float2 fromFoot = float2(input.uv.x - input.drawn.y, input.uv.y) / TexelsPerUnit;
                float2 foot = TransformObjectToWorld(input.positionOS - float3(fromFoot, 0)).xy;
                foot = round(foot * SeedGrid) / SeedGrid;
                uint seed = JenkinsHash(asuint(int2(round(foot * SeedGrid))));
                float gust = WindGust(foot, _WindFlow, _WindGustSize.xy);
                float lean = WindBend(foot, gust, ConstructFloat(seed) * GrassPhaseSpread, _WindTime, _WindStrength) * _GrassLean * height;
                float2 size = float2(input.clump.z, height);
                float2 leftEnd = foot - float2(input.drawn.y, 0) / TexelsPerUnit;
                float2 corner = (leftEnd - _PressWindow.xy) * TexelsPerUnit;
                uint2 bare = 0;
                float2 far = 1e6;
                float3 left = PressAt(leftEnd, corner, size, bare, far);
                float3 right = PressAt(leftEnd + float2(input.clump.z, 0) / TexelsPerUnit, corner, size, bare, far);
                // The wind has no hold on blades that lie: a rule, no matter of taste, so it is in no config.
                lean = lerp(lean, 0, (left.y + right.y) * 0.5) + (left.z + right.z) * 0.5 * _PressShape.y * height;
                float2 ends = max(round(height * (1 - float2(left.x, right.x))), 1); // never 0: the fragment stage divides by them
                float top = max(ends.x, ends.y);
                input.uv.y = min(input.uv.y, top);
                input.positionOS.y -= input.uv.y > 0 ? (height - top) / TexelsPerUnit : 0;
                input.positionOS.x += lean * input.uv.y / top / TexelsPerUnit;

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.bend = lean;
                // Three heights below 128 and the press in eighths: as much as a float holds exactly.
                float2 lost = 1 - ends / height;
                o.gust = ends.x + 128 * ends.y + 16384 * input.clump.w + 2097152 * round(7 * max(lost.x, lost.y));
                o.seed = uint(input.clump.x) | uint(input.clump.y) << 12 | uint(input.clump.z) << 24;
                o.bare = bare;
                return o;
            }

            // The texel of the sheet at a pixel of a clump, never one outside of its picture. Each row of the clump as it is drawn
            // is a whole one of the picture: a lower clump leaves some out, a higher one repeats some.
            float2 GrassTexel(Varyings input)
            {
                float2 corner = float2(input.seed & 4095, input.seed >> 12 & 4095);
                float width = input.seed >> 24;
                uint packed = uint(input.gust);
                float2 ends = float2(packed & 127, packed >> 7 & 127);
                float pictureHeight = packed >> 14 & 127;
                // Pressed blades show less of their dark roots, or a dent would be a hole.
                float hidden = floor(pictureHeight * _PressShape.z * (packed >> 21) / 7.0);
                float top = max(ends.x, ends.y);
                float row = clamp(floor(input.uv.y), 0, top - 1) + 0.5;
                float column = floor(input.uv.x + input.bend * input.uv.y / top - round(input.bend * row / top)) + 0.5;
                float height = round(lerp(ends.x, ends.y, saturate(column / width)));
                clip(float3(column, width - column, height - row));
                // Where the clump leans to: the texel as it is seen, not the one of the picture.
                float2 seen = floor(float2(input.uv.x + input.bend * input.uv.y / top, input.uv.y)) + 0.5;
                clip(IsBare(input.bare.x, seen) || IsBare(input.bare.y, seen) ? -1 : 1);
                return corner + float2(column, hidden + floor(row * (pictureHeight - hidden) / height) + 0.5);
            }

            Varyings PlantVertex(Attributes input)
            {
                [branch]
                if (_Grass > 0)
                {
                    return GrassVertex(input);
                }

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
                o.bare = 0;

                return o;
            }

            half4 PlantFragment(Varyings input) : SV_Target
            {
                // Not _MainTex_TexelSize: it would take the shader out of the SRP Batcher.
                float2 size;
                _MainTex.GetDimensions(size.x, size.y);
                [branch]
                if (_Grass > 0)
                {
                    input.uv = GrassTexel(input) / size;
                }
                else
                {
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
                }

                return CommonLitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
