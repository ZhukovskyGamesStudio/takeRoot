using AI.Node.Jobs;
using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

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
            SurvivalConfigs configs = Single<IConfigsProvider>().Survival;
            GameClock clock = new(Single<IIngameTimeService>(), Single<IConfigsProvider>().IngameTimeConfig);
            _services.RegisterSingle(clock);
            _services.RegisterSingle<IRoomService>(new RoomService(_district?.Plan));
            _services.RegisterSingle<IWeatherService>(new WeatherService());
            _services.RegisterSingle<IClimateService>(new ClimateService(Single<IWeatherService>()));
            new MoodLoader(_services, _district?.Plan).RegisterServices();
            _services.RegisterSingle<ILootService>(new LootService());
            _services.RegisterSingle<IPopulationService>(new PopulationService());
            _services.RegisterSingle<ICityDecayService>(new CityDecayService(configs.CityDecay, Single<IUpdateService>(), Single<INotificationsService>(), clock,
                _district?.Utilities, Random.Range(0, int.MaxValue)));
            _services.RegisterSingle<IHomeGridService>(new HomeGridService(_district, Single<IRoomService>()));
            _services.RegisterSingle<IOpeningService>(new OpeningService(_district?.Plan, Single<IClimateService>(), Single<IFogOfWarService>()));
            _services.RegisterSingle<IWaterSupplyService>(new WaterSupplyService(Single<ICityDecayService>(), Single<IWeatherService>(), Single<INotificationsService>()));
            IResourceManager resources = Single<IResourceManager>();
            Single<IWorkPriorityService>().AddWork(WorkType.Utilities, s => new Job_Refuel(s, resources), s => new Action_ClearRefuel(s, resources).Evaluate());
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
