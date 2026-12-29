using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Что уже занято на стенах дома: окна, двери, высокая мебель перед стеной и то, что повесили раньше
    public class WallSpace {
        // Окно и шторы с карнизом, дверь с наличником
        private static readonly Rect Window = Rect.MinMaxRect(0f, 1.6f, 3f, 4.65f);
        private static readonly Rect Curtains = Rect.MinMaxRect(-0.4f, 0.3f, 3.4f, 5.25f);
        private const float DoorHeight = 4.2f, DoorFrameWidth = 0.2f;

        // Целая стена вместе с верхом закрывает столько клеток позади себя
        private const int WallHeight = 7;

        private readonly HousePlan _plan;

        public WallSpace(HousePlan plan) {
            _plan = plan;
        }

        // Стены, которые видно из комнаты: та её сторона, что дальше от камеры
        public IEnumerable<Vector2Int> GetVisibleWalls(RoomPlan room) {
            return _plan.Walls.Where(w => room.Cells.Contains(w + Vector2Int.down));
        }

        // cornerGap — сколько клеток оставить до угла комнаты, gap — просвет до соседних предметов
        public bool IsFree(RoomPlan room, WallItemType type, Vector2Int position, int cornerGap = 1, float gap = 0.25f) {
            WallItemShape shape = WallItemShapes.Get(type);
            for (int x = position.x - cornerGap; x < position.x + shape.Width + cornerGap; x++) {
                Vector2Int front = new(x, position.y - 1);
                bool isWall = _plan.Walls.Contains(front + Vector2Int.up) || _plan.IsPassage(front + Vector2Int.up);
                if (!isWall || !room.Cells.Contains(front)) {
                    return false;
                }
            }

            for (int x = position.x; x < position.x + shape.Width; x++) {
                if (!_plan.Walls.Contains(new Vector2Int(x, position.y)) || !shape.IsLow && IsHiddenByWall(new Vector2Int(x, position.y), shape.Bottom)) {
                    return false;
                }
            }

            Rect area = shape.GetArea(position.x);
            return !IsBehindFurniture(room, position.y, area) && !IsNearOther(position.y, area, gap);
        }

        // Наружная сторона передней стены
        public bool IsFreeOutside(WallItemType type, Vector2Int position, float gap) {
            WallItemShape shape = WallItemShapes.Get(type);
            bool isFacade = Enumerable.Range(position.x, shape.Width)
                .Select(x => new Vector2Int(x, position.y))
                .All(c => _plan.Walls.Contains(c) && !_plan.IsInside(c + Vector2Int.down));
            return isFacade && !IsNearOther(position.y, shape.GetArea(position.x), gap);
        }

        // Над проёмом с дверью стена тоже есть
        private bool IsHiddenByWall(Vector2Int cell, float bottom) {
            for (int distance = 1; distance < WallHeight && WallHeight - distance > bottom; distance++) {
                Vector2Int front = cell + Vector2Int.down * distance;
                if (_plan.Walls.Contains(front)) {
                    return true;
                }

                foreach (PassagePlan passage in _plan.Passages) {
                    if (passage.IsInHorizontalWall && passage.Area.Contains(front)) {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool IsBehindFurniture(RoomPlan room, int wallY, Rect area) {
            foreach (FurniturePlan item in _plan.Furniture) {
                FurnitureShape shape = FurnitureShapes.Get(item.Type);
                float height = item.Position.y + shape.Height - wallY;
                if (height <= 0f) {
                    continue;
                }

                RectInt footprint = shape.GetFootprint(item.Position);
                if (new Rect(footprint.xMin, 0f, footprint.width, height).Overlaps(area) && room.Cells.Contains(footprint.position)) {
                    return true;
                }
            }

            return GetStairs(wallY).Any(s => s.Overlaps(area));
        }

        // Лестница закрывает стену за собой целиком, а люк лежит на полу
        private IEnumerable<Rect> GetStairs(int wallY) {
            foreach (StairsPlan stairs in _plan.AllStairs.Where(s => s.Area.yMax == wallY && !s.IsLadder)) {
                yield return new Rect(stairs.Area.xMin, 0f, stairs.Area.width, WallHeight);
            }
        }

        private bool IsNearOther(int wallY, Rect area, float gap) {
            Rect withGap = new(area.x - gap, area.y, area.width + gap * 2, area.height);
            IEnumerable<Rect> windows = _plan.Windows.Where(w => w.Position.y == wallY).Select(w => {
                Rect window = w.Curtains == CurtainsType.None ? Window : Curtains;
                window.x += w.Position.x;
                return window;
            });
            IEnumerable<Rect> doors = _plan.Passages.Where(p => p.IsInHorizontalWall && p.Area.y == wallY)
                .Select(p => new Rect(p.Area.x - DoorFrameWidth, 0f, p.Area.width + DoorFrameWidth * 2, DoorHeight));
            IEnumerable<Rect> items = _plan.WallItems.Where(i => i.Position.y == wallY).Select(i => WallItemShapes.Get(i.Type).GetArea(i.Position.x));
            // Всё, что ниже перил и над ними, с улицы закрывает балкон
            IEnumerable<Rect> balconies = _plan.Balconies.Where(b => b.Position.y == wallY).Select(b => new Rect(b.Position.x, 0f, BalconyPlan.Width, DoorHeight));
            return windows.Concat(doors).Concat(items).Concat(balconies).Any(r => r.Overlaps(withGap));
        }
    }
}
