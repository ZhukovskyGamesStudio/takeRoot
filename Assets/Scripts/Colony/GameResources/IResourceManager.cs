using System.Collections.Generic;
using GameResources;
using UnityEngine;

public interface IResourceManager : IService {
    public void SpawnResource(Vector3 at, ResourceType type, int amount);
    public void SpawnRandomResources(Vector3 at, int amount);
    public void SpawnSearchLoot(Vector3 at);
    public void DestroyResource(Vector3 at);
    public IResourceSource FindReachableResource(ResourceType type, IMovable mover);

    // Где взять столько штук за меньшую дорогу: одна большая куча подальше выгоднее россыпи по одной
    // deliverTo — куда их потом нести: из ящика у печки топить её ближе, чем из дальнего
    public IResourceSource FindReachableResource(ResourceType type, IMovable mover, int wanted, Vector3? deliverTo = null);
    public IEnumerable<Resource> ResourcesOnGround { get; }
    public Dictionary<ResourceType, int> TotalResources();

    public Sprite GetResourceSpriteNoShadow(ResourceType type);
}