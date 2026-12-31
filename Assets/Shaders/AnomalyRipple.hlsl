#ifndef TAKEROOT_ANOMALY_RIPPLE
#define TAKEROOT_ANOMALY_RIPPLE

// Зыбь: травинки, листья и комья дёрна вырвало из земли, и они висят в воздухе. Время здесь тянется,
// поэтому всё движется еле заметно: на целые пиксели рисунка и у каждого предмета в свой черёд.
// Отдельно от остальных, потому что искажение картинки их обходит
#define THINGS 20

half4 _DaylightColor;

// Место на земле, высота, число для случайностей. Первыми идут комья. Считает RippleThings
float4 _Things[THINGS];
int _ThingCount, _ClodCount;

// На сколько пикселей предмет сейчас сдвинут. Ком и травинка ходят вверх-вниз, лист в четыре приёма опускается и медленно всплывает
int2 GetDrift(int i, out int stage)
{
    float key = _Things[i].w;
    stage = 0;
    if (i < _ClodCount)
    {
        return int2(0, floor(1.99 * (1 + sin(_Time.y * 6.283 / (5 + frac(key)) + key))));
    }

    if (i % 2 == 0)
    {
        return int2(0, floor(1.49 * (1 + sin(_Time.y * 6.283 / (6 + frac(key) * 2) + key))));
    }

    float turn = frac(_Time.y / 11 + key * 0.37) * 11;
    stage = turn < 7.2 ? (int)(turn / 1.8) : 0;
    return turn < 7.2 ? int2(stage == 1 ? 1 : stage == 3 ? -1 : 0, 6 - stage * 2) : int2(0, min(6, (int)((turn - 7.2) / 0.55)));
}

void RippleGround(inout Paint paint, float2 p)
{
    for (int i = 0; i < _ThingCount; i++)
    {
        float2 pixel = ToPixels(p - _Things[i].xy) + 0.5;
        if (any(abs(pixel) > 24))
        {
            continue;
        }

        int stage;
        int up = GetDrift(i, stage).y;
        float seed = _Things[i].w;
        if (i >= _ClodCount)
        {
            // Чем выше предмет, тем меньше под ним тень
            float wide = i % 2 == 0 ? 5 - up : 5 - up / 2;
            if (abs(pixel.x) < (abs(pixel.y) < 1 ? wide : wide - 2) && abs(pixel.y) < 2)
            {
                Put(paint, half3(0.05, 0.07, 0.05), 0.34, 0);
            }

            continue;
        }

        // Лунка, откуда вырвало ком: дальняя стенка в тени, на дне тень кома, вокруг крошки земли
        float ragged = 0.18 * (Hash(float2(floor(pixel.x / 2), i)) - 0.5);
        float hole = length(pixel / float2(9.5, 5)) + ragged;
        if (hole < 1)
        {
            bool isWall = length((pixel + float2(0, 2)) / float2(9.5, 5)) + ragged >= 1;
            bool isShade = length((pixel + float2(0, 0.5)) / float2(7.5 - up, 3.1 - up * 0.35)) < 1;
            Put(paint, isWall ? half3(0.17, 0.115, 0.08) : isShade ? half3(0.225, 0.155, 0.105) : hole > 0.72 && pixel.y < 0 ? half3(0.4, 0.29, 0.19) : half3(0.29, 0.204, 0.137), 1, 0);
        }

        for (int k = 0; k < 2 + (int)(4 * Hash(float2(i, seed + 6))); k++)
        {
            float2 key = float2(i * 7 + k, seed);
            float turn = Hash(key) * 6.283, away = 1 + 0.45 * Hash(key + 5);
            float2 crumb = pixel - 0.5 - floor(float2(cos(turn) * 13, sin(turn) * 7.5) * away);
            if (crumb.x >= 0 && crumb.x < 2 + step(0.5, Hash(key + 3)) && crumb.y >= 0 && crumb.y < 2)
            {
                Put(paint, crumb.y < 1 ? half3(0.2, 0.14, 0.1) : half3(0.38, 0.27, 0.18), 1, 0);
            }
        }
    }
}

