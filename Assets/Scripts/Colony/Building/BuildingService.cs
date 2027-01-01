using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

public class BuildingService : IBuildingService {
    private readonly INetworkService _networkService;
    private BuildingBlueprint _prefab;
    private List<BuildingBlueprint> _blueprints = new List<BuildingBlueprint>();
    public IReadOnlyList<BuildingBlueprint> Blueprints => _blueprints;

    private readonly Dictionary<Race, BuildingBlueprint> _placing = new();
    public bool IsPlacing => GetPlacing(_networkService.MyRace.Value) != null;

    public BuildingService(IConfigsProvider configsProvider, INetworkService networkService) {
        _networkService = networkService;
        _prefab = configsProvider.Get<BuildingsConfig>().buildingBlueprintPrefab;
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

        // Игрок передумал и выбрал другую постройку
        BuildingBlueprint previous = GetPlacing(placedByRace);
        if (previous != null) {
            previous.CancelPlacement();
        }

        _networkService.InstantiateAndSpawn(_prefab).InitClientRpc(buildingName, placedByRace);
    }

    public void StartPlacing(BuildingBlueprint blueprint) {
        _placing[blueprint.PlacedByRace] = blueprint;
    }

    public void PlaceBlueprint(BuildingBlueprint blueprint) {
        _blueprints.Add(blueprint);
        StopPlacing(blueprint);
    }

    public void CancelBlueprint(BuildingBlueprint blueprint) {
        _blueprints.Remove(blueprint);
        StopPlacing(blueprint);
    }

    public void Build(BuildingBlueprint blueprint) {
        _blueprints.Remove(blueprint);
    }

    private BuildingBlueprint GetPlacing(Race race) => _placing.GetValueOrDefault(race);

    private void StopPlacing(BuildingBlueprint blueprint) {
        if (GetPlacing(blueprint.PlacedByRace) == blueprint) {
            _placing.Remove(blueprint.PlacedByRace);
        }
    }
}
