using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Unity.Netcode;
using UnityEngine;

public class Storage : NetworkBehaviour, IServicedFurniture {
    [field: SerializeField]
    public StorageData StorageData { get; private set; }

    [SerializeField]
    private int _slotCapacity = 50;

    // Связка: меньше этого ради приоритета не переносят
    private const int BundleShare = 10;

    private readonly Dictionary<ResourceType, int> _incoming = new();
    private readonly Dictionary<ResourceType, StoredResource> _sources = new();

    private GridObject _gridObject;
    private Health _health;
    private IStorageService _storages;
    private IStorageFilter _filter;

    // Выбор игроков. Меняют его через IStorageService, у нового ящика не запрещено ничего
    public ResourceSet Forbidden { get; set; }
    public StoragePriority Priority { get; set; } = StoragePriority.Normal;

    // У станка хранилище своё, его не настраивают
    public bool IsShared => _storages != null;
    public int Bundle => Mathf.Max(1, _slotCapacity / BundleShare);
    public IEnumerable<ResourceType> StoredTypes => StorageData.Resources.Where(s => s.Amount > 0).Select(s => s.ResourceType).Distinct();

    public override void OnNetworkSpawn() {
        base.OnNetworkSpawn();
        // Станки складывают в Storage сырьё под рецепт, общим складом они не являются
        if (TryGetComponent(out CraftingStation _)) {
            return;
        }

        if (TryGetComponent(out _filter)) {
            Priority = _filter.DefaultPriority;
        }

        _gridObject = GetComponent<GridObject>();
        _gridObject.UpdatePosition();
        _storages = ServiceLocator.Container.Single<IStorageService>();
        _storages.Register(this);

        if (IsHost && TryGetComponent(out _health)) {
            _health.OnDeath += DropContent;
        }
    }

    public override void OnNetworkDespawn() {
        base.OnNetworkDespawn();
        _storages?.Unregister(this);
        if (_health != null) {
            _health.OnDeath -= DropContent;
        }
    }

    // Поместится ли такое сюда вообще, что бы игроки ни выбрали
    public bool CanHold(ResourceType type) => _filter == null || _filter.Accepts(type);
    public bool Accepts(ResourceType type) => CanHold(type) && !Forbidden.Contains(type);

    public Vector3? GetInteractPos(IMovable mover) {
        return _gridObject.GetNeighborFreeTile(pos => mover.HasPath(pos));
    }

    public int GetAmount(ResourceType type) {
        return StorageData.Resources.Where(s => s.ResourceType == type).Sum(s => s.Amount);
    }

    public StoredResource GetSource(ResourceType type) {
        if (!_sources.TryGetValue(type, out StoredResource source)) {
            source = new StoredResource(this, type);
            _sources.Add(type, source);
        }

        return source;
    }

    // Сколько ещё влезет с учётом того, что уже несут сюда
    public int GetFreeSpace(ResourceType type) {
        if (!Accepts(type)) {
            return 0;
        }

        int slotsForOthers = StorageData.Resources.Where(s => s.Amount > 0).Select(s => s.ResourceType)
            .Concat(_incoming.Where(kvp => kvp.Value > 0).Select(kvp => kvp.Key))
            .Distinct()
            .Where(t => t != type)
            .Sum(GetSlotsNeeded);
        int slots = StorageData.Resources.Count - slotsForOthers;
        return Mathf.Max(0, slots * _slotCapacity - GetAmount(type) - GetIncoming(type));
    }

    private int GetSlotsNeeded(ResourceType type) {
        return Mathf.CeilToInt((float)(GetAmount(type) + GetIncoming(type)) / _slotCapacity);
    }

    private int GetIncoming(ResourceType type) {
        return _incoming.GetValueOrDefault(type);
    }

    public void ReserveSpace(ResourceType type, int amount) {
        _incoming[type] = GetIncoming(type) + amount;
    }

    public void ReleaseSpace(ResourceType type, int amount) {
        _incoming[type] = Mathf.Max(0, GetIncoming(type) - amount);
    }

    public void Store(ResourceType type, int amount) {
        ReleaseSpace(type, amount);
        SetAmount(type, GetAmount(type) + amount);
    }

    public void Take(ResourceType type, int amount) {
        SetAmount(type, GetAmount(type) - amount);
    }

    private void SetAmount(ResourceType type, int amount) {
        ApplyAmount(type, amount);
        SetAmountClientRpc(type, amount);
    }

    [ClientRpc]
    private void SetAmountClientRpc(ResourceType type, int amount) {
        if (!IsHost) {
            ApplyAmount(type, amount);
        }
    }

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<Storage>("storages", s => s._storages != null, (writer, storage) => {
            foreach (ResourceData slot in storage.StorageData.Resources) {
                writer.Write((int)slot.ResourceType);
                writer.Write(slot.Amount);
            }
        }, (reader, storage) => {
            foreach (ResourceData slot in storage.StorageData.Resources) {
                slot.ResourceType = (ResourceType)reader.ReadInt32();
                slot.Amount = reader.ReadInt32();
            }
        });
    }

    private void ApplyAmount(ResourceType type, int amount) {
        foreach (ResourceData slot in StorageData.Resources.Where(s => s.ResourceType == type)) {
            slot.ResourceType = ResourceType.None;
            slot.Amount = 0;
        }

        foreach (ResourceData slot in StorageData.Resources.Where(s => s.ResourceType == ResourceType.None)) {
            if (amount <= 0) {
                break;
            }

            slot.ResourceType = type;
            slot.Amount = Mathf.Min(amount, _slotCapacity);
            amount -= slot.Amount;
        }
    }

    private void DropContent() {
        IResourceManager resources = ServiceLocator.Container.Single<IResourceManager>();
        foreach (ResourceData slot in StorageData.Resources.Where(s => s.Amount > 0)) {
            resources.SpawnResource(transform.position, slot.ResourceType, slot.Amount);
        }
    }
}
