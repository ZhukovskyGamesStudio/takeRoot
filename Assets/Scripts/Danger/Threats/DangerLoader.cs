using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Всё опасное: раны, укрытия, медведь, толпы, аномалии и артефакты
    public class DangerLoader {
        private readonly ServiceLocator _services;
        private readonly DistrictPlan _plan;

        public DangerLoader(ServiceLocator services, DistrictPlan plan) {
            _services = services;
            _plan = plan;
        }

        public void RegisterServices() {
            // Сервисы переживают возврат в меню, а помеченные клетки не должны
            PathHazards.Clear();
            IConfigsProvider configs = Single<IConfigsProvider>();
            IUpdateService update = Single<IUpdateService>();
            INetworkService network = Single<INetworkService>();
            IGridService grid = Single<IGridService>();
            IRoomService rooms = Single<IRoomService>();
            IMoodService mood = Single<IMoodService>();
            IWeatherService weather = Single<IWeatherService>();
            INoiseService noise = Single<INoiseService>();
            ISharingService sharing = Single<ISharingService>();

            // На нарисованной карте великанов нет: им нужны дороги и дома из плана района
            GiantMap map = new(grid, rooms, _plan?.Area ?? new RectInt(0, 0, 1, 1));
            DangerClock clock = new(Single<IIngameTimeService>(), Single<IConfigsProvider>());
            DangerNews news = new(Single<INotificationsService>());
            ThreatService threats = new(map);
            WoundService wounds = new(update, mood, network, clock, news, Single<ISharingService>());
            KnockBack.Share(Single<ISharingService>());
            _services.RegisterSingle<IThreatService>(threats);
            _services.RegisterSingle<IWoundService>(wounds);
            _services.RegisterSingle<IShelterService>(new ShelterService(rooms, threats, Single<IInputService>(), update, map, news, sharing));

            DenService den = new(configs.Get<DenConfig>(), _plan, update, network, rooms, weather, Single<ILootService>(), noise, threats, wounds, grid, map, clock, news, Single<IFogOfWarService>(), sharing);
            _services.RegisterSingle<IDenService>(den);
            Single<IComfortService>().AvoidRooms(r => r == den.Den);

            CrowdSenses senses = new(configs.Get<CrowdConfig>(), map, rooms, weather, wounds, mood, new DoorBreaker(grid), news);
            CrowdService crowd = new(configs.Get<CrowdConfig>(), _plan, update, network, noise, threats, Single<IResourceManager>(), Single<IConfigsProvider>(), grid, map, clock, news, senses, sharing);
            new GiantBodies(sharing, update, network);
            _services.RegisterSingle<ICrowdService>(crowd);

            AnomalyEffects effects = new(configs.Get<AnomalyConfig>(), wounds, mood, new SettlerTempo(wounds, threats), den, crowd);
            AnomalyService anomalies = new(configs.Get<AnomalyConfig>(), _plan, update, network, rooms, grid, map, news, effects, den, Single<IFogOfWarService>(), sharing);
            _services.RegisterSingle<IAnomalyService>(anomalies);
            Single<IComfortService>().AvoidCells(c => anomalies.Get(c) != null);
            _services.RegisterSingle(new ArtifactService(configs.Get<AnomalyConfig>(), update, network, anomalies, weather, rooms, mood, Single<IResourceManager>(), Single<IStorageService>(), grid,
                Single<IConfigsProvider>(), clock, news, sharing));
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
