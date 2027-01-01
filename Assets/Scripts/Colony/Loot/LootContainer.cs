using System.Collections.Generic;
using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Мебель и прочие вещи людей: их обыскивают и разбирают на материалы. Компонент ставит DistrictBuilder
    public class LootContainer : MonoBehaviour {
        // Добычу сверх таблицы кладут через ILootService.Enrich
        private readonly Dictionary<ResourceType, int> _hidden = new();

        private SearchableObj _searchable;
        private CommandTarget _target;
        private float _hitNoise;

        public FurnitureType Type { get; private set; }

        // Коробки и хлам: портят порядок в комнате, их выносит инструмент «убрать хлам»
        public bool IsJunk { get; private set; }

        // Ковёр на полу или шторы за мебелью не перехватывают клик у того, что перед ними
        public bool IsBackdrop { get; private set; }
        public bool CanSearch => _searchable != null && !_searchable.Searched;
        public Vector2Int Cell => Vector2Int.RoundToInt(transform.position);

        public static void TryAttach(GridObject spawned, FurnitureType type, LootConfig config) {
            DismantleTable dismantle = config.Dismantle.Find(t => t.Furniture.Contains(type));
            bool isSearchable = config.Search.Exists(t => t.Furniture.Contains(type));
            if ((dismantle != null || isSearchable) && spawned.TryGetComponent(out CommandTarget target)) {
                spawned.gameObject.AddComponent<LootContainer>().Init(target, type, config, dismantle, isSearchable);
            }
        }

        private void Init(CommandTarget target, FurnitureType type, LootConfig config, DismantleTable dismantle, bool isSearchable) {
            _target = target;
            _hitNoise = config.HitNoise;
            Type = type;
            IsJunk = config.Junk.Contains(type);
            IsBackdrop = type == FurnitureType.Curtains || FurnitureShapes.IsFlat(type);
            // У ковров в префабе он выключен: раньше их нельзя было выбрать
            GetComponent<Collider2D>().enabled = true;
            if (!TryGetComponent(out _searchable) && isSearchable) {
                _searchable = gameObject.AddComponent<SearchableObj>();
            }

            if (_searchable != null) {
                _searchable.requiredSearchPoints = config.SearchPoints;
            }

            if (dismantle != null && TryGetComponent(out Health health)) {
                health.maxHealth = dismantle.Health;
                health.OnHealthChanged += OnHit;
            }
        }

        private void OnHit(float health) {
            ServiceLocator.Container.Single<INoiseService>().Make(Cell, _hitNoise, _target.Data.AssignedSettler);
        }

        public void Hide(ResourceType type, int amount) {
            _hidden[type] = _hidden.GetValueOrDefault(type) + amount;
        }

        public Dictionary<ResourceType, int> TakeHidden() {
            Dictionary<ResourceType, int> taken = new(_hidden);
            _hidden.Clear();
            return taken;
        }

        private void OnEnable() {
            ActiveObjects<LootContainer>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<LootContainer>.Remove(this);
        }
    }
}
