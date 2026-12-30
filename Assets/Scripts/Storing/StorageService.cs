using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class StorageService : IStorageService {
    private readonly List<Storage> _storages = new();

    public IReadOnlyList<Storage> Storages => _storages;

    public void Register(Storage storage) {
        _storages.Add(storage);
    }

    public void Unregister(Storage storage) {
        _storages.Remove(storage);
    }

    public Storage FindStorageFor(ResourceType type, IMovable mover, Vector3 from) {
        return _storages
            .Where(s => s.GetFreeSpace(type) > 0)
            .OrderByDescending(s => s.IsMeantFor(type))
            .ThenBy(s => Storeys.GetWalkDistance(from, s.transform.position))
            .FirstOrDefault(s => s.GetInteractPos(mover) != null);
    }

    public IResourceSource FindReachableResource(ResourceType type, IMovable mover) {
        return _storages
            .Select(s => s.GetSource(type))
            .FirstOrDefault(s => s.Amount - s.Reserved > 0 && s.GetPickUpPos(mover) != null);
    }
}
