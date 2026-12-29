using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Новые постройки сетей: тепловой пункт, железный киоск, шкафы газа и связи. Сами ищут свободное место рядом с назначенным
    public class NetworkBuildings {
        // Под стенами и опорами растут только кусты, да и те приходится выкопать
        private static readonly HashSet<FurnitureType> Plants = new() { FurnitureType.RegularTree, FurnitureType.Birch, FurnitureType.YoungTree, FurnitureType.Bush };

        private readonly DistrictPlan _plan;
        private readonly int _seed;

        public NetworkBuildings(DistrictPlan plan, int seed) {
            _plan = plan;
            _seed = seed;
        }

        // Город уже выбрал им места, поэтому они встают раньше проездов, дорожек и деревьев
        public List<PlacedHouse> HeatPoints { get; } = new();
        public List<FurniturePlan> Kiosks { get; } = new();
        public List<FurniturePlan> GasCabinets { get; } = new();

        public void PlaceAll(CityPlan city, RectInt cityArea) {
            foreach ((CityBuilding building, Vector2 center) in GetInside(city, cityArea)) {
                if (building.Kind == BuildingKind.HeatPoint && AddHeatPoint(center) is { } house) {
                    HeatPoints.Add(house);
                } else if (building.Kind == BuildingKind.TransformerKiosk && AddThing(FurnitureType.TransformerKiosk, center) is { } kiosk) {
                    Kiosks.Add(kiosk);
                } else if (building.Kind == BuildingKind.GasCabinet && AddThing(FurnitureType.GasCabinet, center) is { } cabinet) {
                    GasCabinets.Add(cabinet);
                }
            }
        }

        // Будка с карты города не поместилась между домами: вместо неё железный киоск, ему хватает места
        public void ReplaceLostBooths(CityPlan city, RectInt cityArea) {
            const float near = 60f;
            foreach ((CityBuilding building, Vector2 center) in GetInside(city, cityArea)) {
                if (building.Kind == BuildingKind.Transformer && !_plan.Houses.Any(h => h.Plan.Scheme == HouseScheme.Transformer && Vector2.Distance(h.Area.center, center) < near) && AddThing(FurnitureType.TransformerKiosk, center) is { } kiosk) {
                    Kiosks.Add(kiosk);
                }
            }
        }

        private static List<(CityBuilding building, Vector2 center)> GetInside(CityPlan city, RectInt cityArea) {
            return city.Buildings.Where(b => cityArea.Contains(Vector2Int.FloorToInt(b.Area.center))).Select(b => (b, (b.Area.center - cityArea.min) * CityCells.TilesPerMeter)).ToList();
        }

        // Своя случайность от места: остальные постройки клетки остаются прежними
        public PlacedHouse AddHeatPoint(Vector2 center) {
            const int maxShift = 40;
            HousePlan plan = new UtilityBuildingGenerator(new System.Random(_seed * 31 + Mathf.RoundToInt(center.x) * 7 + Mathf.RoundToInt(center.y))).GenerateHeatPoint();
            Vector2Int start = Vector2Int.RoundToInt(center - (Vector2)plan.Size / 2f);
            foreach (Vector2Int shift in GetShifts(maxShift, 2)) {
                PlacedHouse house = new() { Plan = plan, Position = start + shift, Street = Side.South };
                if (!IsPlaceFree(house) || FindWay(house) is not { } way) {
                    continue;
                }

                const int side = 2, front = 4;
                RectInt cleared = new(house.Drawn.xMin - side, house.Drawn.yMin - front, house.Drawn.width + 2 * side, house.Drawn.height + front);
                _plan.RemoveObjects(o => Plants.Contains(o.Type) && (o.Footprint.Overlaps(cleared) || way.cells.Any(o.Footprint.Contains)));
                house.Plot = house.Area;
                _plan.AddHouse(house);
                _plan.AddTrail(way.points, TrailLine.Narrow, true);
                _plan.Paths.UnionWith(way.cells);
                return house;
            }

            Debug.LogWarning($"No place for heat point at {center}");
            return null;
        }

        private bool IsPlaceFree(PlacedHouse house) {
            const int side = 3, front = 6, edge = 3;
            RectInt area = house.Area, drawn = house.Drawn, wide = new(area.xMin - side, area.yMin - front, area.width + 2 * side, area.height + front + side);
            if (area.xMin < edge || area.yMin < front || area.xMax > _plan.Area.xMax - edge || drawn.yMax > _plan.Area.yMax) {
                return false;
            }

            if (_plan.Roads.Where(r => r.IsStreet && !r.IsTrack).Any(r => area.GetCells().Any(c => (c.x == area.xMin || c.x == area.xMax - 1 || c.y == area.yMin || c.y == area.yMax - 1) && CityCurve.IsNear(r.Points, c, StreetSection.GetHalfWidth(r))))) {
                return false;
            }

            return !_plan.Houses.Any(h => h.Drawn.Overlaps(wide) || drawn.Overlaps(h.Area) || h.Grounds.Overlaps(drawn) || h.Plan.IsPrivate && h.Plot.Overlaps(drawn)) &&
                   !_plan.Playgrounds.Concat(_plan.Surfaces).Concat(_plan.Lots).Any(drawn.Overlaps) && !_plan.IsTouchingPavilion(drawn) && drawn.GetCells().All(IsPlantable) &&
                   !_plan.Objects.Any(o => !Plants.Contains(o.Type) && o.Drawn.Overlaps(area));
        }

        private bool IsPlantable(Vector2Int cell) => _plan.Area.Contains(cell) && !_plan.IsBuilt(cell) && (_plan.IsWalkable(cell) || _plan.Objects.Any(o => Plants.Contains(o.Type) && o.Footprint.Contains(cell)));

        // От двери вниз, а если надо, ещё вбок до ближайшей дорожки или дороги
        private (List<Vector2> points, List<Vector2Int> cells)? FindWay(PlacedHouse house) {
            const int maxDrop = 40, maxAside = 50, under = 2;
            RectInt door = house.Plan.Passages[0].Area;
            Vector2Int start = new(house.Position.x + door.xMin, house.Area.yMin - 1);
            (List<Vector2> points, List<Vector2Int> cells)? best = null;
            List<Vector2Int> down = new();
            for (int drop = 0; drop < maxDrop; drop++) {
                Vector2Int cell = start + Vector2Int.down * drop;
                if (IsWay(cell)) {
                    Keep(new List<Vector2> { start + new Vector2(0.5f, 0f), cell + new Vector2(0.5f, -under) }, down);
                    break;
                }

                if (!IsWide(cell)) {
                    break;
                }

                down.AddRange(new[] { cell, cell + Vector2Int.right });
                foreach (int side in drop < 2 ? new int[0] : new[] { -1, 1 }) {
                    List<Vector2Int> aside = new();
                    for (int i = 1; i < maxAside; i++) {
                        Vector2Int next = cell + Vector2Int.right * (side * i);
                        if (IsWay(next)) {
                            Keep(new List<Vector2> { start + new Vector2(0.5f, 0f), cell + new Vector2(0.5f, 0.5f), next + new Vector2(side * under, 0.5f) }, down.Concat(aside));
                            break;
                        }

                        if (!IsPlantable(next) || !IsPlantable(next + Vector2Int.up)) {
                            break;
                        }

                        aside.AddRange(new[] { next, next + Vector2Int.up });
                    }
                }
            }

            return best;

            bool IsWay(Vector2Int cell) => _plan.RoadCells.Contains(cell) || _plan.Paths.Contains(cell);
            bool IsWide(Vector2Int cell) => IsPlantable(cell) && IsPlantable(cell + Vector2Int.right);

            void Keep(List<Vector2> points, IEnumerable<Vector2Int> cells) {
                List<Vector2Int> kept = cells.Distinct().ToList();
                if (best == null || kept.Count < best.Value.cells.Count) {
                    best = (points, kept);
                }
            }
        }

        // Киоск или шкаф у своего места на карте города. Подойти к дверцам можно спереди
        public FurniturePlan AddThing(FurnitureType type, Vector2 center, int maxShift = 30) {
            const int front = 2;
            FurnitureShape shape = FurnitureShapes.Get(type);
            Vector2Int start = Vector2Int.RoundToInt(center - new Vector2(shape.Width, shape.Depth) / 2f);
            foreach (bool canClear in new[] { false, true }) {
                foreach (Vector2Int shift in GetShifts(maxShift, 1)) {
                    FurniturePlan item = new() { Type = type, Position = start + shift };
                    RectInt area = item.Footprint, wide = new(area.xMin - 1, area.yMin - front, area.width + 2, area.height + front + 1);
                    if (!wide.GetCells().All(c => canClear ? IsPlantable(c) : _plan.IsFree(c)) || !IsInSight(item) || IsBehindPole(item) || IsAtCarpet(item)) {
                        continue;
                    }

                    _plan.RemoveObjects(o => Plants.Contains(o.Type) && o.Footprint.Overlaps(wide));
                    _plan.AddObject(item);
                    return item;
                }
            }

            Debug.LogWarning($"No place for {type} at {center}");
            return null;
        }

        // Не за домом под его крышей, не перед самым фасадом, не на чужом участке и не у детей
        private bool IsInSight(FurniturePlan item) {
            const int toFacade = 3;
            RectInt drawn = item.Drawn;
            return !_plan.IsTouchingPavilion(drawn) && !_plan.Playgrounds.Concat(_plan.Surfaces).Concat(_plan.Gardens).Any(drawn.Overlaps) &&
                   !_plan.Houses.Any(h => new RectInt(h.Drawn.xMin - 1, h.Drawn.yMin - toFacade, h.Drawn.width + 2, h.Drawn.height + toFacade).Overlaps(drawn) || h.Plan.IsPrivate && h.Plot.Overlaps(item.Footprint) || h.Grounds.Overlaps(item.Footprint));
        }

        // Поздний киоск и шкаф связи встают, когда фонари уже стоят: столб перечеркнул бы дверцу
        private bool IsBehindPole(FurniturePlan item) {
            return _plan.Objects.Any(o => o.Type is FurnitureType.Lamppost or FurnitureType.TallLamp or FurnitureType.PowerPole && o.Position.y < item.Position.y && o.Drawn.Overlaps(item.Drawn));
        }

        private bool IsAtCarpet(FurniturePlan item) {
            const int apart = 20;
            return item.Type is FurnitureType.TransformerKiosk or FurnitureType.GasCabinet && _plan.Objects.Any(o => o.Type == FurnitureType.CarpetRack && (o.Position - item.Position).sqrMagnitude < apart * apart);
        }

        // Один шкаф связи на группу домов с подъездами: ближе всего ко всем их вводам
        public List<(FurniturePlan item, List<PlacedHouse> houses)> AddTelecomCabinets() {
            const float toNeighbour = 130f;
            const int maxHouses = 6, reach = 70;
            List<(FurniturePlan, List<PlacedHouse>)> cabinets = new();
            List<PlacedHouse> left = _plan.Houses.Where(h => h.Plan.IsApartments).OrderBy(h => h.Position.x + h.Position.y * _plan.Area.width).ToList();
            while (left.Count > 0) {
                List<PlacedHouse> group = new() { left[0] };
                left.RemoveAt(0);
                while (group.Count < maxHouses && left.Where(h => group.Any(g => (g.Area.center - h.Area.center).magnitude < toNeighbour)).OrderBy(h => (h.Area.center - group[0].Area.center).sqrMagnitude).FirstOrDefault() is { } next) {
                    group.Add(next);
                    left.Remove(next);
                }

                Vector2 middle = group.Aggregate(Vector2.zero, (sum, h) => sum + new Vector2(h.Area.center.x, h.Area.yMin)) / group.Count;
                if (AddThing(FurnitureType.TelecomCabinet, middle, reach) is { } item) {
                    cabinets.Add((item, group));
                }
            }

            return cabinets;
        }

        private static IEnumerable<Vector2Int> GetShifts(int reach, int step) {
            return new RectInt(-reach / step, -reach / step, 2 * reach / step + 1, 2 * reach / step + 1).GetCells().Select(c => c * step).OrderBy(c => c.sqrMagnitude).ThenBy(c => c.y);
        }
    }
}
