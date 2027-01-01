using Unity.Netcode;
using UnityEngine;

public interface INetworkService : IPlayerService {
    
    public NetworkDataHolder NetworkDataHolder  { get; }

    public T InstantiateAndSpawn<T>(T prefab, Vector3 spawnPos = default, Quaternion rot = default) where T : NetworkBehaviour;

    // prepare — что второй игрок должен знать о вещи с первой же секунды
    public T InstantiateAndSpawn<T>(T prefab, Vector3 spawnPos, System.Action<T> prepare) where T : NetworkBehaviour;
}