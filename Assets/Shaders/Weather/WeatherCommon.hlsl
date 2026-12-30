#ifndef TAKEROOT_WEATHER_COMMON
#define TAKEROOT_WEATHER_COMMON

#define PIXELS 32.0

// Одни на все слои погоды, ставит SkyWeatherView
float _WeatherTime;
float _SnowCover;
float _Wetness;
float _RainOnGround;
float _AutumnLeaves;
float _Grey;
half4 _PuddleColor;
half4 _PuddleLight;
// Кучки листьев под кронами
TEXTURE2D(_LeafPiles);
SAMPLER(sampler_LeafPiles);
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

// r — видно ли небо, g — асфальт и тротуары, b — отвесные доски и стены, a — может ли тут быть лужа
half4 SampleWeatherMask(float2 world)
{
    return SAMPLE_TEXTURE2D_LOD(_WeatherMask, sampler_WeatherMask, (world - _WeatherRect.xy) / _WeatherRect.zw, 0);
}

// Тихий час забирает цвет у всего под открытым небом, но не у комнат, куда заглянули
half3 TakeColor(half3 color, float2 world)
{
    // Подвалы и верхние этажи лежат за краем карты
    float2 uv = (world - _WeatherRect.xy) / _WeatherRect.zw;
    return _Grey > 0.001 && all(uv > 0) && all(uv < 1) ? lerp(color, dot(color, half3(0.3, 0.59, 0.11)), _Grey * SampleWeatherMask(world).r) : color;
}

// Высота снега: пятнами сначала, сплошь потом
float SnowRelief(float2 p)
{
    return Noise(p * 0.33) * 0.42 + Noise(p * 0.95 + 17.3) * 0.33 + Noise(p * 3.1 + 5.1) * 0.25;
}

float Drifts(float2 p)
{
    return Noise(p * float2(0.5, 1.9) + 31.7) * 0.62 + Noise(p * float2(1.2, 4.3) + 8.3) * 0.38;
}

// Свет слева сверху, как у всех рисунков. Наметённые ветром полосы, три близкие ступени
half3 SnowTone(float2 p)
{
    float shade = Drifts(p) - Drifts(p + float2(-0.22, 0.2));
    return shade > 0.2 ? half3(0.905, 0.925, 0.95) : shade > -0.21 ? half3(0.868, 0.893, 0.925) : half3(0.828, 0.858, 0.9);
}
#endif
