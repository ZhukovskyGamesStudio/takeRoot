using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using LevelGeneration;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuEntryPoint : EntryPointBase {
    private const string SoloArgument = "-solo", CellArgument = "-cell", HostArgument = "-host", JoinArgument = "-join";
    private static bool _isSoloArgumentUsed;

    public static MenuEntryPoint Instance;

    [SerializeField]
    private OutsideLinksConfig _outsideLinksConfig;

    [SerializeField]
    private NetworkDataHolder _networkDataHolderPrefab;

    [SerializeField]
    private CityMapPanel _cityMap;

    private Lobby _lobby;
    public MenuNotice Notice { get; private set; }
    public GameEntrance Entrance { get; private set; }

    private void Awake() {
        if (TrySwitchToLoading()) {
            return;
        }

        Instance = this;
        PrepareGamePanel prepare = FindAnyObjectByType<PrepareGamePanel>(FindObjectsInactive.Include);
        Notice = new MenuNotice(prepare.CreateNoticeText());
        Entrance = new GameEntrance(Notice);
        _lobby = new Lobby(prepare, prepare.RacePanel, _cityMap, Notice);
    }

    private void Update() {
        if (Instance == this) {
            Notice.Update();
            Entrance.Update();
            _lobby.Update();
        }
    }

    public void LeaveLobby() => _lobby.Leave();

    // Запуск билда с -solo или -cell [номер города, x, y] сразу открывает игру: так сборку можно проверить без мыши
    private void Start() {
        string[] arguments = Environment.GetCommandLineArgs();
        int join = Array.IndexOf(arguments, JoinArgument);
        if (Instance == this && !_isSoloArgumentUsed && join >= 0 && join + 1 < arguments.Length) {
            _isSoloArgumentUsed = true;
            JoinGame(arguments[join + 1]);
            return;
        }

        bool isOnline = arguments.Contains(HostArgument);
        int cell = Array.IndexOf(arguments, isOnline ? HostArgument : CellArgument);
        if (Instance != this || _isSoloArgumentUsed || cell < 0 && !arguments.Contains(SoloArgument)) {
            return;
        }

        _isSoloArgumentUsed = true;
        if (cell < 0) {
            PlaySolo();
            return;
        }

        int[] numbers = arguments.Skip(cell + 1).Take(3).Select(a => int.TryParse(a, out int number) ? number : -1).ToArray();
        if (numbers.Length < 3 || numbers.Any(n => n < 0)) {
            Debug.LogError($"{arguments[cell]} needs three numbers: city seed, cell x, cell y");
            return;
        }

        Vector2Int place = new(numbers[1], numbers[2]);
        if (isOnline) {
            HostCell(numbers[0], place).Forget();
        } else {
            PlayCell(numbers[0], place);
        }
    }

    // Игра вдвоём без меню: хост за растений ждёт второго игрока и сразу открывает клетку
    public async UniTask HostCell(int citySeed, Vector2Int cell) {
        NetworkBootstrap.StartHost(TransportKind.Unity);
        NetworkDataHolder holder = NetworkDataHolder.Instance;
        if (holder == null) {
            NetworkManager.Singleton.SpawnManager.InstantiateAndSpawn(_networkDataHolderPrefab.GetComponent<NetworkObject>());
            holder = NetworkDataHolder.Instance;
        }

        holder.MainGameNetworkData.HostRace.Value = Race.Plants;
        holder.MainGameNetworkData.ClientRace.Value = Race.Robots;
        await UniTask.WaitUntil(() => NetworkManager.Singleton.ConnectedClientsIds.Count > 1);
        await PlayOnline(citySeed, cell);
    }

    public void JoinGame(string ip) {
        Entrance.Enter(ConnectTarget.ForIp(ip));
    }

    // Только на хосте, когда второй игрок уже подключён
    public async UniTask PlayOnline(int citySeed, Vector2Int cell) {
        NetworkDataHolder holder = NetworkDataHolder.Instance;
        holder.SelectCellClientRpc(citySeed, cell);
        await UniTask.WaitUntil(() => holder == null || holder.AreBothPrepared || NetworkManager.Singleton.ConnectedClientsIds.Count < 2);
        if (holder == null || NetworkManager.Singleton.ConnectedClientsIds.Count < 2) {
            return;
        }

        Play();
    }

    public void Play() {
        if (NetworkManager.Singleton.IsHost) {
            NetworkManager.Singleton.SceneManager.LoadScene("CoreScene", LoadSceneMode.Single);
        }
    }

    public void PlaySolo() {
        LevelSelection.SelectDrawnCity();
        StartSolo();
    }

    // Соло в клетке сгенерированного города
    public void PlayCell(int citySeed, Vector2Int cell) {
        LevelSelection.SelectCell(citySeed, cell);
        DistrictStorage.Prepare(citySeed, cell);
        StartSolo();
    }

    public void OpenCityMap() {
        _cityMap.Open();
    }

    private void StartSolo() {
        if (NetworkManager.Singleton.IsListening) {
            return;
        }

        if (!NetworkBootstrap.StartSolo(_networkDataHolderPrefab)) {
            Debug.LogError("Solo game was not started: the host failed to start, the port may be in use by another game instance");
            return;
        }

        Play();
    }

    public void OpenTG() {
        Application.OpenURL(_outsideLinksConfig.TgLink);
    }

    public void OpenSteam() {
        Application.OpenURL(_outsideLinksConfig.SteamLink);
    }

    public void OpenDiscord() {
        Application.OpenURL(_outsideLinksConfig.DiscordLink);
    }

    public void Exit() {
        Application.Quit();
    }
}