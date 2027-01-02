// Обычный освещённый спрайт на улице, поверх которого лежит снег, а осенью желтеет листва. Сам файл рисунка не меняется
Shader "TakeRoot/SeasonSprite"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        _Cap("Snow cap in pixels", Float) = 14
        _Flat("Snow all over", Range(0, 1)) = 0
        _Lying("Lies on a roof and is buried together with it", Float) = 0
        _Marked("Alpha 243-250 tells what the pixel becomes under snow", Float) = 0
        _Leaves("Leaves change colour", Range(0, 1)) = 1
        _Mottled("Colour changes in patches", Range(0, 1)) = 0
        _EdgeSolid("The sprite is a piece of a longer one", Range(0, 1)) = 0
        _SnowTone("Leaves lighter than this hold snow", Range(0, 1)) = 0.41
        _Base("Snow drift near the ground, in pixels from the bottom", Float) = 16
        _Sink("Pixels at the bottom that sink into deep snow", Float) = 0
        _Joined("Hedge goes on to the left and to the right", Vector) = (0, 0, 0, 0)
        _Taper("House shadow with a sharp corner", Float) = 0
        _OnWall("Shadows fall on a wall, not on snow", Float) = 0
        _Rime("Rime lies in patches, for the lawn", Float) = 0
        // Верхние плоскости в пикселях от левого верхнего угла: лево, верх, право, низ
        _TopA("Top", Vector) = (0, 0, 0, 0)
        _TopB("Top", Vector) = (0, 0, 0, 0)
        _TopC("Top", Vector) = (0, 0, 0, 0)
        _TopD("Top", Vector) = (0, 0, 0, 0)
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
                float _Lying;
                float _Marked;
                float _Leaves;
                float _Mottled;
                float _OneHue;
                float _EdgeSolid;
                float _SnowTone;
                float _Base;
                float _Sink;
                float _Rime;
                float _Taper;
                float _OnWall;
                float4 _Joined;
                float4 _TopA;
                float4 _TopB;
                float4 _TopC;
                float4 _TopD;
            CBUFFER_END

            // Ширина тени сбоку от дома в пикселях
            #define CORNER_SHADOW 39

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
                float light = dot(c, half3(0.35, 0.5, 0.15));
                half3 yellow = half3(1.62, 1.26, 0.5), orange = half3(1.62, 0.96, 0.44), brown = half3(1.4, 1.05, 0.6);
                half3 hue = _Mottled > 0.5 ? (kind > 0.55 ? half3(1.22, 1.08, 0.55) : half3(1.1, 1.08, 0.57)) : kind > 0.62 ? orange : kind > 0.4 ? yellow : brown;
                // Внутри кроны свой второй тон, темнее и краснее
                hue *= _Mottled < 0.5 && light + (Noise(p * 1.7) - 0.5) * 0.12 < 0.37 ? half3(0.98, 0.8, 0.85) : 1;
                if (_OneHue > 0.5)
                {
                    // Изгородь желтеет слабо, местами уже видны прутья
                    float bald = Noise(p * 1.3) * 0.6 + Noise(p * 4.7) * 0.4;
                    hue = Noise(p * 7.3) > 0.72 && bald > 0.45 ? half3(0.92, 0.78, 0.58) : lerp(half3(1.1, 1.1, 0.6), half3(1.28, 1.1, 0.62), saturate(bald * 2 - 0.5));
                }

                float turned = saturate((min(_AutumnLeaves, 1) * 1.6 - Noise(p * 0.23 + 3.1) * 0.6) * _Leaves);
                half3 leaf = saturate(light * hue);
                // Зимой висит то, что не облетело: бурое и сухое
                leaf = lerp(leaf, light * half3(1.12, 0.92, 0.72), saturate(_AutumnLeaves - 1));
                return lerp(c, leaf, turned);
            }

            // Есть ли рисунок в dx, dy пикселях отсюда. За краем файла соседний кусок, если вещь составная
            bool IsSolid(float2 uv, float2 texel, float dx, float dy, bool isEdgeSolid)
            {
                uv += float2(dx, dy) * texel;
                return any(uv < 0) || any(uv >= 1) ? isEdgeSolid : SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a > 0.35;
            }

            float GetLight(float2 uv, float2 texel, float dx, float dy, float usual)
            {
                half4 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv + float2(dx, dy) * texel, 0);
                return c.a > 0.35 ? dot(c.rgb, half3(0.3, 0.59, 0.11)) : usual;
            }

            // Тянется ли рисунок хотя бы в одну сторону без просветов: столб и доска узкие, крыша будки широкая
            bool IsBroad(float2 uv, float2 texel)
            {
                bool isLeft = true, isRight = true;
                for (int i = 2; i <= 10; i += 2)
                {
                    isLeft = isLeft && IsSolid(uv, texel, -i, 0, false);
                    isRight = isRight && IsSolid(uv, texel, i, 0, false);
                }

                return isLeft || isRight;
            }

            // Шапка сверху, у каждой ступени своё число: 1 — обводка, 2 — снег, 3 — тень под ним
            int GetCap(float2 uv, float2 texel, float2 p, float limit)
            {
                // Снег только на верхней плоскости
                if (limit < 1)
                {
                    return 0;
                }

                bool isBroad = IsBroad(uv, texel);
                float thick = _SnowCover * (isBroad ? limit : min(limit, 5)) + (Noise(float2(p.x * 2.7, 1.5)) - 0.5) * (isBroad ? 4 : 1);
                [loop]
                for (int i = 1; i <= 17; i++)
                {
                    if (i > thick)
                    {
                        return 0;
                    }

                    if (!IsSolid(uv, texel, 0, i, _EdgeSolid > 0.5))
                    {
                        // Тонкая перекладина не прячется под снегом целиком
                        bool isThin = !isBroad && !IsSolid(uv, texel, 0, i - 8, false);
                        return i < 2 ? 1 : isThin && i > 2 ? 0 : i > thick - 1 ? 3 : 2;
                    }
                }

                return 0;
            }

            bool IsInside(float2 at, float4 top)
            {
                return top.z > 0 && all(at >= top.xy) && all(at < top.zw);
            }

            // Плоскость с ровным дальним краем: неровно снег только свисает спереди, с узкой доски меньше
            int GetFixedTop(float2 at, float4 top, float2 p)
            {
                float bottom = top.w + floor((Noise(float2(p.x * 4.1 + 2.2, top.y)) - 0.5) * (top.w - top.y > 8 ? 7 : 4));
                return top.z <= 0 || any(at < top.xy) || at.x >= top.z || at.y >= bottom ? 0 : at.y >= bottom - 1 ? 3 : 4;
            }

            // Верхние плоскости посреди рисунка: крыша и капот машины, козырёк, песок. Края неровные
            int GetTop(float2 uv, float2 size, float2 p)
            {
                if (_TopA.z <= 0)
                {
                    return 0;
                }

                float2 at = floor(float2(uv.x, 1 - uv.y) * size);
                int edge = _Cap < 1 ? max(max(GetFixedTop(at, _TopA, p), GetFixedTop(at, _TopB, p)), max(GetFixedTop(at, _TopC, p), GetFixedTop(at, _TopD, p))) : 0;
                float covered = Noise(p * float2(1.3, 2.1) + 5.9) * 0.7 + Noise(p * 5.3) * 0.3;
                if (covered > max(_SnowCover, _Frost) * 1.7 - 0.12)
                {
                    return 0;
                }

                if (_Cap < 1)
                {
                    // Край одной плоскости посреди соседней не виден
                    return edge > 3 ? 2 : edge;
                }

                float ragged = floor((Noise(p * 4.1 + 2.2) - 0.5) * 7);
                at.y += ragged;
                at.x += floor((Noise(p * 3.7 + 7.7) - 0.5) * 5);
                bool isTop = IsInside(at, _TopA) || IsInside(at, _TopB) || IsInside(at, _TopC) || IsInside(at, _TopD);
                at.y += 2;
                bool isBelow = IsInside(at, _TopA) || IsInside(at, _TopB) || IsInside(at, _TopC) || IsInside(at, _TopD);
                return isTop ? isBelow ? 2 : 3 : 0;
            }

            // На изгороди сплошная шапка, а сбоку и спереди видны ветки. Снизу кусок может продолжаться
            int GetHedgeCap(float2 uv, float2 texel, float2 p)
            {
                float ragged = floor((Noise(p * 5.3) - 0.5) * 7) + floor((Noise(p * 1.1) - 0.5) * 6);
                float down = 25 + ragged;
                bool isEnd = _Base > 0.5;
                // Шапка доходит до самых краёв: оставшаяся там листва была бы рваным пунктиром
                bool isRim = _Joined.x < 0.5 && !IsSolid(uv, texel, -1, 0, false) || _Joined.y < 0.5 && !IsSolid(uv, texel, 1, 0, false) || !IsSolid(uv, texel, 0, 1, _EdgeSolid > 0.5);
                bool isTop = !isEnd || IsSolid(uv, texel, 0, -down, false);
                // Сначала островками, сплошь только к середине зимы
                float covered = Noise(p * float2(1.1, 2.3) + 3.7) * 0.7 + Noise(p * 4.9) * 0.3;
                if (!isTop || covered > _SnowCover * 1.7 - 0.15)
                {
                    return 0;
                }

                return isRim ? 1 : isEnd && !IsSolid(uv, texel, 0, -down - 2, false) ? 3 : 2;
            }

            // Намёт у самой земли: снизу под этим пикселем уже пусто
            bool IsBuried(float2 uv, float2 texel, float2 p)
            {
                // Намёт только там, где снег лежит и на земле
                if (uv.y > _Base * texel.y || GetSnowDepth(p, 0, SampleWeatherMask(p).a) <= 0)
                {
                    return false;
                }

                float height = _SnowCover * (3.2 + 3.4 * Noise(float2(p.x * 2.1, 6.6)));
                [loop]
                for (int i = 1; i <= height; i++)
                {
                    if (!IsSolid(uv, texel, 0, -i, false))
                    {
                        return true;
                    }
                }

                return false;
            }

            // Меньше нуля там, где крыша под снегом: он местами сполз
            float GetBareRoof(float2 p, int mark)
            {
                if (mark == 6 || mark == 7)
                {
                    return -1;
                }

                if (mark > 0)
                {
                    // На скате проталины только в таянье, круглые и рваные: под полным снегом мелкие пятна читаются сором
                    float slid = Noise(p * 0.8 + 13.7) * 0.85 + Noise(p * 3.1 + 2.9) * 0.15;
                    return slid - lerp(0.12, 1.01, saturate(_SnowCover * 1.8));
                }

                // Пятна редкие и крупные: мелочь с высоты читается сором
                float bare = Noise(p * float2(0.42, 0.75) + 13.7) * 0.88 + Noise(p * float2(2.1, 3.4) + 2.9) * 0.12;
                return bare - lerp(0.12, 0.92, saturate(_SnowCover * 1.25));
            }

            half3 PaintRoof(half3 c, float2 uv, float2 texel, float2 p, int mark)
            {
                // Своя насыпь: ровные ряды вдоль ската, сквозь них видно цвет крыши. Местами снег уже сполз
                float rows = Noise(float2(p.x * 0.45, p.y * 2.6) + 51.3);
                half3 snow = rows > 0.66 ? half3(1, 1, 1) : rows > 0.3 ? half3(0.965, 0.97, 0.98) : half3(0.915, 0.93, 0.95);
                float bare = GetBareRoof(p, mark);
                half3 painted = bare > 0.02 ? c : bare > 0 ? half3(0.68, 0.73, 0.8) : lerp(c, snow, 0.93);
                // Кромка сверху и по бокам, по карнизу валик и тёмная черта под ним
                float side = min(IsSolid(uv, texel, 1, 0, true) ? IsSolid(uv, texel, 2, 0, true) ? IsSolid(uv, texel, 3, 0, true) ? 9 : 3 : 2 : 1,
                    IsSolid(uv, texel, -1, 0, true) ? IsSolid(uv, texel, -2, 0, true) ? IsSolid(uv, texel, -3, 0, true) ? 9 : 3 : 2 : 1);
                side = min(side, IsSolid(uv, texel, 0, 1, true) ? IsSolid(uv, texel, 0, 2, true) ? IsSolid(uv, texel, 0, 3, true) ? 9 : 3 : 2 : 1);
                // Издали пиксель рисунка мельче экранного, и тонкий контур рвался бы в пунктир
                float outline = 1.5 + floor(clamp(abs(ddx(uv.x)) / texel.x, 1, 3) - 0.5);
                painted = side < outline ? half3(0.42, 0.47, 0.55) * lerp(0.6, 1 - 0.25 * _Storm, GetDay()) : side < 3.5 ? half3(1, 1, 1) : painted;
                // На свесе ската намёт висит неровно: под ним то видно доску, то нет
                float bare0 = mark == 8 || mark == 0 && _Marked > 0.5 ? floor(Noise(float2(p.x * 0.9, 4.4)) * 3.2 + Noise(float2(p.x * 3.3, 9.1)) * 1.6) : 0;
                [loop]
                for (int i = 1; i <= (bare0 > 0 ? 9 : 6); i++)
                {
                    if (!IsSolid(uv, texel, 0, -i, true))
                    {
                        if (bare0 > 0)
                        {
                            return i <= bare0 ? c * 0.9 : i <= bare0 + 1 ? half3(0.66, 0.73, 0.84) : half3(0.985, 0.99, 0.995);
                        }

                        return i < 2 ? half3(0.27, 0.3, 0.37) : i < 3 ? half3(0.74, 0.79, 0.86) : half3(0.985, 0.99, 0.995);
                    }
                }

                return painted;
            }

            // Форма крыши под снегом. Метки ставит snow_marks.py: 1 — скат в тени, 2 — валик на коньке и парапете, 3 — тень под ним, 4 — голая стенка, 5 — просто снег, 6 и 7 — снег у конька, на свету и в тени, 8 — скат к нам
            int GetMark(float alpha)
            {
                float mark = round((251.0 / 255 - alpha) * 255);
                return _Marked > 0.5 && mark > 0.5 && mark < 8.5 ? (int)mark : 0;
            }

            int LoadMark(int2 at)
            {
                return GetMark(_MainTex.Load(int3(at, 0)).a);
            }

            // Намёт на коньке лежит неровно: край то уже, то шире, синяя тень под ним с разрывами. По ровной полосе он читался бы лентой.
            // На скатах у конька свои метки, 6 и 7, поэтому парапеты плоских крыш остаются ровными
            int WearCrest(int mark, int2 at, float2 p)
            {
                static const int2 SIDES[4] = { int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1) };
                if (mark != 2 && mark != 3)
                {
                    return mark;
                }

                [loop]
                for (int i = 0; i < 4; i++)
                {
                    int reach = mark == 3 ? Noise(p * 1.7 + 61.3) > 0.58 ? 5 : 0 : (int)floor(saturate(Noise(p * 1.25 + 17.1 * i) * 1.5 - 0.35) * 3.9);
                    [loop]
                    for (int step = 1; step <= reach; step++)
                    {
                        int next = LoadMark(at + SIDES[i] * step);
                        if (next >= 6)
                        {
                            return next;
                        }
                    }
                }

                return mark;
            }

            half3 PaintMark(half3 c, half3 roof, int mark, float2 p)
            {
                if (mark == 4 || Noise(p * float2(1.1, 1.9) + 31.7) > _SnowCover * 2.2)
                {
                    return c;
                }

                return mark == 2 ? half3(1, 1, 1) : mark == 3 ? half3(0.66, 0.73, 0.84) : mark == 5 ? half3(0.95, 0.96, 0.975) : (mark == 1 || mark == 7) && any(roof != c) ? roof * half3(0.84, 0.885, 0.945) : roof;
            }

            // Иней на траве: сплошные пятна налёта с рваным краем. Красится сама трава, поэтому дорожки и плитка поверх неё чистые
            half3 PaintRime(half3 c, float2 p, float near)
            {
                float depth = 0.52 - SnowRelief(p + 41.7) - (Noise(p * 9) - 0.5) * 0.12 + (1 - SampleWeatherMask(p).a) * 0.12;
                if (depth <= 0)
                {
                    return c;
                }

                float2 pixel = floor(p * PIXELS);
                // Кончики травинок собраны в пучки, столбцы сдвинуты, чтобы пучки не встали рядами. Издали они только рябили бы
                pixel.y += floor(Hash(float2(floor(pixel.x / 9), 6.2)) * 7);
                float2 tuft = floor(pixel / float2(9, 7));
                float2 at = pixel - tuft * float2(9, 7) - float2(1 + floor(Hash(tuft + 5.1) * 4), 1 + floor(Hash(tuft + 8.6) * 3));
                bool isTip = all(at == float2(0, 0)) || all(at == float2(2, 1 + floor(Hash(tuft + 2.2) * 2))) || all(at == float2(3, 0)) && Hash(tuft + 6.6) > 0.5;
                c = lerp(c, half3(0.72, 0.8, 0.88), (depth < 0.02 ? 0.2 : depth < 0.1 ? 0.28 : 0.35) * _Frost);
                return isTip && depth > 0.05 && Hash(tuft + 9.1) < 0.22 ? lerp(c, half3(0.84, 0.92, 0.98), 0.75 * near * _Frost) : c;
            }

            // Жара выжигает траву, заморозок кладёт иней на верхние кромки, вторая луна их подсвечивает
            half3 PaintAir(half3 c, float2 uv, float2 size, float2 texel, float2 p, bool isLeaf)
            {
                if (_Heat > 0.001 && _Mottled > 0.5 && isLeaf)
                {
                    float dry = Noise(p * float2(0.28, 0.5) + 21.3) * 0.6 + Noise(p * float2(1.1, 2)) * 0.4 + (Noise(p * 8) - 0.5) * 0.08;
                    float light = dot(c, half3(0.35, 0.5, 0.15));
                    c = lerp(c, light * (dry > 0.6 ? half3(1.38, 1.23, 0.78) : half3(1.18, 1.1, 0.65)), _Heat * (dry > 0.6 ? 0.85 : dry > 0.47 ? 0.6 : 0.15));
                }

                if (_Frost < 0.001 && _MoonShadow < 0.001)
                {
                    return c;
                }

                bool isLying = _Cap <= 0 && _Flat < 0.5;
                bool isEdge = !isLying && !IsSolid(uv, texel, 0, 1, _Flat > 0.5 || _EdgeSolid > 0.5);
                float random = Hash(floor(p * PIXELS) + 2.7);
                if (_Frost > 0.001)
                {
                    float near = saturate(2.5 - abs(ddx(uv.x)) / texel.x);
                    if (isLying)
                    {
                        return _Rime > 0.5 ? PaintRime(c, p, near) : c;
                    }

                    if (_Flat > 0.5)
                    {
                        // Крыша светлеет ровно, ярче верхний край, а вблизи ещё рёбра и швы
                        float usual = dot(c, half3(0.3, 0.59, 0.11));
                        float around = (GetLight(uv, texel, 2, 0, usual) + GetLight(uv, texel, -2, 0, usual) + GetLight(uv, texel, 0, 2, usual) + GetLight(uv, texel, 0, -2, usual)) / 4;
                        float white = isEdge ? 0.6 : usual > around + 0.035 ? lerp(0.2, 0.32, near) : 0.2;
                        return lerp(c, half3(0.8, 0.87, 0.95), white * _Frost);
                    }

                    float rime = Noise(p * 1.9 + 6.1);
                    bool isNear = !IsSolid(uv, texel, 0, 3, _EdgeSolid > 0.5);
                    // Площадка внутри рисунка — та же плитка, белеет только её передняя кромка
                    float fromTop = floor((1 - uv.y) * size.y);
                    if (_Cap >= 1 && _TopD.z > 0 && fromTop > _TopD.y - 6)
                    {
                        return fromTop == _TopD.w && random < 0.7 * _Frost ? lerp(c, half3(0.85, 0.93, 1), 0.6) : c;
                    }

                    float amount = isEdge ? 0.85 : isNear ? 0.4 : isLeaf ? step(0.36, dot(c, half3(0.3, 0.59, 0.11))) * saturate(rime - 0.15) * 0.6 : 0;
                    // Капоты и крышки светлеют ровно, как крыши. Рваный край только внутрь: за контуром крышки уже стена
                    float2 at = floor(float2(uv.x, 1 - uv.y) * size);
                    bool isTop = IsInside(at, _TopA) || IsInside(at, _TopB) || IsInside(at, _TopC) || IsInside(at, _TopD);
                    c = isTop && _Cap >= 1 && !isEdge && !isLeaf && GetTop(uv, size, p) > 0 ? lerp(c, half3(0.8, 0.87, 0.95), 0.2 * _Frost) : c;
                    c = random < amount * _Frost ? lerp(c, half3(0.85, 0.93, 1), isEdge ? 0.85 : 0.6) : c;
                }

                return isEdge && !isLeaf ? lerp(c, half3(0.72, 0.86, 1), 0.6 * _MoonShadow) : c;
            }

            half4 SeasonFragment(Varyings input) : SV_Target
            {
                float2 p = SnapToPixel(input.world);
                float glint = 0;
                float2 still = input.uv;
                float2 toRight = ddx(input.uv) / max(ddx(input.world.x), 0.00001) / PIXELS;
                [branch]
                if (_Heat > 0.001 && _Cap <= 0 && _Flat < 0.5 && SamplePaved(p) > 0.25)
                {
                    // Марево: строки асфальта дрожат полосами
                    float band = floor((p.y * PIXELS - floor(_WeatherTime * 14)) / 3);
                    float wave = Noise(float2(band * 0.37, floor(_WeatherTime * 5) * 0.21));
                    input.uv += toRight * (wave > 0.66 ? 2 : wave > 0.52 ? 1 : wave < 0.3 ? -1 : 0) * step(0.4, _Heat);
                    // Кусок дороги в листе — 128 пикселей и по одному запасному с краёв: дальше уже чужой рисунок
                    float2 sheet;
                    _MainTex.GetDimensions(sheet.x, sheet.y);
                    input.uv = sheet.x == 3900 && floor(input.uv.x * 30) == floor(still.x * 30) ? input.uv : still;
                    // Редкие длинные блики. Издали их не видно, иначе дорога рябит
                    float shine = Noise(float2(p.x * 0.35 + 3, (p.y * PIXELS - floor(_WeatherTime * 6)) * 0.31));
                    glint = _Heat * (shine > 0.86 ? 0.2 : shine > 0.79 ? 0.1 : 0) * saturate(2.5 - abs(ddx(input.world.x)) * PIXELS);
                }

                half4 main = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                // За краем куска дороги пусто, и на стыках кусков был бы виден шов
                half4 unmoved = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, still);
                main = main.a < unmoved.a - 0.01 ? unmoved : main;
                main.rgb = lerp(main.rgb, half3(0.95, 0.9, 0.78), glint);
                // Метка читается с одного пикселя: смесь двух соседних дала бы чужую
                float2 markSize;
                _MainTex.GetDimensions(markSize.x, markSize.y);
                int mark = WearCrest(LoadMark(int2(input.uv * markSize)), int2(input.uv * markSize), p);
                main.a = _Marked > 0.5 && main.a > 0.951 ? 1 : main.a;
                bool isLeaf = _Leaves > 0 && IsLeaf(main.rgb);
                half3 painted = isLeaf && _AutumnLeaves > 0.001 ? PaintAutumn(main.rgb, p, TransformObjectToWorld(float3(0, 0, 0)).xy) : main.rgb;
                bool isSnow = false;
                float2 size;
                _MainTex.GetDimensions(size.x, size.y);
                float2 texel = 1 / size;
                // Угол, где тени двух стен смыкаются. Он нужен только на снегу
                clip(_Taper > 1.5 ? _SnowCover - 0.001 : 1);
                clip(_Taper > 1.5 ? CORNER_SHADOW - Noise(float2(p.y * 4.1, 8.3)) * 4 - (p.x - TransformObjectToWorld(float3(0, 0, 0)).x) * PIXELS : 1);
                if (_Taper > 0.5 && _Taper < 1.5 && _SnowCover > 0.001)
                {
                    // Тень на снегу сходит на нет у угла дома, а не обрублена квадратом
                    float2 fromCorner = floor((p - TransformObjectToWorld(float3(0, 0, 0)).xy) * PIXELS);
                    clip(fromCorner.x * 0.8 + 1 + fromCorner.y + Noise(float2(p.x * 5.3, 2.4)) * 3);
                }

                clip(_Lying > 0.5 && _SnowCover > 0.001 ? GetBareRoof(p, 0) - 0.02 : 1);
                bool isTuft = _Sink > 0.5 && _SnowCover > 0.5;
                float plant = Hash(floor(TransformObjectToWorld(float3(0, 0, 0)).xy * 7) + 4.4);
                // Часть травы у стены занесло целиком, остальная торчит на разную высоту
                clip(isTuft && plant < 0.4 ? -1 : 1);
                // Низ травы утонул в сугробе
                clip(input.uv.y * size.y - _Sink * saturate(_SnowCover * 2 - 0.9) * (isTuft ? 0.7 + 0.8 * frac(plant * 7) : 1));
                if (_SnowCover > 0.001 && main.a > 0.35 && (_Flat > 0.5 || _Cap > 0))
                {
                    half3 before = painted;
                    if (_Flat > 0.5)
                    {
                        half3 roof = mark < 2 || mark > 5 ? PaintRoof(painted, input.uv, texel, p, mark) : painted;
                        painted = mark > 0 ? PaintMark(painted, roof, mark, p) : roof;
                    }
                    else if (mark > 0)
                    {
                        half3 snow = half3(0.95, 0.96, 0.975);
                        painted = PaintMark(painted, snow, mark, p);
                    }
                    else
                    {
                        int cap = _OneHue > 0.5 ? GetHedgeCap(input.uv, texel, p) : GetCap(input.uv, texel, p, isLeaf ? 4 : _Cap);
                        cap = cap == 0 ? GetTop(input.uv, size, p) : cap;
                        bool isGrass = main.g > main.r * 1.08 && main.g > main.b * 1.45 && input.uv.y < _Base * texel.y && _SnowCover > 0.6;
                        // Снег на предмете белее, чем на земле, и обведён: иначе верх будки выглядит откушенным
                        half3 lying = Drifts(p * 1.7) < 0.4 ? half3(0.93, 0.945, 0.965) : half3(1, 1, 1);
                        painted = cap == 1 ? _OneHue > 0.5 ? half3(0.7, 0.745, 0.82) : isLeaf ? half3(0.8, 0.84, 0.9) : half3(0.45, 0.51, 0.6) : cap == 2 ? lying : cap == 3 ? half3(0.68, 0.74, 0.83) : painted;
                        if (isLeaf && cap == 0 && _OneHue < 0.5)
                        {
                            // Снег держится на освещённых верхах веток, между ними просветы
                            float usual = dot(main.rgb, half3(0.3, 0.59, 0.11));
                            float light = (usual + GetLight(input.uv, texel, 5, 0, usual) + GetLight(input.uv, texel, -5, 0, usual) + GetLight(input.uv, texel, 2, 3, usual) + GetLight(input.uv, texel, -3, -3, usual)) / 5;
                            light += (Noise(p * 3.3) - 0.5) * 0.07 * (1 - _EdgeSolid * 0.6) - (1 - _SnowCover) * 0.22;
                            bool isHole = Noise(p * 9.7) > lerp(0.74, 0.9, _EdgeSolid);
                            painted = isHole || light < _SnowTone ? painted : light < _SnowTone + 0.012 ? half3(0.76, 0.805, 0.87) : light > _SnowTone + 0.06 ? half3(0.95, 0.96, 0.975) : half3(0.885, 0.905, 0.935);
                        }

                        // Изгородь стоит в своей тени, со снежной полосой под ней она висела бы
                        painted = _OneHue < 0.5 && (isGrass || IsBuried(input.uv, texel, p)) ? half3(0.935, 0.948, 0.962) : painted;
                        if (isTuft)
                        {
                            // Сухая трава, снег только местами на верхушках
                            bool isTip = cap == 1 && Hash(floor(p * PIXELS / 2) + 1.3) < 0.45;
                            painted = isTip ? half3(0.8, 0.83, 0.88) : before;
                        }
                    }

                    isSnow = any(painted != before);
                    painted = isSnow ? LightSnow(painted) * (_Flat > 0.5 ? lerp(1.2, 1, GetDay()) : 1) : painted;
                }

                if (main.a > 0.35)
                {
                    painted = isSnow ? painted : PaintAir(painted, input.uv, size, texel, p, isLeaf);
                }

                if (_Dusk.x > 0.001 && _SnowCover > 0.45 && _OnWall < 0.5 && main.a > 0.02 && main.a <= 0.35 && all(main.rgb < 0.03))
                {
                    // Просто тёмная тень на розовом снегу выходит бурой, а солнечные пятна просвечивают сквозь неё
                    half light = dot(_DaylightColor.rgb, 1.0 / 3);
                    painted = half3(0.44, 0.5, 0.7) * light / max(_DaylightColor.rgb, 0.05) * _Dusk.x;
                    main.a = lerp(main.a, 0.75, _Dusk.x);
                }

                half4 color = half4(painted, main.a) * input.color;
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(color.rgb, color.a, SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half4 lit = CombinedShapeLightShared(surfaceData, inputData);
                lit.rgb = isSnow ? min(lit.rgb, color.rgb * 1.02) : lit.rgb;
                lit.rgb = TakeColor(lit.rgb, p);
                return lit;
            }
            ENDHLSL
        }
    }
}
