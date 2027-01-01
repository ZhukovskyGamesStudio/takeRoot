using System;
using System.Linq;
using LevelGeneration;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuEntryPoint : EntryPointBase {
    private const string SoloArgument = "-solo", CellArgument = "-cell";
    private static bool _isSoloArgumentUsed;

    public static MenuEntryPoint Instance;

    [SerializeField]
    private OutsideLinksConfig _outsideLinksConfig;

    [SerializeField]
    private NetworkDataHolder _networkDataHolderPrefab;

    [SerializeField]
    private CityMapPanel _cityMap;

    private void Awake() {
        if (TrySwitchToLoading()) {
            return;
        }

        Instance = this;
    }

    // Запуск билда с -solo или -cell [номер города, x, y] сразу открывает игру: так сборку можно проверить без мыши
    private void Start() {
        string[] arguments = Environment.GetCommandLineArgs();
        int cell = Array.IndexOf(arguments, CellArgument);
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
            Debug.LogError($"{CellArgument} needs three numbers: city seed, cell x, cell y");
            return;
        }

        PlayCell(numbers[0], new Vector2Int(numbers[1], numbers[2]));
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