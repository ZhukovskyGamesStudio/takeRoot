using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Окон в подвале нет: светильники по всем комнатам. Дальняя стена прохода занята трубами, там свет только под потолком,
    // как и там, куда светильник со стены не достаёт
    public class BasementLampsPlacer {
        // Одна лампа освещает кусок комнаты примерно такого размера
        private const float LitSize = 11f;

        // На столько клеток от стены светит светильник на ней
        private const float WallLampReach = 8f;

        // Дальше от своего места светильник не вешают: его угол остался бы тёмным, а рядом горели бы два
        private const float LongestShift = 3f;

        // Лестница поднимается к самому светильнику, даже когда стоит чуть дальше от стены
        private const int StairsGap = 1;

        private readonly HousePlan _plan;
        private readonly WallSpace _space;

        public BasementLampsPlacer(HousePlan plan) {
            _plan = plan;
            _space = new WallSpace(plan);
        }

        public void PlaceAll() {
            foreach (RoomPlan room in _plan.Rooms.Where(r => r.Type != RoomType.LiftShaft)) {
                RectInt bounds = room.Bounds;
                int columns = Mathf.CeilToInt(bounds.width / LitSize), rows = Mathf.CeilToInt(bounds.height / LitSize);
                List<float> centers = Enumerable.Range(0, columns).Select(x => bounds.xMin + (x + 0.5f) * bounds.width / columns - 0.5f).ToList();
                List<Vector2Int> onWalls = centers.Select(c => HangOnWall(room, c)).OfType<Vector2Int>().ToList();
                foreach (float center in centers) {
                    for (int y = 0; y < rows; y++) {
                        Vector2 position = new(center, bounds.yMin + (y + 0.5f) * bounds.height / rows - 0.5f);
                        if (!onWalls.Any(w => (w - position).magnitude <= WallLampReach)) {
                            Hang(room, position);
                        }
                    }
                }
            }
        }

        // Трубы проложены: светильник, который загородили они или сдвинутый шкаф, переезжает по той же стене, а если некуда — под потолок.
        // isBehindPipes — место на экране и где оно стоит вглубь
        public void MoveHidden(Func<Rect, float, bool> isBehindPipes) {
            foreach (WallItemPlan lamp in _plan.WallItems.Where(i => i.Type == WallItemType.BasementLamp).ToList()) {
                _plan.WallItems.Remove(lamp);
                RoomPlan room = _plan.Rooms.Find(r => r.Cells.Contains(lamp.Position + Vector2Int.down));
                if (!IsHidden(lamp.Position) && _space.IsFree(room, WallItemType.BasementLamp, lamp.Position)) {
                    _plan.WallItems.Add(lamp);
                    continue;
                }

                if (HangOnWall(room, lamp.Position.x, w => w.y == lamp.Position.y && Mathf.Abs(w.x - lamp.Position.x) <= LongestShift && !IsHidden(w)) == null) {
                    Hang(room, lamp.Position + Vector2.down * (WallLampReach / 2f));
                }
            }

            bool IsHidden(Vector2Int wall) {
                WallItemShape shape = WallItemShapes.Get(WallItemType.BasementLamp);
                float face = wall.y - 0.5f;
                return isBehindPipes(new Rect(wall.x - 0.5f, face + shape.Bottom, shape.Width, shape.Height), face);
            }
        }

        private void Hang(RoomPlan room, Vector2 position) {
            _plan.CeilingLamps.Add(room.Cells.OrderBy(c => (c - position).sqrMagnitude).ThenBy(c => c.x).ThenBy(c => c.y).First());
        }

        private Vector2Int? HangOnWall(RoomPlan room, float x, Func<Vector2Int, bool> isGood = null) {
            List<Vector2Int> places = _space.GetVisibleWalls(room).Where(w => !IsForPipes(w) && !IsBehindStairs(w) && isGood?.Invoke(w) != false && _space.IsFree(room, WallItemType.BasementLamp, w)).ToList();
            if (places.Count == 0) {
                return null;
            }

            Vector2Int place = places.OrderBy(p => Mathf.Abs(p.x - x)).ThenBy(p => p.x).ThenByDescending(p => p.y).First();
            _plan.WallItems.Add(new WallItemPlan { Type = WallItemType.BasementLamp, Position = place });
            return place;
        }

        private bool IsBehindStairs(Vector2Int wall) {
            return _plan.Stairs.Any(s => wall.x >= s.Area.xMin - StairsGap && wall.x < s.Area.xMax + StairsGap && wall.y >= s.Area.yMin && wall.y <= s.Area.yMax + StairsGap);
        }

        private bool IsForPipes(Vector2Int wall) => _plan.Mains.Contains(wall + Vector2Int.down);
    }
}