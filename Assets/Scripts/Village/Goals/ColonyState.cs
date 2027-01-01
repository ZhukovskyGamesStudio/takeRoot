using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Что уже есть у поселения: берётся из настоящих предметов на карте, а не из счётчиков
    public class ColonyState {
        private readonly GoalsConfig _config;
        private readonly IRoomService _rooms;
        private readonly IClimateService _climate;
        private readonly IFogOfWarService _fog;
        private readonly IResourceManager _resources;
        private readonly PlacedHouse _home;
        private readonly List<ResourceData> _sproutCost;
        private readonly GameClock _time;

        // По одной клетке из каждой комнаты дома
        private List<Vector2Int> _homeCells;

        // То же самое по каждому чужому дому
        private List<List<Vector2Int>> _houses;

        public ColonyState(GoalsConfig config, IRoomService rooms, IClimateService climate, IFogOfWarService fog, IResourceManager resources, PlacedHouse home, List<ResourceData> sproutCost, GameClock time) {
            _config = config;
            _rooms = rooms;
            _climate = climate;
            _fog = fog;
            _resources = resources;
            _home = home;
            _sproutCost = sproutCost;
            _time = time;
        }

        public int CountBeds(Race race) => ActiveObjects<Bed>.All.Count(b => b.Race == race);

        // Своя кровать в комнате, где растение не замёрзнет
        public int CountWarmBeds() => ActiveObjects<Bed>.All.Count(b => b.Race == Race.Plants && IsWarmInside(Vector2Int.RoundToInt(b.transform.position)));

        public int CountWater() => Mathf.FloorToInt(ActiveObjects<Cooler>.All.Sum(c => c.GetComponent<WaterLevel>().CurrentWater.Value) + ActiveObjects<WaterTank>.All.Sum(t => t.Water));

        // На сколько дней хватит воды из кулеров и баков, если новой не будет
        public float CountWaterDays() {
            float daily = 0f;
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (settler.Race == Race.Plants && !settler.Data.Dead) {
                    daily -= settler.Data.needs.Value.SatietyData.satietyChange / settler.Data.needsUpdateCooldown;
                }
            }

            float coolers = ActiveObjects<Cooler>.All.Sum(c => c.GetComponent<WaterLevel>().CurrentWater.Value);
            Cooler sample = ActiveObjects<Cooler>.All.FirstOrDefault();
            if (daily <= 0f || sample == null) {
                return float.MaxValue;
            }

            daily *= GameCalendar.HoursInDay / _time.ToHours(1f) * sample.WaterLevelChange / sample.SatietyChange;
            return (coolers + ActiveObjects<WaterTank>.All.Sum(t => t.Stored)) / daily;
        }

        // Заряд в своих батареях. Городская розетка не в счёт: зимой её не будет
        public int CountCharge() => Mathf.FloorToInt(ActiveObjects<IChargingPlace>.All.OfType<ElectricityLevel>().Sum(e => e.CurrentElectricity.Value));

        public bool HasLivePlace(Race race) {
            foreach (IChargingPlace place in ActiveObjects<IChargingPlace>.All) {
                if (place.HasElectricity && place.IsKnownTo(race)) {
                    return true;
                }
            }

            return false;
        }

        // Растопленная печка в доме, а не батарея отопления: та остынет вместе с городом
        public bool HasOwnHeat() {
            foreach (IClimateSource source in ActiveObjects<IClimateSource>.All) {
                if (source is Burner and not Generator && source.Heat > 0f && !_rooms.Get(source.Cell).IsOutdoors) {
                    return true;
                }
            }

            return false;
        }

        public int CountFuel() {
            Dictionary<ResourceType, int> total = _resources.TotalResources();
            return total.GetValueOrDefault(ResourceType.Coal) + total.GetValueOrDefault(ResourceType.Planks) + total.GetValueOrDefault(ResourceType.Biofuel);
        }

        // На сколько часов хватит всего топлива одной печке
        public float CountFuelHours() {
            Burner stove = ActiveObjects<Burner>.All.FirstOrDefault(b => b is not Generator);
            return stove == null ? 0f : stove.CountHours(_resources.TotalResources());
        }

        public bool HasSeedsForSprout() {
            Dictionary<ResourceType, int> total = _resources.TotalResources();
            return _sproutCost.All(c => total.GetValueOrDefault(c.ResourceType) >= c.Amount);
        }

        // Где спит больше всего поселенцев расы. null, если спят на улице
        public Room FindBedroom(Race race) {
            return ActiveObjects<Bed>.All.Where(b => b.Race == race).Select(b => _rooms.Get(Vector2Int.RoundToInt(b.transform.position))).Where(r => !r.IsOutdoors).GroupBy(r => r).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;
        }

        private List<Vector2Int> HomeCells => _homeCells ??= _rooms.Rooms.Where(r => r.House == _home && r.Storey >= 0).Select(GetMiddle).ToList();
        public int RoomsAtHome => HomeCells.Count;

        public int CountExploredRooms() {
            return HomeCells.Count(c => _fog.IsExplored(Race.Plants, c) || _fog.IsExplored(Race.Robots, c));
        }

        public int CountExploredHouses() {
            _houses ??= _rooms.Rooms.Where(r => r.House != _home && r.Storey >= 0).GroupBy(r => r.House).Select(g => g.Select(GetMiddle).ToList()).ToList();
            return _houses.Count(h => h.Any(c => _fog.IsExplored(Race.Plants, c) || _fog.IsExplored(Race.Robots, c)));
        }

        public Vector2Int GetMiddle(Room room) {
            Vector2 center = StartPlaces.GetCenter(room.Cells);
            return room.Cells.OrderBy(c => (c - center).sqrMagnitude).First();
        }

        private bool IsWarmInside(Vector2Int cell) => !_rooms.Get(cell).IsOutdoors && _climate.GetTemperature(cell) >= _config.WarmRoom;
    }
}
