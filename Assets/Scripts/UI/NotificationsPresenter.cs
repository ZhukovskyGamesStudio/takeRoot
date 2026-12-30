public class NotificationsPresenter {
    private readonly NotificationsView _view;
    private readonly INotificationsService _notificationsService;

    public NotificationsPresenter(NotificationsView view, INotificationsService notificationsService, ICameraMovementService camera) {
        _view = view;
        _notificationsService = notificationsService;
        _view.Init(camera.CenterOn);
        _notificationsService.NewNotification += view.AddLine;
        _notificationsService.NotificationChanged += view.UpdateLine;
        _notificationsService.NotificationRemoved += view.RemoveLine;
    }
}