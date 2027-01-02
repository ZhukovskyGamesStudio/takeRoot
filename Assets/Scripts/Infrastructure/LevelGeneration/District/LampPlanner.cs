using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Столбы и фонари вдоль улиц, высокие фонари во дворах
    public class LampPlanner {
        public const float PoleDistance = 56f, LampDistance = 44f, TallLampDistance = 55f;

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public LampPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Вдоль улицы у самой обочины: столбы с одной стороны, фонари с другой
        public void AddAlongRoads(FurnitureType type, float distance, int side, System.Func<RoadLine, bool> isSuitable) {
            // Столб лучше отодвинуть от обочины или поставить через дорогу, чем пропустить: без него линия обрывается
            (int, float)[] places = type == FurnitureType.PowerPole ? new[] { (side, 1.6f), (side, 2.6f), (side, 3.6f), (-side, 1.6f), (-side, 2.6f), (-side, 3.6f) } : new[] { (side, 1.6f) };
            foreach (RoadLine road in _plan.Roads.Where(isSuitable)) {
                float length = CityCurve.GetLength(road.Points);
                for (float along = _random.Range(4f, distance); along < length; along += distance) {
                    TryAddAt(road, along);
                }
            }

            void TryAddAt(RoadLine road, float along) {
                foreach ((int at, float gap) in places) {
                    for (float shift = 0f; shift < distance / 2f; shift += 2f) {
                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along + shift);
                        Vector2Int cell = Vector2Int.RoundToInt(point + Vector2.Perpendicular(direction) * at * (road.Reach + gap));
                        if (!IsNearBench(cell) && !IsAtPlayground(cell) && IsClearForLamp(cell) && (type != FurnitureType.PowerPole || !IsBelowDoor(cell)) && TryAdd(type, cell.x, cell.y)) {
                            return;
                        }
                    }
                }
            }
        }

        // Плафон смотрит вправо, поэтому у проезда вглубь экрана столб стоит слева. Где вдоль проезда идёт тротуар — за ним
        public void AddYardLamps() {
            foreach (RoadLine drive in _plan.Roads.Where(r => r.IsDrive && !r.IsPocket)) {
                float length = CityCurve.GetLength(drive.Points);
                for (float along = _random.Range(4f, TallLampDistance / 2f); along < length; along += TallLampDistance) {
                    TryAddYardLamp(drive, along, length);
                }
            }
        }

        private void TryAddYardLamp(RoadLine drive, float from, float length) {
            const float step = 2f, atKerb = 1.6f, behindFootway = 3.4f;
            foreach (int side in new[] { -1, 1 }) {
                for (float along = from; along < Mathf.Min(length, from + TallLampDistance / 2f); along += step) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(drive.Points, along);
                    Vector2 normal = Mathf.Abs(direction.y) > Mathf.Abs(direction.x) ? new Vector2(Mathf.Abs(direction.y), -direction.x * Mathf.Sign(direction.y)) : new Vector2(-direction.y * Mathf.Sign(direction.x), Mathf.Abs(direction.x));
                    foreach (float gap in new[] { atKerb, behindFootway }) {
                        Vector2Int cell = Vector2Int.RoundToInt(point + normal * (side * (drive.Reach + gap)));
                        if (!IsNearBench(cell) && !IsAtPlayground(cell) && !IsBelowDoor(cell) && !IsBelowBench(cell) && IsClearForLamp(cell) && TryAdd(FurnitureType.TallLamp, cell.x, cell.y)) {
                            return;
                        }
                    }
                }
            }
        }

        // Столб вплотную к лавочке закрывал бы её или торчал из спинки, а перед ней перечёркивал бы дорожку
        private bool IsNearBench(Vector2Int cell) {
            const int distance = 3, front = 10;
            return _plan.Objects.Where(o => o.Type == FurnitureType.Bench).Select(o => o.Footprint)
                .Any(b => cell.x >= b.xMin - distance && cell.x < b.xMax + distance && cell.y >= b.yMin - front && cell.y < b.yMax + distance);
        }

        private bool IsBelowBench(Vector2Int cell) {
            const int height = 17;
            return _plan.Objects.Any(o => o.Type == FurnitureType.Bench && cell.x >= o.Footprint.xMin - 1 && cell.x <= o.Footprint.xMax && o.Position.y - cell.y is >= 0 and < height);
        }

        // Не на дорожке, не в палисаднике, не перед баками, киоском или шкафом и не рядом с другим фонарём
        private bool IsClearForLamp(Vector2Int cell) {
            // Столб стоит на газоне за бордюром, а не посреди стоянки
            const float kerb = 0.8f;
            if (_plan.Houses.Any(h => h.Area.Contains(cell)) || _plan.Lots.Any(l => l.Contains(cell)) || _plan.Roads.Any(r => CityCurve.IsNear(r.Points, cell, r.Width / 2f + kerb))) {
                return false;
            }

            const int apart = 20, toPlants = 2, height = 17, behind = 5;
            const float toWay = 1.3f;
            return !_plan.Trails.Any(t => CityCurve.IsNear(t.Points, cell, t.HalfWidth + toWay)) && !_plan.Objects.Any(o => {
                RectInt area = o.Footprint;
                switch (o.Type) {
                    case FurnitureType.Lamppost or FurnitureType.TallLamp or FurnitureType.PowerPole:
                        return (o.Position - cell).sqrMagnitude < apart * apart;
                    case FurnitureType.FlowerStrip or FurnitureType.Bush or FurnitureType.LowFenceEnd or FurnitureType.LowFenceGreen or FurnitureType.LowFenceBlue or FurnitureType.LowFenceYellow:
                        return new RectInt(area.xMin - toPlants, area.yMin - toPlants, area.width + 2 * toPlants, area.height + 2 * toPlants).Contains(cell);
                    case FurnitureType.TransformerKiosk or FurnitureType.GasCabinet:
                        return new RectInt(area.xMin - 4, area.yMin - height, area.width + 5, height + o.Drawn.height).Contains(cell);
                    default:
                        return false;
                }
            }) && !_plan.Objects.Any(o => o.Type == FurnitureType.TrashSite && new RectInt(o.Footprint.xMin - 4, o.Footprint.yMin - height, o.Footprint.width + 7, height + o.Drawn.height + behind).Contains(cell));
        }

        // Высокий столб ниже подъезда по экрану закрыл бы дверь, а плафон — вывеску над ней
        private bool IsBelowDoor(Vector2Int cell) {
            const int height = 22, left = 3, right = 4;
            return _plan.Houses.Any(h => h.Plan.Passages.Any(p => p.IsEntrance && p.Outside == Side.South && cell.x + right >= h.Position.x + p.Area.xMin && cell.x - left < h.Position.x + p.Area.xMax && h.Position.y + p.Area.yMin - cell.y is >= 0 and < height));
        }

        // Столб не стоит на бортике площадки и не торчит из крыши веранды
        private bool IsAtPlayground(Vector2Int cell) {
            const int distance = 2, behind = 3;
            return _plan.Surfaces.Any(s => new RectInt(s.xMin - distance, s.yMin - distance, s.width + 2 * distance, s.height + 2 * distance).Contains(cell)) ||
                   _plan.Objects.Any(o => o.Type == FurnitureType.ShadePavilion && new RectInt(o.Drawn.xMin - 1, o.Drawn.yMin, o.Drawn.width + 2, o.Drawn.height + behind).Contains(cell));
        }

        private bool TryAdd(FurnitureType type, int x, int y) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            if (!_plan.IsFree(item.Footprint) || type != FurnitureType.RegularTree && _plan.IsTouchingPavilion(item.Drawn)) {
                return false;
            }

            _plan.AddObject(item);
            return true;
        }
    }
}
