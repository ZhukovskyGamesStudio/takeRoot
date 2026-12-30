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

// Три ступени тона и ни одной больше: так же нарисованы остальные спрайты
half3 SnowTone(float shade)
{
    return shade > 0.62 ? half3(0.97, 0.985, 1) : shade > 0.36 ? half3(0.885, 0.92, 0.965) : half3(0.79, 0.845, 0.92);
}
#endif
