// Всё, что летит в воздухе над улицей: дождь, снег, листья, туман и странности. Дома, куда заглянули, закрыты маской
Shader "TakeRoot/SkyWeather"
{
    Properties
    {
        [HideInInspector] _MainTex("Diffuse", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "WeatherCommon.hlsl"

            #pragma vertex SkyVertex
            #pragma fragment SkyFragment

            struct SkyAttributes
            {
                float3 positionOS : POSITION;
            };

            struct SkyVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 world : TEXCOORD0;
            };

            half4 _RainColor;
            half4 _FlakeColor;
            half4 _MoteColor;
            half4 _VeilColor;
            // x — капли, y — их длина в пикселях, z — скорость, w — наклон
            float4 _Rain;
            // x — хлопья, y — скорость вниз (меньше нуля — вверх), z — ветер, w — завеса метели
            float4 _Snow;
            float _Fog, _FallingLeaves, _Still, _Motes, _MotesRise, _Flash;
            // Снег вверх: хвосты под хлопьями и струйки от крон и заборов
            float _Rising;

            SkyVaryings SkyVertex(SkyAttributes input)
            {
                SkyVaryings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.world = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            void Over(inout half4 result, half3 color, float alpha)
            {
                result.rgb = lerp(result.rgb, color, alpha);
                result.a = lerp(result.a, 1, alpha);
            }

            float GetDrop(float2 pixel, float width, float speed, float drop, float amount, float seed)
            {
                pixel.x += floor(pixel.y * _Rain.w);
                float column = floor(pixel.x / width);
                float random = Hash(float2(column, seed));
                float period = 96 + floor(64 * random);
                float y = pixel.y + floor(_WeatherTime * speed * (0.85 + 0.3 * random)) + floor(random * 977);
                float row = floor(y / period);
                float2 key = float2(column, row + seed * 31);
                float inColumn = pixel.x - column * width, inRow = y - row * period;
                float start = floor(Hash(key + 3.3) * (period - drop));
                return Hash(key) < amount && inColumn == floor(Hash(key + 7.1) * width) && inRow >= start && inRow < start + drop ? 1 : 0;
            }

            // Брызги там, куда капля упала
            float GetSplash(float2 pixel, float amount)
            {
                const float size = 13;
                float2 cell = floor(pixel / size);
                float turn = _WeatherTime * 3.1 + Hash(cell) * 13;
                float when = floor(turn), frame = floor(frac(turn) * 6);
                if (Hash(cell + when * 0.37) > amount || frame > 2)
                {
                    return 0;
                }

                float2 at = pixel - cell * size - floor(2 + (size - 5) * float2(Hash(cell + when * 1.3), Hash(cell.yx + when * 2.1)));
                return frame < 1 ? (at.x == 0 && at.y == 0) : frame < 2 ? (abs(at.x) == 1 && at.y == 1) || (at.x == 0 && at.y == 0) : abs(at.x) == 2 && at.y == 1;
            }

            // Хлопья в клетках size пикселей, shape — сторона квадратика
            float GetFlake(float2 pixel, float size, float speed, float amount, float seed, float shape)
            {
                pixel.x += floor(_WeatherTime * _Snow.z * speed * 0.9 + sin(_WeatherTime * 0.9 + pixel.y * 0.012 + seed) * 5);
                pixel.y += floor(_WeatherTime * _Snow.y * speed);
                float2 cell = floor(pixel / size);
                float2 key = cell + seed * 19.7;
                float2 at = pixel - cell * size - floor(Hash(key + 1.7) * (size - shape)) * float2(1, 0) - floor(Hash(key + 4.9) * (size - shape)) * float2(0, 1);
                bool isIn = all(at >= 0) && all(at < shape);
                // Три пикселя — крестик, а не кубик
                isIn = isIn && (shape < 3 || any(at == 1));
                float tail = _Rising > 0.5 && at.x == floor(shape / 2) && at.y < 0 && at.y >= -(shape + 2) ? 0.55 + at.y * 0.07 : 0;
                return Hash(key) < amount ? max(isIn ? 1 : 0, tail) : 0;
            }

            // Штрихи метели: летят влево и чуть вниз
            float GetDash(float2 pixel, float2 size, float speed, float dash, float amount, float seed)
            {
                pixel += floor(_WeatherTime * speed * float2(1, 0.22));
                float2 cell = floor(pixel / size);
                float2 key = cell + seed * 23.1;
                float2 at = pixel - cell * size - floor(float2(Hash(key + 1.7), Hash(key + 4.9)) * (size - float2(dash, 2)));
                return Hash(key) < amount && at.x >= 0 && at.x < dash && at.y == (at.x < dash * 0.5 ? 0 : 1) ? 1 : 0;
            }

            // Строки рисунков листа, по биту на пиксель
            bool IsLeafPixel(float2 at, float kind)
            {
                if (any(at < 0) || at.x >= 8 || at.y >= 6)
                {
                    return false;
                }

                int x = (int)at.x, y = (int)at.y;
                int rows[6];
                if (kind < 1) { rows[0] = 0x01; rows[1] = 0x1E; rows[2] = 0x3F; rows[3] = 0x7E; rows[4] = 0x38; rows[5] = 0; }
                else if (kind < 2) { rows[0] = 0x08; rows[1] = 0x1C; rows[2] = 0x3E; rows[3] = 0x3E; rows[4] = 0x1C; rows[5] = 0x08; }
                else if (kind < 3) { rows[0] = 0x03; rows[1] = 0x07; rows[2] = 0x1E; rows[3] = 0x3C; rows[4] = 0x38; rows[5] = 0x40; }
                else { rows[0] = 0; rows[1] = 0; rows[2] = 0xFF; rows[3] = 0x7E; rows[4] = 0; rows[5] = 0; }
                return (rows[y] >> x & 1) == 1;
            }

            // Тихий час: листья и капли висят там, где их застало, под каждым листом тень
            half4 GetStill(float2 pixel)
            {
                const float size = 40;
                float2 cell = floor(pixel / size);
                float random = Hash(cell + 12.2), crowd = Noise(cell * 0.37 + 4.4);
                float2 at = pixel - cell * size - floor(4 + (size - 18) * float2(Hash(cell + 5.5), Hash(cell.yx + 8.8))) - float2(0, 6);
                float share = saturate(crowd * 2.4 - 0.75);
                if (random < share * 0.5)
                {
                    float kind = floor(Hash(cell + 3.1) * 4);
                    float2 leaf = Hash(cell + 7.7) > 0.5 ? float2(7 - at.x, at.y) : at;
                    if (IsLeafPixel(leaf, kind))
                    {
                        bool isTop = !IsLeafPixel(leaf + float2(0, 1), kind), isVein = leaf.x == leaf.y + 1;
                        half3 color = Hash(cell + 1.9) > 0.5 ? half3(0.7, 0.55, 0.3) : half3(0.62, 0.42, 0.27);
                        return half4(color * (isVein ? 0.68 : isTop ? 1.18 : 0.95), 1);
                    }

                    return IsLeafPixel(leaf + float2(0, 5), kind) ? half4(0, 0, 0, 0.28) : 0;
                }

                if (random > 1 - share * 0.55)
                {
                    bool isLarge = Hash(cell + 2.9) > 0.5;
                    bool isDrop = isLarge ? at.y >= 3 && at.y < 6 && at.x == 1 || at.y > 0 && at.y < 3 && at.x >= 0 && at.x < 3 || at.y == 0 && at.x == 1 : at.x == 1 && at.y >= 0 && at.y < 3;
                    bool isShine = isLarge ? at.x == 0 && at.y == 2 || at.y == 5 : at.y == 2;
                    return isDrop ? half4(isShine ? half3(0.95, 0.97, 1) : at.y == 0 ? half3(0.35, 0.4, 0.47) : half3(0.58, 0.65, 0.73), 1) : 0;
                }

                return 0;
            }

            // Откуда поднимается снег: от крон, а они выше ствола, и от заборов
            float GetSource(float2 p)
            {
                float2 size = 1 / _WeatherRect.zw;
                float2 uv = (p - _WeatherRect.xy) * size;
                float crown = max(SAMPLE_TEXTURE2D_LOD(_LeafPiles, sampler_LeafPiles, uv - float2(0, 7) * size, 0).r, SAMPLE_TEXTURE2D_LOD(_LeafPiles, sampler_LeafPiles, uv - float2(0, 12) * size, 0).r);
                // Каждая струйка поднимается на свою высоту, иначе над забором встаёт ровная полоса
                float fence = SampleWeatherMask(p - float2(0, 0.5 + 11 * Hash(float2(floor(p.x * 2.7), 4.2)))).b * 0.6;
                return max(crown, fence);
            }

            half4 GetLeaf(float2 pixel)
            {
                const float size = 74;
                pixel.x += floor(_WeatherTime * 34 + sin(_WeatherTime * 1.7 + pixel.y * 0.03) * 9);
                pixel.y += floor(_WeatherTime * 27);
                float2 cell = floor(pixel / size);
                float random = Hash(cell + 2.2);
                if (random > _FallingLeaves)
                {
                    return 0;
                }

                float2 at = pixel - cell * size - floor(8 + (size - 20) * float2(Hash(cell + 5.5), Hash(cell.yx + 8.8)));
                bool isTurned = frac(_WeatherTime * (0.9 + random) + random * 7) > 0.5;
                bool isLeaf = isTurned ? at.x >= 0 && at.x < 3 && at.y >= 0 && at.y < 2 : at.x >= 0 && at.x < 2 && at.y >= 0 && at.y < 3 || at.x == 2 && at.y == 2;
                float kind = Hash(cell + 9.9);
                half3 color = kind > 0.66 ? half3(0.85, 0.36, 0.12) : kind > 0.3 ? half3(0.93, 0.68, 0.18) : half3(0.62, 0.36, 0.17);
                return isLeaf ? half4(color * (at.y == 0 ? 0.78 : 1), 1) : 0;
            }

            half4 SkyFragment(SkyVaryings input) : SV_Target
            {
                // Издалека пиксель игры меньше экранного и мерцал бы: берём кратный покрупнее
                float scale = max(1, ceil(fwidth(input.world.x) * PIXELS - 0.01));
                float2 pixel = floor(input.world * PIXELS / scale);
                float2 p = (pixel + 0.5) * scale / PIXELS;
                float open = smoothstep(0.3, 0.7, SampleWeatherMask(p).r);
                clip(open - 0.02);
                half4 result = 0;
                half3 sky = max(_DaylightColor.rgb, 0.3);

                if (_VeilColor.a > 0)
                {
                    Over(result, _VeilColor.rgb * sky, _VeilColor.a);
                }

                if (_FallingLeaves > 0)
                {
                    half4 leaf = GetLeaf(pixel);
                    Over(result, leaf.rgb * sky, leaf.a);
                }

                if (_Fog > 0)
                {
                    float2 drift = float2(_WeatherTime * 0.09, _WeatherTime * 0.03);
                    float thick = Noise(p * float2(0.06, 0.15) + drift) * 0.66 + Noise(p * float2(0.15, 0.34) - drift * 1.7) * 0.34;
                    float2 grid = fmod(abs(pixel), 4);
                    float2 half_ = floor(grid / 2), rest = grid - half_ * 2;
                    float dither = (4 * fmod(rest.x * 2 + rest.y * 3, 4) + fmod(half_.x * 2 + half_.y * 3, 4) + 0.5) / 16;
                    float level = 0.34 + 0.036 * floor(saturate((thick - 0.22) / 0.55) * 8 + dither);
                    Over(result, half3(0.84, 0.87, 0.89) * sky, level * _Fog);
                }

                if (_Snow.w > 0)
                {
                    float2 q = float2(p.x * 0.16 + _WeatherTime * 1.5, p.y * 1.5 - p.x * 0.22 + _WeatherTime * 0.35);
                    float gust = Noise(q) * 0.6 + Noise(q * 2.7 + 11) * 0.4;
                    Over(result, lerp(sky, 1, 0.3) * half3(0.93, 0.95, 0.98), _Snow.w * (gust > 0.64 ? 0.34 : gust > 0.52 ? 0.26 : gust > 0.4 ? 0.19 : 0.13));
                }

                if (_Rain.x > 0)
                {
                    float2 far = pixel + 511;
                    Over(result, _RainColor.rgb * sky * 0.85, 0.35 * GetDrop(far, 6, _Rain.z * 0.75, _Rain.y * 0.6, _Rain.x, 1));
                    Over(result, _RainColor.rgb * sky, _RainColor.a * GetDrop(pixel, 9, _Rain.z, _Rain.y, _Rain.x, 2));
                    Over(result, _RainColor.rgb * sky * 1.1, 0.8 * step(SampleWeatherMask(p).b, 0.35) * GetSplash(pixel, _Rain.x * 0.75));
                }

                if (_Snow.x > 0)
                {
                    // Ночью хлопья серые: белые крестики были бы звёздами
                    float day = GetDay();
                    half3 flake = _FlakeColor.rgb * lerp(sky, 1, _FlakeColor.a) * lerp(half3(0.74, 0.74, 0.86), 1, day);
                    // В метель хлопья сливаются в штрихи
                    float calm = _Snow.x * (1 - _Snow.w);
                    Over(result, flake * 0.8, 0.75 * GetFlake(pixel, 15, 38, calm * 0.8, 1, 1));
                    Over(result, flake * 0.95, 0.95 * GetFlake(pixel, 24, 50, calm, 2, 1));
                    Over(result, flake, GetFlake(pixel, 41, 62, calm * 0.8, 3, 2));
                    Over(result, flake, GetFlake(pixel, 83, 74, calm * 0.6, 4, day > 0.6 ? 3 : 2));
                    if (_Snow.w > 0)
                    {
                        Over(result, flake * 0.85, 0.6 * GetDash(pixel, float2(26, 9), 190, 6, _Snow.w * 0.6, 5));
                        Over(result, flake, 0.85 * GetDash(pixel, float2(47, 17), 300, 8, _Snow.w * 0.75, 6));
                        Over(result, flake, GetDash(pixel, float2(83, 34), 390, 10, _Snow.w * 0.7, 7));
                    }

                    if (_Rising > 0.01)
                    {
                        float source = GetSource(p);
                        Over(result, flake * 0.92, _Rising * 0.9 * GetFlake(pixel, 9, 46, saturate(source * 0.4), 8, 1));
                        Over(result, flake, _Rising * GetFlake(pixel, 19, 60, saturate(source * 0.35), 9, 2));
                    }
                }

                if (_Still > 0)
                {
                    half4 still = GetStill(pixel);
                    Over(result, still.rgb * sky, still.a * step(Hash(floor(pixel / 40) + 31), _Still));
                }

                if (_Heat > 0.001 && SamplePaved(p) > 0.75)
                {
                    // Марево над асфальтом: дрожащие светлые строчки ползут вверх
                    float row = pixel.y - floor(_WeatherTime * 9);
                    float wave = Noise(float2(p.x * 0.9 + sin(row * 0.7 + _WeatherTime * 2) * 0.4, row * 0.23));
                    Over(result, half3(1, 0.95, 0.82) * sky, _Heat * (wave > 0.68 ? 0.26 : wave > 0.58 ? 0.13 : 0));
                }

                if (_Motes > 0)
                {
                    const float size = 38;
                    float2 q = pixel + float2(0, -floor(_WeatherTime * _MotesRise));
                    float2 cell = floor(q / size);
                    float random = Hash(cell + 0.77);
                    float2 at = q - cell * size - floor(2 + (size - 6) * float2(Hash(cell + 6.1), Hash(cell.yx + 2.9)));
                    float blink = 0.5 + 0.5 * sin(_WeatherTime * (0.7 + random) + random * 40);
                    bool isCore = at.y == 0 && (at.x == 0 || at.x == 1 && random * 7 % 1 > 0.7);
                    Over(result, _MoteColor.rgb, random < _Motes ? _MoteColor.a * (isCore ? blink : 0) : 0);
                }

                Over(result, 1, _Flash);
                return result * open;
            }
            ENDHLSL
        }
    }
}
