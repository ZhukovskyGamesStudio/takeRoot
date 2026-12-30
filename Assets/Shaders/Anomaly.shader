// Аномалии: жарка, студень, электра и зыбь. Всё считается по пикселям 1/32 клетки и меняется рывками, как спрайтовая анимация
Shader "TakeRoot/Anomaly"
{
    Properties
    {
        [HideInInspector] _Kind("Kind", Float) = 0
        [HideInInspector] _Tint("Tint", Color) = (1,1,1,1)
        [HideInInspector] _Shape("Radius, Seed", Vector) = (2,0,0,0)
        [HideInInspector] _Charge("Charge", Float) = 0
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
            #pragma vertex AnomalyVertex
            #pragma fragment AnomalyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define PIXELS 32.0
            #define FRAMES 10.0

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float _Kind;
                float4 _Tint;
                float4 _Shape;
                float _Charge;
            CBUFFER_END

            Varyings AnomalyVertex(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // Края из целых пикселей: полупрозрачность только из нескольких ступеней
            float Steps(float value, float count) { return floor(saturate(value) * count + 0.5) / count; }

            // Искры в столбцах: у каждого своя скорость
            float Sparks(float2 p, float radius, float time, float speed, float density)
            {
                float2 cell = floor(p * PIXELS / 3.0);
                float column = Hash(float2(cell.x, 7.0));
                float y = p.y + radius * 0.4 - frac(time * speed * (0.4 + column) + column * 9.0) * radius * 2.2;
                return step(1.0 - density, column) * step(abs(y), 2.0 / PIXELS) * step(abs(p.x), radius * 0.9);
            }

            half4 Scorcher(float2 p, float d, float r, float time)
            {
                float heat = 1.0 - d / r;
                float flame = Noise(float2(p.x * 3.0, p.y * 3.0 - time * 2.2)) * 0.6 + Noise(p * 7.0 - float2(0, time * 3.5)) * 0.4;
                float glow = Steps(heat * 1.2 * (0.35 + flame), 4.0);
                float crack = step(0.0, heat) * step(abs(Noise(p * 2.6) - 0.5), 0.045 + 0.02 * flame);
                half3 color = lerp(_Tint.rgb * 0.75, half3(1.0, 0.86, 0.4), Steps(heat * flame * 1.6, 3.0));
                float alpha = max(glow * 0.6, crack * 0.95);
                float spark = Sparks(p, r, time, 0.55, 0.22);
                return half4(lerp(color, half3(1.0, 0.9, 0.5), spark), max(alpha, spark));
            }

            half4 Jelly(float2 p, float d, float r, float time)
            {
                float edge = r * (0.82 + 0.16 * Noise(p * 1.7 + 4.0) + 0.05 * sin(time * 1.6 + p.x * 2.0));
                float body = step(d, edge);
                float rim = step(edge - 0.07, d) * body;
                // Пузыри всплывают в разных местах своих клеток и лопаются
                float2 bubble = floor(p * 1.4);
                float phase = frac(time * 0.22 + Hash(bubble));
                float2 inside = frac(p * 1.4) - 0.5 - (float2(Hash(bubble + 7.0), Hash(bubble + 13.0)) - 0.5) * 0.55;
                float size = phase * 0.2;
                float ring = step(length(inside), size) * step(size - 0.05, length(inside)) * step(0.55, Hash(bubble + 3.0)) * body;
                float light = Steps(Noise(p * 2.0 + time * 0.35), 3.0);
                // Блик сверху и тень снизу: это слизь, а не пятно краски
                float shine = step(0.62, Noise(p * float2(1.6, 3.4) + float2(time * 0.2, 9.0))) * step(0.15, p.y) * step(d, edge - 0.3);
                float shade = step(edge - 0.32, d) * step(p.y, -0.1) * body;
                half3 color = _Tint.rgb * (0.36 + 0.3 * light) * (1.0 - 0.35 * shade);
                color = lerp(color, _Tint.rgb * 0.85, max(rim * 0.8, ring * 0.8));
                color = lerp(color, _Tint.rgb + 0.25, shine * 0.7);
                return half4(color, body * (0.68 + 0.24 * max(max(rim, ring), shine)));
            }

            half4 Electra(float2 p, float d, float r, float time)
            {
                float frame = floor(time * FRAMES);
                float angle = atan2(p.y * 1.5, p.x);
                float power = 0.45 + 0.55 * _Charge;
                float bolts = 0.0;
                for (int i = 0; i < 7; i++)
                {
                    float seed = Hash(float2(i, floor(frame / 2.0) + i));
                    float way = seed * 6.2832 - 3.1416;
                    float bend = (Noise(float2(d * 5.0, i * 9.0 + frame)) - 0.5) * 1.3;
                    float off = abs(frac((angle - way - bend) / 6.2832 + 0.5) - 0.5) * 6.2832 * d;
                    float reach = r * (0.35 + 0.75 * power * Hash(float2(i + 5, frame)));
                    bolts = max(bolts, step(off, 1.8 / PIXELS) * step(d, reach) * step(seed, power + 0.25));
                }
                float core = Steps((1.0 - d / (r * 0.55)) * (0.5 + power * 0.5) * (0.7 + 0.3 * Hash(float2(frame, 1))), 4.0);
                float ground = step(d, r) * step(r - 0.09, d) * step(0.5, Noise(float2(angle * 9.0, frame * 0.4)));
                float flash = step(0.97, _Charge) * step(d, r) * 0.55;
                half3 color = lerp(_Tint.rgb, half3(1, 1, 1), max(bolts, flash));
                return half4(color, max(max(bolts, core * 0.75), max(ground * 0.7, flash)));
            }

            half4 Ripple(float2 p, float d, float r, float time)
            {
                float wave = d * 3.2 - time * 0.9 + Noise(p * 1.3) * 1.6;
                float ring = step(abs(frac(wave) - 0.5), 0.07) * step(0.32, Noise(p * 2.3 - time * 0.15));
                float fade = saturate(1.0 - d / r);
                float veil = Steps(fade * (0.5 + 0.5 * Noise(p * 1.5 + time * 0.2)), 3.0);
                float dust = step(0.988, Hash(floor(p * PIXELS / 2.0) + floor(time * 0.8))) * step(d, r);
                float line_ = ring * step(d, r) * (0.35 + 0.5 * fade);
                half3 color = lerp(_Tint.rgb * 0.55, _Tint.rgb + 0.15, max(ring, dust));
                return half4(color, max(max(Steps(line_, 4.0), dust * 0.9), veil * 0.5));
            }

            half4 AnomalyFragment(Varyings input) : SV_Target
            {
                float2 p = (floor(input.uv * PIXELS) + 0.5) / PIXELS;
                float time = floor(_Time.y * FRAMES) / FRAMES + _Shape.y;
                // Круг на земле под нашей камерой сплюснут
                float d = length(p * float2(1.0, 1.45));
                float r = _Shape.x;
                half4 color = _Kind < 0.5 ? Scorcher(p, d, r, time) : _Kind < 1.5 ? Jelly(p, d, r, time) : _Kind < 2.5 ? Electra(p, d, r, time) : Ripple(p, d, r, time);
                clip(color.a - 0.02);
                return color;
            }
            ENDHLSL
        }
    }
}