// Крошки земли ползут из лунки к кому, пиксель за 0,7 секунды
void PutCrumbs(inout Paint paint, float2 pixel, int i)
{
    float key = _Things[i].w, reach = floor(_Things[i].z * PIXELS) - 5;
    for (int k = 0; k < 4; k++)
    {
        float turn = _Time.y / (0.7 * reach) + k * 0.25 + frac(key);
        float2 own = float2(k + floor(turn) * 5, key);
        float2 crumb = pixel - float2(floor((Hash(own) - 0.5) * 13), 1 + floor(frac(turn) * reach));
        if (crumb.x >= 0 && crumb.x < (Hash(own + 3) > 0.5 ? 3 : 2) && crumb.y >= 0 && crumb.y < 2)
        {
            Put(paint, crumb.y < 1 ? half3(0.2, 0.14, 0.1) : half3(0.46, 0.33, 0.22), 1, 0.1);
        }
    }
}

// Половина ширины, глубина земли, перекос низа
float3 GetClod(int i)
{
    int kind = i % 3;
    return kind == 0 ? float3(10, 8, 2.5) : kind == 1 ? float3(7.5, 11, -1.5) : float3(9, 7, -3);
}

float ToTurf(float2 q, float3 clod) { return length(q / float2(clod.x, 3.4)); }

bool IsTurf(float2 q, float3 clod, float key) { return ToTurf(q, clod) + 0.22 * (Hash(float2(floor(q.x / 2), key)) - 0.4) < 1; }

bool IsSoil(float2 q, float3 clod, float key)
{
    float across = abs(q.x - clod.z * saturate(-q.y / clod.y)) / clod.x;
    return q.y <= 0 && across < 1 && -q.y < clod.y * (1 - across * across) + 1.5 + 2.4 * (Hash(float2(floor(q.x / 2), key + 4)) - 0.5);
}

bool InClod(float2 q, float3 clod, float key) { return IsTurf(q, clod, key) || IsSoil(q, clod, key); }

void PutClod(inout Paint paint, float2 q, int i, float key, half night)
{
    float3 clod = GetClod(i);
    if (InClod(q, clod, key))
    {
        half3 color;
        half glow = 0.12 + 0.22 * night;
        if (IsTurf(q, clod, key))
        {
            float grass = Hash(floor(q / float2(1, 2)) + key);
            color = grass > 0.72 ? half3(0.62, 0.72, 0.34) : grass > 0.25 ? half3(0.47, 0.6, 0.26) : half3(0.35, 0.47, 0.2);
            if (!IsTurf(q + float2(0, 1), clod, key))
            {
                // Ночью верхний край прерывисто ловит холодный свет
                bool isGlint = Hash(float2(floor(q.x / 3), key + 6)) > 0.35;
                color = lerp(half3(0.66, 0.76, 0.38), isGlint ? half3(0.56, 0.68, 0.74) : half3(0.5, 0.62, 0.4), night);
                glow = 0.12 + 0.6 * night;
            }
        }
        else
        {
            // Бахрома травы свисает на срез, ниже земля с камешками, справа тень
            float fringe = Hash(float2(q.x, key + 1)) * 3;
            float soil = Hash(floor(q / 2) + key);
            bool isUnderTurf = IsTurf(q + float2(0, 1 + floor(fringe)), clod, key);
            color = isUnderTurf ? half3(0.29, 0.39, 0.17) : soil > 0.9 ? half3(0.56, 0.5, 0.43) : soil > 0.55 ? half3(0.43, 0.3, 0.2) : half3(0.35, 0.24, 0.16);
            glow = 0.12 + 0.1 * night;
            color *= !isUnderTurf && q.x > clod.x * 0.35 ? 0.78 : 1;
        }

        Put(paint, color, 1, glow);
        return;
    }

    // Отдельные стебли над дерниной, все разной высоты. Ночью холодный свет ловят только кончики
    float stem = Hash(float2(q.x, key + 2));
    float2 root = q - float2(0, 2 + floor(4 * Hash(float2(q.x, key + 8))));
    if (stem > 0.68 && q.y > 0 && IsTurf(root, clod, key))
    {
        bool isTip = !IsTurf(root + float2(0, 1), clod, key);
        Put(paint, isTip ? lerp(half3(0.62, 0.74, 0.36), half3(0.56, 0.68, 0.74), night) : half3(0.55, 0.67, 0.3), 1, 0.12 + (isTip ? 0.5 : 0.22) * night);
        return;
    }

    // Корешки висят из земли
    for (int k = -1; k <= 1; k++)
    {
        float from = k * 4 + clod.z * 0.6 + floor(2 * Hash(float2(k, key))), length_ = 3 + 3 * Hash(float2(key, k + 5));
        float low = -clod.y - length_ + abs(k) * 2;
        if (q.y < -2 && q.y > low && floor(q.x - from - k * 0.25 * (-clod.y - q.y) + 0.5) == 0)
        {
            Put(paint, half3(0.52, 0.42, 0.3), 1, 0.12);
            return;
        }
    }

    if (InClod(q + float2(1, 0), clod, key) || InClod(q - float2(1, 0), clod, key) || InClod(q + float2(0, 1), clod, key) || InClod(q - float2(0, 1), clod, key))
    {
        Put(paint, half3(0.18, 0.125, 0.086), 1, 0);
    }
}

