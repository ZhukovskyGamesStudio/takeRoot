using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Идёт со всеми своей дорогой и в конце пропадает за краем карты
    public class Creature_WalkRoad : CreatureAction {
        private const float Close = 0.5f;

        private List<Vector2> _rest;
        private float _start;
        private bool _isReturned;

        public Creature_WalkRoad(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Mind.Road != null;

        protected override void Begin() {
            _rest = Mind.Road.GetRest(Mind.Position);
            _isReturned = false;
            // Отвлеклись все вместе — дальше опять по одному, а не кучей
            _start = Time.time > Mind.Road.StartTime ? Time.time + Mind.Road.Delay : Mind.Road.StartTime;
            Mind.Stop();
            Mind.Enter(CreatureState.Resting);
        }

        protected override bool Tick() {
            if (Time.time < _start || Mind.Walker.IsMoving) {
                return true;
            }

            Mind.Enter(CreatureState.Roaming);
            // Обратно на общую дорогу идёт в обход стен
            if (!_isReturned) {
                _isReturned = true;
                if (Vector2.Distance(Mind.Position, _rest[0]) > Close && Mind.GoTo(Vector2Int.RoundToInt(_rest[0]), Mind.Road.Speed)) {
                    return true;
                }
            }

            if (_rest != null) {
                Mind.Follow(_rest, Mind.Road.Speed);
                _rest = null;
                return true;
            }

            // Дошёл. А если дорогу перекрыли, уходит другой
            Mind.IsGone = Vector2.Distance(Mind.Position, Mind.Road.End) < Close * 2f;
            Mind.IsLeaving = !Mind.IsGone;
            return false;
        }
    }
}
