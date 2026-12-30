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
                        Room place = _rooms.Get(Vector2Int.RoundToInt(resource.transform.position));
                        _counts[place] = _counts.GetValueOrDefault(place) + 1;
                    }
                }
            }

            return _counts.GetValueOrDefault(room);
        }
    }
}
