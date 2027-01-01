using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    public class WaterSupplyService : IWaterSupplyService {
        // Столько снега уже можно набрать и растопить
        private const float EnoughSnow = 0.2f, NoticeInterval = 120f;
        private const int SearchRadius = 40, Sides = 4;

        private readonly ICityDecayService _city;
        private readonly IWeatherService _weather;
        private readonly INotificationsService _notifications;
        private readonly IRoomService _rooms;
        private readonly IComfortService _comfort;
        private readonly IPathfindService _paths;
        private readonly Vector2Int?[] _nearest = new Vector2Int?[Sides];
        private float _nextNoticeTime;

        public bool HasOpenWater => _weather.SnowCover > EnoughSnow || _weather.Weather.Value.IsWet();
        private static WaterTank FullTank => ActiveObjects<WaterTank>.All.FirstOrDefault(t => t.HasWater);

        public WaterSupplyService(ICityDecayService city, IWeatherService weather, INotificationsService notifications, IRoomService rooms, IComfortService comfort, IPathfindService paths) {
            _city = city;
            _weather = weather;
            _notifications = notifications;
            _rooms = rooms;
            _comfort = comfort;
            _paths = paths;
        }

        public bool HasWater(Vector2Int cell) {
            bool hasWater = IsFree(cell) || FullTank != null;
            if (!hasWater && !HasOpenWater && Time.unscaledTime >= _nextNoticeTime) {
                _nextNoticeTime = Time.unscaledTime + NoticeInterval;
                _notifications.Show(NotificationType.Alarm, "Воду взять негде");
            }

            return hasWater;
        }

        public bool TryTake(Vector2Int cell, float amount) {
            if (IsFree(cell)) {
                return true;
            }

            WaterTank tank = FullTank;
            if (tank == null) {
                return false;
            }

            tank.Take(amount);
            return true;
        }

        // Ближайшее по прямой бывает за глухой стеной, поэтому с каждой стороны берём по клетке и сравниваем дороги
        public bool TryFindOpenWater(AI.Settler settler, out Vector2Int cell) {
            cell = default;
            // Ржаветь под дождём или жечь листья ради ведра воды никто не пойдёт
            if (!HasOpenWater || _comfort.IsBadWeather(settler)) {
                return false;
            }

            Vector2Int from = settler.PosOnGrid;
            if (_rooms.Get(from).IsOutdoors && _paths.GetRegion(from) >= 0) {
                cell = from;
                return true;
            }

            FindNearest(settler, from);
            int shortest = int.MaxValue;
            foreach (Vector2Int? near in _nearest) {
                if (near != null && _paths.FindPath(from, near.Value, settler.Mover as IPathfinderUser) is { } path && path.Count < shortest) {
                    shortest = path.Count;
                    cell = near.Value;
                }
            }

            return shortest < int.MaxValue;
        }

        private bool IsFree(Vector2Int cell) => _city.IsRunning(NetworkKind.ColdWater) || HasOpenWater && _rooms.Get(cell).IsOutdoors;

        private void FindNearest(AI.Settler settler, Vector2Int from) {
            System.Array.Clear(_nearest, 0, Sides);
            IFogOfWarService fog = ServiceLocator.Container.Single<IFogOfWarService>();
            Vector2Int ground = new(from.x, Storeys.GetGroundY(from.y));
            int region = _paths.GetRegion(from), found = 0;
            for (int radius = 1; radius <= SearchRadius && found < Sides; radius++) {
                foreach (Vector2Int shift in GetRing(radius)) {
                    int side = Mathf.Abs(shift.x) > Mathf.Abs(shift.y) ? shift.x > 0 ? 0 : 1 : shift.y > 0 ? 2 : 3;
                    Vector2Int place = ground + shift;
                    if (_nearest[side] == null && _rooms.Get(place).IsOutdoors && _paths.GetRegion(place) == region && fog.IsExplored(settler.Race, place) && _comfort.IsFree(place, settler)) {
                        _nearest[side] = place;
                        found++;
                    }
                }
            }
        }

        private static IEnumerable<Vector2Int> GetRing(int radius) {
            for (int i = -radius; i <= radius; i++) {
                yield return new Vector2Int(i, radius);
                yield return new Vector2Int(i, -radius);
                yield return new Vector2Int(radius, i);
                yield return new Vector2Int(-radius, i);
            }
        }
    }
}
