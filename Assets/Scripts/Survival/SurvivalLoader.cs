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
            SurvivalConfigs configs = new();
            _services.RegisterSingle<IWeatherService>(new WeatherService(configs.Weather, Single<IIngameTimeService>(), Single<IConfigsProvider>(), Single<IUpdateService>()));
            _services.RegisterSingle<IClimateService>(new ClimateService(configs.Climate, Single<IWeatherService>(), Single<IRoomService>(), Single<IGridService>(), Single<ISettlersService>(),
                Single<ILightingService>(), Single<IUpdateService>(), _district?.Utilities));
            _services.RegisterSingle<IPipeLeakService>(new PipeLeakService(configs.Climate, Single<IClimateService>(), Single<IRoomService>(), Single<IWeatherService>(), Single<INetworkService>(),
                Single<ISettlersService>(), Single<IHouseSwitchService>(), Single<INotificationsService>(), Single<IUpdateService>(), _district?.Utilities));
            _services.RegisterSingle<ITraitService>(new TraitService());
            _services.RegisterSingle<IMoodService>(new MoodService());
            _services.RegisterSingle<IWorkPriorityService>(new WorkPriorityService());
            _services.RegisterSingle<ILootService>(new LootService());
            _services.RegisterSingle<IPopulationService>(new PopulationService());
            _services.RegisterSingle<ICityDecayService>(new CityDecayService());
            _services.RegisterSingle<IAnomalyService>(new AnomalyService());
            _services.RegisterSingle<IDenService>(new DenService());
            _services.RegisterSingle<IGoalService>(new GoalService());
        }

        // Зовётся после презентеров основной игры
        public void InitPresenters(CoreCanvasUi canvas) {
            new WeatherWarnings(Single<IWeatherService>(), Single<INotificationsService>(), Single<IUpdateService>());
            // На нарисованной карте города нет плана, по которому ложится снег
            if (_district != null) {
                new SkyWeatherView(Single<IWeatherService>(), Single<ILightingService>(), Single<IUpdateService>(), _district);
            }
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
