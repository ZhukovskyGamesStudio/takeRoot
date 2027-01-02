using System;
using System.Linq;
using CodeBase.Services;
using GameResources;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[Serializable]
public class ServiceLocatorLoader_Main {
    private BuildingsPanelView _buildingsPanelView;
    private readonly InGameDaynightLightView _globalDaynightLight;
    private readonly NetworkDataHolder _networkDataHolder;
    private readonly CursorIcon _cursorIcon;

    private ResourcesConfig _resourceConfig;

    private CoreCanvasUi _coreCanvasUi;

    private readonly MapFromSceneObjects _mapFromSceneObjects;

    public Survival.SurvivalLoader Survival { get; private set; }

    private IUpdateService _updateService;
    private ICoroutineRunner _coroutineRunner;
    private readonly ServiceLocator _services;

    public ServiceLocatorLoader_Main(IUpdateService updateService, ICoroutineRunner coroutineRunner,
        CoreCanvasUi coreUI, MapFromSceneObjects mapFromSceneObjects, BuildingsPanelView buildingsPanelView,
        InGameDaynightLightView globalDaynightLight, NetworkDataHolder networkDataHolder, CursorIcon cursorIcon) {
        _coreCanvasUi = coreUI;
        _buildingsPanelView = buildingsPanelView;
        _globalDaynightLight = globalDaynightLight;
        _networkDataHolder = networkDataHolder;
        _cursorIcon = cursorIcon;

        _mapFromSceneObjects = mapFromSceneObjects;
        _services = ServiceLocator.Container;
        if (coroutineRunner == null) {
            Debug.LogError($"The coroutine runner cannot be null.");
        } else {
            _coroutineRunner = coroutineRunner;
        }

        if (updateService == null) {
            Debug.LogError($"The update service cannot be null.");
        } else {
            _updateService = updateService;
        }
    }

