using UnityEngine;

namespace Survival {
    // Медведь у второго игрока: только тело. Что делать, решает хост
    public class RemoteBear {
        private const float Pixel = 1f / 32f, HitSeconds = 0.05f, MinSeconds = 0.01f;

        private readonly BearBody _body;
        private readonly RemoteWalk _walk;
        private BearState _state;
        private bool _isAsleep, _isMoving, _isLookingRight, _isLeaping;

        public Vector2 Position => _body.transform.position;
        public string StateText => _state.GetText(_isAsleep);

        private RemoteBear(DenConfig config, Vector2 position) {
            _body = BearBody.Create(config, position);
            _walk = new RemoteWalk(position);
        }

        public static void Write(SharedWriter writer, Bear bear) {
            writer.WriteRounded(bear.Position.x, Pixel);
            writer.WriteRounded(bear.Position.y, Pixel);
            writer.Write((byte)bear.State);
            writer.Write(bear.IsAsleep);
            writer.Write(bear.IsMoving);
            writer.Write(bear.IsLookingRight);
        }

        // Первая весть создаёт тело
        public static RemoteBear Read(SharedReader reader, RemoteBear bear, DenConfig config) {
            Vector2 position = new(reader.ReadRounded(Pixel), reader.ReadRounded(Pixel));
            bear ??= new RemoteBear(config, position);
            bear._state = (BearState)reader.ReadByte();
            bear._isAsleep = reader.ReadBoolean();
            bear._isMoving = reader.ReadBoolean();
            bear._isLookingRight = reader.ReadBoolean();
            bear._isLeaping &= bear._state == BearState.Striking;
            // Прыжок уже летит к своей цели, весть с полпути его бы сбила
            if (!bear._isLeaping) {
                bear._walk.GoTo(position);
            }

            bear.Show();
            return bear;
        }

        public void Update() {
            _body.transform.position = _walk.Position;
            Show();
        }

        private void Show() => _body.Show(_state, _isMoving, _isLookingRight);

        public void Leap(Vector2 place, float seconds) {
            _isLeaping = true;
            _walk.GoTo(place, Mathf.Max(MinSeconds, seconds / Mathf.Max(MinSeconds, Time.timeScale)));
        }

        public void Hit(Vector2 position, Vector2 victim) {
            _isLeaping = false;
            _walk.GoTo(position, HitSeconds);
            _body.Hit(victim);
        }

        public void Remove() {
            Object.Destroy(_body.gameObject);
        }
    }
}
