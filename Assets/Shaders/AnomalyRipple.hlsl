#ifndef TAKEROOT_ANOMALY_RIPPLE
#define TAKEROOT_ANOMALY_RIPPLE

// Зыбь: травинки, листья и комья дёрна вырвало из земли, и они застыли в воздухе.
// Отдельно от остальных, потому что искажение картинки их обходит: время в них стоит
// На маленькой зыби меньше предметов, иначе комья висят друг на друге
#define BLADES(r) (int)(r * 5)

half4 _DaylightColor;

bool IsClod(int i) { return i % 3 == 1; }

float2 GetBlade(int i, float r, float seed, out float height)
{
    float way = (i + 0.35 * Hash(float2(i, seed))) * 2.39996;
    float far = r * 0.88 * sqrt((i + 0.6) / BLADES(r));
    height = 0.55 + 0.4 * Hash(float2(seed + 5, i));
    return float2(cos(way), sin(way) / FLATNESS) * far;
}

void RippleGround(inout Paint paint, float2 p, float r, float seed)
{
    for (int i = 0; i < BLADES(r); i++)
    {
        float height;
        float2 pixel = ToPixels(p - GetBlade(i, r, seed, height)) + 0.5;
        if (!IsClod(i))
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

        for (int k = 0; k < 4; k++)
        {
            float2 key = float2(i * 7 + k, seed);
            float turn = (k + Hash(key)) * 1.57;
            float2 crumb = pixel - 0.5 - floor(float2(cos(turn) * 13, sin(turn) * 7.5));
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
    int kind = i / 3 % 3;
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
        half glow = 0.12;
        if (IsTurf(q, clod, key))
        {
            float grass = Hash(floor(q / float2(1, 2)) + key);
            color = grass > 0.72 ? half3(0.62, 0.72, 0.34) : grass > 0.25 ? half3(0.47, 0.6, 0.26) : half3(0.35, 0.47, 0.2);
            if (!IsTurf(q + float2(0, 1), clod, key))
            {
                color = lerp(half3(0.66, 0.76, 0.38), half3(0.56, 0.65, 0.72), night);
                glow = 0.12 + 0.5 * night;
            }
        }
        else
        {
            // Бахрома травы свисает на срез, ниже земля с камешками, справа тень
            float fringe = Hash(float2(q.x, key + 1)) * 3;
            float soil = Hash(floor(q / 2) + key);
            bool isUnderTurf = IsTurf(q + float2(0, 1 + floor(fringe)), clod, key);
            color = isUnderTurf ? half3(0.29, 0.39, 0.17) : soil > 0.9 ? half3(0.56, 0.5, 0.43) : soil > 0.55 ? half3(0.43, 0.3, 0.2) : half3(0.35, 0.24, 0.16);
            color *= !isUnderTurf && q.x > clod.x * 0.35 ? 0.78 : 1;
        }

        Put(paint, color, 1, glow);
        return;
    }

    // Отдельные стебли над дерниной
    float stem = Hash(float2(q.x, key + 2));
    if (stem > 0.72 && q.y > 0 && IsTurf(q - float2(0, 1 + floor(stem * 3)), clod, key))
    {
        Put(paint, lerp(half3(0.55, 0.67, 0.3), half3(0.56, 0.65, 0.72), night), 1, 0.12 + 0.5 * night);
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
    half night = saturate(1.5 - 3 * max(_DaylightColor.r, max(_DaylightColor.g, _DaylightColor.b)));
    for (int i = 0; i < BLADES(r); i++)
    {
        float height;
        float2 at = GetBlade(i, r, seed, height);
        float2 pixel = ToPixels(p - at - float2(0, height));
        if (any(abs(pixel) > 20))
        {
            continue;
        }

        if (IsClod(i))
        {
            PutClod(paint, pixel, i, i + seed, night);
            continue;
        }

        float lean = (Hash(float2(seed, i + 21)) - 0.5) * 2.4;
        if (i % 3 == 0)
        {
            // Травинка с изгибом, корешок светлее
            float reach = 6 + floor(3 * Hash(float2(i, seed + 2)));
            float bent = floor(pixel.y * lean + pixel.y * pixel.y * 0.05 * sign(lean) + 0.5);
            float width = abs(lean) > 0.7 ? 3 : 2;
            if (abs(pixel.y) <= reach && pixel.x - bent >= 0 && pixel.x - bent < width)
            {
                bool isLit = pixel.x == bent;
                half3 color = !isLit && pixel.x - bent == width - 1 ? half3(0.2, 0.29, 0.13) : pixel.y < -reach + 3 ? half3(0.78, 0.78, 0.52) : half3(0.5, 0.63, 0.27);
                Put(paint, isLit ? lerp(color, half3(0.56, 0.65, 0.72), night) : color, 1, isLit ? 0.2 + 0.45 * night : 0.2);
            }
        }
        else
        {
            // Сухой лист
            float2 turned = float2(pixel.x + pixel.y * sign(lean), pixel.y - pixel.x * sign(lean)) * 0.7;
            if (abs(turned.x) / 5 + abs(turned.y) / 2.6 < 1)
            {
                bool isLit = turned.y > 0.6;
                half3 color = abs(turned.y) < 0.6 ? half3(0.42, 0.28, 0.13) : isLit ? half3(0.8, 0.58, 0.26) : half3(0.62, 0.42, 0.18);
                Put(paint, isLit ? lerp(color, half3(0.56, 0.65, 0.72), night * 0.7) : color, 1, isLit ? 0.2 + 0.4 * night : 0.2);
            }
        }
    }
}

bool InRippleAir(float2 p, float r, float seed)
{
    Paint paint = (Paint)0;
    RippleAir(paint, p, r, seed);
    return paint.alpha > 0;
}
#endif
