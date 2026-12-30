using UnityEngine;

namespace Survival {
    // Большая ловушка. Поселенцы для неё слишком лёгкие, а великан проваливается. На один раз
    public class Trap : MonoBehaviour {
        private const float DebrisTime = 60f;

        [SerializeField]
        private SpriteRenderer _view;

        [SerializeField]
        private Sprite _sprung;

        private GridObject _grid;

        public bool IsSet { get; private set; } = true;

        // Лапы проваливаются в нижнюю половину ямы, рама остаётся видна
        public Vector2 Middle => (Vector2)transform.position + new Vector2((_grid.SizeX - 1) / 2f, 0.3f);

        private void Awake() {
            _grid = GetComponent<GridObject>();
        }

        public bool Contains(Vector2Int cell) {
            Vector2Int offset = cell - Vector2Int.RoundToInt(transform.position);
            return offset.x >= 0 && offset.y >= 0 && offset.x < _grid.SizeX && offset.y < _grid.SizeY;
        }

        public static Trap FindSet(Vector2Int cell) {
            foreach (Trap trap in ActiveObjects<Trap>.All) {
                if (trap.IsSet && trap.Contains(cell)) {
                    return trap;
                }
            }

            return null;
        }

        public void Spring() {
            IsSet = false;
            if (_sprung != null && _view != null) {
                _view.sprite = _sprung;
            }
        }

        // Пойманный вырвался, от ловушки остались обломки
        public void Break() {
            Destroy(gameObject, DebrisTime);
        }

        private void OnEnable() {
            ActiveObjects<Trap>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<Trap>.Remove(this);
        }
    }
}
