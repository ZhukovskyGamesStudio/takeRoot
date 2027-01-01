using System;
using System.Collections.Generic;
using System.Linq;

// Помнит, что уже отправлено, и отдаёт только новое
public abstract class SharedState {
    public readonly string Key;
    public readonly float Interval;
    public float NextTime;

    protected SharedState(string key, float interval) {
        Key = key;
        Interval = interval;
    }

    public abstract void CollectChanges(SharedWriter writer, List<(string key, string part, byte[] data)> changes);
    public abstract void Forget();
}

public class SharedWhole : SharedState {
    private const string WholePart = "all";

    private readonly Action<SharedWriter> _write;
    private byte[] _sent;

    public SharedWhole(string key, float interval, Action<SharedWriter> write) : base(key, interval) {
        _write = write;
    }

    public override void CollectChanges(SharedWriter writer, List<(string key, string part, byte[] data)> changes) {
        _write(writer);
        byte[] data = writer.Take();
        if (_sent == null || !data.AsSpan().SequenceEqual(_sent)) {
            _sent = data;
            changes.Add((Key, WholePart, data));
        }
    }

    public override void Forget() => _sent = null;
}

public class SharedItems<T> : SharedState where T : class {
    private readonly Func<IEnumerable<T>> _items;
    private readonly Action<SharedWriter, T> _writeId, _write;
    private readonly Dictionary<T, byte[]> _sent = new();
    private readonly HashSet<T> _seen = new();

    public SharedItems(string key, float interval, Func<IEnumerable<T>> items, Action<SharedWriter, T> writeId, Action<SharedWriter, T> write) : base(key, interval) {
        _items = items;
        _writeId = writeId;
        _write = write;
    }

    public override void CollectChanges(SharedWriter writer, List<(string key, string part, byte[] data)> changes) {
        _seen.Clear();
        foreach (T item in _items()) {
            _seen.Add(item);
            _writeId(writer, item);
            writer.Flush();
            int idLength = (int)writer.BaseStream.Length;
            _write(writer, item);
            byte[] data = writer.Take();
            if (_sent.TryGetValue(item, out byte[] sent) && data.AsSpan().SequenceEqual(sent)) {
                continue;
            }

            _sent[item] = data;
            changes.Add((Key, Convert.ToBase64String(data, 0, idLength), data));
        }

        if (_sent.Count > _seen.Count) {
            foreach (T gone in _sent.Keys.Where(k => !_seen.Contains(k)).ToList()) {
                _sent.Remove(gone);
            }
        }
    }

    public override void Forget() => _sent.Clear();
}
