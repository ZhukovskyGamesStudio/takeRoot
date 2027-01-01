using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

// Всё общее состояние идёт одним потоком сообщений вперемешку со спавном предметов, поэтому порядок событий у второго игрока тот же
public class SharingService : ISharingService, IUpdatable, IDisposable {
    private const string Message = "Shared";
    private const float RetryInterval = 0.25f, MaxWait = 20f;

    private readonly IPlayerService _player;
    private readonly IUpdateService _updateService;
    private readonly List<SharedState> _states = new(), _snapshots = new();
    private readonly Dictionary<string, Action<SharedReader>> _readers = new();
    private readonly Dictionary<string, Action<Race, SharedReader>> _answers = new();
    private readonly List<Waiting> _waiting = new();
    private readonly SharedWriter _writer = new();
    private readonly List<(string key, string part, byte[] data)> _outbox = new();
    private float _nextRetry;
    private bool _isPartnerReady;

    private static NetworkManager Network => NetworkManager.Singleton;
    private bool HasConnection => Network != null && Network.IsListening && Network.CustomMessagingManager != null;
    private bool HasPartner => _isPartnerReady && Network.ConnectedClientsIds.Count > 1;

    public SharingService(IPlayerService player, IUpdateService updateService) {
        _player = player;
        _updateService = updateService;
        _updateService.Register(this);
        if (HasConnection) {
            Network.CustomMessagingManager.RegisterNamedMessageHandler(Message, Receive);
        }
    }

    public void Share(string key, Action<SharedWriter> write, Action<SharedReader> read, float interval = 0.5f) {
        _readers[key] = read;
        _states.Add(new SharedWhole(key, interval, write));
    }

    public void ShareEach<T>(string key, Func<IEnumerable<T>> items, Action<SharedWriter, T> writeId, Action<SharedWriter, T> write,
        Func<SharedReader, T> readId, Action<SharedReader, T> read, float interval = 0.5f) where T : class {
        _readers[key] = CreateItemReader(readId, read);
        _states.Add(new SharedItems<T>(key, interval, items, writeId, write));
    }

    public void CatchUp(string key, Action<SharedWriter> write, Action<SharedReader> read) {
        _readers[key] = read;
        _snapshots.Add(new SharedWhole(key, 0f, write));
    }

    public void CatchUpEach<T>(string key, Func<IEnumerable<T>> items, Action<SharedWriter, T> writeId, Action<SharedWriter, T> write,
        Func<SharedReader, T> readId, Action<SharedReader, T> read) where T : class {
        _readers[key] = CreateItemReader(readId, read);
        _snapshots.Add(new SharedItems<T>(key, 0f, items, writeId, write));
    }

    private static Action<SharedReader> CreateItemReader<T>(Func<SharedReader, T> readId, Action<SharedReader, T> read) where T : class {
        return reader => {
            T item = readId(reader);
            if (item != null) {
                read(reader, item);
            } else {
                reader.MarkIncomplete();
            }
        };
    }

    public void Listen(string key, Action<SharedReader> handle) => _readers[key] = handle;
    public void Answer(string key, Action<Race, SharedReader> handle) => _answers[key] = handle;

    public void Tell(string key, Action<SharedWriter> write = null) {
        if (!_player.IsHost || !HasPartner) {
            return;
        }

        write?.Invoke(_writer);
        Send(key, null, _writer.Take());
    }

    public void Ask(string key, Action<SharedWriter> write = null) {
        write?.Invoke(_writer);
        byte[] data = _writer.Take();
        if (_player.IsHost) {
            Fulfil(key, _player.MyRace.Value, data);
        } else if (HasConnection) {
            SendTo(NetworkManager.ServerClientId, key, null, data);
        }
    }

    // Второй игрок построил город и готов принимать. Он начинает с чистого листа, поэтому всё уходит заново
    public void StartSending() {
        _isPartnerReady = true;
        foreach (SharedState state in _states) {
            state.Forget();
        }
    }

    public void StopSending() => _isPartnerReady = false;

