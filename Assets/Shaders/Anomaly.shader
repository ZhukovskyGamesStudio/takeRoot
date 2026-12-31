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
        [HideInInspector] _FloorTex("Floor", 2D) = "black" {}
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

            // Сквозь раскалённое место видны стыки того же пола, что вокруг
            TEXTURE2D(_FloorTex);
            float4 _FloorPlace;

            float GetFloorLight(float2 p, float2 shift)
            {
                return dot(SAMPLE_TEXTURE2D_LOD(_FloorTex, sampler_PointClamp, frac((p + shift / PIXELS + _FloorPlace.xy) / max(_FloorPlace.z, 1)), 0).rgb, half3(0.3, 0.59, 0.11));
            }

            bool IsSeam(float2 p)
            {
                float around = max(max(GetFloorLight(p, float2(2, 0)), GetFloorLight(p, float2(-2, 0))), max(GetFloorLight(p, float2(0, 2)), GetFloorLight(p, float2(0, -2))));
                return GetFloorLight(p, 0) < around * 0.88;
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

                // Пол раскалён пятнами, они лежат плашмя. Дышит цвет, а край стоит на месте
                float2 lying = p * float2(1, 2.1);
                float hot = heat * 0.62 + (Noise(lying * 1.5 + seed * 1.7) - 0.5) * 1.35 + (Noise(p * 6.5) - 0.5) * 0.2;
                float breath = 0.1 * sin(time * 1.4 + floor(Noise(p * 0.5 + seed) * 4) * 1.7);
                bool isSeam = IsSeam(p);
                // Жар уходит по стыкам дальше самого пятна
                if (heat < 0.24 || hot < (isSeam ? 0.41 : 0.48))
                {
                    return;
                }

                float tone = hot + breath * step(0.56, hot) - (isSeam ? 0.26 : 0);
                half3 color = tone > 0.96 ? half3(1, 0.85, 0.48) : tone > 0.76 ? half3(0.98, 0.55, 0.16) : tone > 0.58 ? half3(0.8, 0.25, 0.08) : half3(0.42, 0.1, 0.06);
                Put(paint, color, 0.95, tone > 0.58 ? 1 : 0.75);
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
                    if (away.x == 0 && away.y >= 0 && away.y < (age < 0.5 ? 2 : 1))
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

            // Шум на решётке даёт ровные срезы вдоль осей, поэтому решётка повёрнута
            float2 Turned(float2 p) { return float2(p.x * 0.82 - p.y * 0.57, p.x * 0.57 + p.y * 0.82); }

            void JellyGround(inout Paint paint, float2 p, float r, float seed, float time)
            {
                float inside = InJelly(p, r, seed, time);
                if (inside <= 0)
                {
                    // Иней кристалликами по краю, тень под валиком
                    float reach = 0.22 + 0.5 * Noise(p * 1.7 + seed);
                    float rime = -inside / reach;
                    // Кристаллы вытянуты от лужи, дальше шести пикселей только они
                    float way = atan2(p.y * FLATNESS, p.x) * r;
                    float needle = Noise(float2(way * 6, 3.1)) * smoothstep(0.32, 0.5, Noise(float2(way * 1.1, seed))), grain = Hash(floor(p * PIXELS / 2) + 3.1) * 0.35 + needle * 0.65;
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

                float depth = saturate(inside / r) + (Noise(Turned(p) * 1.4 + float2(time * 0.08, seed)) - 0.5) * 0.7 + (Noise(Turned(p) * 4.4 + seed) - 0.5) * 0.3;
                half3 color = depth > 0.5 ? half3(0.36, 0.86, 0.7) : depth > 0.24 ? half3(0.2, 0.67, 0.58) : half3(0.12, 0.5, 0.48);
                Put(paint, color, depth > 0.24 ? 0.86 : 0.8, 0.6);

                // Блики короткими мазками лежат там, где поверхность выгнута
                float2 slope = float2(p.x * 2.6, (p.y + p.x * 0.12) * 7.5) + seed * 2.3;
                if (Noise(slope) + 0.12 * Noise(Turned(p) * 11) > 0.88 && p.y > -r * 0.15 && inside > 0.3)
                {
                    Put(paint, half3(0.84, 1, 0.94), 0.95, 0.7);
                }

                // Пузырь вздувается, постоит и лопается
                float2 place = Turned(p) * 0.95 + seed;
                place.y += 0.7 * Hash(float2(floor(place.x), 5));
                float2 cell = floor(place);
                float turn = time * 0.16 + Hash(cell) * 5;
                float age = frac(turn);
                float2 key = cell + floor(turn) * 7.3;
                float2 center = cell + 0.25 + 0.5 * float2(Hash(key), Hash(key.yx + 2)) - seed;
                center.y -= 0.7 * Hash(float2(floor(place.x), 5));
                center = float2(center.x * 0.82 + center.y * 0.57, center.y * 0.82 - center.x * 0.57) / 0.95;
                float2 away = ToPixels(p - center);
                float size = 2 + floor(min(age * 1.8, 1) * (2 + 3 * Hash(key + 5)));
                float distance = length(away + 0.5);
                if (Hash(key + 11) > 0.45 && InJelly(center, r, seed, time) > (size + 7) / PIXELS)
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

            // Высохшая трава вокруг опалины: место видно и без дуг
            void WitheredGrass(inout Paint paint, float2 pixel, float2 key)
            {
                for (int i = 0; i < 7; i++)
                {
                    float way = (i + 0.8 * Hash(key + i)) * 0.9;
                    float2 side = float2(cos(way), sin(way) / FLATNESS);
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
                    float2 own = pixel + float2(i * 37 + floor(seed * 7), i * 53);
                    float ash = Hash(floor(own / 2));
                    if (burn < size * 1.7)
                    {
                        // Земля выгорела до рыжего, в середине уголь
                        bool isCoal = burn < size * 0.6;
                        half3 color = isCoal ? half3(0.1, 0.09, 0.1) : burn < size ? half3(0.2, 0.16, 0.13) : half3(0.36, 0.29, 0.19);
                        Put(paint, ash > 0.94 && burn < size ? half3(0.36, 0.34, 0.33) : color, isCoal ? 0.92 : burn < size ? 0.8 : ash > 0.35 ? 0.6 : 0, 0);
                    }

                    WitheredGrass(paint, pixel, float2(i, seed));

                    // Опалина искрит, перед разрядом чаще
                    if (burn < size && Hash(own + floor(time * (5 + i) + i * 0.37) * 3.7) > 0.994 - 0.02 * _Charge)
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
                    // Звено не короче семи пикселей, а почти отвесная дуга не выгибается: иначе ломаная ложится сама на себя
                    // На наклонной дуге равные изломы ложились бы по горизонтали и вертикали, как ступени: там длинные косые звенья чередуются с короткими обратными, а их число нечётное
                    bool isSlanted = min(abs(along.x), abs(along.y)) > 0.34, isFlat = abs(along.x) >= abs(along.y);
                    float reach = isSlanted ? max(abs(b.x - a.x), abs(b.y - a.y)) : length(b - a), link = isSlanted ? 6.5 : 7;
                    int joints = clamp((int)(reach / link), isSlanted ? 5 : 4, JOINTS);
                    if (isSlanted)
                    {
                        joints -= 1 - joints % 2;
                    }

                    // На короткой дуге изломы мельче, а не реже: из трёх звеньев выходила буква
                    float scale = min(1, reach / joints / link);
                    float bow = arc.z * PIXELS * 4 * abs(along.x);
                    // Отростки растут из середины: у самой опалины казалось, что дуга её пробила
                    int nearest = ceil(joints * 0.25), second = floor(joints * 0.72), first = min(second, nearest + floor(2 * Hash(float2(slot, frame + 5))));
                    for (int i = 1; i <= joints; i++)
                    {
                        float part = i / (float)joints;
                        float2 key = float2(i + slot * 17, frame);
                        bool isTip = i == 1 || i == joints;
                        float turn = (i % 2 == 0 ? 1 : -1) * (isTip ? 1 : 1.5 + 3 * Hash(key)) * scale;
                        float2 bend = side * turn;
                        if (isSlanted && i < joints)
                        {
                            part = (i + (i % 2 == 0 ? 0.3 * (Hash(key + 40) - 0.5) : 0.3 + 0.2 * (Hash(key + 40) - 0.5))) / joints;
                            float rise = b.y - a.y + bow * (1 - 2 * part), aside = (i % 2 == 0 ? -1 : 1) * (2.4 + 1.8 * Hash(key)) * scale;
                            bend = isFlat ? float2(0, rise > 0 ? aside : -aside) : float2(along.x > 0 ? aside : -aside, 0);
                        }

                        float2 next = i == joints ? b : floor(lerp(a, b, part) + float2(0, bow * part * (1 - part)) + bend);
                        near = min(near, ToSegment(at, previous, next) + (isTip ? 0.25 : Hash(key + 80) > 0.75 ? -0.6 : 0));
                        if (i == first || i == second)
                        {
                            // Клонится вниз, только если не ляжет при этом вдоль своей же дуги
                            float2 outward = isSlanted ? normalize(bend) : side * (i % 2 == 0 ? 1 : -1), away = outward + along * 0.5;
                            float2 droop = float2(0, isFlat && outward.y <= 0 ? -0.9 : 0);
                            float2 knee = next + away * (3 + 2 * Hash(key + 60));
                            twig = min(twig, min(ToSegment(at, next, knee), ToSegment(at, knee, knee + (away + droop) * (2 + 3 * Hash(key + 70)))));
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
                    else if (_Kind > 2.5) RippleAir(paint, p);
                    else if (_Kind > 1.5) ElectraAir(paint, p, time);
                }
                else if (_Kind < 0.5) ScorcherGround(paint, p, r, seed, time);
                else if (_Kind < 1.5) JellyGround(paint, p, r, seed, time);
                else if (_Kind < 2.5) ElectraGround(paint, p, seed, time);
                else RippleGround(paint, p);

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
