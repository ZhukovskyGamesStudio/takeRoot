using System.Collections.Generic;
using System.Linq;
using Survival;
using UnityEngine;

namespace AI.Node.Jobs {
    // Топка, в которой кончается топливо, и ближайшее, чем её накормить
    public class Action_FindBurner : BTNode {
        // Путь ищется к каждому складу, каждый тик это дорого
        private const float SearchInterval = 1.5f;

        private readonly Settler _settler;
        private readonly IResourceManager _resources;
        private float _nextSearchTime;

        public Action_FindBurner(Settler settler, IResourceManager resources) {
            _settler = settler;
            _resources = resources;
        }

        public override BTNodeState Evaluate() {
            if (Time.time < _nextSearchTime) {
                return _state = BTNodeState.Failure;
            }

            _nextSearchTime = Time.time + SearchInterval;
            foreach (Burner burner in ActiveObjects<Burner>.All) {
                if (burner.NeedsFuel && burner.GetReachablePos(_settler.Mover) != null && TryReserve(burner)) {
                    return _state = BTNodeState.Success;
                }
            }

            return _state = BTNodeState.Failure;
        }

        private bool TryReserve(Burner burner) {
            // Обычно жгут что похуже, но в погасшую печку кладут что ближе: за углём в чужой подвал ходили по шесть часов
            IEnumerable<ResourceType> fuels = burner.IsDying ? burner.Fuels.OrderBy(t => GetDistance(burner, t)) : burner.Fuels;
            foreach (ResourceType type in fuels) {
                IResourceSource source = Find(burner, type);
                int amount = source == null ? 0 : Mathf.Min(burner.GetMissingAmount(type), source.Amount - source.Reserved);
                if (amount <= 0 || source.GetPickUpPos(_settler.Mover) is not { } position) {
                    continue;
                }

                source.Reserved += amount;
                burner.Stoker = _settler;
                Settler_Refuel data = _settler.Data.refuel;
                data.Target = burner;
                data.Source = source;
                data.Type = type;
                data.Amount = amount;
                _settler.Data.curMovePos = position;
                return true;
            }

            return false;
        }

        private IResourceSource Find(Burner burner, ResourceType type) => _resources.FindReachableResource(type, _settler.Mover, burner.GetMissingAmount(type), burner.transform.position);

        private float GetDistance(Burner burner, ResourceType type) {
            Vector3? place = Find(burner, type)?.GetPickUpPos(_settler.Mover);
            return place == null ? float.MaxValue : Storeys.GetWalkDistance(_settler.transform.position, place.Value) + Storeys.GetWalkDistance(place.Value, burner.transform.position);
        }
    }
}
