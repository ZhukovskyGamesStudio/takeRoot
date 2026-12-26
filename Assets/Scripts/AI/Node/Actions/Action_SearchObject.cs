namespace AI.Node.Jobs {
    public class Action_SearchObject : BTNode {
        private readonly Settler _settler;
        private readonly IResourceManager _resources;

        public Action_SearchObject(Settler settler, IResourceManager resources) {
            _settler = settler;
            _resources = resources;
        }

        public override BTNodeState Evaluate() {
            CommandTarget searchable = _settler.Data.currTarget;
            if (searchable.Searched) {
                _settler.Searcher.Cancel();
                _settler.Data.currTarget.CancelJob();
                _settler.Data.currJob = JobType.None;
                _settler.Data.currTarget = null;
                searchable.EndSearch();
                // Роняем под ноги поселенцу: оттуда находки точно можно забрать
                _resources.SpawnSearchLoot(_settler.transform.position);
                return _state = BTNodeState.Success;
            }

            _settler.Searcher.Search(searchable);
            return _state = BTNodeState.Running;
        }
    }
}