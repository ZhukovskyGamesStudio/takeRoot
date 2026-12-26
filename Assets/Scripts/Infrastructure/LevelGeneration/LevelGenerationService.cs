using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;

public class LevelGenerationService : ILevelGenerationService {
    private const int START_DIRT_AMOUNT = 10;
    private const int START_DIRT_RADIUS = 4;

    private readonly INetworkService _networkService;
    private readonly IResourceManager _resources;
    private readonly IGridService _grid;
    private readonly StreetBuilder _street;

    public LevelGenerationService(INetworkService networkService, IResourceManager resources, IGridService grid,
        StreetBuilder street) {
        _networkService = networkService;
        _resources = resources;
        _grid = grid;
        _street = street;
    }

    public async UniTask Generate() {
        _street?.SpawnOverNetwork();
        float seed = Random.Range(0, 100000);
        NetworkDataHolder.Instance.ClearAndCombineTilemaps();
        NetworkDataHolder.Instance.GenerateRandomDecor(seed);
        //TODO refactor this with proper init waiting
        await UniTask.WaitForSeconds(0.5f);
        
        NetworkDataHolder.Instance.ClearAndCombineTilemapsClientRpc();
        NetworkDataHolder.Instance.GenerateRandomDecorClientRpc(seed);
        _street?.TidyDecor();

        GenerateSettlers(seed);
        SpawnStartDirt();
    }

    // Одна куча на ближайшей свободной клетке, до которой поселенцы могут дойти
    private void SpawnStartDirt() {
        AI.Settler[] settlers = Object.FindObjectsByType<AI.Settler>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (settlers.Length == 0) {
            return;
        }

        Vector3 center = Vector3Int.RoundToInt(settlers.Aggregate(Vector3.zero, (sum, s) => sum + s.transform.position) / settlers.Length);
        AI.Settler closest = settlers.OrderBy(s => (s.transform.position - center).sqrMagnitude).First();
        Vector3 origin = Vector3Int.RoundToInt(closest.transform.position);

        List<Vector3> cells = new();
        for (int x = -START_DIRT_RADIUS; x <= START_DIRT_RADIUS; x++)
        for (int y = -START_DIRT_RADIUS; y <= START_DIRT_RADIUS; y++) {
            cells.Add(origin + new Vector3(x, y));
        }

        List<Vector3> freeCells = cells
            .OrderBy(c => (c - origin).sqrMagnitude)
            .Where(c => !_grid.IsOccupiedPos(c) && settlers.All(s => (s.transform.position - c).sqrMagnitude >= 1f) && closest.Mover.HasPath(c))
            .Take(1)
            .ToList();
        foreach (Vector3 cell in freeCells) {
            _resources.SpawnResource(cell, ResourceType.Dirt, START_DIRT_AMOUNT);
        }
    }

    private void GenerateSettlers(float seed) {
        List<AI.Settler> settlers = Object.FindObjectsByType<AI.Settler>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .ToList();
        foreach (AI.Settler settler in settlers) {
            Random.InitState((int)seed + settler.GetEntityId().GetHashCode());
            AI.SettlerData data = settler.Data;

            data.names.Name = NamesList[Random.Range(0, NamesList.Count)];
            settler.UpdateNamesDataClientRpc(data.names.Name);
        }
    }

    private static List<string> NamesList = new() {
        "Гоша",
        "Паша",
        "Дима",
        "Дима II",
        "Ира",
        "Вова",
        "Марина",
        "Алёна",
        "Дима III",
        "Кирилл"
    };
}