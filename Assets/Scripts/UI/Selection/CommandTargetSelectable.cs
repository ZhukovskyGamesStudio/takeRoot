using System.Linq;
using UnityEngine;

public class CommandTargetSelectable : Selectable {
    [SerializeField]
    private CommandTarget _commandTarget;

    [SerializeField]
    private Storage _storage;

    [SerializeField]
    private CraftingStation _craftingStation;

    [SerializeField]
    private Progress _progress;
    
    //TODO: cache all components in awake

    public override object GetData(Race race) {
        var res = new InfoDataCombined {
            MainInfoData = _commandTarget.Data.MainInfoData
        };

        if (_storage != null) {
            res.StorageData = _storage.StorageData;
            res.SharedStorage = _storage.IsShared ? _storage : null;
        }

        if (_craftingStation != null) {
            res.CraftingStation = _craftingStation.StationData;
        }
        
        if(_progress != null || TryGetComponent(out _progress)) {
            res.ProgressData = _progress.ProgressData;
        }

        if (TryGetComponent(out BuildingBlueprint blueprint)) {
            res.Blueprint = blueprint;
        }

        if (TryGetComponent(out FarmingPlot plot)) {
            res.FarmingPlot = plot;
        }

        if (TryGetComponent(out HouseTap tap)) {
            res.Switches = tap.Switches;
        }

        if (TryGetComponent(out Survival.IStationProject project)) {
            res.Switches = project.Switches;
            // Приказы стоят на месте хранилища и рецептов
            res.StorageData = null;
            res.CraftingStation = null;
        }

        res.IsBuilt = CodeBase.Services.ServiceLocator.Container.Single<IConfigsProvider>().GetAll<BuildingRecipeConfig>().Any(b => b.mainInfo == res.MainInfoData && !b.IsHumanBuilding);
        res.IsResearchStation = TryGetComponent(out ResearchStation _);

        return res;
    }
}