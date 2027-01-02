using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Деревья клетки города. Взрослые выше пятиэтажки по грудь и стоят рощами, кроны внахлёст: за домами, у глухих сторон, вдоль улиц и на пустырях.
    // Нигде не закрывают подъезды, окна, проезды и площадки
    public class TreePlanner {
        // Рисунки большого дерева идут подряд: невысокие липы, яблони, старые деревья, сосны, раскидистые кусты. Берёз столько же
        public const int BigTreeViews = 3;

        // Яблони и сирень: самые низкие, влезают туда, где высокому дереву нельзя
        public const int FirstSmall = BigTreeViews, FirstShrub = 12, ShrubViews = 3;

        // Шаровидная липа из числа невысоких в города не ставится: рядом с лесными деревьями она как подстриженная
        private const int LimeViews = 2, FirstLime = 1;
        private const int BirchViews = 3, OldTrees = 6, Pines = 9, Shrubs = FirstShrub;

        private const int CrownOverRoof = 3;

        // Лавочки и дорожки у подъездов деревья не закрывают
        private const int EntrancesDepth = 9, UtilityFront = 5;

        // Клеток между стволами в роще, в ряду вдоль улицы, на участке и на поляне
        private const float GroveStep = 7f, RowStep = 12f, PlotStep = 13f, OpenStep = 14f, TownStep = 15f, LonelyStep = 24f;

        // На столько клеток плана рассчитано число попыток посадить дерево
        private const int TypicalArea = 300 * 300;
        private float _scale;
        private readonly Random _random;
        private readonly DistrictPlan _plan;
        private readonly List<FurniturePlan> _trees = new();

        // Что нельзя закрыть кроной, где не место стволу и середины троп
        private CellCounter _open, _asphalt, _rooted, _trails, _paved;

        // Где город уже кончился. Там растёт настоящий лес, а между домами только ряды вдоль дорог и отдельные деревья
        private readonly System.Func<Vector2Int, bool> _isWild;

        public TreePlanner(Random random, DistrictPlan plan, System.Func<Vector2Int, bool> isWild) {
            _isWild = isWild;
            _random = random;
            _plan = plan;
            _trees.AddRange(plan.Objects.Where(o => o.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree));
        }

        // Ряды вдоль бордюра: они принадлежат улице
        public void PlanStreet() {
            CountCells();
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks)) {
                AddRow(road, road.Reach + 2f, RowStep, 0.95f);
            }
        }

        public void PlanAll() {
            CountCells();
            _scale = _plan.Area.width * _plan.Area.height / (float)TypicalArea;

            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsApartments || h.Plan.IsPublic)) {
                AddBehindHouse(house);
            }

            foreach (RoadLine road in _plan.Roads.Where(r => !r.HasSidewalks && !r.IsYard && !r.IsTrack && CityCurve.GetLength(r.Points) > 30f)) {
                AddRow(road, road.Reach + 3f, 10f, 0.9f);
            }

            foreach (RectInt garden in _plan.Gardens) {
                AddGardenTrees(garden);
            }

            AddGroves();
            AddShrubs();
            AddPlotTrees();
        }

        private void CountCells() {
            const int toRoad = 3, toFence = 3, toGround = 3, toTrash = 12, toLamp = 10, inLine = 3, poleHeight = 18, trunk = 5;
            RectInt area = _plan.Area;
            _open = new CellCounter(area);
            _asphalt = new CellCounter(area);
            _rooted = new CellCounter(area);
            _trails = new CellCounter(area);
            _paved = new CellCounter(area);
            foreach (Vector2Int cell in _plan.RoadCells) {
                _asphalt.Add(cell);
                _rooted.Add(new RectInt(cell.x - toRoad + 1, cell.y - 1, 2 * toRoad - 1, toRoad + 1));
            }

            foreach (RectInt ground in _plan.Playgrounds.Concat(_plan.Grounds).Concat(_plan.Lots).Concat(_plan.Pavilions.Select(p => p.Drawn))) {
                _open.Add(ground);
                _rooted.Add(new RectInt(ground.xMin - toGround - 1, ground.yMin - toGround, ground.width + 2 * toGround + 1, ground.height + 2 * toGround));
            }

            foreach (PlacedHouse house in _plan.Houses) {
                _open.Add(GetFacade(house));
                _open.Add(GetRoof(house));
                foreach (RectInt porch in GetPorches(house)) {
                    _open.Add(porch);
                }

                // И перед крыльцом частного дома: крона не ложится на ступени
                const int porchDepth = 6, porchSide = 2;
                foreach (RectInt door in house.Plan.Passages.Where(p => house.Plan.IsPrivate && !house.IsStreetOnNorth && p.IsEntrance).Select(p => p.Area)) {
                    _open.Add(new RectInt(house.Position.x + door.xMin - porchSide, house.Position.y + door.yMin - porchDepth, door.width + 2 * porchSide, porchDepth));
                }

                // Край крыши не режет ни корни, ни вытоптанный круг
                int side = house.Plan.IsApartments ? 2 * toFence : toFence;
                _rooted.Add(new RectInt(house.Drawn.xMin - side, house.Drawn.yMin, house.Drawn.width + 2 * side, house.Drawn.height));
            }

            foreach (FurniturePlan item in _plan.Objects) {
                bool isTrash = item.Type == FurnitureType.TrashSite;
                _open.Add(isTrash ? item.Drawn : item.Footprint);
                if (isTrash) {
                    // К бакам подходят и подъезжают спереди
                    _rooted.Add(new RectInt(item.Footprint.xMin - 2, item.Footprint.yMin - toTrash, item.Footprint.width + 4, toTrash));
                }

                if (item.Type is FurnitureType.Lamppost or FurnitureType.TallLamp) {
                    // Ствол и столб друг за другом срослись бы в один предмет
                    _rooted.Add(new RectInt(item.Position.x - inLine - 1, item.Position.y - toLamp, 2 * inLine + 2 + (item.Type == FurnitureType.TallLamp ? inLine : 0), toLamp + (item.Type == FurnitureType.TallLamp ? poleHeight : toLamp) + 1));
                }

                if (item.Type == FurnitureType.Clothesline) {
                    _open.Add(item.Drawn);
                    _rooted.Add(new RectInt(item.Drawn.xMin - 2, item.Drawn.yMin, item.Drawn.width + 4, item.Drawn.height + 2));
                }

                // Стволом не жмутся к изгороди, лавке и сушилке
                _rooted.Add(new RectInt(item.Footprint.xMin - 2, item.Footprint.yMin - 2, item.Footprint.width + 4, item.Footprint.height + 4));
            }

            // Калитку должно быть видно: ни кроны, ни голого ствола перед ней
            const int bare = 11;
            foreach (RectInt view in _plan.Gates.Select(g => g.View).Concat(_plan.Gaps.Select(g => new RectInt(g.xMin - 1, g.y, g.width + 2, 3)))) {
                _open.Add(view);
                _rooted.Add(new RectInt(view.xMin - 1, view.yMin - bare, view.width + 1, bare));
            }

            foreach (FencePlan fence in _plan.Fences) {
                _rooted.Add(new RectInt(fence.Area.xMin - 1, fence.Area.yMin - toFence, fence.Area.width + 2, fence.Area.height + 2 * toFence));
            }

            foreach (TrailLine trail in _plan.Trails) {
                float length = CityCurve.GetLength(trail.Points);
                foreach (Vector2Int cell in Enumerable.Range(0, Mathf.CeilToInt(length)).Select(i => Vector2Int.RoundToInt(CityCurve.GetPoint(trail.Points, i).point)).Distinct()) {
                    (trail.IsPaved ? _paved : _trails).Add(cell);
                    // Ствол чуть ниже мощёной дорожки перечеркнул бы её
                    int below = trail.IsPaved ? trunk : 1;
                    _rooted.Add(new RectInt(cell.x - 2, cell.y - below, 5, below + 3));
                }
            }

            _open.Sum();
            _asphalt.Sum();
            _rooted.Sum();
            _trails.Sum();
            _paved.Sum();
        }

        // Аллея: белёные липы вразбежку, где-то одно выпало. С нижней стороны улицы дерево отступает на высоту кроны, чтобы не закрыть тротуар
        private void AddRow(RoadLine road, float aside, float step, float chance) {
            const int pushes = 7;
            const float push = 3f;
            float length = CityCurve.GetLength(road.Points);
            foreach (int side in new[] { -1, 1 }) {
                int main = road.HasSidewalks || _random.Chance(0.5f) ? OldTrees : Pines;
                for (float along = _random.Range(2f, step); along < length; along += step * _random.Range(0.7f, 1.6f)) {
                    if (!_random.Chance(chance)) {
                        along += step * 0.7f;
                        continue;
                    }

                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                    Vector2 away = Vector2.Perpendicular(direction) * side;
                    if (TryAddOnLawn(road, point, away)) {
                        continue;
                    }

                    float shift = _random.Range(0f, 5f);
                    for (int i = 0; i <= pushes; i++) {
                        Vector2Int cell = Vector2Int.RoundToInt(point + away * (aside + shift + i * push) + new Vector2(_random.Range(-1f, 1f), _random.Range(-1f, 1f)));
                        if (TryAddFirst(cell, GroveStep + 1f, main, i > 1)) {
                            break;
                        }
                    }
                }
            }
        }

        // Между бордюром и тротуаром растут берёзы, и только вдоль улицы, идущей вглубь: широкая крона или дерево перед дорогой скрыли бы идущих
        private bool TryAddOnLawn(RoadLine road, Vector2 point, Vector2 away) {
            if (road.Lawn > 0f && Mathf.Abs(away.y) > Mathf.Abs(away.x)) {
                return TryAddAcross(road, point, away);
            }

            const int trunkHeight = 3;
            const float minLawn = 4f, maxSlope = 0.35f, toCrossing = 9f;
            Vector2Int cell = Vector2Int.RoundToInt(point + away * (road.Width / 2f + road.Lawn / 2f));
            RectInt trunk = new(cell, Vector2Int.one);
            int view = ChooseView(FurnitureType.Birch, 0, cell);
            RectInt crown = GetCrown(FurnitureType.Birch, view, cell), area = _plan.Area;
            bool isInside = crown.xMin >= area.xMin && crown.xMax <= area.xMax && crown.yMin > area.yMin && crown.yMax < area.yMax;
            if (!_plan.Owns(cell + Vector2Int.right) || road.Lawn < minLawn || Mathf.Abs(away.y) > maxSlope || !isInside || _paved.Has(new RectInt(crown.xMin, cell.y + trunkHeight, crown.width, crown.height - trunkHeight)) || IsCrowded(cell, GroveStep) || IsAtCrossing(road, cell, toCrossing) ||
                _plan.Trails.Any(t => CityCurve.GetNearest(t.Points, cell).distance < t.HalfWidth + 2f) || _plan.Objects.Any(o => o.Footprint.Overlaps(trunk) || o.Type != FurnitureType.Bush && o.Drawn.Overlaps(crown)) || _plan.Pavilions.Any(p => p.Drawn.Overlaps(crown)) || _plan.Gates.Any(g => g.View.Overlaps(crown))) {
                return false;
            }

            Plant(FurnitureType.Birch, view, cell);
            return true;
        }

        // У улицы поперёк экрана под дорогой растут невысокие деревья, крона заходит над асфальтом, а над дорогой низкая сирень: тротуар за ней видно
        private bool TryAddAcross(RoadLine road, Vector2 point, Vector2 away) {
            const float minLawn = 4f, toCrossing = 9f, toKerb = 1.5f;
            const int overRoad = 5;
            if (road.Lawn < minLawn) {
                return false;
            }

            bool isBelow = away.y < 0f;
            Vector2Int cell = Vector2Int.RoundToInt(point + away * (road.Width / 2f + (isBelow ? road.Lawn - toKerb : toKerb)));
            int view = ChooseView(FurnitureType.RegularTree, isBelow ? BigTreeViews : Shrubs, cell);
            RectInt crown = GetCrown(FurnitureType.RegularTree, view, cell), trunk = new(cell, Vector2Int.one), area = _plan.Area;
            bool isInside = crown.xMin >= area.xMin && crown.xMax <= area.xMax && crown.yMin > area.yMin && crown.yMax < area.yMax;
            bool isSeen = isBelow ? crown.yMax <= point.y - road.Width / 2f + overRoad : crown.yMax <= point.y + road.Width / 2f + road.Lawn + 1f;
            if (!_plan.Owns(cell + Vector2Int.right) || !isInside || !isSeen || IsCrowded(cell, GroveStep) || IsAtCrossing(road, cell, toCrossing) || _plan.Trails.Any(t => CityCurve.GetNearest(t.Points, cell).distance < t.HalfWidth + 3f) ||
                _plan.Objects.Any(o => o.Footprint.Overlaps(trunk) || o.Drawn.Overlaps(crown)) || _plan.Pavilions.Any(p => p.Drawn.Overlaps(crown)) || _plan.Gates.Any(g => g.View.Overlaps(crown))) {
                return false;
            }

            Plant(FurnitureType.RegularTree, view, cell);
            return true;
        }

        // Перекрёсток просматривается. К карману с машинами дерево подходит вплотную
        private bool IsAtCrossing(RoadLine road, Vector2Int cell, float toCrossing) {
            const float toPocket = 1.5f;
            return _plan.Roads.Any(r => r != road && CityCurve.GetNearest(r.Points, cell).distance < r.Reach + (r.IsPocket ? toPocket : toCrossing));
        }

        // За домом и у торцов деревья стоят полосой в два ряда вразбежку
        private void AddBehindHouse(PlacedHouse house) {
            const int attempts = 16, depth = 14, aside = 16, toWall = 5;
            RectInt drawn = house.Drawn;
            int main = _random.Chance(0.5f) && _isWild(Vector2Int.RoundToInt(drawn.center)) ? Pines : OldTrees;
            for (int i = 0; i < attempts; i++) {
                int y = _random.Range(drawn.yMin - toWall, drawn.yMax + depth);
                Vector2Int cell = _random.Range(0, 2) switch {
                    0 => new Vector2Int(drawn.xMin - _random.Range(toWall, aside), y),
                    1 => new Vector2Int(drawn.xMax + _random.Range(toWall, aside), y),
                    _ => new Vector2Int(_random.Range(drawn.xMin, drawn.xMax), drawn.yMax + _random.Range(1, depth))
                };
                TryAddFirst(cell, GroveStep + 1f, main, true);
            }
        }

        // Сквер обсажен по краю: сверху старые липы, по бокам берёзы, снизу сирень, чтобы дорожки и лавки были видны. Середина открыта
        private void AddGardenTrees(RectInt garden) {
            const int bigStep = 11, birchStep = 9, bushStep = 6;
            for (int x = garden.xMin + 2; x < garden.xMax - 2; x += bigStep + _random.Range(-1, 1)) {
                TryAddFirst(new Vector2Int(x, garden.yMax - 3), GroveStep, OldTrees, true);
            }

            for (int y = garden.yMin + 3; y < garden.yMax - 6; y += birchStep) {
                foreach (int x in new[] { garden.xMin + 1, garden.xMax - 2 }) {
                    Vector2Int cell = new(x, y + _random.Range(-1, 1));
                    TryAdd(FurnitureType.Birch, ChooseView(FurnitureType.Birch, 0, cell), cell, GroveStep);
                }
            }

            for (int x = garden.xMin + 3; x < garden.xMax - 4; x += bushStep + _random.Range(0, 2)) {
                Vector2Int cell = new(x, garden.yMin + 1);
                TryAdd(FurnitureType.RegularTree, ChooseView(FurnitureType.RegularTree, Shrubs, cell), cell, bushStep - 1);
            }
        }

        // Пятна по двадцать-шестьдесят метров, в каждом своя порода. Между пятнами одиночные деревья и поляны
        private void AddGroves() {
            int attempts = Mathf.RoundToInt(5000 * _scale);
            const float grove = 0.47f, marked = 0.3f, size = 42f, lawnDistance = 30f;
            float noise = _random.Range(0f, 1000f);
            List<RectInt> plots = _plan.Houses.Where(h => h.Plan.IsPrivate).Select(h => h.Plot).Concat(_plan.Gardens).ToList();
            for (int i = 0; i < attempts; i++) {
                Vector2Int cell = new(_random.Range(_plan.Area.xMin + 4, _plan.Area.xMax - 6), _random.Range(_plan.Area.yMin + 3, _plan.Area.yMax - 10));
                if (!CanRoot(cell) || plots.Any(p => p.Contains(cell))) {
                    continue;
                }

                float distance = IsSchoolLawn(cell) ? lawnDistance : Mathf.PerlinNoise(noise + cell.x / size, noise + cell.y / size) > (_plan.Groves.Any(g => g.Contains(cell)) ? marked : grove) ? GroveStep : OpenStep;
                if (!_isWild(cell)) {
                    // Вдоль дорог, дорожек и площадок гуще, посреди газона одиночные деревья: роща в городе бывает только в парке
                    const int beside = 9;
                    RectInt around = new(cell.x - beside, cell.y - beside, 2 * beside, 2 * beside);
                    distance = Mathf.Max(distance, _asphalt.Has(around) || _paved.Has(around) ? TownStep : LonelyStep);
                }

                int main = !_isWild(cell) ? OldTrees : Mathf.PerlinNoise(noise + 77f + cell.x / 60f, noise + cell.y / 60f) > 0.5f ? Pines : OldTrees;
                TryAddFirst(cell, distance, main, true);
            }
        }

        // У школы и детского сада деревья стоят вдоль ограды, на лужайке их мало
        private bool IsSchoolLawn(Vector2Int cell) {
            const int hedge = 16;
            return _plan.Houses.Any(h => h.Plan.IsPublic && new RectInt(h.Grounds.xMin + hedge, h.Grounds.yMin + hedge, h.Grounds.width - 2 * hedge, h.Grounds.height - hedge).Contains(cell));
        }

        // Второй ярус: сирень кучками у торцов домов, вдоль дорожек и по краю рощ
        private void AddShrubs() {
            int attempts = Mathf.RoundToInt(2500 * _scale);
            const float step = 4.5f, patch = 0.54f, townPatch = 0.68f;
            float noise = _random.Range(0f, 1000f);
            List<RectInt> plots = _plan.Houses.Where(h => h.Plan.IsPrivate).Select(h => h.Plot).Concat(_plan.Gardens).ToList();
            for (int i = 0; i < attempts; i++) {
                Vector2Int cell = new(_random.Range(_plan.Area.xMin + 4, _plan.Area.xMax - 6), _random.Range(_plan.Area.yMin + 3, _plan.Area.yMax - 8));
                if (Mathf.PerlinNoise(noise + cell.x / 14f, noise + cell.y / 14f) > (_isWild(cell) ? patch : townPatch) && CanRoot(cell) && !IsSchoolLawn(cell) && !plots.Any(p => p.Contains(cell))) {
                    TryAdd(FurnitureType.RegularTree, ChooseView(FurnitureType.RegularTree, Shrubs, cell), cell, step);
                }
            }
        }

        // На участках яблони, изредка сосна или липа, которая старше дома
        private void AddPlotTrees() {
            const int attempts = 25, twins = 14;
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPrivate)) {
                for (int i = 0; i < attempts; i++) {
                    Vector2Int cell = new(_random.Range(house.Plot.xMin + 2, house.Plot.xMax - 3), _random.Range(house.Plot.yMin + 2, house.Plot.yMax - 2));
                    int view = ChooseView(FurnitureType.RegularTree, _random.Chance(0.6f) ? BigTreeViews : _random.Chance(0.5f) ? Pines : FirstLime, cell);
                    if (GetTwinDistance(FurnitureType.RegularTree, view, cell) >= twins) {
                        TryAdd(FurnitureType.RegularTree, view, cell, PlotStep);
                    }
                }
            }
        }

        // Сначала взрослое дерево нужной породы, потом другое. Где высокому тесно, растёт дерево пониже
        private bool TryAddFirst(Vector2Int cell, float distance, int main, bool isSmallAllowed) {
            const float other = 0.25f, twins = 15f;
            // Дальше проверки зависят от породы, а это общее
            if (!CanRoot(cell) || IsCrowded(cell, distance)) {
                return false;
            }

            int first = _random.Chance(other) ? main == Pines ? OldTrees : Pines : main;
            if (first == OldTrees && _random.Chance(other) && TryAddAny(FurnitureType.Birch, 0) || TryAddAny(FurnitureType.RegularTree, first)) {
                return true;
            }

            return isSmallAllowed && (TryAddAny(FurnitureType.Birch, 0) || TryAddLime() || _random.Chance(other) && TryAdd(FurnitureType.YoungTree, 0, cell, distance));

            // Лип всего два рисунка: в ряд они встали бы одинаковыми шарами, лучше просвет
            bool TryAddLime() {
                int view = ChooseView(FurnitureType.RegularTree, FirstLime, cell);
                return GetTwinDistance(FurnitureType.RegularTree, view, cell) >= twins && TryAdd(FurnitureType.RegularTree, view, cell, distance);
            }

            bool TryAddAny(FurnitureType type, int from) => TryAdd(type, ChooseView(type, from, cell), cell, distance);
        }

        private bool TryAdd(FurnitureType type, int view, Vector2Int cell, float distance) {
            RectInt trunk = new FurniturePlan { Type = type, Position = cell }.Footprint;
            if (!CanRoot(cell) || !_plan.Owns(new Vector2Int(Mathf.FloorToInt(trunk.center.x), trunk.yMin)) || !_plan.IsFree(trunk) || IsCrowded(cell, distance) || IsCovering(type, view, cell)) {
                return false;
            }

            Plant(type, view, cell);
            return true;
        }

        private void Plant(FurnitureType type, int view, Vector2Int cell) {
            FurniturePlan twin = _trees.Where(t => t.Type == type && t.View == view).OrderBy(t => (t.Position - cell).sqrMagnitude).FirstOrDefault();
            FurniturePlan tree = new() { Type = type, Position = cell, View = view, IsMirrored = twin != null ? !twin.IsMirrored : _random.Chance(0.5f) };
            _plan.AddObject(tree);
            _trees.Add(tree);
            if (IsWhitewashed(tree)) {
                _plan.Whitewashed.Add(cell);
            }
        }

        // Белят только там, где ходят: у домов и вдоль улиц
        private bool IsWhitewashed(FurniturePlan tree) {
            const int toStreet = 12, toHouse = 9;
            return tree.Type == FurnitureType.RegularTree && tree.View < Pines && (_plan.Roads.Any(r => r.HasSidewalks && CityCurve.GetNearest(r.Points, tree.Position).distance < r.Reach + toStreet) ||
                                                              _plan.Houses.Any(h => (h.Plan.IsApartments || h.Plan.IsPublic) && new RectInt(h.Area.min - Vector2Int.one * toHouse, h.Area.size + Vector2Int.one * (2 * toHouse)).Contains(tree.Position)));
        }

        private bool CanRoot(Vector2Int cell) => !_rooted.Has(new RectInt(cell, Vector2Int.one * 2)) && _plan.IsFree(cell);

        // Ровно друг за другом стволы не стоят: ближнее дерево закрыло бы дальнее
        private bool IsCrowded(Vector2Int cell, float distance) {
            const int inLine = 3, behind = 12;
            return _trees.Any(t => {
                Vector2Int offset = t.Position - cell;
                return offset.sqrMagnitude < distance * distance || Mathf.Abs(offset.x) < inLine && Mathf.Abs(offset.y) < behind;
            });
        }

        // Рядом одинаковых рисунков нет
        private int ChooseView(FurnitureType type, int first, Vector2Int cell) {
            int count = type == FurnitureType.Birch ? BirchViews : first == FirstLime ? LimeViews : BigTreeViews;
            return Enumerable.Range(first, count).OrderByDescending(v => GetTwinDistance(type, v, cell) + _random.Range(0f, 6f)).First();
        }

        private float GetTwinDistance(FurnitureType type, int view, Vector2Int cell) {
            const float limit = 48f;
            return _trees.Where(t => t.Type == type && t.View == view).Select(t => Mathf.Min((t.Position - cell).magnitude, limit)).DefaultIfEmpty(limit).Min();
        }

        // Крона целиком на карте, не лежит на дороге, доме, площадке и вещах. Мощёная дорожка видна вся, тропа может нырнуть под ветку
        private bool IsCovering(FurnitureType type, int view, Vector2Int cell) {
            const int maxOnTrail = 4, shadow = 5;
            RectInt crown = GetCrown(type, view, cell), area = _plan.Area;
            int trunk = GetTrunkHeight(type, view);
            RectInt leaves = new(crown.xMin, cell.y + trunk, crown.width, crown.height - trunk);
            bool isCut = Mathf.Min(crown.xMin, cell.x - shadow) < area.xMin || Mathf.Max(crown.xMax, cell.x + shadow + 2) > area.xMax || cell.y - shadow < area.yMin || crown.yMax >= area.yMax;
            // Крона заходит боком над проездом и машинами, но середину дороги не прячет
            const int overRoad = 2;
            RectInt core = type == FurnitureType.Birch || view >= Shrubs || crown.width <= 4 * overRoad ? leaves : new RectInt(leaves.xMin + overRoad, leaves.yMin, leaves.width - 2 * overRoad, leaves.height - overRoad);
            return isCut || _open.Has(leaves) || _asphalt.Has(core) || _paved.Has(core) || _trails.Count(leaves) > maxOnTrail;
        }

        // Высота голого ствола: под такой кроной видно, что стоит за деревом
        private static int GetTrunkHeight(FurnitureType type, int view) => type switch {
            FurnitureType.Birch => 3,
            FurnitureType.YoungTree => 2,
            _ => view switch { >= Shrubs => 1, >= Pines => 11, OldTrees + 2 => 5, >= OldTrees => 4, _ => 3 }
        };

        // Вместе со стволом
        public static RectInt GetCrown(FurnitureType type, int view, Vector2Int cell) => type switch {
            FurnitureType.Birch => new RectInt(cell.x - 3, cell.y, 7, 18),
            FurnitureType.YoungTree => new RectInt(cell.x - 2, cell.y, 5, 9),
            _ => view switch {
                >= Shrubs => new RectInt(cell.x - 2, cell.y, 6, 5),
                Pines => new RectInt(cell.x - 5, cell.y, 12, 26),
                Pines + 1 => new RectInt(cell.x - 5, cell.y, 12, 23),
                Pines + 2 => new RectInt(cell.x - 6, cell.y, 14, 28),
                OldTrees => new RectInt(cell.x - 6, cell.y, 14, 21),
                OldTrees + 1 => new RectInt(cell.x - 8, cell.y, 17, 18),
                OldTrees + 2 => new RectInt(cell.x - 5, cell.y, 12, 25),
                < BigTreeViews => new RectInt(cell.x - 5, cell.y, 12, 14),
                _ => new RectInt(cell.x - 3, cell.y, 8, 9)
            }
        };

        private static RectInt GetFacade(PlacedHouse house) {
            int front = house.Plan.IsApartments || house.Plan.IsPublic ? EntrancesDepth : house.Plan.IsUtility ? UtilityFront : 1;
            return new RectInt(house.Area.xMin, house.Area.yMin - front, house.Area.width, PlacedHouse.RoofHeight + house.Lift + front);
        }

        // Крыльца с козырьками у дома, стоящего к нам торцом
        private static IEnumerable<RectInt> GetPorches(PlacedHouse house) {
            return !house.Plan.IsEndOn ? Enumerable.Empty<RectInt>()
                : house.Plan.Passages.Where(p => p.IsEntrance && p.Outside != Side.South).Select(p => p.GetApproach(EndOnApartmentSection.PorchStrip, 1)).Select(b => new RectInt(b.xMin + house.Position.x, b.yMin + house.Position.y - EntrancesDepth, b.width, b.height + PlacedHouse.RoofHeight + EntrancesDepth));
        }

        private static RectInt GetRoof(PlacedHouse house) {
            RectInt drawn = house.Drawn;
            // У стены в несколько этажей дерево росло бы прямо из неё
            if (house.Plan.IsApartments || house.Plan.IsPublic || house.Plan.IsSupermarket) {
                return drawn;
            }

            return new RectInt(drawn.xMin + CrownOverRoof, drawn.yMin, drawn.width - 2 * CrownOverRoof, drawn.height);
        }
    }

    // Сколько отмеченных клеток в прямоугольнике: считается за четыре сложения
    internal class CellCounter {
        private readonly RectInt _area;
        private readonly int[] _sums;

        public CellCounter(RectInt area) {
            _area = area;
            _sums = new int[(area.width + 1) * (area.height + 1)];
        }

        public void Add(Vector2Int cell) {
            if (_area.Contains(cell)) {
                _sums[(cell.y - _area.yMin + 1) * (_area.width + 1) + cell.x - _area.xMin + 1] = 1;
            }
        }

        public void Add(RectInt cells) {
            for (int y = cells.yMin; y < cells.yMax; y++) {
                for (int x = cells.xMin; x < cells.xMax; x++) {
                    Add(new Vector2Int(x, y));
                }
            }
        }

        // Когда все клетки отмечены
        public void Sum() {
            int row = _area.width + 1;
            for (int i = row; i < _sums.Length; i++) {
                if (i % row > 0) {
                    _sums[i] += _sums[i - 1] + _sums[i - row] - _sums[i - row - 1];
                }
            }
        }

        public bool Has(RectInt cells) => Count(cells) > 0;

        public int Count(RectInt cells) {
            int row = _area.width + 1;
            int left = Mathf.Clamp(cells.xMin - _area.xMin, 0, _area.width), right = Mathf.Clamp(cells.xMax - _area.xMin, 0, _area.width);
            int bottom = Mathf.Clamp(cells.yMin - _area.yMin, 0, _area.height) * row, top = Mathf.Clamp(cells.yMax - _area.yMin, 0, _area.height) * row;
            return _sums[top + right] - _sums[top + left] - _sums[bottom + right] + _sums[bottom + left];
        }
    }
}
