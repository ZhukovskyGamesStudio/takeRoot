using AI.Node;
using AI.Node.Jobs;
using CodeBase.Services;

namespace AI {
    public class SettlerBrainFactory : ISettlerBrainFactory {
        private readonly ServiceLocator _services;

        public SettlerBrainFactory(ServiceLocator services) {
            _services = services;
        }

        public ISettlerBrain CreateBrain(Settler settler) {
            return new BTRoot_Settler(settler, _services.Single<ICommandService>(), _services.Single<ICraftingService>(), _services.Single<IResourceManager>(),
                _services.Single<IBuildingService>(), _services.Single<IFarmingService>(), _services.Single<ITimeScaleService>(), _services.Single<IResearchService>(),
                _services.Single<IStorageService>(), _services.Single<IExplorationService>(), _services.Single<IHouseSwitchService>());
        }

        public BTNode CreateNeeds(Settler settler) => new Sequence().AddChild(new Action_HandleNeedsChange(settler));
    }
}
