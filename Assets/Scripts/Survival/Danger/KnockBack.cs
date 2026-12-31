using System.Collections;
using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Поселенца отшвырнуло ударом: замирает под лапой, отлетает, вспыхивает и ещё миг приходит в себя
    public class KnockBack : MonoBehaviour {
        private const float HoldTime = 0.14f, FlyTime = 0.3f, DazedTime = 0.6f, Height = 0.6f, FlashTime = 0.08f, Pixel = 1f / 32f;
        private const int Flashes = 3;
        private static readonly Color Pain = new(1f, 0.4f, 0.32f);

        private AI.Settler _settler;
        private Vector3 _from, _to;
        private float _time;

        public static void Play(AI.Settler settler, Vector2Int direction, int distance) {
            if (settler.TryGetComponent(out KnockBack _)) {
                return;
            }

            IGridService grid = ServiceLocator.Container.Single<IGridService>();
            Vector2Int to = settler.PosOnGrid;
            for (int i = 0; i < distance && !grid.IsOccupiedPos(to.x + direction.x, to.y + direction.y); i++) {
                to += direction;
            }

            KnockBack knock = settler.gameObject.AddComponent<KnockBack>();
            knock._settler = settler;
            knock._from = settler.transform.position;
            knock._to = new Vector3(to.x, to.y, knock._from.z);
            DoorChips.Play(knock._from + Vector3.up * 0.7f, settler.Race == Race.Robots, false);
            knock.StartCoroutine(knock.Flash());
        }

        private IEnumerator Flash() {
            SpriteRenderer[] parts = _settler.GetComponentsInChildren<SpriteRenderer>();
            Color[] colors = System.Array.ConvertAll(parts, p => p.color);
            for (int i = 0; i < Flashes * 2; i++) {
                for (int k = 0; k < parts.Length; k++) {
                    if (parts[k] != null) {
                        parts[k].color = i % 2 == 0 ? colors[k] * Pain : colors[k];
                    }
                }

                yield return new WaitForSeconds(FlashTime);
            }
        }

        // После Update: дерево поведения уже велело идти, но пока он не хозяин своим ногам
        private void LateUpdate() {
            _time += Time.deltaTime;
            _settler.Mover.Stop();
            float part = Mathf.Clamp01((_time - HoldTime) / FlyTime);
            Vector3 place = Vector3.Lerp(_from, _to, 1f - (1f - part) * (1f - part)) + Vector3.up * (Height * 4f * part * (1f - part));
            transform.position = part < 1f ? new Vector3(Snap(place.x), Snap(place.y), place.z) : _to;
            if (_time > HoldTime + FlyTime + DazedTime) {
                Destroy(this);
            }
        }

        private static float Snap(float value) => Mathf.Round(value / Pixel) * Pixel;
    }
}
