using System;
using System.Linq;
using LevelGeneration;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuEntryPoint : EntryPointBase {
    private const string SoloArgument = "-solo", StreetArgument = "-street";
    private static bool _isSoloArgumentUsed;

    public static MenuEntryPoint Instance;

    [SerializeField]
    private OutsideLinksConfig _outsideLinksConfig;

    [SerializeField]
    private NetworkDataHolder _networkDataHolderPrefab;

    private void Awake() {
        if (TrySwitchToLoading()) {
            return;
        }

        Instance = this;
    }

    // Запуск билда с -solo или -street [номер улицы] сразу открывает игру: так сборку можно проверить без мыши
    private void Start() {
        string[] arguments = Environment.GetCommandLineArgs();
        int street = Array.IndexOf(arguments, StreetArgument);
        if (Instance != this || _isSoloArgumentUsed || street < 0 && !arguments.Contains(SoloArgument)) {
            return;
        }

        _isSoloArgumentUsed = true;
        if (street < 0) {
            PlaySolo();
            return;
        }

        LevelSelection.SelectStreet(int.TryParse(arguments.ElementAtOrDefault(street + 1), out int seed) ? seed : null);
        StartSolo();
    }

    public void Play() {
        if (NetworkManager.Singleton.IsHost) {
            NetworkManager.Singleton.SceneManager.LoadScene("CoreScene", LoadSceneMode.Single);
        }
    }

    public void PlaySolo() {
        LevelSelection.SelectCity();
        StartSolo();
    }

    // Соло на сгенерированной улице: каждый раз новой
    public void PlayStreet() {
        LevelSelection.SelectStreet();
        StartSolo();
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