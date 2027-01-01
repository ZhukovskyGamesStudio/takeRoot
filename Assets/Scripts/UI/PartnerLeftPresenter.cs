using System;

// Второй пропал посреди игры: хост играет дальше один за обе расы, второй игрок оказывается в меню и может войти снова
public class PartnerLeftPresenter : IDisposable {
    private readonly IPartnerService _partner;
    private readonly INetworkService _network;
    private readonly INotificationsService _notifications;
    private readonly Action _exit;

    public PartnerLeftPresenter(IPartnerService partner, INetworkService network, INotificationsService notifications, Action exit) {
        _partner = partner;
        _network = network;
        _notifications = notifications;
        _exit = exit;
        _partner.Left += OnLeft;
    }

    public void Dispose() {
        _partner.Left -= OnLeft;
    }

    private void OnLeft() {
        if (_network.IsHost) {
            _notifications.Show(NotificationType.Warning, "Второй игрок вышел. Теперь обе расы ваши, переключиться можно клавишей tab", hint: "Он может вернуться по тому же коду");
            return;
        }

        MenuNotice.ShowInMenu(NetworkBootstrap.HostReason ?? "Связь с хостом пропала. Вернуться в игру можно по тому же коду");
        _exit();
    }
}
