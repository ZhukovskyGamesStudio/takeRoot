using System;
using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class PrepareGamePanel : MonoBehaviour {
    [SerializeField]
    private Animation _animation;
    [SerializeField]
    private MainMenuPanel _mainMenuPanel;

    [SerializeField]
    private AnimationClip _show, _hide, _startServer, _stopServer, _startJoin, _stopJoin;

    [SerializeField]
    private TextMeshProUGUI _codeText;

    [SerializeField]
    private NetworkObject _networkCanvas;

    [SerializeField]
    private ChooseRacePanel _chooseRacePanel;

    [SerializeField]
    private NetworkDataHolder _networkDataHolder;

    private const string NoConnection = "Не получилось подключиться, проверьте код";
    private static readonly Vector2 NoticeSize = new(900f, 40f), NoticePosition = new(0f, -90f);

    private State _state = State.Choosing;
    private bool _isConnecting;

    public ChooseRacePanel RacePanel => _chooseRacePanel;

    // Игрок создал сервер или входит на чужой
    public bool IsInLobby => _state != State.Choosing;

    private string _serverCode;

    public void Show() {
        BackgroundParallax.IsParallaxDisabled = true;
        gameObject.SetActive(true);
        _animation.Play(_show.name);
    }

    public void Back() {
        switch (_state) {
            case State.Choosing:
                Close();
                _mainMenuPanel.Open();
                BackgroundParallax.IsParallaxDisabled = false;
                break;
            case State.Hosting:
                StopHosting();
                break;
            case State.Joining:
                StopJoining();
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private void Close() {
        _animation.Play(_hide.name);
        StartCoroutine(DisableAfterHide());
    }

    private void StopHosting() {
        _state = State.Choosing;
        _animation.Play(_stopServer.name);
        NetworkManager.Singleton.Shutdown();
        SteamSessionService.Instance?.LeaveLobby();
    }

    private void StopJoining() {
        _state = State.Choosing;
        _isConnecting = false;
        MenuEntryPoint.Instance.Notice.Hide();
        _animation.Play(_stopJoin.name);
        NetworkManager.Singleton.Shutdown();
        SteamSessionService.Instance?.LeaveLobby();
    }

    public void Host() {
        BeginHost(TransportKind.Unity);
        _serverCode = NetworkBootstrap.GetLocalIp();
        _codeText.text = _serverCode;
    }

    // Steam host: start the listen-server on the Steam transport and open a Friends-only lobby so a
    // friend can be invited via the overlay. No IP code — the invite itself carries the connection.
    public void HostViaSteam() {
        BeginHost(TransportKind.Steam);
        SteamSessionService.Instance.HostLobby();
    }

    public void InviteFriend() {
        SteamSessionService.Instance.OpenInviteOverlay();
    }

    private void BeginHost(TransportKind kind) {
        _state = State.Hosting;
        _animation.Play(_startServer.name);
        NetworkBootstrap.StartHost(kind);
        NetworkManager.Singleton.SpawnManager.InstantiateAndSpawn(_networkCanvas);
        SpawnDataHolder();
    }

    private void SpawnDataHolder() {
        if (FindAnyObjectByType<NetworkDataHolder>() == null) {
            NetworkManager.Singleton.SpawnManager.InstantiateAndSpawn(_networkDataHolder.GetComponent<NetworkObject>());
        }
    }

    private IEnumerator DisableAfterHide() {
        yield return new WaitWhile(() => _animation.isPlaying);
        gameObject.SetActive(false);
    }

    // Хост молчит или отказал: код можно ввести ещё раз
    private void Update() {
        if (!_isConnecting || NetworkManager.Singleton.IsListening) {
            return;
        }

        _isConnecting = false;
        // Своя причина в квадратных скобках у самой сети, игроку она ничего не скажет
        string reason = NetworkManager.Singleton.DisconnectReason;
        MenuEntryPoint.Instance.Notice.Show(string.IsNullOrEmpty(reason) || reason.StartsWith("[") ? NoConnection : reason);
    }

    // Второй игрок вышел из лобби: снова показываем код
    public void ReturnToHosting() => Return(State.Hosting, _startServer);

    public void ReturnToChoice() => Return(State.Choosing, _show);

    private void Return(State state, AnimationClip clip) {
        _isConnecting = false;
        _state = state;
        gameObject.SetActive(true);
        _animation.Play(clip.name);
    }

    public TextMeshProUGUI CreateNoticeText() {
        TextMeshProUGUI text = Instantiate(_codeText, transform.parent);
        text.name = "Notice";
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center;
        RectTransform place = text.rectTransform;
        place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 1f);
        place.sizeDelta = NoticeSize;
        place.anchoredPosition = NoticePosition;
        return text;
    }

    public void Join() {
        _state = State.Joining;
        _animation.Play(_startJoin.name);
    }

    public void CopyHostCode() {
        GUIUtility.systemCopyBuffer = _serverCode;
        //TODO popup ваш код скопирован
        //TODO ensure works on MAC
    }

    public void OnCodeInputted(string code) {
        //TODO start joining with this code
        Client(code);
    }

    public void Client(string serverIp) {
        Connect(ConnectTarget.ForIp(serverIp.Trim()));
    }

    // Entered from SteamSessionService when an accepted invite / lobby join resolves to a host
    // SteamID. Mirrors Client() but connects over the Steam transport instead of an IP.
    public void JoinViaSteam(ulong hostSteamId) {
        _state = State.Joining;
        Connect(ConnectTarget.ForSteam(hostSteamId));
    }

    private void Connect(ConnectTarget target) {
        if (NetworkManager.Singleton.IsListening) {
            return;
        }

        _isConnecting = NetworkBootstrap.StartClient(target);
        MenuEntryPoint.Instance.Notice.Show(_isConnecting ? "Подключаемся..." : NoConnection, _isConnecting);
    }

    private enum State {
        Choosing,
        Hosting,
        Joining
    }
}