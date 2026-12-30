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

            half4 _DaylightColor;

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
                // С дорог снег сходит раньше, а в полную зиму лежит сплошь
                float depth = _SnowCover * 1.45 - 0.25 - relief * 0.95 - paved * 0.55 * saturate(2.2 - _SnowCover * 2.4);
                if (depth <= 0)
                {
                    return 0;
                }

                // Ночью снег светлее травы, но не светится
                half3 snow = SnowTone(p) * lerp(0.8, 1, saturate(dot(_DaylightColor.rgb, 0.5)));
                // Укатано и утоптано: темнее и без намётов
                snow = lerp(snow, half3(0.8, 0.825, 0.86) * (Noise(p * float2(2.1, 6.3)) > 0.68 ? 1.035 : 1), step(0.32, paved) * (paved > 0.75 ? 1 : 0.55));
                bool isEdge = depth < 0.035;
                return half4(isEdge ? half3(0.74, 0.8, 0.88) : snow, isEdge ? 0.8 : 1);
            }

            half4 GetWater(float2 p, float paved)
            {
                // Мокрая земля просто темнее
                half4 water = half4(0, 0, 0, 0.17 * _Wetness);
                const float2 size = float2(13, 9);
                float2 cell = floor(p / size);
                float random = Hash(cell + 3.3);
                float2 center = (cell + 0.3 + 0.4 * float2(Hash(cell + 1.9), Hash(cell.yx + 6.4))) * size;
                half4 around = SampleWeatherMask(center);
                if (random > lerp(0.5, 0.85, around.g) || around.a < 0.6)
                {
                    return water;
                }

                // Лежит, а не стоит: в ширину втрое больше, чем в высоту
                float grown = saturate(_Wetness * 1.5 - random * 0.6);
                float2 radius = (1.3 + 1.5 * Hash(cell + 8.8)) * grown * float2(1, 0.34) + 0.001;
                float2 at = (p - center) / radius;
                float ripple = (Noise(p * float2(1.3, 3.1)) - 0.5) * 0.5;
                float inside = length(at) + ripple;
                if (inside > 1 || SampleWeatherMask(p).a < 0.6)
                {
                    return water;
                }

                half3 color = _PuddleColor.rgb;
                // Дальний берег отражает небо, ближний темнее всего
                float2 above = (p + float2(0, 2 / PIXELS) - center) / radius;
                bool isShine = at.y > 0.28 && at.y < 0.52 && abs(at.x + 0.12) < 0.42 + ripple * 0.4 || at.y > 0.62 && at.y < 0.72 && abs(at.x - 0.2) < 0.2;
                color = isShine ? _PuddleLight.rgb : length(above) + ripple > 1 ? color * 0.6 : color;
                // Патина по краю медной лужи
                color = _PuddleLight.a > 0.5 && inside > 0.72 && Noise(p * 3.7) > 0.55 ? half3(0.27, 0.47, 0.38) : color;
                float2 pixel = floor(p * PIXELS);
                float2 drop = floor(pixel / 16);
                float turn = _WeatherTime * 2.2 + Hash(drop) * 9;
                float2 offset = (pixel - drop * 16 - 4 - 8 * float2(Hash(drop + floor(turn) * 1.7), Hash(drop.yx + floor(turn) * 2.3))) * float2(1, 2.2);
                bool isRing = abs(length(offset) - frac(turn) * 6) < 0.6 && Hash(drop + floor(turn)) < _RainOnGround * 0.7;
                return half4(isRing ? lerp(color, _PuddleLight.rgb, 0.6) : color, _PuddleColor.a);
            }

            // Опавшее лежит кучками под кронами, по лужайке только отдельные листья
            half4 GetFallen(float2 p)
            {
                float2 pixel = floor(p * PIXELS / 2);
                float pile = SAMPLE_TEXTURE2D_LOD(_LeafPiles, sampler_LeafPiles, (p - _WeatherRect.xy) / _WeatherRect.zw, 0).r;
                float amount = saturate(pile * 1.5 - Noise(p * float2(1.1, 2.2)) * 0.75) * 0.85 + 0.004;
                float random = Hash(pixel + 0.7);
                if (random > amount * saturate(_AutumnLeaves * 1.5))
                {
                    return 0;
                }

                float kind = Hash(pixel.yx + 4.1);
                half3 leaf = kind > 0.72 ? half3(0.72, 0.36, 0.15) : kind > 0.38 ? half3(0.74, 0.55, 0.2) : half3(0.5, 0.34, 0.18);
                return half4(leaf * (_AutumnLeaves > 1 ? 0.75 : 1), 1);
            }

            half4 GroundFragment(Varyings input) : SV_Target
            {
                float2 p = SnapToPixel(input.world);
                half4 mask = SampleWeatherMask(p + (Noise(p * 2.7) - 0.5) * 0.35);
                half4 snow = _SnowCover > 0.001 ? GetSnow(p, mask.g) : 0;
                half4 color = snow;
                if (color.a <= 0)
                {
                    color = _AutumnLeaves > 0.001 ? GetFallen(p) : 0;
                    color = color.a <= 0 && _Wetness > 0.001 ? GetWater(p, mask.g) : color;
                }

                clip(color.a - 0.004);
                half4 lit = Light(color, input);
                // Фонарь не выжигает снег добела
                lit.rgb = snow.a > 0 ? min(lit.rgb, color.rgb * 1.02) : lit.rgb;
                lit.rgb = TakeColor(lit.rgb, p);
                return lit;
            }
            ENDHLSL
        }
    }
}
