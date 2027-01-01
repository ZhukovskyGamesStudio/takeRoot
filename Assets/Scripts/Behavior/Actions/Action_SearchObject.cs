using CodeBase.Services;
using Survival;

namespace AI.Node.Jobs {
    public class Action_SearchObject : BTNode {
        private readonly Settler _settler;
        private readonly ILootService _loot;

        public Action_SearchObject(Settler settler) {
            _settler = settler;
            _loot = ServiceLocator.Container.Single<ILootService>();
        }

        public override BTNodeState Evaluate() {
            CommandTarget searchable = _settler.Data.currTarget;
            if (searchable.Searched) {
                _settler.Searcher.Cancel();
                JobType next = searchable.Data.NextJob;
                _settler.Data.currTarget.CancelJob();
                _settler.Data.currJob = JobType.None;
                _settler.Data.currTarget = null;
                searchable.EndSearch();
                _loot.Search(searchable.GetComponent<GridObject>(), _settler);
                if (next != JobType.None) {
                    searchable.TrySetJob(next, _settler.Race);
                }

                return _state = BTNodeState.Success;
            }

            _settler.Searcher.Search(searchable);
            return _state = BTNodeState.Running;
        }
    }
}