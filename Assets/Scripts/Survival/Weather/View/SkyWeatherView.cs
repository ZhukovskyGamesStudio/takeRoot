using System;
using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Survival {
    // Как погода выглядит: небо, осадки, лужи, снег на земле и на всём, что стоит на улице. На игру не влияет, у каждого игрока своя
    public class SkyWeatherView : IUpdatable {
        // Выше дорог и люков, ниже пола домов
        // Ниже пола домов (Floors в сцене, -96), иначе снег и лужи видны в комнатах
        private const int GroundOrder = -97;
        private const float ChangeHours = 0.12f, FastestTime = 1.5f, TimeLoop = 3000f;
        private const string Materials = "Survival/";

        private static readonly int WeatherTime = Shader.PropertyToID("_WeatherTime"), SnowCover = Shader.PropertyToID("_SnowCover"), Wetness = Shader.PropertyToID("_Wetness"),
            RainOnGround = Shader.PropertyToID("_RainOnGround"), AutumnLeaves = Shader.PropertyToID("_AutumnLeaves"), PuddleColor = Shader.PropertyToID("_PuddleColor"),
            RainColor = Shader.PropertyToID("_RainColor"), FlakeColor = Shader.PropertyToID("_FlakeColor"), MoteColor = Shader.PropertyToID("_MoteColor"), VeilColor = Shader.PropertyToID("_VeilColor"),
            Rain = Shader.PropertyToID("_Rain"), Snow = Shader.PropertyToID("_Snow"), Fog = Shader.PropertyToID("_Fog"), FallingLeaves = Shader.PropertyToID("_FallingLeaves"),
            Still = Shader.PropertyToID("_Still"), Rising = Shader.PropertyToID("_Rising"), Grey = Shader.PropertyToID("_Grey"), PuddleLight = Shader.PropertyToID("_PuddleLight"), Heat = Shader.PropertyToID("_Heat"), Frost = Shader.PropertyToID("_Frost"), Storm = Shader.PropertyToID("_Storm"), Dusk = Shader.PropertyToID("_Dusk"), Motes = Shader.PropertyToID("_Motes"), MotesRise = Shader.PropertyToID("_MotesRise"), Flash = Shader.PropertyToID("_Flash");

        private static readonly Color Puddle = new(0.2f, 0.24f, 0.27f, 0.72f), CopperPuddle = new(0.31f, 0.17f, 0.1f, 0.92f);

        // Блик на луже. Непрозрачность — есть ли по краю патина
        private static readonly Color PuddleShine = new(0.56f, 0.64f, 0.71f, 0f), CopperShine = new(0.8f, 0.47f, 0.24f, 1f);

        private readonly IWeatherService _weather;
        private readonly ILightingService _lighting;
        private readonly IUpdateService _updateService;
        private readonly WeatherMask _mask;
        private readonly Material _sky;
        private readonly GameObject _root;
        private readonly Dictionary<WeatherType, float> _shares = new();
        private readonly List<WeatherType> _types = new((WeatherType[])Enum.GetValues(typeof(WeatherType)));
        private readonly MoonShadows _shadows;
        private Color _puddle = Puddle;
        private float _time, _flash, _nextFlash;

        public SkyWeatherView(IWeatherService weather, ILightingService lighting, IUpdateService updateService, DistrictBuilder district, IFogOfWarService fog) {
            _weather = weather;
            _lighting = lighting;
            _updateService = updateService;
            _root = new GameObject("Weather");
            _mask = new WeatherMask(district.Plan, district.Root, fog);
            _sky = Object.Instantiate(Resources.Load<Material>(Materials + "SkyWeather"));
            CreateLayer("Ground", district.Plan.Area, Resources.Load<Material>(Materials + "GroundWeather"), GroundOrder);
            CreateLayer("Sky", district.Plan.Area, _sky, FindFogOrder() - 1);
            SeasonSprites sprites = new(Resources.Load<Material>(Materials + "SeasonSprite"), Resources.Load<Material>(Materials + "StreetWire"));
            sprites.Dress(district);
            new SnowStrips(Resources.Load<Material>(Materials + "SnowStrips"), _root.transform, GroundOrder).Create(district.Plan);
            _shadows = new MoonShadows(Resources.Load<Material>(Materials + "MoonShadow"), _root.transform, sprites.Standing, district.Plan);
            foreach (WeatherType type in _types) {
                _shares[type] = 0f;
            }

            _weather.Jumped += SetAtOnce;
            SetAtOnce();
            _updateService.Register(this);
        }

        public void Update() {
            float step = Time.timeScale > 0f ? Mathf.Max(_weather.HoursPassed, Time.unscaledDeltaTime / 90f) / ChangeHours : 0f;
            foreach (WeatherType type in _types) {
                _shares[type] = Mathf.MoveTowards(_shares[type], type == _weather.Weather.Value ? 1f : 0f, step);
            }

            // На ускорении дождь не превращается в мельтешение
            _time = Mathf.Repeat(_time + Time.unscaledDeltaTime * Mathf.Min(Time.timeScale, FastestTime), TimeLoop);
            _mask.Update();
            Draw();
        }

        public void Dispose() {
            _weather.Jumped -= SetAtOnce;
            _updateService.Unregister(this);
            Shader.SetGlobalFloat(SnowCover, 0f);
            Shader.SetGlobalFloat(AutumnLeaves, 0f);
            Shader.SetGlobalFloat(Grey, 0f);
            Shader.SetGlobalFloat(Heat, 0f);
            Shader.SetGlobalFloat(Frost, 0f);
            Shader.SetGlobalFloat(Storm, 0f);
            Shader.SetGlobalVector(Dusk, Vector4.zero);
            _mask.Dispose();
            Object.Destroy(_sky);
            Object.Destroy(_root);
        }

        private void SetAtOnce() {
            foreach (WeatherType type in _types) {
                _shares[type] = type == _weather.Weather.Value ? 1f : 0f;
            }

            Draw();
        }

        private void Draw() {
            _lighting.SetSky(_weather.Sky);
            float rain = _shares[WeatherType.Rain], downpour = _shares[WeatherType.Downpour], copper = _shares[WeatherType.CopperRain];
            float snow = _shares[WeatherType.Snow], blizzard = _shares[WeatherType.Blizzard], reversed = _shares[WeatherType.ReversedSnow];
            float falling = Mathf.Max(rain, downpour, copper);

            Shader.SetGlobalFloat(WeatherTime, _time);
            Shader.SetGlobalFloat(SnowCover, _weather.SnowCover);
            Shader.SetGlobalFloat(Wetness, _weather.Wetness);
            Shader.SetGlobalFloat(RainOnGround, falling);
            Shader.SetGlobalFloat(AutumnLeaves, GetAutumn());
            _puddle = copper > 0.5f ? Color.Lerp(_puddle, CopperPuddle, 0.02f) : _weather.Wetness < 0.05f || downpour > 0.5f ? Puddle : _puddle;
            Shader.SetGlobalColor(PuddleColor, _puddle);
            Shader.SetGlobalColor(PuddleLight, Color.Lerp(PuddleShine, CopperShine, Mathf.InverseLerp(Puddle.b, CopperPuddle.b, _puddle.b)));
            Shader.SetGlobalFloat(Grey, Mathf.Max(_shares[WeatherType.QuietHour] * 0.85f, _shares[WeatherType.SecondMoon] * 0.5f));
            Shader.SetGlobalFloat(Heat, _shares[WeatherType.Heat]);
            Shader.SetGlobalFloat(Frost, _shares[WeatherType.Frost] * Mathf.Clamp01(1f - 2f * _weather.SnowCover));
            Shader.SetGlobalFloat(Storm, blizzard);
            Shader.SetGlobalVector(Dusk, GetDusk() * (1f - _shares[WeatherType.SecondMoon]));
            _shadows.Show(_shares[WeatherType.SecondMoon]);

            _sky.SetVector(Rain, new Vector4(rain * 0.45f + downpour + copper * 0.6f, rain * 9f + downpour * 15f + copper * 11f, 300f + rain * 320f + downpour * 560f + copper * 90f, rain * 0.12f + downpour * 0.3f));
            _sky.SetColor(RainColor, Color.Lerp(new Color(0.74f, 0.83f, 0.93f, 0.55f), new Color(1f, 0.6f, 0.26f, 0.9f), copper));
            _sky.SetVector(Snow, new Vector4(snow * 0.5f + blizzard * 0.95f + reversed * 0.8f, snow + blizzard * 1.7f - reversed, snow * 0.25f + blizzard * 3.4f, blizzard));
            _sky.SetColor(FlakeColor, Color.Lerp(new Color(1f, 1f, 1f, 0.6f), new Color(0.88f, 0.82f, 1f, 0.85f), reversed));
            _sky.SetFloat(Fog, _shares[WeatherType.Fog] + downpour * 0.16f + blizzard * 0.2f);
            _sky.SetFloat(FallingLeaves, GetFallingLeaves());
            _sky.SetFloat(Still, _shares[WeatherType.QuietHour]);
            _sky.SetFloat(Rising, reversed);
            DrawAir();
            DrawLightning(downpour);
        }

        // Закат и рассвет для снега: сколько и насколько поздний. Небо в это время рыжее, а снег должен быть розовым и сиреневым
        private Vector4 GetDusk() {
            const float dawnShare = 0.7f;
            float evening = _weather.Hour - _weather.Sky.Sunset, morning = _weather.Sky.Sunrise - _weather.Hour;
            float dusk = Mathf.InverseLerp(-0.9f, 0.3f, evening) * Mathf.InverseLerp(3.6f, 2.6f, evening), dawn = Mathf.InverseLerp(-0.4f, 0.3f, morning) * Mathf.InverseLerp(2.8f, 1.8f, morning) * dawnShare;
            return dusk > dawn ? new Vector4(dusk, Mathf.InverseLerp(0.9f, 2.1f, evening)) : new Vector4(dawn, Mathf.InverseLerp(0.6f, 1.8f, morning));
        }

        private void DrawAir() {
            (float share, float amount, float rise, Color color) motes = default;
            (float share, Color color) veil = default;
            foreach (WeatherType type in _types) {
                (float amount, float rise, Color mote, Color cover) = GetAir(type);
                if (_shares[type] > motes.share) {
                    motes = (_shares[type], amount, rise, mote);
                    veil = (_shares[type], cover);
                }
            }

            _sky.SetFloat(Motes, motes.amount * motes.share);
            _sky.SetFloat(MotesRise, motes.rise);
            _sky.SetColor(MoteColor, motes.color);
            veil.color.a *= veil.share;
            _sky.SetColor(VeilColor, veil.color);
        }

        // Пылинки в воздухе и дымка: по ним погоду узнают, даже если с неба ничего не падает
        private static (float amount, float rise, Color mote, Color veil) GetAir(WeatherType type) => type switch {
            WeatherType.QuietHour => (0f, 0f, Color.clear, new Color(0.56f, 0.57f, 0.6f, 0.14f)),
            WeatherType.SecondMoon => (0f, 0f, Color.clear, new Color(0.4f, 0.52f, 0.68f, 0.1f)),
            WeatherType.CopperRain => (0f, 0f, Color.clear, new Color(0.75f, 0.45f, 0.2f, 0.06f)),
            WeatherType.ReversedSnow => (0f, 0f, Color.clear, new Color(0.16f, 0.13f, 0.3f, 0.12f)),
            WeatherType.Heat => (0.16f, 5f, new Color(1f, 0.93f, 0.65f, 0.8f), new Color(1f, 0.72f, 0.3f, 0.09f)),
            WeatherType.Frost => (0.1f, 0f, new Color(0.88f, 0.97f, 1f, 0.95f), new Color(0.55f, 0.75f, 1f, 0.08f)),
            _ => default
        };

        private void DrawLightning(float downpour) {
            const float strength = 0.4f, fading = 1.6f;
            _flash = Mathf.Max(0f, _flash - Time.deltaTime * fading);
            if (downpour > 0.9f && _time > _nextFlash) {
                _flash = strength;
                _nextFlash = _time + Random.Range(6f, 18f);
            } else if (_nextFlash - _time > TimeLoop / 2f) {
                _nextFlash = _time;
            }

            _sky.SetFloat(Flash, _flash);
        }

        // До единицы листва желтеет, до двойки сохнет
        private float GetAutumn() {
            const float turningDays = 2.5f, start = 0.35f;
            float days = _weather.DayOfSeason - 1 + _weather.Hour / GameCalendar.HoursInDay;
            return _weather.Season.Value switch {
                Season.Autumn => Mathf.Clamp01(start + days / turningDays),
                Season.Winter => 1f + Mathf.Clamp01(days),
                Season.Spring => Mathf.Clamp(2f - days * 2f, 0f, 2f),
                _ => 0f
            };
        }

        private float GetFallingLeaves() => _weather.Season.Value == Season.Autumn && _weather.Weather.Value != WeatherType.QuietHour ? 0.25f + 0.5f * _weather.Wind : 0f;

        // Туман войны закрывает и погоду
        private static int FindFogOrder() {
            int order = short.MaxValue;
            foreach (TilemapTypeData data in Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                if (data.Type is TilemapType.FogOfWarBlack or TilemapType.FogOfWarGrey) {
                    order = Mathf.Min(order, data.GetComponentInChildren<Renderer>(true).sortingOrder);
                }
            }

            return order;
        }

        private void CreateLayer(string name, RectInt area, Material material, int order) {
            Vector2 min = area.min - Vector2.one / 2f, max = min + area.size;
            Mesh mesh = new() {
                name = name, vertices = new Vector3[] { min, new(min.x, max.y), max, new(max.x, min.y) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            GameObject layer = new(name);
            layer.transform.SetParent(_root.transform, false);
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
        }
    }
}
