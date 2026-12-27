using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Остановки и ларьки у тротуаров. Ставятся до участков: заборы их обходят
    public class RoadsidePlanner {
        // Наклонная улица ушла бы от прямого павильона
        private const float MaxSlant = 0.3f;
        private const int MaxShift = 60, Step = 2;

        // Остановка напротив не ровно через дорогу, а чуть дальше по ходу
        private const float OppositeShift = 26f;

        // За столько клеток от улицы ларёк ещё стоит у неё, а не во дворе
        private const float KioskReach = 24f;

        // На самом перекрёстке не останавливаются
        private const float CrossingDistance = 14f;

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public RoadsidePlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Автобус ходит в обе стороны, поэтому павильонов два
        public void AddBusStop(Vector2 place) {
            if (FindStreet(place) is not { } street) {
                return;
            }

            TryAddAlong(street.road, street.along, 1, GetStop);
            TryAddAlong(street.road, street.along + OppositeShift, -1, GetStop);
        }

        public void AddKiosk(Vector2 place) {
            FurniturePlan GetKiosk(Side side) => side == Side.South ? null : new FurniturePlan { Type = FurnitureType.Kiosk, View = _random.Next(100) };
            if (FindStreet(place) is { } street && street.distance < street.road.Reach + KioskReach) {
                int side = _random.Chance(0.5f) ? 1 : -1;
                if (!TryAddAlong(street.road, street.along, side, GetKiosk)) {
                    TryAddAlong(street.road, street.along, -side, GetKiosk);
                }

                return;
            }

            FurniturePlan kiosk = GetKiosk(Side.North);
            kiosk.Position = Vector2Int.RoundToInt(place);
            if (IsFree(kiosk)) {
                Add(kiosk);
            }
        }

        // side — с какой стороны от улицы стоит павильон: открыт он всегда к ней
        private static FurniturePlan GetStop(Side side) => side switch {
            Side.North => new FurniturePlan { Type = FurnitureType.BusStop },
            Side.South => new FurniturePlan { Type = FurnitureType.BusStopBack },
            _ => new FurniturePlan { Type = FurnitureType.BusStopSide, IsMirrored = side == Side.East }
        };

        private (RoadLine road, float along, float distance)? FindStreet(Vector2 place) {
            return _plan.Roads.Where(r => r.HasSidewalks).Select(r => (road: r, nearest: CityCurve.GetNearest(r.Points, place))).OrderBy(r => r.nearest.distance)
                .Select(r => ((RoadLine, float, float)?)(r.road, r.nearest.along, r.nearest.distance)).FirstOrDefault();
        }

        private bool TryAddAlong(RoadLine road, float along, int side, System.Func<Side, FurniturePlan> create) {
            float length = CityCurve.GetLength(road.Points);
            for (int shift = 0; shift <= MaxShift; shift += Step) {
                foreach (float at in new[] { along + shift, along - shift }) {
                    if (at < 0f || at > length) {
                        continue;
                    }

                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, at);
                    Vector2 normal = Vector2.Perpendicular(direction) * side;
                    bool isAcross = Mathf.Abs(normal.y) > Mathf.Abs(normal.x);
                    if (Mathf.Min(Mathf.Abs(normal.x), Mathf.Abs(normal.y)) > MaxSlant || IsNearCrossing(road, point)) {
                        continue;
                    }

                    Side place = isAcross ? normal.y > 0f ? Side.North : Side.South : normal.x > 0f ? Side.East : Side.West;
                    FurniturePlan item = create(place);
                    if (item != null && TryPlace(item, point, place, road)) {
                        Add(item);
                        return true;
                    }
                }
            }

            return false;
        }

        // Отъезжает от середины улицы, пока не окажется за тротуаром
        private bool TryPlace(FurniturePlan item, Vector2 point, Side side, RoadLine road) {
            Vector2Int away = side switch { Side.North => Vector2Int.up, Side.South => Vector2Int.down, Side.East => Vector2Int.right, _ => Vector2Int.left };
            Vector2Int size = item.Footprint.size;
            Vector2 corner = point - (Vector2)size / 2f + (Vector2)away * (away.y == 0 ? size.x : size.y) / 2f;
            const int slack = 3;
            for (int i = Mathf.FloorToInt(road.Reach); i <= road.Reach + slack; i++) {
                item.Position = Vector2Int.RoundToInt(corner + (Vector2)away * i);
                if (IsFree(item)) {
                    // Клетки дороги взяты с запасом: вплотную к тротуару на одну ближе
                    item.Position -= away;
                    return true;
                }
            }

            return false;
        }

        private bool IsNearCrossing(RoadLine road, Vector2 point) => _plan.Roads.Any(r => r != road && r.HasSidewalks && CityCurve.GetNearest(r.Points, point).distance < r.Reach + CrossingDistance);

        // Крыша дома, нарисованная за ним, закрыла бы павильон, и сам он не закрывает соседний
        private bool IsFree(FurniturePlan item) {
            RectInt area = item.Footprint, drawn = item.Drawn;
            return drawn.yMax <= _plan.Area.yMax && _plan.IsFree(area) && !_plan.Houses.Any(h => h.Drawn.Overlaps(area)) && !_plan.IsTouchingPavilion(drawn);
        }

        private void Add(FurniturePlan item) {
            _plan.AddObject(item);
            _plan.Pavilions.Add(item);
        }
    }
}
