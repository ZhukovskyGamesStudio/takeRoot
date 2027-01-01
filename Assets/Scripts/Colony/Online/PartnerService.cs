using System;
using Cysharp.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;

public class PartnerService : IPartnerService, IUpdatable, IDisposable {
    private const string ReadyKey = "partner ready", AcceptedKey = "partner accepted";
    private const float AskInterval = 0.5f;

    private readonly INetworkService _network;
    private readonly SharingService _sharing;
    private readonly IUpdateService _updateService;
    private bool _isTogether;
    private int? _partnerMark;
    private bool _isAccepted;

    public bool HasPartner => !DevFlags.IsFakeOnline && (!_network.IsHost || NetworkManager.Singleton.ConnectedClientsIds.Count > 1);

    public event Action Left;

    public PartnerService(INetworkService network, SharingService sharing, IUpdateService updateService) {
        _network = network;
        _sharing = sharing;
        _updateService = updateService;
        _isTogether = HasPartner;
        _updateService.Register(this);
        sharing.Answer(ReadyKey, (_, reader) => _partnerMark = reader.ReadInt32());
        sharing.Listen(AcceptedKey, _ => _isAccepted = true);
    }

    public void Update() {
        if (!_isTogether || IsConnected) {
            return;
        }

        _isTogether = false;
        if (_network.IsHost) {
            // Остался один: дальше он играет за обе расы, как в соло
            DevFlags.IsFakeOnline = true;
        }

        Left?.Invoke();
    }

    public void Leave() {
        _isTogether = false;
        NetworkManager.Singleton.Shutdown();
    }

    private static bool IsConnected {
        get {
            NetworkManager network = NetworkManager.Singleton;
            return network.IsHost ? network.ConnectedClientsIds.Count > 1 : network.IsConnectedClient;
        }
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }

    public async UniTask WaitUntilReady(int mark) {
        // Второй игрок мог и выйти, пока грузился
        await UniTask.WaitUntil(() => _partnerMark.HasValue || !HasPartner);
        if (!_partnerMark.HasValue) {
            return;
        }

        if (_partnerMark != mark) {
            Debug.LogError($"The cities of the two players differ: {mark} here, {_partnerMark} at the partner. Are the game versions the same?");
        }

        _sharing.StartSending();
        _sharing.Tell(AcceptedKey);
    }

    public async UniTask ReportReady(int mark) {
        // Хост сам мог ещё не догрузиться и просьбу не услышать
        while (!_isAccepted) {
            _sharing.Ask(ReadyKey, w => w.Write(mark));
            await UniTask.WaitForSeconds(AskInterval, true);
        }
    }
}
