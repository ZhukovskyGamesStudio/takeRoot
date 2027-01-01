using System;
using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Поселенца отшвырнуло ударом: замирает под лапой, краснеет, отлетает и ещё миг приходит в себя
    public class KnockBack : MonoBehaviour {
        private const float HoldTime = 0.14f, FlyTime = 0.3f, DazedTime = 0.2f, Height = 0.6f, PainTime = 0.2f, Pixel = 1f / 32f, Recoil = 4f / 32f;
        private const string Key = "knock back";
        private static readonly Color Pain = new(1f, 0.4f, 0.32f);

        private AI.Settler _settler;
        private Mover _mover;
        private SpriteRenderer[] _parts;
        private Color[] _colors;
        private Vector3 _from, _to, _scale;
        private float _time;
        private bool _isInPain;

        public static void Share(ISharingService sharing) {
            sharing.Listen(Key, reader => {
                AI.Settler settler = reader.ReadReference<AI.Settler>();
                if (settler != null) {
                    Begin(settler, reader.ReadCell(), reader.ReadCell());
                }
            });
        }

        // Зовёт хост, второй игрок увидит то же сам
        public static void Play(AI.Settler settler, Vector2Int direction, int distance) {
            if (settler.TryGetComponent(out KnockBack _)) {
                return;
            }

            IGridService grid = ServiceLocator.Container.Single<IGridService>();
            Vector2Int to = settler.PosOnGrid;
            for (int i = 0; i < distance && !grid.IsOccupiedPos(to.x + direction.x, to.y + direction.y); i++) {
                to += direction;
            }

            Begin(settler, direction, to);
            ServiceLocator.Container.Single<ISharingService>().Tell(Key, writer => {
                writer.WriteReference(settler);
                writer.Write(direction);
                writer.Write(to);
            });
        }

        private static void Begin(AI.Settler settler, Vector2Int direction, Vector2Int to) {
            KnockBack knock = settler.gameObject.AddComponent<KnockBack>();
            knock._settler = settler;
            knock._mover = settler.Mover as Mover;
            knock._from = settler.transform.position;
            knock._scale = settler.transform.localScale;
            knock._to = new Vector3(to.x, to.y, knock._from.z);
            // Уже под лапой его вминает в сторону удара
            Vector3 recoil = new(direction.x * Recoil, direction.y * Recoil);
            DoorChips.Play(knock._from + Vector3.up * 0.7f, settler.Race == Race.Robots, false);
            knock._from += recoil;
        }

        // После Update: дерево поведения уже велело идти, но пока он не хозяин своим ногам
        private void LateUpdate() {
            Halt();
            // Начатый шаг успевал повернуть его к медведю на один кадр
            transform.localScale = _scale;
            ShowPain(_time < PainTime);
            float part = Mathf.Clamp01((_time - HoldTime) / FlyTime);
            Vector3 place = Vector3.Lerp(_from, _to, 1f - (1f - part) * (1f - part)) + Vector3.up * (Height * 4f * part * (1f - part));
            transform.position = part < 1f ? new Vector3(Snap(place.x), Snap(place.y), place.z) : _to;
            _time += Time.deltaTime;
            if (_time > HoldTime + FlyTime + DazedTime) {
                Destroy(this);
            }
        }

        // Одного Stop мало: начатый шаг доиграл бы сам и вернул поселенца туда, откуда он улетел
        private void Halt() {
            if (_mover == null) {
                return;
            }

            if (ServiceLocator.Container.Single<INetworkService>().IsHost) {
                _mover.Stop();
                _mover.StopAllCoroutines();
            }

            _mover.IsHeld = true;
        }

        private void ShowPain(bool isInPain) {
            if (_isInPain == isInPain) {
                return;
            }

            _isInPain = isInPain;
            if (isInPain) {
                _parts = _settler.GetComponentsInChildren<SpriteRenderer>();
                _colors = Array.ConvertAll(_parts, p => p.color);
            }

            for (int i = 0; i < _parts.Length; i++) {
                if (_parts[i] != null) {
                    _parts[i].color = isInPain ? _colors[i] * Pain : _colors[i];
                }
            }
        }

        private void OnDestroy() {
            if (_mover != null) {
                _mover.IsHeld = false;
            }
        }

        private static float Snap(float value) => Mathf.Round(value / Pixel) * Pixel;
    }
}
