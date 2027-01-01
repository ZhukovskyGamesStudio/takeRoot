using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Отмостка: полоса бетона, асфальта или плитки вокруг дома у самого цоколя
    public class ApronPlan {
        // Вещи и растения отступают от стены на столько клеток, какой бы ширины ни была отмостка
        public const int Depth = 2;

        // До тротуара или бордюра, который идёт вдоль стены не дальше этого, замощено целиком
        public const float Reach = Depth + 1.75f;

        // Прямоугольники дома с пристройками, в клетках района
        public List<RectInt> Blocks;

        // Дальше полосы нет: у частного дома там межа
        public RectInt Limit;
        public float Width;
        public SurfaceKind Kind;
        public int Seed;

        // Напротив каких клеток стены сразу за полосой тротуар. Стены у каждого прямоугольника по порядку: запад, восток, юг, север. null — нигде. Считается перед покраской
        public bool[][] Joined;

        // Длина одной плиты между швами. Делится на стену без остатка
        public float Slab;

        public RectInt Outer {
            get {
                RectInt outer = new() { min = Blocks.Select(b => b.min).Aggregate(Vector2Int.Min) - Vector2Int.one * Depth, max = Blocks.Select(b => b.max).Aggregate(Vector2Int.Max) + Vector2Int.one * Depth };
                outer.ClampToBounds(Limit);
                return outer;
            }
        }

        // Все клетки, которых касается полоса
        public IEnumerable<Vector2Int> GetCells() => Outer.GetCells().Where(c => !Blocks.Any(b => b.Contains(c)) && Blocks.Any(b => new RectInt(b.position - Vector2Int.one * Depth, b.size + Vector2Int.one * (2 * Depth)).Contains(c)));

        // Есть ли в клетке и ладонью дальше хоть кусок полосы. Остальные клетки красятся как обычно, так гораздо быстрее
        public bool IsNear(Vector2Int cell) {
            const float half = 0.75f;
            float reach = half + (Joined != null && Joined.Any(w => w != null) ? Reach : Width);
            return Blocks.Any(b => Mathf.Max(Mathf.Max(b.xMin - 0.5f - cell.x, cell.x - b.xMax + 0.5f), Mathf.Max(b.yMin - 0.5f - cell.y, cell.y - b.yMax + 0.5f)) < reach);
        }

        public override string ToString() => $"{Kind} {Outer} {Width} {Slab} {Seed}";
    }
}
