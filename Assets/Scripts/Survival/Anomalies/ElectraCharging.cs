using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Роботы заряжаются рядом с электрой: быстрее розетки и без проводов, но в шаге от разряда
    public class ElectraCharging : MonoBehaviour, IChargingPlace {
        private static readonly Vector2Int[] Sides = { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };

        private Anomaly _anomaly;
        private float _speed;
        private IGridService _grid;

        public AI.Settler User { get; set; }
        public Vector2 Position => transform.position;
        public float ChargeSpeed => _speed;
        public bool HasElectricity => true;
        public bool IsWorthGoing => _anomaly.IsKnown;

        public void Init(Anomaly anomaly, float speed) {
            _anomaly = anomaly;
            _speed = speed;
            _grid = ServiceLocator.Container.Single<IGridService>();
        }

        public bool IsKnownTo(Race race) => _anomaly.IsKnown;

        public bool TryGetReachablePlace(AI.Settler settler, out Vector3 position) {
            // Разряд бьёт до самого края круга, поэтому встают в клетке за ним
            foreach (Vector2Int side in Sides) {
                Vector2Int cell = _anomaly.Center + side * (Mathf.FloorToInt(_anomaly.Radius / (side.y == 0 ? 1f : Anomaly.Flatness)) + 1);
                position = new Vector3(cell.x, cell.y);
                if (_grid.OnMap(position) && !_grid.IsOccupiedPos(position) && settler.Mover.HasPath(position)) {
                    return true;
                }
            }

            position = default;
            return false;
        }

        public void Connect(AI.Settler settler) { }

        public void Disconnect() { }

        public void Spend(float amount) { }

        private void OnEnable() {
            ActiveObjects<IChargingPlace>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<IChargingPlace>.Remove(this);
        }
    }
}
