#ifndef TAKEROOT_ANOMALY_COMMON
#define TAKEROOT_ANOMALY_COMMON

#define PIXELS 32.0
#define FRAMES 10.0

// Как Anomaly.Flatness: круг на земле под нашей камерой сплюснут
#define FLATNESS 1.45

float Hash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
}

float2 SnapToPixel(float2 p) { return (floor(p * PIXELS) + 0.5) / PIXELS; }

float2 ToPixels(float2 p) { return floor(p * PIXELS); }

float Flat(float2 p) { return length(p * float2(1, FLATNESS)); }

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
#endif
