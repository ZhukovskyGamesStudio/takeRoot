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
half4 _DaylightColor;
// Доли жары, заморозка и второй луны
float _Heat, _Frost, _MoonShadow, _Storm;
// x — насколько сейчас закат или рассвет, y — насколько он поздний
float4 _Dusk;
// Вчетверо мельче клетки: r — проезжая часть, g — дорожки и площадки
TEXTURE2D(_PavedMask);
SAMPLER(sampler_PavedMask);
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

// r — видно ли небо, g — кусок целой стены рядом со срезанной, b — отвесные доски и стены, a — может ли тут быть лужа
half4 SampleWeatherMask(float2 world)
{
    return SAMPLE_TEXTURE2D_LOD(_WeatherMask, sampler_WeatherMask, (world - _WeatherRect.xy) / _WeatherRect.zw, 0);
}

// 1 — дорога, 0.5 — утоптано, 0 — трава
float SamplePaved(float2 world)
{
    half4 c = SAMPLE_TEXTURE2D_LOD(_PavedMask, sampler_PavedMask, (world - _WeatherRect.xy) / _WeatherRect.zw, 0);
    return c.r > 0.5 ? 1 : c.g > 0.5 ? 0.5 : 0;
}

float GetDay()
{
    return saturate((dot(_DaylightColor.rgb, 1.0 / 3) - 0.3) / 0.35);
}

// Ночью снег серо-синий, а не ярко-синий
half3 GetSnowLight(half brightness)
{
    half3 usual = lerp(half3(1.17, 1.03, 0.8), 1, GetDay());
    // Рыжее небо красило бы снег в бурый: свет на закате персиковый, тени сиреневые
    half light = dot(_DaylightColor.rgb, 1.0 / 3);
    half lit = saturate((brightness - 0.8) / 0.13);
    half3 shade = lerp(half3(0.84, 0.86, 1.02), half3(0.82, 0.84, 1.06), _Dusk.y), peach = lerp(half3(1.03, 0.9, 0.87), half3(1.03, 0.9, 0.97), _Dusk.y);
    half3 sunset = lerp(shade, peach, lit) * light * lerp(1, 1.15, _Dusk.y) / max(_DaylightColor.rgb, 0.05);
    return lerp(usual, sunset, _Dusk.x);
}

half3 LightSnow(half3 snow)
{
    return snow * GetSnowLight(dot(snow, 1.0 / 3));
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

// Сколько снега лежит здесь на земле, меньше нуля — нисколько. Первый снег не ложится на люки и под стены
float GetSnowDepth(float2 p, float paved, float free)
{
    float early = saturate(2.4 - _SnowCover * 3);
    float ragged = (Noise(p * 9) - 0.5) * 0.16 * early;
    // С дорог снег сходит раньше, а в полную зиму лежит сплошь
    return _SnowCover * 1.45 - 0.25 - SnowRelief(p) * 0.95 - ragged - paved * 0.55 * saturate(2.2 - _SnowCover * 2.4) - (1 - free) * 0.6 * early;
}

float Drifts(float2 p)
{
    return Noise(p * float2(0.5, 1.9) + 31.7) * 0.62 + Noise(p * float2(1.2, 4.3) + 8.3) * 0.38;
}

// Свет слева сверху, как у всех рисунков. Наметённые ветром полосы, три близкие ступени
half3 SnowTone(float2 p)
{
    // В темноте разница тонов иначе пропадает
    float night = 0.07 * (1 - GetDay());
    float shade = Drifts(p) - Drifts(p + float2(-0.22, 0.2));
    return shade > 0.2 ? half3(0.905, 0.925, 0.95) + night : shade > -0.21 ? half3(0.868, 0.893, 0.925) : half3(0.828, 0.858, 0.9) - night;
}
#endif
