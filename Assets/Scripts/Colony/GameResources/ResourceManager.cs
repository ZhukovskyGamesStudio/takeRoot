using System;
using System.Collections.Generic;
using System.Linq;
using GameResources;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

public class ResourcesManager : IResourceManager {
    private readonly ResourcesConfig _config;
    private readonly ResourcesTable _config2;
    private readonly IGridService _grid;
    private readonly INetworkService _networkService;
    private readonly IStorageService _storages;
    private List<Resource> ResourcesPrefabs ;
    private const int MAX_SPAWN_RADIUS = 6, STACK_RADIUS = 3, MAX_CELLS = 400;

    // Во что в среднем обходится лишняя ходка
    private const float TRIP_LENGTH = 8f;

    // Дорога с грузом весит больше: иначе между ящиком у печки и ящиком, рядом с которым стоит сам поселенец, разницы нет
    private const float CARRY_WEIGHT = 1.5f;
    private static readonly Vector2Int[] Sides = { Vector2Int.down, Vector2Int.right, Vector2Int.left, Vector2Int.up };
    private Dictionary<Vector3, Resource> ExistingResourcesOnGround = new();

    public ResourcesManager(IConfigsProvider configService, IGridService grid, INetworkService networkService, IStorageService storages) {
        _config = configService.Get<ResourcesConfig>();
        _config2 = configService.Get<ResourcesTable>();
        _grid = grid;
        _networkService = networkService;
        _storages = storages;
        ResourcesPrefabs = _config.ResourcesPrefabs;
    }

    // Кучи по клеткам раскладывает хост, у второго игрока они появляются из сети
    public IEnumerable<Resource> ResourcesOnGround => _networkService.IsHost ? ExistingResourcesOnGround.Values : ActiveObjects<Resource>.All;

    public void SpawnResource(Vector3 at, ResourceType type, int amount) {
        Resource prefab = GetPrefabByType(type);
        if (prefab == null) {
            Debug.LogError($"No resource prefab found for {type}");
            return;
        }

        Vector2Int? cell = PickCell(Vector2Int.RoundToInt(at), type);
        if (cell == null) {
            Debug.LogError($"No pos found found for {type}");
            return;
        }

        Vector3 pos = new(cell.Value.x, cell.Value.y);
        if (ExistingResourcesOnGround.TryGetValue(pos, out Resource stack)) {
            stack.Add(amount);
            return;
        }

        Resource r = _networkService.InstantiateAndSpawn(prefab, pos);
        ExistingResourcesOnGround.Add(pos, r);
        r.Init(amount);
    }

    public void SpawnSearchLoot(Vector3 at) {
        Vector3 cell = Vector3Int.RoundToInt(at);
        foreach (ResourceAmountRange loot in _config.SearchLoot) {
            SpawnResource(cell, loot.Type, Random.Range(loot.Min, loot.Max + 1));
        }
    }

    public void DestroyResource(Vector3 at) {
        var resource = ExistingResourcesOnGround[at];
        ExistingResourcesOnGround.Remove(at);
        resource.gameObject.GetComponent<NetworkObject>().Despawn();
    }

    public IResourceSource FindReachableResource(ResourceType type, IMovable mover) => FindReachableResource(type, mover, 1);

    public IResourceSource FindReachableResource(ResourceType type, IMovable mover, int wanted, Vector3? deliverTo = null) {
        Vector3 from = mover is Component component ? component.transform.position : Vector3.zero;
        IResourceSource best = null;
        float bestCost = float.MaxValue;
        foreach (Resource resource in ExistingResourcesOnGround.Values) {
            if (resource.Type != type || resource.Unreserved <= 0) {
                continue;
            }

            float cost = GetHaulCost(from, resource.transform.position, deliverTo, resource.Unreserved, wanted);
            if (cost < bestCost && mover.HasPath(resource.transform.position)) {
                best = resource;
                bestCost = cost;
            }
        }

        foreach (Storage storage in _storages.Storages) {
            IResourceSource stored = storage.GetSource(type);
            int available = stored.Amount - stored.Reserved;
            if (available <= 0) {
                continue;
            }

            float cost = GetHaulCost(from, storage.transform.position, deliverTo, available, wanted);
            if (cost < bestCost && stored.GetPickUpPos(mover) != null) {
                best = stored;
                bestCost = cost;
            }
        }

        return best;
    }

