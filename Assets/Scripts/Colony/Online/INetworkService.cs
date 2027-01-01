using Unity.Netcode;
using UnityEngine;

public interface INetworkService : IPlayerService {
    
    public NetworkDataHolder NetworkDataHolder  { get; }

    public T InstantiateAndSpawn<T>(T prefab, Vector3 spawnPos = default, Quaternion rot = default) where T : NetworkBehaviour;
}