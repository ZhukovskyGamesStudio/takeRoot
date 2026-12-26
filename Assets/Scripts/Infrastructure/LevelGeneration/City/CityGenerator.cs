using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Город вырос вокруг перекрёстка двух главных улиц между рекой и железной дорогой. Сначала появляются центр и
    // микрорайоны, а частный сектор разрастается вокруг, пока не наберётся население.
    // Строится всегда одинаково (река на западе, железная дорога на юге), а потом случайно отражается
    public class CityGenerator {
        private const int Width = 4600, Height = 3800;
        private const int TargetPopulation = 30000, ApartmentPopulation = 20500;
        private const int MainWidth = 40, DistrictWidth = 26, LocalWidth = 16, DrivewayWidth = 6;
        private const int MaxSuperblock = 440, RailwayWidth = 40, RiverBank = 45;

        // Полоса между вокзальной улицей и путями
        private const int StationDepth = 90;

        // Шире — и между рядами участков остаётся пустота
        private static readonly Vector2Int PrivateBlockDepth = new(62, 74), PrivateBlockLength = new(130, 250);

        private readonly Random _random;
        private readonly CityPlan _plan = new() { Area = new RectInt(0, 0, Width, Height) };
        private readonly CityBlockFiller _filler;

        // Улицы идут от старших к младшим: каждая упирается в одну из прежних концом, который ближе к Anchor
        private readonly List<(CityStreet street, Vector2Int anchor)> _streets = new();
        private readonly List<(RectInt area, Vector2Int anchor)> _superblocks = new();
        private float _noise;
        private RectInt _crossingRoad;

        public CityGenerator(int seed) {
            _random = new Random(seed);
            _filler = new CityBlockFiller(_random, _plan);
        }

        public CityPlan Generate() {
            _noise = _random.Range(0, 1000);
            _plan.Center = new Vector2Int(_random.Range(2000, 2300), _random.Range(1800, 2000));
            AddRiver();
            _plan.Railway = new RectInt(0, _random.Range(680, 780), Width, RailwayWidth);
            int crossing = _plan.Center.x + _random.Range(330, 420);
            _crossingRoad = FromTo(crossing, 150, crossing + DistrictWidth, _plan.Railway.yMax + StationDepth);
            BuildCenter();
            BuildIndustry();
            BuildBeyondRiver();
            ChooseHospital();
            GrowMicrodistricts();
            GrowPrivateSector();
            TrimStreets();
            AddCemetery();
            NameStreets();
            _filler.AddRoadside();
            Reflect(_random.Chance(0.5f), _random.Chance(0.5f));
            return _plan;
        }

        private void AddRiver() {
            float phase = _random.Range(0, 100) / 10f;
            int center = _random.Range(900, 1050);
            _plan.RiverCenters = Enumerable.Range(0, Height)
                .Select(y => center + Mathf.RoundToInt(110f * Mathf.Sin(y / 520f + phase) + 35f * Mathf.Sin(y / 170f + phase * 2f))).ToArray();
        }

        private void BuildCenter() {
            Vector2Int c = _plan.Center;
            const int half = MainWidth / 2;
            int stationStreet = _plan.Railway.yMax + StationDepth;
            AddStreet(new RectInt(0, c.y - half, Width, MainWidth), StreetKind.Main, c);
            AddStreet(new RectInt(c.x - half, stationStreet, MainWidth, Height - stationStreet), StreetKind.Main, c);

            int west = _plan.RiverCenters.Max() + CityPlan.RiverWidth / 2 + RiverBank, east = Width - 150, north = Height - 150;
            AddStreet(new RectInt(west, stationStreet, east - west, DistrictWidth), StreetKind.District, new Vector2Int(c.x, stationStreet));
            int south = stationStreet + DistrictWidth;

            // По углам главного перекрёстка — то, ради чего едут в центр
            RectInt northEast = FromTo(c.x + half, c.y + half, east, north), northWest = FromTo(west, c.y + half, c.x - half, north);
            RectInt southEast = FromTo(c.x + half, south, east, c.y - half), southWest = FromTo(west, south, c.x - half, c.y - half);
            AddCorner(northEast, new Vector2Int(_random.Range(250, 280), _random.Range(190, 210)), true, true, _filler.FillSquare);
            AddCorner(northWest, new Vector2Int(_random.Range(320, 380), _random.Range(260, 320)), false, true, _filler.FillPark);
            AddCorner(southEast, new Vector2Int(_random.Range(210, 240), _random.Range(170, 190)), true, false, _filler.FillTrade);
            AddCorner(southWest, new Vector2Int(_random.Range(210, 240), _random.Range(170, 190)), false, false, _filler.FillMarket);

            RectInt stationStrip = FromTo(west, _plan.Railway.yMax, east, stationStreet);
            _filler.FillStation(stationStrip, c.x, _crossingRoad);
        }

        // Угловой квартал у перекрёстка, а остальное вокруг него делится дальше
        private void AddCorner(RectInt region, Vector2Int size, bool isEast, bool isNorth, System.Action<RectInt> fill) {
            Vector2Int anchor = new(isEast ? region.xMin : region.xMax, isNorth ? region.yMin : region.yMax);
            int x = isEast ? region.xMin + size.x : region.xMax - size.x - DistrictWidth;
            int y = isNorth ? region.yMin + size.y : region.yMax - size.y - LocalWidth;
            AddStreet(new RectInt(x, region.yMin, DistrictWidth, region.height), StreetKind.District, anchor);
            RectInt near = isEast ? FromTo(region.xMin, region.yMin, x, region.yMax) : FromTo(x + DistrictWidth, region.yMin, region.xMax, region.yMax);
            RectInt far = isEast ? FromTo(x + DistrictWidth, region.yMin, region.xMax, region.yMax) : FromTo(region.xMin, region.yMin, x, region.yMax);
            AddStreet(new RectInt(near.xMin, y, near.width, LocalWidth), StreetKind.Local, anchor);
            fill(isNorth ? FromTo(near.xMin, near.yMin, near.xMax, y) : FromTo(near.xMin, y + LocalWidth, near.xMax, near.yMax));
            RectInt behind = isNorth ? FromTo(near.xMin, y + LocalWidth, near.xMax, near.yMax) : FromTo(near.xMin, near.yMin, near.xMax, y);
            Split(behind, GetCorner(behind, isEast, isNorth), MaxSuperblock, _superblocks);
            Split(far, GetCorner(far, isEast, isNorth), MaxSuperblock, _superblocks);
        }

        private static Vector2Int GetCorner(RectInt region, bool isEast, bool isNorth) {
            return new Vector2Int(isEast ? region.xMin : region.xMax, isNorth ? region.yMin : region.yMax);
        }

        // Улицы не продолжают друг друга через весь город: на каждом шаге разрез в своём месте
        private void Split(RectInt region, Vector2Int anchor, int max, List<(RectInt, Vector2Int)> result) {
            if (region.width <= max && region.height <= max) {
                result.Add((region, anchor));
                return;
            }

            (RectInt first, RectInt second) = Cut(region, region.width >= region.height, _random.Range(36, 64) / 100f, anchor);
            Split(first, Clamp(anchor, first), max, result);
            Split(second, Clamp(anchor, second), max, result);
        }

        private (RectInt, RectInt) Cut(RectInt region, bool isVertical, float part, Vector2Int anchor) {
            StreetKind kind = Mathf.Max(region.width, region.height) > MaxSuperblock * 2 ? StreetKind.District : StreetKind.Local;
            int width = kind == StreetKind.District ? DistrictWidth : LocalWidth;
            if (isVertical) {
                int x = region.xMin + Mathf.RoundToInt((region.width - width) * part);
                AddStreet(new RectInt(x, region.yMin, width, region.height), kind, anchor);
                return (FromTo(region.xMin, region.yMin, x, region.yMax), FromTo(x + width, region.yMin, region.xMax, region.yMax));
            }

            int y = region.yMin + Mathf.RoundToInt((region.height - width) * part);
            AddStreet(new RectInt(region.xMin, y, region.width, width), kind, anchor);
            return (FromTo(region.xMin, region.yMin, region.xMax, y), FromTo(region.xMin, y + width, region.xMax, region.yMax));
        }

        // Промзона за путями, туда ведёт одна улица через переезд
        private void BuildIndustry() {
            int north = _plan.Railway.yMin - 30, x = _crossingRoad.xMin;
            RectInt road = _crossingRoad;
            AddStreet(road, StreetKind.District, new Vector2Int(x, road.yMax));
            foreach ((RectInt side, bool isEast) in new[] { (FromTo(x - _random.Range(700, 850), 150, x, north), false), (FromTo(road.xMax, 150, road.xMax + _random.Range(600, 800), north), true) }) {
                List<(RectInt area, Vector2Int)> blocks = new();
                Split(side, GetCorner(side, isEast, false), 360, blocks);
                blocks.ForEach(b => _filler.FillIndustry(b.area));
            }
        }

        // Заречье: частный сектор вдоль дороги за мостом
        private void BuildBeyondRiver() {
            int east = _plan.RiverCenters.Min() - CityPlan.RiverWidth / 2 - RiverBank, half = MainWidth / 2, y = _plan.Center.y;
            foreach (RectInt side in new[] { FromTo(100, y + half, east, y + 800), FromTo(100, _plan.Railway.yMax + 60, east, y - half) }) {
                bool isNorth = side.yMin > y;
                int edge = isNorth ? side.yMin : side.yMax;
                (RectInt left, RectInt right) = Cut(side, true, _random.Range(40, 60) / 100f, new Vector2Int(east, edge));
                Split(left, new Vector2Int(left.xMax, edge), MaxSuperblock, _superblocks);
                Split(right, new Vector2Int(right.xMin, edge), MaxSuperblock, _superblocks);
            }
        }

        private void ChooseHospital() {
            (RectInt area, Vector2Int) hospital = _superblocks.Where(s => IsInCity(s.area) && Mathf.Min(s.area.width, s.area.height) > 170 && s.area.width * s.area.height < 110000)
                .OrderBy(s => Mathf.Abs((s.area.center - _plan.Center).magnitude - 750f)).First();
            _superblocks.Remove(hospital);
            _filler.FillHospital(hospital.area);
        }

        // Старые кварталы у перекрёстка, потом хрущёвки, на краю — панельные девятиэтажки
        private void GrowMicrodistricts() {
            Vector2 center = _plan.Center;
            Vector2 direction = new(520f, _random.Range(200, 420));
            int count = 0;
            foreach ((RectInt area, Vector2Int anchor) superblock in _superblocks.Where(s => IsInCity(s.area)).OrderBy(s => GetDistance(s.area, center)).Take(4).ToList()) {
                _superblocks.Remove(superblock);
                List<(RectInt area, Vector2Int)> blocks = new();
                Split(superblock.area, superblock.anchor, 190, blocks);
                blocks.ForEach(b => _filler.FillOldCenter(b.area));
            }

            foreach ((RectInt area, Vector2Int anchor) superblock in _superblocks.Where(s => IsInCity(s.area) && Mathf.Min(s.area.width, s.area.height) > 180)
                         .OrderBy(s => GetDistance(s.area, center + direction)).ToList()) {
                if (_plan.Population >= ApartmentPopulation) {
                    break;
                }

                _superblocks.Remove(superblock);
                bool isPanel = _plan.Population > ApartmentPopulation * 0.72f;
                _filler.FillMicrodistrict(superblock.area, isPanel, ++count, y => {
                    AddStreet(new RectInt(superblock.area.xMin, y, superblock.area.width, DrivewayWidth), StreetKind.Driveway, superblock.anchor);
                });
            }
        }

        private void GrowPrivateSector() {
            List<RectInt> blocks = new();
            foreach ((RectInt area, Vector2Int anchor) in _superblocks) {
                SplitToRows(area, anchor, blocks);
            }

            foreach (RectInt block in blocks.OrderBy(b => GetDistance(b, _plan.Center))) {
                if (_plan.Population >= TargetPopulation) {
                    break;
                }

                _filler.FillPrivate(block);
            }
        }

        // Ряды всегда поперёк карты: дома в игре видны только спереди.
        // Длинные кварталы в два ряда участков, короткие переулки между ними вразбежку
        private void SplitToRows(RectInt area, Vector2Int anchor, List<RectInt> blocks) {
            int rows = Mathf.Max(1, Mathf.RoundToInt((area.height + LocalWidth) / (float)(_random.Range(PrivateBlockDepth.x, PrivateBlockDepth.y) + LocalWidth)));
            int previous = area.yMin;
            for (int row = 0; row < rows; row++) {
                int top = row == rows - 1 ? area.yMax : area.yMin + Mathf.RoundToInt((area.height + LocalWidth) * (row + 1f) / rows) - LocalWidth;
                if (row < rows - 1) {
                    AddStreet(new RectInt(area.xMin, top, area.width, LocalWidth), StreetKind.Local, anchor);
                }

                int x = area.xMin;
                while (true) {
                    int end = x + _random.Range(PrivateBlockLength.x, PrivateBlockLength.y);
                    if (end + LocalWidth + PrivateBlockLength.x / 2 > area.xMax || rows == 1) {
                        blocks.Add(FromTo(x, previous, area.xMax, top));
                        break;
                    }

                    blocks.Add(FromTo(x, previous, end, top));
                    AddStreet(FromTo(end, previous, end + LocalWidth, top), StreetKind.Local, new Vector2Int(end, Mathf.Clamp(anchor.y, previous, top)));
                    x = end + LocalWidth;
                }

                previous = top + LocalWidth;
            }
        }

        private void AddCemetery() {
            int half = MainWidth / 2;
            int east = _plan.Blocks.Where(b => Mathf.Abs(b.Area.center.y - _plan.Center.y) < 300).Max(b => b.Area.xMax) + 60;
            _filler.FillCemetery(_plan.FindFree(new RectInt(east, _plan.Center.y + half + 10, 240, 170), Vector2Int.right));
        }

        // Расстояние с шумом: край города неровный
        private float GetDistance(RectInt area, Vector2 from) {
            Vector2 center = area.center;
            float noise = Mathf.PerlinNoise(center.x / 420f + _noise, center.y / 420f + _noise);
            float river = IsInCity(area) ? 0f : 250f;
            return (center - from).magnitude * Mathf.Lerp(0.75f, 1.3f, noise) + river;
        }

        private bool IsInCity(RectInt area) => area.xMin > _plan.RiverCenters.Max();

        // Улица нужна только до последнего дома на ней и обязательно выходит к той, от которой отходит
        private void TrimStreets() {
            HashSet<CityStreet> kept = new();
            for (int i = _streets.Count - 1; i >= 0; i--) {
                (CityStreet street, Vector2Int anchor) = _streets[i];
                if (street.Kind == StreetKind.Main) {
                    kept.Add(street);
                    continue;
                }

                RectInt touching = new(street.Area.position - Vector2Int.one, street.Area.size + Vector2Int.one * 2);
                List<RectInt> neighbours = _plan.Blocks.Where(b => b.Kind != BlockKind.Field).Select(b => b.Area).Concat(_streets.Skip(i + 1).Where(s => kept.Contains(s.street)).Select(s => s.street.Area))
                    .Where(touching.Overlaps).ToList();
                if (neighbours.Count == 0) {
                    continue;
                }

                kept.Add(street);
                RectInt area = street.Area;
                if (street.IsHorizontal) {
                    int min = Mathf.Max(area.xMin, neighbours.Min(n => n.xMin)), max = Mathf.Min(area.xMax, neighbours.Max(n => n.xMax));
                    street.Area = Mathf.Abs(anchor.x - area.xMin) < Mathf.Abs(anchor.x - area.xMax) ? FromTo(area.xMin, area.yMin, max, area.yMax) : FromTo(min, area.yMin, area.xMax, area.yMax);
                } else {
                    int min = Mathf.Max(area.yMin, neighbours.Min(n => n.yMin)), max = Mathf.Min(area.yMax, neighbours.Max(n => n.yMax));
                    street.Area = Mathf.Abs(anchor.y - area.yMin) < Mathf.Abs(anchor.y - area.yMax) ? FromTo(area.xMin, area.yMin, area.xMax, max) : FromTo(area.xMin, min, area.xMax, area.yMax);
                }
            }

            _plan.Streets.AddRange(_streets.Select(s => s.street).Where(kept.Contains));
        }

        private void NameStreets() {
            List<string> names = CityNames.Streets.ToList();
            _plan.Streets[0].Name = "Советская";
            _plan.Streets[1].Name = "Ленина";
            _plan.Streets[2].Name = "Вокзальная";
            foreach (CityStreet street in _plan.Streets.Skip(3).Where(s => s.Kind != StreetKind.Driveway).OrderByDescending(s => Mathf.Max(s.Area.width, s.Area.height))) {
                if (names.Count == 0) {
                    return;
                }

                street.Name = _random.Pick(names);
                names.Remove(street.Name);
            }
        }

        private void AddStreet(RectInt area, StreetKind kind, Vector2Int anchor) {
            _streets.Add((new CityStreet { Area = area, Kind = kind }, anchor));
        }

        private void Reflect(bool isMirroredX, bool isMirroredY) {
            RectInt Turn(RectInt r) => new(isMirroredX ? Width - r.xMax : r.xMin, isMirroredY ? Height - r.yMax : r.yMin, r.width, r.height);
            _plan.Railway = Turn(_plan.Railway);
            _plan.Center = Turn(new RectInt(_plan.Center, Vector2Int.zero)).position;
            _plan.Streets.ForEach(s => s.Area = Turn(s.Area));
            _plan.Blocks.ForEach(b => b.Area = Turn(b.Area));
            _plan.Buildings.ForEach(b => b.Area = Turn(b.Area));
            _plan.RiverCenters = (isMirroredY ? _plan.RiverCenters.Reverse() : _plan.RiverCenters).Select(x => isMirroredX ? Width - x : x).ToArray();
        }

        private static Vector2Int Clamp(Vector2Int point, RectInt area) => new(Mathf.Clamp(point.x, area.xMin, area.xMax), Mathf.Clamp(point.y, area.yMin, area.yMax));

        private static RectInt FromTo(int xMin, int yMin, int xMax, int yMax) => new(xMin, yMin, xMax - xMin, yMax - yMin);
    }
}
