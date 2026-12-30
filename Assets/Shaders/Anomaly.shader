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

            // glow — какая часть цвета светится сама, остальное освещают день и лампы
            struct Paint
            {
                half3 color;
                half alpha;
                half glow;
            };

            void Put(inout Paint paint, half3 color, half alpha, half glow)
            {
                half sum = alpha + paint.alpha * (1 - alpha);
                paint.color = sum > 0 ? (color * alpha + paint.color * paint.alpha * (1 - alpha)) / sum : 0;
                paint.glow = lerp(paint.glow, glow, alpha);
                paint.alpha = sum;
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
                    float grain = Hash(floor(p * PIXELS / 2) + 3.1) * 0.55 + Noise(p * 5 + seed) * 0.45;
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
                float shine = Noise(float2(p.x * 1.25, p.y * 3.6) + seed * 2.3);
                if (shine > 0.76 && p.y > -r * 0.15 && inside > 0.16)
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
            float2 GetAnchor(int i, float r, float seed)
            {
                float way = (i + 0.7 * Hash(float2(i, seed))) * 6.283 / ANCHORS;
                float far = r * (0.45 + 0.42 * Hash(float2(seed, i + 3)));
                return float2(cos(way), sin(way) / FLATNESS) * far;
            }

            void ElectraGround(inout Paint paint, float2 p, float r, float seed, float time)
            {
                for (int i = 0; i < ANCHORS; i++)
                {
                    float2 away = p - GetAnchor(i, r, seed);
                    float burn = Flat(away) + (Noise(p * 5.3 + seed) - 0.5) * 0.4;
                    float size = 0.26 + 0.2 * Hash(float2(i, seed + 8));
                    if (burn < size)
                    {
                        Put(paint, burn < size * 0.55 ? half3(0.08, 0.075, 0.1) : half3(0.17, 0.15, 0.15), burn < size * 0.55 ? 0.92 : 0.55, 0);
                    }

                    // Опалина искрит, перед разрядом чаще
                    float2 pixel = ToPixels(away);
                    if (burn < size * 0.7 && Hash(pixel + floor(time * 7) * 3.7) > 0.985 - 0.06 * _Charge)
                    {
                        Put(paint, half3(0.6, 0.88, 1), 1, 1);
                    }
                }

                // Вспышка освещает землю
                float glow = 1 - Flat(p) / (r * 1.25) + (Noise(p * 2.4) - 0.5) * 0.2;
                if (_Charge > 0.98 && glow > 0)
                {
                    Put(paint, half3(0.72, 0.88, 1), glow > 0.55 ? 0.5 : glow > 0.25 ? 0.32 : 0.16, 1);
                }
            }

            float ToSegment(float2 p, float2 a, float2 b)
            {
                float2 along = b - a;
                return length(p - a - along * saturate(dot(p - a, along) / dot(along, along)));
            }

            void ElectraAir(inout Paint paint, float2 p, float r, float seed, float time)
            {
                bool isDischarge = _Charge > 0.98;
                float frame = floor(time * 10);
                float near = 9;
                for (int slot = 0; slot < 4; slot++)
                {
                    // Дуга живёт четверть секунды, потом тишина. Перед разрядом они чаще
                    float turn = time * (0.75 + _Charge * 0.5) + slot * 0.37;
                    float2 key = float2(slot + floor(turn) * 5, seed);
                    if (!isDischarge && (frac(turn) > 0.34 || Hash(key + 1) > 0.42 + 0.5 * _Charge))
                    {
                        continue;
                    }

                    int first = floor(Hash(key + 2) * ANCHORS), step_ = 1 + floor(Hash(key + 6) * 3);
                    float2 a = GetAnchor(isDischarge ? slot : first, r, seed), b = GetAnchor((uint)((isDischarge ? slot + 2 : first + step_)) % ANCHORS, r, seed);
                    float height = 0.35 + 0.8 * Hash(key + 3);
                    float2 previous = a;
                    for (int i = 1; i <= 7; i++)
                    {
                        float part = i / 7.0;
                        float2 shake = i == 7 ? 0 : float2(Hash(float2(i + slot * 9, frame)), Hash(float2(frame, i + slot * 9))) - 0.5;
                        float2 next = lerp(a, b, part) + float2(0, height * 4 * part * (1 - part)) + shake * float2(0.34, 0.42);
                        near = min(near, ToSegment(p, previous, next));
                        previous = next;
                    }

                    // Удар в землю
                    near = min(near, max(0, min(length((p - a) * float2(1, 1.6)), length((p - b) * float2(1, 1.6))) - 0.07));
                }

                if (near < 4.2 / PIXELS)
                {
                    float pixels = near * PIXELS;
                    Put(paint, pixels < 1 ? half3(0.97, 1, 1) : pixels < 2 ? half3(0.5, 0.82, 1) : half3(0.3, 0.5, 0.95), pixels < 2 ? 1 : 0.28, 1);
                }
            }

            // ---------- Зыбь ----------
            #define BLADES 18
            float2 GetBlade(int i, float r, float seed, float time, out float height)
            {
                float way = (i + 0.8 * Hash(float2(i, seed))) * 2.39996;
                float far = r * 0.86 * sqrt((i + 0.5) / BLADES);
                height = 0.35 + 1.15 * Hash(float2(seed + 5, i)) + floor(1.6 * sin(time * 0.35 + i * 1.9) + 0.5) / PIXELS;
                return float2(cos(way), sin(way) / FLATNESS) * far;
            }

            void RippleGround(inout Paint paint, float2 p, float r, float seed, float time)
            {
                for (int i = 0; i < BLADES; i++)
                {
                    float height;
                    float2 pixel = ToPixels(p - GetBlade(i, r, seed, time, height));
                    if (abs(pixel.x + 0.5) < (pixel.y == 0 || pixel.y == -1 ? 4 : 2) && pixel.y >= -2 && pixel.y <= 1)
                    {
                        Put(paint, half3(0.05, 0.07, 0.05), 0.34, 0);
                    }
                }
            }

            void RippleAir(inout Paint paint, float2 p, float r, float seed, float time)
            {
                for (int i = 0; i < BLADES; i++)
                {
                    float height;
                    float2 at = GetBlade(i, r, seed, time, height);
                    float2 pixel = ToPixels(p - at - float2(0, height));
                    float kind = Hash(float2(i + 3, seed)), lean = (Hash(float2(seed, i + 21)) - 0.5) * 2.4;
                    float reach = 6 + floor(3 * Hash(float2(i, seed + 2)));
                    if (kind < 0.5)
                    {
                        // Травинка с изгибом, корешок светлее
                        float bent = floor(pixel.y * lean + pixel.y * pixel.y * 0.05 * sign(lean) + 0.5);
                        float width = abs(lean) > 0.7 ? 3 : 2;
                        if (abs(pixel.y) <= reach && pixel.x - bent >= 0 && pixel.x - bent < width)
                        {
                            Put(paint, pixel.x - bent == width - 1 ? half3(0.2, 0.29, 0.13) : pixel.y < -reach + 3 ? half3(0.78, 0.78, 0.52) : half3(0.5, 0.63, 0.27), 1, 0.3);
                        }
                    }
                    else if (kind < 0.72)
                    {
                        // Сухой лист
                        float2 turned = float2(pixel.x + pixel.y * sign(lean), pixel.y - pixel.x * sign(lean)) * 0.7;
                        float leaf = abs(turned.x) / 5 + abs(turned.y) / 2.6;
                        if (leaf < 1)
                        {
                            Put(paint, abs(turned.y) < 0.6 ? half3(0.42, 0.28, 0.13) : turned.y > 0 ? half3(0.8, 0.58, 0.26) : half3(0.62, 0.42, 0.18), 1, 0.3);
                        }
                    }
                    else
                    {
                        // Ком дёрна: сверху трава, снизу земля с корешками
                        float side = abs(pixel.x + 0.5), top = 3 + floor(3 * Hash(float2(pixel.x, i))), bottom = -5 + floor(side * 0.7) - floor(3 * Hash(float2(i, pixel.x)) * step(side, 4));
                        if (side < 7 && pixel.y < top && pixel.y >= bottom)
                        {
                            Put(paint, pixel.y > 1 ? half3(0.54, 0.66, 0.29) : pixel.y > -1 ? half3(0.35, 0.44, 0.2) : pixel.y > -3 ? half3(0.45, 0.32, 0.21) : half3(0.29, 0.2, 0.14), 1, 0.22);
                        }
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
                    else if (_Kind > 2.5) RippleAir(paint, p, r, seed, time);
                    else if (_Kind > 1.5) ElectraAir(paint, p, r, seed, time);
                }
                else if (_Kind < 0.5) ScorcherGround(paint, p, r, seed, time);
                else if (_Kind < 1.5) JellyGround(paint, p, r, seed, time);
                else if (_Kind < 2.5) ElectraGround(paint, p, r, seed, time);
                else RippleGround(paint, p, r, seed, time);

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
