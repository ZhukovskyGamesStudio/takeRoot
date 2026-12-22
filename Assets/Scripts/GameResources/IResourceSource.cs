using UnityEngine;

// Откуда поселенец может взять ресурс: стопка на полу или склад
public interface IResourceSource {
    ResourceType Type { get; }
    int Amount { get; }
    int Reserved { get; set; }
    bool IsAvailable { get; }

    Vector3? GetPickUpPos(IMovable mover);
    void PickUp(int amount);
}
