using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class StorageService : IStorageService {
    private const string SettingsKey = "storage settings", AllowKey = "storage allow", PriorityKey = "storage priority";
    private const float SettingsInterval = 0.1f;

    private readonly ISharingService _sharing;
    private readonly List<Storage> _storages = new();
    private readonly List<Func<ResourceType, Storage, bool>> _taboos = new();

    public IReadOnlyList<Storage> Storages => _storages;

    public StorageService(ISharingService sharing) {
        _sharing = sharing;
        _sharing.ShareEach(SettingsKey, () => _storages, (writer, storage) => writer.WriteReference(storage), (writer, storage) => {
            writer.Write(storage.Forbidden.Bits);
            writer.Write((byte)storage.Priority);
        }, reader => reader.ReadReference<Storage>(), (reader, storage) => {
            storage.Forbidden = new ResourceSet(reader.ReadUInt64());
            storage.Priority = (StoragePriority)reader.ReadByte();
        }, SettingsInterval);
        _sharing.Answer(AllowKey, (_, reader) => {
            Storage storage = reader.ReadReference<Storage>();
            ResourceSet types = new(reader.ReadUInt64());
            bool isAllowed = reader.ReadBoolean();
            if (storage != null) {
                storage.Forbidden = isAllowed ? storage.Forbidden.Without(types) : storage.Forbidden.With(types);
            }
        });
        _sharing.Answer(PriorityKey, (_, reader) => {
            Storage storage = reader.ReadReference<Storage>();
            StoragePriority priority = (StoragePriority)reader.ReadByte();
            if (storage != null && Enum.IsDefined(typeof(StoragePriority), priority)) {
                storage.Priority = priority;
            }
        });
    }

    public void Register(Storage storage) {
        _storages.Add(storage);
    }

    public void Unregister(Storage storage) {
        _storages.Remove(storage);
    }

    public void AddTaboo(Func<ResourceType, Storage, bool> isTaboo) {
        _taboos.Add(isTaboo);
    }

    public bool IsTaboo(ResourceType type, Storage storage) => _taboos.Any(t => t(type, storage));

    public Storage FindStorageFor(ResourceType type, IMovable mover, Vector3 from) {
        return FindBest(_storages.Where(s => s.GetFreeSpace(type) > 0 && !IsTaboo(type, s)), mover, from);
    }

    private static Storage FindBest(IEnumerable<Storage> storages, IMovable mover, Vector3 from) {
        return storages
            .OrderByDescending(s => s.Priority)
            .ThenBy(s => Storeys.GetWalkDistance(from, s.transform.position))
            .FirstOrDefault(s => s.GetInteractPos(mover) != null);
    }

    public bool TryFindMisplaced(IMovable mover, Vector3 from, out StoredResource resource, out Storage target) {
        foreach (Storage storage in _storages.OrderBy(s => Storeys.GetWalkDistance(from, s.transform.position))) {
            foreach (ResourceType type in storage.StoredTypes) {
                StoredResource stored = storage.GetSource(type);
                int available = stored.Amount - stored.Reserved;
                List<Storage> better = available <= 0 ? null : _storages.Where(s => IsWorthMoving(type, storage, s) && HasRoomFor(type, available, storage, s)).ToList();
                if (better == null || better.Count == 0 || storage.GetInteractPos(mover) == null) {
                    continue;
                }

                target = FindBest(better, mover, storage.transform.position);
                if (target != null) {
                    resource = stored;
                    return true;
                }
            }
        }

        resource = null;
        target = null;
        return false;
    }

    // Каждый такой перенос ведёт строго вверх: из запрещённого в разрешённое или на ступень выше. Поэтому по кругу вещи не ходят
    public bool IsWorthMoving(ResourceType type, Storage from, Storage to) {
        return from != to && to.Accepts(type) && !IsTaboo(type, to) && (!from.Accepts(type) || to.Priority > from.Priority);
    }

    // Из важного ящика берут по одной, и бегать за каждой взятой штукой через весь дом незачем: ждём места под связку
    private static bool HasRoomFor(ResourceType type, int available, Storage from, Storage to) {
        return to.GetFreeSpace(type) >= (from.Accepts(type) ? Mathf.Min(available, to.Bundle) : 1);
    }

    public void SetAllowed(Storage storage, ResourceSet types, bool isAllowed) {
        _sharing.Ask(AllowKey, writer => {
            writer.WriteReference(storage);
            writer.Write(types.Bits);
            writer.Write(isAllowed);
        });
    }

    public void SetPriority(Storage storage, StoragePriority priority) {
        _sharing.Ask(PriorityKey, writer => {
            writer.WriteReference(storage);
            writer.Write((byte)priority);
        });
    }
}
