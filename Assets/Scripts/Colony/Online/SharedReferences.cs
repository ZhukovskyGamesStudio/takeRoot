using Unity.Netcode;
using UnityEngine;

// Ссылки на предметы и поселенцев в общем состоянии: по номеру, который сеть раздала им на обоих компьютерах
public static class SharedReferences {
    public static void WriteReference(this SharedWriter writer, Component component) {
        NetworkObject networkObject = component != null ? component.GetComponentInParent<NetworkObject>(true) : null;
        writer.Write(networkObject != null && networkObject.IsSpawned ? networkObject.NetworkObjectId : 0UL);
    }

    public static T ReadReference<T>(this SharedReader reader) where T : class {
        ulong id = reader.ReadUInt64();
        if (id == 0UL) {
            return null;
        }

        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject networkObject) && networkObject != null) {
            return networkObject.GetComponentInChildren<T>(true);
        }

        reader.MarkIncomplete();
        return null;
    }
}
