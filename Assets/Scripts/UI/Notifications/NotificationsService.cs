using System;
using UnityEngine;

public class NotificationsService : INotificationsService, IDisposable {
    private const string SharedKey = "notification";

    private readonly IOccurenceService _occurenceService;
    private readonly INetworkService _network;
    private readonly ISharingService _sharing;
    private readonly NewsFeed _feed = new();

    public Action<NotificationData> NewNotification { get; set; }
    public Action<NotificationData> NotificationChanged { get; set; }
    public Action<NotificationData> NotificationRemoved { get; set; }

    public NotificationsService(IOccurenceService occurenceService, INetworkService network, ISharingService sharing) {
        _occurenceService = occurenceService;
        _network = network;
        _sharing = sharing;
        _sharing.Listen(SharedKey, Read);
        _occurenceService.OnOccurenceSpawn += ShowOccurenceNotification;
    }

    private void ShowOccurenceNotification(OccurenceConfig occurenceConfig) {
        Show(NotificationType.Alarm, "Кто-то приближается!", hint: "Уведите своих в дом");
    }

    public void Show(NotificationType type, Phrase message, Vector2? position = null, Phrase hint = null, Race? onlyFor = null) {
        if (!_network.IsHost) {
            return;
        }

        Race owner = onlyFor ?? Race.None;
        _sharing.Tell(SharedKey, w => Write(w, type, message, position, hint, owner));
        if (IsMine(owner)) {
            Add(type, message, position, hint);
        }
    }

    private bool IsMine(Race owner) => DevFlags.IsFakeOnline || owner is Race.None or Race.Both || owner == _network.MyRace.Value;

    private static void Write(SharedWriter writer, NotificationType type, Phrase message, Vector2? position, Phrase hint, Race owner) {
        writer.Write((byte)type);
        writer.Write((int)owner);
        Phrase.Write(writer, message);
        Phrase.Write(writer, hint);
        writer.Write(position.HasValue);
        writer.Write(position ?? Vector2.zero);
    }

    private void Read(SharedReader reader) {
        NotificationType type = (NotificationType)reader.ReadByte();
        Race owner = (Race)reader.ReadInt32();
        Phrase message = Phrase.Read(reader), hint = Phrase.Read(reader);
        bool hasPosition = reader.ReadBoolean();
        Vector2 position = reader.ReadPosition();
        if (IsMine(owner)) {
            Add(type, message, hasPosition ? position : null, hint);
        }
    }

    private void Add(NotificationType type, Phrase message, Vector2? position, Phrase hint) {
        NotificationData data = new() { Type = type, Message = message.ToString(), IsDeletable = true, Position = position, Hint = hint?.ToString() };
        if (_feed.FindRepeat(data) is { } repeated) {
            NotificationChanged?.Invoke(repeated);
        } else {
            NewNotification?.Invoke(data);
        }
    }

    public void Dispose() {
        _occurenceService.OnOccurenceSpawn -= ShowOccurenceNotification;
    }
}
