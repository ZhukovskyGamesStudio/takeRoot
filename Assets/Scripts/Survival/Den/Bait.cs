using Unity.Netcode;
using UnityEngine;

namespace Survival {
    // Приманка: медведь чует её издалека и бросает ради неё свои дела
    public class Bait : MonoBehaviour {
        public Vector2Int Cell => Vector2Int.RoundToInt(transform.position);

        public void Eat() {
            if (TryGetComponent(out NetworkObject network) && network.IsSpawned) {
                network.Despawn();
            } else {
                Destroy(gameObject);
            }
        }

        private void OnEnable() {
            ActiveObjects<Bait>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<Bait>.Remove(this);
        }
    }
}
