using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Что стоит и лежит на плоской крыше: вентшахты, трубы, воронки, будки, антенны и заплаты. У соседних домов набор разный
    public class FlatRoofFurnisher {
        // Парапет и место у него, в клетках
        private const int Edge = 3;

        private static readonly Color InShade = new(0.82f, 0.82f, 0.84f);

        private readonly LevelGenerationConfig _config;
        private readonly List<RectInt> _taken = new();
        private Random _random;
        private Roof _roof;
        private Color _patchTint;

        public FlatRoofFurnisher(LevelGenerationConfig config) {
            _config = config;
        }

        public void Furnish(Roof roof, PlacedHouse house, Texture2D sheet) {
            Start(roof, sheet);
            HousePlan plan = house.Plan;
            RectInt cells = roof.Cells;
            // В старых домах вместо шахт кирпичные трубы, а вода с крыши идёт по трубам снаружи
            bool isOldBrick = !plan.IsTall && _random.Chance(0.4f);
            List<RectInt> stairwells = plan.Rooms.Where(r => r.Type == RoomType.Stairwell).Select(r => r.Bounds).ToList();
            int hatch = _random.Next(100) % Mathf.Max(1, stairwells.Count);
            if (plan.IsTall) {
                foreach (RectInt shaft in plan.Rooms.Where(r => r.Type == RoomType.LiftShaft).Select(r => r.Bounds)) {
                    Add(_config.MachineRoom, ToRoof(shaft) + Vector2Int.left * 3, new Vector2Int(-1, -1), new Vector2Int(9, 11));
                }
            }

            PlaceOverRisers(RoofRiser.Find(house, roof), isOldBrick);
            for (int i = 0; i < stairwells.Count; i++) {
                Vector2Int stairs = ToRoof(stairwells[i]), middle = plan.IsEndOn ? new Vector2Int(cells.xMin + cells.width / 2, stairs.y) : new Vector2Int(stairs.x, cells.yMin + cells.height / 2);
                if (i == hatch && !plan.Rooms.Any(r => r.Type == RoomType.LiftShaft)) {
                    AddNear(_config.RoofHatch, stairs, new Vector2Int(-2, 0), new Vector2Int(4, 4));
                }

                // Крыша уклоном к середине, воронка над лестницей: водосток внутри дома идёт по ней
                if (!isOldBrick) {
                    AddDrain(middle + Vector2Int.right * _random.Range(-1, 1));
                }

                Vector2Int antenna = plan.IsEndOn ? new Vector2Int(_random.Range(cells.xMin + Edge + 2, cells.xMax - Edge - 3), stairs.y + _random.Range(-18, 18)) : new Vector2Int(stairs.x + _random.Range(-18, 18), _random.Range(cells.yMin + Edge + 2, cells.yMax - Edge - 4));
                TryAdd(_config.Antenna, antenna, new Vector2Int(-1, 0), new Vector2Int(3, 3));
            }

            AddPatches(cells.width * cells.height / _random.Range(300, 520));
            AddStains();

            Vector2Int ToRoof(RectInt room) => RoofRiser.Lift(Vector2Int.FloorToInt(room.center) + house.Position, roof);
        }

        public void FurnishPublic(Roof roof, PlacedHouse house, Texture2D sheet) {
            Start(roof, sheet);
            PlaceOverRisers(RoofRiser.Find(house, roof), false);
            AddPatches(roof.Cells.width * roof.Cells.height / 450);
            AddStains();
        }

        // Невысокая постройка под рубероидом: только заплаты
        public void FurnishFelt(Roof roof, Texture2D sheet) {
            const int cellsPerPatch = 170, mostPatches = 3;
            Start(roof, sheet);
            int most = Mathf.Min(mostPatches, roof.Cells.width * roof.Cells.height / cellsPerPatch);
            AddPatches(_random.Range(0, most));
        }

        // Шахта у кухонного стояка, труба над остальными. Стояк у самой стены, а шахте нужно место внутри парапета
        private void PlaceOverRisers(List<RoofRiser> risers, bool isOldBrick) {
            const int nearFar = 5;
            RectInt cells = _roof.Cells;
            foreach (RoofRiser riser in risers.OrderByDescending(r => r.IsKitchen)) {
                int side = riser.IsKitchen ? Edge + 1 : Edge - 1;
                Vector2Int place = new(Mathf.Clamp(riser.Position.x, cells.xMin + side, cells.xMax - 1 - side), Mathf.Clamp(riser.Position.y, cells.yMin + Edge - 1, cells.yMax - nearFar));
                if (!riser.IsKitchen) {
                    TryAdd(_config.RoofPipe, place, new Vector2Int(-1, 0), new Vector2Int(2, 2));
                } else if (isOldBrick) {
                    TryAdd(_config.Chimney, place, new Vector2Int(-1, 0), new Vector2Int(3, 3));
                } else {
                    TryAdd(_config.RoofVent, place, new Vector2Int(-2, 0), new Vector2Int(5, 4));
                }
            }
        }

        // Блоки холодильных прилавков стоят рядом у дальнего края: с улицы их почти не видно
        public void FurnishMarket(Roof roof, Texture2D sheet) {
            const int step = 5;
            Start(roof, sheet);
            // Вывеска стоит на краю, под ней ничего не кладём
            _taken.AddRange(roof.DetailCells);
            RectInt cells = roof.Cells;
            int left = cells.xMin + _random.Range(6, 10), y = cells.yMax - _random.Range(9, 11), count = _random.Range(2, 3);
            for (int i = 0; i < count; i++) {
                Add(_config.RoofUnit, new Vector2Int(left + i * step, y), new Vector2Int(-2, 0), new Vector2Int(4, 5));
            }

            Add(_config.RoofUnit, new Vector2Int(cells.xMax - _random.Range(9, 14), cells.yMin + cells.height / 2), new Vector2Int(-2, 0), new Vector2Int(4, 5));
            Add(_config.RoofPipe, new Vector2Int(cells.xMin + cells.width / 2 + _random.Range(-4, 4), y - _random.Range(1, 6)), Vector2Int.left, new Vector2Int(2, 3));
            // Ближняя к улице половина: воронки, люк из подсобки, вытяжка над ней
            int low = cells.yMin + cells.height / 4, quarter = cells.width / 4;
            AddDrain(new Vector2Int(cells.xMin + quarter + _random.Range(-3, 3), low + _random.Range(0, 3)));
            AddDrain(new Vector2Int(cells.xMax - quarter + _random.Range(-3, 3), low + _random.Range(0, 3)));
            AddNear(_config.RoofHatch, new Vector2Int(cells.xMin + _random.Range(7, 12), low + _random.Range(4, 7)), new Vector2Int(-2, 0), new Vector2Int(4, 4));
            TryAdd(_config.RoofPipe, new Vector2Int(cells.xMin + cells.width / 2 + _random.Range(3, 8), low + _random.Range(1, 5)), Vector2Int.left, new Vector2Int(2, 3));
            AddPatches(cells.width * cells.height / 450);
            AddStains();
        }

        private void Start(Roof roof, Texture2D sheet = null) {
            _roof = roof;
            _patchTint = sheet == null ? Color.white : GetPatchTint(sheet);
            _random = new Random(roof.Cells.x * 397 ^ roof.Cells.y);
            _taken.Clear();
        }

        // Каждый рисунок заплаты на крыше один, и в ряд они не лежат: повтор виден сразу
        // Заплата из того же рубероида, что и крыша, только темнее: рисунок сделан под светлую крышу супермаркета
        private static Color GetPatchTint(Texture2D sheet) {
            const int side = 64;
            const float drawnFor = 138f / 255f;
            Color[] middle = sheet.GetPixels((sheet.width - side) / 2, (sheet.height - side) / 2, side, side);
            Color tone = new(middle.Average(c => c.r), middle.Average(c => c.g), middle.Average(c => c.b));
            return new Color(Mathf.Min(1f, tone.r / drawnFor), Mathf.Min(1f, tone.g / drawnFor), Mathf.Min(1f, tone.b / drawnFor));
        }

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

                _roof.AddPart(patch, place + patch.rect.size / pixelsPerCell / 2f, 1, _patchTint, int.MaxValue - 1);
                _taken.Add(new RectInt(place, size));
                left.Remove(patch);
                rows.Add(place.y);
                count--;
            }
        }

        // Железная крыша ржавеет пятнами вдоль фальцев. Держимся подальше от рёбер: пятно лежит на одном скате
        public void AddRust(Roof roof, List<Sprite> rust) {
            const int cellsPerSpot = 70, away = 3;
            if (rust == null || rust.Count == 0) {
                return;
            }

            Start(roof);
            RectInt cells = roof.Cells;
            _taken.AddRange(roof.DetailCells);
            for (int i = cells.width * cells.height / cellsPerSpot; i > 0; i--) {
                // Расстояния от краёв крыши: чей скат ближе, на том и пятно
                Vector2Int place = new(_random.Range(cells.xMin + away, cells.xMax - away), _random.Range(cells.yMin + away, cells.yMax - away));
                float left = place.x - cells.xMin, right = cells.xMax - 1 - place.x, front = (place.y - cells.yMin) * 2f / 3f, back = (cells.yMax - 1 - place.y) * 2f;
                float aside = Mathf.Min(left, right);
                bool isAside = aside < Mathf.Min(front, back) - away, isFront = front < Mathf.Min(aside, back) - away;
                // На боковом скате фальцы косые и приходятся на одно место через клетку
                bool isOffSeam = isAside && (int)aside % 2 != 0;
                if (isOffSeam || !isAside && !isFront || !IsFree(new RectInt(place - Vector2Int.one * away, Vector2Int.one * (away * 2)))) {
                    continue;
                }

                Sprite spot = rust[_random.Next(rust.Count / 2) * 2 + (isAside ? 0 : 1)];
                bool isInShade = isAside && right < left;
                roof.AddPart(spot, (Vector2)place, 1, isInShade ? InShade : Color.white, int.MaxValue - 1, isInShade);
                _taken.Add(new RectInt(place - Vector2Int.one, Vector2Int.one * 2));
            }
        }

        // Вода стоит вокруг воронки дольше всего
        private void AddDrain(Vector2Int place) {
            const float behind = 0.3f;
            if (AddNear(_config.RoofDrain, place, new Vector2Int(-1, -1), new Vector2Int(3, 3)) is { } found) {
                _roof.AddShadow(_config.RoofStains[0], found + Vector2.up * behind);
            }
        }

        // Ковёр на большой крыше неровный: лужи, выгоревшее, сырость. Без них она похожа на ламинат
        private void AddStains() {
            const int attempts = 6, cellsPerStain = 130, betweenSame = 12;
            const float pixelsPerCell = 32f;
            RectInt cells = _roof.Cells;
            int count = cells.width * cells.height / cellsPerStain;
            List<(int number, Vector2Int place)> laid = new();
            for (int i = 0; i < count * attempts && count > 0; i++) {
                int number = _random.Next(_config.RoofStains.Count);
                Sprite stain = _config.RoofStains[number];
                Vector2Int size = Vector2Int.CeilToInt(stain.rect.size / pixelsPerCell);
                Vector2Int place = new(_random.Range(cells.xMin + 1, cells.xMax - 1 - size.x), _random.Range(cells.yMin + 1, cells.yMax - 2 - size.y));
                if (laid.Exists(s => s.number == number && (s.place - place).sqrMagnitude < betweenSame * betweenSame) || !IsFree(new RectInt(place, size))) {
                    continue;
                }

                _roof.AddShadow(stain, place + stain.rect.size / pixelsPerCell / 2f);
                _taken.Add(new RectInt(place, size));
                laid.Add((number, place));
                count--;
            }
        }

        private bool IsFree(RectInt area) => !_taken.Exists(t => t.Overlaps(area));

        private bool TryAdd(Sprite sprite, Vector2Int place, Vector2Int from, Vector2Int size) {
            if (!IsFree(new RectInt(place + from, size))) {
                return false;
            }

            Add(sprite, place, from, size);
            return true;
        }

        // Если место занято, сдвигается вбок, пока не встанет
        private Vector2Int? AddNear(Sprite sprite, Vector2Int place, Vector2Int from, Vector2Int size) {
            const int farthest = 8;
            for (int i = 0; i <= farthest * 2; i++) {
                int aside = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
                if (TryAdd(sprite, place + Vector2Int.right * aside, from, size)) {
                    return place + Vector2Int.right * aside;
                }
            }

            return null;
        }

        private void Add(Sprite sprite, Vector2Int place, Vector2Int from, Vector2Int size) {
            _roof.AddDetail(sprite, place);
            _taken.Add(new RectInt(place + from, size));
        }
    }
}
