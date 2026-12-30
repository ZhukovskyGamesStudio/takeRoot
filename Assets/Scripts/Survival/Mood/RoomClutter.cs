using System.Collections.Generic;
using GameResources;
using UnityEngine;

namespace Survival {
    // Сколько вещей валяется в комнатах. Пересчитывается раз в пару секунд на всех сразу
    public class RoomClutter {
        private const float Interval = 2f;

        private readonly IRoomService _rooms;
        private readonly IResourceManager _resources;
        private readonly Dictionary<Room, int> _counts = new();
        private float _nextCount = float.NegativeInfinity;

        public RoomClutter(IRoomService rooms, IResourceManager resources) {
            _rooms = rooms;
            _resources = resources;
        }

        public int Get(Room room) {
            if (Time.time >= _nextCount) {
                _nextCount = Time.time + Interval;
                _counts.Clear();
                foreach (Resource resource in _resources.ResourcesOnGround) {
                    if (resource != null) {
                        Add(Vector2Int.RoundToInt(resource.transform.position));
                    }
                }

                IReadOnlyList<LootContainer> containers = ActiveObjects<LootContainer>.All;
                for (int i = 0; i < containers.Count; i++) {
                    if (containers[i].IsJunk) {
                        Add(containers[i].Cell);
                    }
                }
            }

            return _counts.GetValueOrDefault(room);
        }

        private void Add(Vector2Int cell) {
            Room room = _rooms.Get(cell);
            _counts[room] = _counts.GetValueOrDefault(room) + 1;
        }
    }
}
