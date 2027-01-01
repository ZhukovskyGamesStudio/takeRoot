using Unity.Netcode;

// Вход второго игрока к хосту. Если партия уже идёт, хост сначала называет её город: готовим его план и стучимся ещё раз,
// иначе постройка города на полминуты остановила бы игру у обоих
public class GameEntrance {
    private const string NoConnection = "Не получилось подключиться, проверьте код";

    private readonly MenuNotice _notice;
    private ConnectTarget _target;
    private ReturnTicket _ticket;
    private Step _step;

    public GameEntrance(MenuNotice notice) {
        _notice = notice;
    }

    public void Enter(ConnectTarget target) {
        if (_step != Step.None || NetworkManager.Singleton.IsListening) {
            return;
        }

        _target = target;
        Knock(null);
    }

    public void Cancel() => _step = Step.None;

    public void Update() {
        switch (_step) {
            case Step.Knocking when !NetworkManager.Singleton.IsListening:
                HandleRefusal(NetworkBootstrap.HostReason);
                break;
            case Step.Preparing when _ticket.IsPrepared:
                Knock(_ticket);
                break;
        }
    }

    private void Knock(ReturnTicket ticket) {
        bool isStarted = NetworkBootstrap.StartClient(_target, ticket);
        _step = isStarted ? Step.Knocking : Step.None;
        _notice.Show(!isStarted ? NoConnection : ticket == null ? "Подключаемся..." : "Возвращаемся в игру...", isStarted);
    }

    private void HandleRefusal(string reason) {
        _ticket = ReturnTicket.Parse(reason);
        if (_ticket != null) {
            _step = Step.Preparing;
            _ticket.Prepare();
            _notice.Show("Игра уже идёт. Собираю город...", true);
            return;
        }

        _step = Step.None;
        _notice.Show(reason ?? NoConnection);
    }

    private enum Step {
        None,
        Knocking,
        Preparing
    }
}
