using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Кто сейчас рядом с поселенцем: в той же комнате и не дальше нескольких шагов
    public class Neighbourhood {
        public const float NearRadius = 6f;

        private readonly IRoomService _rooms;
        private readonly List<AI.Settler> _near = new();

        public Neighbourhood(IRoomService rooms) {
            _rooms = rooms;
        }

        // Список общий: до следующего вызова
        public IReadOnlyList<AI.Settler> GetNear(AI.Settler settler, float radius = NearRadius) {
            _near.Clear();
            Room room = _rooms.Get(settler.PosOnGrid);
            Vector2 position = settler.transform.position;
            IReadOnlyList<AI.Settler> all = ActiveObjects<AI.Settler>.All;
            for (int i = 0; i < all.Count; i++) {
                if (all[i] != settler && ((Vector2)all[i].transform.position - position).sqrMagnitude <= radius * radius && _rooms.Get(all[i].PosOnGrid) == room) {
                    _near.Add(all[i]);
                }
            }

            return _near;
        }

        public int CountIn(Room room) {
            int count = 0;
            IReadOnlyList<AI.Settler> all = ActiveObjects<AI.Settler>.All;
            for (int i = 0; i < all.Count; i++) {
                count += _rooms.Get(all[i].PosOnGrid) == room ? 1 : 0;
            }

            return count;
        }
    }
}
