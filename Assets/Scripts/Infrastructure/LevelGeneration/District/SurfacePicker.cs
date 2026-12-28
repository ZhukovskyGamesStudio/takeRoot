using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Чем покрыть площадку: соседние разные, красных не больше трети, старый асфальт один на клетку
    public class SurfacePicker {
        // Клетка целиком: повтор только когда виды кончились
        private const float Near = 420f;

        // Песок и круги самые яркие, они реже
        private static readonly SurfaceKind[] Playground = {
            SurfaceKind.GreenRubber, SurfaceKind.GreenRubber, SurfaceKind.RubberTiles, SurfaceKind.RubberTiles, SurfaceKind.RedRubber, SurfaceKind.RedRubber, SurfaceKind.SandRubber, SurfaceKind.GreenWithIslands, SurfaceKind.BlueWithIslands
        };

        // Под одной горкой или турником кругам нет места
        private static readonly SurfaceKind[] Small = { SurfaceKind.GreenRubber, SurfaceKind.RubberTiles, SurfaceKind.RedRubber, SurfaceKind.SandRubber };
        private static readonly SurfaceKind[] Trainers = { SurfaceKind.RubberTiles, SurfaceKind.GreenRubber };

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public SurfacePicker(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        public SurfaceKind AddPlayground(RectInt area) => Add(area, Playground);
        public SurfaceKind AddSmall(RectInt area) => Add(area, Small);
        public SurfaceKind AddTrainers(RectInt area) => Add(area, Trainers);

        public bool IsRedAllowed() => 3 * (_plan.Surfaces.Count(s => GetKind(s) == SurfaceKind.RedRubber) + 1) <= _plan.Surfaces.Count + 1;

        private SurfaceKind GetKind(RectInt area) => _plan.SurfaceKinds.GetValueOrDefault(area);

        private SurfaceKind Add(RectInt area, SurfaceKind[] kinds) {
            List<SurfaceKind> around = _plan.Surfaces.Where(s => (s.center - area.center).magnitude < Near).OrderBy(s => (s.center - area.center).sqrMagnitude).Select(GetKind).ToList();
            List<SurfaceKind> suitable = kinds.Where(k => k != SurfaceKind.RedRubber || IsRedAllowed()).ToList();
            // Если вокруг уже есть все виды, хотя бы самая близкая площадка другая
            List<SurfaceKind> fresh = suitable.Where(k => !around.Contains(k)).ToList();
            List<SurfaceKind> other = suitable.Where(k => around.Count == 0 || k != around[0]).ToList();
            SurfaceKind kind = _random.Pick(fresh.Count > 0 ? fresh : other.Count > 0 ? other : suitable);
            _plan.Surfaces.Add(area);
            _plan.SurfaceKinds[area] = kind;
            return kind;
        }
    }
}
