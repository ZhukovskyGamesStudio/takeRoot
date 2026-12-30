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
            LootConfig loot = Single<IConfigsProvider>().Survival.Loot;
            _services.RegisterSingle<INoiseService>(new NoiseService(Single<INetworkService>()));
            _services.RegisterSingle<IRoomService>(new RoomService(_district?.Plan));
            SurvivalConfigs configs = new();
            _services.RegisterSingle<IWeatherService>(new WeatherService(configs.Weather, Single<IIngameTimeService>(), Single<IConfigsProvider>(), Single<IUpdateService>()));
            _services.RegisterSingle<IClimateService>(new ClimateService(configs.Climate, Single<IWeatherService>(), Single<IRoomService>(), Single<IGridService>(), Single<ISettlersService>(),
                Single<ILightingService>(), Single<IUpdateService>(), _district?.Utilities));
            _services.RegisterSingle<IPipeLeakService>(new PipeLeakService(configs.Climate, Single<IClimateService>(), Single<IRoomService>(), Single<IWeatherService>(), Single<INetworkService>(),
                Single<ISettlersService>(), Single<IHouseSwitchService>(), Single<INotificationsService>(), Single<IUpdateService>(), _district?.Utilities));
            new MoodLoader(_services, _district?.Plan).RegisterServices();
            _services.RegisterSingle<ILootService>(new LootService(loot, Single<IRoomService>(), Single<IResourceManager>(), Single<INoiseService>(), _district?.Plan));
            new OrderWatch(Single<IUpdateService>(), Single<ICommandService>(), Single<INotificationsService>(), Single<INetworkService>(),
                Single<IJobCommandsInputHandlerService>(), new OrderReach(Single<IPathfindService>(), Single<ISettlersService>()));
            _services.RegisterSingle<IPopulationService>(new PopulationService());
            _services.RegisterSingle<ICityDecayService>(new CityDecayService());
            new DangerLoader(_services, _district?.Plan).RegisterServices();
            _services.RegisterSingle<IGoalService>(new GoalService());
        }

        // Зовётся после презентеров основной игры
        public void InitPresenters(CoreCanvasUi canvas) {
            new SurvivalUi(_services, canvas, Single<IConfigsProvider>().Survival.Ui).Init();
            new WeatherWarnings(Single<IWeatherService>(), Single<INotificationsService>(), Single<IUpdateService>());
            // На нарисованной карте города нет плана, по которому ложится снег
            if (_district != null) {
                new SkyWeatherView(Single<IWeatherService>(), Single<ILightingService>(), Single<IUpdateService>(), _district);
            }
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
