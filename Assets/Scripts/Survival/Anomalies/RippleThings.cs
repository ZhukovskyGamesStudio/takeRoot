using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Что висит в зыби: сначала комья над своими лунками, потом травинки и листья между ними. Движение рисует AnomalyRipple.hlsl
    public class RippleThings {
        // Как THINGS в AnomalyRipple.hlsl
        private const int Capacity = 20, Tries = 200;
        private const float Pixel = 1f / 32f, SmallRadius = 2.4f, PerCell = 5f, Spread = 1.05f, GrassMargin = 0.4f;

        private static readonly int ThingsId = Shader.PropertyToID("_Things"), CountId = Shader.PropertyToID("_ThingCount"), ClodsId = Shader.PropertyToID("_ClodCount");

        // Полуразмеры: лунка, ком с травой и корнями, травинка или лист, тень под ними
        private static readonly Vector2 Hole = new(10f * Pixel, 5f * Pixel), Clod = new(11f * Pixel, 15f * Pixel), Blade = new(11f * Pixel, 9f * Pixel), Shadow = new(4f * Pixel, 2f * Pixel);

        // Место на земле, высота над ней и своё число для случайностей
        private readonly List<Vector4> _things = new();
        private readonly int _clods;

        public RippleThings(float radius) {
            _clods = radius < SmallRadius ? 3 : 4;
            AddClods(radius);
            int count = Mathf.Min(Capacity, Mathf.FloorToInt(radius * PerCell));
            for (int i = 0; i < Tries && _things.Count < count; i++) {
                Vector2 place = Random.insideUnitCircle * radius * Spread;
                Vector4 thing = new(place.x, place.y / Anomaly.Flatness, Random.Range(0.6f, 0.95f), Random.Range(1f, 90f));
                if (IsClear(thing)) {
                    _things.Add(thing);
                }
            }
        }

        // Каждый ком в своём столбце: над чужой лункой он казался бы лежащим рядом с ямой
        private void AddClods(float radius) {
            float side = Random.value > 0.5f ? 1f : -1f;
            for (int i = 0; i < _clods; i++) {
                float across = i / (_clods - 1f) * 1.5f - 0.75f;
                float depth = (i % 2 == 0 ? side : -side) * Random.Range(0.25f, 0.75f) * Mathf.Sqrt(1f - across * across) / Anomaly.Flatness;
                _things.Add(new Vector4(across * radius + Random.Range(-0.12f, 0.12f), depth * radius, Random.Range(0.68f, 0.95f), Random.Range(1f, 90f)));
            }
        }

        // Травинка у самой ямы читалась бы растущей из неё, а поверх кома — приклеенной к нему
        private bool IsClear(Vector4 thing) {
            const float toHole = 8f * Pixel, toClod = 4f * Pixel, between = 6f * Pixel;
            Vector2 ground = thing, air = GetAir(thing);
            for (int i = 0; i < _things.Count; i++) {
                Vector2 otherGround = _things[i], otherAir = GetAir(_things[i]);
                bool isClod = i < _clods;
                bool isTooClose = isClod
                    ? IsNear(air - otherGround, Blade + Hole, toHole) || IsNear(ground - otherGround, Shadow + Hole, toClod) || IsNear(air - otherAir, Blade + Clod, toClod)
                    : IsNear(air - otherAir, Blade + Blade, between - Blade.x);
                if (isTooClose) {
                    return false;
                }
            }

            return true;
        }

        private static Vector2 GetAir(Vector4 thing) => new(thing.x, thing.y + thing.z);

        private static bool IsNear(Vector2 away, Vector2 sizes, float gap) => Mathf.Abs(away.x) < sizes.x + gap && Mathf.Abs(away.y) < sizes.y + gap;

        // Где траве не место: сами лунки и всё, что над ними до верха кома. Кустик рисуется шире и выше своей клетки
        public IEnumerable<Vector2Int> GetBareCells(Vector2Int center) {
            return _things.Take(_clods).SelectMany(clod => {
                Vector2 place = center + (Vector2)clod;
                RectInt bare = new();
                bare.SetMinMax(Vector2Int.RoundToInt(place - Hole - new Vector2(GrassMargin, 1.6f)), Vector2Int.RoundToInt(place + new Vector2(Hole.x + GrassMargin, clod.z + Clod.y)) + Vector2Int.one);
                return bare.GetCells();
            }).Distinct();
        }

        public void Show(MaterialPropertyBlock block) {
            Vector4[] things = new Vector4[Capacity];
            _things.CopyTo(things);
            block.SetVectorArray(ThingsId, things);
            block.SetInteger(CountId, _things.Count);
            block.SetInteger(ClodsId, _clods);
        }
    }
}
