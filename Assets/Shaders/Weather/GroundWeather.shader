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

            half4 GetSnow(float2 p, float paved, float free)
            {
                float depth = GetSnowDepth(p, paved, free);
                if (depth <= 0)
                {
                    // Крошка вокруг пятен
                    return depth > -0.07 && Hash(floor(p * PIXELS) + 5.5) < 0.12 && _SnowCover < 0.7 ? half4(LightSnow(half3(0.8, 0.84, 0.9)), 1) : 0;
                }

                half3 snow = SnowTone(p);
                // Укатано и утоптано: темнее и без намётов
                snow = lerp(snow, half3(0.755, 0.785, 0.83) * (Noise(p * float2(2.1, 6.3)) > 0.68 ? 1.035 : 1), paved > 0.75 ? 1 : paved > 0.25 ? 0.55 : 0);
                // Сквозь пелену метели крыша иначе сливалась бы с землёй
                snow *= 1 - 0.09 * _Storm;
                bool isEdge = depth < 0.02;
                return half4(LightSnow(isEdge ? half3(0.74, 0.8, 0.88) : snow), 1);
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
                float ground = SamplePaved(center);
                if (random > lerp(0.7, 0.9, ground) || around.a < 0.6)
                {
                    return water;
                }

                // Лежит, а не стоит: в ширину втрое больше, чем в высоту
                float grown = saturate(_Wetness * 1.5 - random * 0.6);
                float2 radius = (1.3 + 1.5 * Hash(cell + 8.8)) * (1 + 0.4 * ground) * grown * float2(1, 0.34 + 0.12 * Hash(cell + 5.2)) + 0.001;
                float2 at = (p - center) / radius;
                float ripple = (Noise(p * float2(1.3, 3.1)) - 0.5) * 0.5;
                float inside = length(at) + ripple;
                if (inside > 1 || SampleWeatherMask(p).a < 0.6 || ground != paved)
                {
                    return water;
                }

                half3 color = _PuddleColor.rgb;
                // Дальний берег отражает небо, ближний темнее всего
                float2 above = (p + float2(0, 2 / PIXELS) - center) / radius;
                float look = Hash(cell + 7.4);
                bool isShine = look > 0.66 ? abs(at.y - 0.3 - at.x * 0.25) < 0.1 && abs(at.x) < 0.3 : look > 0.33 ? abs(at.y - 0.45) < 0.12 && abs(at.x - 0.15) < 0.36 || abs(at.y + 0.05) < 0.07 && abs(at.x + 0.3) < 0.18 : at.y > 0.28 && at.y < 0.52 && abs(at.x + 0.12) < 0.42 + ripple * 0.4 || at.y > 0.62 && at.y < 0.72 && abs(at.x - 0.2) < 0.2;
                color = isShine ? _PuddleLight.rgb : length(above) + ripple > 1 ? color * 0.6 : color;
                // Патина по краю медной лужи
                color = _PuddleLight.a > 0.5 && inside > 0.84 && Noise(p * 6.1) > 0.4 ? half3(0.27, 0.47, 0.38) : color;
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

            // Иней: сплошные пятна налёта с рваным краем, сквозь них видна трава. Вблизи светятся кончики травинок
            half4 GetFrost(float2 p, float paved, half4 usual, float across)
            {
                float depth = 0.52 - SnowRelief(p + 41.7) - (Noise(p * 9) - 0.5) * 0.12 + (1 - SampleWeatherMask(p).a) * 0.12;
                float toZebra = SAMPLE_TEXTURE2D_LOD(_PavedMask, sampler_PavedMask, (p - _WeatherRect.xy) / _WeatherRect.zw, 0).b;
                if (depth <= 0 || paved > 0.25 || toZebra > 0.5)
                {
                    return usual;
                }

                half3 cold = half3(0.72, 0.8, 0.88);
                half4 rime = half4(cold, (depth < 0.02 ? 0.2 : depth < 0.1 ? 0.28 : 0.35) * _Frost);
                float2 pixel = floor(p * PIXELS);
                // Кончики собраны в пучки. Издали одиночный пиксель мельче экранного и только рябит
                // Столбцы сдвинуты, чтобы пучки не встали рядами
                pixel.y += floor(Hash(float2(floor(pixel.x / 9), 6.2)) * 7);
                float2 tuft = floor(pixel / float2(9, 7));
                float2 at = pixel - tuft * float2(9, 7) - float2(1 + floor(Hash(tuft + 5.1) * 4), 1 + floor(Hash(tuft + 8.6) * 3));
                bool isTip = Hash(tuft + 9.1) < 0.22 && depth > 0.05 && (all(at == float2(0, 0)) || all(at == float2(2, 1 + floor(Hash(tuft + 2.2) * 2))) || all(at == float2(3, 0)) && Hash(tuft + 6.6) > 0.5);
                rime = isTip ? lerp(rime, half4(0.84, 0.92, 0.98, 0.8 * _Frost), saturate(2.5 - fwidth(across) * PIXELS)) : rime;
                return rime;
            }

            half4 GroundFragment(Varyings input) : SV_Target
            {
                float2 p = SnapToPixel(input.world);
                float paved = SamplePaved(p);
                // Край тропинки под снегом неровный, а у проезжей части его держит бордюр
                float trodden = paved > 0.75 ? paved : min(0.5, SamplePaved(p + (float2(Noise(p * 3.1), Noise(p * 3.1 + 17.3)) - 0.5) * 0.45));
                half4 snow = _SnowCover > 0.001 ? GetSnow(p, trodden, SampleWeatherMask(p).a) : 0;
                half4 color = snow;
                if (color.a <= 0)
                {
                    color = _AutumnLeaves > 0.001 ? GetFallen(p) : 0;
                    color = color.a <= 0 && _Wetness > 0.001 ? GetWater(p, paved) : color;
                }

                color = color.a <= 0.2 && _Frost > 0.001 ? GetFrost(p, paved, color, input.world.x) : color;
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
