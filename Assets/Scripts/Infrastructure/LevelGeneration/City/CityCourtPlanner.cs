using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Квартал складывается из дворов: одинаковые дома рядами по краю, внутри общий проезд мимо всех подъездов, сараи и пустая середина
    public class CityCourtPlanner {
        // От домов до края свободной земли. Обочина улицы в неё не входит
        private const int Margin = 2;
        private const int RowGap = 5, MaxRowGap = 9;

        // Пятиэтажки часто сходятся углами почти вплотную: между ними только тропа
        private const int CornerGap = 2;

        // Перед подъездами проходит проезд, даже если впереди стоит другой дом
        private const int FrontZone = 11;

        // Столько метров нарисованных верхних этажей может закрывать обочину улицы за домом
        private const int VergeBehind = 4;

        // Середина проезда: от фасада и от середины дома, стоящего торцом к нам
        private const int DriveDistance = 5;
        private const float SideDriveDistance = 15.25f, DriveWidth = 6f, TurnRadius = 3.5f;

        // Между боковым домом и рядом у улицы выезжают из двора
        private const int ExitGap = 14;
        private const int MaxExit = 70;

        // Ближе к чужому фасаду проезд не подходит. Свой в пяти метрах, а карта города мерит клетками по два
        private const float ToFacade = 3.9f;
        private const float MaxCover = 0.27f;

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

        private bool IsOld => _block is BlockKind.OldCenter or BlockKind.LowRise;

        public CityCourtPlanner(Random random, CityPlan plan, CityRegion region, BlockKind block, System.Func<int> chooseStoreys) {
            const GroundFlags blockers = GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Street | GroundFlags.Reserved | GroundFlags.Building;
            _random = random;
            _plan = plan;
            _region = region;
            _block = block;
            _chooseStoreys = chooseStoreys;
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
            // Двор, для которого места уже нет, становится меньше, а в тесном месте остаётся угол из ряда и одного бокового дома
            for (int fails = 0; fails < 3;) {
                CourtSize size = GetSize(fails == 0 ? _chooseStoreys() : IsOld ? 2 : 5);
                if (fails == 2) {
                    int side = size.Depth + size.CornerGap;
                    size.IsCorner = true;
                    size.Min = new Vector2Int(size.Unit * size.MinUnits + 1 + side, CourtSize.EndOnUnit * 2 + 1);
                    size.Max = new Vector2Int(size.Unit * size.MaxUnits + 1 + side, CourtSize.EndOnUnit * 3 + 1);
                }

                if (FindPlace(size.Min, size.Max, size.Storeys) is { } place) {
                    AddCourt(place, size);
                } else {
                    fails++;
                }
            }

            FillRest();
            return _houses;
        }

        // В обрезках между дворами дома стоят одним рядом
        private void FillRest() {
            for (int fails = 0; fails < 2 && _houses.Sum(h => h.Area.width * h.Area.height) < _region.Hectares * 10000f * MaxCover;) {
                CourtSize size = GetSize(IsOld ? _random.Chance(0.8f) ? 2 : 3 : 5);
                bool isRow = fails == 0;
                Vector2Int min = isRow ? new Vector2Int(size.Unit * 2 + 1, size.Depth) : new Vector2Int(size.Depth, CourtSize.EndOnUnit + 1);
                Vector2Int max = isRow ? new Vector2Int(130, size.Depth) : new Vector2Int(size.Depth, CourtSize.EndOnUnit * 3 + 1);
                if (FindPlace(min, max, size.Storeys) is not { } place) {
                    fails++;
                    continue;
                }

                if (isRow) {
                    AddRow(place.xMin, place.xMax, place.yMin, size, true);
                } else {
                    AddColumn(place.xMin, place.yMin, place.yMax, size, null);
                }

                Take(place, size.Overhang);
            }
        }

        private CourtSize GetSize(int storeys) => storeys switch {
            <= 3 => new CourtSize { Storeys = storeys, Unit = 17, MinUnits = 2, MaxUnits = 3, Depth = 14, MaxColumn = 2, Min = new Vector2Int(75, 62), Max = new Vector2Int(123, 90) },
            <= 5 => new CourtSize { Storeys = storeys, Unit = 25, MinUnits = 2, MaxUnits = 4, Depth = 14, MaxColumn = 3, Min = new Vector2Int(107, 82), Max = new Vector2Int(161, 112) },
            _ => new CourtSize { Storeys = storeys, Unit = 18, MinUnits = 3, MaxUnits = 5, Depth = 15, MaxColumn = 4, Min = new Vector2Int(104, 100), Max = new Vector2Int(150, 140) }
        };

        // Самый большой свободный прямоугольник. Ряд, который разрезала бы граница клетки, хуже: в такую клетку не войти
        private RectInt? FindPlace(Vector2Int min, Vector2Int max, int storeys) {
            const int cell = CityGround.CellSize, step = 2, sizeStep = 6;
            const float cutPenalty = 0.8f;
            bool isColumn = max.x < min.y;
            int overhang = CourtSize.GetOverhang(storeys), top = Mathf.Max(Margin, overhang - VergeBehind);
            RectInt? best = null;
            float bestScore = 0f;
            for (int height = min.y; height <= max.y; height += sizeStep) {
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
            bool isBoth = !size.IsCorner && _random.Chance(0.68f), hasWest = isBoth || _random.Chance(0.5f), hasEast = isBoth || !hasWest;
            bool hasSouth = !size.IsCorner && _random.Chance(0.8f);
            int north = place.yMax - size.Depth;
            // Боковые дома помещаются под задним рядом, тогда угол двора закрыт, иначе стоят с ним вровень
            int below = north - size.Overhang - RowGap;
            bool isUnder = !size.IsCorner && below - place.yMin >= CourtSize.EndOnUnit * (size.Storeys > 3 ? 2 : 1) + 1;
            int flank = size.Depth + size.CornerGap, westFlank = hasWest && !isUnder ? flank : 0, eastFlank = hasEast && !isUnder ? flank : 0;
            // Лишняя ширина двору не нужна: торцы в ряду стоят почти вплотную
            (int length, int count) = FitRow(place.width - westFlank - eastFlank, size);
            if (count > 0) {
                int spare = place.width - westFlank - eastFlank - count * length - (count - 1) * RowGap;
                RectInt first = new(place.xMin, place.yMin, place.width - spare, place.height), second = new(place.xMin + spare, place.yMin, first.width, place.height);
                place = _random.Chance(0.5f) ? CountAtEdge(first) <= CountAtEdge(second) ? first : second : CountAtEdge(second) <= CountAtEdge(first) ? second : first;
                AddHouses(place.xMin + westFlank, north, length, count, RowGap, size, false);
            }

            int sideTop = isUnder ? below : place.yMax;
            hasWest &= !IsAtEdge(place.xMin) && !IsCrowded(new RectInt(place.xMin, place.yMin, size.Depth, sideTop - place.yMin), size.Storeys);
            hasEast &= !IsAtEdge(place.xMax - size.Depth) && !IsCrowded(new RectInt(place.xMax - size.Depth, place.yMin, size.Depth, sideTop - place.yMin), size.Storeys);
            int CountAtEdge(RectInt court) => (hasWest && IsAtEdge(court.xMin) ? 1 : 0) + (hasEast && IsAtEdge(court.xMax - size.Depth) ? 1 : 0);

            if (hasWest) {
                AddColumn(place.xMin, place.yMin, sideTop, size, Side.East);
            }

            if (hasEast) {
                AddColumn(place.xMax - size.Depth, place.yMin, sideTop, size, Side.West);
            }

            int left = place.xMin + (hasWest ? size.Depth + ExitGap : 0), right = place.xMax - (hasEast ? size.Depth + ExitGap : 0);
            bool isSouthBuilt = hasSouth && AddRow(left, right, place.yMin, size, true);
            float y = north - DriveDistance, west = place.xMin + size.Depth / 2f + SideDriveDistance, east = place.xMax - size.Depth / 2f - SideDriveDistance;
            AddDrive(hasWest ? west : null, hasEast ? east : null, y, place, size);
            int inner = Mathf.CeilToInt(hasWest ? west : place.xMin) + 5, outer = Mathf.FloorToInt(hasEast ? east : place.xMax) - 5;
            AddSheds(new RectInt(inner, place.yMin + (isSouthBuilt ? size.Depth + size.Overhang + 4 : FrontZone), outer - inner, 0), Mathf.FloorToInt(y) - 9, size);
            Take(place, size.Overhang);
        }

        // Дома одной длины в одну линию, крайние стоят на углах
        private bool AddRow(int from, int to, int y, CourtSize size, bool isAtStreet) {
            (int length, int count) = FitRow(to - from, size);
            if (count == 0) {
                return false;
            }

            int spare = to - from - count * length, gap = count > 1 ? Mathf.Min(spare / (count - 1), MaxRowGap) : 0;
            AddHouses(from + (spare - gap * (count - 1)) / 2, y, length, count, gap, size, isAtStreet);
            return true;
        }

        private (int length, int count) FitRow(int width, CourtSize size) {
            int length = 0, count = 0;
            float best = 0f;
            for (int units = size.MinUnits; units <= size.MaxUnits; units++) {
                int current = units * size.Unit + 1, fits = (width + RowGap) / (current + RowGap);
                float fill = fits * current * _random.Range(0.9f, 1f);
                if (fits > 0 && fill > best) {
                    (length, count, best) = (current, fits, fill);
                }
            }

            return (length, count);
        }

        private void AddHouses(int start, int y, int length, int count, int gap, CourtSize size, bool isAtStreet) {
            for (int i = 0; i < count; i++) {
                _houses.Add(new CourtHouse { Area = new RectInt(start + i * (length + gap), y, length, size.Depth), Storeys = size.Storeys, IsAtStreet = isAtStreet });
                _plan.Ground.DrawRect(_houses[^1].Area, GroundFlags.Building);
            }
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
                _houses.Add(new CourtHouse { Area = new RectInt(x, from, size.Depth, length), Storeys = size.Storeys, Yard = yard, IsAtStreet = !yard.HasValue });
                _plan.Ground.DrawRect(_houses[^1].Area, GroundFlags.Building);
                from += length + gap;
            }
        }

        // Буквой П вдоль боковых домов и заднего ряда. Где боковых нет, выезжает прямо
        private void AddDrive(float? west, float? east, float y, RectInt place, CourtSize size) {
            CityDrive drive = new() { IsDirt = size.Storeys <= 3 && _random.Chance(0.65f) };
            List<Vector2> points = new();
            Vector2 left = west.HasValue ? new Vector2(west.Value, place.yMin) : new Vector2(place.xMin, y);
            Vector2 right = east.HasValue ? new Vector2(east.Value, place.yMin) : new Vector2(place.xMax, y);
            points.Add(FindStreet(left, west.HasValue ? Vector2.down : Vector2.left, drive.IsDirt) ?? left);
            if (west.HasValue) {
                points.AddRange(GetTurn(new Vector2(west.Value, y), Vector2.up, Vector2.right));
            }

            if (east.HasValue) {
                points.AddRange(GetTurn(new Vector2(east.Value, y), Vector2.right, Vector2.down));
            }

            points.Add(FindStreet(right, east.HasValue ? Vector2.down : Vector2.right, drive.IsDirt) ?? right);
            drive.Points = points;
            _plan.Drives.Add(drive);
            _plan.Ground.DrawLine(points, DriveWidth, GroundFlags.Street);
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
        private Vector2? FindStreet(Vector2 from, Vector2 step, bool isDirt) {
            const float dirtReach = 3.35f;
            for (int i = 0; i <= MaxExit; i++) {
                Vector2 point = from + step * i;
                Vector2 aside = Vector2.Perpendicular(step) * ToFacade;
                if (new[] { point - aside, point, point + aside }.Any(p => _plan.Ground.Has(p, GroundFlags.Building | GroundFlags.Water | GroundFlags.Track | GroundFlags.Reserved))) {
                    return null;
                }

                if (!_plan.Ground.Has(point, GroundFlags.Street)) {
                    continue;
                }

                IEnumerable<(List<Vector2> points, bool isDirt)> lines = _plan.Streets.Select(s => (s.Points, s.Kind > StreetKind.District)).Concat(_plan.Drives.Select(d => (d.Points, d.IsDirt)));
                if (lines.Any(l => CityCurve.GetNearest(l.points, point).distance < (l.isDirt && !isDirt ? dirtReach : 0.8f))) {
                    return point;
                }
            }

            return null;
        }

        // Сараи спиной к площадке, в самой глубине двора
        private void AddSheds(RectInt line, int top, CourtSize size) {
            const int depth = 6, roof = 4, gap = 5;
            bool isGarages = size.Storeys > 3;
            if (line.yMin + depth + roof > top || _random.Chance(isGarages ? 0.55f : 0.1f)) {
                return;
            }

            int left = line.xMin + _random.Range(0, 4);
            for (int count = _random.Range(1, 3); count > 0; count--) {
                int length = isGarages ? _random.Range(3, 6) * 4 : _random.Range(4, 7) * 3 + 1;
                if (left + length > line.xMax) {
                    return;
                }

                _plan.Buildings.Add(new CityBuilding { Kind = isGarages ? BuildingKind.Garage : BuildingKind.Shed, Area = new RectInt(left, line.yMin, length, depth) });
                _plan.Ground.DrawRect(_plan.Buildings[^1].Area, GroundFlags.Building);
                left += length + gap + _random.Range(0, 4);
            }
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
            for (int i = 0; i < _taken.Length; i++) {
                _taken[i] |= _plan.Ground.Has(((Vector2)_start + new Vector2(i % _width + 0.5f, i / _width + 0.5f)) * CityGround.CellSize, GroundFlags.Street);
            }

            UpdateSums();
        }

        private void UpdateSums() {
            int stride = _width + 1;
            for (int y = 0; y < _height; y++) {
                for (int x = 0; x < _width; x++) {
                    _sums[(y + 1) * stride + x + 1] = _sums[y * stride + x + 1] + _sums[(y + 1) * stride + x] - _sums[y * stride + x] + (_taken[y * _width + x] ? 1 : 0);
                }
            }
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
        public int Storeys;

        // С какой стороны двор у дома, стоящего торцом к нам
        public Side? Yard;
        public bool IsAtStreet;
    }
}
