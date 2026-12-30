// Снег и лужи на земле: слой между землёй и всем, что на ней стоит. Рисунки земли под ним не меняются
Shader "TakeRoot/GroundWeather"
{
    Properties
    {
        [HideInInspector] _MainTex("Diffuse", 2D) = "white" {}
        [HideInInspector] _MaskTex("Mask", 2D) = "white" {}
        [HideInInspector] _NormalMap("Normal Map", 2D) = "bump" {}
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

            #pragma vertex GroundVertex
            #pragma fragment GroundFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                float2 world : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "WeatherCommon.hlsl"

            Varyings GroundVertex(Attributes input)
            {
                Varyings o = CommonLitVertex(input);
                o.world = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            half4 Light(half4 color, Varyings input)
            {
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(color.rgb, color.a, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                return CombinedShapeLightShared(surfaceData, inputData);
            }

            half4 GetSnow(float2 p, float paved)
            {
                float relief = SnowRelief(p);
                // Дороги укатаны: снег на них тоньше и сквозь него видно асфальт
                float depth = _SnowCover * 1.45 - 0.25 - relief * 0.95 - paved * (0.3 + 0.25 * Noise(p * float2(0.7, 2.3) + 3.7));
                if (depth <= 0)
                {
                    return 0;
                }

                // Свет слева сверху, как у всех рисунков
                float slope = (relief - SnowRelief(p + float2(-0.16, 0.2))) * 3.2 + 0.52;
                half3 snow = SnowTone(slope + (Hash(floor(p * PIXELS)) - 0.5) * 0.1);
                snow = lerp(snow, snow * half3(0.86, 0.88, 0.92), paved);
                bool isEdge = depth < 0.035;
                return half4(isEdge ? half3(0.74, 0.8, 0.88) : snow, isEdge ? 0.8 : 1);
            }

            half4 GetWater(float2 p, float paved)
            {
                float hollow = Noise(p * float2(0.45, 0.62) + 41.7) * 0.6 + Noise(p * 1.7 + 9.1) * 0.4;
                float level = 1 - _Wetness * lerp(0.2, 0.42, paved);
                if (hollow < level)
                {
                    // Мокрая земля просто темнее
                    return half4(0, 0, 0, 0.2 * _Wetness);
                }

                float2 pixel = floor(p * PIXELS);
                half3 water = _PuddleColor.rgb;
                bool isEdge = hollow < level + 0.018;
                water *= isEdge ? 0.62 : 1;
                // Отражённое небо полосами
                float sky = Noise(float2(p.x * 0.7 + _WeatherTime * 0.05, p.y * 3.4));
                water *= sky > 0.66 && !isEdge ? 1.28 : 1;
                // Круги от капель
                float2 cell = floor(pixel / 16);
                float turn = _WeatherTime * 2.2 + Hash(cell) * 9;
                float2 center = 4 + 8 * float2(Hash(cell + floor(turn) * 1.7), Hash(cell.yx + floor(turn) * 2.3));
                float2 offset = (pixel - cell * 16 - center) * float2(1, 1.6);
                float ring = abs(length(offset) - frac(turn) * 6);
                water *= !isEdge && ring < 0.6 && Hash(cell + floor(turn)) < _RainOnGround ? 1.55 : 1;
                return half4(water, _PuddleColor.a);
            }

            half4 GroundFragment(Varyings input) : SV_Target
            {
                float2 p = SnapToPixel(input.world);
                half4 mask = SampleWeatherMask(p + (Noise(p * 2.7) - 0.5) * 0.8);
                half4 color = _SnowCover > 0.001 ? GetSnow(p, mask.g) : 0;
                if (color.a <= 0 && _Wetness > 0.001)
                {
                    color = GetWater(p, mask.g);
                }

                clip(color.a - 0.004);
                return Light(color, input);
            }
            ENDHLSL
        }
    }
}
