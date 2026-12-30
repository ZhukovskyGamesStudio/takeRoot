#ifndef TAKEROOT_WEATHER_COMMON
#define TAKEROOT_WEATHER_COMMON

#define PIXELS 32.0

// Одни на все слои погоды, ставит SkyWeatherView
float _WeatherTime;
float _SnowCover;
float _Wetness;
float _RainOnGround;
float _AutumnLeaves;
half4 _PuddleColor;
float4 _WeatherRect;

TEXTURE2D(_WeatherMask);
SAMPLER(sampler_WeatherMask);

float Hash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
        lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
}

float2 SnapToPixel(float2 world)
{
    return (floor(world * PIXELS) + 0.5) / PIXELS;
}

// r — видно ли здесь небо, g — асфальт и тротуары
half4 SampleWeatherMask(float2 world)
{
    return SAMPLE_TEXTURE2D_LOD(_WeatherMask, sampler_WeatherMask, (world - _WeatherRect.xy) / _WeatherRect.zw, 0);
}

// Высота снега: пятнами сначала, сплошь потом
float SnowRelief(float2 p)
{
    return Noise(p * 0.33) * 0.42 + Noise(p * 0.95 + 17.3) * 0.33 + Noise(p * 3.1 + 5.1) * 0.25;
}

float Drifts(float2 p)
{
    return Noise(p * float2(0.17, 0.26) + 31.7) * 0.7 + Noise(p * float2(0.45, 0.8) + 8.3) * 0.3;
}

// Свет слева сверху, как у всех рисунков. Три ступени тона и ни одной больше: пологие сугробы, а не рябь
half3 SnowTone(float2 p)
{
    float shade = (Drifts(p) - Drifts(p + float2(-0.45, 0.6))) * 2.4;
    half3 snow = shade > 0.2 ? half3(0.97, 0.98, 0.985) : shade > -0.2 ? half3(0.925, 0.94, 0.955) : half3(0.86, 0.885, 0.92);
    // Редкие комки, как пучки на траве
    float2 pixel = floor(p * PIXELS);
    float2 cell = floor(pixel / 41);
    float2 at = pixel - cell * 41 - floor(3 + 32 * float2(Hash(cell + 1.1), Hash(cell.yx + 5.2)));
    bool isLump = Hash(cell + 7.7) < 0.35 && at.x >= 0 && at.x < 4 && at.y >= 0 && at.y < 2;
    return isLump ? (at.y > 0 ? half3(1, 1, 1) : half3(0.8, 0.835, 0.88)) : snow;
}
#endif
