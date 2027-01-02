using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Ставит дома по краю квартала: подъезды во двор, магазины на улицу. Косую сторону занимает тем, чему прямая улица не нужна
    public class CityBlockHouses {
        private const int Depth = 14, Section = 25, LowSection = 17;
        private const int FlatsOnStorey = 4, LowFlatsOnStorey = 3;
        private const float ResidentsPerFlat = 1.5f;

        // Двор перед подъездами: проезд, карман для машин и тротуар
        private const int PorchDepth = 15, MinGap = 12, TypicalGap = 15;

        // Круче этого дом вдоль улицы заметно стоит к ней боком
        private const float MinSlope = 0.12f;
        private const int MaxStep = 13;
        private const int StyleCount = 60;
        private const float TradeDistance = 300f, MallDistance = 900f, TradeHectares = 1.3f;

        private static readonly (BuildingKind kind, int width, int depth)[] Malls = { (BuildingKind.Mall, 58, 32), (BuildingKind.Mall, 50, 28), (BuildingKind.Supermarket, 38, 28) };
        private static readonly string[] MallTenants = { "Продуктовый", "Аптека", "Шаурма", "Хозтовары", "Цветы", "Ремонт телефонов", "Пекарня", "Зоомагазин", "Одежда", "Пункт выдачи" };

        private readonly Random _random;
        private readonly CityPlan _plan;
        private readonly CityBlock _block;
        private readonly BlockField _land;
        private readonly int[] _sums;
        private readonly int _style;
        private readonly List<RectInt> _solid = new(), _covered = new(), _porches = new(), _fronts = new();

        // Всё, что двор обходит стороной: дома, торговый центр, участок школы
        public IReadOnlyList<RectInt> Solid => _solid;
        public IReadOnlyList<RectInt> Covered => _covered;

        public CityBlockHouses(Random random, CityPlan plan, CityBlock block, BlockField land) {
            _random = random;
            _plan = plan;
            _block = block;
            _land = land;
            _sums = land.Sum();
            _style = random.Range(0, StyleCount - 1);
        }

        // Полоса между домом и улицей: во двор она не входит
        public IReadOnlyList<RectInt> Fronts => _fronts;

        public void Reserve(RectInt area) => _solid.Add(area);

        public void Place() {
            List<BlockEdge> edges = new[] { Side.North, Side.South, Side.West, Side.East }.Select(s => new BlockEdge(_land, s)).ToList();
            Dictionary<Side, BlockSideUse> uses = new();
            foreach (BlockEdge edge in edges.OrderByDescending(e => Mathf.Abs(e.Slope) * e.Length)) {
                uses[edge.Side] = ChooseUse(edge);
            }

            // Кто встал первым, тот и занимает углы
            List<BlockEdge> order = _random.Chance(0.7f) ? edges : new List<BlockEdge> { edges[2], edges[3], edges[0], edges[1] };
            int storeys = ChooseStoreys();
            foreach (BlockEdge edge in order) {
                // Рядом с торговым центром сторону держат дома
                if (uses[edge.Side] is BlockSideUse.Houses or BlockSideUse.Steps or BlockSideUse.Trade) {
                    // В смешанном квартале стороны построены в разные годы
                    int own = _random.Chance(0.25f) ? ChooseStoreys() : storeys;
                    // Девятиэтажка торцом к нам держится от косой улицы слишком далеко
                    bool isLowered = own >= 9 && !edge.IsAlongX && Mathf.Abs(edge.Slope) > MinSlope && _random.Chance(0.6f);
                    // Подъезды со спины бывают только у домов без лифта
                    FillEdge(edge, isLowered || edge.Side == Side.South && own > ApartmentHouseGenerator.MaxWithoutLift ? ApartmentHouseGenerator.MaxWithoutLift : own);
                } else if (uses[edge.Side] == BlockSideUse.Garages) {
                    AddGarages(edge);
                }
            }
        }

        private BlockSideUse ChooseUse(BlockEdge edge) {
            bool isSlanted = Mathf.Abs(edge.Slope) > MinSlope && edge.Length > 60;
            CityStreet street = FindStreet(edge);
            bool isBusy = street != null && street.Kind <= StreetKind.District;
            float trade = isSlanted ? 0.55f : isBusy ? 0.12f : 0f;
            bool hasTrade = _plan.Buildings.Any(b => b.Kind is BuildingKind.Mall or BuildingKind.Supermarket && Vector2.Distance(b.Area.center, _block.Center) < TradeDistance);
            if (!hasTrade && _block.Hectares > TradeHectares && _random.Chance(trade) && TryAddTrade(edge)) {
                return BlockSideUse.Trade;
            }

            if (!isSlanted) {
                return _block.Hectares > 2.4f && !isBusy && _random.Chance(0.12f) ? BlockSideUse.Garden : BlockSideUse.Houses;
            }

            float roll = _random.Range(0f, 1f);
            return roll < 0.72f ? BlockSideUse.Steps : roll < 0.84f && !isBusy && edge.IsAlongX ? BlockSideUse.Garages : roll < 0.9f ? BlockSideUse.Garden : BlockSideUse.Steps;
        }

        private CityStreet FindStreet(BlockEdge edge) {
            const int probe = 10;
            return edge.Place((edge.From + edge.To - probe) / 2, probe, probe, 0, int.MaxValue) is { } place ? FindStreet(place, edge.Side, probe) : null;
        }

        private CityStreet FindStreet(RectInt area, Side side, float maxGap) {
            Vector2 wall = area.center + Vector2.Scale(BlockEdge.GetNormal(side), area.size) / 2f;
            return _block.Streets.Select(s => (street: s, CityCurve.GetNearest(s.Points, wall).distance)).Where(s => s.distance < s.street.Width / 2f + maxGap).OrderBy(s => s.distance).Select(s => s.street).FirstOrDefault();
        }

        // Здание в глубине, стоянка между ним и улицей. Если верх здания закрыл бы стоянку, между ними остаётся площадь
        private bool TryAddTrade(BlockEdge edge) {
            const int lotDepth = 18, walk = 6, margin = 3, maxGap = 34;
            // Больших торговых центров в городе несколько, остальное — супермаркеты с аптекой и шаурмой под одной крышей
            bool hasMall = _plan.Buildings.Any(b => b.Kind == BuildingKind.Mall && Vector2.Distance(b.Area.center, _block.Center) < MallDistance);
            foreach ((BuildingKind kind, int width, int depth) in Malls.Where(m => !hasMall || m.kind != BuildingKind.Mall)) {
                int walkway = edge.Side == Side.North ? Mathf.Max(walk, CityCells.GetOverhang(1)) : walk, whole = depth + walkway + lotDepth;
                Vector2Int size = edge.IsAlongX ? new Vector2Int(width, whole) : new Vector2Int(whole, width);
                Vector2Int normal = BlockEdge.GetNormal(edge.Side);
                RectInt? place = _land.Erode(margin).FindPlace(size, 3, p => _solid.Any(s => Expand(s, MinGap).Overlaps(p)) ? float.MaxValue : -Vector2.Dot(p.center, normal) + Mathf.Abs(edge.IsAlongX ? p.center.x - _land.Min.x - _land.Width / 2f : p.center.y - _land.Min.y - _land.Height / 2f) * 0.3f);
                if (place is not { } found || GetEnds(found, edge.IsAlongX).Any(e => FindStreet(e, edge.Side, maxGap) == null)) {
                    continue;
                }

                RectInt lot = edge.Side switch {
                    Side.North => new RectInt(found.xMin, found.yMax - lotDepth, found.width, lotDepth),
                    Side.South => new RectInt(found.xMin, found.yMin, found.width, lotDepth),
                    Side.West => new RectInt(found.xMin, found.yMin, lotDepth, found.height),
                    _ => new RectInt(found.xMax - lotDepth, found.yMin, lotDepth, found.height)
                };
                RectInt area = edge.Side switch {
                    Side.North => new RectInt(found.xMin, found.yMin, width, depth),
                    Side.South => new RectInt(found.xMin, found.yMax - depth, width, depth),
                    Side.West => new RectInt(found.xMax - depth, found.yMin, depth, width),
                    _ => new RectInt(found.xMin, found.yMin, depth, width)
                };
                CityBuilding mall = Add(kind, area, 1, kind == BuildingKind.Mall ? "Торговый центр" : "Супермаркет");
                mall.Shops = mall.Entrances = edge.Side;
                mall.Tenants = MallTenants.Take(3).Concat(MallTenants.Skip(3).OrderBy(_ => _random.Next()).Take(kind == BuildingKind.Mall ? _random.Range(3, 5) : 1)).ToList();
                _block.Lots.Add(lot);
                _solid.Add(found);
                return true;
            }

            return false;
        }

        // Въезд на стоянку с одного конца, выезд с другого: улица нужна у обоих
        private static RectInt[] GetEnds(RectInt area, bool isAlongX) {
            const int size = 10;
            return isAlongX ? new[] { new RectInt(area.xMin, area.yMin, size, area.height), new RectInt(area.xMax - size, area.yMin, size, area.height) } : new[] { new RectInt(area.xMin, area.yMin, area.width, size), new RectInt(area.xMin, area.yMax - size, area.width, size) };
        }

        private void AddGarages(BlockEdge edge) {
            const int box = 4, depth = 6, boxes = 6, margin = 3;
            for (int from = edge.From + margin; from + box * boxes < edge.To; from += box * boxes + 3) {
                if (edge.Place(from, box * boxes, depth, margin, MaxStep, edge.Side == Side.North ? CityCells.GetOverhang(1) : 0) is { } row && CanStand(row, 1, 3)) {
                    Add(BuildingKind.Garage, row, 1, null).Entrances = Side.South;
                    _solid.Add(row);
                }
            }
        }

        private void FillEdge(BlockEdge edge, int storeys) {
            const int minSetback = 4, maxSetback = 7, sidePorch = 6, tries = 50, maxExtra = 9;
            bool isLow = storeys <= 3;
            // У магазина в торцевом доме крыльцо сбоку, между стеной и тротуаром
            // Короткие секции малоэтажки бывают только у дома длинной стороной к нам
            int section = isLow && edge.IsAlongX ? LowSection : Section, setback = Mathf.Max(_random.Range(minSetback, maxSetback), edge.IsAlongX ? minSetback : sidePorch);
            int most = Mathf.Abs(edge.Slope) > MinSlope ? 2 : storeys >= 9 ? 3 : 4;
            foreach ((int from, int to) in FindSpans(edge, section + 1, storeys, setback)) {
                // Из случайных наборов домов берём тот, что лучше всех занимает длину
                List<int> best = null;
                float bestScore = float.MaxValue;
                for (int i = 0; i < tries; i++) {
                    List<int> lengths = new();
                    int left = to - from;
                    while (left >= section + 1) {
                        int count = Mathf.Min(_random.Range(Mathf.Min(2, most), most), (left - 1) / section);
                        lengths.Add(count * section + 1);
                        left -= count * section + 1 + TypicalGap;
                    }

                    left += TypicalGap;
                    float score = left + lengths.Count(l => l < section * 2) * (most > 2 ? 14f : 6f) + _random.Range(0f, 12f);
                    if (score < bestScore) {
                        (best, bestScore) = (lengths, score);
                    }
                }

                int spare = to - from - best.Sum() - TypicalGap * (best.Count - 1), extra = best.Count > 1 ? Mathf.Clamp(spare / (best.Count - 1), -3, maxExtra) : 0;
                int start = from + Mathf.Max(0, spare - extra * (best.Count - 1)) / 2;
                foreach (int length in best) {
                    AddHouse(edge, start, length, section, storeys, setback);
                    start += length + TypicalGap + extra;
                }
            }
        }

        private List<(int from, int to)> FindSpans(BlockEdge edge, int length, int storeys, int setback) {
            List<(int from, int to)> spans = new();
            for (int from = edge.From; from + length <= edge.To; from++) {
                if (!CanPlace(edge, from, length, storeys, setback).HasValue) {
                    continue;
                }

                if (spans.Count > 0 && spans[^1].to >= from + length - 1) {
                    spans[^1] = (spans[^1].from, from + length);
                } else {
                    spans.Add((from, from + length));
                }
            }

            return spans;
        }

        private RectInt? CanPlace(BlockEdge edge, int from, int length, int storeys, int setback) {
            int overhang = CityCells.GetOverhang(storeys);
            return edge.Place(from, length, Depth, setback, MaxStep, edge.Side == Side.South ? 0 : overhang) is { } area && CanStand(area, storeys, MinGap) && IsPorchFree(area, BlockEdge.GetOpposite(edge.Side)) ? area : null;
        }

        private void AddHouse(BlockEdge edge, int start, int length, int section, int storeys, int setback) {
            // Не встал целиком — короче на секцию или чуть в стороне
            for (; length > section; length -= section) {
                foreach (int shift in new[] { 0, 2, -2, 5, -5, 9, -9 }) {
                    if (CanPlace(edge, start + shift, length, storeys, setback) is not { } area) {
                        continue;
                    }

                    Side yard = BlockEdge.GetOpposite(edge.Side);
                    int sections = length / section;
                    CityBuilding house = Add(storeys >= 9 ? BuildingKind.PanelHouse : storeys == 5 ? BuildingKind.Khrushchevka : BuildingKind.LowRise, area, storeys, null);
                    house.Residents = Mathf.RoundToInt(sections * storeys * (section == LowSection ? LowFlatsOnStorey : FlatsOnStorey) * ResidentsPerFlat);
                    house.Entrances = yard;
                    house.EntranceCount = sections;
                    house.Yard = edge.IsAlongX ? null : yard;
                    house.Style = _style;
                    CityStreet street = FindStreet(area, edge.Side, CityCells.GetOverhang(storeys) + 9f);
                    house.HasShop = street != null && _random.Chance(street.Kind switch { StreetKind.Main => 1f, StreetKind.District => 0.85f, _ => 0.13f });
                    house.Shops = house.HasShop ? edge.Side : null;
                    _solid.Add(area);
                    _fronts.Add(GetFront(house));
                    _porches.Add(BlockEdge.GetStrip(area, yard, PorchDepth));
                    return;
                }
            }
        }

        // Дом и земля, которую закроют его верхние этажи, не заходят ни на улицу, ни на соседей
        private bool CanStand(RectInt area, int storeys, int gap) {
            RectInt covered = BlockEdge.GetStrip(area, Side.North, CityCells.GetOverhang(storeys)), wide = Expand(area, gap);
            return _land.IsWhole(_sums, Expand(area, 3)) && _land.IsWhole(_sums, covered) && !_solid.Any(s => s.Overlaps(wide) || s.Overlaps(covered)) && !_covered.Any(c => c.Overlaps(area)) && !_porches.Any(p => p.Overlaps(area));
        }

        private bool IsPorchFree(RectInt area, Side yard) {
            RectInt porch = BlockEdge.GetStrip(area, yard, PorchDepth);
            return !_solid.Any(s => s.Overlaps(porch)) && !_porches.Any(p => p.Overlaps(porch) && IsFacing(p, porch, area)) && _land.IsWhole(_sums, porch);
        }

        // Проезды двух домов углом могут лежать на одном месте, а напротив друг друга нужна ещё и середина двора
        private static bool IsFacing(RectInt a, RectInt b, RectInt area) => a.width > a.height == b.width > b.height && a.width > a.height == area.width > area.height;

        private int ChooseStoreys() => _block.Kind switch {
            BlockKind.OldCenter => Pick((2, 14), (3, 26), (4, 18), (5, 27), (9, 15)),
            BlockKind.LowRise => Pick((2, 40), (3, 45), (5, 15)),
            BlockKind.Panel => Pick((9, 85), (5, 15)),
            _ => Pick((5, 66), (9, 28), (4, 6))
        };

        private int Pick(params (int storeys, int weight)[] variants) {
            int roll = _random.Range(0, variants.Sum(v => v.weight) - 1);
            foreach ((int storeys, int weight) in variants) {
                if (roll < weight) {
                    return storeys;
                }

                roll -= weight;
            }

            return variants[0].storeys;
        }

        public void Remove(CityBuilding house) {
            // Вместе с торговым центром уходит и его стоянка
            _solid.RemoveAll(s => s.Overlaps(house.Area));
            _block.Lots.RemoveAll(_ => house.Residents == 0);
            _fronts.RemoveAll(f => house.Residents > 0 && f == GetFront(house));
            _covered.Remove(BlockEdge.GetStrip(house.Area, Side.North, CityCells.GetOverhang(house.Storeys)));
            _block.Buildings.Remove(house);
            _plan.Buildings.Remove(house);
        }

        private static RectInt GetFront(CityBuilding house) => BlockEdge.GetStrip(house.Area, BlockEdge.GetOpposite(house.Entrances.Value), CityCells.GetOverhang(house.Storeys) + MaxStep);

        private CityBuilding Add(BuildingKind kind, RectInt area, int storeys, string name) {
            CityBuilding building = new() { Kind = kind, Area = area, Storeys = storeys, Name = name };
            _plan.Buildings.Add(building);
            _block.Buildings.Add(building);
            _covered.Add(BlockEdge.GetStrip(area, Side.North, CityCells.GetOverhang(storeys)));
            return building;
        }

        private static RectInt Expand(RectInt area, int by) => new(area.position - Vector2Int.one * by, area.size + 2 * by * Vector2Int.one);
    }
}
