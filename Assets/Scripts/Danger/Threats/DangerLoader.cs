using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Всё опасное: раны, укрытия, существа, толпы, аномалии и артефакты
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

            GiantMap map = new(grid, rooms, _plan?.Area ?? configs.Get<FogOfWarConfig>().MapRect);
            DangerClock clock = new(Single<IIngameTimeService>(), Single<IConfigsProvider>());
            DangerNews news = new(Single<INotificationsService>());
            ThreatService threats = new(map);
            WoundService wounds = new(update, mood, network, clock, news, Single<ISharingService>());
            KnockBack.Share(Single<ISharingService>());
            _services.RegisterSingle<IThreatService>(threats);
            _services.RegisterSingle<IWoundService>(wounds);
            _services.RegisterSingle<IShelterService>(new ShelterService(rooms, threats, Single<IInputService>(), update, map, sharing));

            List<CreatureConfig> kinds = configs.GetAll<CreatureConfig>();
            CreatureGround ground = new(_plan, map);
            CreaturePlaces places = new(_plan, map);
            CreatureWorld world = new() {
                Clock = clock, Map = map, Ground = ground, Places = places, Homes = new CreatureHomes(_plan, rooms, map), Senses = new CreatureSenses(map, places, rooms, weather),
                Tracks = new CreatureTracks(kinds, ground, sharing), Doors = new DoorBreaker(grid), News = news, Weather = weather, Climate = Single<IClimateService>(), Wounds = wounds, Mood = mood, Sharing = sharing
            };
            CreatureService creatures = new(kinds, world, update, network, noise, threats);
            _services.RegisterSingle<ICreatureService>(creatures);
            Single<IComfortService>().AvoidRooms(r => creatures.Lairs.Contains(r));
            _services.RegisterSingle<ICrowdService>(new CrowdService(configs.Get<CrowdConfig>(), _plan, update, network, creatures, Single<IResourceManager>(), configs, grid, map, clock, news, sharing));

            AnomalyEffects effects = new(configs.Get<AnomalyConfig>(), wounds, mood, new SettlerTempo(wounds, threats), creatures);
            AnomalyService anomalies = new(configs.Get<AnomalyConfig>(), _plan, update, network, rooms, grid, map, news, effects, creatures, Single<IFogOfWarService>(), sharing);
            _services.RegisterSingle<IAnomalyService>(anomalies);
            Single<IComfortService>().AvoidCells(c => anomalies.Get(c) != null);
            _services.RegisterSingle(new ArtifactService(configs.Get<AnomalyConfig>(), update, network, anomalies, weather, rooms, mood, Single<IResourceManager>(), Single<IStorageService>(), grid,
                Single<IConfigsProvider>(), clock, news, sharing));
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
