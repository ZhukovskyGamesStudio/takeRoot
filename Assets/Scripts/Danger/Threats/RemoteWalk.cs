using UnityEngine;

namespace Survival {
    // Ходьба великана у второго игрока. Хост присылает, где тело сейчас, а путь между вестями дорисовывается.
    // Каждый раз идёт от места, где стоит, к последнему присланному, поэтому расхождение не копится
    public class RemoteWalk {
        // Как часто приходят вести, в настоящих секундах
        public const float Interval = 0.2f;

        // Дольше промежутка между вестями: опоздай весть на кадр, тело не замрёт
        private const float StepSeconds = Interval * 1.25f;

        private Vector2 _from, _to;
        private float _start, _seconds;

        public RemoteWalk(Vector2 position) {
            _from = _to = position;
        }

        public Vector2 Position => _seconds <= 0f ? _to : Vector2.Lerp(_from, _to, (Time.unscaledTime - _start) / _seconds);

        public void GoTo(Vector2 target, float seconds = StepSeconds) {
            if (target == _to) {
                return;
            }

            _from = Position;
            _to = target;
            _start = Time.unscaledTime;
            _seconds = seconds;
        }
    }
}
