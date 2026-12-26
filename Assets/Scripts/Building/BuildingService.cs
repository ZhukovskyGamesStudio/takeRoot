using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

public class BuildingService : IBuildingService {
    private readonly INetworkService _networkService;
    private List<BuildingRecipeConfig> _buildingRecipeConfigs;
    private BuildingBlueprint _prefab;
    private List<BuildingBlueprint> _blueprints = new List<BuildingBlueprint>();
    public IReadOnlyList<BuildingBlueprint> Blueprints => _blueprints;

    private BuildingBlueprint _placing;
    public bool IsPlacing => _placing != null;

    public BuildingService(IConfigsProvider configsProvider, BuildingsPanelView buildingsPanelView, INetworkService networkService) {
        _networkService = networkService;
        _buildingRecipeConfigs = configsProvider.BuildingsBlueprintsConfigs;
        _prefab = configsProvider.BuildingsConfig.buildingBlueprintPrefab;
        buildingsPanelView.SetData(_buildingRecipeConfigs, CreateBuildingBlueprint);
    }

    public BuildingBlueprint GetBuildingBlueprintWithTransportJob(Func<BuildingBlueprint, bool> isSuitable) {
        foreach (BuildingBlueprint blueprint in _blueprints) {
            if (blueprint.WasBuilded) continue;
            if (!blueprint.IsPlaced) continue;
            if (blueprint.CanBuild()) continue;
            if (!isSuitable(blueprint)) continue;
            return blueprint;
        }

        return null;
    }

    public BuildingBlueprint GetBuildingBlueprintWithBuildJob(Func<BuildingBlueprint, bool> isSuitable) {
        foreach (BuildingBlueprint blueprint in _blueprints) {
            if (blueprint.CanBuild() && blueprint.Builder == null && isSuitable(blueprint))
                return blueprint;
        }

        return null;
    }

    public void CreateBuildingBlueprint(string buildingName, Race placedByRace) {
        if (!_networkService.IsHost) {
            Debug.Log("CreateBuildingBlueprint cancelled, not host");
            return;
        }

        if (IsPlacing) {
            if (_placing.PlacedByRace != placedByRace) {
                Debug.Log("CreateBuildingBlueprint cancelled, the other player is placing a building");
                return;
            }

            // Игрок передумал и выбрал другую постройку
            _placing.CancelPlacement();
        }

        BuildingBlueprint blueprint = _networkService.InstantiateAndSpawn(_prefab);
        _placing = blueprint;
        blueprint.InitClientRpc(buildingName, placedByRace);
    }

    public void PlaceBlueprint(BuildingBlueprint blueprint) {
        _blueprints.Add(blueprint);
        _placing = null;
    }

    public void CancelBlueprint(BuildingBlueprint blueprint) {
        _blueprints.Remove(blueprint);
        if (_placing == blueprint) {
            _placing = null;
        }
    }

    public void Build(BuildingBlueprint blueprint) {
        _blueprints.Remove(blueprint);
    }
}
