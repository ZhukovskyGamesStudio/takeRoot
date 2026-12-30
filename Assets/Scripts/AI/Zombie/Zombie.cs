using System;
using CodeBase.Services;
using Unity.Netcode;
using UnityEngine;

namespace AI {
    public class Zombie : NetworkBehaviour, IUpdatable {
        [SerializeField]
        private int _health = 100;

        private BTRoot_Zombie _root;

        public ZombieData Data;

        // Толпы и одиночки живут по своим повадкам, а не по дереву
        public Survival.IGiantBrain Brain { get; set; }

        public Vector3 Position => new Vector3((int)transform.position.x, (int)transform.position.y, transform.position.z);

        public IZombieMover Mover;
        public IZombieAttacker Attacker;
        private IUpdateService _update;

        protected override void OnNetworkPostSpawn() {
            base.OnNetworkPostSpawn();
            Mover = GetComponent<IZombieMover>();
            Attacker = GetComponent<IZombieAttacker>();
            ZombieAnimator animator = GetComponentInChildren<ZombieAnimator>();
            Mover.Init(animator);
            Attacker.Init(animator);
            _root = new BTRoot_Zombie(this, ServiceLocator.Container.Single<ISettlersService>());
            _update = ServiceLocator.Container.Single<IUpdateService>();
            if (IsHost) {
                _update.Register(this);
            }
        }

        public void TakeDamage(int damage) {
            _health -= damage;
            if (_health <= 0) {
                DieServerRpc();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void DieServerRpc() {
            _update.Unregister(this);
            Destroy(gameObject);
        }

        public void Dispose() {
            _update.Unregister(this);
        }

        public void Update() {
            if (!IsHost) {
                return;
            }

            if (Brain != null) {
                Brain.Update();
            } else {
                _root.Evaluate();
            }
        }

        Vector3 ScreenToWorld(float x, float y) {
            Camera camera = Camera.current;
            Vector3 s = camera.WorldToScreenPoint(transform.position);
            return camera.ScreenToWorldPoint(new Vector3(x, camera.pixelHeight - y, s.z));
        }

        Rect ScreenRect(int x, int y, int w, int h) {
            Vector3 tl = ScreenToWorld(x, y);
            Vector3 br = ScreenToWorld(x + w, y + h);
            return new Rect(tl.x, tl.y, br.x - tl.x, br.y - tl.y);
        }
#if UNITY_EDITOR
        void OnDrawGizmosSelected() {
            Rect rect = ScreenRect((int)Data.DetectArea.x, (int)Data.DetectArea.y, (int)Data.DetectArea.width, (int)Data.DetectArea.height);
            UnityEditor.Handles.DrawSolidRectangleWithOutline(Data.DetectArea, Color.black, Color.white);
        }
#endif

        private void OnEnable() {
            ActiveObjects<Zombie>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<Zombie>.Remove(this);
            _update?.Unregister(this);
        }
    }
}