using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Что стоит и лежит на плоской крыше: вентшахты, трубы, будки, антенны и заплаты. У соседних домов набор разный
    public class FlatRoofFurnisher {
        // Парапет и место у него, в клетках
        private const int Edge = 3;

        private readonly LevelGenerationConfig _config;
        private readonly List<RectInt> _taken = new();
        private Random _random;
        private Roof _roof;

        public FlatRoofFurnisher(LevelGenerationConfig config) {
            _config = config;
        }

        public void Furnish(Roof roof, PlacedHouse house) {
            Start(roof);
            bool isEndOn = house.Plan.IsEndOn;
            RectInt cells = roof.Cells;
            // Шахты стоят над кухнями: по две на секцию, на всех секциях дома одинаково
            bool isOldBrick = !house.Plan.IsTall && _random.Chance(0.4f);
            int aside = _random.Range(10, 13), shift = _random.Range(-3, 3), hatch = _random.Next(100);
            int start = isEndOn ? cells.yMin : house.Area.xMin, end = isEndOn ? cells.yMax : house.Area.xMax, across = isEndOn ? cells.xMin + cells.width / 2 : cells.yMin + cells.height / 2;
            int sections = (end - start) / ApartmentSection.Length;
            for (int i = 0; i < sections; i++) {
                int along = start + i * ApartmentSection.Length + ApartmentSection.Length / 2;
                if (house.Plan.IsTall) {
                    // Над шахтой, она правее середины секции
                    Add(_config.MachineRoom, new Vector2Int(isEndOn ? along - 3 : along - 1, across - 2), new Vector2Int(-1, -1), new Vector2Int(9, 11));
                } else if (i == hatch % sections) {
                    Add(_config.RoofHatch, At(along, across + 3), new Vector2Int(-2, 0), new Vector2Int(4, 4));
                }

                foreach (int side in new[] { -1, 1 }) {
                    Vector2Int place = At(along + side * aside, across + side * shift);
                    if (isOldBrick) {
                        Add(_config.Chimney, place, new Vector2Int(-1, 0), new Vector2Int(3, 3));
                    } else {
                        Add(_config.RoofVent, place, new Vector2Int(-3, 0), new Vector2Int(6, 4));
                    }

                    TryAdd(_config.RoofPipe, along + side * _random.Range(5, 20), new Vector2Int(-1, 0), new Vector2Int(2, 3));
                }

                TryAdd(_config.Antenna, along + _random.Range(-18, 18), new Vector2Int(-1, 0), new Vector2Int(3, 3));
            }

            AddPatches(cells.width * cells.height / _random.Range(300, 520));

            Vector2Int At(int along, int other) => isEndOn ? new Vector2Int(other, along) : new Vector2Int(along, other);

            void TryAdd(Sprite sprite, int along, Vector2Int from, Vector2Int size) {
                int half = (isEndOn ? cells.width : cells.height) / 2 - Edge - 2;
                Vector2Int place = At(along, across + _random.Range(-half, half - 1));
                if (IsFree(new RectInt(place + from, size))) {
                    Add(sprite, place, from, size);
                }
            }
        }

        public void FurnishPublic(Roof roof) {
            const int step = 28;
            Start(roof);
            RectInt cells = roof.Cells;
            for (int x = cells.xMin + step / 2; x < cells.xMax - 5; x += step) {
                Add(_config.RoofVent, new Vector2Int(x + _random.Range(-3, 3), (cells.yMin + cells.yMax) / 2 + _random.Range(-3, 3)), new Vector2Int(-3, 0), new Vector2Int(6, 4));
                Vector2Int pipe = new(Mathf.Min(x + _random.Range(6, 16), cells.xMax - Edge - 2), cells.yMin + _random.Range(Edge + 2, cells.height - Edge - 4));
                if (IsFree(new RectInt(pipe - Vector2Int.right, new Vector2Int(2, 3)))) {
                    Add(_config.RoofPipe, pipe, Vector2Int.left, new Vector2Int(2, 3));
                }
            }

            AddPatches(cells.width * cells.height / 450);
        }

        // Блоки холодильных прилавков стоят рядом у дальнего края: с улицы их почти не видно
        public void FurnishMarket(Roof roof) {
            const int step = 5;
            Start(roof);
            RectInt cells = roof.Cells;
            int left = cells.xMin + _random.Range(6, 10), y = cells.yMax - _random.Range(9, 11), count = _random.Range(2, 3);
            for (int i = 0; i < count; i++) {
                Add(_config.RoofUnit, new Vector2Int(left + i * step, y), new Vector2Int(-2, 0), new Vector2Int(4, 5));
            }

            Add(_config.RoofUnit, new Vector2Int(cells.xMax - _random.Range(9, 14), cells.yMin + cells.height / 2), new Vector2Int(-2, 0), new Vector2Int(4, 5));
            Add(_config.RoofPipe, new Vector2Int(cells.xMin + cells.width / 2 + _random.Range(-4, 4), y - _random.Range(1, 6)), Vector2Int.left, new Vector2Int(2, 3));
        }

        private void Start(Roof roof) {
            _roof = roof;
            _random = new Random(roof.Cells.x * 397 ^ roof.Cells.y);
            _taken.Clear();
        }

        // Каждый рисунок заплаты на крыше один, и в ряд они не лежат: повтор виден сразу
        private void AddPatches(int count) {
            const int attempts = 8, gap = 4, rowGap = 3;
            const float pixelsPerCell = 32f;
            RectInt cells = _roof.Cells;
            List<Sprite> left = new(_config.RoofPatches);
            List<int> rows = new();
            for (int i = 0; i < count * attempts && count > 0 && left.Count > 0; i++) {
                Sprite patch = _random.Pick(left);
                Vector2Int size = Vector2Int.CeilToInt(patch.rect.size / pixelsPerCell);
                Vector2Int place = new(_random.Range(cells.xMin + Edge, cells.xMax - Edge - size.x), _random.Range(cells.yMin + Edge, cells.yMax - Edge - size.y));
                if (rows.Exists(r => Mathf.Abs(r - place.y) < rowGap) || !IsFree(new RectInt(place - Vector2Int.one * gap, size + Vector2Int.one * (gap * 2)))) {
                    continue;
                }

                _roof.AddShadow(patch, place + patch.rect.size / pixelsPerCell / 2f);
                _taken.Add(new RectInt(place, size));
                left.Remove(patch);
                rows.Add(place.y);
                count--;
            }
        }

        private bool IsFree(RectInt area) => !_taken.Exists(t => t.Overlaps(area));

        private void Add(Sprite sprite, Vector2Int place, Vector2Int from, Vector2Int size) {
            _roof.AddDetail(sprite, place);
            _taken.Add(new RectInt(place + from, size));
        }
    }
}