void RippleAir(inout Paint paint, float2 p)
{
    half night = saturate(2.4 - 3.4 * max(_DaylightColor.r, max(_DaylightColor.g, _DaylightColor.b)));
    for (int i = 0; i < _ThingCount; i++)
    {
        float2 ground = ToPixels(p - _Things[i].xy);
        if (abs(ground.x) > 20 || ground.y < -10 || ground.y > 60)
        {
            continue;
        }

        int stage;
        float seed = _Things[i].w;
        float2 pixel = ground - floor(float2(0, _Things[i].z * PIXELS)) - GetDrift(i, stage);
        if (i < _ClodCount)
        {
            PutCrumbs(paint, ground, i);
            PutClod(paint, pixel, i, seed, night);
            continue;
        }

        float lean = (Hash(float2(seed, i + 21)) - 0.5) * 2.4;
        if (i % 2 == 0)
        {
            // Травинка с изгибом, корешок светлее
            float reach = 4 + floor(5 * Hash(float2(i, seed + 2)));
            float bent = floor(pixel.y * lean + pixel.y * pixel.y * 0.05 * sign(lean) + 0.5);
            float width = abs(lean) > 0.7 ? 3 : 2;
            if (abs(pixel.y) <= reach && pixel.x - bent >= 0 && pixel.x - bent < width)
            {
                bool isLit = pixel.x == bent;
                half3 color = !isLit && pixel.x - bent == width - 1 ? half3(0.2, 0.29, 0.13) : pixel.y < -reach + 3 ? half3(0.78, 0.78, 0.52) : half3(0.5, 0.63, 0.27);
                Put(paint, isLit ? lerp(color, half3(0.56, 0.65, 0.72), night) : color, 1, isLit ? 0.2 + 0.5 * night : 0.2 + 0.2 * night);
            }
        }
        else
        {
            // Сухой лист, пока опускается, поворачивается то плашмя, то ребром
            float flip = sign(lean);
            float2 turned = float2(pixel.x + pixel.y * flip * 0.7, pixel.y - pixel.x * flip * 0.7) * 0.8;
            int form = (int)(3 * Hash(float2(i, seed + 13)) + stage % 2) % 3;
            bool isIn = form == 0 ? abs(turned.x) / 5.5 + abs(turned.y) / 3.2 < 1
                : form == 1 ? abs(turned.x) < 5 && abs(turned.y - turned.x * turned.x * 0.06) < 0.8
                : length(turned / float2(3.4, 2.6)) < 1 && !(turned.x > 1 && abs(turned.y) < 0.8);
            bool isStalk = form != 1 && turned.x < -3 && turned.x > -7 && abs(turned.y) < 0.6;
            if (isIn || isStalk)
            {
                bool isLit = turned.y > 0.6;
                half3 color = isStalk || form == 0 && abs(turned.y) < 0.6 ? half3(0.42, 0.28, 0.13) : isLit ? half3(0.72, 0.53, 0.25) : half3(0.56, 0.38, 0.17);
                Put(paint, isLit ? lerp(color, half3(0.56, 0.65, 0.72), night * 0.5) : color, 1, 0.2 + 0.25 * night);
            }
        }
    }
}

// Искажение обходит всё, что вырвано из земли, и сами лунки
bool IsStill(float2 p)
{
    Paint paint = (Paint)0;
    RippleGround(paint, p);
    RippleAir(paint, p);
    return paint.alpha > 0;
}
#endif
