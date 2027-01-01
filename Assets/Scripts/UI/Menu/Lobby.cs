using Unity.Netcode;

// Двое уже соединены, но ещё не играют: выбор расы, потом карта города. Какая панель открыта, решает общее состояние,
// поэтому у обоих игроков всегда открыто одно и то же. Вход с -host и -join идёт мимо лобби
public class Lobby {
    private readonly PrepareGamePanel _prepare;
    private readonly ChooseRacePanel _race;
    private readonly CityMapPanel _map;
    private readonly MenuNotice _notice;
    private bool _isOpen;

    private static NetworkManager Network => NetworkManager.Singleton;

    public Lobby(PrepareGamePanel prepare, ChooseRacePanel race, CityMapPanel map, MenuNotice notice) {
        _prepare = prepare;
        _race = race;
        _map = map;
        _notice = notice;
    }

    public void Update() {
        bool isConnected = IsConnected();
        if (isConnected != _isOpen) {
            _isOpen = isConnected;
            if (isConnected) {
                Open();
            } else {
                Close();
            }
        }

        if (_isOpen) {
            ShowPanel(NetworkDataHolder.Instance.SelectRaceData.AreBothReady);
        }
    }

    // Уходит сам игрок, без сообщения
    public void Leave() {
        _isOpen = false;
        HidePanels();
        Network.Shutdown();
        _prepare.ReturnToChoice();
    }

    private bool IsConnected() {
        NetworkDataHolder holder = NetworkDataHolder.Instance;
        if (!_prepare.IsInLobby || Network == null || Network.ShutdownInProgress || holder == null || !holder.IsSpawned) {
            return false;
        }

        return Network.IsHost ? Network.ConnectedClientsIds.Count > 1 : Network.IsConnectedClient;
    }

    private void Open() {
        _notice.Hide();
        _prepare.gameObject.SetActive(false);
        if (Network.IsHost) {
            NetworkDataHolder.Instance.ResetSelections();
        }
    }

    // Второй пропал до начала игры. Хост ждёт дальше, код у него прежний
    private void Close() {
        HidePanels();
        if (Network != null && Network.IsHost && !Network.ShutdownInProgress) {
            _notice.Show("Второй игрок вышел, ждём снова");
            _prepare.ReturnToHosting();
        } else {
            _notice.Show("Связь с хостом пропала");
            _prepare.ReturnToChoice();
        }
    }

    private void HidePanels() {
        _race.gameObject.SetActive(false);
        _map.CloseShared();
    }

    private void ShowPanel(bool isMap) {
        _race.gameObject.SetActive(!isMap);
        if (isMap) {
            _map.OpenShared();
        } else {
            _map.CloseShared();
        }
    }
}
