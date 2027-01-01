using System.Collections.Generic;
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
            _services.RegisterSingle<INoiseService>(new NoiseService(Single<INetworkService>()));
            _services.RegisterSingle<IRoomService>(new RoomService(_district?.Plan));
            _services.RegisterSingle<IWeatherService>(new WeatherService(configs.Get<WeatherConfig>(), Single<IIngameTimeService>(), Single<IConfigsProvider>().Get<IngameTimeConfig>(), Single<IUpdateService>(),
                Single<INetworkService>(), Single<ISharingService>()));
            _services.RegisterSingle<IClimateService>(new ClimateService(configs.Get<ClimateConfig>(), Single<IWeatherService>(), Single<IRoomService>(), Single<IGridService>(), Single<ISettlersService>(),
                Single<ILightingService>(), Single<IUpdateService>(), _district?.Utilities, Single<INetworkService>(), Single<ISharingService>()));
            _services.RegisterSingle<IPipeLeakService>(new PipeLeakService(configs.Get<ClimateConfig>(), Single<IClimateService>(), Single<IRoomService>(), Single<IWeatherService>(), Single<INetworkService>(),
                Single<ISettlersService>(), Single<IHouseSwitchService>(), Single<INotificationsService>(), Single<IUpdateService>(), _district?.Utilities, Single<ISharingService>()));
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
            _services.RegisterSingle<IWaterSupplyService>(new WaterSupplyService(Single<ICityDecayService>(), Single<IWeatherService>(), Single<INotificationsService>()));
            new BuildingsSharing(Single<ISharingService>());
            IResourceManager resources = Single<IResourceManager>();
            Single<IWorkPriorityService>().AddWork(WorkType.Utilities, s => new Job_Refuel(s, resources), s => new Action_ClearRefuel(s, resources).Evaluate(), () => Burner.IsAnyDying);
            new DangerLoader(_services, _district?.Plan).RegisterServices();
            RegisterGoals();
        }

        // Зовётся после презентеров основной игры
        public void InitPresenters(CoreCanvasUi canvas) {
            new DialogPresenter(Single<IDialogService>(), Single<INetworkService>(), Single<IPartnerService>(), Single<IConfigsProvider>().Get<GoalsConfig>().DialogPrefab, canvas.transform);
            new ResultsPresenter(Single<IGoalService>(), Single<IDialogService>(), Single<IPopulationService>(), Single<IChronicleService>(), Single<IDenService>(), Single<GameClock>(), canvas.ExitCore);
            new PartnerLeftPresenter(Single<IPartnerService>(), Single<INetworkService>(), Single<INotificationsService>(), canvas.ExitCore);
            new PartnerReturnPresenter(Single<IPartnerService>(), Single<ITimeScaleService>(), Single<IPlayerSwitchService>(), Single<INotificationsService>(), Single<INetworkService>(), Single<IConfigsProvider>().Get<GoalsConfig>().DialogPrefab, canvas.transform);
            new SurvivalUi(_services, canvas, Single<IConfigsProvider>().Get<SurvivalUiConfig>()).Init();
            new WeatherWarnings(Single<IWeatherService>(), Single<INotificationsService>(), Single<IUpdateService>());
            // На нарисованной карте города нет плана, по которому ложится снег
            if (_district != null) {
                new SkyWeatherView(Single<IWeatherService>(), Single<ILightingService>(), Single<IUpdateService>(), _district, Single<IFogOfWarService>());
            }
        }

        private void RegisterGoals() {
            IConfigsProvider configs = Single<IConfigsProvider>();
            GameClock time = Single<GameClock>();
            ColonyState colony = new(configs.Get<GoalsConfig>(), Single<IRoomService>(), Single<IClimateService>(), Single<IFogOfWarService>(), Single<IResourceManager>(), _district?.Plan.StartHouse, configs.Get<PopulationConfig>().SproutCost, time);
            GoalBook book = _district == null ? null : new GoalBook(configs.Get<GoalsConfig>(), colony, Single<IPopulationService>(), Single<IWeatherService>(), Single<IDenService>(), Single<IResearchService>(), time);
            _services.RegisterSingle<IDialogService>(new DialogService(Single<ITimeScaleService>(), Single<INetworkService>(), Single<IPartnerService>(), Single<ISharingService>()));
            _services.RegisterSingle<IGoalService>(new GoalService(book, _district == null ? null : CreateStateGoals(configs.Get<GoalsConfig>(), colony, time), Single<IPopulationService>(), Single<INetworkService>(), Single<IUpdateService>(), Single<ISharingService>()));
            _services.RegisterSingle<IChronicleService>(new ChronicleService(time, Single<IPopulationService>(), Single<IGoalService>(), Single<IWeatherService>(), Single<ICrowdService>(), Single<IDenService>(), Single<INetworkService>(), Single<ISharingService>()));
            _services.RegisterSingle<IGuestService>(new GuestService(configs.Get<PopulationConfig>(), Single<IPopulationService>(), Single<IDialogService>(), Single<INetworkService>(), Single<IUpdateService>(), _district?.Start, time));
            if (_district != null) {
                RegisterChoices(configs.Get<ChoicesConfig>(), colony, time);
            }
        }

        private StateGoals CreateStateGoals(GoalsConfig config, ColonyState colony, GameClock time) {
            HouseSearch houses = new(colony, Single<IRoomService>(), Single<IFogOfWarService>(), _district.Plan.StartHouse);
            return new StateGoals(config, time,
                new HomeGoals(config, colony, Single<IWeatherService>(), Single<IRoomService>(), Single<IClimateService>(), Single<IPopulationService>(), Single<ICityDecayService>(), Single<IResearchService>(), houses),
                new MapGoals(config, colony, Single<IWeatherService>(), Single<IRoomService>(), Single<IFogOfWarService>(), Single<IResourceManager>(), Single<IDenService>(), Single<ISleeperService>(), houses));
        }

        private void RegisterChoices(ChoicesConfig config, ColonyState colony, GameClock time) {
            IWeatherService weather = Single<IWeatherService>();
            ColonyEffects effects = new(colony, Single<IStorageService>(), Single<IMoodService>(), time, Single<IClimateService>(), Single<IRoomService>());
            // Первым проверяется то, чего ждать дольше: метель бывает не каждый день
            List<IChoice> choices = new() {
                new FrozenGuestsChoice(config, effects, weather, Single<IPopulationService>(), _district.Start.Approach),
                new FuelChoice(config, colony, effects, weather),
                new WarmBreathChoice(config, colony, effects, weather),
                new CopperRainChoice(config, effects, weather)
            };
            _services.RegisterSingle<IChoiceService>(new ChoiceService(config, choices, effects, Single<IDialogService>(), weather, Single<INetworkService>(), Single<IUpdateService>(), time));
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