    // Второй игрок вошёл посреди партии: одним разом рассказываем ему то, что иначе знают только по разовым событиям
    public void CatchUp() {
        foreach (SharedState snapshot in _snapshots) {
            snapshot.Forget();
            SendChanges(snapshot);
            snapshot.Forget();
        }
    }

    public void Update() {
        if (!_player.IsHost) {
            Retry();
            return;
        }

        if (!HasConnection || !HasPartner) {
            return;
        }

        foreach (SharedState state in _states) {
            if (Time.unscaledTime < state.NextTime) {
                continue;
            }

            state.NextTime = Time.unscaledTime + state.Interval;
            SendChanges(state);
        }
    }

    private void SendChanges(SharedState state) {
        try {
            state.CollectChanges(_writer, _outbox);
        } catch (Exception e) {
            Debug.LogError($"Shared state {state.Key} was not written: {e}");
            _writer.Take();
        }

        foreach ((string key, string part, byte[] data) in _outbox) {
            Send(key, part, data);
        }

        _outbox.Clear();
    }

    private void Send(string key, string part, byte[] data) {
        foreach (ulong client in Network.ConnectedClientsIds.Where(c => c != Network.LocalClientId)) {
            SendTo(client, key, part, data);
        }
    }

    private static void SendTo(ulong client, string key, string part, byte[] data) {
        using FastBufferWriter writer = new(data.Length + 256, Allocator.Temp, int.MaxValue);
        writer.WriteValueSafe(key, true);
        writer.WriteValueSafe(part ?? string.Empty, true);
        writer.WriteValueSafe(data);
        // Тем же способом сеть шлёт спавн, поэтому сообщения друг друга не обгоняют
        Network.CustomMessagingManager.SendNamedMessage(Message, client, writer, NetworkDelivery.ReliableFragmentedSequenced);
    }

    private void Receive(ulong sender, FastBufferReader message) {
        message.ReadValueSafe(out string key, true);
        message.ReadValueSafe(out string part, true);
        message.ReadValueSafe(out byte[] data);
        if (_player.IsHost) {
            MainGameNetworkData races = NetworkDataHolder.Instance.MainGameNetworkData;
            Fulfil(key, sender == NetworkManager.ServerClientId ? races.HostRace.Value : races.ClientRace.Value, data);
            return;
        }

        // Пришло новое: старое про то же самое уже не нужно. Разовые события не замещают друг друга
        if (part.Length > 0) {
            _waiting.RemoveAll(w => w.Key == key && w.Part == part);
        }

        if (!TryRead(key, data)) {
            _waiting.Add(new Waiting { Key = key, Part = part, Data = data, Until = Time.unscaledTime + MaxWait });
        }
    }

    private void Fulfil(string key, Race race, byte[] data) {
        if (!_answers.TryGetValue(key, out Action<Race, SharedReader> handle)) {
            Debug.LogError($"Nobody answers the request {key}");
            return;
        }

        try {
            handle(race, new SharedReader(data));
        } catch (Exception e) {
            Debug.LogError($"Request {key} failed: {e}");
        }
    }

    private bool TryRead(string key, byte[] data) {
        if (!_readers.TryGetValue(key, out Action<SharedReader> read)) {
            return false;
        }

        try {
            SharedReader reader = new(data);
            read(reader);
            return !reader.IsIncomplete;
        } catch (Exception e) {
            Debug.LogError($"Shared state {key} was not read: {e}");
            return true;
        }
    }

    private void Retry() {
        if (_waiting.Count == 0 || Time.unscaledTime < _nextRetry) {
            return;
        }

        _nextRetry = Time.unscaledTime + RetryInterval;
        foreach (Waiting waiting in _waiting.ToList()) {
            if (TryRead(waiting.Key, waiting.Data)) {
                _waiting.Remove(waiting);
            } else if (Time.unscaledTime > waiting.Until) {
                _waiting.Remove(waiting);
                Debug.LogWarning($"Shared state {waiting.Key} speaks about something that never appeared");
            }
        }
    }

    public void Dispose() {
        _updateService.Unregister(this);
        if (HasConnection) {
            Network.CustomMessagingManager.UnregisterNamedMessageHandler(Message);
        }
    }

    private class Waiting {
        public string Key, Part;
        public byte[] Data;
        public float Until;
    }
}
