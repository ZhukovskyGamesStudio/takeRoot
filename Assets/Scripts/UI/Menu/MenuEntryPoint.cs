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

    // Запуск билда с -solo или -cell [номер города, номера кварталов] сразу открывает игру: так сборку можно проверить без мыши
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

        int[] numbers = arguments.Skip(cell + 1).TakeWhile(a => int.TryParse(a, out int number) && number >= 0).Select(int.Parse).ToArray();
        if (numbers.Length < 2) {
            Debug.LogError($"{arguments[cell]} needs numbers: city seed, then one or more blocks");
            return;
        }

        int[] blocks = numbers.Skip(1).ToArray();
        if (isOnline) {
            HostBlocks(numbers[0], blocks).Forget();
        } else {
            PlayBlocks(numbers[0], blocks);
        }
    }

    // Игра вдвоём без меню: хост за растений ждёт второго игрока и сразу открывает кварталы
    public async UniTask HostBlocks(int citySeed, int[] blocks) {
        NetworkBootstrap.StartHost(TransportKind.Unity);
        NetworkDataHolder holder = NetworkDataHolder.Instance;
        if (holder == null) {
            NetworkManager.Singleton.SpawnManager.InstantiateAndSpawn(_networkDataHolderPrefab.GetComponent<NetworkObject>());
            holder = NetworkDataHolder.Instance;
        }

        holder.MainGameNetworkData.HostRace.Value = Race.Plants;
        holder.MainGameNetworkData.ClientRace.Value = Race.Robots;
        await UniTask.WaitUntil(() => NetworkManager.Singleton.ConnectedClientsIds.Count > 1);
        await PlayOnline(citySeed, blocks);
    }

    public void JoinGame(string ip) {
        Entrance.Enter(ConnectTarget.ForIp(ip));
    }

    // Только на хосте, когда второй игрок уже подключён
    public async UniTask PlayOnline(int citySeed, int[] blocks) {
        NetworkDataHolder holder = NetworkDataHolder.Instance;
        holder.SelectBlocksClientRpc(citySeed, blocks);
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

    // Соло в кварталах сгенерированного города
    public void PlayBlocks(int citySeed, int[] blocks) {
        LevelSelection.SelectBlocks(citySeed, blocks);
        DistrictStorage.Prepare(citySeed, blocks);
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