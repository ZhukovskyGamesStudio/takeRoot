using CodeBase.Services;
using LevelGeneration;

namespace Survival {
    // Собирает всё, что касается настроения, здоровья, характеров и порядка работ
    public class MoodLoader {
        private readonly ServiceLocator _services;
        private readonly DistrictPlan _plan;

        public MoodLoader(ServiceLocator services, DistrictPlan plan) {
            _services = services;
            _plan = plan;
        }

        public void RegisterServices() {
            MoodConfig config = Single<IConfigsProvider>().Get<MoodConfig>();
            GameClock clock = Single<GameClock>();
            IRoomService rooms = Single<IRoomService>();
            IClimateService climate = Single<IClimateService>();
            IWeatherService weather = Single<IWeatherService>();

            IFilthService filth = Single<IFilthService>();
            ISharingService sharing = Single<ISharingService>();
            TraitService traits = new(Single<INetworkService>(), sharing);
            _services.RegisterSingle<ITraitService>(traits);
            SettlerComfort comfort = new(traits, climate, weather, rooms);
            HealthService health = new(Single<IUpdateService>(), Single<INetworkService>(), clock, config, comfort, climate, filth, rooms, sharing);
            _services.RegisterSingle<IHealthService>(health);

            Neighbourhood neighbourhood = new(rooms);
            RoomClutter clutter = new(rooms, Single<IResourceManager>());
            SoilMap soil = new(_plan, rooms);
            _services.RegisterSingle<IComfortService>(new ComfortService(comfort, rooms, climate, weather, traits, Single<IGridService>(), Single<IPathfindService>(), clutter, filth,
                neighbourhood, soil, clock, config));

            MoodService mood = new(Single<IUpdateService>(), Single<INetworkService>(), clock, config, sharing);
            _services.RegisterSingle<IMoodService>(mood);
            _services.RegisterSingle<ISettlerSpirit>(mood);
            mood.AddSpeedSource((settler, reasons) => reasons.Add(new SpeedReason("самочувствие", health.GetSpeed(settler))));
            mood.AddSpeedSource(new TraitSpeed(traits, clock, climate).Collect);

            mood.AddSource(new ColonyThoughts(clock, config));
            mood.AddSource(new NeedThoughts());
            mood.AddSource(new HealthThoughts(health, config));
            mood.AddSource(new ClimateThoughts(comfort, climate, traits));
            mood.AddSource(new WeatherThoughts(weather, rooms, traits, mood, clock));
            mood.AddSource(new NatureThoughts(climate, soil, clock));
            mood.AddSource(new RoomThoughts(rooms, clutter, filth, Single<IConfigsProvider>().Get<FilthConfig>(), neighbourhood, traits));
            mood.AddSource(new NeighbourThoughts(neighbourhood, traits));
            mood.AddSource(new DarkThoughts(climate, traits));
            mood.AddSource(new SleepThoughts(neighbourhood, comfort, climate, weather, traits, mood, clock));
            mood.AddSource(new LeisureThoughts(rooms, mood));

            _services.RegisterSingle<IWorkPriorityService>(new WorkPriorityService(config, traits, Single<INetworkService>(), sharing));
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
