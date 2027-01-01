using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Что уже есть у поселения: берётся из настоящих предметов на карте, а не из счётчиков
    public class ColonyState {
        private readonly IRoomService _rooms;
        private readonly IFogOfWarService _fog;
        private readonly PlacedHouse _home;

        // По одной клетке из каждой комнаты дома
        private List<Vector2Int> _homeCells;

        // То же самое по каждому чужому дому
        private List<List<Vector2Int>> _houses;

        public ColonyState(IRoomService rooms, IFogOfWarService fog, PlacedHouse home) {
            _rooms = rooms;
            _fog = fog;
            _home = home;
        }

        public int CountBeds(Race race) => ActiveObjects<Bed>.All.Count(b => b.Race == race);

        public int CountWater() => Mathf.FloorToInt(ActiveObjects<Cooler>.All.Sum(c => c.GetComponent<WaterLevel>().CurrentWater.Value) + ActiveObjects<WaterTank>.All.Sum(t => t.Water));

        // Заряд в своих батареях. Городская розетка не в счёт: зимой её не будет
        public int CountCharge() => Mathf.FloorToInt(ActiveObjects<IChargingPlace>.All.OfType<ElectricityLevel>().Sum(e => e.CurrentElectricity.Value));

        private List<Vector2Int> HomeCells => _homeCells ??= _rooms.Rooms.Where(r => r.House == _home && r.Storey >= 0).Select(GetMiddle).ToList();

        public int CountExploredRooms() {
            return HomeCells.Count(c => _fog.IsExplored(Race.Plants, c) || _fog.IsExplored(Race.Robots, c));
        }

        public int CountExploredHouses() {
            _houses ??= _rooms.Rooms.Where(r => r.House != _home && r.Storey >= 0).GroupBy(r => r.House).Select(g => g.Select(GetMiddle).ToList()).ToList();
            return _houses.Count(h => h.Any(c => _fog.IsExplored(Race.Plants, c) || _fog.IsExplored(Race.Robots, c)));
        }

        private static Vector2Int GetMiddle(Room room) {
            Vector2 center = StartPlaces.GetCenter(room.Cells);
            return room.Cells.OrderBy(c => (c - center).sqrMagnitude).First();
        }
    }
}
