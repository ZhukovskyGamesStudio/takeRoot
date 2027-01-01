using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // По сигналу «Затаиться» гаснут лампы в комнатах, где есть поселенцы. Аномалию не погасить
    public class AlarmLights {
        private const float Interval = 1f;

        private readonly IRoomService _rooms;
        private readonly HashSet<LightSource> _dimmed = new();
        private float _next;

        public AlarmLights(IRoomService rooms) {
            _rooms = rooms;
        }

        public void Update(bool isAlarm) {
            if (Time.unscaledTime < _next || !isAlarm && _dimmed.Count == 0) {
                return;
            }

            _next = Time.unscaledTime + Interval;
            HashSet<Room> occupied = isAlarm ? ActiveObjects<AI.Settler>.All.Select(s => _rooms.Get(s.PosOnGrid)).Where(r => !r.IsOutdoors).ToHashSet() : new HashSet<Room>();
            foreach (LightSource source in ActiveObjects<LightSource>.All.Where(s => occupied.Contains(GetRoom(s)) && s.GetComponentInParent<AnomalyView>() == null).ToList()) {
                SetShining(source, false);
                _dimmed.Add(source);
            }

            foreach (LightSource source in _dimmed.Where(s => s == null || !occupied.Contains(GetRoom(s))).ToList()) {
                _dimmed.Remove(source);
                if (source != null) {
                    SetShining(source, true);
                }
            }
        }

        // Сам предмет не трогаем: его включает и выключает ток, и за время тревоги свет в доме мог пропасть
        private static void SetShining(LightSource source, bool isShining) {
            source.enabled = isShining;
            foreach (Renderer glow in source.GetComponentsInChildren<Renderer>(true)) {
                glow.enabled = isShining;
            }
        }

        private Room GetRoom(LightSource source) => _rooms.Get(Vector2Int.RoundToInt(source.Origin));
    }
}
