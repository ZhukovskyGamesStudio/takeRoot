using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Закрытая дверь. Поселенцы до ручки не достают и выламывают её, после этого проём открыт навсегда.
    // Все целые двери лежат в ActiveObjects<BreakableDoor>: нет её на клетке проёма — проём открыт
    public class BreakableDoor : MonoBehaviour, IGoneItem {
        private const float ShakeStep = 0.03f, Pixel = 1f / 32f;
        private const string BrokenKey = "door broken";
        private static readonly int[] ShakeShifts = { 2, -1, 2, -1, 1, 0 };

        private LootConfig _config;
        private DoorTable _table;
        private CommandTarget _target;
        private GridObject _grid;
        private SpriteRenderer _door;
        private DoorCrack _crack;
        private Vector3 _origin;
        private Coroutine _shake;

        public FurnitureType Type => _table.Door;

        // Клетки проёма
        public IEnumerable<Vector2Int> Cells => _grid.GetObjectPositions().Select(c => Vector2Int.RoundToInt(c));
        private Vector2Int Cell => Vector2Int.RoundToInt(transform.position);
        private Vector3 Middle => transform.position + new Vector3((_grid.SizeX - 1) / 2f, 1f);

        public static void TryAttach(GridObject spawned, FurnitureType type, LootConfig config) {
            DoorTable table = config.Doors.Find(d => d.Door == type);
            if (table != null && spawned.TryGetComponent(out CommandTarget target)) {
                spawned.gameObject.AddComponent<BreakableDoor>().Init(spawned, target, table, config);
            }
        }

        private void Init(GridObject grid, CommandTarget target, DoorTable table, LootConfig config) {
            _config = config;
            _table = table;
            _target = target;
            _grid = grid;
            _door = transform.Find("View").GetComponentInChildren<SpriteRenderer>();
            _origin = _door.transform.localPosition;
            if (config.GetEdgeOn(table.Door) is { } edgeOn) {
                gameObject.AddComponent<EdgeDoorView>().Init(_door, edgeOn.LowDoor, Cell + Vector2Int.down);
            }

            Health health = GetComponent<Health>();
            health.maxHealth = table.Health;
            health.OnHealthChanged += OnHit;
        }

        private void OnHit(float health) {
            ServiceLocator.Container.Single<INoiseService>().Make(Cell, _config.DoorHitNoise, _target.Data.AssignedSettler);
            ShowCracks(health);
            DoorChips.Play(Middle, _table.IsMetal, false);
            if (_shake != null) {
                StopCoroutine(_shake);
            }

            _shake = StartCoroutine(Shake());
        }

        public void ShowCracks(float health) {
            float damage = 1f - health / _table.Health;
            int stage = Mathf.Min(Mathf.FloorToInt(damage * (_config.Cracks.Count + 1)), _config.Cracks.Count) - 1;
            if (stage < 0) {
                return;
            }

            // На ребре полотна трещинам не уместиться
            if (_grid.IsEdgeOn) {
                return;
            }

            _crack = _crack != null ? _crack : DoorCrack.Create(_door);
            _crack.Show(_config.Cracks[stage]);
        }

        private IEnumerator Shake() {
            foreach (int shift in ShakeShifts) {
                _door.transform.localPosition = _origin + new Vector3(shift * Pixel, 0f);
                yield return new WaitForSeconds(ShakeStep);
            }

            _shake = null;
        }

        // Зовёт Health на хосте, когда клетки проёма уже свободны
        public void Break() {
            ServiceLocator.Container.Single<ISharingService>().Tell(BrokenKey, w => w.WriteReference(_target));
            ShowBroken();
            foreach ((ResourceType type, int amount) in LootService.Roll(_table.Loot, new System.Random())) {
                ServiceLocator.Container.Single<IResourceManager>().SpawnResource(transform.position, type, amount);
            }

            ServiceLocator.Container.Single<INoiseService>().Make(Cell, _config.DoorNoise, _target.Data.AssignedSettler);
            ServiceLocator.Container.Single<IClimateService>().Invalidate(Cell);
        }

        // Второй игрок узнаёт о двери раньше, чем сеть её уберёт
        public static void ListenToBroken(ISharingService sharing) => sharing.Listen(BrokenKey, r => r.ReadReference<BreakableDoor>()?.ShowBroken());

        // Игрок вернулся в партию, где дверь давно выломана
        public void ShowGone() => CreateDoorway();

        private void ShowBroken() {
            CreateDoorway();
            DoorChips.Play(Middle, _table.IsMetal, true);
        }

        private void CreateDoorway() {
            bool isFromStreet = !_grid.IsEdgeOn && ServiceLocator.Container.Single<IRoomService>().Get(Cell + Vector2Int.down).IsOutdoors;
            Doorway.Create(_config.GetFrame(Type), transform.position, _door, transform.parent, _config.GetShade(Type), isFromStreet, _config.GetEdgeOn(Type)).AddComponent<BrokenDoorway>();
        }

        private void OnEnable() {
            ActiveObjects<BreakableDoor>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<BreakableDoor>.Remove(this);
        }
    }
}
