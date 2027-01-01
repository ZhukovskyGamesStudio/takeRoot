using System;
using Survival;
using UnityEngine;
using Object = UnityEngine.Object;

// Второй игрок возвращается в идущую партию. Пока он строит город, время стоит, но хост может и не ждать
public class PartnerReturnPresenter : IDisposable {
    private readonly IPartnerService _partner;
    private readonly ITimeScaleService _time;
    private readonly IPlayerSwitchService _switch;
    private readonly INotificationsService _notifications;
    private readonly SurvivalDialogView _prefab;
    private readonly Transform _root;
    private SurvivalDialogView _view;

    public PartnerReturnPresenter(IPartnerService partner, ITimeScaleService time, IPlayerSwitchService playerSwitch, INotificationsService notifications, SurvivalDialogView prefab, Transform root) {
        _partner = partner;
        _time = time;
        _switch = playerSwitch;
        _notifications = notifications;
        _prefab = prefab;
        _root = root;
        _partner.Arriving += OnArriving;
        _partner.ArrivalFailed += OnFailed;
        _partner.Returned += OnReturned;
    }

    public void Dispose() {
        _partner.Arriving -= OnArriving;
        _partner.ArrivalFailed -= OnFailed;
        _partner.Returned -= OnReturned;
    }

    private void OnArriving() {
        _time.Hold(true);
        _switch.ReturnToOwn();
        _view = Object.Instantiate(_prefab, _root);
        _view.Show(new SurvivalDialog {
            Title = "Второй игрок возвращается",
            Text = "Он строит у себя тот же город, это займёт до минуты. Время пока стоит, ничего не случится",
            Answers = new Phrase[] { "Играть дальше без него" }
        }, false, _ => _partner.Refuse());
    }

    private void OnFailed() {
        Resume();
        _notifications.Show(NotificationType.Warning, "Второй игрок не вернулся. Обе расы по-прежнему ваши");
    }

    private void OnReturned() {
        Resume();
        _notifications.Show(NotificationType.Info, "Второй игрок снова в игре. Каждый опять управляет своими");
    }

    private void Resume() {
        Object.Destroy(_view.gameObject);
        _view = null;
        _time.Release();
    }
}
