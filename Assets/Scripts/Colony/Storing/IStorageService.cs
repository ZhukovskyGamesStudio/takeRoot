using System;
using System.Collections.Generic;
using UnityEngine;

public interface IStorageService : IService {
    IReadOnlyList<Storage> Storages { get; }
    void Register(Storage storage);
    void Unregister(Storage storage);

    // Куда вещь этого вида сами не носят: там она навредит
    void AddTaboo(Func<ResourceType, Storage, bool> isTaboo);
    bool IsTaboo(ResourceType type, Storage storage);

    // Ящик с высшим приоритетом, а среди равных ближайший
    Storage FindStorageFor(ResourceType type, IMovable mover, Vector3 from);

    // Вещь не на своём месте: лежит, где её хранить запретили, или где-то есть ящик важнее
    bool TryFindMisplaced(IMovable mover, Vector3 from, out StoredResource resource, out Storage target);
    bool IsWorthMoving(ResourceType type, Storage from, Storage to);

    // Настраивает любой из игроков, решает хост
    void SetAllowed(Storage storage, ResourceSet types, bool isAllowed);
    void SetPriority(Storage storage, StoragePriority priority);
}
