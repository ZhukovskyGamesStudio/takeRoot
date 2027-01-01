using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

// Город по сети не передаётся: оба игрока строят его из одного сида. Хост сообщает только номер предмета,
// и вместо создания нового сеть подхватывает тот, который второй игрок уже построил
public class CityItems {
    private readonly List<NetworkObject> _items;
    private readonly List<NetworkObject> _prefabs = new();

    // Одинаковы ли города: что, где и в каком порядке построено. Считается сразу: потом предметы ломают
    public int Mark { get; }

    private static NetworkManager Network => NetworkManager.Singleton;

    public CityItems(Transform root) {
        _items = root.GetComponentsInChildren<NetworkObject>().ToList();
        Mark = GetMark();
        foreach (NetworkPrefab prefab in Network.NetworkConfig.Prefabs.Prefabs) {
            if (prefab.Prefab == null || !prefab.Prefab.TryGetComponent(out NetworkObject networkObject)) {
                continue;
            }

            // Остался от прошлой игры: там были предметы другого города
            Network.PrefabHandler.RemoveHandler(networkObject);
            Network.PrefabHandler.AddHandler(networkObject, new Handler(networkObject, _items));
            _prefabs.Add(networkObject);
        }
    }

    public void Spawn() {
        // На каждый предмет сеть пишет в лог предупреждение, а их тысячи: это заметная доля загрузки
        LogLevel logLevel = Network.LogLevel;
        Network.LogLevel = LogLevel.Error;
        for (int i = 0; i < _items.Count; i++) {
            if (_items[i] == null) {
                continue;
            }

            _items[i].enabled = true;
            Network.PrefabHandler.SetInstantiationData(_items[i], new CityItem { Number = i + 1 });
            _items[i].Spawn(true);
        }

        Network.LogLevel = logLevel;
    }

    // Второй игрок вошёл в идущую партию: что хост не назвал, того в городе уже нет
    public void RemoveGone() {
        foreach (NetworkObject item in _items.Where(i => i != null && !i.IsSpawned)) {
            if (item.TryGetComponent(out IGoneItem gone)) {
                gone.ShowGone();
            }

            Object.Destroy(item.gameObject);
        }
    }

    private int GetMark() {
        int mark = _items.Count;
        foreach (NetworkObject item in _items) {
            Vector3 position = item.transform.position;
            mark = mark * 31 + (int)item.PrefabIdHash;
            mark = mark * 31 + Mathf.RoundToInt(position.x * 32f);
            mark = mark * 31 + Mathf.RoundToInt(position.y * 32f);
        }

        return mark;
    }

    private class Handler : NetworkPrefabInstanceHandlerWithData<CityItem> {
        private readonly NetworkObject _prefab;
        private readonly List<NetworkObject> _items;

        public Handler(NetworkObject prefab, List<NetworkObject> items) {
            _prefab = prefab;
            _items = items;
        }

        public override NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation, CityItem item) {
            if (item.Number <= 0) {
                return Object.Instantiate(_prefab, position, rotation);
            }

            NetworkObject built = item.Number <= _items.Count ? _items[item.Number - 1] : null;
            if (built == null) {
                Debug.LogError($"City item {item.Number} ({_prefab.name}) is missing here, the cities differ");
                return Object.Instantiate(_prefab, position, rotation);
            }

            built.enabled = true;
            return built;
        }

        public override void Destroy(NetworkObject networkObject) => Object.Destroy(networkObject.gameObject);
    }
}
