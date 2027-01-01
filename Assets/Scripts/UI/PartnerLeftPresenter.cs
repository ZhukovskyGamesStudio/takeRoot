using System;

// Второй пропал посреди игры: хост доигрывает один за обе расы, второй игрок возвращается в меню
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
            _notifications.Show(NotificationType.Warning, "Второй игрок вышел. Теперь обе расы ваши, переключиться можно клавишей tab");
            return;
        }

        MenuNotice.ShowInMenu("Связь с хостом пропала, игра закончена");
        _exit();
    }
}
