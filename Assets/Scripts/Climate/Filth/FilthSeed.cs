using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Чем успели зарасти дома до начала игры. Всё решает место, поэтому у обоих игроков одно и то же
    public class FilthSeed {
        // Грязь лежит пятнами примерно такой ширины, у стен её больше
        private const int PatchSize = 5, HouseSalt = 11, PatchSalt = 12, CellSalt = 13, KindSalt = 14, KindCellSalt = 15;
        private const float PatchWeight = 0.65f, NearWall = 0.08f, Middle = 0.52f, Spread = 0.155f, LevelStep = 0.07f, MinHouse = 0.5f, MaxHouse = 1.5f;

        private static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        private readonly FilthConfig _config;
        private readonly DistrictPlan _plan;
        private readonly IRoomService _rooms;
        private readonly Action<Vector2Int, int, FilthKind> _add;

        public FilthSeed(FilthConfig config, DistrictPlan plan, IRoomService rooms, Action<Vector2Int, int, FilthKind> add) {
            _config = config;
            _plan = plan;
            _rooms = rooms;
            _add = add;
        }

        public void Sow() {
            HashSet<Vector2Int> taken = FindFurniture();
            foreach (Room room in _rooms.Rooms.Where(r => !_config.EarthRooms.Contains(r.Plan.Type))) {
                float house = Mathf.Lerp(MinHouse, MaxHouse, GetShare(room.House.Position, HouseSalt));
                bool isCommon = _config.CommonRooms.Contains(room.Plan.Type);
                float dirty = (room.House == _plan.StartHouse ? _config.StartHome : _config.Abandoned * house) * (isCommon ? _config.CommonPlaces : 1f);
                foreach (Vector2Int cell in room.Cells.Where(c => !taken.Contains(c))) {
                    Sow(room, cell, dirty, isCommon);
                }
            }
        }

        private void Sow(Room room, Vector2Int cell, float dirty, bool isCommon) {
            float filth = GetPatch(cell, PatchSalt) * PatchWeight + GetShare(cell, CellSalt) * (1f - PatchWeight) + (Sides.Any(s => !room.Cells.Contains(cell + s)) ? NearWall : 0f);
            float excess = filth - GetThreshold(dirty);
            if (excess > 0f) {
                // Вид меняется плавно, как и густота: ровной границы между землёй и пылью не бывает
                float earth = GetPatch(cell, KindSalt) * PatchWeight + GetShare(cell, KindCellSalt) * (1f - PatchWeight);
                bool isDirt = earth < (isCommon ? 0.59f : 0.4f);
                _add(cell, Mathf.Min(1 + Mathf.FloorToInt(excess / LevelStep), FilthChunk.MaxLevel), isDirt ? FilthKind.Dirt : FilthKind.Litter);
            }
        }

        // Сумма случайностей лежит колоколом: выше этого порога оказывается примерно нужная доля клеток
        private static float GetThreshold(float share) => Middle + Spread * (Mathf.Sqrt(0.514f - 1.664f * Mathf.Log(Mathf.Clamp(share * 2f, 0.001f, 1f))) - 0.717f) / 0.832f;

        // Плавный рисунок пятен: между случайными числами в узлах сетки
        private static float GetPatch(Vector2Int cell, int salt) {
            Vector2 place = (Vector2)cell / PatchSize;
            Vector2Int corner = Vector2Int.FloorToInt(place);
            Vector2 part = place - corner;
            part = new Vector2(Mathf.SmoothStep(0f, 1f, part.x), Mathf.SmoothStep(0f, 1f, part.y));
            float low = Mathf.Lerp(GetShare(corner, salt), GetShare(corner + Vector2Int.right, salt), part.x);
            float high = Mathf.Lerp(GetShare(corner + Vector2Int.up, salt), GetShare(corner + Vector2Int.one, salt), part.x);
            return Mathf.Lerp(low, high, part.y);
        }

        // Ковёр пачкают, а под шкаф не заглянуть
        private HashSet<Vector2Int> FindFurniture() {
            HashSet<Vector2Int> taken = new();
            foreach (PlacedHouse house in _plan.Houses) {
                int storey = 0;
                foreach (HousePlan plan in house.Plan.AllStoreys) {
                    AddFurniture(taken, plan, house.Position, storey++);
                }

                if (house.Plan.Basement != null) {
                    AddFurniture(taken, house.Plan.Basement, house.Position, Storeys.Basement);
                }
            }

            return taken;
        }

        private static void AddFurniture(HashSet<Vector2Int> taken, HousePlan plan, Vector2Int position, int storey) {
            Vector2Int shift = position + Vector2Int.up * (storey * Storeys.MapOffset);
            foreach (RectInt area in plan.Furniture.Where(f => !FurnitureShapes.IsFlat(f.Type)).Select(f => f.Footprint).Concat(plan.AllStairs.Select(s => s.Area))) {
                foreach (Vector2Int cell in area.GetCells()) {
                    taken.Add(cell + shift);
                }
            }
        }

        private static float GetShare(Vector2Int cell, int salt) => (CellHash.Get(cell, salt) & 0xffff) / 65536f;
    }
}
