using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Какие двери выломаны ещё до начала игры. Зависит только от места двери, поэтому на одном сиде всегда одинаково
    public class DoorPlanner {
        private readonly LootConfig _config;
        private readonly PlacedHouse _start;
        private readonly int _startFlat;

        public DoorPlanner(LootConfig config, DistrictPlan plan) {
            _config = config;
            _start = plan.StartHouse;
            _startFlat = _start.GetStartRoom().Flat;
        }

        public bool IsOpen(PlacedHouse house, HousePlan plan, PassagePlan door, Vector2Int position) {
            // Вторая створка открыта вместе с первой
            Vector2Int place = position + door.Area.position - (door.IsMirrored ? new Vector2Int(door.Area.width, 0) : Vector2Int.zero);
            return IsNeededAtStart(house, plan, door) || CellHash.GetShare(place) < GetOpenShare(plan, door);
        }

        // Из стартового дома можно сразу выйти на улицу, в подъезд, в подвал и в свою квартиру
        private bool IsNeededAtStart(PlacedHouse house, HousePlan plan, PassagePlan door) {
            if (house != _start || door.Door == FurnitureType.StorageDoor) {
                return false;
            }

            (int front, int back) = GetFlats(plan, door);
            return door.IsEntrance || plan.IsBasement || front == 0 && back == 0 || plan == house.Plan && (front == _startFlat || back == _startFlat);
        }

        private float GetOpenShare(HousePlan plan, PassagePlan door) {
            switch (door.Door) {
                case FurnitureType.StorageDoor:
                    return _config.OpenStorages;
                case FurnitureType.BasementDoor:
                    return _config.OpenBasements;
                case FurnitureType.ShopDoor or FurnitureType.SideShopDoor:
                    return _config.OpenShops;
                case FurnitureType.GarageGate or FurnitureType.ShedDoor:
                    return _config.OpenGarages;
                case FurnitureType.TransformerDoor or FurnitureType.HeatPointDoor:
                    return 0f;
            }

            if (door.IsEntrance) {
                return _config.OpenEntrances;
            }

            (int front, int back) = GetFlats(plan, door);
            return front == back ? _config.OpenRooms : _config.OpenFlats;
        }

        // Номера квартир по обе стороны двери, 0 — подъезд или отдельный дом
        private static (int front, int back) GetFlats(HousePlan plan, PassagePlan door) {
            return (GetFlat(door.Area.position + Vector2Int.down), GetFlat(door.Area.position + Vector2Int.up));

            int GetFlat(Vector2Int cell) => plan.GetRoom(cell)?.Flat ?? 0;
        }
    }
}
