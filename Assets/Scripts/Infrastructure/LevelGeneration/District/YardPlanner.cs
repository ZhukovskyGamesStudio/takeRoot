using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Участок вокруг дома: забор с калиткой, кусты между соседями и вещи. Что стоит во дворе, зависит от того, чем живут хозяева
    public class YardPlanner {
        private const int Attempts = 40, FenceKinds = 3;
        private const float CarChance = 0.55f;

        // Столько рисунков цветника в конфиге
        private const int FlowerStrips = 4;

        // Крыша нарисована поверх стольких клеток за домом, там ничего не ставим
        private const int HiddenBehindHouse = 8;

        // Ближе друг к другу изгороди соседей не стоят, а забор до них дотягивается
        private const int HedgeReach = 14;

        private readonly Random _random;
        private readonly DistrictPlan _plan;
        private readonly List<RectInt> _shortFences = new(), _hedges = new();
        private readonly HashSet<Vector2Int> _shedTrails = new();
        // Проёмы под ворота у домов с машиной
        private readonly Dictionary<PlacedHouse, RectInt> _driveways = new();

        private static readonly FurnitureType[] LowFences = { FurnitureType.LowFenceGreen, FurnitureType.LowFenceBlue, FurnitureType.LowFenceYellow };

        public YardPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        public void PlanAll() {
            List<PlacedHouse> houses = _plan.Houses.Where(h => h.Plan.IsPrivate).ToList();
            ChooseCharacters(houses);
            ChooseFences(houses);
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsApartments)) {
                AddEntrances(house);
            }

            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPublic)) {
                AddFrontGardens(house);
            }

            // Въезд раньше изгородей и заборов: они его обойдут
            foreach (PlacedHouse house in houses.Where(_ => _random.Chance(CarChance))) {
                AddCar(house);
            }

            // Сначала все изгороди, чтобы заборы упирались в них, а не разрывали
            foreach (PlacedHouse house in houses) {
                AddBorder(house, house.Plot.xMin, 1, new List<PlacedHouse>());
                // Справа — только там, где нет соседа со своей изгородью: две рядом срослись бы в толстую или оставили щель
                AddBorder(house, house.Plot.xMax - 1, -1, _plan.Houses.Where(h => h != house && !h.Plan.IsApartments && h.Plot.xMin - house.Plot.xMax is >= 0 and <= HedgeReach && !IsRoadBetween(house, h)).ToList());
            }

            houses.ForEach(CloseGaps);
            OpenPockets();
            foreach (PlacedHouse house in houses) {
                AddShedTrail(house);
            }

            houses.ForEach(AddFences);
            CloseCorners();
            foreach (PlacedHouse house in houses) {
                AddFrontYard(house);
                AddNearWall(house);
                AddBackYard(house, GetBackYard(house));
            }

            // Короткому куску не к кому примкнуть — значит, его и нет
            foreach (RectInt area in _shortFences) {
                TryJoinFence(area);
            }
        }

        // Полоса между участками без дороги достаётся левому, и изгородь на ней одна
        private bool IsRoadBetween(PlacedHouse left, PlacedHouse right) {
            RectInt gap = new() { min = new Vector2Int(left.Plot.xMax, Mathf.Max(left.Plot.yMin, right.Plot.yMin)), max = new Vector2Int(right.Plot.xMin, Mathf.Min(left.Plot.yMax, right.Plot.yMax)) };
            return gap.width > 0 && gap.height > 0 && gap.GetCells().Any(_plan.RoadCells.Contains);
        }

        // У каждого подъезда лавочки, под окнами палисадник
        private void AddEntrances(PlacedHouse house) {
            const int distance = 3, benchWidth = 3, binGap = 2, behindHouse = 5;
            if (house.Plan.IsEndOn) {
                AddSideEntrances(house);
                return;
            }

            foreach (RectInt door in house.Plan.Passages.Where(p => p.IsEntrance && !p.IsToShop).Select(p => p.Area)) {
                int left = house.Position.x + door.xMin, y = house.Plan.IsFromBehind ? house.Area.yMax + behindHouse : house.Area.yMin - distance;
                TryAdd(FurnitureType.Bench, left - benchWidth - 2, y);
                if (door.xMin == house.Plan.Passages.Where(p => p.IsEntrance && !p.IsToShop).Min(p => p.Area.xMin) || _random.Chance(0.6f)) {
                    TryAdd(FurnitureType.StreetBin, left - benchWidth - binGap - 2, y, house.Number);
                }

                if (_random.Chance(0.7f)) {
                    TryAdd(FurnitureType.Bench, house.Plan.IsFromBehind ? left + door.width + 2 : GetPastBoard(house, left + door.width + 2, benchWidth), y);
                }
            }

            AddFrontGardens(house);
        }

        // Щит на фасаде лавка не заслоняет: к нему надо подойти
        private static int GetPastBoard(PlacedHouse house, int x, int width) {
            int boardWidth = WallItemShapes.Get(WallItemType.MainBoard).Width;
            foreach (WallItemPlan board in GetFacadeBoards(house.Plan)) {
                int left = house.Position.x + board.Position.x;
                if (x < left + boardWidth + 1 && x + width > left - 1) {
                    return left + boardWidth + 1;
                }
            }

            return x;
        }

        public static IEnumerable<WallItemPlan> GetFacadeBoards(HousePlan plan) => plan.WallItems.Where(i => i.Type == WallItemType.MainBoard && !plan.IsInside(i.Position + Vector2Int.down));

        private void AddFrontGardens(PlacedHouse house) {
            const int doorGap = 6;
            int fence = ChooseFence(house);
            int start = house.Area.xMin + 1;
            foreach (int door in house.Plan.Passages.Where(p => p.IsEntrance && p.Outside == Side.South).Select(p => p.Area.xMin + house.Position.x).OrderBy(x => x).Append(house.Area.xMax - 1 + doorGap)) {
                AddFrontGarden(house, start, door - doorGap, fence);
                start = door + doorGap + 2;
            }
        }

        // Палисадник от подъезда до подъезда: у стены кусты, перед ними цветник
        private void AddFrontGarden(PlacedHouse house, int from, int to, int fence) {
            const int minWidth = 4;
            const float keptChance = 0.85f;
            // Лавка и урна стоят перед клумбой, а не в ней
            FurniturePlan seat = _plan.Objects.FirstOrDefault(o => o.Type is FurnitureType.Bench or FurnitureType.StreetBin && o.Position.y >= house.Area.yMin - 4 && o.Position.y < house.Area.yMin && o.Footprint.xMin < to + 1 && o.Footprint.xMax > from - 1);
            if (seat != null) {
                AddFrontGarden(house, from, seat.Footprint.xMin - 1, fence);
                AddFrontGarden(house, seat.Footprint.xMax + 1, to, fence);
                return;
            }

            // Цветник сразу за отмосткой. Между ней и дорожкой тесно, и оградка с изгородью подняты к цветнику
            int apron = _plan.GetApronDepth(house), bed = Mathf.Max(2, apron + 1);
            float lift = apron > 0 ? 0.4f : 0f;
            int strip = FurnitureShapes.Get(FurnitureType.FlowerStrip).Width, bush = FurnitureShapes.Get(FurnitureType.Bush).Width;
            if (to - from < minWidth || !_random.Chance(keptChance)) {
                return;
            }

            // У одного подъезда сплошная изгородь, у другого цветы: вперемешку куски выглядят склеенными
            const int shortestHedge = 6;
            bool isFlowers = fence >= 0 || to - from < shortestHedge || _random.Chance(0.5f);
            if (fence >= 0) {
                // Цветник ровно за оградкой
                (from, to) = AddLowFence(from, to, house.Area.yMin - 1 - bed, fence, lift);
            }

            int count = (to - from) / strip, left = from + (to - from - count * strip) / 2, last = -1;
            for (int i = 0; i < count; i++) {
                int x = left + i * strip;
                if (isFlowers) {
                    int view = Enumerable.Range(0, FlowerStrips).Where(v => v != last).OrderBy(_ => _random.Next()).First();
                    FurniturePlan item = new() { Type = FurnitureType.FlowerStrip, Position = new Vector2Int(x, house.Area.yMin - bed), View = last = view, IsMirrored = _random.Chance(0.5f) };
                    if (IsFree(item.Footprint) && !_plan.IsTouchingPavilion(item.Drawn)) {
                        _plan.AddObject(item);
                    }
                } else if (x + bush <= to) {
                    if (TryAdd(FurnitureType.Bush, x, house.Area.yMin - 1 - bed)) {
                        _plan.Objects[^1].Lift = lift;
                    }
                }
            }
        }

        // У половины домов цветник огорожен, цвет оградки на весь дом один. Меньше нуля — без неё
        private int ChooseFence(PlacedHouse house) => house.Plan.IsApartments && _random.Chance(0.5f) ? _random.Next(LowFences.Length) : -1;

        // Звенья и столбик, который закрывает ряд справа
        private (int from, int to) AddLowFence(int from, int to, int y, int color, float lift) {
            int link = FurnitureShapes.Get(LowFences[color]).Width, count = (to - from - 1) / link;
            // Клумбы по три клетки, звенья по четыре: при таком остатке цветник вышел бы сдвинутым вбок
            count -= count % 3 == 1 ? 1 : 0;
            int left = from + (to - from - count * link - 1) / 2;
            RectInt area = new(left, y, count * link + 1, 1);
            if (count == 0 || !_plan.IsFree(area) || _plan.IsTouchingPavilion(area)) {
                return (from, to);
            }

            for (int i = 0; i < count; i++) {
                _plan.AddObject(new FurniturePlan { Type = LowFences[color], Position = new Vector2Int(left + i * link, y), View = i, Lift = lift });
            }

            _plan.AddObject(new FurniturePlan { Type = FurnitureType.LowFenceEnd, Position = new Vector2Int(left + count * link, y), View = color, Lift = lift });
            return (area.xMin, area.xMax - 1);
        }

        // Лавочка у ступеней крыльца за дорожкой, лицом к ней. Изгородь только со стороны подъездов: у глухой стены её никто не стрижёт
        private void AddSideEntrances(PlacedHouse house) {
            const int fromWall = 4, behindPath = 2, canopyHeight = 7;
            // Перед отмосткой, а без неё в клетке от стены
            int apron = _plan.GetApronDepth(house), wallDistance = Mathf.Max(3, apron + 2);
            RectInt main = house.Area;
            List<PassagePlan> doors = house.Plan.Passages.Where(p => p.IsEntrance && p.Outside == house.Plan.Entrances).ToList();
            int bench = FurnitureShapes.Get(FurnitureType.Bench).Width;
            foreach (PassagePlan door in doors) {
                bool isWest = door.Outside == Side.West;
                int y = house.Position.y + door.Area.yMax + behindPath;
                TryAddOnApron(FurnitureType.Bench, isWest ? main.xMin - fromWall - bench : main.xMax + fromWall, y);
                TryAddOnApron(FurnitureType.StreetBin, isWest ? main.xMin - fromWall - bench - 2 : main.xMax + fromWall + bench + 1, y);
            }

            foreach (int x in new[] { house.Plan.Entrances == Side.West ? main.xMin - wallDistance - 1 : main.xMax + wallDistance - 2 }) {
                // Короче восьми метров изгородь выглядит забытым ковриком
                const int hedgeGap = 5, shortest = 8;
                int bush = FurnitureShapes.Get(FurnitureType.Bush).Depth, away = x < main.xMin ? -1 : 1;
                for (int start = main.yMin + _random.Range(2, 12); start < main.yMax - bush * shortest; start += _random.Range(9, 22)) {
                    List<int> rows = new();
                    int shift = away * _random.Range(0, 1), end = Mathf.Min(start + bush * _random.Range(shortest, shortest + 6), main.yMax - 3);
                    for (; start < end; start += bush) {
                        int y = start;
                        // За крыльцом куст закрыл бы козырёк
                        if (!doors.Any(d => y >= d.Area.yMin + house.Position.y - bush && y < d.Area.yMax + house.Position.y + canopyHeight)) {
                            rows.Add(y);
                        }
                    }

                    _plan.AddHedge(x + shift, rows.Where(y => !IsNearBench(x + shift, y)), hedgeGap, shortest - 2);
                }
            }

            AddFrontGarden(house, main.xMin + 1, main.xMax - 1, ChooseFence(house));
        }

        // Лавочка не заслоняет клумбу, а куст не растёт у неё перед сиденьем
        private bool IsNearBench(int x, int y) {
            const int gap = 1, distance = 4;
            int width = FurnitureShapes.Get(FurnitureType.Bush).Width;
            return _plan.Objects.Where(o => o.Type is FurnitureType.Bench or FurnitureType.GarbageBin or FurnitureType.StreetBin or FurnitureType.FlowerBed).Select(o => o.Footprint)
                .Any(b => x < b.xMax + gap && x + width > b.xMin - gap && Mathf.Abs(b.yMin - y) <= distance);
        }

        // Соседи не похожи друг на друга
        private void ChooseCharacters(List<PlacedHouse> houses) {
            List<YardCharacter> left = new();
            YardCharacter? previous = null;
            foreach (PlacedHouse house in houses) {
                if (left.All(c => c == previous)) {
                    left.AddRange((YardCharacter[])Enum.GetValues(typeof(YardCharacter)));
                }

                house.Yard = _random.Pick(left.Where(c => c != previous).ToList());
                left.Remove(house.Yard);
                previous = house.Yard;
            }
        }

        // Забор не такой, как у соседей
        private void ChooseFences(List<PlacedHouse> houses) {
            const int near = 14;
            List<PlacedHouse> ready = new();
            foreach (PlacedHouse house in houses) {
                RectInt around = new(house.Plot.position - Vector2Int.one * near, house.Plot.size + Vector2Int.one * (2 * near));
                List<int> taken = ready.Where(h => h.Plot.Overlaps(around)).Select(h => h.FenceNumber).ToList();
                house.FenceNumber = Enumerable.Range(0, FenceKinds).OrderBy(f => taken.Count(t => t == f)).ThenBy(_ => _random.Next()).First();
                ready.Add(house);
            }
        }

        // Машина на участке у ворот, к улице от неё накатанная земля. В заборе или изгороди под неё разрыв
        private void AddCar(PlacedHouse house) {
            const int toDoor = 4, toHouse = 3, inside = 4, edge = 5, overPath = 5, hedge = 4;
            RectInt plot = house.Plot;
            bool isAcross = house.Street is Side.West or Side.East;
            FurnitureShape car = FurnitureShapes.Get(isAcross ? FurnitureType.CitySedan : FurnitureType.CitySedanRear);
            List<Vector2Int> places = new();
            if (isAcross) {
                int x = house.Street == Side.West ? plot.xMin + inside + hedge : plot.xMax - inside - hedge - car.Width;
                places.AddRange(Enumerable.Range(plot.yMin + edge, Mathf.Max(0, plot.height - 2 * edge - car.Depth)).Select(y => new Vector2Int(x, y)).Where(p => p.y + car.Depth + toHouse <= house.Area.yMin || p.y >= house.Drawn.yMax + toHouse));
            } else {
                bool isNorth = house.Street == Side.North;
                int y = isNorth ? plot.yMax - 1 - inside - car.Depth : plot.yMin + 1 + inside;
                if (isNorth ? y >= house.Drawn.yMax : y + car.Depth + toHouse <= house.Area.yMin) {
                    places.AddRange(Enumerable.Range(plot.xMin + edge, Mathf.Max(0, plot.width - 2 * edge - car.Width)).Select(x => new Vector2Int(x, y)));
                }
            }

            foreach (Vector2Int place in places.OrderBy(_ => _random.Next())) {
                RectInt area = new(place, new Vector2Int(car.Width, car.Depth)), wide = new(area.xMin - toDoor, area.yMin - 1, area.width + 2 * toDoor, area.height + (isAcross ? overPath : 2));
                if (!_plan.IsFree(wide) || GetExit(area, house.Street) is not { } exit || !exit.GetCells().All(c => _plan.IsFree(c) || _plan.RoadCells.Contains(c))) {
                    continue;
                }

                _plan.AddObject(isAcross ? CityCars.CreateAcross(_random, place, null) : CityCars.CreateAlong(_random, place, _random.Chance(0.5f), null));
                _plan.Objects[^1].IsMirrored = isAcross && _random.Chance(0.5f);
                AddRuts(area, exit, isAcross);
                _plan.Paths.UnionWith(exit.GetCells().Where(c => !_plan.RoadCells.Contains(c)));
                if (!isAcross) {
                    AddDriveway(house, area);
                }

                return;
            }
        }

        // Проём под ворота напротив машины. За ним свободно на длину створки, ни фонаря, ни высокой травы
        private void AddDriveway(PlacedHouse house, RectInt car) {
            const int depth = 3;
            int width = FurnitureShapes.Get(FurnitureType.CarGateClosed).Width, y = GetFenceRow(house);
            RectInt opening = new(car.xMin - (width - car.width) / 2, y, width, 1), around = new(opening.xMin, y - depth, width, 2 * depth + 1);
            if (!around.GetCells().All(c => _plan.IsFree(c) || _plan.Paths.Contains(c) || c.y != y && _plan.RoadCells.Contains(c))) {
                return;
            }

            _driveways[house] = opening;
            _plan.Paths.UnionWith(around.GetCells().Where(c => !_plan.RoadCells.Contains(c)));
        }

        // Где забор на этой строке пересекают дорожки к дверям и въезд
        private List<RectInt> GetOpenings(PlacedHouse house, int y) {
            const int pathWidth = 4;
            int width = FurnitureShapes.Get(FurnitureType.WicketClosed).Width;
            List<RectInt> openings = new();
            if (y != GetFenceRow(house) || house.Street is Side.West or Side.East) {
                return openings;
            }

            if (_driveways.TryGetValue(house, out RectInt driveway)) {
                openings.Add(driveway);
            }

            foreach (PassagePlan door in house.Plan.Passages.Where(p => p.IsEntrance)) {
                int x = house.Position.x + door.Area.xMin - (pathWidth - door.Area.width) / 2;
                RectInt opening = new(x + (pathWidth - width) / 2, y, width, 1);
                if (Enumerable.Range(x, pathWidth).All(i => _plan.Paths.Contains(new Vector2Int(i, y))) && !openings.Any(o => o.xMin <= opening.xMax + 1 && opening.xMin <= o.xMax + 1)) {
                    openings.Add(opening);
                }
            }

            return openings;
        }

        private void AddGate(PlacedHouse house, RectInt area) {
            const float openCar = 0.3f, openWicket = 0.5f;
            bool isCar = area.width == FurnitureShapes.Get(FurnitureType.CarGateClosed).Width;
            GatePlan gate = new() { Area = area, IsCar = isCar, Owner = house };
            if (gate.IsAtSteps) {
                return;
            }

            // У домов под улицей калитка заперта, пока через неё не понадобится ходить
            gate.IsOpen = !house.IsStreetOnNorth && gate.CanOpen && _random.Chance(isCar ? openCar : openWicket);
            _plan.AddGate(gate);
        }

        // Полоса шириной с машину до самой дороги. Пусто, если дорога далеко или до неё не доехать
        private RectInt? GetExit(RectInt car, Side street) {
            const int longest = 22;
            for (int i = 1; i <= longest; i++) {
                RectInt exit = street switch {
                    Side.South => new RectInt(car.xMin, car.yMin - i, car.width, i),
                    Side.North => new RectInt(car.xMin, car.yMax, car.width, i),
                    Side.West => new RectInt(car.xMin - i, car.yMin, i, car.height),
                    _ => new RectInt(car.xMax, car.yMin, i, car.height)
                };
                RectInt last = street switch { Side.South => new RectInt(exit.xMin, exit.yMin, exit.width, 1), Side.North => new RectInt(exit.xMin, exit.yMax - 1, exit.width, 1), Side.West => new RectInt(exit.xMin, exit.yMin, 1, exit.height), _ => new RectInt(exit.xMax - 1, exit.yMin, 1, exit.height) };
                if (last.GetCells().Any(c => !_plan.Area.Contains(c))) {
                    return null;
                }

                if (last.GetCells().All(_plan.RoadCells.Contains)) {
                    return exit;
                }
            }

            return null;
        }

        // Две колеи, начинаются из-под машины
        private void AddRuts(RectInt car, RectInt exit, bool isAcross) {
            const float axle = 1.2f, half = 0.55f, under = 2f;
            Vector2 middle = car.center - Vector2.one / 2f, far = exit.center - Vector2.one / 2f, way = (far - middle).normalized;
            Vector2 start = middle + way * ((isAcross ? car.width : car.height) / 2f - under), end = far + way * ((isAcross ? exit.width : exit.height) / 2f + under);
            foreach (int side in new[] { -1, 1 }) {
                _plan.AddTrail(new List<Vector2> { start + Vector2.Perpendicular(way) * (side * axle), end + Vector2.Perpendicular(way) * (side * axle) }, half);
            }
        }

        // Забор нарисован только спереди, поэтому он идёт по ближнему и дальнему краю участка, а по бокам растут кусты
        private void AddFences(PlacedHouse house) {
            RectInt plot = house.Plot;
            AddFenceRow(house, house.Street == Side.North ? plot.yMin : plot.yMax - 1);
            AddFenceRow(house, GetFenceRow(house));
        }

        // Сосед сзади уже поставил свой забор — второй вплотную не нужен. Калитка и въезд — там, где забор пересекает дорожки
        private void AddFenceRow(PlacedHouse house, int y) {
            int start = house.Plot.xMin + 1, end = house.Plot.xMax - 1;
            // У дома на поперечной улице обе межи с соседями, а дорожка вдоль ближней — его собственная
            bool isAside = house.Street is Side.West or Side.East, isFront = y == GetFenceRow(house) && !isAside;
            int row = isFront || isAside ? y : GetFreeRow(house, y);
            const int reach = 12, inside = 6, narrow = 2, passage = 3;
            // Угол закрыт: забор кончается вровень с крайней изгородью, своей или соседской, даже если она чуть дальше или ближе межи
            List<RectInt> bushes = _hedges.Where(b => b.yMax >= y - 1 && b.yMin <= y + 2).ToList();
            List<int> left = bushes.Select(b => b.xMin).Where(x => x - house.Plot.xMin is >= -reach and <= inside).ToList();
            List<int> right = bushes.Select(b => b.xMax).Where(x => house.Plot.xMax - x is >= -reach and <= inside).ToList();
            start = left.Count > 0 ? left.Min() : start;
            end = right.Count > 0 ? right.Max() : end;

            HashSet<Vector2Int> hedges = _plan.Objects.Where(o => o.Type == FurnitureType.Bush).SelectMany(o => o.Footprint.GetCells()).ToHashSet();
            // Дом у самой улицы сам закрывает участок, а во двор проходят сбоку от него
            RectInt area = house.Area;
            // Ступени выступают вперёд: забор сразу перед ними упёрся бы в крыльцо
            const int steps = 4;
            bool isAtHouse = y >= area.yMin - (isFront ? steps : narrow) && y < area.yMax + narrow;
            // Сосед уже огородил ту же межу, пусть и на клетку в стороне
            const int sameBorder = 3;
            List<FencePlan> ready = isFront ? new List<FencePlan>() : _plan.Fences.Where(f => f.Owner.Plan.IsPrivate && Mathf.Abs(f.Area.y - row) <= sameBorder).ToList();
            List<RectInt> openings = GetOpenings(house, y), runs = new();
            for (int x = start; x <= end; x++) {
                // Дорожка занимает и по клетке по бокам от калитки: на них забор
                bool isOpening = openings.Any(o => x >= o.xMin && x < o.xMax) || IsFencedByNeighbour(house, x, y) || ready.Any(f => x >= f.Area.xMin && x < f.Area.xMax), isBesideOpening = openings.Any(o => x == o.xMin - 1 || x == o.xMax);
                // Вплотную к обочине, за ларьком и остановкой забор целый, если сам на них не попал. В изгородь он упирается
                bool isBroken = x == end || isOpening || isAtHouse && x >= area.xMin - passage && x < area.xMax + passage || Enumerable.Range(row - 1, 3).Select(cy => new Vector2Int(x, cy)).Any(c => !_plan.IsFree(c) && !(isBesideOpening && _plan.Paths.Contains(c)) && !IsShedPath(c, row) && !(!isFront && c.y != row && _plan.Paths.Contains(c)) && (c.y == row || !hedges.Contains(c) && !_plan.RoadCells.Contains(c) && !_plan.Pavilions.Any(p => p.Footprint.Contains(c))));
                if (isBroken) {
                    runs.Add(new RectInt(start, row, x - start, 1));
                    start = x + 1;
                }
            }

            // Створка висит на столбах, поэтому с обеих сторон нужен забор
            const int shortest = 2;
            List<RectInt> gates = openings.Where(o => runs.Any(r => r.width >= shortest && r.xMax == o.xMin) && runs.Any(r => r.width >= shortest && r.xMin == o.xMax)).ToList();
            // Дом у самой улицы закрывает участок сам, а кусок забора между ним и изгородью остался бы обрывком
            const int stub = 9;
            foreach (RectInt run in runs.Where(r => !isAtHouse || !isFront && y > area.yMin && r.width >= stub)) {
                if (run.width >= shortest && gates.Any(g => run.xMax == g.xMin || run.xMin == g.xMax)) {
                    _plan.AddFence(new FencePlan { Area = run, Owner = house });
                } else {
                    AddFence(house, run);
                }
            }

            foreach (RectInt gate in gates) {
                AddGate(house, gate);
            }
        }

        // Дорожка соседа бывает прямо на меже: тогда забор на клетку-другую ближе к своему дому
        private int GetFreeRow(PlacedHouse house, int y) {
            const int farthest = 3;
            int inward = y == house.Plot.yMin ? 1 : -1;
            return Enumerable.Range(0, farthest + 1).Select(i => y + inward * i).OrderBy(r => Enumerable.Range(house.Plot.xMin, house.Plot.width).Count(x => _plan.Paths.Contains(new Vector2Int(x, r)) && !IsShedPath(new Vector2Int(x, r), r)) > farthest).First();
        }

        // Подход к сараю и тропинка вдоль забора его не разрывают
        private bool IsShedPath(Vector2Int cell, int y) {
            const int approach = 3;
            return _plan.Paths.Contains(cell) && !_plan.RoadCells.Contains(cell) && (cell.y != y && _shedTrails.Contains(cell) || _plan.Houses.Any(h => h.Plan.IsSheds && new RectInt(h.Area.xMin, h.Area.yMin - approach, h.Area.width, approach).Contains(cell)));
        }

        // Между участками бывает ничья полоса. Забор на ней один, у того, кто в списке раньше, а изгороди второго доходят до него
        private bool IsFencedByNeighbour(PlacedHouse house, int x, int y) {
            int up = y == house.Plot.yMin ? -1 : 1;
            if (GetGap(house, x, up) > 0) {
                return true;
            }

            // За углом своего участка забор мог бы запереть ничей кусок между двумя соседями
            bool isOutside = x < house.Plot.xMin || x >= house.Plot.xMax;
            return isOutside && y != GetFenceRow(house) && FindNeighbour(house, x, y - up, -up) is { gap: > 1 };
        }

        // Ближайший участок в этом столбце и сколько до него ничьих клеток. Пусто, если раньше дорога или край карты
        private (PlacedHouse house, int gap)? FindNeighbour(PlacedHouse house, int x, int y, int up) {
            const int widest = 12;
            for (int i = 0; i <= widest; i++) {
                Vector2Int cell = new(x, y + up * i);
                if (_plan.Houses.Find(h => h != house && h.Plan.IsPrivate && h.Plot.Contains(cell)) is { } neighbour) {
                    return (neighbour, i);
                }

                if (!_plan.Area.Contains(cell) || _plan.RoadCells.Contains(cell)) {
                    return null;
                }
            }

            return null;
        }

        // Сколько ничьих клеток от участка до соседского забора. Ноль, если соседа нет или уступает он. За краем своего участка всегда уступает этот дом
        private int GetGap(PlacedHouse house, int x, int up) {
            int edge = up > 0 ? house.Plot.yMax : house.Plot.yMin - 1;
            if (up > 0 == house.IsStreetOnNorth && house.Street is Side.North or Side.South) {
                return 0;
            }

            if (FindNeighbour(house, x, edge, up) is not var (neighbour, gap)) {
                return 0;
            }

            bool isStreet = neighbour.Street == (up > 0 ? Side.South : Side.North), isOutside = x < house.Plot.xMin || x >= house.Plot.xMax;
            return !isStreet && (isOutside || _plan.Houses.IndexOf(neighbour) < _plan.Houses.IndexOf(house)) ? gap : 0;
        }

        // Участок вместе с ничьей полосой у этого края: по ней идёт изгородь
        private RectInt GetFencedPlot(PlacedHouse house, int x) {
            RectInt plot = house.Plot;
            int column = Mathf.Clamp(x, plot.xMin, plot.xMax - 1);
            plot.SetMinMax(new Vector2Int(plot.xMin, plot.yMin - GetGap(house, column, -1)), new Vector2Int(plot.xMax, plot.yMax + GetGap(house, column, 1)));
            return plot;
        }

        // Две изгороди с ничьей полосой между ними заперли бы её: правая здесь лишняя
        private void OpenPockets() {
            int bush = FurnitureShapes.Get(FurnitureType.Bush).Width;
            HashSet<Vector2Int> extra = new();
            foreach (RectInt left in _hedges) {
                foreach (RectInt right in _hedges.Where(h => h.xMin > left.xMin + bush && h.xMin <= left.xMin + HedgeReach && Mathf.Abs(h.yMin - left.yMin) <= 1)) {
                    if (IsNobodys(left.xMax, right.xMin, left.yMin)) {
                        extra.Add(right.position);
                    }
                }
            }

            _plan.RemoveObjects(o => o.Type == FurnitureType.Bush && extra.Contains(o.Position));
            _hedges.RemoveAll(h => extra.Contains(h.position));
        }

        // Полоса между двумя столбцами не относится ни к одному участку
        private bool IsNobodys(int from, int to, int y) => Enumerable.Range(from, to - from).Select(x => new Vector2Int(x, y)).All(c => !_plan.RoadCells.Contains(c) && !_plan.Houses.Any(h => h.Plan.IsPrivate && h.Plot.Contains(c)));

        // Там, где соседский забор кончается, полосу закрывает короткая изгородь поперёк
        private void CloseGaps(PlacedHouse house) {
            RectInt plot = house.Plot;
            int bush = FurnitureShapes.Get(FurnitureType.Bush).Width;
            foreach (int up in new[] { -1, 1 }) {
                for (int x = plot.xMin + 2; x < plot.xMax - 1 - bush; x++) {
                    int before = GetGap(house, x - 1, up), after = GetGap(house, x, up);
                    if (before > 0 == after > 0) {
                        continue;
                    }

                    int gap = Mathf.Max(before, after), column = after > 0 ? x : x - bush;
                    RectInt strip = new(plot.xMin, up > 0 ? plot.yMax - 1 : plot.yMin - gap, plot.width, gap + 1);
                    List<int> rows = GetBorderRows(column, strip, new List<PlacedHouse>());
                    _plan.AddBorder(column, rows);
                    _hedges.AddRange(rows.Select(y => new RectInt(column, y, bush, FurnitureShapes.Get(FurnitureType.Bush).Depth)));
                }
            }
        }

        // Где сходятся три участка, забор соседа бывает чуть в стороне от торца изгороди: она растёт, пока в него не упрётся
        private void CloseCorners() {
            const int longest = 13;
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            HashSet<Vector2Int> solid = _plan.Fences.SelectMany(f => f.Area.GetCells()).Concat(_plan.Gates.SelectMany(g => g.Area.GetCells())).Concat(_hedges.SelectMany(h => h.GetCells())).Concat(_plan.Houses.SelectMany(h => h.Area.GetCells())).ToHashSet();
            foreach (RectInt hedge in _hedges.ToList()) {
                foreach (int up in new[] { -1, 1 }) {
                    int edge = up > 0 ? hedge.yMax : hedge.yMin - 1;
                    int gap = Enumerable.Range(0, longest).TakeWhile(i => new RectInt(hedge.xMin, edge + up * i, bush.Width, 1).GetCells().All(_plan.IsFree) && !IsSolid(edge + up * i)).Count();
                    bool isClosed = IsSolid(edge + up * gap);
                    if (!isClosed || gap < bush.Depth) {
                        continue;
                    }

                    int from = up > 0 ? edge : edge - gap + 1, middle = edge + up * gap / 2;
                    HashSet<Vector2Int> closing = new RectInt(hedge.xMin, from, bush.Width, gap).GetCells().ToHashSet();
                    // Рядом с изгородью соседа вторая заперла бы ничью полосу
                    if (IsPocket(new Vector2Int(hedge.xMin - 1, middle), solid, closing) || IsPocket(new Vector2Int(hedge.xMax, middle), solid, closing)) {
                        continue;
                    }

                    // При нечётной длине последний куст заходит на соседний
                    List<int> rows = Enumerable.Range(0, (gap + 1) / bush.Depth).Select(i => Mathf.Min(from + i * bush.Depth, from + gap - bush.Depth)).ToList();
                    _plan.AddBorder(hedge.xMin, rows);
                    _hedges.AddRange(rows.Select(y => new RectInt(hedge.xMin, y, bush.Width, bush.Depth)));
                    solid.UnionWith(closing);

                    bool IsSolid(int y) => new RectInt(hedge.xMin - 1, y, bush.Width + 2, 1).GetCells().Any(solid.Contains);
                }
            }
        }

        // С этой клетки уходить некуда: огорожено со всех сторон и меньше самого тесного двора
        private bool IsPocket(Vector2Int start, HashSet<Vector2Int> solid, HashSet<Vector2Int> closing) {
            const int smallest = 500;
            if (solid.Contains(start)) {
                return false;
            }

            HashSet<Vector2Int> seen = new() { start };
            Queue<Vector2Int> queue = new(seen);
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                if (seen.Count >= smallest || !_plan.Area.Contains(cell) || _plan.RoadCells.Contains(cell)) {
                    return false;
                }

                foreach (Vector2Int next in new[] { cell + Vector2Int.up, cell + Vector2Int.down, cell + Vector2Int.left, cell + Vector2Int.right }) {
                    if (!solid.Contains(next) && !closing.Contains(next) && seen.Add(next)) {
                        queue.Enqueue(next);
                    }
                }
            }

            return true;
        }

        // Сплошная от забора до забора, разрыв только у дорожек: любой другой читается как калитка в никуда
        private void AddBorder(PlacedHouse house, int x, int inward, List<PlacedHouse> neighbours) {
            // Обочина местами заходит на край участка: тогда вся изгородь на клетку ближе к дому, а не с дырой
            const int maxShift = 4;
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            // Межа соседа снизу или сверху уже стоит почти на этой линии — продолжаем её
            List<int> columns = _hedges.Where(h => Mathf.Abs(h.xMin - x + 1) <= maxShift && h.yMax >= house.Plot.yMin - 1 && h.yMin <= house.Plot.yMax + 1).Select(h => h.xMin)
                .Concat(new[] { x - 1, x - 1 + inward }).Distinct().ToList();
            (int column, List<int> rows) = columns.Select(c => (c, GetBorderRows(c, GetFencedPlot(house, x), neighbours))).OrderByDescending(r => r.Item2.Count).First();
            _plan.AddBorder(column, rows);
            _hedges.AddRange(rows.Select(y => new RectInt(column, y, bush.Width, bush.Depth)));
        }

        // Каждый свободный кусок закрыт целиком: при нечётной длине последний куст заходит на соседний
        private List<int> GetBorderRows(int x, RectInt plot, List<PlacedHouse> neighbours) {
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            List<int> rows = new();
            // Верхняя строка участка остаётся забору: он идёт над изгородью сплошным
            int start = plot.yMin, end = plot.yMax - 1;
            for (int y = plot.yMin; y <= end; y++) {
                int row = y;
                if (y < end && _plan.IsFree(new RectInt(x, y, bush.Width, 1)) && !neighbours.Any(h => row >= h.Plot.yMin && row < h.Plot.yMax)) {
                    continue;
                }

                for (int at = start; y - start >= bush.Depth && at < y; at += bush.Depth) {
                    rows.Add(Mathf.Min(at, y - bush.Depth));
                }

                start = y + 1;
            }

            return rows;
        }

        // Сплошная изгородь снизу вверх, изредка с проходом
        public static IEnumerable<int> GetHedge(Random random, int from, int to) {
            const int gap = 3;
            const float gapChance = 0.07f;
            int bush = FurnitureShapes.Get(FurnitureType.Bush).Depth;
            for (int y = from; y + bush <= to; y += bush) {
                if (random.Chance(gapChance)) {
                    y += gap;
                }

                if (y + bush <= to) {
                    yield return y;
                }
            }
        }

        private void AddFence(PlacedHouse house, RectInt area) {
            const int minWidth = 6, maxStep = 20;
            if (area.width <= 0 || area.width < maxStep && TryJoinFence(area)) {
                return;
            }

            if (area.width < minWidth) {
                _shortFences.Add(area);
                return;
            }

            _plan.AddFence(new FencePlan { Area = area, Owner = house });
        }

        // Граница соседей разошлась на клетку: вместо обрывка со ступенькой продолжается забор соседа
        private bool TryJoinFence(RectInt area) {
            const int reach = 2;
            foreach (FencePlan fence in _plan.Fences.Where(f => f.Owner.Plan.IsPrivate && Mathf.Abs(f.Area.y - area.y) <= 1)) {
                int fromLeft = area.xMin - fence.Area.xMax, fromRight = fence.Area.xMin - area.xMax;
                if ((fromLeft is >= 0 and <= reach || fromRight is >= 0 and <= reach) && _plan.TryExtendFence(fence, Mathf.Min(area.xMin, fence.Area.xMin), Mathf.Max(area.xMax, fence.Area.xMax))) {
                    return true;
                }
            }

            return false;
        }

        // Забор со стороны улицы, а у дома на поперечной улице — перед входом
        private static int GetFenceRow(PlacedHouse house) => house.IsStreetOnNorth ? house.Plot.yMax - 1 : house.Plot.yMin;

        private void AddFrontYard(PlacedHouse house) {
            RectInt area = house.Area;
            bool isNorth = house.IsStreetOnNorth;
            PassagePlan entrance = house.Plan.Passages.First(p => p.IsEntrance && !house.Plan.IsWorkshopEntrance(p));
            int gateStart = house.Position.x + entrance.Area.xMin - 1, gateEnd = gateStart + 4;
            int nearFence = GetFenceRow(house) + (isNorth ? -1 : 1);

            // Улица сбоку: калитка в изгороди, там, где её пересекает дорожка
            if (house.Street is Side.West or Side.East) {
                const int belowPath = 7, toHedge = 3, toBin = 2;
                bool isWest = house.Street == Side.West;
                int mailbox = isWest ? house.Plot.xMin + toHedge : house.Plot.xMax - 1 - toHedge;
                // Ниже дорожки уже участок соседа — значит, над ней
                int row = area.yMin - belowPath > house.Plot.yMin ? area.yMin - belowPath : area.yMin - 1 - _plan.GetApronDepth(house);
                TryAdd(FurnitureType.Mailbox, mailbox, row);
                if (_random.Chance(0.4f)) {
                    TryAdd(FurnitureType.GarbageBin, isWest ? mailbox + toBin : mailbox - toBin - 1, row);
                }

                AddFacade(house);
                return;
            }

            // Ящик у калитки, с той стороны, что ближе к руке. Кто-то поставил его вплотную, кто-то в шаге
            const int places = 4;
            int aside = (int)((uint)(house.Position.x * 7919 ^ house.Position.y * 104729) % places);
            int[] besideGate = _random.Chance(0.5f) ? new[] { gateStart - 1 - aside, gateEnd + aside } : new[] { gateEnd + aside, gateStart - 1 - aside };
            if (!TryAdd(FurnitureType.Mailbox, besideGate[0], nearFence)) {
                TryAdd(FurnitureType.Mailbox, besideGate[1], nearFence);
            }

            if (_random.Chance(0.4f)) {
                int inside = nearFence + (isNorth ? -2 : 1);
                TryAdd(FurnitureType.GarbageBin, _random.Chance(0.5f) ? gateEnd + 1 : gateStart - 4, inside);
            }

            // У домов напротив эту сторону закрывает сам дом
            if (!isNorth) {
                AddFacade(house);
            }
        }

        private void AddFacade(PlacedHouse house) {
            AddFlowerBeds(house);

            // Ящик у входа в мастерскую
            PassagePlan workshop = house.Plan.Passages.FirstOrDefault(p => p.IsEntrance && house.Plan.IsWorkshopEntrance(p));
            if (workshop != null && _random.Chance(0.7f)) {
                TryAdd(FurnitureType.HumanCrate, house.Position.x + workshop.Area.xMax + 1, house.Area.yMin - 1 - _plan.GetApronDepth(house));
            }
        }

        private void AddFlowerBeds(PlacedHouse house) {
            float chance = house.Yard switch { YardCharacter.Flowers => 0.9f, YardCharacter.Family => 0.4f, _ => 0f };
            foreach (WindowPlan window in house.Plan.Windows.Where(w => w.IsSeenFromOutside && w.Position.y + house.Position.y == GetFacade(house, w.Position.x))) {
                if (_random.Chance(chance)) {
                    TryAdd(FurnitureType.FlowerBed, house.Position.x + window.Position.x + _random.Range(-1, 1), house.Position.y + window.Position.y - 1 - _plan.GetApronDepth(house));
                }
            }
        }

        // Стена, которая обращена к нам: у северных домов это фасад, у южных — задняя
        private void AddNearWall(PlacedHouse house) {
            switch (house.Yard) {
                case YardCharacter.Flowers:
                    AddBench(house);
                    AddBushes(house, _random.Range(2, 3));
                    break;
                case YardCharacter.Gardener:
                    TryAddNearWall(house, FurnitureType.Woodpile);
                    TryAddNearWall(house, GetBarrelGroup());
                    AddBushes(house, 1);
                    break;
                case YardCharacter.Family:
                    AddBench(house);
                    AddBushes(house, 1);
                    break;
                case YardCharacter.Neglected:
                    AddBushes(house, 1);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(house.Yard), house.Yard, null);
            }
        }

        // Скамейка стоит под окном
        private void AddBench(PlacedHouse house) {
            FurnitureShape shape = FurnitureShapes.Get(FurnitureType.Bench);
            List<WindowPlan> windows = house.Plan.Windows.Where(w => w.Position.y + house.Position.y == GetFacade(house, w.Position.x)).ToList();
            for (int i = 0; i < Attempts && windows.Count > 0; i++) {
                WindowPlan window = _random.Pick(windows);
                int x = house.Position.x + window.Position.x + (WindowPlan.Width - shape.Width) / 2;
                if (TryAdd(FurnitureType.Bench, x, house.Position.y + window.Position.y - 1 - _plan.GetApronDepth(house))) {
                    return;
                }
            }
        }

        // Кусты у стены кучками, чуть вразнобой
        private void AddBushes(PlacedHouse house, int groups) {
            const int porchReach = 2;
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            for (int i = 0; i < groups; i++) {
                int count = _random.Range(1, 2), x = _random.Range(0, house.Plan.Size.x - bush.Width * count);
                for (int j = 0; j < count; j++) {
                    int column = x + j * bush.Width;
                    // Крыльцо шире двери на клетку с каждой стороны, и ещё клетка свободна
                    if (house.Plan.Passages.Any(p => p.IsEntrance && column < p.Area.xMax + porchReach && column + bush.Width > p.Area.xMin - porchReach)) {
                        continue;
                    }

                    // У дома на самой улице куст перекрыл бы обочину
                    int y = GetFacade(house, column) - bush.Depth - _plan.GetApronDepth(house) - _random.Range(0, 1);
                    if (y >= house.Plot.yMin && !IsNearBench(house.Position.x + column, y)) {
                        TryAdd(FurnitureType.Bush, house.Position.x + column, y);
                    }
                }
            }
        }

        private RectInt GetBackYard(PlacedHouse house) {
            RectInt plot = house.Plot;
            int bottom = house.IsStreetOnNorth ? plot.yMin + 1 : house.Area.yMax + HiddenBehindHouse + house.Lift;
            int top = house.IsStreetOnNorth ? house.Area.yMin - 2 - _plan.GetApronDepth(house) : plot.yMax - 1;
            return new RectInt(plot.xMin + 2, bottom, plot.width - 4, Mathf.Max(0, top - bottom));
        }

        private void AddBackYard(PlacedHouse house, RectInt yard) {
            switch (house.Yard) {
                case YardCharacter.Flowers:
                    if (_random.Chance(0.4f)) {
                        AddGarden(house, yard);
                    }

                    if (_random.Chance(0.5f)) {
                        AddClothesline(yard);
                    }

                    break;
                case YardCharacter.Gardener:
                    AddGarden(house, yard);
                    break;
                case YardCharacter.Family:
                    AddDogHouse(yard);
                    AddClothesline(yard);
                    break;
                case YardCharacter.Neglected:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(house.Yard), house.Yard, null);
            }
        }

        // Огород в углу участка у заднего забора, между грядками можно пройти
        private void AddGarden(PlacedHouse house, RectInt yard) {
            FurnitureShape bed = FurnitureShapes.Get(FurnitureType.VegetableBed);
            int columns = _random.Range(3, 4), stepX = bed.Width + 1, stepY = bed.Depth + 2;
            int rows = Mathf.Min(_random.Range(2, 3), yard.height / stepY);
            bool isLeft = _random.Chance(0.5f);
            List<Vector2Int> places = new();
            for (int row = 0; row < rows; row++) {
                for (int column = 0; column < columns; column++) {
                    int x = isLeft ? yard.xMin + 1 + column * stepX : yard.xMax - 1 - bed.Width - column * stepX;
                    int y = house.IsStreetOnNorth ? yard.yMin + 1 + row * stepY : yard.yMax - 1 - bed.Depth - row * stepY;
                    // За сараем грядку закрыла бы его крыша
                    RectInt area = new(x, y, bed.Width, bed.Depth);
                    if (!IsBehindRoof(area) && !IsAtWall(area) && IsFree(area)) {
                        places.Add(area.position);
                    }
                }
            }

            // Пара грядок на пустом участке выглядит забытой
            const int fewest = 4;
            places = places.GroupBy(p => p.y).Where(r => r.Count() == columns).SelectMany(r => r).ToList();
            foreach (Vector2Int place in places.Where(_ => places.Count >= fewest)) {
                TryAdd(FurnitureType.VegetableBed, place.x, place.y);
            }
        }

        // У стены сарая ходят, а перед дверью и подавно
        private bool IsAtWall(RectInt area) {
            const int gap = 3;
            return _plan.Houses.Any(h => new RectInt(h.Area.position - Vector2Int.one * gap, h.Area.size + Vector2Int.one * (2 * gap)).Overlaps(area));
        }

        // Крыша нарисована и над двором за домом, и свисает по бокам
        private bool IsBehindRoof(RectInt area) => _plan.Houses.Any(h => new RectInt(h.Drawn.xMin - 1, h.Area.yMax, h.Drawn.width + 2, h.Drawn.height - h.Area.height).Overlaps(area));

        // Тропинка шире клетки: вплотную к стене, под свесом крыши и у бампера машины ей не место
        private bool IsTight(Vector2Int cell) {
            RectInt around = new(cell.x - 1, cell.y - 1, 3, 3);
            return _plan.Houses.Any(h => new RectInt(h.Drawn.xMin - 1, h.Drawn.yMin, h.Drawn.width + 2, h.Drawn.height).Overlaps(around)) || _plan.Objects.Any(o => CityCars.IsCar(o.Type) && o.Footprint.Overlaps(around));
        }

        // От угла дома к сараю натоптано, у стены сарая бочка или дрова
        private void AddShedTrail(PlacedHouse house) {
            const int aside = 3, front = 3, belowSteps = 5, behindRoof = PlacedHouse.RoofHeight + 2, toFence = 4;
            const float half = 0.9f;
            RectInt entrance = house.Plan.Passages.First(p => p.IsEntrance && !house.Plan.IsWorkshopEntrance(p)).Area;
            // Начинается от дорожки к крыльцу: ниже ступеней, а с дальней стороны дома — там, где её уже не закрывает крыша
            int doorstep = house.Position.x + entrance.xMin, start = house.IsStreetOnNorth ? Mathf.Min(house.Area.yMax + behindRoof + house.Lift, house.Plot.yMax - toFence) : Mathf.Max(house.Area.yMin - belowSteps, house.Plot.yMin + 2);
            foreach (PlacedHouse shed in _plan.Houses.Where(h => h.Plan.IsSheds && house.Plot.Contains(h.Position))) {
                RectInt door = shed.Plan.Passages.First(p => p.IsEntrance).Area;
                Vector2Int end = new(shed.Position.x + door.xMin, Mathf.Max(shed.Area.yMin - front, house.Plot.yMin + 2));
                foreach (int x in Enumerable.Range(0, 4).SelectMany(i => new[] { house.Area.xMin - aside - i, house.Area.xMax + aside - 1 + i }).OrderBy(x => Mathf.Abs(x - end.x))) {
                    RectInt along = new() { min = new Vector2Int(x, Mathf.Min(start, end.y)), max = new Vector2Int(x + 1, Mathf.Max(start, end.y) + 1) };
                    RectInt across = new() { min = new Vector2Int(Mathf.Min(x, end.x), end.y), max = new Vector2Int(Mathf.Max(x, end.x) + 1, end.y + 1) };
                    RectInt porch = new() { min = new Vector2Int(Mathf.Min(x, doorstep), start), max = new Vector2Int(Mathf.Max(x, doorstep) + 1, start + 1) };
                    List<Vector2Int> cells = along.GetCells().Concat(across.GetCells()).Concat(porch.GetCells()).ToList();
                    if (!cells.All(c => house.Plot.Contains(c) && c.y > house.Plot.yMin && c.y < house.Plot.yMax - 1 && _plan.IsWalkable(c)) || cells.Any(IsTight)) {
                        continue;
                    }

                    // Угол срезают
                    float turn = Mathf.Min(2f, Mathf.Abs(end.x - x)), side = Mathf.Sign(end.x - x), way = Mathf.Sign(end.y - start), cut = Mathf.Min(2f, Mathf.Abs(end.y - start));
                    float corner = Mathf.Min(3f, Mathf.Abs(doorstep - x));
                    _plan.AddTrail(new List<Vector2> { new(doorstep, start), new(x + Mathf.Sign(doorstep - x) * corner, start), new(x, start + way * Mathf.Min(corner, Mathf.Abs(end.y - start) - cut)), new(x, end.y - way * cut), new(x + side * turn, end.y), end, end + Vector2.up }, half);
                    cells.AddRange(_plan.Trails[^1].GetCells().Where(_plan.IsWalkable));
                    _shedTrails.UnionWith(cells.Where(c => !_plan.Paths.Contains(c)));
                    _plan.Paths.UnionWith(cells);
                    break;
                }

                if (_random.Chance(0.6f)) {
                    TryAdd(_random.Chance(0.5f) ? FurnitureType.Barrel : FurnitureType.Woodpile, shed.Area.xMax + 1, shed.Area.yMin);
                }
            }
        }

        // Конура у изгороди
        private void AddDogHouse(RectInt yard) {
            FurnitureShape shape = FurnitureShapes.Get(FurnitureType.DogHouse);
            if (yard.height <= shape.Depth) {
                return;
            }

            int x = _random.Chance(0.5f) ? yard.xMin + 1 : yard.xMax - shape.Width - 1;
            TryAdd(FurnitureType.DogHouse, x, _random.Range(yard.yMin, yard.yMax - shape.Depth));
        }

        private void AddClothesline(RectInt yard) {
            FurnitureShape shape = FurnitureShapes.Get(FurnitureType.Clothesline);
            if (yard.width < shape.Width || yard.height < 1) {
                return;
            }

            // Бельё нарисовано выше клетки, на которой стоит: позади него ничего не должно быть
            int hidden = Mathf.CeilToInt(shape.Height);
            for (int i = 0; i < Attempts; i++) {
                Vector2Int position = new(_random.Range(yard.xMin, yard.xMax - shape.Width), _random.Range(yard.yMin, yard.yMax - 1));
                if (IsFree(new RectInt(position.x - 1, position.y, shape.Width + 2, hidden)) && !IsBehindRoof(new RectInt(position, new Vector2Int(shape.Width, 1))) && TryAdd(FurnitureType.Clothesline, position.x, position.y)) {
                    return;
                }
            }
        }

        private FurnitureType[] GetBarrelGroup() {
            return _random.Range(0, 2) switch {
                0 => new[] { FurnitureType.Barrel },
                1 => new[] { FurnitureType.Barrel, FurnitureType.HumanCrate },
                _ => new[] { FurnitureType.HumanCrate, FurnitureType.Barrel }
            };
        }

        // Ставит вещи вплотную друг к другу, но в клетке от крыльца и других вещей. Окна они не закрывают
        // Крыльцо и проход к нему свободны
        private const int DoorGap = 2;

        private void TryAddNearWall(PlacedHouse house, params FurnitureType[] group) {
            int width = group.Sum(t => FurnitureShapes.Get(t).Width), apron = _plan.GetApronDepth(house);
            for (int i = 0; i < Attempts; i++) {
                int x = _random.Range(0, house.Plan.Size.x - width);
                int wall = GetFacade(house, x);
                bool isStraight = GetFacade(house, x + width - 1) == wall;
                bool isUnderWindow = house.Plan.Windows.Any(w => w.Position.x < x + width && x < w.Position.x + WindowPlan.Width && w.Position.y + house.Position.y == wall);
                bool isByDoor = house.Plan.Passages.Any(p => p.IsEntrance && p.Area.xMin - DoorGap < x + width && x < p.Area.xMax + DoorGap && p.Area.y + house.Position.y == wall);
                if (!isStraight || isUnderWindow || isByDoor || !IsFree(new RectInt(house.Position.x + x - 1, wall - 1 - apron, width + 2, 1))) {
                    continue;
                }

                int start = house.Position.x + x;
                foreach (FurnitureType type in group) {
                    TryAdd(type, start, wall - 1 - apron);
                    start += FurnitureShapes.Get(type).Width;
                }

                return;
            }
        }

        // Ряд, в котором стоит обращённая к нам стена над этим столбцом: пристройка может быть короче дома
        private static int GetFacade(PlacedHouse house, int x) {
            RectInt block = house.Plan.GetBlocks().First(b => b.xMin <= x && x < b.xMax);
            return house.Position.y + block.yMin;
        }

        private bool IsFree(RectInt area) => _plan.IsFree(area);

        private bool TryAdd(FurnitureType type, int x, int y, int view = 0) => TryAdd(type, x, y, view, IsFree);

        // Лавка у тамбура стоит прямо на отмостке
        private void TryAddOnApron(FurnitureType type, int x, int y) => TryAdd(type, x, y, 0, a => a.GetCells().All(c => _plan.IsFree(c) || _plan.ApronCells.Contains(c) && _plan.IsWalkable(c) && !_plan.Paths.Contains(c)));

        private bool TryAdd(FurnitureType type, int x, int y, int view, Func<RectInt, bool> isFree) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y), View = view };
            if (!isFree(item.Footprint) || IsBehindRoof(item.Footprint) || _plan.IsTouchingPavilion(item.Drawn) || type == FurnitureType.Bush && _plan.IsBreakingHedge(item.Position)) {
                return false;
            }

            _plan.AddObject(item);
            return true;
        }
    }
}
