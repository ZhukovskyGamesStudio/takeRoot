using UnityEngine;

namespace Survival {
    // Существо у второго игрока: только тело. Что делать, решает хост
    public class CreatureEcho {
        private const float HitSeconds = 0.05f, MinSeconds = 0.01f;

        // Дальше между двумя вестями не уйти: встаёт сразу на место
        private const float TooFar = 12f;

        private readonly Creature _creature;
        private RemoteWalk _walk;
        private bool _isLeaping;

        public CreatureEcho(Creature creature) {
            _creature = creature;
        }

        public void Follow(Vector2 position) {
            if (_walk == null || Vector2.Distance(_walk.Position, position) > TooFar) {
                _walk = new RemoteWalk(position);
            }

            _isLeaping &= _creature.State == CreatureState.Striking;
            // Прыжок уже летит к своей цели, весть с полпути его бы сбила
            if (!_isLeaping) {
                _walk.GoTo(position);
            }
        }

        public void Update() {
            if (_walk != null) {
                _creature.Body.transform.position = _walk.Position;
            }

            _creature.Show();
        }

        public void Leap(Vector2 place) {
            _isLeaping = true;
            _creature.State = CreatureState.Striking;
            _walk?.GoTo(place, Mathf.Max(MinSeconds, _creature.Config.Attack.SwingSeconds / Mathf.Max(MinSeconds, Time.timeScale)));
        }

        public void Hit(Vector2 position, Vector2 victim) {
            _isLeaping = false;
            _creature.State = CreatureState.Striking;
            _walk?.GoTo(position, HitSeconds);
            _creature.Show();
            _creature.Body.Hit(victim);
        }
    }
}
