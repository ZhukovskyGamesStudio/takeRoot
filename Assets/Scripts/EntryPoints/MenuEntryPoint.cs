using System;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuEntryPoint : EntryPointBase {
    private const string SoloArgument = "-solo";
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

    // Запуск билда с аргументом -solo сразу открывает игру: так сборку можно проверить без мыши
    private void Start() {
        if (Instance != this || _isSoloArgumentUsed || !Environment.GetCommandLineArgs().Contains(SoloArgument)) {
            return;
        }

        _isSoloArgumentUsed = true;
        PlaySolo();
    }

    public void Play() {
        if (NetworkManager.Singleton.IsHost) {
            NetworkManager.Singleton.SceneManager.LoadScene("CoreScene", LoadSceneMode.Single);
        }
    }

    public void PlaySolo() {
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