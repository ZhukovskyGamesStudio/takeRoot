// Аномалии из вещества: раскалённый пол, холодное желе, дуги над опалинами, травинки, застывшие в воздухе.
// Два слоя: что лежит на земле под предметами и что над ней. Искажение картинки рисует AnomalyWarp
Shader "TakeRoot/Anomaly"
{
    Properties
    {
        [HideInInspector] _MainTex("Diffuse", 2D) = "white" {}
        [HideInInspector] _MaskTex("Mask", 2D) = "white" {}
        [HideInInspector] _NormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _Kind("Kind", Float) = 0
        [HideInInspector] _IsAir("Is Air", Float) = 0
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
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex AnomalyVertex
            #pragma fragment AnomalyFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                float2 offset : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "AnomalyCommon.hlsl"
            #include "AnomalyRipple.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Kind;
                float _IsAir;
                float4 _Shape;
                float _Charge;
            CBUFFER_END

            Varyings AnomalyVertex(Attributes input)
            {
                Varyings o = CommonLitVertex(input);
                o.offset = input.positionOS.xy;
                return o;
            }

            // ---------- Жарка ----------
            float GetHeat(float2 p, float r, float seed)
            {
                return 1 - Flat(p) / r + (Noise(p * 1.3 + seed) - 0.5) * 0.55 + (Noise(p * 4.1 + seed) - 0.5) * 0.24;
            }

            void ScorcherGround(inout Paint paint, float2 p, float r, float seed, float time)
            {
                float heat = GetHeat(p, r, seed);
                if (heat < 0.06)
                {
                    return;
                }

                // Копоть и выгоревшая середина
                bool isEdge = heat < 0.2;
                Put(paint, heat < 0.42 ? half3(0.17, 0.13, 0.11) : half3(0.11, 0.08, 0.075), isEdge ? 0.4 : heat < 0.42 ? 0.72 : 0.92, 0);
                float2 crumb = floor(p * PIXELS / 2);
                if (!isEdge && Hash(crumb + seed) > 0.975)
                {
                    Put(paint, half3(0.36, 0.32, 0.29), 0.8, 0);
                }

                // Пол раскалён пятнами, каждое дышит само по себе
                float breath = 0.09 * sin(time * 1.4 + Noise(p * 0.8 + seed) * 9);
                float hot = heat * 0.62 + (Noise(p * 1.75 + seed * 1.7) - 0.5) * 1.45 + (Noise(p * 6.5) - 0.5) * 0.24 + breath;
                if (hot > 0.46 && heat > 0.24)
                {
                    half3 color = hot > 1.0 ? half3(1, 0.87, 0.5) : hot > 0.82 ? half3(0.98, 0.55, 0.16) : hot > 0.64 ? half3(0.8, 0.25, 0.08) : half3(0.42, 0.1, 0.06);
                    Put(paint, color, hot > 0.52 ? 0.96 : 0.8, hot > 0.64 ? 1 : 0.7);
                }
            }

            void ScorcherAir(inout Paint paint, float2 p, float r, float seed, float time)
            {
                for (int i = 0; i < 11; i++)
                {
                    float turn = time * (0.28 + 0.2 * Hash(float2(i, seed))) + Hash(float2(seed, i)) * 7;
                    float age = frac(turn);
                    float2 key = float2(i + floor(turn) * 13, seed);
                    float way = Hash(key) * 6.283, far = sqrt(Hash(key + 4)) * r * 0.6;
                    float2 at = float2(cos(way), sin(way) / FLATNESS) * far;
                    at += float2(0.16 * sin(age * 8 + i) + age * 0.25, age * (1.3 + 1.5 * Hash(key + 9)));
                    float2 away = ToPixels(p - at);
                    float size = age < 0.45 ? 2 : 1;
                    if (away.x >= 0 && away.x < size && away.y >= 0 && away.y < size + (age < 0.3 ? 1 : 0))
                    {
                        Put(paint, age < 0.3 ? half3(1, 0.9, 0.55) : age < 0.7 ? half3(1, 0.6, 0.2) : half3(0.75, 0.24, 0.1), 1, 1);
                    }
                }
            }

            // ---------- Студень ----------
            // Больше нуля — внутри лужи, в клетках от края
            float InJelly(float2 p, float r, float seed, float time)
            {
                return r * (0.62 + 0.36 * Noise(p * 0.8 + seed) + 0.12 * Noise(p * 2.1 + seed) + 0.012 * sin(time * 1.3 + p.x * 1.7)) - Flat(p);
            }

            void JellyGround(inout Paint paint, float2 p, float r, float seed, float time)
            {
                float inside = InJelly(p, r, seed, time);
                if (inside <= 0)
                {
                    // Иней кристалликами по краю, тень под валиком
                    float reach = 0.22 + 0.5 * Noise(p * 1.7 + seed);
                    float rime = -inside / reach;
                    // Кристаллы вытянуты от лужи, дальше шести пикселей только они
                    float needle = Noise(float2(atan2(p.y * FLATNESS, p.x) * r * 6, 3.1)), grain = Hash(floor(p * PIXELS / 2) + 3.1) * 0.35 + needle * 0.65;
                    grain = -inside > 6 / PIXELS ? needle - 0.1 : grain;
                    if (rime < 1 && grain > 0.25 + rime * 0.55)
                    {
                        Put(paint, grain > 0.62 + rime * 0.2 ? half3(0.93, 0.98, 1) : half3(0.68, 0.82, 0.88), 0.88, 0.12);
                    }

                    if (InJelly(p + float2(0, 3 / PIXELS), r, seed, time) > 0)
                    {
                        Put(paint, half3(0.03, 0.07, 0.08), 0.5, 0);
                    }

                    return;
                }

                // Валик: спереди видна толщина, сверху кромка поймала свет
                if (InJelly(p - float2(0, 4 / PIXELS), r, seed, time) <= 0)
                {
                    bool isLine = InJelly(p - float2(0, 1 / PIXELS), r, seed, time) <= 0;
                    Put(paint, isLine ? half3(0.04, 0.2, 0.22) : half3(0.07, 0.34, 0.34), 0.96, 0.35);
                    return;
                }

                if (inside < 0.05)
                {
                    Put(paint, p.y > 0 ? half3(0.5, 0.88, 0.8) : half3(0.12, 0.46, 0.44), 0.95, 0.45);
                    return;
                }

                float depth = saturate(inside / r) + (Noise(p * 1.4 + float2(time * 0.08, seed)) - 0.5) * 0.7 + (Noise(p * 4.4 + seed) - 0.5) * 0.22;
                half3 color = depth > 0.5 ? half3(0.36, 0.86, 0.7) : depth > 0.24 ? half3(0.2, 0.67, 0.58) : half3(0.12, 0.5, 0.48);
                Put(paint, color, depth > 0.24 ? 0.86 : 0.8, 0.6);

                // Блики короткими мазками лежат там, где поверхность выгнута
                float shine = Noise(float2(p.x * 2.6, p.y * 7.5) + seed * 2.3);
                if (shine > 0.83 && p.y > -r * 0.15 && inside > 0.16)
                {
                    Put(paint, half3(0.84, 1, 0.94), 0.95, 0.7);
                }

                // Пузырь вздувается, постоит и лопается
                float2 cell = floor(p * 0.95 + seed);
                float turn = time * 0.16 + Hash(cell) * 5;
                float age = frac(turn);
                float2 key = cell + floor(turn) * 7.3;
                float2 center = (cell + 0.3 + 0.4 * float2(Hash(key), Hash(key.yx + 2)) - seed) / 0.95;
                float2 away = ToPixels(p - center);
                float size = 2 + floor(min(age * 1.8, 1) * (2 + 3 * Hash(key + 5)));
                float distance = length(away + 0.5);
                if (Hash(key + 11) > 0.45 && inside > 0.3)
                {
                    if (age > 0.93)
                    {
                        float ring = abs(length((away + 0.5) * float2(1, 1.4)) - size - 1);
                        Put(paint, half3(0.7, 1, 0.9), ring < 0.7 ? 0.9 : 0, 0.7);
                    }
                    else if (distance < size + 1)
                    {
                        bool isRim = distance > size;
                        bool isLight = all(away >= float2(-size * 0.5 - 1, size * 0.2)) && all(away < float2(-size * 0.5 + 1, size * 0.2 + 1));
                        Put(paint, isRim ? half3(0.06, 0.36, 0.37) : isLight ? half3(0.95, 1, 1) : away.y < -size * 0.3 ? half3(0.26, 0.72, 0.62) : half3(0.55, 0.95, 0.82), 1, 0.6);
                    }
                }
            }

            // ---------- Электра ----------
            #define ANCHORS 6
            #define ARCS 4
            #define JOINTS 13

            // Места опалин и живые дуги (откуда, куда, высота, горит ли) считает ElectraArcs
            float4 _Anchors[ANCHORS];
            float4 _Arcs[ARCS];

            float ToSegment(float2 p, float2 a, float2 b)
            {
                float2 along = b - a;
                return length(p - a - along * saturate(dot(p - a, along) / max(dot(along, along), 0.0001)));
            }

            // Высохшая трава и трещины вокруг опалины: место видно и без дуг
            void Scorched(inout Paint paint, float2 pixel, float2 key)
            {
                for (int i = 0; i < 6; i++)
                {
                    float way = (i + 0.8 * Hash(key + i)) * 1.047;
                    float2 side = float2(cos(way), sin(way) / FLATNESS);
                    if (i % 2 == 0)
                    {
                        float2 from = side * 8, to = side * (14 + 4 * Hash(key + i + 7));
                        float2 middle = (from + to) / 2 + float2(-side.y, side.x) * 2.5;
                        if (min(ToSegment(pixel, from, middle), ToSegment(pixel, middle, to)) < 0.55)
                        {
                            Put(paint, half3(0.13, 0.1, 0.09), 0.8, 0);
                        }
                    }

                    float2 blade = pixel - floor(side * (12 + 5 * Hash(key + i + 3)));
                    float height = 4 + floor(3 * Hash(key + i + 5)), lean = Hash(key + i + 9) - 0.5;
                    if (blade.y >= 0 && blade.y < height && floor(blade.x - blade.y * lean * 1.4 + 0.5) == 0)
                    {
                        Put(paint, blade.y < 1 ? half3(0.36, 0.31, 0.19) : half3(0.54, 0.48, 0.29), 1, 0);
                    }
                }
            }

            void ElectraGround(inout Paint paint, float2 p, float seed, float time)
            {
                for (int i = 0; i < ANCHORS; i++)
                {
                    float2 away = p - _Anchors[i].xy;
                    float2 pixel = ToPixels(away);
                    if (length(pixel) > 26)
                    {
                        continue;
                    }

                    float burn = Flat(away) + (Noise(p * 5.3 + seed) - 0.5) * 0.4;
                    float size = 0.26 + 0.2 * Hash(float2(i, seed + 8));
                    if (burn < size)
                    {
                        Put(paint, burn < size * 0.55 ? half3(0.08, 0.075, 0.1) : half3(0.17, 0.15, 0.15), burn < size * 0.55 ? 0.92 : 0.55, 0);
                    }

                    Scorched(paint, pixel, float2(i, seed));

                    // Опалина искрит, перед разрядом чаще
                    if (burn < size * 0.7 && Hash(pixel + floor(time * 7) * 3.7) > 0.985 - 0.06 * _Charge)
                    {
                        Put(paint, half3(0.6, 0.88, 1), 1, 1);
                    }
                }
            }

            void ElectraAir(inout Paint paint, float2 p, float time)
            {
                float frame = floor(time * FRAMES);
                float near = 99, twig = 99;
                for (int slot = 0; slot < ARCS; slot++)
                {
                    float4 arc = _Arcs[slot];
                    if (arc.w < 0.5)
                    {
                        continue;
                    }

                    // Всё в пикселях рисунка: толщина и изломы не зависят от длины дуги
                    float2 at = ToPixels(p), a = ToPixels(_Anchors[(int)arc.x].xy), b = ToPixels(_Anchors[(int)arc.y].xy);
                    float2 along = normalize(b - a), side = float2(-along.y, along.x);
                    float2 previous = a;
                    int first = 3 + floor(3 * Hash(float2(slot, frame + 5))), second = 8 + floor(3 * Hash(float2(slot, frame + 6)));
                    for (int i = 1; i <= JOINTS; i++)
                    {
                        float part = i / (float)JOINTS;
                        float2 key = float2(i + slot * 17, frame);
                        float turn = (i % 2 == 0 ? 1 : -1) * (2 + 3.5 * Hash(key));
                        float2 next = lerp(a, b, part) + float2(0, arc.z * PIXELS * 4 * part * (1 - part));
                        next = i == JOINTS ? b : floor(next + side * turn + along * 3 * (Hash(key + 40) - 0.5));
                        near = min(near, ToSegment(at, previous, next) - (Hash(key + 80) > 0.75 ? 0.6 : 0));
                        if (i == first || i == second)
                        {
                            float2 away = side * (i % 2 == 0 ? 1 : -1) + along * 0.8;
                            float2 knee = next + away * (3 + 2 * Hash(key + 60));
                            twig = min(twig, min(ToSegment(at, next, knee), ToSegment(at, knee, knee + (away + float2(0, -0.9)) * (2 + 3 * Hash(key + 70)))));
                        }

                        previous = next;
                    }
                }

                if (min(near, twig) < 1.65)
                {
                    bool isCore = near < 0.6;
                    if (isCore || near < 1.65 || twig < 0.55)
                    {
                        Put(paint, isCore ? half3(0.97, 1, 1) : twig < 0.55 ? half3(0.72, 0.9, 1) : half3(0.34, 0.6, 1), isCore || twig < 0.55 ? 1 : 0.85, 1);
                    }
                }
            }

            half4 AnomalyFragment(Varyings input) : SV_Target
            {
                float2 p = SnapToPixel(input.offset);
                float time = floor(_Time.y * FRAMES) / FRAMES, r = _Shape.x, seed = _Shape.y;
                Paint paint = (Paint)0;
                if (_IsAir > 0.5)
                {
                    if (_Kind < 0.5) ScorcherAir(paint, p, r, seed, time);
                    else if (_Kind > 2.5) RippleAir(paint, p, r, seed);
                    else if (_Kind > 1.5) ElectraAir(paint, p, time);
                }
                else if (_Kind < 0.5) ScorcherGround(paint, p, r, seed, time);
                else if (_Kind < 1.5) JellyGround(paint, p, r, seed, time);
                else if (_Kind < 2.5) ElectraGround(paint, p, seed, time);
                else RippleGround(paint, p, r, seed);

                clip(paint.alpha - 0.01);
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(paint.color, paint.alpha, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half4 lit = CombinedShapeLightShared(surfaceData, inputData);
                return half4(lerp(lit.rgb, paint.color, paint.glow), paint.alpha);
            }
            ENDHLSL
        }
    }
}