    private static float GetHaulCost(Vector3 from, Vector3 at, Vector3? to, int available, int wanted) {
        int trips = Mathf.CeilToInt((float)Mathf.Max(1, wanted) / Mathf.Min(available, Mathf.Max(1, wanted)));
        float carry = to == null ? 0f : Storeys.GetWalkDistance(at, to.Value) * CARRY_WEIGHT;
        return (Storeys.GetWalkDistance(from, at) + carry + TRIP_LENGTH) * trips;
    }

    //TODO optimize this
    public Dictionary<ResourceType, int> TotalResources() {
        Dictionary<ResourceType, int> totalResources = new();
        foreach (Resource resource in ResourcesOnGround) {
            if (!totalResources.TryAdd(resource.Type, resource.Amount)) {
                totalResources[resource.Type] += resource.Amount;
            }
        }

        foreach (Storage storage in _storages.Storages) {
            foreach (ResourceData slot in storage.StorageData.Resources) {
                if (slot.Amount > 0 && !totalResources.TryAdd(slot.ResourceType, slot.Amount)) {
                    totalResources[slot.ResourceType] += slot.Amount;
                }
            }
        }

        return totalResources;
    }

    public Sprite GetResourceSpriteNoShadow(ResourceType type) => _config2.ResourceIconsDictionary[type];

    // Обходим свободные клетки от места наружу: по прямой ближайшая могла оказаться за стеной, в запертой комнате.
    // Такая же стопка рядом принимает добавку, иначе после обыска дома весь пол был бы в единичках
    private Vector2Int? PickCell(Vector2Int at, ResourceType type) {
        Vector2Int start = IsFree(at) ? at : FindFreeNear(at) ?? at;
        if (!IsFree(start)) {
            return null;
        }

        Queue<Vector2Int> queue = new();
        HashSet<Vector2Int> seen = new() { start };
        queue.Enqueue(start);
        Vector2Int? empty = null;
        while (queue.Count > 0) {
            Vector2Int cell = queue.Dequeue();
            int distance = Mathf.Abs(cell.x - start.x) + Mathf.Abs(cell.y - start.y);
            if (empty != null && distance > STACK_RADIUS) {
                return empty;
            }

            if (!ExistingResourcesOnGround.TryGetValue(new Vector3(cell.x, cell.y), out Resource stack)) {
                empty ??= cell;
            } else if (stack.Type == type && distance <= STACK_RADIUS) {
                return cell;
            }

            foreach (Vector2Int side in Sides) {
                if (seen.Count < MAX_CELLS && IsFree(cell + side) && seen.Add(cell + side)) {
                    queue.Enqueue(cell + side);
                }
            }
        }

        return empty;
    }

    private Vector2Int? FindFreeNear(Vector2Int at) {
        Vector2Int? nearest = null;
        for (int x = -MAX_SPAWN_RADIUS; x <= MAX_SPAWN_RADIUS; x++)
        for (int y = -MAX_SPAWN_RADIUS; y <= MAX_SPAWN_RADIUS; y++) {
            Vector2Int cell = at + new Vector2Int(x, y);
            if (IsFree(cell) && (nearest == null || (cell - at).sqrMagnitude < (nearest.Value - at).sqrMagnitude)) {
                nearest = cell;
            }
        }

        return nearest;
    }

    private bool IsFree(Vector2Int cell) {
        Vector3 pos = new(cell.x, cell.y);
        return _grid.OnMap(pos) && !_grid.IsOccupiedPos(pos);
    }

    private Resource GetPrefabByType(ResourceType type) {
        return ResourcesPrefabs.FirstOrDefault(r => r.Type == type);
    }
    public void SpawnRandomResources(Vector3 at, int amount) {
        Dictionary<ResourceType, int> totalResources = new Dictionary<ResourceType, int>();
        for (int i = 0; i < amount; i++) {
            var type = GetRandomResourceType();
            if (totalResources.TryGetValue(type, out _)) {
                totalResources[type]++;
            } else {
                totalResources.Add(type, 1);
            }
        }
        foreach (var kvp in totalResources) {
            var type = kvp.Key;
            var amountToSpawn = kvp.Value;
            SpawnResource(at, type, amountToSpawn);
        }

    }

    private ResourceType GetRandomResourceType() {
        var total = _config.TotalWeight;
        var point = 0;
        var n = Random.Range(0, total);
        foreach (var kvp in _config.ResourceWeights) {
            var type = kvp.Key;
            var weight = kvp.Value;
            point += weight;
            if (n < point) {
                return type;
            }
        }
        return ResourceType.None;
    }
}