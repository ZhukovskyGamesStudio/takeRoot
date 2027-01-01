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
        Show(NotificationType.Alarm, "Кто-то приближается!");
    }

    public void Show(NotificationType type, Phrase message, Vector2? position = null, Race? onlyFor = null) {
        if (!_network.IsHost) {
            return;
        }

        Race owner = onlyFor ?? Race.None;
        _sharing.Tell(SharedKey, w => Write(w, type, message, position, owner));
        if (IsMine(owner)) {
            Add(type, message, position);
        }
    }

    private bool IsMine(Race owner) => DevFlags.IsFakeOnline || owner is Race.None or Race.Both || owner == _network.MyRace.Value;

    private static void Write(SharedWriter writer, NotificationType type, Phrase message, Vector2? position, Race owner) {
        writer.Write((byte)type);
        writer.Write((int)owner);
        Phrase.Write(writer, message);
        writer.Write(position.HasValue);
        writer.Write(position ?? Vector2.zero);
    }

    private void Read(SharedReader reader) {
        NotificationType type = (NotificationType)reader.ReadByte();
        Race owner = (Race)reader.ReadInt32();
        Phrase message = Phrase.Read(reader);
        bool hasPosition = reader.ReadBoolean();
        Vector2 position = reader.ReadPosition();
        if (IsMine(owner)) {
            Add(type, message, hasPosition ? position : null);
        }
    }

    private void Add(NotificationType type, Phrase message, Vector2? position) {
        NotificationData data = new() { Type = type, Message = message.ToString(), IsDeletable = true, Position = position };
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
