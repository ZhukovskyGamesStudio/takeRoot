using UnityEngine;

// Ресурс одного типа, лежащий на складе
public class StoredResource : IResourceSource {
    private readonly Storage _storage;

    public Storage Storage => _storage;
    public ResourceType Type { get; }
    public int Amount => _storage.GetAmount(Type);
    public int Reserved { get; set; }
    public bool IsAvailable => _storage != null && _storage.IsSpawned;

    public StoredResource(Storage storage, ResourceType type) {
        _storage = storage;
        Type = type;
    }

    public Vector3? GetPickUpPos(IMovable mover) {
        return _storage.GetInteractPos(mover);
    }

    public void PickUp(int amount) {
        Reserved -= amount;
        _storage.Take(Type, amount);
    }
}
