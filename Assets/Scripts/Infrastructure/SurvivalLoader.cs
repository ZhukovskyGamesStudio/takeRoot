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
            IConfigsProvider configs = Single<IConfigsProvider>();
            GameClock clock = new(Single<IIngameTimeService>(), Single<IConfigsProvider>().Get<IngameTimeConfig>());
            _services.RegisterSingle(clock);
            _services.RegisterSingle<IQuestionService>(new QuestionService(Single<INetworkService>(), Single<ISharingService>(), Single<IUpdateService>(), clock));
            _services.RegisterSingle<INoiseService>(new NoiseService(Single<INetworkService>()));
            _services.RegisterSingle<IRoomService>(new RoomService(_district?.Plan));
            _services.RegisterSingle<IWeatherService>(new WeatherService(configs.Get<WeatherConfig>(), Single<IIngameTimeService>(), Single<IConfigsProvider>().Get<IngameTimeConfig>(), Single<IUpdateService>(),
                Single<INetworkService>(), Single<ISharingService>()));
            _services.RegisterSingle<IClimateService>(new ClimateService(configs.Get<ClimateConfig>(), Single<IWeatherService>(), Single<IRoomService>(), Single<IGridService>(), Single<ISettlersService>(),
                Single<ILightingService>(), Single<IUpdateService>(), _district?.Utilities, Single<INetworkService>(), Single<ISharingService>()));
            _services.RegisterSingle(new PlantPlaces(Single<IClimateService>(), Single<IRoomService>(), Single<IWeatherService>()));
            _services.RegisterSingle<IPipeLeakService>(new PipeLeakService(configs.Get<ClimateConfig>(), Single<IClimateService>(), Single<IRoomService>(), Single<IWeatherService>(), Single<INetworkService>(),
                Single<ISettlersService>(), Single<IHouseSwitchService>(), Single<INotificationsService>(), Single<IUpdateService>(), _district?.Utilities, Single<ISharingService>()));
            FilthConfig filth = configs.Get<FilthConfig>();
            _services.RegisterSingle<IFilthService>(new FilthService(filth, _district?.Plan, Single<INetworkService>(), Single<ISettlersService>(), Single<IRoomService>(), Single<IWeatherService>(),
                Single<IFogOfWarService>(), Single<ISharingService>(), Single<IUpdateService>()));
            new MoodLoader(_services, _district?.Plan).RegisterServices();
            _services.RegisterSingle<ILootService>(new LootService(configs.Get<LootConfig>(), Single<IRoomService>(), Single<IResourceManager>(), Single<INoiseService>(), Single<ISharingService>(), _district?.Plan));
            new OrderWatch(Single<IUpdateService>(), Single<ICommandService>(), Single<INotificationsService>(), Single<INetworkService>(),
                Single<IJobCommandsInputHandlerService>(), new OrderReach(Single<IPathfindService>(), Single<ISettlersService>()), Single<ISharingService>());
            new SqueezeOut(Single<IUpdateService>(), Single<IGridService>(), Single<IPathfindService>(), Single<INetworkService>());
            _services.RegisterSingle<IPopulationService>(new PopulationService(configs.Get<PopulationConfig>(), Single<INetworkService>(), Single<ISharingService>()));
            _services.RegisterSingle<ISleeperService>(new SleeperService(configs.Get<PopulationConfig>(), _district?.Plan, Single<IRoomService>(), Single<IGridService>(), Single<ISharingService>()));
            new SettlerSharing(Single<ISharingService>());
            new PopulationSharing(Single<ISharingService>());
            ISleeperService sleepers = Single<ISleeperService>();
            Single<IWorkPriorityService>().AddWork(WorkType.Orders, s => new Job_CarrySleeper(s, sleepers), _ => { });
            _services.RegisterSingle<ICityDecayService>(new CityDecayService(configs.Get<CityDecayConfig>(), Single<IUpdateService>(), Single<INotificationsService>(), clock,
                _district?.Utilities, Random.Range(0, int.MaxValue), Single<INetworkService>(), Single<ISharingService>()));
            _services.RegisterSingle<IHomeGridService>(new HomeGridService(_district, Single<IRoomService>()));
            _services.RegisterSingle<IOpeningService>(new OpeningService(_district?.Plan, Single<IClimateService>(), Single<IFogOfWarService>()));
            _services.RegisterSingle<IWaterSupplyService>(new WaterSupplyService(Single<ICityDecayService>(), Single<IWeatherService>(), Single<INotificationsService>(), Single<IRoomService>(),
                Single<IComfortService>(), Single<IPathfindService>()));
            new BuildingsSharing(Single<ISharingService>());
            IResourceManager resources = Single<IResourceManager>();
            Single<IWorkPriorityService>().AddWork(WorkType.Utilities, s => new Job_Refuel(s, resources), s => new Action_ClearRefuel(s, resources).Evaluate(), () => Burner.IsAnyDying);
            AddCleaning(filth);
            new DangerLoader(_services, _district?.Plan).RegisterServices();
            RegisterGoals();
        }

        private void AddCleaning(FilthConfig config) {
            IFilthService filth = Single<IFilthService>();
            CleaningSearch search = new(config, filth, Single<IFogOfWarService>(), Single<IGridService>(), Single<IRoomService>());
            IWorkPriorityService works = Single<IWorkPriorityService>();
            works.AddWork(WorkType.Orders, s => new Job_Clean(s, search, filth, config.CleanTime, true), search.Leave, hasOrder: search.HasOrder);
            works.AddWork(WorkType.Clean, s => new Job_Clean(s, search, filth, config.CleanTime, false), search.Leave);
        }

        // Зовётся после презентеров основной игры
        public void InitPresenters(CoreCanvasUi canvas) {
            DialogWindow dialog = Single<IConfigsProvider>().Get<SurvivalUiConfig>().Dialog;
            new ColonyLostPresenter(Single<IPopulationService>(), Single<GameClock>(), dialog, canvas.transform, canvas.ExitCore);
            new QuestionPresenter(Single<IQuestionService>(), Single<INotificationsService>(), canvas.transform, Single<IConfigsProvider>().Get<PopulationConfig>(), Single<IConfigsProvider>().Get<SurvivalUiConfig>(), Single<GameClock>());
            new PartnerLeftPresenter(Single<IPartnerService>(), Single<INetworkService>(), Single<INotificationsService>(), canvas.ExitCore);
            new PartnerReturnPresenter(Single<IPartnerService>(), Single<ITimeScaleService>(), Single<IPlayerSwitchService>(), Single<INotificationsService>(), Single<INetworkService>(), dialog, canvas.transform);
            new SurvivalUi(_services, canvas, Single<IConfigsProvider>().Get<SurvivalUiConfig>()).Init();
            new WeatherWarnings(Single<IWeatherService>(), Single<INotificationsService>());
            // На нарисованной карте города нет плана, по которому ложится снег
            if (_district != null) {
                new SkyWeatherView(Single<IWeatherService>(), Single<ILightingService>(), Single<IUpdateService>(), _district, Single<IFogOfWarService>());
            }
        }

        private void RegisterGoals() {
            IConfigsProvider configs = Single<IConfigsProvider>();
            GameClock time = Single<GameClock>();
            ColonyState colony = new(Single<IRoomService>(), Single<IFogOfWarService>(), _district?.Plan.StartHouse);
            GoalBook book = _district == null ? null : new GoalBook(configs.Get<GoalsConfig>(), colony, Single<IPopulationService>(), Single<IWeatherService>(), time);
            _services.RegisterSingle<IGoalService>(new GoalService(book, Single<INetworkService>(), Single<IUpdateService>(), Single<ISharingService>()));
            _services.RegisterSingle<IGuestService>(new GuestService(configs.Get<PopulationConfig>(), Single<IPopulationService>(), Single<IQuestionService>(), Single<ITraitService>(), Single<INetworkService>(), Single<IPathfindService>(), Single<IGridService>(),
                Single<IUpdateService>(), _district?.Start, time));
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
