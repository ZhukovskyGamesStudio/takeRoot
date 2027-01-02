using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Квартал складывается из дворов: одинаковые дома рядами по краю, внутри общий проезд мимо всех подъездов и зелёная середина
    public class CityCourtPlanner {
        // От домов до края свободной земли. Обочина улицы в неё не входит
        private const int Margin = 2;
        private const int RowGap = 5, MaxRowGap = 9, TightGap = 2;

        // Пятиэтажки часто сходятся углами почти вплотную: между ними только тропа
        private const int CornerGap = 2;

        // На столько метров каждый второй одинаковый дом стоит дальше от улицы
        private const int MinShift = 5, MaxShift = 6;
        private const GroundFlags Solid = GroundFlags.Building | GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Reserved | GroundFlags.Street;

        // Перед подъездами проходит проезд, даже если впереди стоит другой дом
        private const int FrontZone = 11;

        // Столько метров нарисованных верхних этажей может закрывать обочину улицы за домом
        private const int VergeBehind = 2;

        // Середина проезда: от фасада и от середины дома, стоящего торцом к нам
        private const int DriveDistance = 5;
        private const float SideDriveDistance = 15.25f, DriveWidth = 6f, TurnRadius = 3.5f;

        // Между боковым домом и рядом у улицы выезжают из двора
        private const int ExitGap = 14;
        private const int MaxExit = 70;

        // Ближе к чужому фасаду проезд не подходит. Свой в пяти метрах, а карта города мерит клетками по два
        private const float ToFacade = 3.9f;
        private const float MaxCover = 0.27f;
        private const int MaxEndOnStoreys = 5, Styles = 60;

        private readonly Random _random;
        private readonly CityPlan _plan;
        private readonly CityRegion _region;
        private readonly BlockKind _block;
        private readonly System.Func<int> _chooseStoreys;
        private readonly Vector2Int _start;
        private readonly int _width, _height;
        private readonly bool[] _taken;
        private readonly int[] _sums;
        private readonly List<CourtHouse> _houses = new();
        private readonly CityRoadMap _roads, _dirt;
        private int _style;

        // Дома двора стоят почти сплошной стеной или с просветами
        private int _gap = RowGap;

        private bool IsOld => _block is BlockKind.OldCenter or BlockKind.LowRise;

        public CityCourtPlanner(Random random, CityPlan plan, CityRegion region, BlockKind block, System.Func<int> chooseStoreys) {
            const GroundFlags blockers = GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Street | GroundFlags.Reserved | GroundFlags.Building;
            _random = random;
            _plan = plan;
            _region = region;
            _block = block;
            _chooseStoreys = chooseStoreys;
            _roads = new CityRoadMap(plan);
            _dirt = new CityRoadMap(plan.Area);
            foreach (CityStreet street in plan.Streets.Where(s => s.IsDirt)) {
                _dirt.Add(street.Points);
            }

            _start = Vector2Int.FloorToInt(region.Min / CityGround.CellSize);
            Vector2Int size = Vector2Int.CeilToInt(region.Max / CityGround.CellSize) - _start + Vector2Int.one;
            _width = size.x;
            _height = size.y;
            _taken = new bool[_width * _height];
            _sums = new int[(_width + 1) * (_height + 1)];
            for (int y = 0; y < _height; y++) {
                for (int x = 0; x < _width; x++) {
                    Vector2 point = ((Vector2)_start + new Vector2(x + 0.5f, y + 0.5f)) * CityGround.CellSize;
                    _taken[y * _width + x] = plan.Ground.GetRegion(point) != region.Id || plan.Ground.Has(point, blockers);
                }
            }

            UpdateSums();
        }

        public List<CourtHouse> Plan() {
            AddComb();
            // Двор, для которого места уже нет, становится меньше, а в тесном месте остаётся угол из ряда и одного бокового дома
            for (int fails = 0; fails < 3;) {
                CourtSize size = GetSize(fails == 0 ? _chooseStoreys() : GetSpareStoreys());
                if (fails == 2) {
                    int side = size.Depth + size.CornerGap;
                    size.IsCorner = true;
                    size.Min = new Vector2Int(size.Unit * size.MinUnits + 1 + side, CourtSize.EndOnUnit * 2 + 1);
                    size.Max = new Vector2Int(size.Unit * size.MaxUnits + 1 + side, CourtSize.EndOnUnit * 3 + 1);
                }

                _style = _random.Range(0, Styles - 1);
                _gap = size.Storeys > 3 && _random.Chance(0.65f) ? TightGap : RowGap;
                if (FindPlace(size.Min, size.Max, size.Storeys) is { } place) {
                    AddCourt(place, size);
                } else {
                    fails++;
                }
            }

            _gap = RowGap;
            FillRest();
            JoinDrives();
            return _houses;
        }

        // Гребёнка: одинаковые пятиэтажки стоят торцом к улице через тридцать метров, у каждой свой проезд
        private void AddComb() {
            const int storeys = 5, minCount = 4, maxCount = 6, minGap = 25, maxGap = 30;
            const float chance = 0.45f;
            if (IsOld || !_random.Chance(chance)) {
                return;
            }

            CourtSize size = GetSize(storeys);
            int length = CourtSize.EndOnUnit * _random.Range(2, 3) + 1, step = size.Depth + _random.Range(minGap, maxGap);
            for (int count = maxCount; count >= minCount; count--) {
                Vector2Int area = new((count - 1) * step + size.Depth + Mathf.CeilToInt(SideDriveDistance), length);
                if (FindPlace(area, area, storeys) is not { } place) {
                    continue;
                }

                _style = _random.Range(0, Styles - 1);
                for (int x = place.xMin, i = 0; x + size.Depth <= place.xMax; x += step, i++) {
                    RectInt house = new(x, place.yMin, size.Depth, length);
                    if (i % 2 == 1 && _random.Range(MinShift, MaxShift) is var shift && IsFreeBehind(house, shift, size.Overhang)) {
                        house.y += shift;
                    }

                    Vector2 top = new(x + size.Depth / 2f + SideDriveDistance, house.yMax), bottom = new(top.x, place.yMin);
                    if (IsAtEdge(x) || !TryAddExit(new[] { (top, bottom, Vector2.down), (bottom, top, Vector2.up) })) {
                        continue;
                    }

                    Build(new CourtHouse { Area = house, Storeys = storeys, Style = _style, Yard = Side.East });
                }

                Take(place, size.Overhang);
                return;
            }
        }

        // Конец проезда, рядом с которым позже провели другой, дотягивается до него: тупиков в паре метров от дороги не бывает
        private void JoinDrives() {
            const float reach = 26f, joined = 1.5f;
            foreach (CityDrive drive in _plan.Drives) {
                foreach (bool isStart in new[] { true, false }) {
                    Vector2 end = isStart ? drive.Points[0] : drive.Points[^1], way = (end - (isStart ? drive.Points[1] : drive.Points[^2])).normalized;
                    bool isJoined = _roads.IsNear(end, joined, drive.Points);
                    if (isJoined || FindStreet(end + way * (DriveWidth / 2f + 1f), way, drive.Points) is not { } exit || (exit - end).magnitude > reach) {
                        continue;
                    }

                    drive.Points.Insert(isStart ? 0 : drive.Points.Count, exit);
                    _roads.Add(drive.Points);
                    _plan.Ground.DrawLine(new List<Vector2> { end, exit }, DriveWidth, GroundFlags.Street);
                }
            }
        }

        // Для тесных мест: в посёлке при заводе двухэтажки, дальше от него дома выше
        private int GetSpareStoreys() => _block switch {
            BlockKind.LowRise => _random.Chance(0.75f) ? 2 : 3,
            BlockKind.OldCenter => _random.Chance(0.7f) ? _random.Range(2, 3) : 5,
            BlockKind.Panel => _random.Chance(0.85f) ? 9 : 5,
            _ => _random.Chance(0.85f) ? 9 : 5
        };

        // В обрезках между дворами дома стоят одним рядом, а где не помещается ряд, там точечный дом в один подъезд
        private void FillRest() {
            for (int fails = 0; fails < 4 && _houses.Sum(h => h.Area.width * h.Area.height) < _region.Hectares * 10000f * MaxCover;) {
                // Последними встают дома пониже: верх девятиэтажки закрывает много земли за ней, и в узкое место она не входит
                CourtSize size = GetSize(fails == 3 ? Mathf.Min(GetSpareStoreys(), MaxEndOnStoreys) : GetSpareStoreys());
                // Среди девятиэтажек сначала точечная башня, а уже потом дом пониже
                int tower = IsOld ? 2 : 1;
                bool isRow = fails != 3 - tower;
                if (fails == tower || fails == 3) {
                    size.MinUnits = 1;
                }

                size = isRow ? size : GetSideSize(size);
                _style = _random.Range(0, Styles - 1);
                Vector2Int min = isRow ? new Vector2Int(size.Unit * size.MinUnits + 1, size.Depth) : new Vector2Int(size.Depth, CourtSize.EndOnUnit + 1);
                Vector2Int max = isRow ? new Vector2Int(130, size.Depth) : new Vector2Int(size.Depth, CourtSize.EndOnUnit * 3 + 1);
                if (FindPlace(min, max, size.Storeys) is not { } place) {
                    fails++;
                    continue;
                }

                // Туда, откуда не выехать, дом не ставят
                if (isRow && TryConnectRow(place)) {
                    AddRow(place.xMin, place.xMax, place.yMin, size, true);
                } else if (!isRow && TryConnectColumn(place) is { } yard) {
                    AddColumn(place.xMin, place.yMin, place.yMax, size, yard);
                }

                Take(place, size.Overhang);
            }
        }

        private CourtSize GetSize(int storeys) => storeys switch {
            <= 3 => new CourtSize { Storeys = storeys, Unit = 17, MinUnits = 2, MaxUnits = 3, Depth = 14, MaxColumn = 2, Min = new Vector2Int(75, 62), Max = new Vector2Int(112, 78) },
            <= 5 => new CourtSize { Storeys = storeys, Unit = 25, MinUnits = 2, MaxUnits = 4, Depth = 14, MaxColumn = 3, Min = new Vector2Int(95, 76), Max = new Vector2Int(140, 96) },
            _ => new CourtSize { Storeys = storeys, Unit = 25, MinUnits = 2, MaxUnits = 3, Depth = 14, MaxColumn = 3, Min = new Vector2Int(80, 90), Max = new Vector2Int(125, 100) }
        };

        // Девятиэтажки стоят только длинной стороной к нам, по бокам от них дома пониже
        private CourtSize GetSideSize(CourtSize size) => size.Storeys > MaxEndOnStoreys ? GetSize(MaxEndOnStoreys) : size;

        // Самый большой свободный прямоугольник. Ряд, который разрезала бы граница клетки, хуже: в такую клетку не войти
        private RectInt? FindPlace(Vector2Int min, Vector2Int max, int storeys) {
            const int cell = CityGround.CellSize, step = 2, sizeStep = 6;
            const float cutPenalty = 0.6f;
            bool isColumn = max.x < min.y;
            int overhang = CourtSize.GetOverhang(storeys), top = Mathf.Max(Margin, overhang - VergeBehind);
            RectInt? best = null;
            float bestScore = 0f;
            int[] runs = new int[_height];
            for (int height = min.y; height <= max.y; height += sizeStep) {
                System.Array.Clear(runs, 0, runs.Length);
                for (int width = min.x; width <= max.x; width += sizeStep) {
                    if (width * height * 1.1f <= bestScore) {
                        continue;
                    }

                    int columns = Mathf.CeilToInt((width + 2 * Margin) / (float)cell), rows = Mathf.CeilToInt((height + Margin + top) / (float)cell);
                    for (int y = 0; y + rows <= _height; y += step) {
                        int bottom = (_start.y + y) * cell + Margin;
                        float score = width * height;
                        score *= IsCut(bottom, overhang) ? cutPenalty : 1f;
                        score *= height > 20 && IsCut(bottom + height - 14, overhang) ? cutPenalty : 1f;
                        if (score * 1.1f <= bestScore) {
                            continue;
                        }

                        // Ноль — ещё не считали
                        if (runs[y] == 0) {
                            runs[y] = GetLongestRun(y, rows) + 1;
                        }

                        if (runs[y] <= columns) {
                            continue;
                        }

                        for (int x = 0; x + columns <= _width; x += step) {
                            if (!IsFree(x, y, columns, rows)) {
                                continue;
                            }

                            int left = (_start.x + x) * cell + Margin;
                            if (isColumn && IsCrowded(new RectInt(left, bottom, width, height), storeys)) {
                                continue;
                            }

                            float current = score * _random.Range(1f, 1.1f) * (IsAtEdge(left) || IsAtEdge(left + width - 14) ? cutPenalty : 1f);
                            if (current > bestScore) {
                                bestScore = current;
                                best = new RectInt((_start.x + x) * cell + Margin, bottom, width, height);
                            }
                        }
                    }
                }
            }

            return best;
        }

        private static bool IsCut(int bottom, int overhang) => bottom / CityCells.Size != (bottom + 14 + overhang) / CityCells.Size;

        // Боковой дом на границе клетки в неё не поместится
        private static bool IsAtEdge(int left) => (left - 5) / CityCells.Size != (left + 19) / CityCells.Size;

        // Окна в окна дома не ставят: между длинными сторонами остаётся место на проезд и деревья
        private bool IsCrowded(RectInt column, int storeys) {
            foreach (CourtHouse house in _houses.Where(h => h.Area.height > h.Area.width)) {
                int gap = Mathf.Max(storeys, house.Storeys) > 3 ? 18 : 11;
                // Верхние этажи нарисованы поверх земли за домом и сближают дома на экране
                int above = CourtSize.GetOverhang(house.Storeys), below = CourtSize.GetOverhang(storeys);
                if (new RectInt(house.Area.xMin - gap, house.Area.yMin - below, house.Area.width + 2 * gap, house.Area.height + below + above).Overlaps(column)) {
                    return true;
                }
            }

            return false;
        }

        private void AddCourt(RectInt place, CourtSize size) {
            bool isBoth = !size.IsCorner && _random.Chance(size.Storeys > MaxEndOnStoreys ? 0.6f : 0.85f), hasWest = isBoth || _random.Chance(0.5f), hasEast = isBoth || !hasWest;
            bool hasSouth = !size.IsCorner && _random.Chance(0.92f);
            int north = place.yMax - size.Depth;
            // Боковые дома помещаются под задним рядом, тогда угол двора закрыт, иначе стоят с ним вровень
            CourtSize side = GetSideSize(size);
            int below = north - side.Overhang - RowGap;
            bool isUnder = !size.IsCorner && below - place.yMin >= CourtSize.EndOnUnit * (size.Storeys > 3 ? 2 : 1) + 1;
            int flank = size.Depth + size.CornerGap, westFlank = hasWest && !isUnder ? flank : 0, eastFlank = hasEast && !isUnder ? flank : 0;
            // Лишняя ширина двору не нужна: торцы в ряду стоят почти вплотную
            (int length, int count) = FitRow(place.width - westFlank - eastFlank, size);
            int built = _houses.Count;
            if (count > 0) {
                int spare = place.width - westFlank - eastFlank - count * length - (count - 1) * _gap;
                RectInt first = new(place.xMin, place.yMin, place.width - spare, place.height), second = new(place.xMin + spare, place.yMin, first.width, place.height);
                place = _random.Chance(0.5f) ? CountAtEdge(first) <= CountAtEdge(second) ? first : second : CountAtEdge(second) <= CountAtEdge(first) ? second : first;
                AddHouses(place.xMin + westFlank, north, length, count, _gap, size, false);
            }

            int front = GetFront(built, north), sideTop = isUnder ? below : place.yMax;
            hasWest &= !IsAtEdge(place.xMin) && !IsCrowded(new RectInt(place.xMin, place.yMin, size.Depth, sideTop - place.yMin), side.Storeys);
            hasEast &= !IsAtEdge(place.xMax - size.Depth) && !IsCrowded(new RectInt(place.xMax - size.Depth, place.yMin, size.Depth, sideTop - place.yMin), side.Storeys);
            int CountAtEdge(RectInt court) => (hasWest && IsAtEdge(court.xMin) ? 1 : 0) + (hasEast && IsAtEdge(court.xMax - size.Depth) ? 1 : 0);

            if (hasWest) {
                AddColumn(place.xMin, place.yMin, sideTop, side, Side.East);
            }

            if (hasEast) {
                AddColumn(place.xMax - size.Depth, place.yMin, sideTop, side, Side.West);
            }

            int left = place.xMin + (hasWest ? size.Depth + ExitGap : 0), right = place.xMax - (hasEast ? size.Depth + ExitGap : 0);
            built = _houses.Count;
            bool isSouthBuilt = hasSouth && AddRow(left, right, place.yMin, size, true);
            if (isSouthBuilt) {
                TryConnectRow(new RectInt(left, GetFront(built, place.yMin), right - left, size.Depth));
            }

            float y = front - DriveDistance, west = place.xMin + size.Depth / 2f + SideDriveDistance, east = place.xMax - size.Depth / 2f - SideDriveDistance;
            AddDrive(hasWest ? west : null, hasEast ? east : null, y, place, size);
            Take(place, size.Overhang);
        }

        // Дома у границы клетки уже отошли от неё, и проезд у подъездов прокладывают от их настоящих стен
        private int GetFront(int firstBuilt, int planned) => _houses.Skip(firstBuilt).Select(h => h.Area.yMin).DefaultIfEmpty(planned).Min();

        // Дома одной длины в одну линию, крайние стоят на углах
        private bool AddRow(int from, int to, int y, CourtSize size, bool isAtStreet) {
            (int length, int count) = FitRow(to - from, size);
            if (count == 0) {
                return false;
            }

            int spare = to - from - count * length, gap = count > 1 ? Mathf.Min(spare / (count - 1), _gap == TightGap ? TightGap : MaxRowGap) : 0;
            AddHouses(from + (spare - gap * (count - 1)) / 2, y, length, count, gap, size, isAtStreet);
            return true;
        }

        private (int length, int count) FitRow(int width, CourtSize size) {
            int length = 0, count = 0;
            float best = 0f;
            for (int units = size.MinUnits; units <= size.MaxUnits; units++) {
                int current = units * size.Unit + 1, fits = (width + _gap) / (current + _gap);
                float fill = fits * current * _random.Range(0.9f, 1f);
                if (fits > 0 && fill > best) {
                    (length, count, best) = (current, fits, fill);
                }
            }

            return (length, count);
        }

        private void AddHouses(int start, int y, int length, int count, int gap, CourtSize size, bool isAtStreet) {
            for (int i = 0; i < count; i++) {
                RectInt area = new(start + i * (length + gap), y, length, size.Depth);
                // Одинаковые дома не стоят по линейке: каждый второй отступил назад
                if (i % 2 == 1 && _random.Range(MinShift, MaxShift) is var shift && CanShift(area, shift, size.Overhang)) {
                    area.y += shift;
                }

                Build(new CourtHouse { Area = area, Storeys = size.Storeys, Style = _style, IsAtStreet = isAtStreet });
            }
        }

        // Дом, который разрезала бы граница клетки, чуть отходит от неё, становится ниже или делится на два
        private void Build(CourtHouse house) {
            const int maxMove = 9, front = 7;
            bool isEndOn = house.Area.height > house.Area.width;
            int[] heights = new[] { house.Storeys, MaxEndOnStoreys }.Where(s => s <= house.Storeys).Distinct().ToArray();
            // Сначала так, чтобы дорожка и проезд у подъездов попали в ту же клетку, если не вышло — вплотную к границе
            foreach ((int storeys, int toBorder) in heights.SelectMany(s => isEndOn ? new[] { (s, CityCellFitter.Margin) } : new[] { (s, front), (s, CityCellFitter.Margin) })) {
                int overhang = CourtSize.GetOverhang(storeys), unit = isEndOn ? CourtSize.EndOnUnit : GetSize(storeys).Unit;
                RectInt area = house.Area;
                Vector2Int shift = CityCellFitter.GetShift(area, overhang, toBorder);
                int across = isEndOn ? shift.x : shift.y;
                if (Mathf.Abs(across) > maxMove || across != 0 && !CanMove(area, isEndOn ? new Vector2Int(across, 0) : new Vector2Int(0, across), overhang)) {
                    continue;
                }

                area.position += isEndOn ? new Vector2Int(across, 0) : new Vector2Int(0, across);
                List<RectInt> parts = isEndOn ? CityCellFitter.SplitEndOn(area, unit, 1, overhang) : CityCellFitter.Split(area, unit, 1);
                foreach (RectInt part in parts) {
                    _houses.Add(new CourtHouse { Area = part, Storeys = storeys, Style = house.Style, Yard = house.Yard, IsAtStreet = house.IsAtStreet });
                    _plan.Ground.DrawRect(part, GroundFlags.Building);
                }

                if (parts.Count > 0) {
                    return;
                }
            }
        }

        // Полоса, в которую сдвигается дом, пуста, и перед подъездами остаётся проезд
        private bool CanMove(RectInt area, Vector2Int shift, int overhang) {
            RectInt moved = new(area.position + shift, area.size);
            const int front = 6;
            RectInt wide = new(moved.xMin, moved.yMin - (area.height > area.width ? 0 : front), moved.width, moved.height + (area.height > area.width ? 0 : front));
            return _plan.Ground.IsFree(wide, Solid, _region.Id) && !_houses.Any(h => new RectInt(h.Area.position, h.Area.size + Vector2Int.up * CourtSize.GetOverhang(h.Storeys)).Overlaps(new RectInt(moved.position, moved.size + Vector2Int.up * overhang)));
        }

        // Сзади свободно, а улица остаётся у подъездов
        private bool CanShift(RectInt area, int shift, int overhang) {
            const int maxToStreet = 11, far = 16;
            int toStreet = Enumerable.Range(1, far).FirstOrDefault(i => _plan.Ground.Has(new Vector2(area.center.x, area.yMin - i), GroundFlags.Street));
            return toStreet + shift <= maxToStreet && IsFreeBehind(area, shift, overhang);
        }

        private bool IsFreeBehind(RectInt area, int shift, int overhang) {
            const int aside = 2;
            RectInt behind = new(area.xMin - aside, area.yMax + 1, area.width + 2 * aside, shift + overhang);
            return _plan.Ground.IsFree(behind, Solid, _region.Id) && !_houses.Any(h => h.Area.yMin > area.yMin && h.Area.Overlaps(behind));
        }

        // Дома торцом к нам друг за другом. Верх переднего закрывает землю до следующего
        private void AddColumn(int x, int from, int to, CourtSize size, Side? yard) {
            int gap = size.Overhang + RowGap;
            while (!IsAtEdge(x)) {
                int units = Mathf.Min((to - from - 1) / CourtSize.EndOnUnit, size.MaxColumn);
                if (units <= 0) {
                    return;
                }

                int length = units * CourtSize.EndOnUnit + 1;
                Build(new CourtHouse { Area = new RectInt(x, from, size.Depth, length), Storeys = size.Storeys, Style = _style, Yard = yard, IsAtStreet = !yard.HasValue });
                from += length + gap;
            }
        }

        // Буквой П вдоль боковых домов и заднего ряда. Где боковых нет, выезжает прямо
        private void AddDrive(float? west, float? east, float y, RectInt place, CourtSize size) {
            List<Vector2> points = new();
            Vector2 left = west.HasValue ? new Vector2(west.Value, place.yMin) : new Vector2(place.xMin, y);
            Vector2 right = east.HasValue ? new Vector2(east.Value, place.yMin) : new Vector2(place.xMax, y);
            points.Add(FindStreet(left, west.HasValue ? Vector2.down : Vector2.left) ?? left);
            if (west.HasValue) {
                points.AddRange(GetTurn(new Vector2(west.Value, y), Vector2.up, Vector2.right));
            }

            if (east.HasValue) {
                points.AddRange(GetTurn(new Vector2(east.Value, y), Vector2.right, Vector2.down));
            }

            points.Add(FindStreet(right, east.HasValue ? Vector2.down : Vector2.right) ?? right);
            AddDrive(points);
        }

        private void AddDrive(List<Vector2> points) {
            _plan.Drives.Add(new CityDrive { Points = points });
            _roads.Add(points);
            _plan.Ground.DrawLine(points, DriveWidth, GroundFlags.Street);
        }

        // Проезд перед подъездами: вбок до улицы, а если не выйти, то до угла дома и вниз
        private bool TryConnectRow(RectInt row) {
            float y = row.yMin - DriveDistance;
            if (IsStreetBeside(new Vector2(row.xMin, row.yMin), new Vector2(row.xMax, row.yMin), Vector2.down)) {
                return true;
            }

            Vector2 left = new(row.xMin, y), right = new(row.xMax, y);
            return TryAddExit(new[] { (right, left, Vector2.left), (left, right, Vector2.right), (left, right, Vector2.down), (right, left, Vector2.down) });
        }

        // null — выехать некуда ни с одной стороны
        private Side? TryConnectColumn(RectInt column) {
            Side[] sides = _random.Chance(0.5f) ? new[] { Side.East, Side.West } : new[] { Side.West, Side.East };
            foreach (Side side in sides) {
                float outside = side == Side.West ? -1f : 1f, wall = side == Side.West ? column.xMin : column.xMax, x = column.center.x + outside * SideDriveDistance;
                if (IsStreetBeside(new Vector2(wall, column.yMin), new Vector2(wall, column.yMax), Vector2.right * outside)) {
                    return side;
                }

                Vector2 bottom = new(x, column.yMin), top = new(x, column.yMax);
                if (TryAddExit(new[] { (top, bottom, Vector2.down), (bottom, top, Vector2.up), (top, bottom, Vector2.right * outside), (bottom, top, Vector2.right * outside) })) {
                    return side;
                }
            }

            return null;
        }

        // Улица или чужой проезд идёт вдоль всего дома
        private bool IsStreetBeside(Vector2 from, Vector2 to, Vector2 outside) {
            const float step = 8f;
            const int near = 3, far = 16;
            int count = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / step));
            return Enumerable.Range(0, count).Select(i => Vector2.Lerp(from, to, (i + 0.5f) / count)).All(p => Enumerable.Range(near, far - near + 1).Any(d => _plan.Ground.Has(p + outside * d, GroundFlags.Street)));
        }

        // Самый короткий выезд: вдоль дома от начала до конца и дальше в указанную сторону
        private bool TryAddExit((Vector2 from, Vector2 to, Vector2 way)[] variants) {
            const float crowded = 50f;
            List<Vector2> best = null;
            float bestLength = float.MaxValue;
            foreach ((Vector2 from, Vector2 to, Vector2 way) in variants) {
                Vector2 along = (to - from).normalized;
                if (!IsPassable(from, to) || FindStreet(to, way) is not { } exit) {
                    continue;
                }

                List<Vector2> points = new() { from };
                if (way == along) {
                    points.Add(exit);
                } else if ((exit - to).magnitude > TurnRadius) {
                    points.AddRange(GetTurn(to, along, way));
                    points.Add(exit);
                } else {
                    continue;
                }

                float length = CityCurve.GetLength(points) + (_roads.IsNearJunction(exit) ? crowded : 0f);
                if (length < bestLength) {
                    (best, bestLength) = (points, length);
                }
            }

            if (best == null) {
                return false;
            }

            AddDrive(best);
            return true;
        }

        private bool IsPassable(Vector2 from, Vector2 to) {
            Vector2 aside = Vector2.Perpendicular((to - from).normalized) * ToFacade;
            int steps = Mathf.CeilToInt((to - from).magnitude);
            for (int i = 0; i <= steps; i++) {
                if (IsBlocked(Vector2.Lerp(from, to, i / (float)Mathf.Max(1, steps)), aside)) {
                    return false;
                }
            }

            return true;
        }

        private bool IsBlocked(Vector2 point, Vector2 aside) {
            const GroundFlags blockers = GroundFlags.Building | GroundFlags.Water | GroundFlags.Track | GroundFlags.Reserved;
            return _plan.Ground.Has(point - aside, blockers) || _plan.Ground.Has(point, blockers) || _plan.Ground.Has(point + aside, blockers);
        }

        private static IEnumerable<Vector2> GetTurn(Vector2 corner, Vector2 from, Vector2 to) {
            const int parts = 8;
            Vector2 center = corner + (to - from) * TurnRadius;
            for (int i = 0; i <= parts; i++) {
                float angle = Mathf.PI / 2f * i / parts;
                yield return center - to * (TurnRadius * Mathf.Cos(angle)) + from * (TurnRadius * Mathf.Sin(angle));
            }
        }

        // До середины улицы, а асфальт до грунтовки только дотягивается. null — выезда нет
        private Vector2? FindStreet(Vector2 from, Vector2 step, List<Vector2> except = null) {
            const float reach = 0.8f, dirtReach = 3.35f;
            Vector2 aside = Vector2.Perpendicular(step) * ToFacade;
            for (int i = 0; i <= MaxExit; i++) {
                Vector2 point = from + step * i;
                if (IsBlocked(point, aside)) {
                    return null;
                }

                if (_plan.Ground.Has(point, GroundFlags.Street) && (_roads.IsNear(point, reach, except) || _dirt.IsNear(point, dirtReach))) {
                    return point;
                }
            }

            return null;
        }

        private void Take(RectInt place, int overhang) {
            const int cell = CityGround.CellSize, side = RowGap - Margin;
            int left = Mathf.Max(0, (place.xMin - side) / cell - _start.x), right = Mathf.Min(_width - 1, (place.xMax + side) / cell - _start.x);
            int bottom = Mathf.Max(0, (place.yMin - FrontZone) / cell - _start.y), top = Mathf.Min(_height - 1, (place.yMax + overhang + FrontZone - VergeBehind) / cell - _start.y);
            for (int y = bottom; y <= top; y++) {
                for (int x = left; x <= right; x++) {
                    _taken[y * _width + x] = true;
                }
            }

            // Проезд мог уйти за пределы двора
            for (int y = 0; y < _height; y++) {
                for (int x = 0; x < _width; x++) {
                    _taken[y * _width + x] |= _plan.Ground.HasCell(_start.x + x, _start.y + y, GroundFlags.Street);
                }
            }

            UpdateSums();
        }

        private void UpdateSums() {
            int stride = _width + 1;
            for (int y = 0; y < _height; y++) {
                int row = 0;
                for (int x = 0; x < _width; x++) {
                    row += _taken[y * _width + x] ? 1 : 0;
                    _sums[(y + 1) * stride + x + 1] = _sums[y * stride + x + 1] + row;
                }
            }
        }

        // Сколько свободных столбцов подряд помещается в полосе такой высоты
        private int GetLongestRun(int y, int rows) {
            int below = y * (_width + 1), above = (y + rows) * (_width + 1), start = 0, longest = 0;
            for (int x = 1; x <= _width; x++) {
                if (_sums[above + x] - _sums[below + x] != _sums[above + start] - _sums[below + start]) {
                    start = x;
                } else if (x - start > longest) {
                    longest = x - start;
                }
            }

            return longest;
        }

        private bool IsFree(int x, int y, int width, int height) {
            int stride = _width + 1;
            return _sums[(y + height) * stride + x + width] - _sums[y * stride + x + width] - _sums[(y + height) * stride + x] + _sums[y * stride + x] == 0;
        }

        private class CourtSize {
            // Секция дома, стоящего торцом к нам
            public const int EndOnUnit = 25;
            public bool IsCorner;
            public int Storeys, Unit, MinUnits, MaxUnits, Depth, MaxColumn;
            public Vector2Int Min, Max;
            public int Overhang => GetOverhang(Storeys);
            public int CornerGap => Storeys > 3 ? CityCourtPlanner.CornerGap : RowGap;

            public static int GetOverhang(int storeys) => CityCells.GetOverhang(storeys);
        }
    }

    public class CourtHouse {
        public RectInt Area;
        public int Storeys, Style;

        // С какой стороны двор у дома, стоящего торцом к нам
        public Side? Yard;
        public bool IsAtStreet;
    }
}
