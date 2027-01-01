using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Cysharp.Threading.Tasks;
using LevelGeneration;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Tilemaps;

public class LevelGenerationService : ILevelGenerationService {
    private const int START_DIRT_AMOUNT = 10;
    private const int START_DIRT_RADIUS = 4;
    private const int SetupFrames = 3;

    private readonly INetworkService _networkService;
    private readonly IResourceManager _resources;
    private readonly IGridService _grid;
    private readonly DistrictBuilder _district;
    private readonly IPartnerService _partner;

    public LevelGenerationService(INetworkService networkService, IResourceManager resources, IGridService grid,
        DistrictBuilder district, IPartnerService partner) {
        _networkService = networkService;
        _resources = resources;
        _grid = grid;
        _district = district;
        _partner = partner;
    }

    // Пока второй игрок строит свой город, время стоит: иначе он пропустил бы начало
    public async UniTask Generate() {
        bool hasPartner = _partner.HasPartner;
        if (hasPartner) {
            Time.timeScale = 0f;
            _partner.SetCityMark(CityMark);
            await _partner.WaitUntilReady();
        }

        _district?.Items.Spawn();
        float seed = Random.Range(0, 100000);
        NetworkDataHolder.Instance.ClearAndCombineTilemaps();
        NetworkDataHolder.Instance.GenerateRandomDecor(seed);
        //TODO refactor this with proper init waiting
        await UniTask.WaitForSeconds(0.5f, true);
        
        NetworkDataHolder.Instance.ClearAndCombineTilemapsClientRpc();
        NetworkDataHolder.Instance.GenerateRandomDecorClientRpc(seed);

        GenerateSettlers();
        if (_district != null) {
            StartSurvival();
        } else {
            SpawnStartDirt();
        }

        if (hasPartner) {
            NetworkDataHolder.Instance.SetGameSpeedClientRpc(1f);
        }

        _partner.SetCityMark(CityMark);
        RunningGame.Open();
    }

    public async UniTask Join() {
        Time.timeScale = 0f;
        _partner.SetCityMark(CityMark);
        if (RunningGame.IsReturning) {
            await EnterRunning();
        }

        await _partner.ReportReady();
    }

    // Предметы идущей партии сеть выдаёт разом, и тогда видно, чего из построенного города уже нет
    private async UniTask EnterRunning() {
        await UniTask.WaitUntil(() => NetworkManager.Singleton.IsConnectedClient);
        _district?.Items.RemoveGone();
        NetworkDataHolder.Instance.ClearAndCombineTilemaps();
        NetworkDataHolder.Instance.GenerateRandomDecor(Random.Range(0, 100000));
        // Предметы заканчивают свою настройку на первом кадре после спавна
        await UniTask.DelayFrame(SetupFrames);
    }

    private int CityMark => _district?.Items.Mark ?? 0;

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

    // Поселенцы стоят на сцене заранее, имена получают здесь
    private static void GenerateSettlers() {
        Survival.IPopulationService population = ServiceLocator.Container.Single<Survival.IPopulationService>();
        foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
            population.GiveName(settler);
        }
    }

    private void StartSurvival() {
        IConfigsProvider configs = ServiceLocator.Container.Single<IConfigsProvider>();
        new Survival.StartScenario(configs.Get<Survival.PopulationConfig>(), ServiceLocator.Container.Single<Survival.IPopulationService>(), _resources,
            configs.Get<GameResources.ResourcesConfig>().ResourcesPrefabs.Select(r => r.Type)).Play(_district.Start);
        ServiceLocator.Container.Single<Survival.ISleeperService>().Place();
    }
}
