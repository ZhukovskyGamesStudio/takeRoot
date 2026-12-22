using System.Collections.Generic;
using UnityEngine;

public interface IStorageService : IService {
    IReadOnlyList<Storage> Storages { get; }
    void Register(Storage storage);
    void Unregister(Storage storage);
    Storage FindStorageFor(ResourceType type, IMovable mover, Vector3 from);
    IResourceSource FindReachableResource(ResourceType type, IMovable mover);
}