    public void RegisterServices() {
        IConfigsProvider configs = new ConfigsProvider();
        _services.RegisterSingle(configs);
        
        WorldState worldState = new(_services.Single<IConfigsProvider>());
        _services.RegisterSingle<IWorldReader>(worldState);
        _services.RegisterSingle<IWorldWriter>(worldState);

        _services.RegisterSingle<IAssetProvider>(new AssetProvider());
       
        _services.RegisterSingle<IDataProvider>(new DataProvider());
        _services.RegisterSingle<IPhysicsService>(new PhysicsService());
       
        _services.RegisterSingle<IUpdateService>(_updateService);
        _services.RegisterSingle<INetworkService>(new NetworkService(_networkDataHolder));
        SharingService sharing = new(_services.Single<INetworkService>(), _services.Single<IUpdateService>());
        _services.RegisterSingle<ISharingService>(sharing);
        HouseSocket.ListenToCables(sharing);
        ItemsCatchUp.Register(sharing);
        _services.RegisterSingle<IPartnerService>(new PartnerService(_services.Single<INetworkService>(), sharing, _services.Single<IUpdateService>()));
        _services.RegisterSingle<IInputService>(new InputService(_services.Single<IUpdateService>()));
        _services.RegisterSingle<ICoroutineRunner>(_coroutineRunner);
        _services.RegisterSingle<IPathfindService>(new MockPathfindService());
        _services.RegisterSingle<IIdentifierService>(new IdentifierService());
        _services.RegisterSingle<IAsyncRunner>(new UniTaskAsyncRunner());
        _services.RegisterSingle<IResearchService>(new ResearchService(_services.Single<IConfigsProvider>(), sharing));
        _services.RegisterSingle<ICameraMovementService>(new CameraMovementService(_services.Single<IConfigsProvider>(), _services.Single<IUpdateService>()));
        _services.RegisterSingle<IFarmingService>(new FarmingService(_services.Single<IUpdateService>(), _services.Single<IConfigsProvider>(),
            _services.Single<IInputService>(), _services.Single<INetworkService>()));
        _services.RegisterSingle<ITimeScaleService>(new TimeScaleService(_services.Single<IConfigsProvider>(), _services.Single<INetworkService>(), _services.Single<IPartnerService>(), _services.Single<ISharingService>()));
        _services.RegisterSingle<IIngameTimeService>(new IngameTimeService(
            _services.Single<IConfigsProvider>(), _services.Single<IUpdateService>(), _services.Single<INetworkService>(), _services.Single<ISharingService>()));
        
        DistrictBuilder district = BuildDistrict();
        _mapFromSceneObjects.CreateMap(district?.Walls);
        SimpleGraph graph = _mapFromSceneObjects.CreateSimpleGraph();
        _services.RegisterSingle<IPathfindService>(new AStar(_mapFromSceneObjects));
        _services.RegisterSingle<IGridService>(new GridService(_mapFromSceneObjects));


        _services.RegisterSingle<IRaceService>(new RaceService(_services.Single<INetworkService>()));

        _services.RegisterSingle<IStorageService>(new StorageService(_services.Single<ISharingService>()));
        _services.RegisterSingle<IResourceManager>(new ResourcesManager(_services.Single<IConfigsProvider>(), _services.Single<IGridService>(),_services.Single<INetworkService>(), _services.Single<IStorageService>()));
        _services.RegisterSingle<ILevelGenerationService>(new LevelGenerationService(_services.Single<INetworkService>(), _services.Single<IResourceManager>(), _services.Single<IGridService>(), district, _services.Single<IPartnerService>()));
        _services.RegisterSingle<ICraftingService>(new CraftingService());
        _services.RegisterSingle<ICommandService>(new CommandService());
        _services.RegisterSingle<ISettlersService>(new SettlersService());
        _services.RegisterSingle<IExplorationService>(new ExplorationService(_services.Single<INetworkService>(),
            _services.Single<ISettlersService>(), _services.Single<IGridService>(), _services.Single<IConfigsProvider>(), sharing));
        _services.RegisterSingle<IHouseSwitchService>(new HouseSwitchService(_services.Single<INetworkService>(),
            _services.Single<ISettlersService>(), _services.Single<IGridService>(), _services.Single<ISharingService>()));
        _services.RegisterSingle<IJobCommandsInputHandlerService>(new JobCommandsInputHandlerService(_services.Single<IInputService>(),
            _services.Single<IPhysicsService>(), _services.Single<IUpdateService>(),_services.Single<INetworkService>(),
            _services.Single<IExplorationService>()));
        _services.RegisterSingle<IWorkerAssigner>(new WorkerAssigner(_services.Single<IUpdateService>(), _services.Single<ICommandService>()));

        _services.RegisterSingle<ISelectionService>(new SelectionService(_services.Single<IInputService>(), _services.Single<IPhysicsService>(),
            _services.Single<IUpdateService>(), _services.Single<ICommandService>()));

        _services.RegisterSingle<IBuildingService>(new BuildingService(_services.Single<IConfigsProvider>(), _services.Single<INetworkService>()));
        _buildingsPanelView.SetData(configs.GetAll<BuildingRecipeConfig>(), _services.Single<IBuildingService>().CreateBuildingBlueprint);
        
        _services.RegisterSingle<IOccurenceService>(
            new OccurenceService(_services.Single<IConfigsProvider>(), _services.Single<IUpdateService>(), _services.Single<ISettlersService>(), _services.Single<IGridService>(), _services.Single<INetworkService>(), _services.Single<ISharingService>()));
        _services.RegisterSingle<INotificationsService>(new NotificationsService(_services.Single<IOccurenceService>(), _services.Single<INetworkService>(), _services.Single<ISharingService>()));
        _services.RegisterSingle<IWarningsService>(new WarningsService(_services.Single<IUpdateService>(), _services.Single<INotificationsService>(),
            _services.Single<INetworkService>(), _services.Single<ISettlersService>(), _services.Single<IStorageService>(),
            _services.Single<IResourceManager>(), _services.Single<IBuildingService>(), _services.Single<IResearchService>()));
        
        _services.RegisterSingle<ITacticalService>(new TacticalService(
            _services.Single<IGridService>(), _services.Single<ISelectionService>(), _services.Single<IUpdateService>(), _services.Single<IInputService>(), _services.Single<IPhysicsService>(),_services.Single<INetworkService>(), _services.Single<IJobCommandsInputHandlerService>()));
        _services.RegisterSingle<IFogOfWarService>(new FogOfWarService(configs.Get<FogOfWarConfig>(),_services.Single<IUpdateService>(),_services.Single<ISettlersService>(), _services.Single<INetworkService>(), _services.Single<IGridService>(), _services.Single<ICameraMovementService>(), _services.Single<ISharingService>(), _services.Single<IInputService>()));
        _services.RegisterSingle<ILightingService>(new LightingService(configs.Get<LightingConfig>(), configs.Get<IngameTimeConfig>(), configs.Get<FogOfWarConfig>().MapRect, _services.Single<IUpdateService>(),
            _services.Single<IGridService>(), _services.Single<IFogOfWarService>(), _services.Single<IIngameTimeService>(), _services.Single<ICameraMovementService>(), _globalDaynightLight));
        _services.RegisterSingle<IOverlayService>(new OverlayService(configs.Get<NetworksLensConfig>(), configs.Get<WiresLensConfig>(), configs.Get<PipesLensConfig>(), configs.Get<FogOfWarConfig>().MapRect, _services.Single<IUpdateService>(),
            _services.Single<INetworkService>(), _services.Single<IFogOfWarService>(), _services.Single<ICameraMovementService>(), district));

        _services.RegisterSingle<IPlayerSwitchService>(new PlayerSwitchService(_services.Single<INetworkService>(), _services.Single<ISelectionService>(),
            _services.Single<IJobCommandsInputHandlerService>(), _services.Single<ICameraMovementService>(), _services.Single<ISettlersService>(),
            _services.Single<IInputService>(), _services.Single<IUpdateService>(), _services.Single<IPartnerService>()));

        _services.RegisterSingle<IStoreySwitchService>(new StoreySwitchService(_services.Single<ICameraMovementService>(), _services.Single<IInputService>(),
            _services.Single<IUpdateService>()));

        _services.RegisterSingle<ICursorService>(new CursorService(_services.Single<IInputService>(), _cursorIcon));

        _services.RegisterSingle<AI.ISettlerBrainFactory>(new AI.SettlerBrainFactory(_services));

        Survival = new Survival.SurvivalLoader(_services, district);
        Survival.RegisterServices();
    }

    // null — играем на нарисованной карте города
    private DistrictBuilder BuildDistrict() {
        if (LevelSelection.Type != LevelType.CityBlocks) {
            LevelBounds.SetDrawn();
            return null;
        }

        int seed = LevelSelection.CitySeed;
        int[] blocks = LevelSelection.Blocks;
        Debug.Log($"City seed: {seed}, blocks: {string.Join(" ", blocks)}");
        PreparedDistrict prepared = DistrictStorage.Take(seed, blocks);
        DistrictPlan plan = prepared.Plan;
        LevelBounds.SetGenerated(plan.Area, plan.Houses.Max(h => h.Plan.AllStoreys.Count()), plan.Houses.Any(h => h.Plan.Basement != null));
        DistrictBuilder district = new(_services.Single<IConfigsProvider>().Get<LevelGenerationConfig>(), _services.Single<IConfigsProvider>().Get<Survival.LootConfig>(), prepared);
        district.Build();
        return district;
    }
}
