using System;
using System.Collections.Generic;
using CodeBase.Services;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survival {
    public class ComfortService : IComfortService {
        private const float LightWeight = 8f, SoilWeight = 4f, MessWeight = 4f, DarkWeight = 8f, LeisureWeight = 4f, NeighbourWeight = 1.5f, MaxNeighbours = 4f;
        private const float AnomalyWeight = 25f, DistanceWeight = 0.08f, MaxDistance = 70f, StoreyDistance = 12f;
        private const float OwnBedWeight = 6f, OtherBedWeight = 5f;
        private const float FilthWeight = 5f;
        private const int Mess = 3, Tries = 12, OutdoorTries = 24;
        private const int MinOutdoorDistance = 3, MaxOutdoorDistance = 25;

        private readonly SettlerComfort _comfort;
        private readonly IRoomService _rooms;
        private readonly IClimateService _climate;
        private readonly IWeatherService _weather;
        private readonly ITraitService _traits;
        private readonly IGridService _grid;
        private readonly IPathfindService _paths;
        private readonly RoomClutter _clutter;
        private readonly IFilthService _filth;
        private readonly Neighbourhood _neighbourhood;
        private readonly SoilMap _soil;
        private readonly GameClock _clock;
        private readonly MoodConfig _config;
        private readonly RescueSearch _rescue;
        private readonly Dictionary<Room, List<Vector2Int>> _cells = new();
        private readonly Dictionary<Bed, AI.Settler> _bedOwners = new();
        private readonly List<Func<Vector2Int, bool>> _badCells = new();
        private readonly List<Func<Room, bool>> _closedRooms = new();

        public ComfortService(SettlerComfort comfort, IRoomService rooms, IClimateService climate, IWeatherService weather, ITraitService traits, IGridService grid,
            IPathfindService paths, RoomClutter clutter, IFilthService filth, Neighbourhood neighbourhood, SoilMap soil, GameClock clock, MoodConfig config) {
            _comfort = comfort;
            _rooms = rooms;
            _climate = climate;
            _weather = weather;
            _traits = traits;
            _grid = grid;
            _paths = paths;
            _clutter = clutter;
            _filth = filth;
            _neighbourhood = neighbourhood;
            _soil = soil;
            _clock = clock;
            _config = config;
            _rescue = new RescueSearch(this, comfort, rooms, climate, weather, paths);
        }

        public float GetScore(AI.Settler settler, Vector2Int cell) {
            Room room = _rooms.Get(cell);
            float score = -_comfort.GetPenalty(settler, cell, room.IsOutdoors);
            if (settler.Race == Race.Plants) {
                score += _climate.GetLight(cell) * LightWeight + (_soil.IsSoil(cell) ? SoilWeight : 0f);
            }

            if (!room.IsOutdoors && _clutter.Get(room) >= Mess) {
                score += _traits.Has(settler, SettlerTrait.Hoarder) ? MessWeight : settler.Race == Race.Robots || _traits.Has(settler, SettlerTrait.Tidy) ? -MessWeight : 0f;
            }

            score -= (1f - _filth.GetCleanliness(room)) * FilthWeight;
            if (_traits.Has(settler, SettlerTrait.FearsDark) && _climate.GetLight(cell) < DarkThoughts.Dark) {
                score -= DarkWeight;
            }

            if (IsAny(_badCells, cell)) {
                score -= AnomalyWeight;
            }

            return score + GetCompanyScore(settler, room);
        }

        private float GetCompanyScore(AI.Settler settler, Room room) {
            bool isLoner = _traits.Has(settler, SettlerTrait.Loner);
            // На улице все «в одной комнате», а считать надо тех, кто рядом: это решают мысли, а не выбор места
            if (room.IsOutdoors) {
                return 0f;
            }

            float score = 0f;
            IReadOnlyList<ILeisurePlace> places = ActiveObjects<ILeisurePlace>.All;
            for (int i = 0; i < places.Count; i++) {
                score += places[i].Suits(settler) && _rooms.Get(places[i].Cell) == room ? LeisureWeight : 0f;
            }

            int others = _neighbourhood.CountIn(room) - (_rooms.Get(settler.PosOnGrid) == room ? 1 : 0);
            return score + Mathf.Min(others, MaxNeighbours) * (isLoner ? -NeighbourWeight * 2f : NeighbourWeight);
        }

        public bool TryFindPlace(AI.Settler settler, out Vector2Int cell, out float score, Func<Vector2Int, bool> isSuitable = null) {
            cell = default;
            score = float.NegativeInfinity;
            foreach ((Vector2Int place, float distance) in GetPlaces(settler, MaxDistance)) {
                if (isSuitable == null || isSuitable(place)) {
                    Compare(settler, place, distance, ref cell, ref score);
                }
            }

            return !float.IsNegativeInfinity(score);
        }

        public void AvoidCells(Func<Vector2Int, bool> isBad) => _badCells.Add(isBad);
        public void AvoidRooms(Func<Room, bool> isClosed) => _closedRooms.Add(isClosed);

        private static bool IsAny<T>(List<Func<T, bool>> rules, T place) {
            foreach (Func<T, bool> rule in rules) {
                if (rule(place)) {
                    return true;
                }
            }

            return false;
        }

        // Домой идут и через полгорода: ближе тёплого места может не быть
        public bool TryFindRescue(AI.Settler settler, out Vector2Int cell) => _rescue.TryFind(settler, GetPlaces(settler, float.MaxValue), out cell);

        private IEnumerable<(Vector2Int cell, float distance)> GetPlaces(AI.Settler settler, float maxDistance) {
            Vector2Int from = settler.PosOnGrid;
            int region = _paths.GetRegion(from), storey = Storeys.GetStorey(from.y);
            Vector2Int ground = new(from.x, Storeys.GetGroundY(from.y));
            IFogOfWarService fog = ServiceLocator.Container.Single<IFogOfWarService>();
            foreach (Room room in _rooms.Rooms) {
                if (IsAny(_closedRooms, room)) {
                    continue;
                }

                List<Vector2Int> cells = GetCells(room);
                float distance = GetDistance(ground, storey, cells[0], room.Storey);
                if (distance <= maxDistance && TryPickCell(settler, cells, region, fog, out Vector2Int place)) {
                    yield return (place, distance);
                }
            }

            for (int i = 0; i < OutdoorTries; i++) {
                Vector2 way = Random.insideUnitCircle.normalized * Random.Range(MinOutdoorDistance, MaxOutdoorDistance);
                Vector2Int place = ground + Vector2Int.RoundToInt(way);
                if (_rooms.Get(place).IsOutdoors && _paths.GetRegion(place) == region && IsFree(place, settler) && fog.IsExplored(settler.Race, place)) {
                    yield return (place, GetDistance(ground, storey, place, 0));
                }
            }
        }

        private void Compare(AI.Settler settler, Vector2Int place, float distance, ref Vector2Int best, ref float bestScore) {
            float score = GetScore(settler, place) - distance * DistanceWeight;
            if (score > bestScore) {
                best = place;
                bestScore = score;
            }
        }

        // Комната часто открыта лишь наполовину, поэтому неизвестную клетку пропускаем, а не бракуем всю комнату
        private bool TryPickCell(AI.Settler settler, List<Vector2Int> cells, int region, IFogOfWarService fog, out Vector2Int cell) {
            for (int i = 0; i < Tries; i++) {
                cell = cells[Random.Range(0, cells.Count)];
                if (fog.IsExplored(settler.Race, cell) && _paths.GetRegion(cell) == region && IsFree(cell, settler)) {
                    return true;
                }
            }

            cell = default;
            return false;
        }

        private static float GetDistance(Vector2Int ground, int storey, Vector2Int to, int toStorey) {
            return (new Vector2Int(to.x, Storeys.GetGroundY(to.y)) - ground).magnitude + Mathf.Abs(toStorey - storey) * StoreyDistance;
        }

        private List<Vector2Int> GetCells(Room room) {
            if (!_cells.TryGetValue(room, out List<Vector2Int> cells)) {
                _cells[room] = cells = new List<Vector2Int>(room.Cells);
            }

            return cells;
        }

        public bool IsHarmful(AI.Settler settler, Vector2Int cell) {
            float temperature = _climate.GetTemperature(cell);
            (float min, float max) = _comfort.GetDanger(settler);
            return temperature < min || temperature > max || IsBadWeather(settler) && _rooms.Get(cell).IsOutdoors;
        }

        public bool IsBadWeather(AI.Settler settler) => settler.Race == Race.Robots ? _comfort.IsRaining : _weather.Weather.Value == WeatherType.CopperRain;

        // Растения живут по солнцу и ложатся ночью, а роботы работают, пока не устанут, хоть всю ночь
        public bool WantsToSleep(AI.Settler settler) {
            return settler.Data.needs.Value.Energy.IsTired || IsBedtime(settler);
        }

        public bool IsBedtime(AI.Settler settler) {
            if (settler.Race != Race.Plants || settler.Data.needs.Value.Energy.currentEnergy >= _config.BedtimeEnergy || _weather.Weather.Value == WeatherType.SecondMoon) {
                return false;
            }

            float shift = _traits.Has(settler, SettlerTrait.NightOwl) ? 4f : _traits.Has(settler, SettlerTrait.EarlyBird) ? -2f : 0f;
            return _clock.IsBetween((_config.BedtimeFrom + shift) % GameClock.HoursInDay, _config.BedtimeTo + shift);
        }

        public Bed FindBed(AI.Settler settler) {
            Bed best = null;
            float bestScore = float.NegativeInfinity;
            IReadOnlyList<Bed> beds = ActiveObjects<Bed>.All;
            for (int i = 0; i < beds.Count; i++) {
                Bed bed = beds[i];
                if (!bed.IsFree && settler.Data.targets.Bed != bed || bed.Race != settler.Race || !settler.Mover.HasPath(bed.NearPos.position)) {
                    continue;
                }

                Vector2Int cell = Vector2Int.RoundToInt(bed.NearPos.position);
                if (IsHarmful(settler, cell)) {
                    continue;
                }

                float score = GetScore(settler, cell) + GetOwnerScore(settler, bed);
                if (score > bestScore) {
                    best = bed;
                    bestScore = score;
                }
            }

            return best;
        }

        // Спят каждый в своей, а в чужую ложатся, только если больше негде
        private float GetOwnerScore(AI.Settler settler, Bed bed) {
            if (!_bedOwners.TryGetValue(bed, out AI.Settler owner) || owner == null || owner.Data.Dead) {
                return 0f;
            }

            return owner == settler ? OwnBedWeight : -OtherBedWeight;
        }

        public void ClaimBed(AI.Settler settler, Bed bed) {
            bed.SetSettler(settler);
            if (!_bedOwners.TryGetValue(bed, out AI.Settler owner) || owner == null || owner.Data.Dead) {
                _bedOwners[bed] = settler;
            }
        }

        public bool IsFree(Vector2Int cell, AI.Settler settler) {
            Vector3 position = new(cell.x, cell.y);
            if (_grid.IsOccupiedPos(position) || _grid.IsPlannedPos(position)) {
                return false;
            }

            IReadOnlyList<AI.Settler> all = ActiveObjects<AI.Settler>.All;
            for (int i = 0; i < all.Count; i++) {
                if (all[i] != settler && all[i].IsReady && all[i].PosOnGrid == cell) {
                    return false;
                }
            }

            return true;
        }
    }
}
