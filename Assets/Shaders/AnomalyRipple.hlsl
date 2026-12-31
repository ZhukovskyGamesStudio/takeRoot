#ifndef TAKEROOT_ANOMALY_RIPPLE
#define TAKEROOT_ANOMALY_RIPPLE

// Зыбь: травинки, листья и комья дёрна вырвало из земли, и они застыли в воздухе.
// Отдельно от остальных, потому что искажение картинки их обходит: время в них стоит
// На маленькой зыби меньше предметов, иначе комья висят друг на друге
#define BLADES(r) (int)(r * 5)

half4 _DaylightColor;

int GetClods(float r) { return r < 2.4 ? 3 : 4; }

float2 GetBlade(int i, float r, float seed, out float height)
{
    height = 0.55 + 0.4 * Hash(float2(seed + 5, i));
    int clods = GetClods(r);
    if (i < clods)
    {
        // Каждый ком в своём столбце: над чужой лункой он казался бы лежащим рядом с ямой
        float across = i / (clods - 1.0) * 1.5 - 0.75;
        float depth = (i % 2 == 0 ? 1 : -1) * (Hash(float2(seed, 3)) > 0.5 ? 1 : -1) * (0.25 + 0.5 * Hash(float2(i, seed + 1)));
        return float2(across * r + 0.25 * (Hash(float2(i, seed)) - 0.5), depth * sqrt(1 - across * across) * r / FLATNESS);
    }

    float way = (i + 0.35 * Hash(float2(i, seed))) * 2.39996;
    float far = r * 0.88 * sqrt((i + 0.6) / BLADES(r));
    return float2(cos(way), sin(way) / FLATNESS) * far;
}

void RippleGround(inout Paint paint, float2 p, float r, float seed)
{
    for (int i = 0; i < BLADES(r); i++)
    {
        float height;
        float2 pixel = ToPixels(p - GetBlade(i, r, seed, height)) + 0.5;
        if (i >= GetClods(r))
        {
            if (abs(pixel.x) < (abs(pixel.y) < 1 ? 4 : 2) && abs(pixel.y) < 2)
            {
                Put(paint, half3(0.05, 0.07, 0.05), 0.34, 0);
            }

            continue;
        }

        // Лунка, откуда вырвало ком: дальняя стенка в тени, вокруг крошки земли
        float ragged = 0.18 * (Hash(float2(floor(pixel.x / 2), i)) - 0.5);
        float hole = length(pixel / float2(9.5, 5)) + ragged;
        if (hole < 1)
        {
            bool isWall = length((pixel + float2(0, 2)) / float2(9.5, 5)) + ragged >= 1;
            Put(paint, isWall ? half3(0.17, 0.115, 0.08) : hole > 0.72 && pixel.y < 0 ? half3(0.4, 0.29, 0.19) : half3(0.29, 0.204, 0.137), 1, 0);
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

void RippleAir(inout Paint paint, float2 p, float r, float seed)
{
    half night = saturate(2.4 - 3.4 * max(_DaylightColor.r, max(_DaylightColor.g, _DaylightColor.b)));
    for (int i = 0; i < BLADES(r); i++)
    {
        float height;
        float2 at = GetBlade(i, r, seed, height);
        float2 pixel = ToPixels(p - at - float2(0, height));
        if (any(abs(pixel) > 20))
        {
            continue;
        }

        if (i < GetClods(r))
        {
            PutClod(paint, pixel, i, i + seed, night);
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
            // Сухой лист: плашмя, ребром или скрученный
            float flip = sign(lean);
            float2 turned = float2(pixel.x + pixel.y * flip * 0.7, pixel.y - pixel.x * flip * 0.7) * 0.8;
            int form = floor(3 * Hash(float2(i, seed + 13)));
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
bool IsStill(float2 p, float r, float seed)
{
    Paint paint = (Paint)0;
    RippleGround(paint, p, r, seed);
    RippleAir(paint, p, r, seed);
    return paint.alpha > 0;
}
#endif
