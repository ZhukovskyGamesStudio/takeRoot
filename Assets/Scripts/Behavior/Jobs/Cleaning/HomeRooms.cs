using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Комнаты, где поселенцы живут: их убирают без приказа. Своя — вся квартира или этаж частного дома, где стоит хоть одна их постройка.
    // В подъезде, школе и магазине своей становится только та комната, где она стоит
    public class HomeRooms {
        private const float Interval = 2f;

        private readonly IRoomService _rooms;
        private readonly HashSet<Room> _home = new();
        private float _nextTime;

        public HomeRooms(IRoomService rooms) {
            _rooms = rooms;
        }

        public IReadOnlyCollection<Room> Get() {
            if (Time.time >= _nextTime) {
                _nextTime = Time.time + Interval;
                _home.Clear();
                Add(ActiveObjects<Bed>.All);
                Add(ActiveObjects<Cooler>.All);
                Add(ActiveObjects<CareStation>.All);
                Add(ActiveObjects<ResearchStation>.All);
                Add(ActiveObjects<DinamoMachine>.All);
                Add(ActiveObjects<CraftingStation>.All);
            }

            return _home;
        }

        private void Add<T>(IReadOnlyList<T> buildings) where T : Component {
            for (int i = 0; i < buildings.Count; i++) {
                Room room = _rooms.Get(Vector2Int.RoundToInt(buildings[i].transform.position));
                if (!room.IsOutdoors && _home.Add(room)) {
                    _home.UnionWith(_rooms.Rooms.Where(r => r.IsSameHome(room)));
                }
            }
        }
    }
}
