using CodeBase.Services;
using LevelGeneration;

namespace Survival {
    // Все сервисы выживания. Зовётся в конце ServiceLocatorLoader_Main, поэтому любой обычный сервис уже есть
    public class SurvivalLoader {
        private readonly ServiceLocator _services;
        private readonly DistrictBuilder _district;

        public SurvivalLoader(ServiceLocator services, DistrictBuilder district) {
            _services = services;
            _district = district;
        }

        public void RegisterServices() {
            _services.RegisterSingle<IRoomService>(new RoomService(_district?.Plan));
            _services.RegisterSingle<IWeatherService>(new WeatherService());
            _services.RegisterSingle<IClimateService>(new ClimateService(Single<IWeatherService>()));
            _services.RegisterSingle<ITraitService>(new TraitService());
            _services.RegisterSingle<IMoodService>(new MoodService());
            _services.RegisterSingle<IWorkPriorityService>(new WorkPriorityService());
            _services.RegisterSingle<ILootService>(new LootService());
            _services.RegisterSingle<IPopulationService>(new PopulationService(Single<IConfigsProvider>().Survival.Population, Single<INetworkService>()));
            _services.RegisterSingle<ISleeperService>(new SleeperService(Single<IConfigsProvider>().Survival.Population, _district?.Plan, Single<IRoomService>(), Single<IGridService>()));
            _services.RegisterSingle<ICityDecayService>(new CityDecayService());
            _services.RegisterSingle<IAnomalyService>(new AnomalyService());
            _services.RegisterSingle<IDenService>(new DenService());
            _services.RegisterSingle<IGoalService>(new GoalService());
        }

        // Зовётся после презентеров основной игры
        public void InitPresenters(CoreCanvasUi canvas) {
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
