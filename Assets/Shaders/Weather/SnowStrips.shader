// Колеи на снегу, бортики и намёты у стен
Shader "TakeRoot/SnowStrips"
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
                // Вдоль, поперёк, половина ширины и вид ленты
                float4 strip : TEXCOORD1;
                // Куда растёт поперёк, начало и конец ленты
                float4 outward : TEXCOORD2;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                float2 world : TEXCOORD4;
                float4 strip : TEXCOORD5;
                float4 outward : TEXCOORD6;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "WeatherCommon.hlsl"

            Varyings GroundVertex(Attributes input)
            {
                Varyings o = CommonLitVertex(input);
                o.world = TransformObjectToWorld(input.positionOS).xy;
                o.strip = input.strip;
                o.outward = input.outward;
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

            // Колеи, бортики и намёты: лента вдоль дороги или стены
            half4 GetStrip(float along, float aside, float half_, float kind, float4 outward, float2 p)
            {
                float pixels = 1 / PIXELS;
                if (kind < 0.5)
                {
                    float edge = half_ - abs(aside);
                    // Бортик тротуара: снег чуть выше, под ним тень. На перекрёстке его нет
                    if (edge < 6 * pixels)
                    {
                        bool isCrossing = SamplePaved(p + outward.xy * sign(aside) * 1.2) > 0.75;
                        return isCrossing ? 0 : edge < 3 * pixels ? half4(0.95, 0.96, 0.97, 1) : edge < 5 * pixels ? half4(0.69, 0.725, 0.78, 1) : 0;
                    }

                    float side = sign(aside);
                    float wobble = (Noise(float2(along * 0.4, side * 7)) - 0.5) * 0.35;
                    float rut = abs(abs(aside) - 1.55 - wobble);
                    float rough = (Noise(float2(along * 1.7, aside * 6 + side * 13)) - 0.5) * 0.22;
                    float covered = Noise(float2(along * 0.23, side * 21 + 4));
                    // К концу дороги колея сходит на нет
                    float width = saturate(min(along - outward.z, outward.w - along) / 1.6 - 0.6) * 0.33 * saturate((covered - 0.16) * 6) + rough - 0.25 * step(min(along - outward.z, outward.w - along), 1);
                    return rut < width - 0.12 ? half4(0.4, 0.42, 0.45, 1) : rut < width ? half4(0.62, 0.65, 0.695, 1) : 0;
                }

                if (kind < 1.5)
                {
                    // Край площадки под снегом
                    return abs(aside) < 3 * pixels ? (aside > 0 ? half4(0.98, 0.985, 0.99, 1) : aside > -2 * pixels ? half4(0.6, 0.65, 0.73, 1) : half4(0.74, 0.78, 0.84, 1)) : 0;
                }

                if (kind < 3.5 && kind > 2.5)
                {
                    // Боковая стена: снег то заходит на её срез, то чуть не доходит. Вплотную к стене узкая тень
                    float climb = floor((Noise(float2(p.y * 1.1, half_ * 5 + 2)) * 0.65 + Noise(float2(p.y * 3.7, half_ * 3 + 9)) * 0.35 - 0.42) * 16) * pixels;
                    climb = max(climb, -2 * pixels);
                    if (aside < 0)
                    {
                        bool isCut = SampleWeatherMask(p - outward.xy * 0.45).r < 0.5;
                        return !isCut || -aside > climb ? 0 : -aside > climb - pixels ? half4(0.72, 0.765, 0.84, 1) : half4(0.9, 0.917, 0.94, 1);
                    }

                    // Там, где снег поднялся на стену, тени под ним нет
                    float gap = max(0, -climb) + (climb > 0 ? 0 : 2 * pixels);
                    return aside < max(0, -climb) ? half4(0.6, 0.645, 0.73, 1) : aside < gap ? half4(0.7, 0.745, 0.82, 1) : 0;
                }

                // Намёт у стены, aside — высота над землёй
                float height = floor((4.5 + 4 * Noise(float2(along * 0.7, 3)) + 1.5 * Noise(float2(along * 3.1, 9))) * saturate(_SnowCover * 1.3)) * pixels;
                return aside < height - 1.5 * pixels ? half4(0.925, 0.94, 0.955, 1) : aside < height ? half4(0.98, 0.985, 0.99, 1) : 0;
            }

            half4 GroundFragment(Varyings input) : SV_Target
            {
                clip(_SnowCover - 0.45);
                float2 p = SnapToPixel(input.world);
                // Дорога уходит за карту, а снега там нет
                float2 inside = (p - _WeatherRect.xy) / _WeatherRect.zw;
                clip(min(min(inside.x, inside.y), min(1 - inside.x, 1 - inside.y)));
                // Лента тоже по сетке пикселей
                float2 shift = p - input.world;
                input.strip.xy += float2(dot(shift, float2(input.outward.y, -input.outward.x)), dot(shift, input.outward.xy));
                half4 color = GetStrip(input.strip.x, input.strip.y, input.strip.z, input.strip.w, input.outward, p);
                clip(color.a - 0.5);
                color.rgb = LightSnow(color.rgb);
                half4 lit = Light(color, input);
                lit.rgb = min(lit.rgb, color.rgb * 1.02);
                lit.rgb = TakeColor(lit.rgb, p);
                return lit;
            }
            ENDHLSL
        }
    }
}
