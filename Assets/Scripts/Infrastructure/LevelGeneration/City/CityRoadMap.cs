using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Какие дороги проходят рядом с точкой: перебирать для этого весь город слишком долго
    public class CityRoadMap {
        private const int CellSize = 64;

        // С запасом: точное расстояние считает CityCurve
        private const float Spare = 0.2f;
        private readonly int _width, _height;
        private readonly List<int>[] _cells;
        private readonly List<List<Vector2>> _roads = new();
        private readonly Dictionary<List<Vector2>, int> _numbers = new();
        private readonly List<int> _found = new();
        private readonly List<List<Vector2>> _near = new();

        public CityRoadMap(RectInt area) {
            _width = area.width / CellSize + 1;
            _height = area.height / CellSize + 1;
            _cells = new List<int>[_width * _height];
        }

        // Все улицы города, за ними все проезды
        public CityRoadMap(CityPlan plan) : this(plan.Area) {
            plan.Streets.ForEach(s => Add(s.Points));
            plan.Drives.ForEach(d => Add(d.Points));
        }

        public IReadOnlyList<List<Vector2>> Roads => _roads;
        public bool Contains(List<Vector2> road) => _numbers.ContainsKey(road);

        // Дорогу, которая стала длиннее, добавляют ещё раз
        public void Add(List<Vector2> road) {
            if (!_numbers.TryGetValue(road, out int number)) {
                _numbers[road] = number = _roads.Count;
                _roads.Add(road);
            }

            for (int i = 1; i < road.Count; i++) {
                RectInt cells = GetCells(Vector2.Min(road[i - 1], road[i]), Vector2.Max(road[i - 1], road[i]));
                for (int y = cells.yMin; y < cells.yMax; y++) {
                    for (int x = cells.xMin; x < cells.xMax; x++) {
                        List<int> cell = _cells[y * _width + x] ??= new List<int>();
                        if (cell.Count == 0 || cell[^1] != number) {
                            cell.Add(number);
                        }
                    }
                }
            }
        }

        public void Remove(List<Vector2> road) {
            if (_numbers.Remove(road, out int number)) {
                foreach (List<int> cell in _cells) {
                    cell?.RemoveAll(n => n == number);
                }
            }
        }

        // Выезды почти вплотную друг к другу и выезд у самого перекрёстка. Ровно напротив другой дороги можно
        public bool IsNearJunction(Vector2 exit) {
            const float distance = 20f, joint = 2f;
            Find(exit, distance, null, _near);
            foreach (List<Vector2> road in _near) {
                if (Vector2.Distance(road[0], exit) is > joint and < distance || Vector2.Distance(road[^1], exit) is > joint and < distance) {
                    return true;
                }
            }

            // Сквозной перекрёсток: у улиц там нет концов
            foreach (List<Vector2> road in _near.Where(l => CityCurve.IsNear(l, exit, joint))) {
                float along = CityCurve.GetNearest(road, exit).along;
                for (float step = joint; step < distance; step++) {
                    if (IsCrossed(road, exit, CityCurve.GetPoint(road, along - step).point) || IsCrossed(road, exit, CityCurve.GetPoint(road, along + step).point)) {
                        return true;
                    }
                }
            }

            return false;

            bool IsCrossed(List<Vector2> road, Vector2 from, Vector2 point) => Vector2.Distance(point, from) > joint && _near.Any(l => l != road && CityCurve.IsNear(l, point, 1f) && !CityCurve.IsNear(l, from, joint));
        }

        public bool IsNear(Vector2 point, float reach, List<Vector2> except = null) {
            RectInt cells = GetCells(point, reach);
            for (int y = cells.yMin; y < cells.yMax; y++) {
                for (int x = cells.xMin; x < cells.xMax; x++) {
                    if (_cells[y * _width + x] is not { } cell) {
                        continue;
                    }

                    foreach (int number in cell) {
                        if (_roads[number] != except && CityCurve.IsNear(_roads[number], point, reach)) {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // В том порядке, в каком дороги добавляли
        public void Find(Vector2 point, float reach, List<Vector2> except, List<List<Vector2>> result) {
            result.Clear();
            _found.Clear();
            RectInt cells = GetCells(point, reach);
            for (int y = cells.yMin; y < cells.yMax; y++) {
                for (int x = cells.xMin; x < cells.xMax; x++) {
                    if (_cells[y * _width + x] is not { } cell) {
                        continue;
                    }

                    foreach (int number in cell) {
                        if (_roads[number] != except && !_found.Contains(number) && CityCurve.IsNear(_roads[number], point, reach)) {
                            _found.Add(number);
                        }
                    }
                }
            }

            _found.Sort();
            foreach (int number in _found) {
                result.Add(_roads[number]);
            }
        }

        private RectInt GetCells(Vector2 point, float reach) => GetCells(point - Vector2.one * (reach + Spare), point + Vector2.one * (reach + Spare));

        // Дороги за краем города лежат в крайних клетках
        private RectInt GetCells(Vector2 from, Vector2 to) {
            Vector2Int min = GetCell(from), max = GetCell(to);
            return new RectInt(min, max - min + Vector2Int.one);
        }

        private Vector2Int GetCell(Vector2 point) => new(Mathf.Clamp((int)point.x / CellSize, 0, _width - 1), Mathf.Clamp((int)point.y / CellSize, 0, _height - 1));
    }
}
