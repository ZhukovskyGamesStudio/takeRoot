using UniRx;
using Unity.Netcode;
using UnityEngine;

public class NetworkService : INetworkService {
    public bool IsHost => DevFlags.IsFakeOnline || (NetworkManager.Singleton?.IsHost ?? false);
    public ReactiveProperty<Race> MyRace { get; set; } = new ReactiveProperty<Race>();

    public T InstantiateAndSpawn<T>(T prefab, Vector3 spawnPos = default, Quaternion rot = default) where T : NetworkBehaviour {
        var res = NetworkManager.Singleton.SpawnManager.InstantiateAndSpawn(prefab.GetComponent<NetworkObject>(), position: spawnPos,
            rotation: rot);
        return res.GetComponent<T>();
    }

    public T InstantiateAndSpawn<T>(T prefab, Vector3 spawnPos, System.Action<T> prepare) where T : NetworkBehaviour {
        T created = Object.Instantiate(prefab, spawnPos, Quaternion.identity);
        prepare(created);
        created.NetworkObject.Spawn();
        return created;
    }

    public NetworkDataHolder NetworkDataHolder => NetworkDataHolder.Instance;

    public NetworkService(NetworkDataHolder networkDataHolderPrefab) {
        // Общие данные идущей партии придут от хоста вместе со всеми предметами, уже после постройки города
        if (RunningGame.IsReturning) {
            MyRace.Value = RunningGame.Return.Race;
            return;
        }

        if (NetworkDataHolder.Instance == null) {
            NetworkDataHolder.Instance = Object.Instantiate(networkDataHolderPrefab);
        }

        MyRace.Value = (NetworkDataHolder.IsHost
            ? NetworkDataHolder.MainGameNetworkData.HostRace
            : NetworkDataHolder.MainGameNetworkData.ClientRace).Value;
    }
}