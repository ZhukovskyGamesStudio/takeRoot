// Обычный освещённый спрайт на улице, поверх которого лежит снег, а осенью желтеет листва. Сам файл рисунка не меняется
Shader "TakeRoot/SeasonSprite"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        _Cap("Snow cap in pixels", Float) = 5
        _Flat("Snow all over", Range(0, 1)) = 0
        _Leaves("Leaves change colour", Range(0, 1)) = 1
        _Mottled("Colour changes in patches", Range(0, 1)) = 0
        _OneHue("The same yellow for everyone", Range(0, 1)) = 0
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

            #pragma vertex SeasonVertex
            #pragma fragment SeasonFragment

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
                float2 world : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "WeatherCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Cap;
                float _Flat;
                float _Leaves;
                float _Mottled;
                float _OneHue;
            CBUFFER_END

            Varyings SeasonVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.world = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            bool IsLeaf(half3 c)
            {
                return c.g > c.r * 1.04 && c.g > c.b * 1.12 && c.g > 0.08;
            }

            half3 PaintAutumn(half3 c, float2 p, float2 tree)
            {
                // Деревья желтеют вразнобой, каждое целиком, а трава пятнами
                float kind = lerp(Hash(floor(tree) + 7.7), Noise(p * 0.5) * 0.6 + Noise(p * 1.9) * 0.4, _Mottled);
                kind = _OneHue > 0.5 ? 0.5 : kind;
                float light = dot(c, half3(0.35, 0.5, 0.15));
                half3 yellow = half3(1.75, 1.3, 0.42), orange = half3(1.85, 0.98, 0.35), brown = half3(1.4, 1.05, 0.6);
                half3 hue = _Mottled > 0.5 ? (kind > 0.55 ? half3(1.22, 1.08, 0.55) : half3(1.1, 1.08, 0.57)) : kind > 0.62 ? orange : kind > 0.4 ? yellow : brown;
                float turned = saturate((min(_AutumnLeaves, 1) * 1.6 - Noise(p * 0.23 + 3.1) * 0.6) * _Leaves);
                half3 leaf = saturate(light * hue);
                // Зимой висит то, что не облетело: бурое и сухое
                leaf = lerp(leaf, light * half3(1.12, 0.92, 0.72), saturate(_AutumnLeaves - 1));
                return lerp(c, leaf, turned);
            }

            // Лежит ли снег на этом пикселе: сверху над ним пусто
            float GetCap(float2 uv, float2 p)
            {
                float width, height;
                _MainTex.GetDimensions(width, height);
                float thick = _SnowCover * _Cap * (0.55 + 0.75 * Noise(float2(p.x * 2.3, floor(p.y * 0.5) * 7.1)));
                float step = 1 / height;
                for (int i = 1; i <= 8; i++)
                {
                    if (i > thick)
                    {
                        return 0;
                    }

                    float above = uv.y + i * step;
                    if (above >= 1 || SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, float2(uv.x, above), 0).a < 0.35)
                    {
                        return i > thick - 1.4 ? 0.45 : 1;
                    }
                }

                return 0;
            }

            half4 SeasonFragment(Varyings input) : SV_Target
            {
                half4 main = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float2 p = SnapToPixel(input.world);
                bool isLeaf = _Leaves > 0 && IsLeaf(main.rgb);
                half3 painted = isLeaf && _AutumnLeaves > 0.001 ? PaintAutumn(main.rgb, p, TransformObjectToWorld(float3(0, 0, 0)).xy) : main.rgb;
                if (_SnowCover > 0.001 && main.a > 0.35)
                {
                    float light = dot(main.rgb, half3(0.3, 0.59, 0.11));
                    if (_Flat > 0.5)
                    {
                        // Рельеф черепицы и швы остаются видны сквозь снег
                        float relief = SnowRelief(p);
                        float depth = _SnowCover * 1.45 - 0.3 - relief * 0.95;
                        painted = depth > 0 ? SnowTone(p) * lerp(0.86, 1, saturate(light * 2.2)) : painted;
                    }
                    else if (_Cap > 0)
                    {
                        float cap = GetCap(input.uv, p);
                        // В листве снег ложится на светлые, верхние листья
                        float onLeaves = isLeaf && light > lerp(0.75, 0.3, _SnowCover) + Noise(p * 1.3) * 0.12 ? 0.55 : 0;
                        cap = max(cap, onLeaves);
                        painted = lerp(painted, cap > 0.6 ? half3(0.95, 0.97, 1) : half3(0.85, 0.885, 0.93), cap > 0 ? lerp(0.75, 1, cap) : 0);
                    }
                }

                half4 color = half4(painted, main.a) * input.color;
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(color.rgb, color.a, SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                return CombinedShapeLightShared(surfaceData, inputData);
            }
            ENDHLSL
        }
    }
}
